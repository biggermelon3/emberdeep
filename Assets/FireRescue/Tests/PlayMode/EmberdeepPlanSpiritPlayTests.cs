using System.Collections;
using System.IO;
using System.Linq;
using NUnit.Framework;
using PhysicalAssembly;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Lines=FireRescue.EmberdeepSpiritLines;

namespace FireRescue.Tests
{
    // Plan-phase voice-over (2026-11-22) in the real fireground: TOWER HILL's Plan says plan.tower once per campaign, but
    // only if its clip is recorded. With no clip (the ship-safe default) there is no spirit at all and the level plays as
    // before. GREAT PASTURE's drafted fan lines play as subtitles until recorded (2026-12-05, T2). NEW GAME / CONTINUE
    // through the camp: EmberdeepTutorialCampaignPlayTests.
    // Never under the level select (headset, 2026-11-22): results NEXT lays TOWER HILL out in Plan behind it, and the line
    // waits for PLAY; a select opened mid-line sends the spirit away and the line is not counted as heard.
    public sealed class EmberdeepPlanSpiritPlayTests
    {
        int?[] saved;
        [SetUp] public void Save()
        {
            saved=Lines.Plan.Select(l=>PlayerPrefs.HasKey(EmberdeepPlanSpirit.Key(l))?(int?)PlayerPrefs.GetInt(EmberdeepPlanSpirit.Key(l)):null).ToArray();
            EmberdeepPlanSpirit.ResetAll();EmberdeepForestSpirit.VoiceSpeed=30;EmberdeepPlanSpirit.Enabled=true;
        }
        [TearDown] public void Restore()
        {
            EmberdeepForestSpirit.VoiceSpeed=1;EmberdeepPlanSpirit.Enabled=EmberdeepPlayTestDefaults.PlanIntro;
            for(int i=0;i<Lines.Plan.Length;i++){var k=EmberdeepPlanSpirit.Key(Lines.Plan[i]);if(saved[i].HasValue)PlayerPrefs.SetInt(k,saved[i].Value);else PlayerPrefs.DeleteKey(k);}
            PlayerPrefs.Save();
        }
        // An unfocused editor sends OnApplicationFocus(false), which holds the game's Update (and the spirit) still.
        static void Focus(){var g=Object.FindFirstObjectByType<FireRescueGame>();if(g)g.SendMessage("OnApplicationFocus",true);}
        static IEnumerator Wait(float seconds){float until=Time.realtimeSinceStartup+seconds;while(Time.realtimeSinceStartup<until){Focus();yield return null;}}
        static void Clear(FireRun run){foreach(var a in run.Animals)run.ApplyAnimalWater(a.Position,100,.6f);foreach(var t in run.Trees)if(t.State==TreeState.Burning)run.ApplyWater(t.Position,1000,.1f);}
        static void AdvanceTo(FireRun run,int stage)
        {
            for(int guard=0;guard<20 && run.Stage<stage;guard++)
            {
                if(run.Phase==FirePhase.Ready && !run.StartStage(true))break;
                EmberdeepTestFlow.StartPrepared(run);
                for(int i=0;i<400 && run.Phase==FirePhase.Fighting;i++){Clear(run);run.Tick(.05f,false);}
                if(run.Phase!=FirePhase.Cleared)break;
                for(int i=0;i<400 && run.AnimalsSaved<run.Animals.Length;i++)run.Tick(.05f,false);
                if(run.NeedsMagicUpgrade && !run.BuyMagicUpgrade())break;
                if(!run.StartStage(true))break;
            }
        }
        // The seated view down onto the board (Logs/EmberdeepPlanIntro): the grey-out's look, for the owner.
        static void Capture(FireRescueGame game,string name,float pitch=38,float fov=80,Transform look=null)
        {
            const string Output="Logs/EmberdeepPlanIntro";Directory.CreateDirectory(Output);var camera=game.Player.ViewCamera;
            var rotation=camera.transform.rotation;float priorFov=camera.fieldOfView;var prior=camera.targetTexture;var active=RenderTexture.active;
            var target=new RenderTexture(1200,1000,24,RenderTextureFormat.ARGB32){antiAliasing=4};var texture=new Texture2D(1200,1000,TextureFormat.RGBA32,false);
            try
            {
                camera.transform.rotation=look?Quaternion.LookRotation(look.position-camera.transform.position,Vector3.up)
                    :Quaternion.LookRotation(Vector3.ProjectOnPlane(game.Arena.forward,Vector3.up),Vector3.up)*Quaternion.Euler(pitch,0,0);camera.fieldOfView=fov;
                camera.targetTexture=target;camera.Render();RenderTexture.active=target;texture.ReadPixels(new Rect(0,0,1200,1000),0,0);texture.Apply();
                File.WriteAllBytes(Output+"/"+name+".png",texture.EncodeToPNG());
            }
            finally{camera.transform.rotation=rotation;camera.fieldOfView=priorFov;camera.targetTexture=prior;RenderTexture.active=active;target.Release();Object.Destroy(target);Object.Destroy(texture);}
        }
        static WorkshopButton Button(FireRescueGame game,string command)=>game.GetComponentsInChildren<WorkshopButton>(true).Single(b=>b.Command==command);
        static bool Recorded=>Resources.Load<AudioClip>(Lines.PlanTower.Resource);
        static IEnumerator Load(int stage)
        {
            EmberdeepSession.NewExpedition();AdvanceTo(EmberdeepSession.Run,stage);Assert.AreEqual(stage,EmberdeepSession.Run.Stage);
            yield return SceneManager.LoadSceneAsync(EmberdeepSession.FireScene);yield return null;yield return null;
            Object.FindFirstObjectByType<FireRescueGame>().SendMessage("OnApplicationFocus",true);
            yield return Wait(1.2f);
        }

