using System.Collections.Generic;
using UnityEngine;

namespace FireRescue
{
    // The campaign (LEVELDATA 2026-12-05): the Emberdeep levels in the order they are played. The one the game plays is
    // Resources/EmberdeepLevelOrder (loaded at runtime, so it and every level it lists go into the build); the gym and tests
    // can play another (EmberdeepLevels.OrderOverride). Position is order only: the first level is unlocked, clearing one
    // unlocks the next, and the camp's finale follows the last. Docs/Emberdeep/LevelData.md.
    public sealed class EmberdeepLevelOrder : ScriptableObject
    {
        public const string ResourceName="EmberdeepLevelOrder";
        public List<EmberdeepLevelAsset> Levels=new List<EmberdeepLevelAsset>();

        static EmberdeepLevelOrder loaded;
        public static EmberdeepLevelOrder Default
        {
            get
            {
                if(!loaded){loaded=Resources.Load<EmberdeepLevelOrder>(ResourceName);EmberdeepLevels.Invalidate();}
                return loaded;
            }
        }
        void OnValidate()=>EmberdeepLevels.Invalidate();
        // The runtime levels in order (each asset's cached Level); a missing entry is skipped with an error.
        public EmberdeepLevel[] BuildCampaign()
        {
            var list=new List<EmberdeepLevel>(Levels.Count);
            foreach(var asset in Levels)
            {
                if(!asset){Debug.LogError($"Emberdeep level order {name}: an empty slot");continue;}
                list.Add(asset.Level);
            }
            return list.ToArray();
        }
        public int IndexOf(string id){for(int i=0;i<Levels.Count;i++)if(Levels[i] && Levels[i].Id==id)return i;return -1;}
        public EmberdeepLevelAsset Find(string id){int i=IndexOf(id);return i>=0?Levels[i]:null;}
        // Order problems for the gym: empty slots, duplicate ids, a level that does not validate.
        public List<string> Validate()
        {
            var problems=new List<string>();var ids=new HashSet<string>();
            if(Levels.Count==0)problems.Add("no levels");
            for(int i=0;i<Levels.Count;i++)
            {
                var a=Levels[i];if(!a){problems.Add($"slot {i}: empty");continue;}
                if(!ids.Add(a.Id??""))problems.Add($"slot {i}: id {a.Id} twice");
                foreach(var p in a.Validate())problems.Add($"slot {i} {a.NameEn}: {p}");
            }
            return problems;
        }
    }
}
