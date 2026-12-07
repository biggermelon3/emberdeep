using System.Collections;
using System.IO;
using System.Linq;
using NUnit.Framework;
using PhysicalAssembly;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Lines=FireRescue.EmberdeepSpiritLines;

namespace FireRescue.Tests
{
    // Owner's playtest 2026-12-05 (LoopSpec §11b), in the real fireground:
    // - F1: in Plan the rim token is a back arrow to the level select (the board stays in Plan behind it; PLAY on the same
    //   card returns to it as it was, another card lays that level out, CAMP is on the select); from the bell's countdown
    //   on it pauses. Desktop: Esc / P is the token, and Esc on that select goes back to the board.
    // - C1: the camp's CONTINUE never lands on a results screen: cleared -> the next level's card, won -> the first level
    //   under three stars (else the last), lost -> that level, each laid out in Plan behind the carousel.
    // Captures: Logs/EmberdeepFlow/.
    public sealed class EmberdeepFlowPlayTests
    {
        const string Output="Logs/EmberdeepFlow";
        InputSettings.BackgroundBehavior background;InputSettings.EditorInputBehaviorInPlayMode editorInput;Keyboard keyboard;
        [SetUp] public void Devices()
        {
            background=InputSystem.settings.backgroundBehavior;editorInput=InputSystem.settings.editorInputBehaviorInPlayMode;
            InputSystem.settings.backgroundBehavior=InputSettings.BackgroundBehavior.IgnoreFocus;
            InputSystem.settings.editorInputBehaviorInPlayMode=InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            keyboard=InputSystem.AddDevice<Keyboard>();
        }
        [TearDown] public void Restore()
        {
            if(keyboard!=null)InputSystem.RemoveDevice(keyboard);keyboard=null;
            InputSystem.settings.backgroundBehavior=background;InputSystem.settings.editorInputBehaviorInPlayMode=editorInput;
        }
        // An unfocused editor sends OnApplicationFocus(false), which holds the game's Update still.
        static void Focus(){var g=Object.FindFirstObjectByType<FireRescueGame>();if(g)g.SendMessage("OnApplicationFocus",true);}
        static IEnumerator Wait(float seconds){float until=Time.realtimeSinceStartup+seconds;while(Time.realtimeSinceStartup<until){Focus();yield return null;}}
        IEnumerator Keys(float seconds,params Key[] keys)
        {
            float until=Time.realtimeSinceStartup+seconds;int frames=0;
            while(Time.realtimeSinceStartup<until || frames<3)
            {Focus();InputSystem.QueueStateEvent(keyboard,keys.Length>0?new KeyboardState(keys):new KeyboardState());frames++;yield return null;}
        }
        IEnumerator Tap(Key key){yield return Keys(.12f,key);yield return Keys(.08f);}
        static WorkshopButton Button(FireRescueGame game,string command)=>game.GetComponentsInChildren<WorkshopButton>(true).Single(b=>b.Command==command);
        static void Clear(FireRun run){foreach(var a in run.Animals)run.ApplyAnimalWater(a.Position,100,.6f);foreach(var t in run.Trees)if(t.State==TreeState.Burning)run.ApplyWater(t.Position,1000,.1f);}
        static void Char(FireRun run,int count){foreach(var t in run.Trees){if(count<=0)break;if(t.State==TreeState.Safe){t.State=TreeState.Burnt;t.Fuel=0;count--;}}}
        // Plays the current stage to its outcome-free clear (left Cleared / Won, not started on).
        static void ClearCurrent(FireRun run)
        {
            if(run.Phase==FirePhase.Ready)Assert.True(run.StartStage(true));
            EmberdeepTestFlow.StartPrepared(run);
            for(int i=0;i<400 && run.Phase==FirePhase.Fighting;i++){Clear(run);run.Tick(.05f,false);}
            for(int i=0;i<400 && run.AnimalsSaved<run.Animals.Length && run.Phase==FirePhase.Cleared;i++)run.Tick(.05f,false);
            Assert.That(run.Phase,Is.EqualTo(FirePhase.Cleared).Or.EqualTo(FirePhase.Won),"stage "+run.Stage+" cleared");
        }
        // Stages before `stage` cleared; `stage` laid out in Plan.
        static void AdvanceTo(FireRun run,int stage)
        {
            if(run.Phase==FirePhase.Ready)Assert.True(run.StartStage(true));
            while(run.Stage<stage){ClearCurrent(run);Assert.True(run.StartStage(true));}
        }
        static IEnumerator LoadFire()
        {
            yield return SceneManager.LoadSceneAsync(EmberdeepSession.FireScene);yield return null;yield return null;
            Focus();yield return Wait(.6f);
        }
        static IEnumerator WaitScene(string name)
        {
            float deadline=Time.realtimeSinceStartup+15;
            while(SceneManager.GetActiveScene().name!=name && Time.realtimeSinceStartup<deadline)yield return null;
            Assert.AreEqual(name,SceneManager.GetActiveScene().name);yield return null;yield return null;
        }
        static void Capture(FireRescueGame game,string name,float pitch,float fov=92)
        {
            Directory.CreateDirectory(Output);var camera=game.Player.ViewCamera;
            var rotation=camera.transform.rotation;float priorFov=camera.fieldOfView;var prior=camera.targetTexture;var active=RenderTexture.active;
            var target=new RenderTexture(1200,1100,24,RenderTextureFormat.ARGB32){antiAliasing=4};var texture=new Texture2D(1200,1100,TextureFormat.RGBA32,false);
            try
            {
                camera.transform.rotation=Quaternion.LookRotation(Vector3.ProjectOnPlane(game.Arena.forward,Vector3.up),Vector3.up)*Quaternion.Euler(pitch,0,0);camera.fieldOfView=fov;
                camera.targetTexture=target;camera.Render();RenderTexture.active=target;texture.ReadPixels(new Rect(0,0,1200,1100),0,0);texture.Apply();
                File.WriteAllBytes(Output+"/"+name+".png",texture.EncodeToPNG());
            }
            finally{camera.transform.rotation=rotation;camera.fieldOfView=priorFov;camera.targetTexture=prior;RenderTexture.active=active;target.Release();Object.Destroy(target);Object.Destroy(texture);}
        }
        // Close on the token: the coin's face from the seated eye.
        static void CaptureToken(FireRescueGame game,string name)
        {
            Directory.CreateDirectory(Output);var camera=game.Player.ViewCamera;var token=game.RimHud.Token;
            var rotation=camera.transform.rotation;float priorFov=camera.fieldOfView;var prior=camera.targetTexture;var active=RenderTexture.active;
            var target=new RenderTexture(600,600,24,RenderTextureFormat.ARGB32){antiAliasing=4};var texture=new Texture2D(600,600,TextureFormat.RGBA32,false);
            try
            {
                camera.transform.rotation=Quaternion.LookRotation(token.position-camera.transform.position,Vector3.up);camera.fieldOfView=9;
                camera.targetTexture=target;camera.Render();RenderTexture.active=target;texture.ReadPixels(new Rect(0,0,600,600),0,0);texture.Apply();
                File.WriteAllBytes(Output+"/"+name+".png",texture.EncodeToPNG());
            }
            finally{camera.transform.rotation=rotation;camera.fieldOfView=priorFov;camera.targetTexture=prior;RenderTexture.active=active;target.Release();Object.Destroy(target);Object.Destroy(texture);}
        }
        static Mesh TokenFace(EmberdeepRimHud hud)=>hud.Token.GetComponentsInChildren<MeshFilter>(true).Select(f=>f.sharedMesh)
            .Single(m=>m==EmberdeepUiIcons.Back || m==EmberdeepUiIcons.PauseBars);
        static int FreeSpot(FireRun run,int piece,int not=-1)
        {
            for(int c=0;c<run.Spots.Length;c++)if(c!=not && run.CanPlace(piece,c)==FirePlaceBlock.None)return c;
            return -1;
        }

