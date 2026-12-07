using NUnit.Framework;
using UnityEngine;

namespace FireRescue.Tests
{
    // RAIN FAN back in the Emberdeep flow (owner 2026-12-03, LoopSpec §3.8): unlocked by a level flag (no shop), drawn from
    // the gem, and its own water rule (FireRun.ApplyFanWater): everything in reach soaked, grass and burning sheep out, a
    // burning tree ~3x the palm's spray time.
    public sealed class EmberdeepFanTests
    {
        const float Dt=.05f;
        [TearDown] public void TearDown(){FireRun.FanDevOverride=false;}

        // A small test board: front line burning tree (col 0) and burning grass (col 2); behind them a burning tree (col 1)
        // and meadow grass (col 3); two sheep homes.
        static EmberdeepLevel Meadow(bool fan=true)=>new EmberdeepLevel{Map=new[]{
                "  S   S  ",
                "   F   g ",
                " F   G   ",
            },TreeCatch=13,TreeBurn=90,BurnLimit=3,Par=60,Fan=fan};
        static FireRun Fight(EmberdeepLevel level)
        {
            var run=new FireRun(true){LevelOverride=level};
            Assert.True(run.StartStage(true));EmberdeepLevelBot.StartFight(run);Assert.AreEqual(FirePhase.Fighting,run.Phase);return run;
        }

