using System.Collections;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace FireRescue.Tests
{
    // Owner 2026-12-03 water round, live on the desktop seat (mouse = the palm ray, SPACE = the gem press): the mouse at a back
    // tree's root behind a front tree, then a short spray. Both trees lose heat (the stream flies through the front crown
    // and splashes at the back root), and no aim ring is drawn. Then a burning sheep's flame pin. Writes review captures to
    // .agents/local/captures/emberdeep-water-2026-12-03 (outside Assets: the project root's working notes).
    public sealed class EmberdeepWaterCapturePlayTests
    {
        const string Folder="../.agents/local/captures/emberdeep-water-2026-12-03";
        static string Root=>Path.GetFullPath(Path.Combine(Application.dataPath,Folder));
        Mouse mouse;Keyboard keyboard;bool hadHand;int savedHand;
        InputSettings.BackgroundBehavior background;InputSettings.EditorInputBehaviorInPlayMode editorInput;
        [SetUp] public void Setup()
        {
            hadHand=PlayerPrefs.HasKey(EmberdeepWaterHand.PrefsKey);savedHand=PlayerPrefs.GetInt(EmberdeepWaterHand.PrefsKey,0);EmberdeepWaterHand.Set(true);
            background=InputSystem.settings.backgroundBehavior;editorInput=InputSystem.settings.editorInputBehaviorInPlayMode;
            InputSystem.settings.backgroundBehavior=InputSettings.BackgroundBehavior.IgnoreFocus;
            InputSystem.settings.editorInputBehaviorInPlayMode=InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            mouse=InputSystem.AddDevice<Mouse>();keyboard=InputSystem.AddDevice<Keyboard>();
        }
        [TearDown] public void Cleanup()
        {
            InputSystem.RemoveDevice(mouse);InputSystem.RemoveDevice(keyboard);
            InputSystem.settings.backgroundBehavior=background;InputSystem.settings.editorInputBehaviorInPlayMode=editorInput;
            if(hadHand)PlayerPrefs.SetInt(EmberdeepWaterHand.PrefsKey,savedHand);else PlayerPrefs.DeleteKey(EmberdeepWaterHand.PrefsKey);
            EmberdeepWaterHand.Reload();EmberdeepSession.NewExpedition();
        }
        IEnumerator Frames(int count,Vector2 pointer,bool space=false)
        {
            for(int i=0;i<count;i++)
            {
                InputSystem.QueueStateEvent(mouse,new MouseState{position=pointer});
                InputSystem.QueueStateEvent(keyboard,space?new KeyboardState(Key.Space):new KeyboardState());yield return null;
            }
        }

        [UnityTest] public IEnumerator SprayingPastAFrontCrownWatersBothTreesAndDrawsNoRing()
        {
            Directory.CreateDirectory(Root);
            EmberdeepSession.NewExpedition();var run=EmberdeepSession.Run;
            typeof(FireRun).GetProperty("Stage").SetValue(run,1);Assert.IsTrue(run.StartStage(true));
            yield return SceneManager.LoadSceneAsync(EmberdeepSession.FireScene);yield return null;yield return null;
            var game=Object.FindFirstObjectByType<FireRescueGame>();Assert.NotNull(game);
            game.SendMessage("OnApplicationFocus",true);game.SendMessage("OnApplicationPause",false);
            EmberdeepTestFlow.StartPrepared(run);game.Refresh();yield return null;
            var camera=game.Player.ViewCamera;var arena=game.Arena;
            // A front tree with a tree straight behind it (same column) whose root the desktop palm's arc reaches through the
            // front crown.
            int front=-1,back=-1;Vector2 pointer=default;
            for(int i=0;i<run.Trees.Length && back<0;i++)for(int j=0;j<run.Trees.Length && back<0;j++)
            {
                var a=run.Trees[i].Position;var b=run.Trees[j].Position;
                if(Mathf.Abs(a.x-b.x)>.05f || b.z-a.z<1 || b.z-a.z>1.3f)continue;
                foreach(var t in run.Trees){t.State=TreeState.Safe;t.Heat=0;t.Wetness=0;}
                run.Trees[i].State=run.Trees[j].State=TreeState.Burning;run.Trees[i].Heat=run.Trees[j].Heat=90;
                var root=camera.WorldToScreenPoint(arena.TransformPoint(b-Vector3.up*FireRun.TrunkColumn+Vector3.back*.15f));
                yield return Frames(2,new Vector2(root.x,root.y));
                if(game.LastPalmShot.Aiming && game.LastPalmShot.Crossed>=2 && game.AimVfx.LastHasImpact){front=i;back=j;pointer=new Vector2(root.x,root.y);}
            }
            Assert.GreaterOrEqual(back,0,"a front/back pair whose root aim flies through the front crown");
            yield return Frames(3,pointer);
            Assert.Zero(EmberdeepPalmAimPlayTests.Unexplained(game.AimVfx,arena),"no aim ring");
            var between=arena.TransformPoint((run.Trees[front].Position+run.Trees[back].Position)*.5f-Vector3.up*.4f);
            Capture(camera,between,"1-aim-past-front-crown");
            Review(camera,arena,between,new Vector3(-2.6f,1.6f,-1.2f),"1b-aim-side");
            float frontHeat=run.Trees[front].Heat,backHeat=run.Trees[back].Heat;
            yield return Frames(12,pointer,true);
            Capture(camera,between,"2-spraying-through-front-crown");
            Review(camera,arena,between,new Vector3(-2.6f,1.6f,-1.2f),"2b-spraying-side");
            yield return Frames(20,pointer,true);yield return Frames(2,pointer);
            Debug.Log($"[EmberdeepWater capture] stage 1 front tree {front} heat {frontHeat:0}->{run.Trees[front].Heat:0}, back tree {back} heat {backHeat:0}->{run.Trees[back].Heat:0}");
            Assert.Less(run.Trees[front].Heat,frontHeat-5,"the front tree the stream flies through takes water");
            Assert.Less(run.Trees[back].Heat,backHeat-5,"the aimed back tree takes the splash");

            // A burning sheep: the trees' flame pin over it, bar = Health.
            var sheep=run.Animals[0];sheep.OnFire=true;sheep.State=AnimalState.Waiting;sheep.HeldBy=-1;sheep.Health=.6f;
            yield return Frames(3,new Vector2(4,Screen.height-4));
            Assert.AreEqual(1,game.TreeReadout.SheepPins);
            Capture(camera,arena.TransformPoint(sheep.Position+Vector3.up*.6f),"3-burning-sheep-pin");
            // From behind and above the flock (the trees stand between the seat and the sheep).
            Review(camera,arena,arena.TransformPoint(sheep.Position+Vector3.up*.9f),new Vector3(.9f,2.6f,2.2f),"3b-burning-sheep-pin-behind");
            game.ReturnToMenu();yield return null;
        }

        // A second look from a review camera offset (arena units) from the focus, same render settings as the seat camera.
        // The readout's pins face the seat camera, so they read edge-on from far off its line; keep offsets moderate.
        static void Review(Camera seat,Transform arena,Vector3 focus,Vector3 offset,string name)
        {
            var go=new GameObject("Water review camera");
            try
            {
                var camera=go.AddComponent<Camera>();camera.CopyFrom(seat);camera.enabled=false;
                camera.transform.position=focus+arena.TransformVector(offset);camera.transform.LookAt(focus,Vector3.up);camera.fieldOfView=40;
                Capture(camera,focus,name);
            }
            finally{Object.Destroy(go);}
        }
        static void Capture(Camera camera,Vector3 focus,string name)
        {
            const int width=1920,height=1080,cropW=760,cropH=480;
            var target=new RenderTexture(width,height,24);var prior=camera.targetTexture;var active=RenderTexture.active;
            var pixels=new Texture2D(width,height,TextureFormat.RGB24,false);Texture2D crop=null;
            try
            {
                camera.targetTexture=target;camera.aspect=width/(float)height;camera.Render();
                RenderTexture.active=target;pixels.ReadPixels(new Rect(0,0,width,height),0,0);pixels.Apply();
                File.WriteAllBytes($"{Root}/{name}.png",pixels.EncodeToPNG());
                var at=camera.WorldToViewportPoint(focus);
                int x=Mathf.Clamp(Mathf.RoundToInt(at.x*width)-cropW/2,0,width-cropW),y=Mathf.Clamp(Mathf.RoundToInt(at.y*height)-cropH/2,0,height-cropH);
                crop=new Texture2D(cropW,cropH,TextureFormat.RGB24,false);crop.SetPixels(pixels.GetPixels(x,y,cropW,cropH));crop.Apply();
                File.WriteAllBytes($"{Root}/{name}-crop.png",crop.EncodeToPNG());
            }
            finally
            {
                camera.targetTexture=prior;camera.ResetAspect();RenderTexture.active=active;
                Object.Destroy(pixels);Object.Destroy(target);if(crop)Object.Destroy(crop);
            }
        }
    }
}
