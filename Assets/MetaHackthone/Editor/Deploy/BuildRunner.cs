using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.Compilation;
using UnityEngine;
using Debug=UnityEngine.Debug;

namespace PhysicalAssembly.Editor
{
    // The one way the project builds an APK. A build temporarily changes tracked settings (package id and name, the
    // default icon, version name and version code when the config has them, where its excluded Resources assets are, and for Pico the
    // OpenXR features, the manifest and the PICO config), so the
    // originals are written to Library first. The finally block puts them back; if the editor dies mid-build, the next
    // editor load does instead.
    public static class BuildRunner
    {
        // icon: the default icon's asset path before the build ("" = none), only meaningful when iconSwapped; version: the
        // project's version name before the build, only meaningful when versionSwapped; versionCode likewise with
        // versionCodeSwapped. removePermissions is read by RemovedPermissions while the build generates its Gradle project.
        // excluded: the config's ExcludeResources, which sit in ExcludedFolder during the build (ExcludedPath).
        [Serializable] public sealed class Session { public string config,platform,packageId,productName,icon,version; public int versionCode; public bool iconSwapped,versionSwapped,versionCodeSwapped; public string[] removePermissions,excluded; }
        // Saved next to the APK as <apk>.json: Run reads the package id from it, the window the build's age. versionCode
        // 0: the build didn't say (a config that builds itself).
        [Serializable] public sealed class Record { public string config,platform,packageId,productName,version,built,unity; public int versionCode; public bool development; public long bytes; public float seconds; }
        const string SessionPath="Library/MetaHackthoneBuild/session.json";
        public static Session Current { get; private set; }

        public static string ApkPath(string stem,DevicePlatform platform)=>"Builds/"+stem+(platform==DevicePlatform.Pico?"-Pico":"")+".apk";
        // Builds started elsewhere (Unity's own Build window) only have the file name to go by.
        public static bool IsPico(string outputPath)=>Current!=null?Current.platform==nameof(DevicePlatform.Pico):outputPath.EndsWith("-Pico.apk",StringComparison.OrdinalIgnoreCase);
        // Why the platform's APK lacks what a launch needs, or null when it's current: no APK yet, game code recompiled
        // since (the editor's copy of every runtime assembly keeps its file time until its code changes), or the level or
        // anything it uses (meshes, materials) changed after the build. Other scene and asset changes go unnoticed.
        public static string Stale(DeployConfig config,DevicePlatform platform,string level)
        {
            string apk=config.ApkPath(platform);
            if(!File.Exists(apk)) return $"there's no {Path.GetFileName(apk)} yet";
            var built=File.GetLastWriteTime(apk);
            var code=CompilationPipeline.GetAssemblies(AssembliesType.PlayerWithoutTestAssemblies).Select(a=>$"Library/ScriptAssemblies/{a.name}.dll")
                .Where(p=>File.Exists(p) && File.GetLastWriteTime(p)>built).ToArray();
            if(code.Length>0) return $"the game's code changed after the last build ({Listed(code)})";
            if(string.IsNullOrEmpty(level)) return null;
            string path=config.LevelPath(level);
            if(!File.Exists(path)) return $"{level} doesn't exist";
            var changed=AssetDatabase.GetDependencies(path,true).Where(p=>File.Exists(p) && File.GetLastWriteTime(p)>built).ToArray();
            return changed.Length==0?null:$"{level} changed after the last build ({Listed(changed)})";
        }
        static string Listed(string[] paths)=>Path.GetFileName(paths[0])+(paths.Length>1?$" and {paths.Length-1} more":"");
        public static Record LoadRecord(string apk)
        {
            try { return File.Exists(apk+".json")?JsonUtility.FromJson<Record>(File.ReadAllText(apk+".json")):null; }
            catch(Exception) { return null; }
        }

        public static BuildReport Build(DeployConfig config,DevicePlatform platform,bool development,bool clean=false)=>Run(config,platform,development,clean,null,null);

