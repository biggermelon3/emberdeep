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
    // Owner 2026-12-05 round 2, items 20-21 (wind you can see) and the item 18 capture: EmberdeepWind (the eased wind and the
    // shader's _EmberdeepWind), the board's streaks, the V2 surface's sway in both passes, and captures of a windy level in
    // Plan and the fight plus the water marks (Logs/EmberdeepWind2).
    public sealed class EmberdeepWindPlayTests
    {
        const string Folder="Logs/EmberdeepWind2";
        static FireRun Board(int stage,bool prepare)
        {
            var run=new FireRun(true);typeof(FireRun).GetProperty("Stage").SetValue(run,stage);run.LevelOverride=EmberdeepLevels.GeneratedGrid(stage);
            Assert.IsTrue(run.StartStage(prepare));return run;
        }
        static Vector4 Global=>Shader.GetGlobalVector(EmberdeepWind.WindId);

        [Test] public void TheDriverEasesAShiftSwellsAndDropsToZero()
        {
            var go=new GameObject("Wind driver");
            try
            {
                var wind=go.AddComponent<EmberdeepWind>();
                var run=Board(1,false);Assert.AreEqual(FirePhase.Fighting,run.Phase);
                run.WindOverride=new FireWindPlan(0,1,2.25f,90,.5f);
                wind.Tick(.05f,run,null,false,true);
                Assert.AreEqual(1,wind.Strength,1e-4f,"the first look snaps to the run's wind");Assert.AreEqual(0,wind.Degrees,1e-3f);
                Assert.AreEqual(1,Global.z,1e-4f,"the global is world downwind x strength");Assert.LessOrEqual(Global.w,.06f,"the swell only starts (the warning is on from the start here)");
                float swell=0;
                for(int i=0;i<200 && run.Elapsed<run.WindPlan.ShiftAt+.05f;i++){run.Tick(.05f,false);wind.Tick(.05f,run,null,false,true);swell=Mathf.Max(swell,wind.Swell);}
                Assert.Greater(run.Elapsed,run.WindPlan.ShiftAt);Assert.Greater(swell,.5f,"the warning swells the gusts");
                Assert.Greater(wind.Degrees,1);Assert.Less(wind.Degrees,89,"the crowns turn with the shift, not snap");
                Assert.Greater(wind.Strength,.5f);
                for(int i=0;i<40;i++){run.Tick(.05f,false);wind.Tick(.05f,run,null,false,true);}
                Assert.AreEqual(90,wind.Degrees,.5f);Assert.AreEqual(.5f,wind.Strength,.01f);
                Assert.AreEqual(.5f,Global.x,.01f);Assert.AreEqual(0,Global.z,.01f);Assert.Less(Global.w,swell,"the swell falls after the shift");
                Assert.AreEqual(Global.x,EmberdeepWind.World.x,1e-5f,"the fire particles lean by the same wind");
                // A menu over the board (calm), the legacy flow and a disabled driver: no wind.
                wind.Tick(.05f,run,null,true,true);Assert.AreEqual(Vector4.zero,Global);
                for(int i=0;i<40;i++)wind.Tick(.05f,run,null,false,true);Assert.AreEqual(.5f,((Vector3)Global).magnitude,.01f,"after a menu the wind picks up again");
                var legacy=new FireRun();legacy.StartStage();wind.Tick(.05f,legacy,null,false,true);Assert.AreEqual(Vector4.zero,Global);
                wind.Tick(.05f,run,null,false,true);wind.enabled=false;
                Assert.AreEqual(Vector4.zero,Global);Assert.AreEqual(Vector3.zero,EmberdeepWind.World);
                // Plan (time stopped, dt 0): the level's wind shows at once.
                wind.enabled=true;var plan=Board(1,true);Assert.AreEqual(FirePhase.Preparing,plan.Phase);
                plan.WindOverride=new FireWindPlan(90,.7f);wind.Tick(0,plan,null,false,true);
                Assert.AreEqual(.7f,wind.Strength,1e-4f);Assert.AreEqual(.7f,Global.x,1e-4f,"static lean in Plan");
            }
            finally{Object.DestroyImmediate(go);}
            Assert.AreEqual(Vector4.zero,Global,"destroyed: no wind left behind");
        }

        [Test] public void StreaksBlowOnlyWithWindGrowWithItAndSkimTheTiles()
        {
            var root=new GameObject("Wind streak probe");var view=new GameObject("View");
            try
            {
                var camera=view.AddComponent<Camera>();camera.transform.position=new Vector3(0,8,-4);camera.transform.LookAt(new Vector3(0,0,6));
                var fx=new GameObject("FX").AddComponent<EmberdeepEnvironmentVfx>();fx.Initialize(root.transform);Assert.NotNull(fx.Wind);
                Assert.AreEqual(0,fx.transform.childCount,"the driver lives on the effect's own object");
                var run=Board(1,true);
                run.WindOverride=new FireWindPlan(0,0);fx.Tick(.1f,true,camera,run);
                Assert.AreEqual(0,fx.LastStreaks+fx.LastLowStreaks+fx.LastLeaves,"a calm level stays calm");Assert.AreEqual(Vector4.zero,Global);
                int last=0,lastLow=0,lastLeaves=0;
                foreach(float s in new[]{.4f,.7f,1f})
                {
                    run.WindOverride=new FireWindPlan(90,s);fx.Tick(.1f,true,camera,run);
                    Assert.Greater(fx.LastStreaks,last);Assert.Greater(fx.LastLowStreaks,lastLow);Assert.Greater(fx.LastLeaves,lastLeaves,"more wind, more streaks and leaves");
                    last=fx.LastStreaks;lastLow=fx.LastLowStreaks;lastLeaves=fx.LastLeaves;
                    Assert.LessOrEqual(fx.TriangleCount,EmberdeepEnvironmentVfx.MaximumTriangles);
                    Assert.AreEqual(s,((Vector3)Global).magnitude,1e-3f);
                }
                Assert.AreEqual(EmberdeepEnvironmentVfx.BoardStreaks,last);Assert.AreEqual(EmberdeepEnvironmentVfx.LowStreaks,lastLow);Assert.AreEqual(EmberdeepEnvironmentVfx.Leaves,lastLeaves);
                // The low streaks run over the tiles, under the crowns: their quads follow the high ones in the mesh.
                int burning=0;foreach(var t in run.Trees)if(t.State==TreeState.Burning)burning++;
                int quads=fx.EffectMesh.vertexCount/4,glints=quads-EmberdeepEnvironmentVfx.DustCount-10*last-8*lastLow-lastLeaves-8*Mathf.Min(4,burning);
                Assert.That(glints,Is.EqualTo(0).Or.EqualTo(7),"mesh layout: glints, dust, high, low, leaves, updrafts");
                int start=(glints+EmberdeepEnvironmentVfx.DustCount+10*last)*4;var vertices=fx.EffectMesh.vertices;
                float floor=run.Board.MinLift+EmberdeepHexTileView.Top+EmberdeepEnvironmentVfx.LowHeight-.12f;
                float ceiling=run.Board.MaxLift+EmberdeepHexTileView.Top+EmberdeepEnvironmentVfx.LowHeight+.22f+.12f;
                for(int i=start;i<start+lastLow*8*4;i++)
                {Assert.GreaterOrEqual(vertices[i].y,floor,"low streak over the tiles");Assert.LessOrEqual(vertices[i].y,ceiling,"low streak under the crowns");}
                Assert.Less(EmberdeepHexTileView.Top+EmberdeepEnvironmentVfx.LowHeight+.22f,EmberdeepPalmAim.Typical.CrownLow,"their centres run under the lowest boughs");
            }
            finally{Object.DestroyImmediate(root);Object.DestroyImmediate(view);}
            Assert.AreEqual(Vector4.zero,Global);
        }

        // The shadow moves with what casts it: both passes of the V2 surface run the same sway, which reads the wind global.
        [Test] public void TheSurfaceShaderSwaysInBothPasses()
        {
            var shader=Resources.Load<Shader>("EmberdeepV2Surface");Assert.NotNull(shader);Assert.IsTrue(shader.isSupported);
#if UNITY_EDITOR
            Assert.IsFalse(UnityEditor.ShaderUtil.ShaderHasError(shader));
            var source=File.ReadAllText(UnityEditor.AssetDatabase.GetAssetPath(shader));
            int include=source.IndexOf("HLSLINCLUDE"),sway=source.IndexOf("float3 EmberdeepSway("),forward=source.IndexOf("\"LightMode\"=\"UniversalForward\""),shadow=source.IndexOf("\"LightMode\"=\"ShadowCaster\"");
            Assert.That(include,Is.GreaterThan(0).And.LessThan(forward),"one shared include for both passes");Assert.That(sway,Is.GreaterThan(include).And.LessThan(forward));
            StringAssert.Contains("_EmberdeepWind",source.Substring(include,forward-include));
            StringAssert.Contains("EmberdeepSway(",source.Substring(forward,shadow-forward),"the lit pass sways");
            StringAssert.Contains("EmberdeepSway(",source.Substring(shadow),"the shadow pass sways the same");
#endif
        }

        // A windy level from the seat: the level's lean in Plan (time stopped), the fight with streaks, and the water marks.
        [UnityTest] public IEnumerator AWindyLevelLeansInPlanAndTheFightAndShowsWaterMarks()
        {
            int stage=-1;for(int i=0;i<EmberdeepLevels.Count;i++){var w=EmberdeepLevels.For(i).Wind;if(w.Strength>=.95f && w.Shifts){stage=i;break;}}
            Assert.GreaterOrEqual(stage,0,"a full-wind level (WINDY RIDGE)");
            EmberdeepSession.NewExpedition();var run=EmberdeepSession.Run;
            typeof(FireRun).GetProperty("Stage").SetValue(run,stage);Assert.IsTrue(run.StartStage(true));Assert.AreEqual(FirePhase.Preparing,run.Phase);
            var background=InputSystem.settings.backgroundBehavior;var editor=InputSystem.settings.editorInputBehaviorInPlayMode;
            InputSystem.settings.backgroundBehavior=InputSettings.BackgroundBehavior.IgnoreFocus;
            InputSystem.settings.editorInputBehaviorInPlayMode=InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            var mouse=InputSystem.AddDevice<Mouse>();
            try
            {
                yield return SceneManager.LoadSceneAsync(EmberdeepSession.FireScene);yield return null;yield return null;
                var game=Object.FindFirstObjectByType<FireRescueGame>();Assert.NotNull(game);Assert.AreSame(run,game.Run);
                game.SendMessage("OnApplicationFocus",true);
                var camera=game.Player.ViewCamera;var arena=game.Arena;var fx=game.EnvironmentVfx;
                InputSystem.QueueStateEvent(mouse,new MouseState{position=new Vector2(4,Screen.height-4)});
                for(int i=0;i<4;i++)yield return null;
                var expected=arena.TransformDirection(run.WindDirection)*run.WindStrength;
                Assert.Less(Vector3.Distance(expected,Global),1e-3f,"Plan shows the level's wind (static lean)");
                Assert.Greater(fx.LastStreaks,0,"streaks on a windy level, frozen in Plan");
                Capture(camera,"after-1-plan-windy-seat");
                int leaned=CaptureLean(game,run,"after-1b-plan-crown-zoom");
                Assert.Greater(leaned,2000,"the crowns visibly lean (pixels changed at 12 deg FOV from the seat)");

                EmberdeepTestFlow.StartPrepared(run);Assert.AreEqual(FirePhase.Fighting,run.Phase);
                float until=Time.realtimeSinceStartup+1.5f;while(Time.realtimeSinceStartup<until)yield return null;
                Assert.Less(Vector3.Distance(arena.TransformDirection(run.WindDirection)*run.WindStrength,Global),.02f);
                Assert.Greater(game.Effects.LastWind.magnitude,.9f,"the fire leans by the same wind");
                Assert.Greater(fx.Wind.BedTarget,0,"the steady wind plays");
                Capture(camera,"after-2-fight-windy-seat");

                // Water marks: aim at burning roots until a shot marks two or more tiles.
                bool shown=false;
                for(int i=0;i<run.Trees.Length && !shown;i++)
                {
                    if(run.Trees[i].State!=TreeState.Burning){if(i%4!=0)continue;run.Trees[i].State=TreeState.Burning;run.Trees[i].Heat=80;}
                    var screen=camera.WorldToScreenPoint(arena.TransformPoint(run.Trees[i].Position-Vector3.up*FireRun.TrunkColumn+Vector3.back*.3f));if(screen.z<=0)continue;
                    for(int f=0;f<3;f++){InputSystem.QueueStateEvent(mouse,new MouseState{position=new Vector2(screen.x,screen.y)});yield return null;}
                    if(game.AimMarks.Count<2)continue;
                    Assert.Zero(EmberdeepPalmAimPlayTests.Unexplained(game.AimVfx,arena));EmberdeepPalmAimPlayTests.MarksMatchTheShot(game);
                    Capture(camera,"after-3-water-marks",camera.WorldToViewportPoint(game.AimVfx.LastImpact));shown=true;
                    // The same shot from above: where the marks lie (the seat sees their front edges under the crowns).
                    var pose=camera.transform;var oldPosition=pose.position;var oldRotation=pose.rotation;
                    var over=game.AimVfx.LastImpact;pose.position=over+arena.up*.55f-arena.forward*.18f;pose.LookAt(over,arena.forward);
                    Capture(camera,"after-3b-water-marks-above");pose.SetPositionAndRotation(oldPosition,oldRotation);
                }
                Assert.IsTrue(shown,"a shot that marks two or more tiles");
                File.WriteAllText(Folder+"/CaptureScope.txt","Desktop seat (FireMiniature.Place), real fireground scene, stage "+stage+" (WINDY RIDGE). Editor render, not a headset capture. 1b: a crown zoomed from the seat (FOV 12), _EmberdeepWind 0 (left) and live (right).");

                game.ReturnToMenu();until=Time.realtimeSinceStartup+10;
                while(SceneManager.GetActiveScene().name!=EmberdeepSession.CampScene && Time.realtimeSinceStartup<until)yield return null;
                yield return null;Assert.AreEqual(Vector4.zero,Global,"no wind at camp");
            }
            finally{InputSystem.RemoveDevice(mouse);InputSystem.settings.backgroundBehavior=background;InputSystem.settings.editorInputBehaviorInPlayMode=editor;}
        }

        static void Capture(Camera camera,string name,Vector3? crop=null)
        {
            const int width=1920,height=1080;
            Directory.CreateDirectory(Folder);
            var target=new RenderTexture(width,height,24){antiAliasing=4};var prior=camera.targetTexture;var active=RenderTexture.active;
            var pixels=new Texture2D(width,height,TextureFormat.RGB24,false);
            try
            {
                camera.targetTexture=target;camera.aspect=width/(float)height;camera.Render();RenderTexture.active=target;
                pixels.ReadPixels(new Rect(0,0,width,height),0,0);pixels.Apply();
                File.WriteAllBytes(Folder+"/"+name+".png",pixels.EncodeToPNG());
                if(!crop.HasValue)return;
                int cw=720,ch=450,x=Mathf.Clamp(Mathf.RoundToInt(crop.Value.x*width)-cw/2,0,width-cw),y=Mathf.Clamp(Mathf.RoundToInt(crop.Value.y*height)-ch/2,0,height-ch);
                var part=new Texture2D(cw,ch,TextureFormat.RGB24,false);part.SetPixels(pixels.GetPixels(x,y,cw,ch));part.Apply();
                File.WriteAllBytes(Folder+"/"+name+"-crop.png",part.EncodeToPNG());Object.Destroy(part);
            }
            finally{camera.targetTexture=prior;camera.ResetAspect();RenderTexture.active=active;target.Release();Object.Destroy(target);Object.Destroy(pixels);}
        }
        // The crown nearest the middle of the seat's view, zoomed in from the seat (FOV 12), rendered with the wind global off
        // (left) and live (right) side by side: the lean is millimetres, the pair shows it. Returns the changed pixels.
        static int CaptureLean(FireRescueGame game,FireRun run,string name)
        {
            var arena=game.Arena;var camera=game.Player.ViewCamera;
            int pick=0;float best=float.MaxValue;
            for(int i=0;i<run.Trees.Length;i++)
            {
                var v=camera.WorldToViewportPoint(arena.TransformPoint(run.Trees[i].Position+Vector3.up*1.2f));
                float d=v.z>0?new Vector2(v.x-.5f,v.y-.55f).sqrMagnitude:float.MaxValue;if(d<best){best=d;pick=i;}
            }
            var pose=camera.transform;var oldRotation=pose.rotation;float oldFov=camera.fieldOfView;
            const int width=960,height=1080;var pair=new Texture2D(width*2,height,TextureFormat.RGB24,false);
            var target=new RenderTexture(width,height,24){antiAliasing=4};var prior=camera.targetTexture;var active=RenderTexture.active;
            var wind=Global;int changed=0;
            try
            {
                pose.LookAt(arena.TransformPoint(run.Trees[pick].Position+Vector3.up*1.1f));camera.fieldOfView=12;
                camera.targetTexture=target;camera.aspect=width/(float)height;
                for(int k=0;k<2;k++)
                {
                    Shader.SetGlobalVector(EmberdeepWind.WindId,k==0?Vector4.zero:wind);camera.Render();RenderTexture.active=target;
                    pair.ReadPixels(new Rect(0,0,width,height),k*width,0);
                }
                pair.Apply();Directory.CreateDirectory(Folder);File.WriteAllBytes(Folder+"/"+name+".png",pair.EncodeToPNG());
                var all=pair.GetPixels32();
                for(int y=0;y<height;y++)for(int x=0;x<width;x++)
                {
                    var a=all[y*width*2+x];var b=all[y*width*2+width+x];
                    if(Mathf.Abs(a.r-b.r)+Mathf.Abs(a.g-b.g)+Mathf.Abs(a.b-b.b)>24)changed++;
                }
            }
            finally
            {
                Shader.SetGlobalVector(EmberdeepWind.WindId,wind);pose.rotation=oldRotation;camera.fieldOfView=oldFov;
                camera.targetTexture=prior;camera.ResetAspect();RenderTexture.active=active;target.Release();Object.Destroy(target);Object.Destroy(pair);
            }
            return changed;
        }
    }
}
