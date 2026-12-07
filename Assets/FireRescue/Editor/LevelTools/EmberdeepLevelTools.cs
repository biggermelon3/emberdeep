using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace FireRescue
{
    // Edit-mode level tools for the gym (LEVELDATA 2026-12-05; Docs/Emberdeep/LevelData.md "API for the gym"). Editor only
    // (assembly FireRescue.LevelTools, which the EditMode tests reference too): build a level's board or run from an asset
    // without Play mode, save, create, and the level bot (EmberdeepLevelBot: play, nine players, water paths, MeasurePar).
    public static class EmberdeepLevelTools
    {
        public const string LevelFolder="Assets/FireRescue/Levels";
        public const string OrderPath="Assets/FireRescue/Resources/"+EmberdeepLevelOrder.ResourceName+".asset";

        // The level's board as the game builds it (tiles with kinds, flags and lifts, fords, decor slots, vane).
        public static EmberdeepHexBoard BuildBoard(EmberdeepLevelAsset asset)=>EmberdeepHexBoard.For(asset.ToLevel());
        // A fresh run of the level in its Plan phase: trees, grass, cabins, sheep and the tray built, nothing ticking. stage:
        // the campaign slot it plays at (rewards and unlocks only); default its own slot, else 0. Tick it (FireRun.Tick /
        // EmberdeepLevelBot.StartFight) to scrub the fire.
        public static FireRun BuildRun(EmberdeepLevelAsset asset,int stage=-1)
        {
            if(stage<0)stage=Mathf.Max(0,EmberdeepLevels.IndexOf(asset.Id));
            return EmberdeepLevelBot.Load(stage,asset.ToLevel());
        }
        // One plain bot player on the asset (no scene): the level gate's "reasonable player".
        public static EmberdeepLevelBot.Result PlayBot(EmberdeepLevelAsset asset,EmberdeepLevelBot bot=null,int stage=-1)
        {
            var run=BuildRun(asset,stage);bot??=new EmberdeepLevelBot();return bot.Play(run,run.Level);
        }
        // The LV2 rule's par for the asset at its slot (~40 bot runs; see EmberdeepLevelBot.Par.cs).
        public static EmberdeepLevelBot.ParMeasure MeasurePar(EmberdeepLevelAsset asset,int stage=-1,int[] coins=null)
        {
            if(stage<0)stage=Mathf.Max(0,EmberdeepLevels.IndexOf(asset.Id));
            return EmberdeepLevelBot.MeasurePar(stage,asset.ToLevel(),coins);
        }

        // Writes an edited level (or order) to disk and drops the cached runtime levels.
        public static void Save(EmberdeepLevelAsset asset)
        {
            asset.Invalidate();EditorUtility.SetDirty(asset);AssetDatabase.SaveAssetIfDirty(asset);
        }
        public static void Save(EmberdeepLevelOrder order)
        {
            EmberdeepLevels.Invalidate();EditorUtility.SetDirty(order);AssetDatabase.SaveAssetIfDirty(order);
        }
        public static EmberdeepLevelOrder Order=>AssetDatabase.LoadAssetAtPath<EmberdeepLevelOrder>(OrderPath);
        // A new level asset in LevelFolder (fileName without extension): a copy of from (a new id), else a small starter
        // board (a 6-column grove, two fires, two sheep, a generated border and heights). Not added to the order.
        public static EmberdeepLevelAsset Create(string fileName,string id,EmberdeepLevelAsset from=null)
        {
            var asset=from?Object.Instantiate(from):ScriptableObject.CreateInstance<EmberdeepLevelAsset>();
            asset.Id=id;
            if(!from)
            {
                asset.NameEn=id.ToUpperInvariant().Replace('-',' ');asset.ChipEn="NEW";
                asset.ImportMap(new[]{"    S   S    ","   T   T   T "," T   F   T   ","   T   T   F "," T   T   T   "},0);
                asset.AutoBorder();asset.AutoHeights();
                asset.BurnLimit=3;asset.Par=60;
            }
            asset.Invalidate();
            if(!AssetDatabase.IsValidFolder(LevelFolder))AssetDatabase.CreateFolder("Assets/FireRescue","Levels");
            string path=AssetDatabase.GenerateUniqueAssetPath(LevelFolder+"/"+fileName+".asset");
            AssetDatabase.CreateAsset(asset,path);AssetDatabase.SaveAssets();
            return asset;
        }
        // Every level asset in the project (in or out of the order).
        public static List<EmberdeepLevelAsset> AllLevels()
        {
            var list=new List<EmberdeepLevelAsset>();
            foreach(var guid in AssetDatabase.FindAssets("t:"+nameof(EmberdeepLevelAsset)))
            {
                var a=AssetDatabase.LoadAssetAtPath<EmberdeepLevelAsset>(AssetDatabase.GUIDToAssetPath(guid));if(a)list.Add(a);
            }
            return list;
        }
    }
}
