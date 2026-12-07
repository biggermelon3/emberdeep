using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace PhysicalAssembly.Editor
{
    public enum DevicePlatform { Quest, Pico }

    public static class DevicePlatformNames
    {
        // What the window and the toolbar call each platform.
        public static string Label(this DevicePlatform platform)=>platform==DevicePlatform.Quest?"Meta Quest":"PICO";
    }

    // One game that Build and Run can put on a headset: its scenes, the package id and name it installs under, and the
    // platforms it builds for. Any asset of this type shows up in the window, wherever it lives. A game whose APK needs more
    // than these fields is a subclass that builds itself (EmberdeepBuildConfig, HandFleetBuildConfig).
    [CreateAssetMenu(menuName="MetaHackathon/Build and Run config",fileName="Build config")]
    public class DeployConfig : ScriptableObject
    {
        [Tooltip("Name in the Build and Run window and the toolbar. Empty: the asset's name.")] public string Label="";
        [Tooltip("Empty: the enabled scenes of the project's build list, in order.")] public SceneAsset[] Scenes=new SceneAsset[0];
        [Tooltip("Empty: the project's package id. A separate id installs next to the other games.")] public string PackageId="";
        [Tooltip("Empty: the project's product name. Shown under the app icon on the headset.")] public string ProductName="";
        [Tooltip("APK file name in Builds/, without .apk. Pico builds add -Pico. Empty: the asset's name.")] public string ApkName="";
        [Tooltip("App icon for this game's builds only: square, 1024 px, opaque. Unity scales it for the launcher. Empty: the project's default icon.")]
        public Texture2D Icon;
        [Tooltip("Version name (Android versionName) for this game's builds only, e.g. 1.0.0. Empty: the project's Player Settings > Version.")]
        public string Version="";
        [Tooltip("Version code (Android versionCode) for this game's builds only. A store takes an update only when it's higher than the last upload's. 0: the project's Player Settings > Bundle Version Code.")]
        public int VersionCode;
        [Tooltip("Permissions kept out of this game's APKs even when Unity or a package declares them (Unity adds RECORD_AUDIO whenever any player code uses Microphone, and asks for it at first launch). e.g. android.permission.RECORD_AUDIO")]
        public string[] RemovePermissions=new string[0];
        public bool Quest=true,Pico=true;
        [Tooltip("Pico: also turn on look-and-pinch input (OpenXR Eye Gaze Interaction and PICO eye tracking, which adds the eye tracking permission). For a game that uses it. The declaration makes the PICO system show an eye tracking prompt at launch, and a headset without eye tracking (PICO 4 Ultra) never gives a gaze, so leave it off unless the target headset has it.")]
        public bool PicoEyeGaze;
        [Tooltip("Pico: declare hands-only input (PICO hand tracking support Hands Only, no \"controller\" entry in the manifest) for a game played without controllers. Off: controllers and hands, which the collection's controller gate needs.")]
        public bool PicoHandsOnly;
        [Tooltip("Assets or folders under a Resources folder that this game never loads. Unity puts every Resources folder, and everything it references, in every APK, so this game's builds move these out of Resources and put them back afterwards. e.g. Assets/MetaHackthone/Resources/SceneryDetailCatalog.asset (SnapCar's scenery meshes, about 230 MB of APK).")]
        public string[] ExcludeResources=new string[0];
        [Tooltip("Folder of level assets the game can start at. Build and Run passes the picked one's file name as the launch argument \"level\" (LaunchArguments). Empty: no level picker.")]
        public string LevelFolder="";
        [Tooltip("Position in the window's list.")] public int Order;

        public string Title=>Label!=""?Label:name;
        public string[] Levels=>LevelFolder!="" && Directory.Exists(LevelFolder)?Directory.GetFiles(LevelFolder,"*.asset").Select(Path.GetFileNameWithoutExtension).OrderBy(n=>n).ToArray():new string[0];
        public string LevelPath(string level)=>LevelFolder+"/"+level+".asset";

        public bool Supports(DevicePlatform platform)=>platform==DevicePlatform.Quest?Quest:Pico;
        public virtual string[] ScenePaths=>Scenes.Length==0?EditorBuildSettings.scenes.Where(s=>s.enabled).Select(s=>s.path).ToArray():Scenes.Where(s=>s).Select(AssetDatabase.GetAssetPath).ToArray();
        public virtual string Package=>PackageId!=""?PackageId:PlayerSettings.GetApplicationIdentifier(NamedBuildTarget.Android);
        public virtual string Product=>ProductName!=""?ProductName:PlayerSettings.productName;
        // The version name the APK carries, for its build record.
        public virtual string VersionName=>Version!=""?Version:PlayerSettings.bundleVersion;
        public string ApkPath(DevicePlatform platform)=>BuildRunner.ApkPath(ApkName!=""?ApkName:name,platform);

        // A game whose APK needs more than the fields above (its own icons, quality settings or XR features) builds itself
        // for that platform: it changes what it needs and puts it all back, even when the build fails. BuildRunner still
        // checks the editor, clears the old APK, writes the build record and logs the result.
        public virtual bool BuildsItself(DevicePlatform platform)=>false;
        public virtual BuildReport BuildItself(DevicePlatform platform,string apk,bool development,bool clean)=>
            throw new NotSupportedException($"{name} has no build of its own.");
        // A line under the window's build options about what they do for this game; null adds nothing.
        public virtual string BuildNote(DevicePlatform platform,bool development,bool clean)=>null;

        public static DeployConfig[] All()=>AssetDatabase.FindAssets("t:"+nameof(DeployConfig)).Select(AssetDatabase.GUIDToAssetPath)
            .Select(AssetDatabase.LoadAssetAtPath<DeployConfig>).Where(c=>c).OrderBy(c=>c.Order).ThenBy(c=>c.Title).ToArray();
        public static DeployConfig Find(string name)=>All().FirstOrDefault(c=>string.Equals(c.name,name,StringComparison.OrdinalIgnoreCase)
            || string.Equals(c.Title,name,StringComparison.OrdinalIgnoreCase));
    }
}