        [UnityTest] public IEnumerator TowerHillPlanSaysItsLineOnceAndOnlyWhenRecorded()
        {
            yield return Load(EmberdeepPlanSpirit.TowerStage);
            var game=Object.FindFirstObjectByType<FireRescueGame>();Assert.NotNull(game);
            Assert.AreEqual(FirePhase.Preparing,EmberdeepSession.Run.Phase,"in the Plan phase");
            bool recorded=Resources.Load<AudioClip>(Lines.PlanTower.Resource);
            yield return Wait(EmberdeepForestSpirit.ArriveSeconds+.6f);
            if(!recorded)
            {
                Assert.IsNull(game.PlanSpirit,"no clip: no spirit at all (ship-safe)");Assert.IsNull(game.PlanLine);
                Assert.IsFalse(EmberdeepPlanSpirit.Heard(Lines.PlanTower));
                Assert.AreEqual(1f,EmberdeepAudioSettings.Ducking,.001f,"nothing ducks the board's sound");
            }
            else
            {
                Assert.NotNull(game.PlanSpirit,"recorded: the spirit comes");Assert.AreSame(Lines.PlanTower,game.PlanLine);
                Assert.IsTrue(EmberdeepPlanSpirit.Heard(Lines.PlanTower),"said, and remembered");
                Assert.IsTrue(game.PlanSpirit.Visible);
            }
        }
        [UnityTest] public IEnumerator OtherLevelsHaveNoPlanSpirit()
        {
            yield return Load(1);
            var game=Object.FindFirstObjectByType<FireRescueGame>();
            yield return Wait(EmberdeepForestSpirit.ArriveSeconds+.3f);
            Assert.IsNull(game.PlanSpirit,"WELL HOLLOW has no plan line");Assert.IsNull(game.PlanLine);
        }
        // The Rain Fan lesson (LEVELS 2026-12-03): GREAT PASTURE's Plan says its three lines in order, once per campaign.
        // Drafted, they play as subtitles under the spirit until the owner records them (owner's playtest 2026-12-05, T2;
        // was: no spirit at all): the whole board greys out (its subject is the player's hands), the bell waits, and with no
        // voice nothing ducks. A level select opened over the board and closed again does not say them twice.
        [UnityTest] public IEnumerator GreatPasturePlanShowsTheFanLessonOnceAsSubtitlesUntilRecorded()
        {
            EmberdeepForestSpirit.VoiceSpeed=6; // each card stays up long enough to see
            yield return Load(EmberdeepPlanSpirit.FanStage);
            var game=Object.FindFirstObjectByType<FireRescueGame>();Assert.NotNull(game);var hud=game.RimHud;
            Assert.AreEqual(FirePhase.Preparing,EmberdeepSession.Run.Phase,"in the Plan phase");Assert.IsTrue(EmberdeepSession.Run.FanUnlocked,"the fan's level");
            bool voiced=Lines.PlanFan.Any(l=>Resources.Load<AudioClip>(l.Resource));
            Assert.NotNull(game.PlanSpirit,"the spirit comes");Assert.AreSame(Lines.PlanFanIntro,game.PlanLine);Assert.IsTrue(game.IntroPlaying);
            var cards=new System.Collections.Generic.List<string>();float duck=1;bool greyed=false,captured=false;
            float until=Time.realtimeSinceStartup+EmberdeepForestSpirit.ArriveSeconds+20;
            while(Time.realtimeSinceStartup<until && (game.IntroPlaying || !Lines.PlanFan.All(EmberdeepPlanSpirit.Heard)))
            {
                Focus();var spirit=game.PlanSpirit;
                if(spirit.SubtitleShown!=null && spirit.Card!=null && (cards.Count==0 || cards[^1]!=spirit.Card))cards.Add(spirit.Card);
                duck=Mathf.Min(duck,EmberdeepAudioSettings.Ducking);
                if(game.Spotlight>=1)
                {
                    greyed=true;
                    Assert.IsFalse(game.PieceView.Spotlit,"no piece in colour");Assert.Zero(game.Weathervane?game.Weathervane.Spotlit:0,"nor the vane");
                    Assert.IsFalse(hud.BellVisible,"the bell stands down");Assert.IsFalse(game.StrikeBell(),"the bell can't start the fire mid-lesson");
                    Assert.IsTrue(spirit.OverVeil,"the subtitles stay bright");
                    if(!captured && spirit.SubtitleShown!=null && game.PlanLine==Lines.PlanFanHow){captured=true;Capture(game,"fan-1-lesson");}
                }
                yield return null;
            }
            Assert.IsTrue(greyed,"the whole board greyed out");Assert.IsFalse(game.IntroPlaying,"the lesson ends");
            foreach(var l in Lines.PlanFan)Assert.IsTrue(EmberdeepPlanSpirit.Heard(l),l.Id+": said, and remembered");
            Assert.AreSame(Lines.PlanFanWhy,game.PlanLine,"in order, the last one last");Assert.AreEqual(3,game.PlanSpirit.LinesStarted);
            CollectionAssert.AreEqual(Lines.PlanFan.SelectMany(l=>l.Cards).Select(c=>c.Text).ToArray(),cards,"every subtitle card, in order");
            if(!voiced)Assert.AreEqual(1,duck,1e-3f,"no voice yet: nothing ducks");
            yield return Wait(FireRescueGame.SpotlightFadeSeconds+.4f);
            Assert.Zero(game.Spotlight);Assert.IsTrue(hud.BellVisible,"the bell is back");
            Capture(game,"fan-2-after");

            game.OpenLevelSelect(game.Run.Stage);yield return null;Assert.IsTrue(game.PlaySelectedLevel());
            yield return Wait(EmberdeepForestSpirit.ArriveSeconds+.6f);
            Assert.AreEqual(3,game.PlanSpirit.LinesStarted,"once per campaign");Assert.IsFalse(game.IntroPlaying);
            Assert.IsTrue(game.StrikeBell(),"the bell starts the fire");
        }