        [UnityTest] public IEnumerator PlanTokenGoesBackToTheLevelSelectAndFromTheBellOnItPauses()
        {
            // The first level after the first with two tray pieces: one set on the board, one in hand.
            int stage=Enumerable.Range(1,EmberdeepLevels.Count-1).First(s=>EmberdeepLevels.For(s).Pieces.Towers>=2);
            EmberdeepSession.NewExpedition();var run=EmberdeepSession.Run;AdvanceTo(run,stage);
            yield return LoadFire();
            var game=Object.FindFirstObjectByType<FireRescueGame>();var hud=game.RimHud;Assert.NotNull(hud);Assert.True(hud.Built);
            Assert.AreSame(run,game.Run);Assert.AreEqual(stage,run.Stage);Assert.AreEqual(FirePhase.Preparing,run.Phase);Assert.Less(run.CountdownRemaining,0);
            Assert.GreaterOrEqual(run.Pieces.Length,2);

            // Plan: the coin shows the back arrow.
            Assert.True(game.TokenGoesBack);Assert.True(hud.TokenVisible);Assert.True(hud.TokenShowsBack);Assert.AreSame(EmberdeepUiIcons.Back,TokenFace(hud));
            Capture(game,"1-plan-back-token",50);CaptureToken(game,"1b-token-back");

            // One piece set, another in hand.
            int set=FreeSpot(run,0);Assert.GreaterOrEqual(set,0);
            Assert.True(game.CarryPiece(0,game.SpotWorld(set)));Assert.True(game.DropCarried());Assert.True(run.Pieces[0].Placed);
            int held=FreeSpot(run,1,set);Assert.GreaterOrEqual(held,0);
            Assert.True(game.CarryPiece(1,game.SpotWorld(held)));Assert.AreEqual(1,game.CarriedPiece);

            // Desktop Esc is the token: back to the level select on this level, the board left in Plan.
            yield return Tap(Key.Escape);
            Assert.True(game.LevelSelectOpen,"Esc in Plan: the level select");Assert.False(game.PauseOpen,"not the pause menu");
            Assert.AreEqual(stage,game.SelectedLevel);Assert.AreEqual(stage,run.Stage);Assert.AreEqual(FirePhase.Preparing,run.Phase);
            Assert.AreEqual(-1,game.CarriedPiece,"the piece in hand went back to the tray");Assert.False(run.Pieces[1].Placed);
            Assert.True(run.Pieces[0].Placed,"pieces set stay set");
            yield return Wait(.5f);
            Assert.True(game.LevelSelectVisible);Assert.True(game.RayAllowed);
            Assert.False(hud.TokenVisible,"the rim stands down under the carousel");Assert.False(hud.BellVisible);
            Assert.True(Button(game,"Level camp").gameObject.activeInHierarchy,"CAMP: the way to the camp from here");
            Assert.True(Button(game,"Level play").Interactable);
            Capture(game,"2-plan-level-select",14);

            // Esc again: back to the same board as it was.
            yield return Tap(Key.Escape);
            Assert.False(game.LevelSelectOpen);Assert.AreEqual(stage,run.Stage);Assert.AreEqual(FirePhase.Preparing,run.Phase);
            Assert.True(run.Pieces[0].Placed);yield return Wait(.2f);Assert.True(hud.TokenVisible);Assert.True(hud.BellVisible);

            // The token (poke path's action) -> PLAY on the same card: the same board, nothing rebuilt.
            var grove=game.Arena.Find("Incident forest");Assert.NotNull(grove);
            Assert.True(game.PressRimToken());Assert.True(game.LevelSelectOpen);yield return Wait(.3f);
            Button(game,"Level play").Press();yield return null;
            Assert.False(game.LevelSelectOpen);Assert.True(run.Pieces[0].Placed);Assert.AreSame(grove,game.Arena.Find("Incident forest"),"same board");

            // The token -> the previous card: that level laid out in Plan behind the carousel; PLAY plays it.
            Assert.True(game.PressRimToken());game.BrowseLevel(-1);yield return Wait(FireRescueGame.BrowseSettle+.4f);
            Assert.AreEqual(stage-1,run.Stage);Assert.AreEqual(FirePhase.Preparing,run.Phase);Assert.True(game.LevelSelectOpen);
            Button(game,"Level play").Press();yield return Wait(.3f);
            Assert.False(game.LevelSelectOpen);Assert.AreEqual(stage-1,run.Stage);Assert.True(hud.TokenShowsBack);

            // The bell: from the countdown on the coin carries the pause bars and pauses.
            Assert.True(game.StrikeBell());Assert.False(game.TokenGoesBack);yield return null;yield return null;
            Assert.False(hud.TokenShowsBack);Assert.AreSame(EmberdeepUiIcons.PauseBars,TokenFace(hud));
            Assert.True(game.PressRimToken());Assert.True(game.PauseOpen);Assert.False(game.LevelSelectOpen);
            float counting=run.CountdownRemaining;yield return Wait(.3f);Assert.AreEqual(counting,run.CountdownRemaining,"the countdown holds under the pause");
            game.ClosePause();
            EmberdeepTestFlow.StartPrepared(run);yield return Wait(.2f);Assert.AreEqual(FirePhase.Fighting,run.Phase);
            Assert.False(hud.TokenShowsBack);CaptureToken(game,"3-token-pause");
            yield return Tap(Key.Escape);Assert.True(game.PauseOpen,"Esc in the fight: the pause menu");Assert.False(game.LevelSelectOpen);
            yield return Tap(Key.Escape);Assert.False(game.PauseOpen);
        }

