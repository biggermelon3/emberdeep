using NUnit.Framework;
using UnityEngine;

namespace FireRescue.Tests
{
    // Owner's playtest 2026-12-05, item 7 (C1; LoopSpec §11b): the camp's CONTINUE never lands on a results screen.
    // EmberdeepSession.ContinueLevel picks the level select's card for a run left between levels, and
    // FireRescueGame.ResumeRun lays that level out with FireRun.SelectStage, which must pay nothing a second time.
    // The camp -> fireground path itself: EmberdeepFlowPlayTests.
    public sealed class EmberdeepFlowTests
    {
        // Skips the Plan countdown (the PlayMode EmberdeepTestFlow equivalent).
        static void Start(FireRun run){if(run.Phase!=FirePhase.Preparing)return;run.BeginCountdown();for(int i=0;i<31;i++)run.TickPreparation(.1f);}
        // Plays the current stage from Plan to its clear: every fire out, every sheep doused.
        static void ClearStage(FireRun run)
        {
            Start(run);run.ApplyWater(Vector3.zero,10000,100);
            for(int i=0;i<400 && run.Phase==FirePhase.Fighting;i++){foreach(var a in run.Animals)run.ApplyAnimalWater(a.Position,100,.6f);run.Tick(.05f,false);}
        }
        // A new campaign with stages 0..last cleared in order (left on the last one's outcome).
        static FireRun ClearedThrough(int last)
        {
            var run=new FireRun(goddessTutorial:true);Assert.True(run.StartStage(true));
            for(int s=0;s<=last;s++)
            {
                if(s>0)Assert.True(run.StartStage(true),"stage "+s+" starts");
                ClearStage(run);Assert.AreEqual(s,run.Stage);
                Assert.That(run.Phase,Is.EqualTo(FirePhase.Cleared).Or.EqualTo(FirePhase.Won),"stage "+s+" cleared");
            }
            return run;
        }
        static void Char(FireRun run,int count){foreach(var t in run.Trees){if(count<=0)break;if(t.State==TreeState.Safe){t.State=TreeState.Burnt;t.Fuel=0;count--;}}}

        [Test] public void OnlyARunLeftBetweenLevelsComesBackOnTheLevelSelect()
        {
            Assert.AreEqual(-1,EmberdeepSession.ContinueLevel(null));
            var run=new FireRun(goddessTutorial:true);Assert.AreEqual(FirePhase.Ready,run.Phase);
            Assert.AreEqual(-1,EmberdeepSession.ContinueLevel(run),"nothing played yet: the camp shows no CONTINUE anyway");
            Assert.True(run.StartStage(true));Assert.AreEqual(-1,EmberdeepSession.ContinueLevel(run),"left in Plan: Plan again, as it was");
            Start(run);Assert.AreEqual(FirePhase.Fighting,run.Phase);
            Assert.AreEqual(-1,EmberdeepSession.ContinueLevel(run),"left mid-fight by the pause menu's CAMP: the fight resumes");
        }
        [Test] public void AfterAClearContinueOpensTheNextLevelAsNextWouldAndPaysNothingTwice()
        {
            var run=ClearedThrough(2);Assert.AreEqual(FirePhase.Cleared,run.Phase);
            run.EvacuateSafeAnimals(); // leaving for the camp (FireRescueGame.ReturnToMenu)
            int coins=run.Coins,score=run.Score,rescued=run.Rescued;var stars=(int[])run.IncidentStars.Clone();
            Assert.AreEqual(3,EmberdeepSession.ContinueLevel(run),"the level after the cleared one");
            Assert.True(run.CanSelectStage(3));Assert.True(run.SelectStage(3));
            Assert.AreEqual(3,run.Stage);Assert.AreEqual(FirePhase.Preparing,run.Phase);Assert.Less(run.CountdownRemaining,0);
            Assert.AreEqual(coins,run.Coins,"no coins twice");Assert.AreEqual(score,run.Score);Assert.AreEqual(rescued,run.Rescued,"no sheep twice");
            CollectionAssert.AreEqual(stars,run.IncidentStars,"no stars rewritten");
            run.EvacuateSafeAnimals();Assert.AreEqual(coins,run.Coins,"leaving again pays nothing either");
            // Parity with the results' NEXT (StartNext: StartStage from Cleared).
            var next=ClearedThrough(2);next.EvacuateSafeAnimals();Assert.True(next.StartStage(true));
            Assert.AreEqual(next.Stage,run.Stage);Assert.AreEqual(next.Coins,run.Coins);Assert.AreEqual(next.Trees.Length,run.Trees.Length);
            Assert.AreEqual(-1,EmberdeepSession.ContinueLevel(run),"now in Plan: a later CONTINUE resumes it");
        }
        [Test] public void AfterALossContinueOpensThatLevelInPlan()
        {
            var run=ClearedThrough(0);Assert.True(run.StartStage(true));Start(run);Assert.AreEqual(1,run.Stage);
            Char(run,run.BurnLimit);run.Tick(.05f,false);Assert.AreEqual(FirePhase.Lost,run.Phase);
            int coins=run.Coins;var stars=(int[])run.IncidentStars.Clone();
            Assert.AreEqual(1,EmberdeepSession.ContinueLevel(run),"the lost level");
            Assert.True(run.SelectStage(1));Assert.AreEqual(1,run.Stage);Assert.AreEqual(FirePhase.Preparing,run.Phase);
            Assert.AreEqual(0,run.Burnt,"a fresh board");Assert.AreEqual(coins,run.Coins);CollectionAssert.AreEqual(stars,run.IncidentStars);
        }
        [Test] public void AfterTheGameIsWonContinueOpensTheFirstLevelUnderThreeStarsElseTheLast()
        {
            int last=new FireRun(goddessTutorial:true).StageCount-1;Assert.Greater(last,4);
            var run=ClearedThrough(last);Assert.AreEqual(FirePhase.Won,run.Phase);Assert.AreEqual(last,run.Stage);
            run.EvacuateSafeAnimals();
            for(int i=0;i<=last;i++)run.IncidentStars[i]=3;
            Assert.AreEqual(last,EmberdeepSession.ContinueLevel(run),"every level on three stars: the last level");
            run.IncidentStars[4]=2;Assert.AreEqual(4,EmberdeepSession.ContinueLevel(run));
            run.IncidentStars[1]=1;Assert.AreEqual(1,EmberdeepSession.ContinueLevel(run),"the FIRST level under three stars");
            int coins=run.Coins;var stars=(int[])run.IncidentStars.Clone();
            Assert.True(run.SelectStage(1));Assert.AreEqual(1,run.Stage);Assert.AreEqual(FirePhase.Preparing,run.Phase);
            Assert.AreEqual(coins,run.Coins);CollectionAssert.AreEqual(stars,run.IncidentStars);
            Assert.AreEqual(last,run.HighestUnlockedStage,"every level stays open after the win");
            // The last level itself (all three stars) lays out the same way.
            var all=ClearedThrough(last);for(int i=0;i<=last;i++)all.IncidentStars[i]=3;
            Assert.True(all.SelectStage(EmberdeepSession.ContinueLevel(all)));Assert.AreEqual(last,all.Stage);Assert.AreEqual(FirePhase.Preparing,all.Phase);
        }
    }
}
