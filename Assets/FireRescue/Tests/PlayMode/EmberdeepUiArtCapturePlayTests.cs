using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using NUnit.Framework;
using PhysicalAssembly;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.Localization.Settings;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace FireRescue.Tests
{
    // UI art (owner item 10, 2026-12-03): one pass over every forest board and button for before/after captures, with
    // draw-call numbers and a renderer census of the skinned screens. It asserts nothing about the look, so it only runs
    // when PlayerPrefs "Emberdeep.UiArtTag" names a capture set (ignored otherwise, so full runs skip it; the runner does
    // not honour [Explicit] on the class). Output: Logs/EmberdeepUiArt/<tag>/.
    // Fonts (2026-12-03): every full view also writes its labels (role, size, face, text) to labels.txt, and PlayerPrefs
    // "Emberdeep.UiArtLocale" = zh-Hans captures the Chinese UI instead.
    [Category("UiArtCapture")]
    public sealed class EmberdeepUiArtCapturePlayTests
    {
        const string Root="Logs/EmberdeepUiArt";
        static readonly CultureInfo C=CultureInfo.InvariantCulture;
        static readonly EmberdeepFirstHints.Move[] Moves=(EmberdeepFirstHints.Move[])System.Enum.GetValues(typeof(EmberdeepFirstHints.Move));
        static string output;
        int[] hints;int tutorialSeen;EmberdeepSettingsPrefs prefs;

        public const string TagKey="Emberdeep.UiArtTag",LocaleKey="Emberdeep.UiArtLocale";
        [SetUp] public void Save()
        {
            var tag=PlayerPrefs.GetString(TagKey,"").Trim();
            if(tag.Length==0)Assert.Ignore("UI art capture pass: set PlayerPrefs "+TagKey+" to a capture set name to run it");
            hints=Moves.Select(m=>PlayerPrefs.GetInt(EmberdeepFirstHints.Key(m),-1)).ToArray();
            tutorialSeen=PlayerPrefs.GetInt(EmberdeepCamp.TutorialPrefsKey,-1);
            prefs=EmberdeepSettingsPrefs.Save();
            foreach(var key in new[]{EmberdeepPlayArea.HeightKey,EmberdeepPlayArea.DistanceKey,EmberdeepPlayArea.TiltedKey,EmberdeepWaterHand.PrefsKey})PlayerPrefs.DeleteKey(key);
            PlayerPrefs.SetInt(EmberdeepCamp.TutorialPrefsKey,1);
            EmberdeepPlayArea.Reload();EmberdeepWaterHand.Reload();
            output=Root+"/"+tag;Directory.CreateDirectory(output);
        }
        [TearDown] public void Restore()
        {
            if(hints==null)return;
            if(LocalizationSettings.InitializationOperation.IsDone)LocalizationSettings.SelectedLocale=LocalizationSettings.AvailableLocales.GetLocale("en");
            for(int i=0;i<Moves.Length;i++)if(hints[i]<0)PlayerPrefs.DeleteKey(EmberdeepFirstHints.Key(Moves[i]));else PlayerPrefs.SetInt(EmberdeepFirstHints.Key(Moves[i]),hints[i]);
            if(tutorialSeen<0)PlayerPrefs.DeleteKey(EmberdeepCamp.TutorialPrefsKey);else PlayerPrefs.SetInt(EmberdeepCamp.TutorialPrefsKey,tutorialSeen);
            prefs.Restore();EmberdeepPlayArea.Reload();EmberdeepWaterHand.Reload();
        }

        // ---- Helpers ----------------------------------------------------------------------------------------------
        static IEnumerator Wait(float seconds){float until=Time.realtimeSinceStartup+seconds;while(Time.realtimeSinceStartup<until)yield return null;}
        static void Note(string text){File.AppendAllText(output+"/numbers.txt",text+"\n");Debug.Log("EMBERDEEP_UIART "+text);}
        // The menus clear button tints on every synthetic sample and the skin restores them in LateUpdate (HT3 SkinFrame).
        static void SkinFrame()
        {
            foreach(var ui in Object.FindObjectsByType<EmberdeepForestUi>(FindObjectsSortMode.None))
                ui.SendMessage("LateUpdate",SendMessageOptions.DontRequireReceiver);
        }
        static IEnumerator Locale()
        {
            yield return LocalizationSettings.InitializationOperation;
            var code=PlayerPrefs.GetString(LocaleKey,"en").Trim();
            LocalizationSettings.SelectedLocale=LocalizationSettings.AvailableLocales.GetLocale(code.Length==0?"en":code);
        }
        // Every visible label: its font role, size (EmberdeepLocalizedText.Size), face and text.
        static void Labels(string what)
        {
            var sb=new StringBuilder(what+"\n");
            foreach(var t in Object.FindObjectsByType<TextMesh>(FindObjectsSortMode.None).Where(t=>t.gameObject.activeInHierarchy && !string.IsNullOrWhiteSpace(t.text)).OrderByDescending(EmberdeepLocalizedText.Size))
                sb.Append(string.Format(C,"  {0,-5} {1:F3} {2,-22} {3}\n",EmberdeepLocalizedText.RoleOf(t,t.text),EmberdeepLocalizedText.Size(t),t.font?t.font.name:"none",t.text.Replace("\n"," / ")));
            File.AppendAllText(output+"/labels.txt",sb.ToString());
        }
        static void Capture(Camera camera,string name,Vector3 look,float fov)
        {
            if(fov>=40)Labels(name);
            var eye=camera.transform.position;var rotation=camera.transform.rotation;float priorFov=camera.fieldOfView;
            var prior=camera.targetTexture;var active=RenderTexture.active;
            var target=new RenderTexture(1600,1200,24,RenderTextureFormat.ARGB32){antiAliasing=4};var texture=new Texture2D(1600,1200,TextureFormat.RGBA32,false);
            try
            {
                camera.transform.rotation=Quaternion.LookRotation(look-eye,Vector3.up);camera.fieldOfView=fov;
                SkinFrame();camera.targetTexture=target;camera.Render();RenderTexture.active=target;
                texture.ReadPixels(new Rect(0,0,1600,1200),0,0);texture.Apply();File.WriteAllBytes(output+"/"+name+".png",texture.EncodeToPNG());
            }
            finally{camera.transform.rotation=rotation;camera.fieldOfView=priorFov;camera.targetTexture=prior;RenderTexture.active=active;target.Release();Object.Destroy(target);Object.Destroy(texture);}
        }
        // Draw calls of one camera render: frames with and without it alternate, and the recorders' last values swing by
        // exactly that render (the editor's own game-view render cancels out; the sign depends on the recorder's frame
        // lag, so the size of the swing is reported). Same view, same resolution before and after.
        static IEnumerator Measure(Camera camera,string what,Vector3 look,float fov,Transform census)
        {
            var names=new[]{"Draw Calls Count","Batches Count","SetPass Calls Count","Triangles Count"};
            var recorders=names.Select(n=>ProfilerRecorder.StartNew(ProfilerCategory.Render,n)).ToArray();
            var target=new RenderTexture(1600,1200,24,RenderTextureFormat.ARGB32){antiAliasing=4};
            var deltas=names.Select(_=>new List<long>()).ToArray();
            var eye=camera.transform.position;var rotation=camera.transform.rotation;float priorFov=camera.fieldOfView;var prior=camera.targetTexture;
            try
            {
                yield return null;yield return null;
                for(int pass=0;pass<5;pass++)
                {
                    yield return null;var without=recorders.Select(r=>r.LastValue).ToArray();
                    camera.transform.rotation=Quaternion.LookRotation(look-eye,Vector3.up);camera.fieldOfView=fov;
                    SkinFrame();camera.targetTexture=target;camera.Render();
                    camera.transform.rotation=rotation;camera.fieldOfView=priorFov;camera.targetTexture=prior;
                    yield return null;var with=recorders.Select(r=>r.LastValue).ToArray();
                    for(int i=0;i<names.Length;i++)deltas[i].Add(System.Math.Abs(with[i]-without[i]));
                }
            }
            finally{camera.transform.rotation=rotation;camera.fieldOfView=priorFov;camera.targetTexture=prior;target.Release();Object.Destroy(target);foreach(var r in recorders)r.Dispose();}
            var sb=new StringBuilder(what+":");
            for(int i=0;i<names.Length;i++){var d=deltas[i].OrderBy(x=>x).ToList();sb.Append(string.Format(C," {0} {1} (pairs {2});",names[i].Replace(" Count",""),d[d.Count/2],string.Join("/",d)));}
            Note(sb.ToString());
            if(census)Census(what,census);
        }
        // Renderers under a screen root: enabled renderers and material slots (one draw each before batching), split into
        // the skin (anything under an EmberdeepForestUi) and the rest; distinct materials; textures the skin samples.
        static void Census(string what,Transform root)
        {
            int renderers=0,slots=0,skinRenderers=0,skinSlots=0;var materials=new HashSet<Material>();var skinMaterials=new HashSet<Material>();
            foreach(var r in root.GetComponentsInChildren<Renderer>(false))
            {
                if(!r.enabled || !r.gameObject.activeInHierarchy)continue;
                int n=r.sharedMaterials.Length;renderers++;slots+=n;foreach(var m in r.sharedMaterials)if(m)materials.Add(m);
                if(r.GetComponentInParent<EmberdeepForestUi>(true)){skinRenderers++;skinSlots+=n;foreach(var m in r.sharedMaterials)if(m)skinMaterials.Add(m);}
            }
            var shaders=string.Join(", ",skinMaterials.Select(m=>m.shader?m.shader.name:"none").Distinct());
            Note(string.Format(C,"  census {0}: {1} renderers / {2} material slots ({3} materials); skin {4} renderers / {5} slots ({6} materials; shaders: {7})",
                what,renderers,slots,materials.Count,skinRenderers,skinSlots,skinMaterials.Count,shaders));
        }
        static Transform Named(Transform root,string name)=>root.GetComponentsInChildren<Transform>(true).FirstOrDefault(t=>t.name==name);
        // Every skinned board and button under a root, with its size in metres (tunes the frame / ivy / orb thresholds).
        static void Sizes(string what,Transform root)
        {
            var sb=new StringBuilder("  sizes "+what+":");
            foreach(var ui in root.GetComponentsInChildren<EmberdeepForestUi>(false))
            {
                var s=ui.transform.lossyScale;
                sb.Append(string.Format(C," [{0}{1}{2} {3:F3}x{4:F3}]",ui.name,ui.IsButton?" (button)":"",ui.Frame?" (framed)":"",Mathf.Abs(s.x),Mathf.Abs(s.y)));
            }
            Note(sb.ToString());
        }
        // The natural plaque look call: the owner's light wood needs dark ink, so every label and icon on a plaque is inked
        // for the capture (and restored). Shipping it would mean the same in each caller.
        static System.Action NaturalInk(Transform root)
        {
            var undo=new List<System.Action>();var block=new MaterialPropertyBlock();
            var ink=new Color(.12f,.075f,.02f);var inkText=QualitySettings.activeColorSpace==ColorSpace.Linear?ink.linear:ink;
            var plaques=root.GetComponentsInChildren<EmberdeepForestUi>(false).Where(u=>u.IsButton && u.Pick==EmberdeepForestUi.Choice.None).ToList();
            bool OnPlaque(Transform t)=>plaques.Any(u=>{var l=u.transform.InverseTransformPoint(t.position);return Mathf.Abs(l.x)<.5f && Mathf.Abs(l.y)<.55f && l.z<0;});
            foreach(var text in root.GetComponentsInChildren<TextMesh>(false))
                if(OnPlaque(text.transform)){var was=text.color;text.color=inkText;undo.Add(()=>{if(text)text.color=was;});}
            foreach(var r in root.GetComponentsInChildren<MeshRenderer>(false))
            {
                if(r.GetComponent<TextMesh>() || r.GetComponentInParent<EmberdeepForestUi>(true) || !OnPlaque(r.transform))continue;
                var saved=new MaterialPropertyBlock();r.GetPropertyBlock(saved);r.GetPropertyBlock(block);block.SetColor("_BaseColor",ink);r.SetPropertyBlock(block);
                undo.Add(()=>{if(r)r.SetPropertyBlock(saved);});
            }
            EmberdeepForestUi.NaturalPlaque=true;
            return ()=>{EmberdeepForestUi.NaturalPlaque=false;foreach(var u in undo)u();};
        }
        static Vector3 Corner(Transform board,float x,float y)=>board.TransformPoint(new Vector3(x,y,-.5f));

        // ---- Camp ----------------------------------------------------------------------------------------------------
        [UnityTest] public IEnumerator CampPages()
        {
            File.WriteAllText(output+"/numbers.txt","UI art captures "+System.DateTime.Now.ToString("yyyy-MM-dd HH:mm",C)+"\n");
            File.WriteAllText(output+"/labels.txt","");
            yield return Locale();
            EmberdeepSession.NewExpedition();
            yield return SceneManager.LoadSceneAsync(EmberdeepSession.CampScene);yield return null;yield return null;
            var camp=Object.FindFirstObjectByType<EmberdeepCamp>();Assert.NotNull(camp);camp.SendMessage("OnApplicationFocus",true);
            float deadline=Time.realtimeSinceStartup+10;while(!camp.IsPlaced && Time.realtimeSinceStartup<deadline)yield return null;
            Assert.IsTrue(camp.IsPlaced);
            var camera=camp.Player.ViewCamera;
            camp.ShowPage(EmberdeepCamp.MenuPage.Main);yield return Wait(.6f);
            var menu=camp.MenuRoot;var board=Named(menu,"Menu board");
            Capture(camera,"01-camp-main",menu.position,50);
            if(board)
            {
                Capture(camera,"01b-camp-main-top-left",Corner(board,-.38f,.36f),14);
                Capture(camera,"01c-camp-main-top-centre",Corner(board,0,.42f),14);
                Capture(camera,"01f-camp-frame-bottom-right",Corner(board,.45f,-.47f),12);
                var button=camp.GetComponentsInChildren<WorkshopButton>(false).FirstOrDefault();
                if(button)Capture(camera,"01d-camp-button",button.transform.position,10);
            }
            yield return Measure(camera,"camp main page",menu.position,50,menu);Sizes("camp main page",menu);
            {var undo=NaturalInk(menu);Capture(camera,"01n-camp-main-natural",menu.position,50);if(board)Capture(camera,"01e-camp-button-natural",camp.GetComponentsInChildren<WorkshopButton>(false).First().transform.position,10);undo();}
            camp.ShowPage(EmberdeepCamp.MenuPage.Settings);yield return Wait(.6f);
            Capture(camera,"02-camp-settings",menu.position,50);Sizes("camp settings",menu);
            var flat=camp.GetComponentsInChildren<WorkshopButton>(false).FirstOrDefault(b=>b.Command.ToUpperInvariant().Contains("FLAT"));
            if(flat)Capture(camera,"02b-camp-settings-pair",flat.transform.position+(flat.transform.right*.05f),16);
            camp.ShowPage(EmberdeepCamp.MenuPage.Credits);yield return Wait(.8f);
            Capture(camera,"03-camp-credits-day",menu.position,50);
            camp.ShowPage(EmberdeepCamp.MenuPage.Main);yield return Wait(.4f);
            // The night finale, skipped to its FOREST SAVED credits.
            if(camp.BeginFinale())
            {
                yield return Wait(2.5f);
                Capture(camera,"04-finale-board",menu.position,50);
                float until=Time.realtimeSinceStartup+30;while(!camp.FinaleSkipShown && Time.realtimeSinceStartup<until)yield return null;
                var skip=camp.GetComponentsInChildren<WorkshopButton>(true).FirstOrDefault(b=>b.Command=="Skip finale");
                if(skip && camp.FinaleSkipShown){skip.Press();yield return Wait(3f);}else Note("finale skip never showed");
                Capture(camera,"05-finale-credits-night",menu.position,50);
                Note("finale night credits shown: "+camp.NightShown);
            }
            else Note("finale did not start");
        }

        // ---- Fireground -----------------------------------------------------------------------------------------------
        static void Clear(FireRun run){foreach(var a in run.Animals)run.ApplyAnimalWater(a.Position,100,.6f);foreach(var t in run.Trees)if(t.State==TreeState.Burning)run.ApplyWater(t.Position,1000,.1f);}
        static void Char(FireRun run,int count){foreach(var t in run.Trees){if(count<=0)break;if(t.State==TreeState.Safe){t.State=TreeState.Burnt;t.Fuel=0;count--;}}}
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
        static WorkshopButton Button(FireRescueGame game,string command)=>game.GetComponentsInChildren<WorkshopButton>(true).Single(b=>b.Command==command);

        [UnityTest] public IEnumerator FiregroundScreens()
        {
            yield return Locale();
            EmberdeepSession.NewExpedition();AdvanceTo(EmberdeepSession.Run,3);Assert.AreEqual(3,EmberdeepSession.Run.Stage);
            yield return SceneManager.LoadSceneAsync(EmberdeepSession.FireScene);yield return null;yield return null;
            var game=Object.FindFirstObjectByType<FireRescueGame>();game.SendMessage("OnApplicationFocus",true);
            yield return Wait(1.2f);
            var run=game.Run;var camera=game.Player.ViewCamera;
            // Plan: the rim HUD strip (no panel open).
            if(game.RimHud && game.RimHud.Strip)
            {
                Capture(camera,"10-plan-rim-hud",game.RimHud.Strip.position,40);
                Capture(camera,"10b-plan-rim-hud-close",game.RimHud.Strip.position,26);
                yield return Measure(camera,"plan with rim HUD",game.RimHud.Strip.position,40,game.RimHud.Root);Sizes("rim HUD",game.RimHud.Root);
            }
            // The water station's prompt plates (hidden in Emberdeep's palm-water play: shown here for the skin only).
            var creek=game.CreekStation;
            if(creek)
            {
                bool was=creek.gameObject.activeSelf;creek.gameObject.SetActive(true);
                var plate=Named(creek.transform,"Instruction plate");
                Capture(camera,"11-water-station-creek",plate?plate.position:creek.transform.position,plate?22:40);
                Note("creek station active in play: "+was);creek.gameObject.SetActive(was);
            }
            // Pause, in Plan.
            Assert.True(game.OpenPause());yield return null;yield return null;yield return Wait(.3f);
            var pause=game.Arena.Find("Pause panel");
            Capture(camera,"12-pause",pause.position+Vector3.down*.1f,60);
            yield return Measure(camera,"pause board",pause.position+Vector3.down*.1f,60,pause);Sizes("pause board",pause);
            {var undo=NaturalInk(pause);Capture(camera,"12n-pause-natural",pause.position+Vector3.down*.1f,60);undo();}
            Capture(camera,"12b-pause-close",pause.position+Vector3.down*.05f,30);
            game.ClosePause();yield return null;
            // Level select.
            game.OpenLevelSelect(run.Stage);yield return null;yield return null;yield return Wait(.6f);
            var select=game.Arena.Find("Level select");
            Capture(camera,"13-level-select",select.position+Vector3.down*.1f,70);
            yield return Measure(camera,"level select",select.position+Vector3.down*.1f,70,select);Sizes("level select",select);
            game.CloseLevelSelect();yield return null;
            // Loss banner, then retry.
            EmberdeepTestFlow.StartPrepared(run);yield return null;yield return null;
            Char(run,run.BurnLimit-run.Burnt);run.Tick(.05f,false);yield return null;
            var outcome=game.Feedback?game.Feedback.Outcome:null;
            yield return Wait(EmberdeepOutcomeView.LossFlare+.2f);
            if(outcome && outcome.BannerVisible)
            {
                Capture(camera,"14-outcome-loss",outcome.Banner.position,60);
                Capture(camera,"14b-outcome-loss-close",outcome.Banner.position,30);
            }
            else Note("loss banner not visible");
            yield return Wait(EmberdeepOutcomeView.LossDarken+.3f);
            Capture(camera,"14c-loss-results",game.Arena.Find("Results panel")?game.Arena.Find("Results panel").position+Vector3.down*.15f:camera.transform.position+camera.transform.forward,60);
            game.RetrySector();yield return Wait(EmberdeepOutcomeView.BannerHide+.3f);
            // Clear banner, results, upgrades.
            EmberdeepTestFlow.StartPrepared(run);yield return null;
            for(int i=0;i<200 && run.Phase==FirePhase.Fighting;i++){Clear(run);run.Tick(.05f,false);}
            Assert.AreEqual(FirePhase.Cleared,run.Phase);yield return null;yield return Wait(.9f);
            if(outcome && outcome.BannerVisible){Capture(camera,"15-outcome-clear",outcome.Banner.position,60);Sizes("outcome",outcome.Banner);}
            run.EvacuateSafeAnimals();
            yield return Wait(FireRescueGame.ResultsDelay+FireRescueGame.ResultsRise+.4f);
            if(game.ResultsVisible)
            {
                var results=game.Arena.Find("Results panel");
                Capture(camera,"16-results",results.position+Vector3.down*.15f,60);Sizes("results",results);
                Button(game,"Results upgrades").Press();yield return null;yield return null;yield return Wait(.4f);
                if(game.UpgradesVisible)
                {
                    var upgrades=game.Arena.Find("Upgrades panel");
                    Capture(camera,"17-upgrades",upgrades.position+Vector3.down*.12f,62);
                    Capture(camera,"17b-upgrades-tile-close",upgrades.position+Vector3.down*.02f,22);
                    yield return Measure(camera,"upgrades (Plan board tiles)",upgrades.position+Vector3.down*.12f,62,upgrades);Sizes("upgrades",upgrades);
                    {var undo=NaturalInk(upgrades);Capture(camera,"17n-upgrades-natural",upgrades.position+Vector3.down*.12f,62);undo();}
                    game.CloseShop();
                }
            }
        }
    }
}
