using UnityEngine;

namespace FireRescue
{
    // LoopSpec §7 slim progression and the §11b level select, kept apart from the board sim in FireRun.cs.
    // Gem: GODDESS HAND levels (MagicLevel, FireRun.Magic). Pump: strike water per level here. REFILL (2026-12-03): the
    // gem's passive refill rate and wait per level (EmberdeepWaterTuning.Refill*), the pump's rival path at the same prices.
    // Piece slot and tower radius tiles arrive with L3.
    public sealed partial class FireRun
    {
        public const int PumpLevels=3;
        public const float PumpWaterPerLevel=1,PumpBeatWaterPerLevel=1.5f;
        static readonly int[] PumpPrices={60,140,260};
        public int PumpLevel {get;private set;}
        public int PumpUpgradeCost=>PumpLevel<PumpLevels?PumpPrices[PumpLevel]:0;
        public bool CanUpgradePump=>GemMode && InSupply && !Supply.Locked && !NeedsMagicUpgrade && PumpUpgradeCost>0 && Coins>=PumpUpgradeCost;
        public float PumpStrikeWater=>EmberdeepWaterTuning.StrikeWater+PumpLevel*PumpWaterPerLevel;
        public float PumpBeatWater=>EmberdeepWaterTuning.OnBeatWater+PumpLevel*PumpBeatWaterPerLevel;
        public float PumpStrikeUnits(bool onBeat)=>onBeat?PumpBeatWater:PumpStrikeWater;
        public bool BuyPumpUpgrade()
        {
            if(!CanUpgradePump)return false;
            Coins-=PumpUpgradeCost;PumpLevel++;CampaignBoundary();return true;
        }
        public const int RefillLevels=3;
        public int RefillLevel {get;private set;}
        public int RefillUpgradeCost=>RefillLevel<RefillLevels?EmberdeepWaterTuning.RefillPrices[RefillLevel]:0;
        public bool CanUpgradeRefill=>GemMode && InSupply && !Supply.Locked && !NeedsMagicUpgrade && RefillUpgradeCost>0 && Coins>=RefillUpgradeCost;
        // Passive refill (gem units/s) and the wait after spraying before it starts, at a REFILL level (fireground gem).
        public static float RefillRateAt(int level)=>EmberdeepWaterTuning.RefillPerSecond[Mathf.Clamp(level,0,RefillLevels)];
        public static float RefillDelayAt(int level)=>EmberdeepWaterTuning.RefillDelaySeconds[Mathf.Clamp(level,0,RefillLevels)];
        public bool BuyRefillUpgrade()
        {
            if(!CanUpgradeRefill)return false;
            Coins-=RefillUpgradeCost;RefillLevel++;CampaignBoundary();return true;
        }
        // A new expedition (Restart) starts both water paths over, like the gem, slot and tower. Before 2026-12-03 Restart
        // left PumpLevel alone (an oversight: every other upgrade reset there).
        void ResetWaterUpgrades(){PumpLevel=RefillLevel=0;}

        // Every stage up to the furthest one reached, plus the one after any cleared stage.
        public int HighestUnlockedStage
        {
            get
            {
                int best=Stage;
                for(int i=0;i<IncidentStars.Length && i<StageCount;i++)if(IncidentStars[i]>0)best=Mathf.Max(best,i+1);
                return Mathf.Clamp(best,0,StageCount-1);
            }
        }
        public bool StageUnlocked(int stage)=>stage>=0 && stage<StageCount && stage<=HighestUnlockedStage;
        public bool CanSelectStage(int stage)=>GoddessTutorial && StageUnlocked(stage) && !NeedsMagicUpgrade && !Supply.Locked
            && (Phase==FirePhase.Ready || Phase==FirePhase.Cleared || Phase==FirePhase.Won || Phase==FirePhase.Lost
                || Phase==FirePhase.Preparing && CountdownRemaining<0);
        // Level select: lays out the chosen stage in its Plan phase. Earnings and upgrades carry over, as in a replay.
        public bool SelectStage(int stage,bool prepare=true)
        {
            if(!CanSelectStage(stage))return false;
            EvacuateSafeAnimals();
            Stage=stage;Phase=FirePhase.Ready;
            return StartStage(prepare);
        }
        // The level gym's Play this level (EmberdeepSession.TakePlaytest): lays out `level` at campaign slot `stage` in its
        // Plan, whatever is unlocked. LevelOverride stays set, so RESTART LEVEL (RetryStage) and NEXT build it again; the gym
        // puts the edited level in LevelOverride before a restart.
        public bool StartPlaytest(EmberdeepLevel level,int stage)
        {
            if(level==null || !GoddessTutorial)return false;
            EvacuateSafeAnimals();
            LevelOverride=level;Stage=Mathf.Clamp(stage,0,Mathf.Max(0,StageCount-1));Phase=FirePhase.Ready;
            return StartStage(true);
        }
    }
}
