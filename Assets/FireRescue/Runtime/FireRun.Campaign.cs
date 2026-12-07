using System;
using System.Collections.Generic;
using UnityEngine;

namespace FireRescue
{
    // LoopSpec §11b / owner item 8 (LEVELDATA 2026-12-05): the campaign survives a relaunch. FireRun stays pure (the bot and
    // tests never touch the disk): it raises CampaignChanged at the campaign's boundaries (a level laid out in Plan, a level
    // cleared, won or lost, an upgrade bought) and EmberdeepSession writes the session run's state to disk (EmberdeepSave).
    // Never mid-fight. Progress is kept by level id, so the gym can reorder or add levels under a save.
    public sealed partial class FireRun
    {
        public event Action CampaignChanged;
        void CampaignBoundary()=>CampaignChanged?.Invoke();
        // Read back from disk (RestoreCampaign): coins, upgrades and stars are there, the board is not. The fireground lays
        // out the level CONTINUE lands on (FireRescueGame.ResumeRun); the next StartStage clears it.
        public bool Restored {get;private set;}

        // The campaign as saved: by level id, what CONTINUE needs (the level and how it was left), the economy, upgrades and
        // the finale's flock. Levels past the campaign (none today) are not kept.
        public EmberdeepCampaignState CaptureCampaign()
        {
            var s=new EmberdeepCampaignState{Version=EmberdeepCampaignState.CurrentVersion,
                Level=StageLevel!=null?StageLevel.Id:"",
                Resume=Phase==FirePhase.Cleared?EmberdeepCampaignState.Next:Phase==FirePhase.Won?EmberdeepCampaignState.Won:EmberdeepCampaignState.At,
                Coins=Coins,Score=Score,Rescued=Rescued,BestCombo=BestCombo,
                Gem=MagicLevel,Pump=PumpLevel,Refill=RefillLevel,Slot=SlotLevel,Tower=TowerLevel,PalmLearned=PalmTutorialComplete};
            for(int i=0;i<LearnedActions.Length;i++)if(LearnedActions[i])s.Learned.Add(i);
            var stars=IncidentStars;
            for(int i=0;i<StageCount;i++)
            {
                var level=EmberdeepLevels.For(i);if(level==null || string.IsNullOrEmpty(level.Id))continue;
                int st=i<stars.Length?stars[i]:0,sheep=SheepSavedAt(i);
                if(st>0 || sheep>0)s.Levels.Add(new EmberdeepCampaignState.LevelRecord{Id=level.Id,Stars=st,Sheep=sheep});
            }
            return s;
        }
        // A fresh campaign (Restart) with the saved state put back: stars and sheep onto the levels' current slots (ids the
        // campaign no longer has are dropped), the run at the saved level, Phase as ContinueLevel reads it: next -> Cleared,
        // won -> Won (the last level; elsewhere Cleared), at -> Lost ("that level"). Values out of range are clamped.
        public void RestoreCampaign(EmberdeepCampaignState s)
        {
            if(s==null)return;
            Restart();
            Coins=Mathf.Max(0,s.Coins);Score=Mathf.Max(0,s.Score);Rescued=Mathf.Max(0,s.Rescued);BestCombo=Mathf.Max(0,s.BestCombo);
            MagicLevel=Mathf.Clamp(s.Gem,0,4);PumpLevel=Mathf.Clamp(s.Pump,0,PumpLevels);RefillLevel=Mathf.Clamp(s.Refill,0,RefillLevels);
            SlotLevel=Mathf.Clamp(s.Slot,0,SlotLevels);TowerLevel=Mathf.Clamp(s.Tower,0,TowerLevels);
            if(s.PalmLearned)PalmTutorialComplete=true;
            if(s.Learned!=null)foreach(int a in s.Learned)if(a>=0 && a<LearnedActions.Length)LearnedActions[a]=true;
            var stars=IncidentStars;
            if(s.Levels!=null)foreach(var r in s.Levels)
            {
                int i=EmberdeepLevels.IndexOf(r.Id);if(i<0 || i>=stars.Length)continue;
                stars[i]=Mathf.Clamp(r.Stars,0,3);
                if(r.Sheep>0){if(sheepSaved.Length<=i)Array.Resize(ref sheepSaved,Mathf.Max(i+1,StageCount));sheepSaved[i]=r.Sheep;}
            }
            int at=EmberdeepLevels.IndexOf(s.Level);
            Stage=at>=0?at:0;
            if(at<0 || !StageUnlocked(Stage))Stage=HighestUnlockedStage;
            Phase=at>=0 && s.Resume==EmberdeepCampaignState.Next?FirePhase.Cleared
                :at>=0 && s.Resume==EmberdeepCampaignState.Won?(Stage==StageCount-1?FirePhase.Won:FirePhase.Cleared)
                :FirePhase.Lost;
            if(Phase==FirePhase.Cleared && IncidentStars[Stage]<=0)Phase=FirePhase.Lost; // "next" needs the level cleared
            MagicWater=MagicCapacity;
            Restored=true;version++;
        }
    }

    // The campaign on disk (EmberdeepSave; JSON). Version 1 (2026-12-05). A missing, unreadable or newer file is no save:
    // the camp shows NEW GAME only.
    [Serializable]
    public sealed class EmberdeepCampaignState
    {
        public const int CurrentVersion=1;
        public const string Next="next",Won="won",At="at";
        public int Version;
        // The level the campaign is at (id) and how it was left: "next" (cleared it: CONTINUE opens the next level), "won"
        // (the last level won: the first level under three stars, else the last), "at" (open this level).
        public string Level="",Resume=At;
        public int Coins,Score,Rescued,BestCombo;
        // Upgrades: GEM (MagicLevel), PUMP, REFILL, SLOT, TOWER.
        public int Gem,Pump,Refill,Slot,Tower;
        public bool PalmLearned;
        public List<int> Learned=new List<int>();
        public List<LevelRecord> Levels=new List<LevelRecord>();
        [Serializable]
        public sealed class LevelRecord {public string Id="";public int Stars,Sheep;}
    }
}
