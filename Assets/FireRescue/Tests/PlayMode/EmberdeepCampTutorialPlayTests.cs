using System.Collections;
using System.IO;
using System.Linq;
using NUnit.Framework;
using PhysicalAssembly;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace FireRescue.Tests
{
    // LoopSpec §9 camp tutorial (workstream T), end to end in the camp scene on the desktop path: How to play, real palm
    // water packets on the campfire, the gem run dry, pump strikes filling it, the scripted spark/sheep/sapling moment,
    // the pet and the hop, the finish; the first NEW GAME asking about the tutorial once (headset test 2026-11-22: it no
    // longer starts by itself), HOW TO PLAY carrying on into the game, SKIP being remembered; camp sheep staying on the moss.
    // Voice-over (2026-11-22): the forest spirit comes out of the tent, says each step's lines with subtitles, and the
    // steps wait for it; the lines run VoiceSpeed times faster (silent) here.
    // Captures come from the seated desktop eye (1.2 m; the tutorial tips the desktop view 30 degrees down) and go to
    // Logs/EmberdeepCampTutorial/. Not a headset capture: the ghost and gem sit at their desktop spots.
    public sealed class EmberdeepCampTutorialPlayTests
    {
        const string Output="Logs/EmberdeepCampTutorial";
        const float SeatedEye=1.2f,VoiceSpeed=30;
        EmberdeepCamp camp;int? seen,water,pump;int offIsland;

        [UnitySetUp] public IEnumerator SavePrefs()
        {
            seen=Get(EmberdeepCamp.TutorialPrefsKey);water=Get(EmberdeepFirstHints.Key(EmberdeepFirstHints.Move.Water));pump=Get(EmberdeepFirstHints.Key(EmberdeepFirstHints.Move.Pump));
            EmberdeepWaterHand.Reload();EmberdeepForestSpirit.VoiceSpeed=VoiceSpeed;yield break;
        }
        [UnityTearDown] public IEnumerator RestorePrefs()
        {
            EmberdeepCamp.TutorialPromptOnDesktop=false;EmberdeepForestSpirit.VoiceSpeed=1;
            Put(EmberdeepCamp.TutorialPrefsKey,seen);Put(EmberdeepFirstHints.Key(EmberdeepFirstHints.Move.Water),water);Put(EmberdeepFirstHints.Key(EmberdeepFirstHints.Move.Pump),pump);
            PlayerPrefs.Save();yield break;
        }
        static int? Get(string key)=>PlayerPrefs.HasKey(key)?PlayerPrefs.GetInt(key):null;
        static void Put(string key,int? value){if(value.HasValue)PlayerPrefs.SetInt(key,value.Value);else PlayerPrefs.DeleteKey(key);}

        IEnumerator LoadCamp()
        {
            EmberdeepSession.NewExpedition();
            yield return SceneManager.LoadSceneAsync(EmberdeepSession.CampScene);yield return null;
            camp=Object.FindFirstObjectByType<EmberdeepCamp>();Assert.NotNull(camp);
            // A seated eye: the sign is placed at eye height, so everything below follows it.
            camp.Player.ViewCamera.transform.position=new Vector3(0,SeatedEye,0);
            camp.SendMessage("OnApplicationFocus",true);camp.SendMessage("OnApplicationPause",false);
            float deadline=Time.realtimeSinceStartup+10;while(!camp.IsPlaced && Time.realtimeSinceStartup<deadline)yield return null;
            Assert.IsTrue(camp.IsPlaced);Assert.NotNull(camp.Play);Assert.IsTrue(camp.Play.Built,"camp art kit present");
            yield return null;
        }
        static IEnumerator Until(System.Func<bool> done,float seconds,System.Action each=null)
        {
            float deadline=Time.realtimeSinceStartup+seconds;
            while(!done() && Time.realtimeSinceStartup<deadline){each?.Invoke();yield return null;}
        }
        static IEnumerator Wait(float seconds){float until=Time.realtimeSinceStartup+seconds;while(Time.realtimeSinceStartup<until)yield return null;}
        void Capture(string name)
        {
            Directory.CreateDirectory(Output);var camera=camp.Player.ViewCamera;
            var prior=camera.targetTexture;var active=RenderTexture.active;
            var target=new RenderTexture(1280,960,24,RenderTextureFormat.ARGB32){antiAliasing=4};var texture=new Texture2D(1280,960,TextureFormat.RGBA32,false);
            try
            {
                camera.targetTexture=target;camera.Render();RenderTexture.active=target;texture.ReadPixels(new Rect(0,0,1280,960),0,0);texture.Apply();
                File.WriteAllBytes(Output+"/"+name+".png",texture.EncodeToPNG());
            }
            finally{camera.targetTexture=prior;RenderTexture.active=active;target.Release();Object.Destroy(target);Object.Destroy(texture);}
        }
        WorkshopButton Button(string command)=>camp.GetComponentsInChildren<WorkshopButton>(true).Single(b=>b.Command==command);
        // Counts frames with any camp sheep off the flat moss top (EmberdeepCampPlay.SheepWalk).
        void CountOffIsland(EmberdeepCampPlay play){foreach(var a in play.Scene.Animals)if(!EmberdeepCampPlay.OnSheepWalk(EmberdeepCampPlay.ToIsland(a.Position)))offIsland++;}

        [UnityTest] public IEnumerator HowToPlayTeachesPalmWaterThePumpAndTheSheep()
        {
            yield return LoadCamp();var play=camp.Play;
            Assert.AreEqual(EmberdeepCamp.MenuPage.Main,camp.ActivePage,"Desktop never starts it by itself");
            Assert.IsTrue(Button("How to play").gameObject.activeInHierarchy);
            Capture("0-how-to-play-entry");
            Button("How to play").Press();yield return null;
            Assert.AreEqual(EmberdeepCamp.MenuPage.Tutorial,camp.ActivePage);Assert.AreEqual(EmberdeepCampTutorialFlow.Step.Intro,play.Flow.Current);
            Assert.IsTrue(Button("Skip tutorial").gameObject.activeInHierarchy);Assert.IsFalse(Button("New Game").gameObject.activeInHierarchy);
            Assert.IsTrue(play.CampfireLit);Assert.AreEqual(EmberdeepCampPlay.GemCapacity,play.GemWater);

            // 0. The forest spirit comes out of the tent, then says hello with subtitles under it.
            var spirit=play.Spirit;Assert.AreEqual(EmberdeepForestSpirit.State.Arriving,spirit.Phase);
            yield return Wait(.7f);Assert.IsTrue(spirit.Rendered);Assert.IsNull(spirit.Line,"Not a word on the way out");Capture("0b-spirit-arrives");
            Assert.IsTrue(play.PumpHeld);Assert.IsFalse(play.PumpShown,"No pump during the intro: it waits for its own lines");
            yield return Until(()=>spirit.Speaking,3);Assert.AreSame(EmberdeepSpiritLines.Intro1,spirit.Line);
            Assert.AreEqual(EmberdeepForestSpirit.State.Hovering,spirit.Phase);
            yield return null;Assert.IsFalse(string.IsNullOrEmpty(spirit.SubtitleShown),"Subtitle under the spirit");
            float below=Vector3.Dot(spirit.Position-spirit.SubtitleRoot.position,Vector3.up);
            Assert.AreEqual(EmberdeepForestSpirit.SubtitleBelow,below,.01f,"The subtitle hangs under the orb");
            Capture("0c-spirit-says-hello");
            Assert.IsNull(play.HintShowing,"No ghost during the intro");
            Assert.AreEqual(0,play.IslandGrade,"in colour while the spirit says hello");
            // 0b. Owner's playtest 2026-12-05: as the spirit introduces the gem, the island greys (the Plan look's chalk
            // grade) and the gem keeps its colour in a breathing halo; no ghost for it. Slower voice for the capture.
            yield return Until(()=>spirit.Line==EmberdeepSpiritLines.Intro2,4);Assert.AreSame(EmberdeepSpiritLines.Intro2,spirit.Line);
            EmberdeepForestSpirit.VoiceSpeed=3;
            yield return Until(()=>play.GemSpotlight>=1,1);
            Assert.IsTrue(play.GemSpotlit);Assert.AreEqual(EmberdeepCampPlay.GemSpotGrade,play.IslandGrade,1e-3f);
            Assert.AreEqual(EmberdeepCampPlay.GemSpotGrade,Shader.GetGlobalFloat(EmberdeepPlanLook.GradeId),1e-3f,"the island's surfaces take the grade");
            Assert.AreEqual(0,Shader.GetGlobalVector(EmberdeepPlanLook.FloodId).w,1e-4f,"all of it (no flood yet)");
            Assert.IsTrue(play.Gem.gameObject.activeInHierarchy && play.GemHaloShown,"the gem in its halo");
            Assert.Greater(play.Gem.Pulse,0,"breathing");Assert.IsNull(play.HintShowing,"no ghost for the gem");
            foreach(var r in play.Gem.GetComponentsInChildren<Renderer>())
                if(r.sharedMaterial.HasProperty("_PlanGradeScale"))Assert.AreEqual(0,r.sharedMaterial.GetFloat("_PlanGradeScale"),r.name+" keeps its colour");
            yield return Wait(.3f);Capture("0d-gem-spotlight");
            EmberdeepForestSpirit.VoiceSpeed=VoiceSpeed;
            yield return Until(()=>play.IslandFloodRadius>0,3);Assert.Greater(play.IslandFloodRadius,0,"the colour floods back from the island's middle");
            yield return Until(()=>play.IslandGrade<=0 || play.GemSpotlit,2);
            if(!play.GemSpotlit)Assert.AreEqual(0,Shader.GetGlobalFloat(EmberdeepPlanLook.GradeId),1e-4f,"...and the grade lets go");
            yield return Until(()=>play.Flow.Current==EmberdeepCampTutorialFlow.Step.Campfire,4);
            Assert.AreEqual(EmberdeepCampTutorialFlow.Step.Campfire,play.Flow.Current,"The intro's lines, then the campfire");
            Assert.IsTrue(play.Director.Said(EmberdeepSpiritLines.Intro2));Assert.AreEqual(0,play.Flow.Chip,"the drop chip lights");
            yield return Wait(.4f);
            Assert.AreEqual(EmberdeepInteractionDemo.Action.Goddess,play.HintShowing,"Ghost palm-water hint");
            Assert.IsTrue(play.Director.Said(EmberdeepSpiritLines.FireAim),"The spirit asks for palm water");
            // "Then press the gem" puts the gem in the spotlight again (the readout stands down under it).
            yield return Until(()=>play.Director.Said(EmberdeepSpiritLines.FirePress) && play.GemSpotlight<=0,4);
            Assert.IsTrue(play.Director.Said(EmberdeepSpiritLines.FirePress));Assert.AreEqual(0,play.IslandGrade);
            // Owner 2026-11-28: How to play's fires carry the level trees' heat bar and flame pin (EmberdeepTreeReadout).
            Assert.IsTrue(play.Readout && play.Readout.gameObject.activeInHierarchy,"the fire readout shows in How to play");
            Assert.AreEqual(1,play.Readout.Markers,"one heat bar + flame pin: the burning campfire");
            Capture("1-campfire");

            // 1. Palm water: real packets from the palm put the campfire out.
            float sprayed=0;bool shot=false;
            yield return Until(()=>!play.CampfireLit,8,()=>{play.SprayAt(play.FireWorld(EmberdeepCampPlay.Campfire));sprayed+=Time.unscaledDeltaTime;if(sprayed>.8f && !shot){shot=true;Capture("1b-campfire-spray");}});
            Assert.IsFalse(play.CampfireLit,"Water packets put the campfire out");
            Assert.Greater(play.GemWater,0);Assert.Less(play.GemWater,EmberdeepCampPlay.GemCapacity);
            Assert.IsFalse(play.Director.Said(EmberdeepSpiritLines.FireFirstSpray),"\"Too fiddly?\" cut (owner 2026-12-06)");
            Assert.IsFalse(play.PumpShown,"Still no pump during the campfire step");
            yield return Until(()=>play.Flow.Current==EmberdeepCampTutorialFlow.Step.Pump,8);
            Assert.AreEqual(0,play.Flow.Detours,"put out with water to spare: the pump step in order");

            // 2. The pump rises in only once its lines are said (joke, then how-to), on the water the campfire left: it
            // glows, strikes top the gem up. No emptying, no relight, no passive refill in this step.
            Assert.AreEqual(EmberdeepCampTutorialFlow.Step.Pump,play.Flow.Current);
            float left=play.GemWater;int before=play.PumpStrikes;
            Assert.IsTrue(play.PumpHeld,"hidden while the spirit introduces it");Assert.IsFalse(play.PumpShown);
            play.StrikePump();Assert.AreEqual(before,play.PumpStrikes,"no strike lands on a hidden pump");
            yield return Until(()=>play.PumpShown,4);
            Assert.IsTrue(play.PumpShown,"the pump rises in");
            Assert.IsTrue(play.Director.Said(EmberdeepSpiritLines.PumpJoke) && play.Director.Said(EmberdeepSpiritLines.PumpHow),"after both lines");
            Assert.IsFalse(play.Spirit.Speaking,"...and once the how-to has finished");
            Assert.AreEqual(left,play.GemWater,.001f,"No passive refill while the tutorial teaches the pump");
            yield return Until(()=>play.PumpGlowing,2);
            Assert.IsTrue(play.PumpGlowing,"The pump step lights the pump");Assert.IsFalse(play.GemEmpty);
            yield return Wait(EmberdeepCampPlay.PumpRiseSeconds+.2f);
            Assert.AreEqual(EmberdeepInteractionDemo.Action.Hammer,play.HintShowing);
            Assert.IsFalse(play.CampfireLit,"No relight in the pump step");
            Capture("2-pump-glows");
            int strikes=0;
            while(!play.GemPumpedFull && strikes<20){play.StrikePump();strikes++;if(strikes==2){yield return Wait(.12f);Capture("2b-pump-strike");}yield return Wait(.25f);}
            Assert.IsTrue(play.GemPumpedFull,"Hammering topped the gem up");Assert.GreaterOrEqual(strikes,1);
            yield return Until(()=>play.Director.Said(EmberdeepSpiritLines.PumpDone),2);Assert.IsTrue(play.Director.Said(EmberdeepSpiritLines.PumpDone),"\"There. Full.\"");
            yield return Wait(.2f);Capture("2c-gem-full");

            // 3. A spark lands on a sheep; it bolts and lights the sapling. Put both out.
            yield return Until(()=>play.Flow.Current==EmberdeepCampTutorialFlow.Step.Sheep,3);
            Assert.AreEqual(EmberdeepCampTutorialFlow.Step.Sheep,play.Flow.Current);
            yield return Until(()=>play.SheepMoment==EmberdeepCampPlay.Moment.Spark,3);
            yield return Wait(.45f);Capture("3a-spark");
            yield return Until(()=>play.SheepOnFire,2);Assert.IsTrue(play.SheepOnFire);
            Assert.AreEqual(AnimalState.Running,play.Scene.Animals[EmberdeepCampPlay.TutorialSheep].State);
            yield return null;Assert.AreSame(EmberdeepSpiritLines.SheepFire,spirit.Line,"\"You fluffy idiot\" as it catches");
            yield return Wait(.15f);Capture("3b-sheep-on-fire");
            // Owner 2026-12-03: the burning sheep carries the fires' flame pin; its bar is its health and drains while it burns.
            Assert.AreEqual(1,play.Readout.SheepPins,"a flame pin over the burning sheep");
            Assert.Less(play.Readout.SheepBarOf(EmberdeepCampPlay.TutorialSheep),1,"its bar drains");
            yield return Until(()=>play.SaplingBurning,3);Assert.IsTrue(play.SaplingBurning,"The burning sheep lights the sapling");
            yield return Wait(.4f);Assert.AreEqual(EmberdeepInteractionDemo.Action.Goddess,play.HintShowing);Capture("3c-sapling-catches");
            offIsland=0;
            yield return Until(()=>!play.SheepOnFire,5,()=>{CountOffIsland(play);play.SprayAt(play.SheepWorld(EmberdeepCampPlay.TutorialSheep));});
            Assert.IsFalse(play.SheepOnFire);
            yield return Until(()=>!play.SaplingBurning,8,()=>{CountOffIsland(play);if(play.GemEmpty)play.StrikePump();else play.SprayAt(play.FireWorld(EmberdeepCampPlay.Sapling));});
            Assert.IsFalse(play.SaplingBurning);
            Assert.Zero(offIsland,"The burning sheep's dash and panic stay on the island's moss");
            yield return Until(()=>play.SheepMoment==EmberdeepCampPlay.Moment.Saved,1);Assert.AreEqual(EmberdeepCampPlay.Moment.Saved,play.SheepMoment);

            // 4. Pet the saved sheep: B's pet + hop.
            yield return Until(()=>play.Flow.Current==EmberdeepCampTutorialFlow.Step.Pet,3);
            Assert.AreEqual(EmberdeepCampTutorialFlow.Step.Pet,play.Flow.Current);
            yield return Wait(.5f);Assert.AreEqual(EmberdeepInteractionDemo.Action.Slap,play.HintShowing,"Ghost stroke over the sheep");
            Capture("4-pet-hint");
            // Owner's playtest 2026-12-05: the campfire put out now stays out (it relit every 6 s under the pet step).
            yield return Until(()=>!play.CampfireLit,10,()=>{if(play.GemEmpty)play.StrikePump();else play.SprayAt(play.FireWorld(EmberdeepCampPlay.Campfire));});
            Assert.IsFalse(play.CampfireLit);
            yield return Wait(EmberdeepCampPlay.RelightSeconds+.5f);
            Assert.IsFalse(play.CampfireLit,"How to play never relights the campfire by itself");
            Assert.AreEqual(EmberdeepCampTutorialFlow.Step.Pet,play.Flow.Current);
            Assert.IsTrue(play.PetSheep(EmberdeepCampPlay.TutorialSheep));yield return Wait(.2f);
            Assert.IsTrue(play.Flock.Hopping(EmberdeepCampPlay.TutorialSheep),"The boing hop");Capture("4b-pet-hop");

            yield return Until(()=>play.Flow.Current==EmberdeepCampTutorialFlow.Step.Done,4);
            Assert.AreEqual(EmberdeepCampTutorialFlow.Step.Done,play.Flow.Current);
            Assert.IsTrue(play.Director.Said(EmberdeepSpiritLines.PetHow) || play.Director.Said(EmberdeepSpiritLines.SheepFire));
            yield return Until(()=>spirit.Line==EmberdeepSpiritLines.Outro,2);Assert.AreSame(EmberdeepSpiritLines.Outro,spirit.Line,"The send-off");
            yield return Wait(.2f);Capture("5-done");
            yield return Until(()=>!play.Flow.Active,EmberdeepCampTutorialFlow.DoneSeconds+EmberdeepCampTutorialFlow.OutroHold+3);
            Assert.AreEqual(EmberdeepCamp.MenuPage.Main,camp.ActivePage);Assert.IsTrue(EmberdeepCamp.TutorialSeen);
            Assert.AreEqual(EmberdeepForestSpirit.State.Leaving,spirit.Phase,"It goes back into the tent");
            yield return Until(()=>!spirit.Visible,EmberdeepForestSpirit.LeaveSeconds+1);Assert.IsFalse(spirit.Visible);
            Assert.AreEqual(Quaternion.identity,camp.Player.ViewCamera.transform.rotation);
            Assert.IsFalse(camp.Transitioning,"How to play from the main page returns to the menu");
            Assert.IsFalse(play.CampfireLit);
            yield return Until(()=>play.CampfireLit,EmberdeepCampPlay.RelightSeconds+1);
            Assert.IsTrue(play.CampfireLit,"after the tutorial the idle camp's practice relight is back");
        }

        // Owner's playtest 2026-12-05: a gem run dry on the burning campfire left the player stuck (the pump was still
        // hidden). It now goes to the pump step (its lines, ghost and pump), then back to the campfire; the pump is not
        // taught twice.
        [UnityTest] public IEnumerator ADryGemOnTheBurningCampfireTeachesThePumpThenComesBack()
        {
            yield return LoadCamp();var play=camp.Play;
            Button("How to play").Press();yield return null;
            yield return Until(()=>play.Flow.Current==EmberdeepCampTutorialFlow.Step.Campfire,8);
            Assert.AreEqual(EmberdeepCampTutorialFlow.Step.Campfire,play.Flow.Current);Assert.IsFalse(play.PumpShown);
            // Water on the moss by the tent, well away from the campfire and the sheep, until the gem is dry.
            var aside=play.Frame.TransformPoint(EmberdeepCampPlay.ToFrame(new Vector3(-1.15f,0,-2f),0));
            yield return Until(()=>play.Flow.Current!=EmberdeepCampTutorialFlow.Step.Campfire,10,()=>play.SprayAt(aside));
            Assert.AreEqual(EmberdeepCampTutorialFlow.Step.Pump,play.Flow.Current,"dry: the pump step");Assert.IsTrue(play.Flow.Detour);
            Assert.IsTrue(play.CampfireLit,"the campfire still burns");Assert.IsTrue(play.GemEmpty);
            Assert.AreEqual(1,play.Flow.Chip);Assert.IsFalse(play.Flow.ChipDone(0),"the drop chip is not done");
            yield return Until(()=>play.PumpShown,6);Assert.IsTrue(play.PumpShown,"the pump rises in after its lines");
            Assert.IsTrue(play.Director.Said(EmberdeepSpiritLines.PumpJoke) && play.Director.Said(EmberdeepSpiritLines.PumpHow));
            yield return Wait(EmberdeepCampPlay.PumpRiseSeconds+.2f);
            Assert.AreEqual(EmberdeepInteractionDemo.Action.Hammer,play.HintShowing);Assert.IsTrue(play.PumpGlowing);
            Capture("7-dry-gem-pump");
            int strikes=0;
            while(!play.GemPumpedFull && strikes<40){play.StrikePump();strikes++;yield return Wait(.2f);}
            Assert.IsTrue(play.GemPumpedFull,"hammered full");
            yield return Until(()=>play.Flow.Current!=EmberdeepCampTutorialFlow.Step.Pump,4);
            Assert.AreEqual(EmberdeepCampTutorialFlow.Step.Campfire,play.Flow.Current,"back to the campfire");Assert.IsFalse(play.Flow.Detour);
            Assert.IsTrue(play.PumpShown,"the pump stays");Assert.IsFalse(play.PumpHeld);
            Assert.IsTrue(play.Flow.ChipDone(1),"the fist chip is done");Assert.IsFalse(play.Flow.ChipDone(0));
            yield return Wait(.3f);Capture("7b-back-to-the-campfire");
            yield return Until(()=>!play.CampfireLit,10,()=>{if(play.GemEmpty)play.StrikePump();else play.SprayAt(play.FireWorld(EmberdeepCampPlay.Campfire));});
            Assert.IsFalse(play.CampfireLit);
            yield return Until(()=>play.Flow.Current!=EmberdeepCampTutorialFlow.Step.Campfire,5);
            Assert.AreEqual(EmberdeepCampTutorialFlow.Step.Sheep,play.Flow.Current,"the pump is not taught twice");Assert.AreEqual(1,play.Flow.Detours);
            Assert.IsTrue(play.Flow.ChipDone(0) && play.Flow.ChipDone(1));
            Button("Skip tutorial").Press();yield return null;
        }

        // Owner 2026-12-05 (the fireground's rule since 12-03): palm water on a fire's root, trunk or crown counts, flying
        // through it on its way to the ground; the aim's prediction flies the same way.
        [UnityTest] public IEnumerator PalmWaterOnTheRootTrunkOrCrownCounts()
        {
            yield return LoadCamp();var play=camp.Play;Assert.IsFalse(play.Flow.Active);
            var frame=play.Frame;var sapling=play.Scene.Trees[EmberdeepCampPlay.Sapling];var campfire=play.Scene.Trees[EmberdeepCampPlay.Campfire];
            Assert.IsTrue(play.CampfireLit);
            var report=new System.Text.StringBuilder();
            foreach(var (tree,index) in new[]{(sapling,EmberdeepCampPlay.Sapling),(campfire,EmberdeepCampPlay.Campfire)})
            foreach(var (part,height) in index==EmberdeepCampPlay.Sapling?new[]{("root",0f),("trunk",.45f),("crown",1.15f)}:new[]{("root",0f),("logs",.3f),("flames",.85f)})
            {
                tree.State=TreeState.Burning;tree.Heat=100;tree.Fuel=100;
                var at=frame.TransformPoint(new Vector3(tree.Position.x,height,tree.Position.z));
                bool crossed=false;
                // A short burst, then the packets' flight (~.3 s at camp) before reading the fire.
                float until=Time.realtimeSinceStartup+.3f;
                while(Time.realtimeSinceStartup<until){play.SprayAt(at);yield return null;crossed|=play.AimCrossed.Contains(index);}
                yield return Wait(.8f);
                float heat=tree.Heat;report.AppendLine($"{(index==0?"campfire":"sapling")} {part}: heat 100 -> {heat:F1}, crossed {crossed}");
                Assert.Less(heat,100,$"water on the {part} counts");
                if(height>0)Assert.IsTrue(crossed,$"the aim's flight crosses the {part}");
            }
            // The old rule's reach (9 cm round the fire point) never covered the sapling's root.
            Assert.Greater(Vector3.Distance(frame.TransformPoint(new Vector3(sapling.Position.x,0,sapling.Position.z)),play.FireWorld(EmberdeepCampPlay.Sapling)),EmberdeepCampPlay.WaterRadius);
            Directory.CreateDirectory(Output);File.WriteAllText(Output+"/water-column.txt",report.ToString());
            sapling.State=TreeState.Safe;sapling.Heat=0;
        }

        // Owner's playtest 2026-12-05: the menu board's gem is the hand's own gem in the orb socket, not the painted water.
        [UnityTest] public IEnumerator MenuBoardHoldsTheHandsGemInItsSocket()
        {
            yield return LoadCamp();yield return Wait(.3f);
            var gem=camp.MenuGem;Assert.NotNull(gem,"a real gem on the menu board");Assert.IsTrue(gem.Authored,"the art kit's crystal");
            Assert.IsTrue(gem.gameObject.activeInHierarchy);Assert.AreEqual(1,gem.Fill,1e-4f,"full");Assert.IsFalse(gem.Dull);
            var orb=gem.transform.parent;Assert.AreEqual("Forest orb",orb.name,"in the socket's anchor (the finale glows it)");
            Assert.IsTrue(gem.GetComponentsInChildren<Renderer>(true).Where(r=>r.name.StartsWith("Plate")).All(r=>!r.enabled),"no leather patch");
            var skins=camp.GetComponentsInChildren<EmberdeepForestUi>(true);
            var menu=skins.Single(s=>s.name=="Menu board");Assert.IsTrue(menu.OrbGem);
            Assert.AreEqual(1,menu.Frame.GetComponent<Renderer>().sharedMaterials[1].GetFloat("_OrbRecess"),"the painted water is hidden");
            var tutorial=skins.Single(s=>s.name=="Tutorial board");Assert.IsFalse(tutorial.OrbGem,"other boards keep the painted orb");
            Assert.IsNull(tutorial.Frame.Find("Forest orb").GetComponentInChildren<EmberdeepManaCrystal>(true));
            // Centred on the socket's water disc (~6 cm), a little proud of it toward the eye.
            var disc=menu.OrbDiscOffset(out float radius);Assert.AreEqual(.03f,radius,.004f);
            Assert.AreEqual(0,Vector3.ProjectOnPlane(gem.transform.localPosition-disc,Vector3.forward).magnitude,.006f,"on the disc's centre");
            // Faces the seated eye.
            var eye=camp.Player.ViewCamera.transform.position;
            Assert.Greater(Vector3.Dot(gem.transform.up,(eye-gem.transform.position).normalized),.97f,"its face turns to the eye");
            float a=gem.Pulse;yield return Wait(.6f);Assert.AreNotEqual(a,gem.Pulse,"a gentle pulse");
            Assert.LessOrEqual(Mathf.Max(a,gem.Pulse),.25f,"gentle");
            // Before / after: the painted orb (shared cutout material, no gem) and the gem.
            var camera=camp.Player.ViewCamera;var frameRenderer=menu.Frame.GetComponent<Renderer>();var mats=frameRenderer.sharedMaterials;
            Capture("8-menu-gem-seat");
            var keep=(camera.transform.position,camera.transform.rotation,camera.fieldOfView);
            try
            {
                camera.transform.position=orb.position-camp.MenuRoot.forward*.32f;camera.transform.rotation=Quaternion.LookRotation(orb.position-camera.transform.position,camp.MenuRoot.up);camera.fieldOfView=28;
                Capture("8b-menu-gem-after");
                gem.gameObject.SetActive(false);frameRenderer.sharedMaterials=new[]{mats[0],Resources.Load<Material>("EmberdeepForestSkin/Cutout")};
                Capture("8a-menu-gem-before");
            }
            finally
            {
                gem.gameObject.SetActive(true);frameRenderer.sharedMaterials=mats;
                camera.transform.SetPositionAndRotation(keep.Item1,keep.Item2);camera.fieldOfView=keep.Item3;
            }
        }

        [UnityTest] public IEnumerator FirstPlayAsksAboutTheTutorialOnceAndSkipIsRemembered()
        {
            EmberdeepCamp.ResetTutorialSeen();EmberdeepCamp.TutorialPromptOnDesktop=true;
            yield return LoadCamp();yield return Wait(.3f);
            Assert.AreEqual(EmberdeepCamp.MenuPage.Main,camp.ActivePage,"First launch never starts the tutorial by itself");
            Assert.IsFalse(camp.TutorialActive);Assert.IsTrue(camp.AsksBeforePlay);
            Button("New Game").Press();yield return null;
            Assert.AreEqual(EmberdeepCamp.MenuPage.TutorialPrompt,camp.ActivePage,"NEW GAME asks first");
            Assert.IsFalse(camp.Transitioning);Assert.IsTrue(camp.PlayPending);
            Assert.IsTrue(Button("Prompt how to play").gameObject.activeInHierarchy);Assert.IsTrue(Button("Prompt skip").gameObject.activeInHierarchy);
            Assert.IsFalse(Button("New Game").gameObject.activeInHierarchy);
            Assert.IsTrue(camp.GetComponentsInChildren<TextMesh>().Any(t=>t.text==EmberdeepCamp.PromptTitle));
            Assert.IsTrue(camp.GetComponentsInChildren<TextMesh>().Any(t=>t.text==EmberdeepCamp.PromptText));
            yield return Wait(.2f);Capture("6-first-play-prompt");
            Button("Prompt skip").Press();yield return null;
            Assert.IsTrue(EmberdeepCamp.TutorialSeen,"SKIP is remembered");Assert.IsFalse(camp.AsksBeforePlay,"...so it never asks again");
            Assert.IsTrue(camp.Transitioning,"SKIP starts the game");Assert.IsFalse(camp.PlayPending);
            Assert.IsFalse(camp.TutorialActive);
        }

        [UnityTest] public IEnumerator FirstPlayHowToPlayRunsTheTutorialThenStartsTheGame()
        {
            EmberdeepCamp.ResetTutorialSeen();EmberdeepCamp.TutorialPromptOnDesktop=true;
            yield return LoadCamp();yield return null;
            Button("New Game").Press();yield return null;
            Assert.AreEqual(EmberdeepCamp.MenuPage.TutorialPrompt,camp.ActivePage);
            Button("Prompt how to play").Press();yield return null;
            Assert.AreEqual(EmberdeepCamp.MenuPage.Tutorial,camp.ActivePage);Assert.IsTrue(camp.TutorialActive);
            Assert.IsTrue(camp.PlayPending,"The NEW GAME press waits for the tutorial");Assert.IsFalse(camp.Transitioning);
            Assert.IsFalse(camp.GetComponentsInChildren<TextMesh>().Any(t=>t.text.Contains("PINCH")),"No sentences on the tutorial sign");
            yield return Wait(.3f);
            Button("Skip tutorial").Press();yield return null;
            Assert.IsTrue(EmberdeepCamp.TutorialSeen);Assert.IsFalse(camp.TutorialActive);Assert.IsNull(camp.Play.HintShowing);
            Assert.IsFalse(camp.Play.Spirit.Speaking,"SKIP silences the spirit");Assert.AreEqual(1f,EmberdeepAudioSettings.Ducking,.001f,"...and the duck lets go");
            Assert.IsTrue(camp.Transitioning,"Done with the tutorial, the game starts");Assert.IsFalse(camp.PlayPending);
        }

        // The owner's rule: a line whose deed is already done is skipped. Put the campfire out while the spirit is still
        // saying hello, and the campfire step is done without its lines.
        [UnityTest] public IEnumerator PuttingTheCampfireOutDuringTheIntroSkipsItsLines()
        {
            yield return LoadCamp();var play=camp.Play;
            Button("How to play").Press();yield return null;
            yield return Until(()=>!play.CampfireLit,8,()=>play.SprayAt(play.FireWorld(EmberdeepCampPlay.Campfire)));
            Assert.IsFalse(play.CampfireLit);Assert.AreEqual(EmberdeepCampTutorialFlow.Step.Intro,play.Flow.Current,"still saying hello");
            yield return Until(()=>play.Flow.Current==EmberdeepCampTutorialFlow.Step.Pump,8);
            Assert.AreEqual(EmberdeepCampTutorialFlow.Step.Pump,play.Flow.Current);Assert.IsFalse(play.CampfireLit,"not relit to teach it again");
            Assert.IsTrue(play.Director.Said(EmberdeepSpiritLines.Intro2),"the hello is never cut");
            Assert.IsFalse(play.Director.Said(EmberdeepSpiritLines.FireAim));Assert.IsFalse(play.Director.Said(EmberdeepSpiritLines.FirePress));
            Button("Skip tutorial").Press();yield return null;
            Assert.AreEqual(EmberdeepForestSpirit.State.Leaving,play.Spirit.Phase);
        }

        [UnityTest] public IEnumerator CampSheepArePettableAndTheCampfireRelightsOutsideTheTutorial()
        {
            yield return LoadCamp();var play=camp.Play;Assert.IsFalse(play.Flow.Active);
            Assert.IsTrue(play.PumpShown,"Outside the tutorial the pump is simply there");Assert.IsFalse(play.PumpHeld);
            Assert.IsTrue(play.PetSheep(EmberdeepCampPlay.Lamb));yield return Wait(.15f);
            Assert.IsTrue(play.Flock.Hopping(EmberdeepCampPlay.Lamb));
            Assert.IsFalse(play.PetSheep(EmberdeepCampPlay.Lamb),"Pet cooldown");
            yield return Until(()=>!play.CampfireLit,8,()=>play.SprayAt(play.FireWorld(EmberdeepCampPlay.Campfire)));
            Assert.IsFalse(play.CampfireLit);
            yield return Until(()=>play.CampfireLit,EmberdeepCampPlay.RelightSeconds+1);
            Assert.IsTrue(play.CampfireLit,"Practice any time: the campfire relights");
        }
    }
}