        // A Plan line cut by the back token is not counted heard: the spirit leaves and the line comes back with PLAY.
        [UnityTest] public IEnumerator BackTokenMidLineSendsTheSpiritAwayAndPlayBringsTheLineBack()
        {
            if(!Resources.Load<AudioClip>(Lines.PlanTower.Resource))Assert.Ignore("no TOWER HILL Plan clip recorded: no intro (ship-safe)");
            var saved=Lines.Plan.Select(l=>PlayerPrefs.HasKey(EmberdeepPlanSpirit.Key(l))?(int?)PlayerPrefs.GetInt(EmberdeepPlanSpirit.Key(l)):null).ToArray();
            EmberdeepPlanSpirit.Enabled=true;EmberdeepForestSpirit.VoiceSpeed=3; // a line long enough to cut
            try
            {
                EmberdeepSession.NewExpedition();EmberdeepPlanSpirit.ResetAll();AdvanceTo(EmberdeepSession.Run,EmberdeepPlanSpirit.TowerStage);
                yield return LoadFire();
                var game=Object.FindFirstObjectByType<FireRescueGame>();var hud=game.RimHud;
                float until=Time.realtimeSinceStartup+EmberdeepForestSpirit.ArriveSeconds+3;
                while(Time.realtimeSinceStartup<until && !(game.PlanSpirit && game.PlanLine!=null && game.PlanSpirit.Line==game.PlanLine)){Focus();yield return null;}
                Assert.AreSame(Lines.PlanTower,game.PlanLine,"the intro line plays");Assert.True(game.IntroPlaying);
                Assert.True(hud.TokenVisible,"the token stays through the line");Assert.True(hud.TokenShowsBack);Assert.False(game.StrikeBell());

                Assert.True(game.PressRimToken());yield return Wait(.3f);
                Assert.True(game.LevelSelectOpen);Assert.False(game.IntroPlaying,"the spirit is sent away");
                Assert.False(EmberdeepPlanSpirit.Heard(Lines.PlanTower),"cut mid-speech: not counted heard");

                Button(game,"Level play").Press();
                until=Time.realtimeSinceStartup+EmberdeepForestSpirit.ArriveSeconds+3;
                while(Time.realtimeSinceStartup<until && !(game.PlanSpirit && game.PlanSpirit.Line==Lines.PlanTower)){Focus();yield return null;}
                Assert.AreSame(Lines.PlanTower,game.PlanLine,"PLAY on the same card: the line again");Assert.True(game.IntroPlaying);
            }
            finally
            {
                EmberdeepForestSpirit.VoiceSpeed=1;EmberdeepPlanSpirit.Enabled=EmberdeepPlayTestDefaults.PlanIntro;
                for(int i=0;i<Lines.Plan.Length;i++){var k=EmberdeepPlanSpirit.Key(Lines.Plan[i]);if(saved[i].HasValue)PlayerPrefs.SetInt(k,saved[i].Value);else PlayerPrefs.DeleteKey(k);}
                PlayerPrefs.Save();
            }
        }

