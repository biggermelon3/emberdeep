using System.Collections;
using System.Linq;
using NUnit.Framework;
using PhysicalAssembly;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace FireRescue.Tests
{
    // Owner item 8 (LEVELDATA 2026-12-05), in the real scenes: a campaign saved on disk brings CONTINUE back after a relaunch,
    // and CONTINUE lands where ember-flow's C1 says (here: TOWER HILL cleared -> the level select on WINDY RIDGE, laid out
    // in Plan); NEW GAME deletes the save. The suite saves to a scratch file (EmberdeepPlayTestDefaults).
    public sealed class EmberdeepSavePlayTests
    {
        static void Focus(){var g=Object.FindFirstObjectByType<FireRescueGame>();if(g)g.SendMessage("OnApplicationFocus",true);}
        static IEnumerator WaitScene(string name)
        {
            float deadline=Time.realtimeSinceStartup+15;
            while(SceneManager.GetActiveScene().name!=name && Time.realtimeSinceStartup<deadline)yield return null;
            Assert.AreEqual(name,SceneManager.GetActiveScene().name);yield return null;yield return null;
        }
        static IEnumerator Camp()
        {
            yield return SceneManager.LoadSceneAsync(EmberdeepSession.CampScene);yield return null;yield return null;
            var camp=Object.FindFirstObjectByType<EmberdeepCamp>();Assert.NotNull(camp);camp.SendMessage("OnApplicationFocus",true);
            float deadline=Time.realtimeSinceStartup+10;while(!camp.IsPlaced && Time.realtimeSinceStartup<deadline)yield return null;
            Assert.True(camp.IsPlaced);yield return null;
        }
        static bool Offers(string command)=>Object.FindFirstObjectByType<EmberdeepCamp>().GetComponentsInChildren<WorkshopButton>(true).Any(b=>b.Command==command);

        [UnityTest] public IEnumerator ASavedCampaignContinuesAfterARelaunch()
        {
            try
            {
                var state=new EmberdeepCampaignState{Version=1,Level="tower-hill",Resume=EmberdeepCampaignState.Next,Coins=345,Gem=1,Pump=1};
                foreach(var id in new[]{"sheep-meadow","well-hollow","tower-hill"})state.Levels.Add(new EmberdeepCampaignState.LevelRecord{Id=id,Stars=3,Sheep=3});
                Assert.True(EmberdeepSave.Write(state));
                EmberdeepSession.Relaunch();Assert.AreEqual(FirePhase.Ready,EmberdeepSession.Run.Phase);
                yield return Camp();
                Assert.True(Offers("Continue"),"a save on disk: CONTINUE after the relaunch");
                var run=EmberdeepSession.Run;Assert.True(run.Restored);Assert.AreEqual(345,run.Coins);Assert.AreEqual(9,run.SheepSavedTotal);
                Object.FindFirstObjectByType<EmberdeepCamp>().EnterFireground();yield return WaitScene(EmberdeepSession.FireScene);
                var game=Object.FindFirstObjectByType<FireRescueGame>();Assert.NotNull(game);Focus();yield return null;
                int windy=EmberdeepLevels.IndexOf("windy-ridge");
                Assert.True(game.LevelSelectOpen,"CONTINUE opens the level select");Assert.AreEqual(windy,game.SelectedLevel);
                Assert.AreEqual(windy,run.Stage);Assert.AreEqual(FirePhase.Preparing,run.Phase);Assert.False(run.Restored);Assert.Greater(run.Trees.Length,0);
                Assert.AreEqual(345,run.Coins,"nothing paid again");Assert.AreEqual(1,run.PumpLevel);
                // Laying out WINDY RIDGE was a boundary: the save now says "at WINDY RIDGE".
                Assert.True(EmberdeepSave.TryRead(out var after));Assert.AreEqual("windy-ridge",after.Level);Assert.AreEqual(EmberdeepCampaignState.At,after.Resume);
                // NEW GAME from the camp: the save is gone, and a relaunch offers NEW GAME only.
                yield return Camp();
                var camp=Object.FindFirstObjectByType<EmberdeepCamp>();camp.NewGame();
                Assert.AreEqual(0,EmberdeepSession.Run.Coins);
                yield return WaitScene(EmberdeepSession.FireScene);yield return null;
                Assert.True(EmberdeepSave.TryRead(out var fresh),"the new campaign saved at its first level");Assert.AreEqual(0,fresh.Coins);Assert.IsEmpty(fresh.Levels);
                EmberdeepSave.Delete();EmberdeepSession.Relaunch();
                yield return Camp();
                Assert.False(Offers("Continue"),"no save: NEW GAME only");
            }
            finally{EmberdeepSave.Delete();EmberdeepSession.NewExpedition();EmberdeepSession.SkipSavedRestore();}
        }
    }
}
