using UnityEngine;

namespace FireRescue
{
    // The showcase has its own two-scene route and keeps the expedition in memory
    // while visiting camp. No other game mode is part of this session.
    public static class EmberdeepSession
    {
        public const string CampScene="EmberdeepCamp", FireScene="EmberdeepFireground";
        // Optional playtest switch: every spell owned from the first level. Off by
        // default so spells, crystals and their lessons arrive one purchase at a time.
        public static bool PlaytestAllSpells=false;
        public static FireRun Run { get; private set; } = Fresh();
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void NewExpedition()
        {
            victoryCredits=false;
            Run=Fresh();
        }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetSaveCheck()=>restoreChecked=false;
        // What an app relaunch does to the session (tests, the gym): a fresh run, and the next camp reads the save again.
        public static void Relaunch(){NewExpedition();restoreChecked=false;}
        // As if the save had been read already this launch (the PlayMode suite: a camp never picks up a save another test
        // wrote unless the test calls Relaunch).
        public static void SkipSavedRestore()=>restoreChecked=true;
        // The session's run saves itself at the campaign's boundaries (FireRun.CampaignChanged: a level laid out, results, a
        // purchase), in Play only (EditMode tests never write the save). LEVELDATA 2026-12-05, owner item 8.
        static FireRun Fresh()
        {
            var run=new FireRun(goddessTutorial:true){PlaytestAllSpells=PlaytestAllSpells};
            run.CampaignChanged+=()=>{if(run==Run && Application.isPlaying)EmberdeepSave.Write(run);};
            return run;
        }
        // The camp's NEW GAME: a new campaign, and the saved one is gone (CONTINUE stays away until the next boundary).
        public static void StartOver(){NewExpedition();EmberdeepSave.Delete();}
        // The level gym's Play this level (editor: FireRescue.LevelTools EmberdeepGymPlay, Docs/Emberdeep/LevelGym.md): the
        // fireground opens straight into PlaytestLevel's Plan at campaign slot PlaytestStage (FireRun.StartPlaytest) instead
        // of the campaign, and for the rest of that Play session the campaign saves to a scratch file, never the
        // designer's own. Set before Play; taken once, by the fireground's start. EndPlaytest when Play stops.
        public static EmberdeepLevel PlaytestLevel;
        public static int PlaytestStage;
        public static bool Playtesting {get;private set;}
        static bool playtestSave;
        public static string PlaytestSavePath=>System.IO.Path.Combine(Application.temporaryCachePath,"emberdeep-gym-campaign.json");
        internal static bool TakePlaytest(FireRun run)
        {
            var level=PlaytestLevel;PlaytestLevel=null;
            if(level==null || run==null)return false;
            Playtesting=true;restoreChecked=true; // a camp visited from the playtest never reads the designer's save
            if(string.IsNullOrEmpty(EmberdeepSave.PathOverride)){EmberdeepSave.PathOverride=PlaytestSavePath;playtestSave=true;}
            return run.StartPlaytest(level,PlaytestStage);
        }
        public static void EndPlaytest()
        {
            PlaytestLevel=null;Playtesting=false;
            if(!playtestSave)return;
            playtestSave=false;EmberdeepSave.Delete();EmberdeepSave.PathOverride=null;
        }
        // Once per app launch, before the camp builds its menu: a fresh session run takes the campaign saved on disk, so
        // CONTINUE shows after a relaunch (EmberdeepCamp). A run that already has progress (back from the fireground) keeps
        // its own. True when a save was read in.
        static bool restoreChecked;
        public static bool RestoreSaved()
        {
            if(restoreChecked)return false;
            restoreChecked=true;
            if(Run.Phase!=FirePhase.Ready || Run.Trees.Length>0 || !EmberdeepSave.TryRead(out var state))return false;
            Run.RestoreCampaign(state);
            EmberdeepTimeOfDay.LastPlayedStage=Run.Stage; // the camp's sky shows the level the campaign is at
            return true;
        }
        // The last level won (FireRescueGame.Screens.VictoryCredits): the camp plays the night finale, then the credits as
        // FOREST SAVED (LoopSpec §9, EmberdeepCamp.Finale.cs). Taken once, by the camp that opens next.
        static bool victoryCredits;
        internal static void RequestVictoryCredits()=>victoryCredits=true;
        internal static bool TakeVictoryCredits()
        {
            bool requested=victoryCredits;
            victoryCredits=false;
            return requested;
        }
        // The camp's CONTINUE never lands on a results screen (owner's playtest 2026-12-05, C1; LoopSpec §11b). A run left
        // between levels comes back on the level select, the focused level laid out in Plan behind the carousel
        // (FireRescueGame.ResumeRun): cleared -> the next level (as the results' NEXT); the game won -> the first level under
        // three stars, else the last; lost -> that level. -1: the run resumes as it is (Plan, or a fight left by the pause
        // menu's CAMP).
        public static int ContinueLevel(FireRun run)
        {
            if(run==null || run.StageCount<=0)return -1;
            int last=run.StageCount-1;
            switch(run.Phase)
            {
                case FirePhase.Cleared:return Mathf.Clamp(run.Stage+1,0,last);
                case FirePhase.Lost:return Mathf.Clamp(run.Stage,0,last);
                case FirePhase.Won:
                    for(int i=0;i<=last && i<run.IncidentStars.Length;i++)if(run.IncidentStars[i]<3)return i;
                    return last;
                default:return -1;
            }
        }
#if UNITY_EDITOR
        public static void BeginEquipmentTestRun()=>Run=new FireRun();
#endif
        // Where "quit" goes. Unset (the standalone app) it closes the app; the mini-game collection sets it so
        // quitting Emberdeep returns to the collection menu instead.
        public static System.Action QuitHandler;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetQuitHandler()=>QuitHandler=null;
        public static void Quit(){if(QuitHandler!=null)QuitHandler();else Application.Quit();}
    }
}