        // Owner 2026-11-28: while the intro line plays, the board greys out round its subject (TOWER HILL: the tray's tower;
        // WINDY RIDGE: the weathervane), the rim strip and the bell stand down and the bell can't start the fire; when the
        // line ends everything comes back and the bell works.
        [UnityTest] public IEnumerator TheIntroLineGreysTheBoardOutRoundItsSubjectAndHoldsTheBell([Values(EmberdeepPlanSpirit.TowerStage,EmberdeepPlanSpirit.WindStage)] int stage)
        {
            bool wind=stage==EmberdeepPlanSpirit.WindStage;var line=wind?Lines.PlanWind:Lines.PlanTower;
            if(!Resources.Load<AudioClip>(line.Resource))Assert.Ignore("no Plan clip recorded: no intro (ship-safe)");
            EmberdeepForestSpirit.VoiceSpeed=3; // the line runs long enough to look at (TearDown puts 1 back)
            yield return Load(stage);
            var game=Object.FindFirstObjectByType<FireRescueGame>();var hud=game.RimHud;Assert.NotNull(hud);
            float until=Time.realtimeSinceStartup+EmberdeepForestSpirit.ArriveSeconds+3;
            while(Time.realtimeSinceStartup<until && !(game.PlanSpirit && game.PlanLine!=null && game.PlanSpirit.Line==game.PlanLine)){Focus();yield return null;}
            Assert.AreSame(line,game.PlanLine,"the intro line plays");Assert.True(game.IntroPlaying);
            yield return Wait(FireRescueGame.SpotlightFadeSeconds+.4f);
            Assert.True(game.IntroPlaying,"still speaking");Assert.AreEqual(1,game.Spotlight,1e-3f);
            Assert.That(game.Feedback.Outcome.VeilStrength,Is.InRange(.01f,.12f),"the intro keeps the grove visible");
            Assert.False(hud.BellVisible,"the bell stands down");Assert.False(hud.StripVisible,"the strip stands down");Assert.True(hud.TokenVisible,"pause stays");
            Assert.False(game.StrikeBell(),"the bell can't start the fire mid-line");Assert.AreEqual(FirePhase.Preparing,game.Run.Phase);
            Assert.True(game.PlanSpirit.OverVeil,"the subtitles stay bright");
            Assert.False(game.PlanBanner && game.PlanBanner.Visible,"the PLAN card (over the tray) waits for the line");
            Assert.True(game.TreeReadout.TowersOnly,"the fire pins and rings stand down");
            Assert.Zero(game.TreeReadout.Markers+game.TreeReadout.Rings,"no tree pins or rings under the line (the towers' warnings stay: headset check 2026-12-06)");
            if(wind){Assert.True(game.Weathervane.gameObject.activeSelf);Assert.AreEqual(1,game.Weathervane.Spotlit,1e-3f,"the vane keeps its colour");Assert.False(game.PieceView.Spotlit);}
            else{Assert.True(game.PieceView.Spotlit,"the tower keeps its colour");Assert.Zero(game.Weathervane?game.Weathervane.Spotlit:0);}
            Capture(game,(wind?"wind":"tower")+"-1-intro");
            Capture(game,(wind?"wind":"tower")+"-1b-subject",0,40,wind?game.Weathervane.transform:game.PieceView.Piece(0));
            until=Time.realtimeSinceStartup+30;
            while(Time.realtimeSinceStartup<until && game.IntroPlaying){Focus();yield return null;}
            Assert.False(game.IntroPlaying,"the line ends");
            yield return Wait(FireRescueGame.SpotlightFadeSeconds+.4f);
            Assert.Zero(game.Spotlight);Assert.True(hud.BellVisible,"the bell is back");Assert.True(hud.StripVisible);
            Assert.False(game.PieceView.Spotlit);if(game.Weathervane)Assert.Zero(game.Weathervane.Spotlit);Assert.False(game.PlanSpirit.OverVeil);
            Capture(game,(wind?"wind":"tower")+"-2-after");
            Assert.True(game.PlanBanner.Visible && game.PlanBanner.Big,"then the PLAN card opens");Assert.False(game.TreeReadout.TowersOnly);
            Assert.True(game.StrikeBell(),"then the bell starts the fire");
        }
        [UnityTest] public IEnumerator FinalFireShowsResultsThenCreditsWithoutResettingTheRun()
        {
            EmberdeepSession.NewExpedition();
            var run=EmberdeepSession.Run;
            int final=run.StageCount-1;
            run.IncidentStars[final-1]=1;
            Assert.True(run.SelectStage(final));
            yield return SceneManager.LoadSceneAsync(EmberdeepSession.FireScene);
            yield return Wait(.5f);
            EmberdeepTestFlow.StartPrepared(run);
            yield return Wait(.2f);
            for(int i=0;i<400 && run.Phase==FirePhase.Fighting;i++){Clear(run);run.Tick(.05f,false);}
            Assert.AreEqual(FirePhase.Won,run.Phase);
            yield return Wait(FireRescueGame.ResultsDelay+1);
            var game=Object.FindFirstObjectByType<FireRescueGame>();
            Assert.True(Button(game,"Results credits").gameObject.activeInHierarchy);
            float until=Time.realtimeSinceStartup+15;
            while(!Object.FindFirstObjectByType<EmberdeepCamp>() && Time.realtimeSinceStartup<until){Focus();yield return null;}
            yield return null;
            // LoopSpec §9 finale (2026-12-03): the camp opens on the night finale, which then rolls the credits as FOREST
            // SAVED (EmberdeepFinalePlayTests).
            Assert.AreEqual(EmberdeepCamp.MenuPage.Finale,Object.FindFirstObjectByType<EmberdeepCamp>().ActivePage);
            Assert.AreSame(run,EmberdeepSession.Run);
        }
        [UnityTest] public IEnumerator ResultsNextIntoTowerHillWaitsForTheLevelSelectToClose()
        {
            // The owner's repro: WELL HOLLOW cleared, NEXT; TOWER HILL is already in Plan behind the level select.
            yield return Load(1);
            var game=Object.FindFirstObjectByType<FireRescueGame>();var run=game.Run;
            EmberdeepTestFlow.StartPrepared(run);yield return null;
            for(int i=0;i<400 && run.Phase==FirePhase.Fighting;i++){Clear(run);run.Tick(.05f,false);}
            Assert.AreEqual(FirePhase.Cleared,run.Phase);run.EvacuateSafeAnimals();
            yield return Wait(FireRescueGame.ResultsDelay+FireRescueGame.ResultsRise+.9f);
            Assert.True(game.ResultsVisible);
            Button(game,"Results next").Press();yield return null;yield return null;
            Assert.True(game.LevelSelectOpen);Assert.AreEqual(EmberdeepPlanSpirit.TowerStage,run.Stage);Assert.AreEqual(FirePhase.Preparing,run.Phase);
            yield return Wait(EmberdeepForestSpirit.ArriveSeconds+.6f);
            Assert.True(game.LevelSelectOpen,"still choosing");
            Assert.IsFalse(game.PlanSpirit && game.PlanSpirit.Visible,"no spirit over the level select");
            Assert.IsNull(game.PlanLine);Assert.IsFalse(EmberdeepPlanSpirit.Heard(Lines.PlanTower),"the line is still due");
            Assert.AreEqual(1f,EmberdeepAudioSettings.Ducking,.001f,"nothing ducks the level select");

            Assert.True(game.PlaySelectedLevel());yield return null;Assert.False(game.LevelSelectOpen);
            yield return Wait(EmberdeepForestSpirit.ArriveSeconds+.6f);
            if(!Recorded){Assert.IsNull(game.PlanSpirit,"no clip: no spirit at all (ship-safe)");Assert.IsNull(game.PlanLine);yield break;}
            Assert.NotNull(game.PlanSpirit,"PLAY: the spirit comes");Assert.AreSame(Lines.PlanTower,game.PlanLine);
            Assert.IsTrue(game.PlanSpirit.Visible);Assert.AreEqual(1,game.PlanSpirit.LinesStarted);
            Assert.IsTrue(EmberdeepPlanSpirit.Heard(Lines.PlanTower),"said, and remembered");
        }
        [UnityTest] public IEnumerator ALevelSelectOpenedMidLineSendsTheSpiritAwayUnheard()
        {
            EmberdeepForestSpirit.VoiceSpeed=2; // silent, and the line lasts ~13 s: long enough to cut
            yield return Load(EmberdeepPlanSpirit.TowerStage);
            var game=Object.FindFirstObjectByType<FireRescueGame>();
            if(!Recorded){Assert.IsNull(game.PlanSpirit,"no clip: no spirit at all (ship-safe)");yield break;}
            Assert.NotNull(game.PlanSpirit);
            float until=Time.realtimeSinceStartup+EmberdeepForestSpirit.ArriveSeconds+2;
            while(!game.PlanSpirit.Speaking && Time.realtimeSinceStartup<until){Focus();yield return null;}
            Assert.IsTrue(game.PlanSpirit.Speaking,"mid-line");Assert.IsTrue(EmberdeepPlanSpirit.Heard(Lines.PlanTower),"counts as heard as it starts");

            game.OpenLevelSelect(game.Run.Stage);yield return null;
            Assert.True(game.LevelSelectOpen);
            Assert.IsFalse(game.PlanSpirit.Speaking,"cut");Assert.AreEqual(EmberdeepForestSpirit.State.Leaving,game.PlanSpirit.Phase);
            Assert.IsFalse(EmberdeepPlanSpirit.Heard(Lines.PlanTower),"a cut line was not heard");
            yield return Wait(EmberdeepForestSpirit.LeaveSeconds+.5f);
            Assert.IsFalse(game.PlanSpirit.Visible,"gone while the level select is up");
            Assert.IsFalse(EmberdeepPlanSpirit.Heard(Lines.PlanTower));

            EmberdeepForestSpirit.VoiceSpeed=30;
            Assert.True(game.PlaySelectedLevel());yield return null;
            Assert.AreEqual(EmberdeepForestSpirit.State.Arriving,game.PlanSpirit.Phase,"back with the Plan");
            yield return Wait(EmberdeepForestSpirit.ArriveSeconds+.6f);
            Assert.AreEqual(2,game.PlanSpirit.LinesStarted,"said again, from the start");
            Assert.IsTrue(EmberdeepPlanSpirit.Heard(Lines.PlanTower),"and now heard");
        }
    }
}
