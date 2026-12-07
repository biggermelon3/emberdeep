using System.Collections;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace FireRescue.Tests
{
    // RAIN FAN in the real fireground (owner 2026-12-03, LoopSpec §3.8): the production session (no playtest switch), the
    // fan unlocked by the dev override (no shipped level flags it yet). Editor IsXR is false: hands are synthetic samples
    // through FireRescueGame.SampleSpells. Writes captures to Logs/EmberdeepFan/ (rewritten each run).
    public sealed class EmberdeepFanPlayTests
    {
        const string Output="Logs/EmberdeepFan";
        FireRescueGame game;int waterHint,fanHint;
        UnityEngine.InputSystem.InputSettings.BackgroundBehavior background;
        UnityEngine.InputSystem.InputSettings.EditorInputBehaviorInPlayMode editorInput;
        [SetUp] public void Save()
        {
            var settings=UnityEngine.InputSystem.InputSystem.settings;background=settings.backgroundBehavior;editorInput=settings.editorInputBehaviorInPlayMode;
            settings.backgroundBehavior=UnityEngine.InputSystem.InputSettings.BackgroundBehavior.IgnoreFocus;
            settings.editorInputBehaviorInPlayMode=UnityEngine.InputSystem.InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            waterHint=PlayerPrefs.GetInt(EmberdeepFirstHints.Key(EmberdeepFirstHints.Move.Water),-1);
            fanHint=PlayerPrefs.GetInt(EmberdeepFirstHints.Key(EmberdeepFirstHints.Move.Fan),-1);
            Directory.CreateDirectory(Output);
        }
        [TearDown] public void Restore()
        {
            if(game)game.enabled=false;
            FireRun.FanDevOverride=false;EmberdeepSession.NewExpedition();
            void Put(EmberdeepFirstHints.Move m,int v){if(v<0)PlayerPrefs.DeleteKey(EmberdeepFirstHints.Key(m));else PlayerPrefs.SetInt(EmberdeepFirstHints.Key(m),v);}
            Put(EmberdeepFirstHints.Move.Water,waterHint);Put(EmberdeepFirstHints.Move.Fan,fanHint);
            UnityEngine.InputSystem.InputSystem.settings.backgroundBehavior=background;UnityEngine.InputSystem.InputSystem.settings.editorInputBehaviorInPlayMode=editorInput;
        }
        static IEnumerator Wait(float seconds){float until=Time.realtimeSinceStartup+seconds;while(Time.realtimeSinceStartup<until)yield return null;}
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
                if(!run.StartStage(true))break;
            }
        }
        IEnumerator Enter(int stage)
        {
            Assert.False(EmberdeepSession.PlaytestAllSpells,"The production session");
            EmberdeepSession.NewExpedition();var run=EmberdeepSession.Run;
            if(stage>0)AdvanceTo(run,stage);else run.StartStage(true);
            Assert.AreEqual(stage,run.Stage);
            yield return SceneManager.LoadSceneAsync(EmberdeepSession.FireScene);yield return null;yield return null;
            game=Object.FindFirstObjectByType<FireRescueGame>();Assert.NotNull(game);
            game.SendMessage("OnApplicationFocus",true);game.SendMessage("OnApplicationPause",false);
            yield return Wait(1.2f); // the rim re-measures the plinth every second
            EmberdeepTestFlow.StartPrepared(game.Run);game.Refresh();yield return null;
            Assert.AreEqual(FirePhase.Fighting,game.Run.Phase);
        }
        static EmberdeepSpellHand Hand(Vector3 at,Vector3 normal,Vector3 forward,float curl=0)
        {
            return new EmberdeepSpellHand{Valid=true,Contact=at,Frame=Quaternion.LookRotation(forward,normal),CurlsValid=true,
                Index=curl,Middle=curl,Ring=curl,Little=curl,Open=curl<.2f,PointValid=true,
                Wrist=at-forward*.05f,IndexBase=at+forward*.04f,TipMask=31,
                ThumbTip=at+forward*.03f,IndexTip=at+forward*.12f,MiddleTip=at+forward*.12f,RingTip=at+forward*.11f,LittleTip=at+forward*.09f};
        }
        // Both palms in front of the chest, pushed so the fan's centre lane lands on target (world).
        (EmberdeepSpellHand left,EmberdeepSpellHand right) Push(Vector3 target,float curl=0)
        {
            var eye=game.Player.ViewCamera.transform.position;
            var flat=Vector3.ProjectOnPlane(target-eye,Vector3.up).normalized;var side=Vector3.Cross(Vector3.up,flat).normalized;
            var middle=eye+flat*.3f+Vector3.down*.22f;
            float speed=FireEquipment.Get(FireEquipmentId.RainFan).Speed*.75f; // FireRescueGame.FanVelocity (no fan upgrades)
            var normal=WaterJet.AimVelocity(middle,target,speed).normalized;
            return (Hand(middle-side*.11f,normal,Vector3.up,curl),Hand(middle+side*.11f,normal,Vector3.up,curl));
        }
        static void Capture(FireRescueGame game,string name,Vector3 look,float fov)
        {
            var view=game.Player.ViewCamera;var from=view.transform.position;var go=new GameObject("Capture camera");var camera=go.AddComponent<Camera>();
            var target=new RenderTexture(1400,1000,24,RenderTextureFormat.ARGB32){antiAliasing=4};var texture=new Texture2D(1400,1000,TextureFormat.RGBA32,false);var active=RenderTexture.active;
            try
            {
                camera.CopyFrom(view);camera.nearClipPlane=.005f;camera.fieldOfView=fov;
                go.transform.SetPositionAndRotation(from,Quaternion.LookRotation(look-from,Vector3.up));
                camera.targetTexture=target;camera.Render();RenderTexture.active=target;texture.ReadPixels(new Rect(0,0,1400,1000),0,0);texture.Apply();
                File.WriteAllBytes(Output+"/"+name+".png",texture.EncodeToPNG());
            }
            finally{RenderTexture.active=active;camera.targetTexture=null;target.Release();Object.Destroy(target);Object.Destroy(texture);Object.Destroy(go);}
        }

        [UnityTest] public IEnumerator ALockedLevelNeverArmsTheFan()
        {
            yield return Enter(1);var run=game.Run;Assert.False(run.FanUnlocked);float gem=run.MagicWater;
            var hands=Push(game.Arena.TransformPoint(new Vector3(0,0,4)));
            for(int i=0;i<20;i++){game.SampleSpells(hands.left,hands.right,.1f);yield return null;}
            Assert.False(game.FanSpell.Ready);Assert.False(game.FanSpraying);Assert.AreEqual(gem,run.MagicWater,.01f);
            Assert.False(game.SpellVfx.StripVisible);
        }
        [UnityTest] public IEnumerator TheFanSoaksTheMeadowFromTheGemWithItsFootprintSoundAndFirstHint()
        {
            FireRun.FanDevOverride=true;
            PlayerPrefs.SetInt(EmberdeepFirstHints.Key(EmberdeepFirstHints.Move.Water),EmberdeepFirstHints.Shows); // palm water learned
            PlayerPrefs.DeleteKey(EmberdeepFirstHints.Key(EmberdeepFirstHints.Move.Fan));
            yield return Enter(4);var run=game.Run;Assert.True(run.FanUnlocked);Assert.True(run.Grass.Length>4,"HAYFIELD's meadow");
            yield return null;yield return null;
            Assert.True(game.Hints && game.Hints.Visible,"The first-time ghost shows the push");Assert.AreEqual(EmberdeepFirstHints.Move.Fan,game.Hints.Showing);
            var eye=game.Player.ViewCamera.transform.position;
            Capture(game,"0-fan-hint",game.Hints.Demo.transform.position,70);
            // The meadow's middle: the mean of its patches.
            var meadow=Vector3.zero;foreach(var g in run.Grass)meadow+=g.Position;meadow/=run.Grass.Length;meadow.y=0;
            // JAGGED 2026-12-04: HAYFIELD's meadow lost its back row, so the mean fell between patches, .77 from a starting grass fire; aim at the patch nearest it (where the mean sat before).
            {var mid=meadow;meadow=run.Grass.OrderBy(g=>Vector3.Distance(g.Position,mid)).First().Position;meadow.y=0;}
            var target=game.Arena.TransformPoint(meadow);var hands=Push(target);
            float gem=run.MagicWater;
            for(int i=0;i<6;i++){game.SampleSpells(hands.left,hands.right,.1f);yield return null;}
            Assert.True(game.FanSpell.Ready);Assert.False(game.FanSpell.Active,"Arming takes a second");
            Assert.True(game.SpellVfx.StripVisible,"The footprint grows while it arms");Assert.AreEqual(gem,run.MagicWater,.01f,"Arming is free");
            for(int i=0;i<5;i++)game.SampleSpells(hands.left,hands.right,.1f);
            Assert.True(game.FanSpell.Active);
            yield return Wait(.6f);
            Assert.True(game.FanSpraying);Assert.Less(run.MagicWater,gem-FireRun.FanGemFlow*.3f,"From the gem");
            Assert.True(game.SpellVfx.StripVisible);Assert.AreEqual(FireRun.FanStreams,game.SpellVfx.StripCount,"Every stream lands (seven since 2026-12-06)");
            Assert.That(game.SpellVfx.StripRadius,Is.EqualTo((.6f+FireEquipment.Get(FireEquipmentId.RainFan).Width)*FireMiniature.Scale).Within(1e-3f));
            Assert.True(game.FanAudio.Playing,"The placeholder spray sound");Assert.Greater(game.FanAudio.CurrentVolume,0);
            Assert.False(game.Hints.Visible,"No ghost while the fan sprays");
            int soaked=run.Grass.Count(g=>g.Wetness>=EmberdeepBoardTuning.WetBlock);
            Capture(game,"1-fan-meadow",target,62);
            Capture(game,"1b-fan-meadow-seat",game.Arena.TransformPoint(new Vector3(0,0,4.6f)),92);
            yield return Wait(.6f);
            int soakedLater=run.Grass.Count(g=>g.Wetness>=EmberdeepBoardTuning.WetBlock);
            File.WriteAllText(Output+"/numbers.txt",$"gem {gem:0.0} -> {run.MagicWater:0.0} after ~1.2 s of fan\nmeadow patches soaked {soaked} at .6 s, {soakedLater} at 1.2 s of {run.Grass.Length}\n"+
                $"grass burning {run.Grass.Count(g=>g.State==TreeState.Burning)}, saved {run.Grass.Count(g=>g.State==TreeState.Saved)}\n");
            Assert.GreaterOrEqual(soakedLater,3,"A wide swath of the meadow is wet");
            Assert.Zero(run.Grass.Count(g=>g.State==TreeState.Burning && Vector3.Distance(g.Position,meadow)<1),"Grass in the middle of the swath is out");
            // Close the hands: it stops at once, and the sound fades.
            game.SampleSpells(hands.left,Hand(hands.right.Contact,hands.right.Normal,Vector3.up,.95f),.02f);
            Assert.False(game.FanSpell.Active);Assert.False(game.FanSpell.Ready);yield return null;Assert.False(game.FanSpraying);
            yield return Wait(.4f);Assert.False(game.FanAudio.Playing,"Faded out");Assert.False(game.SpellVfx.StripVisible);
            Assert.AreEqual(1,game.FanSprays);Assert.AreEqual(1,EmberdeepFirstHints.Count(EmberdeepFirstHints.Move.Fan),"One performance counted");
        }
        [UnityTest] public IEnumerator DesktopKeyThreeFansWhereTheMousePoints()
        {
            FireRun.FanDevOverride=true;
            yield return Enter(4);var run=game.Run;
            var keyboard=UnityEngine.InputSystem.InputSystem.AddDevice<UnityEngine.InputSystem.Keyboard>();
            var mouse=UnityEngine.InputSystem.InputSystem.AddDevice<UnityEngine.InputSystem.Mouse>();
            try
            {
                var meadow=Vector3.zero;foreach(var g in run.Grass)meadow+=g.Position;meadow/=run.Grass.Length;meadow.y=0;
                var screen=game.Player.ViewCamera.WorldToScreenPoint(game.Arena.TransformPoint(meadow));float gem=run.MagicWater;
                float until=Time.realtimeSinceStartup+.5f;int frames=0;
                while(Time.realtimeSinceStartup<until || frames<4)
                {
                    UnityEngine.InputSystem.InputSystem.QueueStateEvent(mouse,new UnityEngine.InputSystem.LowLevel.MouseState{position=new Vector2(screen.x,screen.y)});
                    UnityEngine.InputSystem.InputSystem.QueueStateEvent(keyboard,new UnityEngine.InputSystem.LowLevel.KeyboardState(UnityEngine.InputSystem.Key.Digit3));frames++;yield return null;
                }
                Assert.True(game.FanSpraying);Assert.Less(run.MagicWater,gem);Assert.True(game.SpellVfx.StripVisible);
                Capture(game,"2-desktop-fan",game.Arena.TransformPoint(meadow),62);
            }
            finally{UnityEngine.InputSystem.InputSystem.RemoveDevice(keyboard);UnityEngine.InputSystem.InputSystem.RemoveDevice(mouse);}
        }
    }
}
