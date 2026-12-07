using System;
using System.IO;
using UnityEngine;

namespace FireRescue
{
    // The Emberdeep campaign on disk (owner item 8, LEVELDATA 2026-12-05): one JSON file in Application.persistentDataPath
    // (EmberdeepCampaignState, versioned). Written by EmberdeepSession at the campaign's boundaries (FireRun.CampaignChanged:
    // a level laid out, results, a purchase), read once per app launch by the camp (EmberdeepSession.RestoreSaved), deleted
    // by NEW GAME. A missing, unreadable or newer file reads as no save: never an exception. Settings and the hint keys
    // stay in PlayerPrefs. Tests point PathOverride at a scratch file (EmberdeepPlayTestDefaults), so they never touch the
    // editor's own campaign.
    public static class EmberdeepSave
    {
        public const string FileName="emberdeep-campaign.json";
        public static string PathOverride;
        public static string FilePath=>string.IsNullOrEmpty(PathOverride)?Path.Combine(Application.persistentDataPath,FileName):PathOverride;
        public static bool Exists=>File.Exists(FilePath);
        public static bool Write(FireRun run)=>run!=null && Write(run.CaptureCampaign());
        public static bool Write(EmberdeepCampaignState state)
        {
            string path=FilePath,temp=path+".tmp";
            try
            {
                var dir=Path.GetDirectoryName(path);if(!string.IsNullOrEmpty(dir))Directory.CreateDirectory(dir);
                File.WriteAllText(temp,JsonUtility.ToJson(state,true));
                if(File.Exists(path))File.Delete(path);
                File.Move(temp,path);
                return true;
            }
            catch(Exception e) when(e is IOException || e is UnauthorizedAccessException)
            {Debug.LogWarning($"Emberdeep: the campaign was not saved ({e.Message})");return false;}
        }
        // The saved campaign, or false (no file, unreadable, or written by a newer version).
        public static bool TryRead(out EmberdeepCampaignState state)
        {
            state=null;
            string path=FilePath;
            try
            {
                if(!File.Exists(path))return false;
                state=JsonUtility.FromJson<EmberdeepCampaignState>(File.ReadAllText(path));
            }
            catch(Exception e){Debug.LogWarning($"Emberdeep: the saved campaign could not be read ({e.Message}); NEW GAME only");state=null;return false;}
            if(state==null || state.Version<1 || state.Version>EmberdeepCampaignState.CurrentVersion)
            {Debug.LogWarning($"Emberdeep: the saved campaign is not one this version reads ({(state==null?"empty":"version "+state.Version)}); NEW GAME only");state=null;return false;}
            return true;
        }
        public static void Delete()
        {
            try{if(File.Exists(FilePath))File.Delete(FilePath);}
            catch(Exception e) when(e is IOException || e is UnauthorizedAccessException){Debug.LogWarning($"Emberdeep: the saved campaign could not be deleted ({e.Message})");}
        }
    }
}
