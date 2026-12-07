using PhysicalAssembly.Editor;
using UnityEditor.Build.Reporting;

namespace FireRescue.Editor
{
    // Emberdeep alone in Build and Run. Its APK carries its own icons, render pipeline, localization content, version code
    // and PICO hand interaction, so FireRescueBuilder.BuildShowcase builds it and puts every setting back. A clean release
    // build is the store build: a clean cache, the scene audit and a manifest next to the APK.
    public sealed class EmberdeepBuildConfig : DeployConfig
    {
        public override string[] ScenePaths=>FireRescueBuilder.ShowcaseScenes;
        public override string Package=>FireRescueBuilder.ShowcasePackageId;
        public override string Product=>"Emberdeep";
        public override string VersionName=>FireRescueBuilder.ShowcaseVersion;

        public override bool BuildsItself(DevicePlatform platform)=>true;
        public override BuildReport BuildItself(DevicePlatform platform,string apk,bool development,bool clean)=>
            FireRescueBuilder.BuildShowcase(platform==DevicePlatform.Pico,apk,development,StoreBuild(development,clean));
        public override string BuildNote(DevicePlatform platform,bool development,bool clean)=>
            StoreBuild(development,clean)?"Store build: clean, with the scene audit and a manifest next to the APK."
            :development?null:"With Clean build on, this is the store build (scene audit and manifest).";
        static bool StoreBuild(bool development,bool clean)=>!development && clean;
    }
}
