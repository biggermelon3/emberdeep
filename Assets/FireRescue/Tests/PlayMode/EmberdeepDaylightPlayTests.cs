using System.Collections;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace FireRescue.Tests
{
    // LoopSpec §8.1 time of day (owner 2026-12-04, D4) on the real scenes: each level opens at its own time and a next level
    // eases to the next; the camp shows the last-played level's time (morning first); the finale's night falls from dusk and
    // still ends at night; nothing leaves _EmberdeepDayGrade (or the night globals) set once its scene is gone.
    // EveryLevelAndTheCampAtTheirTime writes the owner's look-call captures to Logs/EmberdeepDaylight (or the folder in
    // EMBERDEEP_DAYLIGHT_CAPTURES): stage<N>-plan.png (seated Plan view), stage<N>-sky.png (the same seat, head up to the
    // horizon), stage<N>-fight.png (2 s after the bell, the grade without the Plan chalk), stage<N>-above.png (straight
    // down: the shadows), camp-first-visit.png, camp-after-5.png,
    // camp-after-10.png, finale-1-start.png .. finale-3-night.png.
    // Scene tests: EditorBuildSettings must list EmberdeepCamp + EmberdeepFireground.
    public sealed class EmberdeepDaylightPlayTests
    {
        static string Folder=>string.IsNullOrEmpty(System.Environment.GetEnvironmentVariable("EMBERDEEP_DAYLIGHT_CAPTURES"))?"Logs/EmberdeepDaylight":System.Environment.GetEnvironmentVariable("EMBERDEEP_DAYLIGHT_CAPTURES");
        const float SeatedEye=1.2f;
        static readonly EmberdeepFirstHints.Move[] Moves=(EmberdeepFirstHints.Move[])System.Enum.GetValues(typeof(EmberdeepFirstHints.Move));
        int[] hints;int played;

        [UnitySetUp] public IEnumerator Defaults()
        {
            played=EmberdeepTimeOfDay.LastPlayedStage;EmberdeepForestSpirit.VoiceSpeed=12;
            // Retire the first-time ghost hands so they stay out of the captures (restored in TearDown).
            hints=Moves.Select(m=>PlayerPrefs.GetInt(EmberdeepFirstHints.Key(m),-1)).ToArray();
            foreach(var m in Moves)PlayerPrefs.SetInt(EmberdeepFirstHints.Key(m),99);
            yield break;
        }
        [UnityTearDown] public IEnumerator Restore()
        {
            EmberdeepTimeOfDay.LastPlayedStage=played;EmberdeepForestSpirit.VoiceSpeed=1;
            if(hints!=null)for(int i=0;i<Moves.Length;i++)if(hints[i]<0)PlayerPrefs.DeleteKey(EmberdeepFirstHints.Key(Moves[i]));else PlayerPrefs.SetInt(EmberdeepFirstHints.Key(Moves[i]),hints[i]);
            PlayerPrefs.Save();hints=null;yield break;
        }

        static void SetStage(FireRun run,int stage)=>typeof(FireRun).GetProperty("Stage").SetValue(run,stage);
        static IEnumerator LoadFireground(int stage)
        {
            EmberdeepSession.NewExpedition();var run=EmberdeepSession.Run;
            SetStage(run,stage);Assert.IsTrue(run.StartStage(true));
            yield return SceneManager.LoadSceneAsync(EmberdeepSession.FireScene);yield return null;yield return null;
        }
        static FireRescueGame Game(){var game=Object.FindFirstObjectByType<FireRescueGame>();Assert.NotNull(game);game.SendMessage("OnApplicationFocus",true);return game;}
        static Light Lamp(Transform root,string name)=>root.GetComponentsInChildren<Light>(true).Single(l=>l.name==name);
        static IEnumerator LoadCamp()
        {
            yield return SceneManager.LoadSceneAsync(EmberdeepSession.CampScene);yield return null;
            var camp=Object.FindFirstObjectByType<EmberdeepCamp>();Assert.NotNull(camp);
            camp.Player.ViewCamera.transform.position=new Vector3(0,SeatedEye,0);
            camp.SendMessage("OnApplicationFocus",true);camp.SendMessage("OnApplicationPause",false);
            float deadline=Time.realtimeSinceStartup+10;while(!camp.IsPlaced && Time.realtimeSinceStartup<deadline)yield return null;
            Assert.IsTrue(camp.IsPlaced);Assert.IsTrue(camp.Play && camp.Play.Built,"camp art kit present");
            yield return null;
        }
        // Leaves the Emberdeep scene for an empty one: what a menu or another game of the project would inherit.
        static IEnumerator LeaveForAnEmptyScene(string name)
        {
            var current=SceneManager.GetActiveScene();
            var empty=SceneManager.CreateScene(name+" "+Time.frameCount);SceneManager.SetActiveScene(empty);
            yield return SceneManager.UnloadSceneAsync(current);yield return null;
        }
        static IEnumerator Until(System.Func<bool> done,float seconds)
        {
            float deadline=Time.realtimeSinceStartup+seconds;
            while(!done() && Time.realtimeSinceStartup<deadline)yield return null;
        }
        static IEnumerator Wait(float seconds){float until=Time.realtimeSinceStartup+seconds;while(Time.realtimeSinceStartup<until)yield return null;}
        static void Near(Vector4 expected,Vector4 actual,string at)=>Assert.Less(Vector4.Distance(expected,actual),1e-4f,at+": expected "+expected+" was "+actual);
        static void AssertShows(EmberdeepDaylight day,int stage,Light lamp,EmberdeepImmersiveSky sky,string at)
        {
            var look=EmberdeepTimeOfDay.ForStage(stage);
            Assert.AreEqual(Mathf.Max(-1,stage),day.Stage,at);Assert.IsFalse(day.Easing,at+": settled");
            Near(look.Grade,EmberdeepTimeOfDay.GlobalGrade,at+": board grade");
            Assert.AreEqual(look.Intensity,lamp.intensity,1e-3f,at+": sun intensity");
            Assert.Less(Vector3.Angle(lamp.transform.localRotation*Vector3.forward,-EmberdeepTimeOfDay.SunDirection(look.Elevation,look.Azimuth)),.5f,at+": sun direction");
            Near(look.Ambient,RenderSettings.ambientLight,at+": ambient");
            Assert.NotNull(sky,at+": sky window");Assert.IsTrue(sky.HasDay,at);Assert.AreEqual(look.Hour,sky.Day.Hour,1e-3f,at+": the sky's time");
        }

        [UnityTest] public IEnumerator EachLevelOpensAtItsTimeAndTheNextEasesIn()
        {
            yield return LoadFireground(5);
            var game=Game();var day=game.GetComponent<EmberdeepDaylight>();Assert.NotNull(day,"Emberdeep's fireground has a daylight");
            var lamp=Lamp(game.Arena,"Warm evening sun");Assert.AreSame(lamp,day.Lamp);
            AssertShows(day,5,lamp,game.ImmersiveSky,"STONE FORD");
            Assert.AreEqual(5,EmberdeepTimeOfDay.LastPlayedStage,"recorded for the camp");
            // The next level (stage 6, golden hour) eases in over EaseSeconds.
            SetStage(game.Run,6);yield return null;
            Assert.AreEqual(6,day.Stage);Assert.IsTrue(day.Easing,"time passes, not a cut");
            float midway=EmberdeepTimeOfDay.BoardBrightness(day.Current);
            yield return Until(()=>!day.Easing,EmberdeepDaylight.EaseSeconds+2);
            AssertShows(day,6,lamp,game.ImmersiveSky,"GREAT PASTURE");
            Assert.Less(EmberdeepTimeOfDay.BoardBrightness(day.Current),midway,"toward the evening");
            Assert.AreEqual(6,EmberdeepTimeOfDay.LastPlayedStage);
            yield return LeaveForAnEmptyScene("After the fireground");
            Assert.AreEqual(Vector4.zero,EmberdeepTimeOfDay.GlobalGrade,"nothing inherits the board grade");
        }

        [UnityTest] public IEnumerator TheCampShowsTheLastLevelsTimeAndMorningFirst()
        {
            EmberdeepSession.NewExpedition();EmberdeepTimeOfDay.LastPlayedStage=-1;
            yield return LoadCamp();
            var camp=Object.FindFirstObjectByType<EmberdeepCamp>();var day=camp.GetComponent<EmberdeepDaylight>();Assert.NotNull(day);
            var lamp=Lamp(camp.CampSet,"Warm camp sun");
            AssertShows(day,-1,lamp,camp.ImmersiveSky,"first visit");
            Assert.AreEqual(EmberdeepTimeOfDay.Period.Morning,EmberdeepTimeOfDay.PeriodFor(day.Stage));
            // Back from level 5 (stage 4): the afternoon.
            EmberdeepTimeOfDay.LastPlayedStage=4;
            yield return LoadCamp();
            camp=Object.FindFirstObjectByType<EmberdeepCamp>();day=camp.GetComponent<EmberdeepDaylight>();
            AssertShows(day,4,Lamp(camp.CampSet,"Warm camp sun"),camp.ImmersiveSky,"after HAYFIELD");
            Assert.AreEqual(EmberdeepTimeOfDay.Period.Afternoon,EmberdeepTimeOfDay.PeriodFor(day.Stage));
            yield return LeaveForAnEmptyScene("After the camp");
            Assert.AreEqual(Vector4.zero,EmberdeepTimeOfDay.GlobalGrade,"nothing inherits the board grade");
        }

        [UnityTest] public IEnumerator TheFinaleNightFallsFromDuskAndStillEndsAtNight()
        {
            EmberdeepSession.NewExpedition();EmberdeepTimeOfDay.LastPlayedStage=9;
            yield return LoadCamp();
            var camp=Object.FindFirstObjectByType<EmberdeepCamp>();var day=camp.GetComponent<EmberdeepDaylight>();
            var lamp=Lamp(camp.CampSet,"Warm camp sun");
            AssertShows(day,9,lamp,camp.ImmersiveSky,"after EMBERDEEP");
            var dusk=EmberdeepTimeOfDay.ForStage(9);
            Assert.IsTrue(camp.BeginFinale());
            yield return Until(()=>camp.FinaleView.Night>.3f && camp.FinaleView.Night<.7f,EmberdeepCampFinaleView.FallSeconds+3);
            float n=EmberdeepCampFinaleView.Ease(camp.FinaleView.Night);
            Assert.That(n,Is.InRange(.05f,.95f),"caught mid-fall");
            Assert.AreEqual(1-n,EmberdeepTimeOfDay.GlobalGrade.w,.08f,"the dusk grade gives way to the night grade");
            Assert.Greater(EmberdeepCampFinaleView.GlobalNight,0);
            yield return Until(()=>camp.FinaleView.IsNight,EmberdeepCampFinaleView.FallSeconds+3);
            Assert.IsTrue(camp.FinaleView.IsNight);
            Assert.AreEqual(1,EmberdeepCampFinaleView.GlobalNight,1e-4f);Assert.AreEqual(1,camp.ImmersiveSky.Night,1e-4f,"night sky");
            Assert.AreEqual(0,EmberdeepTimeOfDay.GlobalGrade.w,1e-4f,"at full night the night grade alone, as approved");
            Near(EmberdeepTimeOfDay.EveningSun,lamp.color,"the approved night lamp");Assert.AreEqual(EmberdeepTimeOfDay.EveningIntensity,lamp.intensity,1e-4f);
            Assert.AreEqual(dusk.Hour,camp.ImmersiveSky.Day.Hour,1e-3f,"the night sky fell from the dusk palette");
            Assert.AreEqual(9,day.Stage,"the camp keeps the last level's time under the night");
            yield return LeaveForAnEmptyScene("After the finale");
            Assert.AreEqual(Vector4.zero,EmberdeepTimeOfDay.GlobalGrade,"no board grade");Assert.AreEqual(0,EmberdeepCampFinaleView.GlobalNight,"no night grade");
        }

        // ---- The owner's look-call captures ------------------------------------------------------------------------
        [UnityTest] public IEnumerator EveryLevelAndTheCampAtTheirTime()
        {
            Directory.CreateDirectory(Folder);var log=new System.Text.StringBuilder();
            for(int stage=0;stage<EmberdeepLevels.Count;stage++)
            {
                yield return LoadFireground(stage);
                var game=Game();var run=game.Run;
                yield return Wait(1.4f); // the Plan look warms the fire, then freezes it
                Assert.AreEqual(FirePhase.Preparing,run.Phase,"stage "+stage+": still in Plan");
                var day=game.GetComponent<EmberdeepDaylight>();Assert.AreEqual(stage,day.Stage);Assert.IsFalse(day.Easing);
                float pitch=EmberdeepBoardFitPlayTests.Measure(game).MidAngle;
                Capture(game.Player.ViewCamera,$"{Folder}/stage{stage}-plan.png",Quaternion.LookRotation(game.Arena.forward,Vector3.up)*Quaternion.Euler(pitch,0,0));
                Capture(game.Player.ViewCamera,$"{Folder}/stage{stage}-sky.png",Quaternion.LookRotation(game.Arena.forward,Vector3.up)*Quaternion.Euler(pitch-24,0,0));
                var look=day.Current;
                log.AppendLine($"stage {stage} {run.StageName}: {EmberdeepTimeOfDay.PeriodFor(stage)} {look.Hour:0.0} h, sun el {look.Elevation:0} az {look.Azimuth:0} I {look.Intensity:0.00} shadow {look.Shadow:0.00}, board {EmberdeepTimeOfDay.BoardBrightness(look):0.00}, sky {EmberdeepTimeOfDay.SkyBrightness(look):0.00}, grade {look.Grade}");
                run.BeginCountdown();
                for(int i=0;i<400 && run.Phase==FirePhase.Preparing;i++)yield return null;
                yield return Wait(2f);
                Capture(game.Player.ViewCamera,$"{Folder}/stage{stage}-fight.png",Quaternion.LookRotation(game.Arena.forward,Vector3.up)*Quaternion.Euler(pitch,0,0));
                // Straight down on the board (top = away from the seat): where the shadows fall at this hour.
                var eye=game.Player.ViewCamera.transform;var seat=eye.position;
                eye.position=game.Arena.TransformPoint(new Vector3(0,22,5.6f));
                try{Capture(game.Player.ViewCamera,$"{Folder}/stage{stage}-above.png",Quaternion.LookRotation(-game.Arena.up,game.Arena.forward),1200,1100,40);}
                finally{eye.position=seat;}
            }
            File.WriteAllText(Folder+"/times.txt",log.ToString());Debug.Log("[EmberdeepDaylight]\n"+log);
            // The camp after level 5 and after level 10, then the finale's night fall from dusk.
            foreach(int stage in new[]{-1,4,9})
            {
                EmberdeepSession.NewExpedition();EmberdeepTimeOfDay.LastPlayedStage=stage;
                yield return LoadCamp();yield return Wait(.5f);
                var camp=Object.FindFirstObjectByType<EmberdeepCamp>();
                Capture(camp.Player.ViewCamera,stage<0?$"{Folder}/camp-first-visit.png":$"{Folder}/camp-after-{stage+1}.png",camp.Player.ViewCamera.transform.rotation,1280,960,65);
                if(stage!=9)continue;
                Assert.IsTrue(camp.BeginFinale());yield return null;
                var down=Quaternion.Euler(30,0,0); // the finale tips the desktop view down to the island (EmberdeepFinalePlayTests)
                Capture(camp.Player.ViewCamera,$"{Folder}/finale-1-start.png",down,1280,960,65);
                yield return Until(()=>camp.FinaleView.Night>=.5f,EmberdeepCampFinaleView.FallSeconds+3);
                Capture(camp.Player.ViewCamera,$"{Folder}/finale-2-falling.png",down,1280,960,65);
                yield return Until(()=>camp.FinaleView.IsNight,EmberdeepCampFinaleView.FallSeconds+3);
                yield return Wait(.3f);
                Capture(camp.Player.ViewCamera,$"{Folder}/finale-3-night.png",down,1280,960,65);
            }
        }
        // Editor-only leftovers that are not the game: Shape of Memory's sky preview domes (see EmberdeepFinalePlayTests).
        static Renderer[] EditorOnlyDomes()=>Resources.FindObjectsOfTypeAll<Renderer>()
            .Where(r=>r && r.enabled && !r.gameObject.scene.IsValid() && (r.gameObject.hideFlags&HideFlags.DontSave)!=0 && r.name.StartsWith("Sky preview")).ToArray();
        static void Capture(Camera camera,string path,Quaternion rotation,int width=1200,int height=1100,float fov=92)
        {
            var t=camera.transform;var priorRotation=t.rotation;float priorFov=camera.fieldOfView;var prior=camera.targetTexture;var active=RenderTexture.active;
            var domes=EditorOnlyDomes();foreach(var d in domes)d.enabled=false;
            var target=new RenderTexture(width,height,24,RenderTextureFormat.ARGB32){antiAliasing=4};var texture=new Texture2D(width,height,TextureFormat.RGBA32,false);
            try
            {
                t.rotation=rotation;camera.fieldOfView=fov;
                camera.targetTexture=target;camera.Render();RenderTexture.active=target;texture.ReadPixels(new Rect(0,0,width,height),0,0);texture.Apply();
                File.WriteAllBytes(path,texture.EncodeToPNG());
            }
            finally
            {
                t.rotation=priorRotation;camera.fieldOfView=priorFov;camera.targetTexture=prior;RenderTexture.active=active;
                target.Release();Object.Destroy(target);Object.Destroy(texture);foreach(var d in domes)if(d)d.enabled=true;
            }
        }
    }
}
