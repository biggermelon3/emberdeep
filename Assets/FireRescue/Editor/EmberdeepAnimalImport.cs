using UnityEditor;
using UnityEngine;

namespace FireRescue.Editor
{
    // The animals (owner 2026-12-05, Quirky Series v1.4: Sheep, Hog, Jackrabbit, Bear, Deer, Raccoon) in Art/Animals/<Kind>/:
    //   <Kind>.fbx             the LOD1 model (~1.8k triangles, 9 bones, the eye blend shapes), no clips;
    //   <Kind>_Animations.fbx  the 18 clips (10 frames each at 24 fps; EmberdeepAnimalMotion sets the playback speeds);
    //   T_<Kind>.png           the 16x4 colour palette, point sampled with no mips so the swatches never bleed;
    //   M_<Kind>.mat           Emberdeep/V2 Critter on that palette (the board's day grade, Plan chalk and camp night).
    // Generic rig with no avatar: EmberdeepSheepView plays the clips through a manual PlayableGraph on the domain clock.
    // Sounds dropped anywhere under Art/Animals/ (the kit's Voice / Alarm / Pet slots) import as mono, decompressed on load,
    // so EmberdeepSheepAudio can bake its variants from the samples, as it does for the sheep's bleat.
    public sealed class EmberdeepAnimalImport : AssetPostprocessor
    {
        public const string Folder="Assets/FireRescue/Art/Animals/";
        bool Ours=>assetPath.Replace('\\','/').StartsWith(Folder);
        void OnPreprocessModel()
        {
            if(!Ours)return;
            var model=(ModelImporter)assetImporter;
            bool clips=assetPath.EndsWith("_Animations.fbx");
            model.materialImportMode=ModelImporterMaterialImportMode.None;
            model.animationType=ModelImporterAnimationType.Generic;
            model.avatarSetup=ModelImporterAvatarSetup.NoAvatar;
            model.importAnimation=clips;
            model.importBlendShapes=!clips;
            model.importCameras=model.importLights=false;
            model.isReadable=false;
            model.meshCompression=ModelImporterMeshCompression.Off;
            model.animationCompression=ModelImporterAnimationCompression.Optimal;
        }
        void OnPreprocessTexture()
        {
            if(!Ours)return;
            var texture=(TextureImporter)assetImporter;
            texture.textureType=TextureImporterType.Default;texture.sRGBTexture=true;
            texture.mipmapEnabled=false;texture.filterMode=FilterMode.Point;texture.wrapMode=TextureWrapMode.Clamp;
            texture.textureCompression=TextureImporterCompression.Uncompressed;texture.npotScale=TextureImporterNPOTScale.None;
        }
        void OnPreprocessAudio()
        {
            if(!Ours)return;
            var audio=(AudioImporter)assetImporter;
            audio.forceToMono=true;audio.loadInBackground=false;
            var settings=audio.defaultSampleSettings;
            settings.loadType=AudioClipLoadType.DecompressOnLoad;settings.compressionFormat=AudioCompressionFormat.Vorbis;
            settings.quality=.7f;settings.preloadAudioData=true;
            audio.defaultSampleSettings=settings;
        }
    }
}
