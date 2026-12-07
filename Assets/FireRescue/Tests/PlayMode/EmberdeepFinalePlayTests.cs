using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using NUnit.Framework;
using PhysicalAssembly;
using UnityEngine;
using UnityEngine.Localization.Settings;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace FireRescue.Tests
{
    // LoopSpec §9 night finale (owner item 11, 2026-12-03): winning the last level returns to a camp at night, the spirit
    // says the end.* lines over the gathered flock, then the credits roll as FOREST SAVED; leaving them brings the day back.
    // The end.* lines have no recordings yet: they must play as subtitles and finish on their own.
    // Captures (seated desktop eye 1.2 m, the finale tips the desktop view 30 degrees down) go to Logs/EmberdeepFinale/.
    // Scene tests: EditorBuildSettings must list EmberdeepCamp + EmberdeepFireground.
    public sealed class EmberdeepFinalePlayTests
    {
        const string Output="Logs/EmberdeepFinale";
        const float SeatedEye=1.2f,FastVoice=12;
        EmberdeepCamp camp;

        [UnitySetUp] public IEnumerator Defaults(){EmberdeepForestSpirit.VoiceSpeed=FastVoice;yield break;}
        [UnityTearDown] public IEnumerator Restore()
        {
            EmberdeepForestSpirit.VoiceSpeed=1;yield break;
        }

        IEnumerator LoadCamp(bool fresh=true)
        {
            if(fresh)
            {
                EmberdeepSession.NewExpedition();
                yield return SceneManager.LoadSceneAsync(EmberdeepSession.CampScene);
            }
            yield return null;
            camp=Object.FindFirstObjectByType<EmberdeepCamp>();Assert.NotNull(camp);
            yield return Placed();
        }
        IEnumerator Placed()
        {
            camp.Player.ViewCamera.transform.position=new Vector3(0,SeatedEye,0);
            camp.SendMessage("OnApplicationFocus",true);camp.SendMessage("OnApplicationPause",false);
            float deadline=Time.realtimeSinceStartup+10;while(!camp.IsPlaced && Time.realtimeSinceStartup<deadline)yield return null;
            Assert.IsTrue(camp.IsPlaced);Assert.NotNull(camp.Play);Assert.IsTrue(camp.Play.Built,"camp art kit present");
        }
        static IEnumerator Until(System.Func<bool> done,float seconds,System.Action each=null)
        {
            float deadline=Time.realtimeSinceStartup+seconds;
            while(!done() && Time.realtimeSinceStartup<deadline){each?.Invoke();yield return null;}
        }
        static IEnumerator Wait(float seconds){float until=Time.realtimeSinceStartup+seconds;while(Time.realtimeSinceStartup<until)yield return null;}
        WorkshopButton Button(string command)=>camp.GetComponentsInChildren<WorkshopButton>(true).Single(b=>b.Command==command);
        // Editor-only leftovers that are not the game: Shape of Memory's sky preview (ScenePreview.DrawSky) leaves a
        // HideAndDontSave dome behind at every domain reload, still enabled, and they paint its sunset over Emberdeep's sky
        // window in editor renders. The capture hides them for its frame; a build has none.
        static Renderer[] EditorOnlyDomes()=>Resources.FindObjectsOfTypeAll<Renderer>()
            .Where(r=>r && r.enabled && !r.gameObject.scene.IsValid() && (r.gameObject.hideFlags&HideFlags.DontSave)!=0 && r.name.StartsWith("Sky preview")).ToArray();
        void Capture(string name)
        {
            Directory.CreateDirectory(Output);var camera=camp.Player.ViewCamera;
            var prior=camera.targetTexture;var active=RenderTexture.active;
            var domes=EditorOnlyDomes();foreach(var d in domes)d.enabled=false;
            var target=new RenderTexture(1280,960,24,RenderTextureFormat.ARGB32){antiAliasing=4};var texture=new Texture2D(1280,960,TextureFormat.RGBA32,false);
            try
            {
                camera.targetTexture=target;camera.Render();RenderTexture.active=target;texture.ReadPixels(new Rect(0,0,1280,960),0,0);texture.Apply();
                File.WriteAllBytes(Output+"/"+name+".png",texture.EncodeToPNG());
            }
            finally{camera.targetTexture=prior;RenderTexture.active=active;target.Release();Object.Destroy(target);Object.Destroy(texture);foreach(var d in domes)if(d)d.enabled=true;}
        }
        void AssertDay(string at)
        {
            var view=camp.FinaleView;
            Assert.IsTrue(view.IsDay,at+": day");Assert.AreEqual(0,EmberdeepCampFinaleView.GlobalNight,at+": no night grade");
            Assert.AreEqual(0,camp.ImmersiveSky.Night,at+": day sky");
            foreach(var l in view.Lanterns)Assert.IsFalse(l.gameObject.activeSelf,at+": night lanterns down");
            Assert.IsFalse(camp.Play.FlockGathered,at+": the camp's own two sheep");Assert.AreEqual(2,camp.Play.Flock.Count,at);
            Assert.IsFalse(camp.NightShown,at);
        }
        IEnumerator LeaveCreditsForTheDay()
        {
            Button("Leave credits").Press();
            Assert.AreEqual(EmberdeepCamp.MenuPage.Main,camp.ActivePage);
            int frames=Time.frameCount;float from=Time.realtimeSinceStartup;
            yield return Until(()=>camp.FinaleView.IsDay,EmberdeepCampFinaleView.RiseSeconds+6);
            Debug.Log($"EMBERDEEP_FINALE_TEST day after {Time.realtimeSinceStartup-from:F2} s, {Time.frameCount-frames} frames");
            yield return null;
            AssertDay("after BACK");
        }

        [UnityTest] public IEnumerator WinningTheLastLevelPlaysTheNightFinaleThenForestSavedCredits()
        {
            EmberdeepSession.NewExpedition();var run=EmberdeepSession.Run;int last=run.StageCount-1;
            typeof(FireRun).GetProperty("Stage").SetValue(run,last);Assert.IsTrue(run.StartStage(true));
            yield return SceneManager.LoadSceneAsync(EmberdeepSession.FireScene);yield return null;yield return null;
            var game=Object.FindFirstObjectByType<FireRescueGame>();Assert.NotNull(game);Assert.IsTrue(game.StandaloneShowcase);
            game.SendMessage("OnApplicationFocus",true);game.SendMessage("OnApplicationPause",false);
            EmberdeepTestFlow.StartPrepared(game.Run);Assert.AreEqual(FirePhase.Fighting,game.Run.Phase);
            yield return null;yield return null;
            int sheep=game.Run.Animals.Length;
            game.Run.ApplyWater(Vector3.zero,100000,100);
            yield return Until(()=>game.Run.Phase==FirePhase.Won,3);
            Assert.AreEqual(FirePhase.Won,game.Run.Phase,"the last level is won");
            Assert.AreEqual(sheep,run.SheepSavedAt(last),"every sheep of the last level counts toward the finale's flock");
            // The results hold ~6 s, then VictoryCredits returns to camp.
            yield return Until(()=>Object.FindFirstObjectByType<EmberdeepCamp>(),FireRescueGame.ResultsDelay+12);
            yield return LoadCamp(false);
            Assert.AreEqual(EmberdeepCamp.MenuPage.Finale,camp.ActivePage,"the finale, not the credits, first");
            Assert.IsTrue(camp.FinaleActive);Assert.IsTrue(camp.NightShown);
            Assert.IsFalse(camp.MenuBoardShown,"the board folds to the plank");
            yield return Until(()=>!camp.FinaleActive,40);
            Assert.AreEqual(EmberdeepCamp.MenuPage.Credits,camp.ActivePage);
            Assert.IsTrue(camp.CreditsAfterVictory);Assert.AreEqual("FOREST SAVED",camp.CreditsHeading);
            Assert.IsTrue(camp.Play.FlockGathered);
            Assert.AreEqual(EmberdeepFinaleFlow.FlockSize(run.SheepSavedTotal),camp.Play.Flock.Count);
            Assert.AreEqual(1,EmberdeepCampFinaleView.GlobalNight,1e-4f,"still night under the credits");
            yield return LeaveCreditsForTheDay();
        }

        [UnityTest] public IEnumerator MenuCreditsStayCreditsAndDay()
        {
            yield return LoadCamp();
            Assert.AreEqual(EmberdeepCamp.MenuPage.Main,camp.ActivePage,"no finale on a fresh camp");
            Assert.IsFalse(camp.FinaleActive);
            Button("Credits").Press();yield return null;
            Assert.AreEqual(EmberdeepCamp.MenuPage.Credits,camp.ActivePage);
            Assert.AreEqual("CREDITS",camp.CreditsHeading);Assert.IsFalse(camp.CreditsAfterVictory);
            yield return Wait(.3f);
            AssertDay("menu credits");
            Button("Leave credits").Press();Assert.AreEqual(EmberdeepCamp.MenuPage.Main,camp.ActivePage);
        }

        // Real voice speed, no clips: every end.* line shows its subtitles for its reading time, in order, and the finale
        // reaches the credits by itself. The captures come from this run.
        [UnityTest] public IEnumerator WithNoClipsTheFinaleStillFinishesOnItsOwn()
        {
            EmberdeepForestSpirit.VoiceSpeed=1;
            foreach(var line in EmberdeepSpiritLines.Finale)
                Assume.That(Resources.Load<AudioClip>(line.Resource),Is.Null,line.Id+" is recorded (2026-12-06): this test is about the clipless path, which no finale line takes now");
            yield return LoadCamp();
            var play=camp.Play;var spirit=play.Spirit;
            Assert.IsTrue(camp.BeginFinale());
            Assert.AreEqual(EmberdeepCamp.MenuPage.Finale,camp.ActivePage);Assert.IsFalse(camp.FinaleSkipShown,"no SKIP before the first line");
            Assert.IsFalse(play.FlockGathered,"the flock comes with end.sheep");
            int frames=Time.frameCount;float from=Time.realtimeSinceStartup;
            yield return Until(()=>camp.FinaleView.IsNight,EmberdeepCampFinaleView.FallSeconds+6);
            Debug.Log($"EMBERDEEP_FINALE_TEST night after {Time.realtimeSinceStartup-from:F2} s, {Time.frameCount-frames} frames");
            Assert.IsTrue(camp.FinaleView.IsNight);Assert.AreEqual(1,EmberdeepCampFinaleView.GlobalNight,1e-4f);Assert.AreEqual(1,camp.ImmersiveSky.Night,1e-4f);
            foreach(var l in camp.FinaleView.Lanterns)Assert.IsTrue(l.gameObject.activeSelf,"night lanterns up");
            Capture("1-night-falls");
            yield return Until(()=>spirit.Speaking,EmberdeepFinaleFlow.ArriveSeconds+2);
            float lineStarted=Time.realtimeSinceStartup;
            Assert.AreEqual(EmberdeepSpiritLines.EndArrive.Id,spirit.Line.Id);
            yield return Wait(.6f);Assert.NotNull(spirit.SubtitleShown,"subtitles without a clip");
            Capture("2-spirit-arrives");
            string previous=spirit.Line.Id;var order=new System.Collections.Generic.List<string>{previous};
            bool sheepShot=false,creditsShot=false;
            float deadline=Time.realtimeSinceStartup+70;
            while(camp.FinaleActive && Time.realtimeSinceStartup<deadline)
            {
                if(spirit.Line!=null && spirit.Line.Id!=previous)
                {
                    var said=EmberdeepSpiritLines.Finale.First(l=>l.Id==previous);
                    Assert.GreaterOrEqual(Time.realtimeSinceStartup-lineStarted,said.DoneAt-.2f,previous+" ran its reading time");
                    previous=spirit.Line.Id;order.Add(previous);lineStarted=Time.realtimeSinceStartup;
                }
                if(previous==EmberdeepSpiritLines.Finale[EmberdeepFinaleFlow.GatherLine].Id && !sheepShot && Time.realtimeSinceStartup-lineStarted>2.2f)
                {
                    sheepShot=true;Assert.IsTrue(play.FlockGathered);Assert.IsTrue(camp.FinaleSkipShown,"SKIP after the first line");
                    Capture("3-spirit-and-flock");
                }
                yield return null;
            }
            CollectionAssert.AreEqual(EmberdeepSpiritLines.Finale.Select(l=>l.Id).ToArray(),order.ToArray());
            Assert.IsFalse(camp.FinaleActive,"finished by itself");
            Assert.AreEqual(EmberdeepCamp.MenuPage.Credits,camp.ActivePage);Assert.AreEqual("FOREST SAVED",camp.CreditsHeading);
            Assert.AreEqual(EmberdeepFinaleFlow.MinFlock,play.Flock.Count,"a fresh run saved no sheep: the smallest flock");
            yield return Wait(4f);
            if(!creditsShot){creditsShot=true;Capture("4-night-credits");}
            Assert.AreEqual(EmberdeepForestSpirit.State.Hidden,spirit.Phase,"the spirit has gone");
            yield return LeaveCreditsForTheDay();
            yield return Wait(.3f);Capture("5-day-again");
        }

        [UnityTest] public IEnumerator SkipAfterTheFirstLineGoesStraightToTheCredits()
        {
            yield return LoadCamp();
            var play=camp.Play;var spirit=play.Spirit;
            Assert.IsTrue(camp.BeginFinale());
            yield return Until(()=>spirit.Speaking,EmberdeepFinaleFlow.DuskSeconds+EmberdeepFinaleFlow.ArriveSeconds+2);
            Assert.IsFalse(camp.FinaleSkipShown,"no SKIP during the first line");
            Assert.IsFalse(camp.Finale.Skip(),"nor a skip from code");
            yield return Until(()=>camp.FinaleSkipShown,10);
            Assert.IsTrue(camp.FinaleSkipShown);
            yield return null;
            AssertFinalePlankLayout();
            Button("Skip finale").Press();
            Assert.IsFalse(camp.FinaleActive);Assert.IsNull(spirit.Line,"the voice stops");
            Assert.AreEqual(EmberdeepCamp.MenuPage.Credits,camp.ActivePage);Assert.AreEqual("FOREST SAVED",camp.CreditsHeading);
            Assert.IsTrue(play.FlockGathered,"the flock is there for the credits");Assert.IsTrue(camp.NightShown);
            yield return Wait(EmberdeepForestSpirit.LeaveSeconds+.3f);
            Assert.AreEqual(EmberdeepForestSpirit.State.Hidden,spirit.Phase);
            yield return LeaveCreditsForTheDay();
        }

        // Owner item 4 (2026-12-05): the finale plank's EMBERDEEP is centred on the plank and clear of SKIP (plank space, as
        // drawn in the title face). Capture finale-plank.png with the view turned to the plank.
        static Bounds PanelBounds(Transform panel,Renderer r)
        {
            var b=r.bounds;var local=new Bounds(panel.InverseTransformPoint(b.center),Vector3.zero);
            for(int k=0;k<8;k++)local.Encapsulate(panel.InverseTransformPoint(b.center+Vector3.Scale(b.extents,new Vector3((k&1)==0?-1:1,(k&2)==0?-1:1,(k&4)==0?-1:1))));
            return local;
        }
        void AssertFinalePlankLayout()
        {
            var panel=camp.MenuRoot;var page=panel.Find("Night finale");Assert.NotNull(page);
            var title=page.GetComponentsInChildren<TextMesh>(false).First(t=>t.transform.parent==page);
            var plank=page.Find("Finale board");
            var skip=Button("Skip finale").GetComponent<Renderer>();
            var titleBox=PanelBounds(panel,title.GetComponent<Renderer>());var plankBox=new Bounds(panel.InverseTransformPoint(plank.position),plank.lossyScale/panel.lossyScale.x);var skipBox=PanelBounds(panel,skip);
            Debug.Log($"EMBERDEEP_FINALE_PLANK title x {titleBox.min.x:F3}..{titleBox.max.x:F3} (\"{title.text}\", {title.font.name}), plank {plankBox.min.x:F3}..{plankBox.max.x:F3}, skip {skipBox.min.x:F3}..{skipBox.max.x:F3}");
            Assert.AreEqual(plankBox.center.x,titleBox.center.x,.004f,"the title is centred on the plank");
            Assert.AreEqual(plankBox.center.y,titleBox.center.y,.01f,"and level with its middle");
            Assert.Greater(skipBox.min.x-titleBox.max.x,.01f,"SKIP clear of the title's last letter");
            Assert.Less(skipBox.max.x,plankBox.max.x-.01f,"SKIP on the plank");
            var view=camp.Player.ViewCamera.transform;var turned=view.rotation;
            view.rotation=Quaternion.LookRotation(plank.position-view.position,Vector3.up);
            try{Capture("finale-plank");}finally{view.rotation=turned;}
        }

        // The gathered flock is the camp's flock while it lasts: a desktop click pets a sheep (hop + heart), and every sheep
        // stands on the moss.
        static Vector2 Flat(Vector3 frame){var island=EmberdeepCampPlay.ToIsland(frame);return new Vector2(island.x,island.z);}
        [UnityTest] public IEnumerator TheGatheredFlockDancesAndCanBePetted()
        {
            yield return LoadCamp();
            var play=camp.Play;
            Assert.IsTrue(camp.BeginFinale());
            yield return Until(()=>play.FlockGathered,EmberdeepFinaleFlow.DuskSeconds+EmberdeepFinaleFlow.ArriveSeconds+10);
            Assert.IsTrue(play.FlockGathered);
            yield return Wait(EmberdeepCampFinaleView.PopStagger*play.Flock.Count+EmberdeepCampFinaleView.PopSeconds+.2f);
            Assert.NotNull(play.Wander,"the finale's flock wanders");
            for(int i=0;i<play.Scene.Animals.Length;i++)
                Assert.IsTrue(EmberdeepFinaleFlock.Clear(Flat(play.Scene.Animals[i].Position),play.Wander.Yaw[i]),"sheep "+i+" on the moss, clear of the props");
            var root=play.Flock.SheepRoot(1);var y0=root.localPosition.y;bool moved=false;
            for(int f=0;f<30 && !moved;f++){yield return null;moved=Mathf.Abs(root.localPosition.y-y0)>.01f;}
            Assert.IsTrue(moved,"the flock dances");
            Assert.IsTrue(play.PetSheep(0));yield return null;Assert.IsTrue(play.Flock.Hopping(0),"a pat hops it");
            yield return Until(()=>camp.FinaleSkipShown,15);
            Button("Skip finale").Press();Assert.IsFalse(camp.FinaleActive);
            yield return LeaveCreditsForTheDay();
        }

        // ---- Credits heading on its first frame (owner item 1, 2026-12-05) ---------------------------------------------
        // CREDITS from the menu after the victory's credits showed FOREST SAVED for a frame. What each frame draws (read in
        // Application.onBeforeRender, after every LateUpdate, EmberdeepLocalizedText's included) must already be the final
        // heading in the final face: on the first open (the page is built then), on the victory's credits, and on the menu's
        // after them, in English and in Chinese.
        TextMesh CreditsHeadingLabel()
        {
            var page=camp.MenuRoot.Find("Forest curtain call");
            return page?page.GetComponentsInChildren<TextMesh>(true)[0]:null;
        }
        IEnumerator FirstFrames(System.Action open,string english,EmberdeepLocalizedText localized,string at)
        {
            var frames=new List<(string Text,Font Font,bool Shown)>();
            void Look(){var h=CreditsHeadingLabel();if(h)frames.Add((h.text,h.font,h.gameObject.activeInHierarchy));}
            Application.onBeforeRender+=Look;
            try
            {
                open();
                for(int f=0;f<4;f++)yield return null;
            }
            finally{Application.onBeforeRender-=Look;}
            string want=localized.Translate(english);var face=localized.FontFor(EmberdeepLocalizedText.Role.Title);
            Debug.Log($"EMBERDEEP_CREDITS_FRAMES {at}: "+string.Join(" | ",frames.Select(f=>f.Text+"/"+(f.Font?f.Font.name:"none")+"/"+(f.Shown?"shown":"hidden"))));
            Assert.Greater(frames.Count,0,at+": frames drawn");
            for(int f=0;f<frames.Count;f++)
            {
                Assert.IsTrue(frames[f].Shown,at+": frame "+f+" shows the heading");
                Assert.AreEqual(want,frames[f].Text,at+": frame "+f+" heading");
                Assert.AreSame(face,frames[f].Font,at+": frame "+f+" title face");
            }
        }
        [UnityTest] public IEnumerator CreditsHeadingIsRightOnItsFirstFrame([Values("en","zh-Hans")] string code)
        {
            yield return LoadCamp();
            var localized=camp.GetComponent<EmberdeepLocalizedText>();var locale=LocalizationSettings.SelectedLocale;
            try
            {
                LocalizationSettings.SelectedLocale=LocalizationSettings.AvailableLocales.GetLocale(code);
                yield return null;yield return null;
                yield return Until(()=>localized.Ready && localized.LocaleCode==code,10);
                Assert.IsTrue(localized.Ready && localized.LocaleCode==code,code+" loaded");
                Assert.IsTrue(camp.BeginFinale());
                yield return Until(()=>camp.FinaleSkipShown,EmberdeepFinaleFlow.DuskSeconds+EmberdeepFinaleFlow.ArriveSeconds+12);
                Assert.IsNull(CreditsHeadingLabel(),"the credits page is built on its first open");
                yield return FirstFrames(()=>Button("Skip finale").Press(),"FOREST SAVED",localized,code+" victory credits (first open)");
                yield return Wait(.6f);
                Button("Leave credits").Press();Assert.AreEqual(EmberdeepCamp.MenuPage.Main,camp.ActivePage);
                yield return Wait(.6f);
                yield return FirstFrames(()=>Button("Credits").Press(),"CREDITS",localized,code+" menu credits after the victory");
                Assert.IsFalse(camp.CreditsAfterVictory);
                // Leaving on THANK YOU and opening again: CREDITS from the first frame too.
                yield return Wait(.6f);
                typeof(EmberdeepCamp).GetField("danceTime",BindingFlags.NonPublic|BindingFlags.Instance).SetValue(camp,1000f);yield return null;
                Assert.AreEqual(localized.Translate("THANK YOU"),CreditsHeadingLabel().text);
                Button("Leave credits").Press();yield return Wait(.6f);
                yield return FirstFrames(()=>Button("Credits").Press(),"CREDITS",localized,code+" menu credits after THANK YOU");
                Button("Leave credits").Press();
            }
            finally{LocalizationSettings.SelectedLocale=locale;}
            yield return Until(()=>localized.Ready && localized.LocaleCode==locale.Identifier.Code,10);
        }

        // ---- The finale flock spread over the camp (owner item 5, 2026-12-05) ------------------------------------------
        // The full flock (8) gathers, then wanders (EmberdeepFinaleFlock): as drawn (positions and the root's yaw, sway
        // included), no two bodies ever overlap and every sheep stands clear of the props on the moss. Real voice speed, so
        // the plank and the spirit stay up through the captures. Captures for the look call (Logs/EmberdeepFinale/flock-*):
        // top-down (trees, posts and the sign hidden) and from the seated eye at night, plus each sheep's trail
        // (flock-trail.csv, island units) and the top-down's mapping (flock-topdown.json).
        const float TopDownHalf=2.3f,TopDownCentreZ=-1.15f;const int TopDownPixels=1100;
        void CaptureTopDown(string name)
        {
            Directory.CreateDirectory(Output);var island=camp.CampIsland;var play=camp.Play;
            const int layer=31;var keep=new List<(GameObject Go,int Layer)>();
            void Show(Transform root){foreach(var r in root.GetComponentsInChildren<Renderer>(false)){keep.Add((r.gameObject,r.gameObject.layer));r.gameObject.layer=layer;}}
            for(int i=0;i<island.childCount;i++)
            {
                var c=island.GetChild(i);
                bool tree=c.name.Contains("Cedar") || (c.name.Contains("Broadleaf") && c.localScale.x>.6f);
                if(!tree)Show(c);
            }
            Show(play.Effects.transform);
            var go=new GameObject("Top-down capture camera");var cam=go.AddComponent<Camera>();
            var target=new RenderTexture(TopDownPixels,TopDownPixels,24,RenderTextureFormat.ARGB32){antiAliasing=4};
            var texture=new Texture2D(TopDownPixels,TopDownPixels,TextureFormat.RGBA32,false);var active=RenderTexture.active;
            try
            {
                float unit=island.lossyScale.x;
                cam.orthographic=true;cam.orthographicSize=TopDownHalf*unit;cam.cullingMask=1<<layer;
                cam.clearFlags=CameraClearFlags.SolidColor;cam.backgroundColor=new Color(.06f,.07f,.09f);
                cam.nearClipPlane=.01f;cam.farClipPlane=20;
                go.transform.SetPositionAndRotation(island.TransformPoint(new Vector3(0,8,TopDownCentreZ)),Quaternion.LookRotation(-island.up,island.forward));
                cam.targetTexture=target;cam.Render();RenderTexture.active=target;
                texture.ReadPixels(new Rect(0,0,TopDownPixels,TopDownPixels),0,0);texture.Apply();
                File.WriteAllBytes(Output+"/"+name+".png",texture.EncodeToPNG());
                File.WriteAllText(Output+"/flock-topdown.json",$"{{\"centreX\":0,\"centreZ\":{TopDownCentreZ},\"half\":{TopDownHalf},\"pixels\":{TopDownPixels}}}");
            }
            finally
            {
                RenderTexture.active=active;cam.targetTexture=null;Object.Destroy(go);target.Release();Object.Destroy(target);Object.Destroy(texture);
                foreach(var k in keep)if(k.Go)k.Go.layer=k.Layer;
            }
        }
        [UnityTest] public IEnumerator TheFullFlockSpreadsOverTheCampAndNeverOverlaps()
        {
            yield return LoadCamp();
            var run=EmberdeepSession.Run;
            typeof(FireRun).GetField("sheepSaved",BindingFlags.NonPublic|BindingFlags.Instance).SetValue(run,new[]{EmberdeepFinaleFlow.MaxFlock});
            Assert.AreEqual(EmberdeepFinaleFlow.MaxFlock,EmberdeepCamp.FinaleFlockSize);
            var play=camp.Play;EmberdeepForestSpirit.VoiceSpeed=1;
            Assert.IsTrue(camp.BeginFinale());
            yield return Until(()=>play.FlockGathered,EmberdeepFinaleFlow.DuskSeconds+EmberdeepFinaleFlow.ArriveSeconds+25);
            Assert.IsTrue(play.FlockGathered);Assert.AreEqual(EmberdeepFinaleFlow.MaxFlock,play.Flock.Count);Assert.NotNull(play.Wander);
            var trail=new StringBuilder("t,sheep,x,z,yaw,moving\n");
            float from=Time.realtimeSinceStartup,minGap=float.MaxValue;string closest="";int offMoss=0;
            float[] shots={2.5f,9f,17f};int shot=0;
            var travelled=new float[play.Flock.Count];var last=new Vector3[play.Flock.Count];
            for(int i=0;i<last.Length;i++)last[i]=EmberdeepCampPlay.ToIsland(play.Scene.Animals[i].Position);
            while(Time.realtimeSinceStartup-from<22)
            {
                float t=Time.realtimeSinceStartup-from;var animals=play.Scene.Animals;
                for(int i=0;i<animals.Length;i++)
                {
                    var p=EmberdeepCampPlay.ToIsland(animals[i].Position);travelled[i]+=Vector3.Distance(p,last[i]);last[i]=p;
                    float yaw=play.Flock.SheepRoot(i).localEulerAngles.y;
                    if(!EmberdeepFinaleFlock.Clear(new Vector2(p.x,p.z),yaw))offMoss++;
                    trail.Append($"{t:F3},{i},{p.x:F4},{p.z:F4},{yaw:F1},{(animals[i].Velocity.sqrMagnitude>.001f?1:0)}\n");
                    for(int j=0;j<i;j++)
                    {
                        float gap=EmberdeepFinaleFlock.BodyGap(new Vector2(p.x,p.z),yaw,Flat(animals[j].Position),play.Flock.SheepRoot(j).localEulerAngles.y);
                        if(gap<minGap){minGap=gap;closest=$"{j},{i} at {t:F1} s";}
                    }
                }
                if(shot<shots.Length && t>=shots[shot])
                {
                    CaptureTopDown("flock-topdown-"+(shot+1));Capture("flock-seated-"+(shot+1));shot++;
                }
                yield return null;
            }
            File.WriteAllText(Output+"/flock-trail.csv",trail.ToString());
            Debug.Log($"EMBERDEEP_FINALE_FLOCK min body gap {minGap:F3} island units ({closest}), not clear {offMoss}, travelled "+string.Join(" ",travelled.Select(d=>d.ToString("F2"))));
            Assert.AreEqual(0,offMoss,"every sheep on the moss, clear of the props, as drawn");
            Assert.GreaterOrEqual(minGap,EmberdeepFinaleFlock.Gap-.005f,"no two sheep overlap: closest "+closest);
            foreach(var d in travelled)Assert.Greater(d,.03f,"each sheep moves");
            Assert.Greater(travelled.Sum(),1,"the flock wanders");
            if(camp.FinaleSkipShown)Button("Skip finale").Press();
            yield return Until(()=>!camp.FinaleActive,40);
            yield return LeaveCreditsForTheDay();
        }
    }
}
