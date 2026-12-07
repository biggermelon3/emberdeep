using System.IO;
using System.Linq;
using NUnit.Framework;
using PhysicalAssembly.Editor;
using UnityEditor;
using UnityEngine;

namespace PhysicalAssembly.Tests
{
    public sealed class BuildAndRunTests
    {
        [Test] public void ParsesTheAdbDeviceList()
        {
            var devices=Headsets.ParseDevices("* daemon not running; starting now at tcp:5037\r\n* daemon started successfully\r\nList of devices attached\r\n"+
                "PA94Y0MGL6240169G\tdevice\r\n1WMHHA66GN2046\tunauthorized\r\n2G0YC5ZG7M00PB\toffline\r\n\r\n");
            CollectionAssert.AreEqual(new[] { ("PA94Y0MGL6240169G","device"),("1WMHHA66GN2046","unauthorized"),("2G0YC5ZG7M00PB","offline") },devices);
            Assert.IsEmpty(Headsets.ParseDevices("List of devices attached\n\n"));
        }
        [Test] public void TellsQuestFromPico()
        {
            Assert.AreEqual((DevicePlatform?)DevicePlatform.Quest,Headsets.Classify("Oculus\r","Quest 2\r").platform);
            Assert.AreEqual("Quest 2",Headsets.Classify("Oculus","Quest 2").name);
            Assert.AreEqual("Quest 3",Headsets.Classify("Meta","Quest 3").name);
            Assert.AreEqual(((DevicePlatform?)DevicePlatform.Pico,"PICO 4 Ultra"),Headsets.Classify("Pico","A9210"));
            Assert.IsNull(Headsets.Classify("samsung","SM-S918B").platform);
        }
        [Test] public void NamesApksPerPlatform()
        {
            Assert.AreEqual("Builds/ShapeOfMemory.apk",BuildRunner.ApkPath("ShapeOfMemory",DevicePlatform.Quest));
            Assert.AreEqual("Builds/ShapeOfMemory-Pico.apk",BuildRunner.ApkPath("ShapeOfMemory",DevicePlatform.Pico));
            // Outside a BuildRunner build, PicoBuild's hooks only have the file name to go by.
            Assert.IsTrue(BuildRunner.IsPico("D:/x/Builds/MetaHackthone-Pico.apk"));
            Assert.IsFalse(BuildRunner.IsPico("D:/x/Builds/MetaHackthone.apk"));
        }
        [Test] public void InstallErrorsComeWithAdvice()
        {
            StringAssert.Contains("another computer",Headsets.Advice("Failure [INSTALL_FAILED_UPDATE_INCOMPATIBLE: Existing package signatures do not match]"));
            StringAssert.Contains("system library",Headsets.Advice("Failure [INSTALL_FAILED_MISSING_SHARED_LIBRARY: Supplement horizonos-supplement-hzplatformclientcore does not exist]"));
            Assert.IsNull(Headsets.Advice("Failure [INSTALL_FAILED_SOMETHING_NEW]"));
        }
        [Test] public void ConfigsBuildRealScenesToDistinctApks()
        {
            var configs=DeployConfig.All();
            // Titles name the games in the window; package ids keep each game's install (and saves) apart on a headset.
            CollectionAssert.AllItemsAreUnique(configs.Select(c=>c.Title));
            CollectionAssert.AllItemsAreUnique(configs.Select(c=>c.Package));
            foreach(var config in configs)
            {
                Assert.IsTrue(config.Quest || config.Pico,config.name+" builds for no platform");
                Assert.IsNotEmpty(config.ScenePaths,config.name+" has no scenes");
                foreach(var scene in config.ScenePaths) FileAssert.Exists(scene,config.name);
            }
            var apks=configs.SelectMany(c=>new[] { DevicePlatform.Quest,DevicePlatform.Pico }.Where(c.Supports).Select(c.ApkPath)).ToArray();
            CollectionAssert.AllItemsAreUnique(apks);
            var memory=DeployConfig.Find("Shape of Memory");
            Assert.IsNotNull(memory,"Shape of Memory config");
            // PicoFinal first (the build starts there), then at most the environment scene it loads additively by path.
            Assert.AreEqual("Assets/ShadowWorkshop/PicoFinal/Scenes/PicoFinal.unity",memory.ScenePaths.FirstOrDefault());
            CollectionAssert.IsSubsetOf(memory.ScenePaths,new[] { "Assets/ShadowWorkshop/PicoFinal/Scenes/PicoFinal.unity","Assets/ShadowWorkshop/PicoFinal/Scenes/PicoFinal_Environment.unity" });
            CollectionAssert.AllItemsAreUnique(memory.ScenePaths);
            Assert.AreEqual("com.metahackathon2026.shadow",memory.Package);
            Assert.AreEqual("Builds/ShapeOfMemory-Pico.apk",memory.ApkPath(DevicePlatform.Pico));
            // Its chapters are checked to be in this folder (ShapeOfMemory.Tests MemoryChaptersTests).
            Assert.AreEqual("Assets/ShadowWorkshop/Resources/ShadowArt/Torch2",memory.LevelFolder,"Shape of Memory starts at any Torch2 level");
            Assert.IsNotEmpty(memory.Levels);
            Assert.IsNotNull(memory.Icon,"Shape of Memory icon");
            Assert.AreEqual(memory.Icon.width,memory.Icon.height,"square icon");
            Assert.GreaterOrEqual(memory.Icon.width,512,"icon big enough for the store's 512");
        }
        // First in the window: every game with the Crystal Table menu, i.e. the project's build list starting at MainMenu.
        [Test] public void AllGamesComeFirstWithTheCrystalTable()
        {
            var all=DeployConfig.All().First();
            Assert.AreEqual("All games + Crystal Table",all.Title);
            Assert.AreSame(all,DeployConfig.Find("MetaHackathon2026"),"found by its asset name too (BuildRunner's command line)");
            Assert.AreEqual("Assets/MetaHackthone/Scenes/MainMenu.unity",all.ScenePaths.First());
            CollectionAssert.AreEqual(EditorBuildSettings.scenes.Where(s=>s.enabled).Select(s=>s.path),all.ScenePaths);
            Assert.AreEqual("com.metahackathon2026.collection",all.Package);
        }
        // Emberdeep and Hand Fleet build themselves (their own icons, quality and XR settings); Build and Run frames it.
        [Test] public void GamesWithTheirOwnBuildsAreInTheWindow()
        {
            var ember=DeployConfig.Find("Emberdeep");
            Assert.IsNotNull(ember,"Emberdeep config");
            Assert.IsTrue(ember.BuildsItself(DevicePlatform.Quest) && ember.BuildsItself(DevicePlatform.Pico));
            Assert.AreEqual("com.metahackathon2026.emberdeep",ember.Package);
            CollectionAssert.AreEqual(new[] { "Assets/FireRescue/Scenes/EmberdeepCamp.unity","Assets/FireRescue/Scenes/EmberdeepFireground.unity" },ember.ScenePaths);
            Assert.AreEqual("Builds/Emberdeep-Pico.apk",ember.ApkPath(DevicePlatform.Pico));
            Assert.IsNull(ember.BuildNote(DevicePlatform.Pico,true,false),"development builds need no note");
            StringAssert.Contains("Store build",ember.BuildNote(DevicePlatform.Pico,false,true));

            var fleet=DeployConfig.Find("Hand Fleet");
            Assert.IsNotNull(fleet,"Hand Fleet config");
            Assert.IsTrue(fleet.BuildsItself(DevicePlatform.Pico),"PICO: HandFleetPicoBuild (90 Hz, built from an empty scene)");
            Assert.IsFalse(fleet.BuildsItself(DevicePlatform.Quest),"Quest: the usual build");
            Assert.AreEqual("com.metahackathon2026.handfleet",fleet.Package);
            CollectionAssert.AreEqual(new[] { "Assets/HandFleet/Scenes/HandFleet.unity" },fleet.ScenePaths);
            Assert.AreEqual("Builds/HandFleet-Pico.apk",fleet.ApkPath(DevicePlatform.Pico),"the path HandFleetPicoBuild writes");
        }
        // Every game on the Crystal Table can also be built alone, under its own package id.
        [Test] public void EveryCrystalTableGameCanBeBuiltAlone()
        {
            var catalog=AssetDatabase.LoadAssetAtPath<ScriptableObject>("Assets/CrystalTable/Catalog/CrystalGameCatalog.asset");
            Assert.IsNotNull(catalog,"the Crystal Table catalog");
            var games=new SerializedObject(catalog).FindProperty("Games");
            Assert.Greater(games.arraySize,0);
            var alone=DeployConfig.All().Where(c=>c.Scenes.Length>0 || c.GetType()!=typeof(DeployConfig))
                .ToDictionary(c=>Path.GetFileNameWithoutExtension(c.ScenePaths.First()),c=>c);
            for(int i=0;i<games.arraySize;i++)
            {
                string scene=games.GetArrayElementAtIndex(i).FindPropertyRelative("Destination").stringValue;
                Assert.IsTrue(alone.ContainsKey(scene),"no Build and Run config starts at "+scene);
                Assert.AreNotEqual("com.metahackathon2026.collection",alone[scene].Package,scene);
            }
            var snap=DeployConfig.Find("SnapCar"); var tailor=DeployConfig.Find("Tiny Tailor");
            Assert.AreEqual("com.metahackathon2026.snapcar",snap.Package); Assert.AreEqual("Builds/SnapCar-Pico.apk",snap.ApkPath(DevicePlatform.Pico));
            Assert.AreEqual("com.metahackathon2026.tinytailor",tailor.Package); Assert.AreEqual("Builds/TinyTailor.apk",tailor.ApkPath(DevicePlatform.Quest));
            Assert.IsNotNull(tailor.Icon,"Tiny Tailor's own app icon");
        }
        [Test] public void ThePickedPlatformIsUsedUnlessTheGameLacksIt()
        {
            var config=ScriptableObject.CreateInstance<DeployConfig>();
            var before=BuildAndRun.Platform;
            try
            {
                BuildAndRun.Platform=DevicePlatform.Pico;
                Assert.AreEqual(DevicePlatform.Pico,BuildAndRun.PlatformFor(config,null));
                config.Pico=false;
                Assert.AreEqual(DevicePlatform.Quest,BuildAndRun.PlatformFor(config,null),"a Quest-only game builds for Quest");
                Assert.AreEqual("Meta Quest",DevicePlatform.Quest.Label()); Assert.AreEqual("PICO",DevicePlatform.Pico.Label());
            }
            finally { BuildAndRun.Platform=before; Object.DestroyImmediate(config); }
        }
        // The menu bar's own root is spelled MetaHackathon; nothing is left under the old spelling.
        [Test] public void NoMenuUnderTheOldSpelling()
        {
            var old=TypeCache.GetMethodsWithAttribute<MenuItem>().SelectMany(m=>m.GetCustomAttributes(typeof(MenuItem),false).Cast<MenuItem>())
                .Select(a=>a.menuItem).Where(p=>p.StartsWith("MetaHackthone/")).ToArray();
            CollectionAssert.IsEmpty(old);
        }
        [Test] public void BuildIconSwapsInAndBackOut()
        {
            string before=BuildRunner.DefaultIconPath();
            var icon=DeployConfig.Find("Shape of Memory").Icon;
            try
            {
                BuildRunner.SetDefaultIcon(icon);
                Assert.AreEqual(AssetDatabase.GetAssetPath(icon),BuildRunner.DefaultIconPath());
            }
            finally { BuildRunner.SetDefaultIcon(before==""?null:AssetDatabase.LoadAssetAtPath<Texture2D>(before)); }
            Assert.AreEqual(before,BuildRunner.DefaultIconPath());
        }
        [Test] public void LaunchArgumentsComeFromOverridesInTheEditor()
        {
            try
            {
                Assert.IsNull(LaunchArguments.Get("level"));
                LaunchArguments.Overrides["level"]="BonVoyage"; Assert.AreEqual("BonVoyage",LaunchArguments.Get("level"));
            }
            finally { LaunchArguments.Overrides.Clear(); }
        }
        // An APK is stale when it's missing, when game code recompiled after it, or when the level or what it uses changed.
        [Test] public void StaleBuildsAreNoticed()
        {
            var config=ScriptableObject.CreateInstance<DeployConfig>();
            config.ApkName="StaleTest"; config.LevelFolder="Assets/ShadowWorkshop/Resources/ShadowArt/Torch2";
            string apk=config.ApkPath(DevicePlatform.Quest);
            try
            {
                StringAssert.Contains("no StaleTest.apk",BuildRunner.Stale(config,DevicePlatform.Quest,""));
                Directory.CreateDirectory("Builds"); File.WriteAllText(apk,"");
                Assert.IsNull(BuildRunner.Stale(config,DevicePlatform.Quest,"Birthday"),"newer than everything");
                StringAssert.Contains("doesn't exist",BuildRunner.Stale(config,DevicePlatform.Quest,"NoSuchLevel"));
                File.SetLastWriteTime(apk,new System.DateTime(2001,1,1));
                StringAssert.Contains("code changed",BuildRunner.Stale(config,DevicePlatform.Quest,"Birthday"));
            }
            finally { File.Delete(apk); Object.DestroyImmediate(config); }
        }
        // DeployConfig.ExcludeResources: out of Resources for the build (same GUID, so references hold), then back, and the
        // holding folder goes with the last one. A listed path that doesn't exist is skipped.
        [Test] public void ExcludedResourcesLeaveForTheBuildAndComeBack()
        {
            const string root="Assets/BuildExcludeTest",path=root+"/Resources/BuildExcludeTest.txt";
            bool holdingBefore=AssetDatabase.IsValidFolder(BuildRunner.ExcludedFolder);
            var paths=new[] { root+"/Resources/Missing.txt",path };
            try
            {
                Directory.CreateDirectory(root+"/Resources"); File.WriteAllText(path,"excluded");
                AssetDatabase.Refresh(); string guid=AssetDatabase.AssetPathToGUID(path);
                Assert.IsNotEmpty(guid); Assert.IsNotNull(Resources.Load<TextAsset>("BuildExcludeTest"));

                BuildRunner.MoveOutOfResources(paths);
                Assert.AreEqual(BuildRunner.ExcludedFolder+"/1/BuildExcludeTest.txt",AssetDatabase.GUIDToAssetPath(guid));
                Assert.IsNull(Resources.Load<TextAsset>("BuildExcludeTest"),"out of every Resources folder");

                BuildRunner.PutBackInResources(paths);
                Assert.AreEqual(path,AssetDatabase.GUIDToAssetPath(guid));
                Assert.IsNotNull(Resources.Load<TextAsset>("BuildExcludeTest"));
                if(!holdingBefore) Assert.IsFalse(AssetDatabase.IsValidFolder(BuildRunner.ExcludedFolder),"the holding folder is removed when empty");
            }
            finally { BuildRunner.PutBackInResources(paths); AssetDatabase.DeleteAsset(root); }
        }
        // The exclusion runs after SnapCar's SceneryLodBuild, which regenerates a missing catalog (and rewrites its meshes).
        [Test] public void ExcludedResourcesLeaveAfterEveryOtherPreprocessor()
        {
            Assert.AreEqual(int.MaxValue,new BuildRunner.ExcludeResourcesStep().callbackOrder);
            Assert.Less(new SceneryLodBuild().callbackOrder,int.MaxValue);
        }
        // Shape of Memory's store builds: hands-only on PICO like 1.0.0, a version code above the last upload's, and SnapCar's
        // scenery catalog (about 230 MB of APK) kept out. A renamed or moved catalog would silently come back in.
        [Test] public void ShapeOfMemoryBuildsHandsOnlyWithoutSnapCarScenery()
        {
            var config=DeployConfig.Find("Shape of Memory");
            Assert.IsTrue(config.PicoHandsOnly);
            Assert.Greater(config.VersionCode,1);
            Assert.IsNotEmpty(config.ExcludeResources);
            foreach(var path in config.ExcludeResources)
                Assert.IsTrue(File.Exists(path) || Directory.Exists(path),path+" no longer exists: find what moved and update ExcludeResources");
        }
    }
}