        public enum LeftOn {Cleared,Won,Lost}
        // The camp's CONTINUE (EmberdeepCamp.EnterFireground, which its button ends in after any first-play question).
        [UnityTest] public IEnumerator ContinueFromTheCampOpensTheLevelSelectNeverTheResults([Values] LeftOn left)
        {
            EmberdeepSession.NewExpedition();var run=EmberdeepSession.Run;int last=run.StageCount-1,expect;
            switch(left)
            {
                case LeftOn.Cleared:AdvanceTo(run,2);ClearCurrent(run);expect=3;break;
                case LeftOn.Won:
                    AdvanceTo(run,last);ClearCurrent(run);Assert.AreEqual(FirePhase.Won,run.Phase);
                    for(int i=0;i<=last;i++)run.IncidentStars[i]=3;run.IncidentStars[4]=2;expect=4;break;
                default:AdvanceTo(run,2);EmberdeepTestFlow.StartPrepared(run);Char(run,run.BurnLimit);run.Tick(.05f,false);expect=2;break;
            }
            Assert.AreEqual(left==LeftOn.Lost?FirePhase.Lost:left==LeftOn.Won?FirePhase.Won:FirePhase.Cleared,run.Phase);
            run.EvacuateSafeAnimals(); // as leaving the fireground does (ReturnToMenu)
            int coins=run.Coins;var stars=(int[])run.IncidentStars.Clone();

            yield return SceneManager.LoadSceneAsync(EmberdeepSession.CampScene);yield return null;yield return null;
            var camp=Object.FindFirstObjectByType<EmberdeepCamp>();Assert.NotNull(camp);camp.SendMessage("OnApplicationFocus",true);
            // Focus once: every OnApplicationFocus(true) re-centres the camp menu and restarts its placement.
            float deadline=Time.realtimeSinceStartup+10;while(!camp.IsPlaced && Time.realtimeSinceStartup<deadline)yield return null;
            Assert.True(camp.IsPlaced);yield return null;
            Assert.True(camp.GetComponentsInChildren<WorkshopButton>(true).Any(b=>b.Command=="Continue"),"the camp offers CONTINUE");
            camp.EnterFireground();yield return WaitScene(EmberdeepSession.FireScene);

            var game=Object.FindFirstObjectByType<FireRescueGame>();Assert.NotNull(game);Assert.AreSame(run,game.Run);
            Focus();yield return null;
            Assert.True(game.LevelSelectOpen,"CONTINUE opens the level select");Assert.AreEqual(expect,game.SelectedLevel,"on the "+left+" run's card");
            Assert.AreEqual(expect,run.Stage,"that level laid out");Assert.AreEqual(FirePhase.Preparing,run.Phase,"in Plan behind the carousel");
            Assert.AreEqual(coins,run.Coins,"nothing paid twice");CollectionAssert.AreEqual(stars,run.IncidentStars,"no stars rewritten");
            yield return Wait(FireRescueGame.ResultsDelay+FireRescueGame.ResultsRise+.4f);
            Assert.False(game.ResultsVisible,"never the results");Assert.True(game.LevelSelectVisible);
            Assert.False(Button(game,"Results credits").gameObject.activeInHierarchy,"no victory credits again");
            Assert.AreEqual(EmberdeepSession.FireScene,SceneManager.GetActiveScene().name,"still on the fireground");
            Capture(game,"4-continue-"+left.ToString().ToLowerInvariant(),14);

            Button(game,"Level play").Press();yield return Wait(.3f);
            Assert.False(game.LevelSelectOpen);Assert.AreEqual(expect,run.Stage);Assert.AreEqual(FirePhase.Preparing,run.Phase);
            Assert.True(game.TokenGoesBack);Assert.True(game.RimHud.TokenShowsBack);
        }
    }
}