        // LEVELS 2026-12-03: the fan lesson (GREAT PASTURE, EmberdeepPlanSpirit.FanStage) and every level after it unlock the fan.
        [Test] public void TheFanLessonAndLaterLevelsUnlockTheFanAndTheFlagOrTheDevOverrideUnlocksIt()
        {
            for(int stage=0;stage<EmberdeepLevels.Count;stage++)Assert.AreEqual(stage>=EmberdeepPlanSpirit.FanStage,EmberdeepLevels.For(stage).Fan,"stage "+stage);
            var plain=EmberdeepLevelBot.Load(1);EmberdeepLevelBot.StartFight(plain);
            Assert.False(plain.FanUnlocked);Assert.False(plain.CanFan);Assert.Zero(plain.TickFan(.1f,true),"Locked: no water");
            Assert.False(plain.CanBuy(FireEquipmentId.RainFan),"No shop");
            FireRun.FanDevOverride=true;Assert.True(plain.FanUnlocked,"F7 / FanDevOverride");Assert.Greater(plain.TickFan(.1f,true),0);
            FireRun.FanDevOverride=false;
            Assert.True(Fight(Meadow(true)).FanUnlocked,"The level's flag");Assert.False(Fight(Meadow(false)).FanUnlocked);
            Assert.False(new FireRun().FanUnlocked,"Legacy tool flow");
        }
        [Test] public void TheFanDrawsFromTheGemAtOneAndAHalfTimesPalmFlowAndStopsThePassiveRefill()
        {
            var run=Fight(Meadow());float full=run.MagicWater;Assert.AreEqual(run.MagicCapacity,full);
            Assert.AreEqual(EmberdeepWaterTuning.GemFlow*1.5f,FireRun.FanGemFlow,1e-4f);
            float power=0;for(int i=0;i<10;i++)power+=run.TickFan(.1f,true);
            Assert.AreEqual(full-FireRun.FanGemFlow,run.MagicWater,.001f,"One second of fan");
            Assert.AreEqual(FireRun.FanGemFlow,run.FanConsumed,.001f);Assert.AreEqual(FireRun.FanGemFlow*run.MagicPower/FireRun.MagicFlow*FireRun.FanStreamWater,power,.01f);
            Assert.Zero(run.WaterFor(FireEquipmentId.RainFan),"No fan tank of its own");
            Assert.Zero(run.GemIdleSeconds,"Fanning is spraying: the refill clock restarts");
            float after=run.MagicWater;
            for(int i=0;i<14;i++)run.TickMagic(.1f,false,true);
            Assert.AreEqual(after,run.MagicWater,.001f,"No passive refill during the wait after the fan");
            while(run.TickFan(.1f,true)>0){}
            Assert.True(run.GemEmpty);Assert.False(run.CanFan);Assert.Zero(run.TickFan(.1f,true));
        }
        [Test] public void FanWaterSoaksEverythingItReachesAndPutsGrassAndBurningSheepOut()
        {
            var run=Fight(Meadow());
            int grass=-1;for(int i=0;i<run.Grass.Length;i++)if(run.Grass[i].State==TreeState.Burning)grass=i;
            Assert.GreaterOrEqual(grass,0);var sheep=run.Animals[0];sheep.OnFire=true;
            var at=run.Grass[grass].Position;
            run.ApplyFanWater(at,.4f,1);
            Assert.AreEqual(TreeState.Saved,run.Grass[grass].State,"Burning grass goes out at the first touch");
            Assert.AreEqual(EmberdeepBoardTuning.FullSoak,run.Grass[grass].Wetness,1e-4f);
            // Sheep: palm water's rule, the fan's packet amount.
            run.ApplyFanWater(sheep.Position+Vector3.up*FireRun.AnimalHeight,.4f,.5f);
            Assert.False(sheep.OnFire,"A burning sheep goes out");Assert.Greater(sheep.Wetness,0);
            // Every tree in reach soaks to the palm's full soak (blocks catching for the usual 8 s), burning or not.
            foreach(var tree in run.Trees)if(FireRun.WaterReaches(tree,at,1,true))Assert.AreEqual(EmberdeepBoardTuning.FullSoak,tree.Wetness,1e-4f);
        }
        // Seconds of spray that put one burning tree out: palm water (the bot's rule: MagicPower per second on it) vs the fan
        // (several splashes a frame round it, as five overlapping lanes give; FanDoseStep caps each contact).
        static float PalmSeconds()
        {
            var run=Fight(Meadow());var tree=run.Trees[0];Assert.AreEqual(TreeState.Burning,tree.State);
            int ticks=0;while(tree.State==TreeState.Burning && ticks<2000){run.Tick(Dt,false);run.ApplyWater(tree.Position,run.MagicPower*Dt,run.MagicRadius,EmberdeepBoardTuning.FullSoak);ticks++;}
            Assert.AreEqual(TreeState.Saved,tree.State);return ticks*Dt;
        }
        static float FanSeconds(int splashesPerFrame)
        {
            var run=Fight(Meadow());var tree=run.Trees[0];
            int ticks=0;
            while(tree.State==TreeState.Burning && ticks<4000)
            {
                run.Tick(Dt,false);ticks++;
                for(int k=0;k<splashesPerFrame;k++)run.ApplyFanWater(tree.Position+new Vector3((k-1)*.3f,-.7f,0),.4f,1);
            }
            Assert.AreEqual(TreeState.Saved,tree.State);return ticks*Dt;
        }
        [Test] public void ABurningTreeTakesAboutThreeTimesThePalmsSprayTimeUnderTheFan()
        {
            float palm=PalmSeconds(),one=FanSeconds(1),many=FanSeconds(6);
            TestContext.WriteLine($"palm {palm:0.00}s, fan (1 splash/frame) {one:0.00}s, fan (6 splashes/frame) {many:0.00}s");
            Assert.That(one/palm,Is.EqualTo(FireRun.FanTreeSlowdown).Within(.2f),"~3x the palm's time");
            Assert.AreEqual(one,many,Dt*1.01f,"Overlapping lanes and pass-through splashes do not stack");
        }
        [Test] public void AFanSplashOnAFreshFrameAfterAPauseDosesOnlyOneStep()
        {
            var run=Fight(Meadow());var tree=run.Trees[0];float heat=tree.Heat;
            run.ApplyFanWater(tree.Position,.4f,1);
            Assert.AreEqual(heat-run.FanCoolingPerSecond*FireRun.FanDoseStep,tree.Heat,1e-3f,"First touch: one FanDoseStep");
            run.ApplyFanWater(tree.Position,.4f,1);run.ApplyFanWater(tree.Position,.4f,1);
            Assert.AreEqual(heat-run.FanCoolingPerSecond*FireRun.FanDoseStep,tree.Heat,1e-3f,"Same frame: nothing more");
            for(int i=0;i<40;i++)run.Tick(Dt,false); // two seconds with no fan on it
            float before=tree.Heat;run.ApplyFanWater(tree.Position,.4f,1);
            Assert.AreEqual(before-run.FanCoolingPerSecond*FireRun.FanDoseStep,tree.Heat,1e-3f,"No catch-up for the time away");
        }
    }
}
