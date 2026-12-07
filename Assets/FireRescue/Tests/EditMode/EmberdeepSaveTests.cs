using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace FireRescue.Tests
{
    // Owner item 8 (LEVELDATA 2026-12-05): the campaign is saved to disk by level id at its boundaries and read back once per
    // launch; a missing or bad file is NEW GAME only. Every test here writes to a scratch file (EmberdeepSave.PathOverride),
    // never the editor's own save, and puts the session back.
    public sealed class EmberdeepSaveTests
    {
        string scratch;
        [SetUp] public void Scratch(){scratch=Path.Combine(Path.GetTempPath(),"emberdeep-savetests-"+System.Guid.NewGuid().ToString("N")+".json");EmberdeepSave.PathOverride=scratch;}
        [TearDown] public void Back()
        {
            EmberdeepSave.Delete();EmberdeepSave.PathOverride=null;EmberdeepLevels.OrderOverride=null;
            EmberdeepSession.NewExpedition();EmberdeepSession.SkipSavedRestore();
        }
        // A campaign through the bot: CLOVER MEADOW and WELL HOLLOW cleared, a PUMP level bought.
        static FireRun TwoLevelsAndAPump()
        {
            var run=new FireRun(true);
            for(int s=0;s<2;s++)
            {
                Assert.True(run.StartStage(true),"stage "+s);var r=new EmberdeepLevelBot().Play(run,run.Level);Assert.True(r.Cleared,r.ToString());
            }
            Assert.True(run.BuyPumpUpgrade(),"coins "+run.Coins);
            return run;
        }

        [Test] public void TheCampaignComesBackByLevelId()
        {
            var run=TwoLevelsAndAPump();
            var state=run.CaptureCampaign();
            Assert.AreEqual("well-hollow",state.Level);Assert.AreEqual(EmberdeepCampaignState.Next,state.Resume);
            CollectionAssert.AreEqual(new[]{"sheep-meadow","well-hollow"},state.Levels.Select(l=>l.Id));
            Assert.True(EmberdeepSave.Write(state));Assert.True(EmberdeepSave.Exists);
            Assert.True(EmberdeepSave.TryRead(out var read));
            var back=new FireRun(true);back.RestoreCampaign(read);
            Assert.True(back.Restored);Assert.AreEqual(0,back.Trees.Length,"no board until the fireground lays one out");
            Assert.AreEqual(run.Coins,back.Coins);Assert.AreEqual(run.Score,back.Score);Assert.AreEqual(1,back.PumpLevel);
            Assert.AreEqual(run.MagicLevel,back.MagicLevel);Assert.AreEqual(run.RefillLevel,back.RefillLevel);
            CollectionAssert.AreEqual(run.IncidentStars,back.IncidentStars);
            Assert.AreEqual(run.SheepSavedTotal,back.SheepSavedTotal,"the finale's flock");
            Assert.AreEqual(1,back.Stage);Assert.AreEqual(FirePhase.Cleared,back.Phase);
            Assert.AreEqual(2,EmberdeepSession.ContinueLevel(back),"CONTINUE: the next level");
            Assert.AreEqual(2,back.HighestUnlockedStage,"unlocks follow the stars");
            // Laying out a level clears Restored and carries everything on.
            Assert.True(back.SelectStage(2));Assert.False(back.Restored);Assert.AreEqual(FirePhase.Preparing,back.Phase);Assert.Greater(back.Trees.Length,0);
        }

        [Test] public void StarsFollowTheirLevelWhenTheOrderChanges()
        {
            var state=TwoLevelsAndAPump().CaptureCampaign();
            var reversed=ScriptableObject.CreateInstance<EmberdeepLevelOrder>();
            try
            {
                reversed.Levels=Enumerable.Reverse(EmberdeepLevelOrder.Default.Levels).ToList();
                EmberdeepLevels.OrderOverride=reversed;int last=EmberdeepLevels.Count-1;
                var back=new FireRun(true);back.RestoreCampaign(state);
                Assert.Greater(back.IncidentStars[last],0,"CLOVER MEADOW's stars on its new card");Assert.Greater(back.IncidentStars[last-1],0,"WELL HOLLOW's");
                Assert.Zero(back.IncidentStars[0]);
                Assert.AreEqual(last-1,back.Stage,"at WELL HOLLOW, wherever it is");
            }
            finally{EmberdeepLevels.OrderOverride=null;Object.DestroyImmediate(reversed);}
        }

        [Test] public void AMissingBadOrNewerSaveIsNoSave()
        {
            Assert.False(EmberdeepSave.Exists);Assert.False(EmberdeepSave.TryRead(out _));
            File.WriteAllText(scratch,"{ not json");
            LogAssert.Expect(LogType.Warning,new System.Text.RegularExpressions.Regex("could not be read|not one this version reads"));
            Assert.False(EmberdeepSave.TryRead(out var bad));Assert.Null(bad);
            File.WriteAllText(scratch,"{\"Version\":99,\"Level\":\"tower-hill\"}");
            LogAssert.Expect(LogType.Warning,new System.Text.RegularExpressions.Regex("version 99"));
            Assert.False(EmberdeepSave.TryRead(out _));
            File.WriteAllText(scratch,"");
            LogAssert.Expect(LogType.Warning,new System.Text.RegularExpressions.Regex("NEW GAME only"));
            Assert.False(EmberdeepSave.TryRead(out _));
            // A level id the campaign no longer has: dropped, the run waits on a level it can open.
            var state=new EmberdeepCampaignState{Version=1,Level="gone",Resume=EmberdeepCampaignState.Next,Coins=40};
            state.Levels.Add(new EmberdeepCampaignState.LevelRecord{Id="gone",Stars=3});
            var run=new FireRun(true);run.RestoreCampaign(state);
            Assert.AreEqual(40,run.Coins);Assert.AreEqual(0,run.Stage);Assert.AreEqual(FirePhase.Lost,run.Phase,"open level 1");
            Assert.AreEqual(0,EmberdeepSession.ContinueLevel(run));
        }

        [Test] public void AWonCampaignContinuesOnTheFirstLevelUnderThreeStars()
        {
            var state=new EmberdeepCampaignState{Version=1,Level="emberdeep",Resume=EmberdeepCampaignState.Won};
            foreach(var a in EmberdeepLevelOrder.Default.Levels)state.Levels.Add(new EmberdeepCampaignState.LevelRecord{Id=a.Id,Stars=a.Id=="hayfield"?2:3});
            var run=new FireRun(true);run.RestoreCampaign(state);
            Assert.AreEqual(FirePhase.Won,run.Phase);Assert.AreEqual(run.StageCount-1,run.Stage);
            Assert.AreEqual(EmberdeepLevels.IndexOf("hayfield"),EmberdeepSession.ContinueLevel(run));
        }

        // The session: read once per launch, only into a fresh run; NEW GAME deletes; nothing is written outside Play.
        [Test] public void TheSessionReadsTheSaveOncePerLaunchAndNewGameDeletesIt()
        {
            var state=TwoLevelsAndAPump().CaptureCampaign();EmberdeepSave.Write(state);
            EmberdeepSession.Relaunch();
            Assert.True(EmberdeepSession.RestoreSaved());var run=EmberdeepSession.Run;
            Assert.True(run.Restored);Assert.AreEqual(FirePhase.Cleared,run.Phase);Assert.AreEqual(1,run.PumpLevel);
            Assert.AreEqual(run.Stage,EmberdeepTimeOfDay.LastPlayedStage,"the camp's sky: the level the campaign is at");
            Assert.False(EmberdeepSession.RestoreSaved(),"once per launch");
            EmberdeepSession.Relaunch();EmberdeepSession.Run.StartStage(true);
            Assert.False(EmberdeepSession.RestoreSaved(),"a run with progress keeps its own");
            EmberdeepSession.Relaunch();
            Assert.False(Application.isPlaying);var before=File.GetLastWriteTimeUtc(scratch);
            EmberdeepSession.Run.StartStage(true);Assert.AreEqual(before,File.GetLastWriteTimeUtc(scratch),"no writes outside Play");
            EmberdeepSession.StartOver();
            Assert.False(EmberdeepSave.Exists,"NEW GAME: the saved campaign is gone");Assert.AreEqual(FirePhase.Ready,EmberdeepSession.Run.Phase);
            EmberdeepSession.Relaunch();Assert.False(EmberdeepSession.RestoreSaved());
        }

        // The level's own star and reward fields (all at the code levels' values on the ten exported ones).
        [Test] public void StarsAndRewardsAreTheLevels()
        {
            var level=EmberdeepLevelOrder.Default.Levels[0].ToLevel();
            var plain=EmberdeepLevelBot.Load(0,level);var r=new EmberdeepLevelBot().Play(plain,level);
            Assert.AreEqual(3,r.Stars,r.ToString());Assert.AreEqual(level.ClearCoins+r.SheepTotal*level.SheepCoins,plain.Coins);
            level.MinSheep=r.SheepTotal+1;level.ClearCoins=7;level.SheepCoins=0;
            var strict=EmberdeepLevelBot.Load(0,level);r=new EmberdeepLevelBot().Play(strict,level);
            Assert.AreEqual(2,r.Stars,"star 3 needs MinSheep alive");Assert.AreEqual(7,strict.Coins);
        }
    }
}