        // The same build as an Android Gradle project in `directory` instead of an APK, under `packageId` when given (the
        // single-install Hustle merge, Tools/Merge-Hustle.ps1, needs the host as com.ylemstudio.xrworkshop). Every
        // temporary setting, the Pico configuration included, is applied and put back exactly as for an APK.
        public static BuildReport ExportGradle(DeployConfig config,DevicePlatform platform,bool development,string directory,string packageId=null)
        {
            if(string.IsNullOrEmpty(directory)) throw new ArgumentException("Give the export directory.");
            return Run(config,platform,development,false,Path.GetFullPath(directory),string.IsNullOrEmpty(packageId)?null:packageId);
        }

        static BuildReport Run(DeployConfig config,DevicePlatform platform,bool development,bool clean,string exportDirectory,string packageOverride)
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode || BuildPipeline.isBuildingPlayer) throw new InvalidOperationException("Wait until the editor is idle (stop Play mode first).");
            if(!config.Supports(platform)) throw new InvalidOperationException($"{config.name} has no {platform} build.");
            AndroidBuildValidation.ValidateTarget(BuildTarget.Android,EditorUserBuildSettings.activeBuildTarget);
            var scenes=config.ScenePaths;
            if(scenes.Length==0) throw new InvalidOperationException($"{config.name} has no scenes.");
            Recover(); PicoBuild.Restore(); // A Pico switch left on by hand would fail the build's guard.
            if(config.BuildsItself(platform))
            {
                if(exportDirectory!=null) throw new InvalidOperationException($"{config.name} builds its own {platform} APK and has no Gradle export.");
                return BuildItself(config,platform,development,clean);
            }
            // BuildPlayer unloads loaded assets, config included: read everything from it now.
            bool export=exportDirectory!=null;
            var target=NamedBuildTarget.Android; string apk=export?exportDirectory:config.ApkPath(platform),package=packageOverride??config.Package,product=config.Product,name=config.name,version=config.Version??"";bool eyeGaze=config.PicoEyeGaze,handsOnly=config.PicoHandsOnly;var icon=config.Icon;int versionCode=config.VersionCode;
            bool exportBefore=EditorUserBuildSettings.exportAsGoogleAndroidProject;
            var remove=Trimmed(config.RemovePermissions);
            var exclude=Excludes(config);
            var session=new Session { config=name,platform=platform.ToString(),packageId=PlayerSettings.GetApplicationIdentifier(target),productName=PlayerSettings.productName,
                iconSwapped=icon,icon=DefaultIconPath(),versionSwapped=version!="",version=PlayerSettings.bundleVersion,
                versionCodeSwapped=versionCode>0,versionCode=PlayerSettings.Android.bundleVersionCode,removePermissions=remove,excluded=exclude };
            Directory.CreateDirectory(Path.GetDirectoryName(SessionPath)); File.WriteAllText(SessionPath,JsonUtility.ToJson(session,true)); Current=session;
            var clock=Stopwatch.StartNew();
            try
            {
                if(platform==DevicePlatform.Pico) PicoBuild.Prepare(eyeGaze,handsOnly);
                PlayerSettings.SetApplicationIdentifier(target,package); PlayerSettings.productName=product;
                if(icon) SetDefaultIcon(icon);
                if(version!="") PlayerSettings.bundleVersion=version;
                if(versionCode>0) PlayerSettings.Android.bundleVersionCode=versionCode;
                // ExcludeResources leave in ExcludeResourcesStep, the build's last preprocessor, not here: SnapCar's
                // SceneryLodBuild (order 10000) regenerates a missing SceneryDetailCatalog, meshes and all.
                string versionName=PlayerSettings.bundleVersion; versionCode=PlayerSettings.Android.bundleVersionCode;
                if(export) { Directory.CreateDirectory(apk); EditorUserBuildSettings.exportAsGoogleAndroidProject=true; }
                else
                {
                    // An up-to-date incremental build leaves an identical APK untouched, old timestamp and all; start from none.
                    Directory.CreateDirectory(Path.GetDirectoryName(apk)); File.Delete(apk); File.Delete(apk+".json");
                }
                var options=development?BuildOptions.Development|BuildOptions.CompressWithLz4:BuildOptions.CompressWithLz4HC;
                if(clean) options|=BuildOptions.CleanBuildCache;
                var report=BuildPipeline.BuildPlayer(new BuildPlayerOptions { scenes=scenes,target=BuildTarget.Android,targetGroup=BuildTargetGroup.Android,locationPathName=apk,options=options });
                if(export)
                    Debug.Log($"BUILD_AND_RUN_EXPORT result={report.summary.result} config={name} platform={platform} package={package} version={versionName} development={development} "+
                        $"errors={report.summary.totalErrors} seconds={clock.Elapsed.TotalSeconds:0} directory={apk}");
                else Finish(report,apk,name,platform,package,product,versionName,development,(float)clock.Elapsed.TotalSeconds,remove,versionCode,exclude);
                return report;
            }
            finally { EditorUserBuildSettings.exportAsGoogleAndroidProject=exportBefore; Restore(session); }
        }
        static string[] Trimmed(string[] values)=>(values??new string[0]).Select(p=>p?.Trim()).Where(p=>!string.IsNullOrEmpty(p)).Distinct().ToArray();
        static string[] Excludes(DeployConfig config)
        {
            var exclude=Trimmed(config.ExcludeResources).Select(p=>p.Replace('\\','/').TrimEnd('/')).Distinct().ToArray();
            foreach(var path in exclude)
                if(!(path+"/").Contains("/Resources/")) throw new InvalidOperationException($"{config.name} excludes {path}, which isn't in a Resources folder.");
            return exclude;
        }

        // DeployConfig.ExcludeResources wait out the build in ExcludedFolder: the n-th one in <ExcludedFolder>/<n>/, so
        // putting them back (Restore, or Recover after a crash) needs nothing but the list. Moves keep GUIDs and metas, so
        // nothing that references them notices. A listed path that doesn't exist is skipped with a warning.
        public const string ExcludedFolder="Assets/BuildExcluded";
        public static string ExcludedPath(string[] paths,int index)=>$"{ExcludedFolder}/{index}/{Path.GetFileName(paths[index])}";
        static bool Exists(string path)=>File.Exists(path) || Directory.Exists(path);
        public static void MoveOutOfResources(string[] paths)
        {
            for(int i=0;i<paths.Length;i++)
            {
                if(!Exists(paths[i])) { Debug.LogWarning($"BUILD_AND_RUN_EXCLUDE {paths[i]} doesn't exist; nothing to keep out."); continue; }
                string to=ExcludedPath(paths,i),folder=Path.GetDirectoryName(to).Replace('\\','/');
                if(!AssetDatabase.IsValidFolder(ExcludedFolder)) AssetDatabase.CreateFolder("Assets",Path.GetFileName(ExcludedFolder));
                if(!AssetDatabase.IsValidFolder(folder)) AssetDatabase.CreateFolder(ExcludedFolder,Path.GetFileName(folder));
                string error=AssetDatabase.MoveAsset(paths[i],to);
                if(error!="") throw new InvalidOperationException($"Couldn't move {paths[i]} out of Resources: {error}");
                Debug.Log($"BUILD_AND_RUN_EXCLUDE {paths[i]} is out of Resources for this build.");
            }
        }
        // Moves the running BuildRunner build's ExcludeResources out after every other preprocessor has run, so none of them
        // sees an asset missing and makes it again. Unity gathers Resources after the preprocessors.
        public sealed class ExcludeResourcesStep : IPreprocessBuildWithReport
        {
            public int callbackOrder=>int.MaxValue;
            public void OnPreprocessBuild(BuildReport report)
            {
                if(Current?.excluded!=null && Current.excluded.Length>0) MoveOutOfResources(Current.excluded);
            }
        }
        public static void PutBackInResources(string[] paths)
        {
            if(paths==null) return;
            for(int i=0;i<paths.Length;i++)
            {
                string at=ExcludedPath(paths,i);
                if(!Exists(at)) continue;
                if(Exists(paths[i])) { Debug.LogError($"BUILD_AND_RUN_EXCLUDE can't put {at} back: {paths[i]} exists again."); continue; }
                string error=AssetDatabase.MoveAsset(at,paths[i]);
                if(error!="") Debug.LogError($"BUILD_AND_RUN_EXCLUDE couldn't put {at} back at {paths[i]}: {error}");
            }
            // Only empty folders (and their metas) left: remove ours.
            if(Directory.Exists(ExcludedFolder) && Directory.GetFiles(ExcludedFolder,"*",SearchOption.AllDirectories).All(f=>f.EndsWith(".meta")))
                AssetDatabase.DeleteAsset(ExcludedFolder);
        }
        // A config that builds itself (DeployConfig.BuildsItself) sets and restores its own settings; this only frames it.
        // Its ExcludeResources still wait out the build (ExcludeResourcesStep, Emberdeep 1.1.0: Unity puts every Resources
        // folder in every APK, so its first 1.1.0 build carried SnapCar's scenery and Tiny Tailor's folk, 326 MB). The
        // session only puts them back (Restore, or Recover after a crash); the other settings it records are as found.
        static BuildReport BuildItself(DeployConfig config,DevicePlatform platform,bool development,bool clean)
        {
            // The build unloads the config: read everything from it now.
            string apk=config.ApkPath(platform),package=config.Package,product=config.Product,name=config.name,version=config.VersionName;
            var exclude=Excludes(config);
            var session=new Session { config=name,platform=platform.ToString(),packageId=PlayerSettings.GetApplicationIdentifier(NamedBuildTarget.Android),
                productName=PlayerSettings.productName,icon=DefaultIconPath(),version=PlayerSettings.bundleVersion,versionCode=PlayerSettings.Android.bundleVersionCode,
                removePermissions=new string[0],excluded=exclude };
            Directory.CreateDirectory(Path.GetDirectoryName(SessionPath)); File.WriteAllText(SessionPath,JsonUtility.ToJson(session,true)); Current=session;
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(apk)); File.Delete(apk); File.Delete(apk+".json");
                var clock=Stopwatch.StartNew();
                var report=config.BuildItself(platform,apk,development,clean);
                Finish(report,apk,name,platform,package,product,version,development,(float)clock.Elapsed.TotalSeconds,new string[0],0,exclude);
                return report;
            }
            finally { Restore(session); }
        }
        static void Finish(BuildReport report,string apk,string name,DevicePlatform platform,string package,string product,string versionName,bool development,float seconds,string[] remove,int versionCode=0,string[] excluded=null)
        {
            var file=new FileInfo(apk);
            if(report.summary.result==BuildResult.Succeeded && file.Exists)
                File.WriteAllText(apk+".json",JsonUtility.ToJson(new Record { config=name,platform=platform.ToString(),packageId=package,productName=product,version=versionName,versionCode=versionCode,
                    built=file.LastWriteTime.ToString("o"),unity=Application.unityVersion,development=development,bytes=file.Length,seconds=seconds },true));
            Debug.Log($"BUILD_AND_RUN_BUILD result={report.summary.result} config={name} platform={platform} package={package} version={versionName} "+
                (versionCode>0?$"versionCode={versionCode} ":"")+$"development={development} "+
                (remove.Length>0?$"removed={string.Join(",",remove)} ":"")+
                (excluded!=null && excluded.Length>0?$"excluded={string.Join(",",excluded)} ":"")+
                $"errors={report.summary.totalErrors} seconds={seconds:0} "+(file.Exists?$"apk={file.FullName} bytes={file.Length}":"apk=missing"));
        }

        // Undoes a build that never reached its finally (editor crash or kill). Statics don't survive the domain reload
        // that follows, so a session file without a live Current is always a leftover.
        public static bool Recover()
        {
            if(Current!=null || BuildPipeline.isBuildingPlayer || !File.Exists(SessionPath)) return false;
            var session=JsonUtility.FromJson<Session>(File.ReadAllText(SessionPath));
            Debug.LogWarning($"BUILD_AND_RUN_RECOVERED an interrupted {session.config} {session.platform} build: package id {session.packageId}, name {session.productName}"+
                (session.iconSwapped?", the default icon":"")+(session.versionSwapped?$", version {session.version}":"")+(session.versionCodeSwapped?$", version code {session.versionCode}":"")+
                (session.excluded!=null && session.excluded.Length>0?$", {string.Join(", ",session.excluded)} back in Resources":"")+" and the Quest configuration are restored.");
            Restore(session); return true;
        }
        static void Restore(Session session)
        {
            try
            {
                // First, and never throwing: a Resources asset left in ExcludedFolder would break the game that loads it.
                try { PutBackInResources(session.excluded); } catch(Exception e) { Debug.LogException(e); }
                PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android,session.packageId); PlayerSettings.productName=session.productName;
                if(session.iconSwapped) SetDefaultIcon(session.icon==""?null:AssetDatabase.LoadAssetAtPath<Texture2D>(session.icon));
                if(session.versionSwapped) PlayerSettings.bundleVersion=session.version??"";
                if(session.versionCodeSwapped) PlayerSettings.Android.bundleVersionCode=session.versionCode;
                PicoBuild.Restore(); AssetDatabase.SaveAssets();
            }
            finally { File.Delete(SessionPath); Current=null; }
        }

        // The default icon (Player Settings > Icon, every platform). Android has no icons of its own set, so the launcher
        // uses this one. Setting it and then putting back none leaves ProjectSettings.asset byte-identical.
        public static string DefaultIconPath()
        {
            var icons=PlayerSettings.GetIcons(NamedBuildTarget.Unknown,IconKind.Any);
            return icons!=null && icons.Length>0 && icons[0]?AssetDatabase.GetAssetPath(icons[0]):"";
        }
        public static void SetDefaultIcon(Texture2D icon)=>PlayerSettings.SetIcons(NamedBuildTarget.Unknown,icon?new[] { icon }:new Texture2D[0],IconKind.Any);
        [InitializeOnLoadMethod] static void RecoverOnLoad()=>EditorApplication.delayCall+=()=>Recover();

        // Batch mode: -executeMethod PhysicalAssembly.Editor.BuildRunner.BuildFromCommandLine -buildTarget Android
        //   -deployConfig "Shape of Memory" -devicePlatform Quest|Pico [-release] [-clean]
        public static void BuildFromCommandLine()
        {
            var args=Environment.GetCommandLineArgs();
            string Arg(string key) { int i=Array.IndexOf(args,key); return i>=0 && i+1<args.Length?args[i+1]:null; }
            string name=Arg("-deployConfig")??"MetaHackathon2026"; // All games + Crystal Table
            var config=DeployConfig.Find(name)??throw new ArgumentException($"No build config named {name}. Configs: {string.Join(", ",DeployConfig.All().Select(c=>c.name))}");
            var platform=(DevicePlatform)Enum.Parse(typeof(DevicePlatform),Arg("-devicePlatform")??"Quest",true);
            var report=Build(config,platform,!args.Contains("-release"),args.Contains("-clean"));
            if(report.summary.result!=BuildResult.Succeeded) throw new Exception($"{config.name} {platform} build failed: {report.summary.result}");
        }
    }
}
