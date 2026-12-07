using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace FireRescue.Editor
{
    // Makes Resources/EmberdeepAnimals (EmberdeepAnimalKit) and each animal's M_<Kind>.mat from Art/Animals
    // (EmberdeepAnimalImport). A rebuild keeps what a person set on the asset: the sound slots and Size.
    // Run: FireRescue.Editor.EmberdeepAnimalKitBuilder.Build() (no menu; the editor menus are kept to the overhaul's list).
    public static class EmberdeepAnimalKitBuilder
    {
        public const string KitPath="Assets/FireRescue/Resources/"+EmberdeepAnimalKit.ResourcePath+".asset";
        public const string SheepBleat="Assets/FireRescue/Resources/EmberdeepSheepBleat.ogg";
        static readonly Dictionary<EmberdeepAnimal,float> DefaultSize=new(){{EmberdeepAnimal.Bear,1.1f},{EmberdeepAnimal.Jackrabbit,.95f}};
        public static EmberdeepAnimalKit Build()
        {
            var kit=AssetDatabase.LoadAssetAtPath<EmberdeepAnimalKit>(KitPath);
            bool fresh=!kit;
            if(fresh)kit=ScriptableObject.CreateInstance<EmberdeepAnimalKit>();
            var old=new Dictionary<EmberdeepAnimal,EmberdeepAnimalKit.Kind>();
            if(kit.Kinds!=null)foreach(var k in kit.Kinds)if(k!=null)old[k.Animal]=k;
            var shader=Shader.Find("Emberdeep/V2 Critter");
            var kinds=new List<EmberdeepAnimalKit.Kind>();
            foreach(EmberdeepAnimal animal in System.Enum.GetValues(typeof(EmberdeepAnimal)))
            {
                string name=animal.ToString(),folder=EmberdeepAnimalImport.Folder+name+"/";
                var kind=new EmberdeepAnimalKit.Kind{Animal=animal,Model=AssetDatabase.LoadAssetAtPath<GameObject>(folder+name+".fbx")};
                var clips=new List<AnimationClip>();
                foreach(var o in AssetDatabase.LoadAllAssetsAtPath(folder+name+"_Animations.fbx"))
                    if(o is AnimationClip c && !c.name.StartsWith("__preview"))clips.Add(c);
                clips.Sort((a,b)=>string.CompareOrdinal(a.name,b.name));
                kind.Clips=clips.ToArray();
                string materialPath=folder+"M_"+name+".mat";
                var material=AssetDatabase.LoadAssetAtPath<Material>(materialPath);
                if(!material){material=new Material(shader){name="M_"+name};AssetDatabase.CreateAsset(material,materialPath);}
                if(material.shader!=shader)material.shader=shader;
                material.SetTexture("_BaseMap",AssetDatabase.LoadAssetAtPath<Texture2D>(folder+"T_"+name+".png"));
                EditorUtility.SetDirty(material);
                kind.Material=material;
                if(old.TryGetValue(animal,out var before)){kind.Size=before.Size;kind.Voice=before.Voice;kind.Alarm=before.Alarm;kind.Pet=before.Pet;}
                else
                {
                    kind.Size=DefaultSize.TryGetValue(animal,out float size)?size:1;
                    // Recorded calls (2026-12-05, Docs/Emberdeep/AnimalSounds.md): the sheep's CC0 bleat, the others' <Kind>_Call.wav.
                    kind.Voice=AssetDatabase.LoadAssetAtPath<AudioClip>(animal==EmberdeepAnimal.Sheep?SheepBleat:folder+name+"_Call.wav");
                }
                if(!kind.Model || kind.Clips.Length==0)Debug.LogWarning("EMBERDEEP_ANIMALS "+name+": model or clips missing under "+folder);
                kinds.Add(kind);
            }
            kit.Kinds=kinds.ToArray();
            if(fresh)AssetDatabase.CreateAsset(kit,KitPath);else EditorUtility.SetDirty(kit);
            AssetDatabase.SaveAssets();
            return kit;
        }
    }
}
