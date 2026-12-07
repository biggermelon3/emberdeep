using System.Collections;
using System.Globalization;
using System.IO;
using System.Linq;
using NUnit.Framework;
using PhysicalAssembly;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace FireRescue.Tests
{
    // Owner's playtest round 2 (2026-12-05), ember-rimui: the default board 10 cm farther with the pump and the bell brought
    // nearer (item 9), no rim hourglass (11), the rim strip counting losses (12) and the in-level SETTINGS panel from the
    // results and the level select (16). On the real fireground at the default (tilted) play area; captures and numbers to
    // Logs/EmberdeepRimUi2/ (rewritten each run).
    public sealed class EmberdeepRimUi2PlayTests
    {
        const string Output="Logs/EmberdeepRimUi2";
        static readonly CultureInfo C=CultureInfo.InvariantCulture;
        static readonly EmberdeepFirstHints.Move[] Moves=(EmberdeepFirstHints.Move[])System.Enum.GetValues(typeof(EmberdeepFirstHints.Move));
        int[] hints;EmberdeepSettingsPrefs prefs;

        [SetUp] public void Save()
        {
            hints=Moves.Select(m=>PlayerPrefs.GetInt(EmberdeepFirstHints.Key(m),-1)).ToArray();
            prefs=EmberdeepSettingsPrefs.Save();
            foreach(var key in new[]{EmberdeepPlayArea.HeightKey,EmberdeepPlayArea.DistanceKey,EmberdeepPlayArea.TiltedKey})PlayerPrefs.DeleteKey(key);
            EmberdeepPlayArea.Reload();EmberdeepWaterHand.Reload();EmberdeepAudioSettings.Reload();Directory.CreateDirectory(Output);
        }
        [TearDown] public void Restore()
        {
            for(int i=0;i<Moves.Length;i++)if(hints[i]<0)PlayerPrefs.DeleteKey(EmberdeepFirstHints.Key(Moves[i]));else PlayerPrefs.SetInt(EmberdeepFirstHints.Key(Moves[i]),hints[i]);
            prefs.Restore();EmberdeepPlayArea.Reload();EmberdeepWaterHand.Reload();EmberdeepAudioSettings.Reload();EmberdeepAudioSettings.Apply();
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
                if(run.NeedsMagicUpgrade && !run.BuyMagicUpgrade())break;
                if(!run.StartStage(true))break;
            }
        }
        static IEnumerator Load(int stage)
        {
            EmberdeepSession.NewExpedition();AdvanceTo(EmberdeepSession.Run,stage);Assert.AreEqual(stage,EmberdeepSession.Run.Stage);
            yield return SceneManager.LoadSceneAsync(EmberdeepSession.FireScene);yield return null;yield return null;
            Object.FindFirstObjectByType<FireRescueGame>().SendMessage("OnApplicationFocus",true);
            yield return Wait(1.2f); // the rim re-measures the plinth every second
        }
        static WorkshopButton Button(FireRescueGame game,string command)=>game.GetComponentsInChildren<WorkshopButton>(true).Single(b=>b.Command==command);
        static Transform Panel(FireRescueGame game,string name)=>game.Arena.Cast<Transform>().Single(t=>t.name==name);
        static float Down(Vector3 eye,Vector3 p)=>Mathf.Atan2(eye.y-p.y,Vector3.ProjectOnPlane(p-eye,Vector3.up).magnitude)*Mathf.Rad2Deg;
        static void Note(string text){File.AppendAllText(Output+"/numbers.txt",text+"\n");Debug.Log("EMBERDEEP_RIMUI2 "+text);}
        // A camera of its own at the seated eye, straight at a point (headset-like field of view).
        static void Capture(FireRescueGame game,string name,Vector3 look,float fov=92)
        {
            var view=game.Player.ViewCamera;var from=view.transform.position;var go=new GameObject("Capture camera");var camera=go.AddComponent<Camera>();
            var target=new RenderTexture(1200,1100,24,RenderTextureFormat.ARGB32){antiAliasing=4};var texture=new Texture2D(1200,1100,TextureFormat.RGBA32,false);var active=RenderTexture.active;
            try
            {
                camera.CopyFrom(view);camera.nearClipPlane=.005f;camera.fieldOfView=fov;
                go.transform.SetPositionAndRotation(from,Quaternion.LookRotation(look-from,Vector3.up));
                camera.targetTexture=target;camera.Render();RenderTexture.active=target;texture.ReadPixels(new Rect(0,0,1200,1100),0,0);texture.Apply();
                File.WriteAllBytes(Output+"/"+name+".png",texture.EncodeToPNG());
            }
            finally{RenderTexture.active=active;camera.targetTexture=null;target.Release();Object.Destroy(target);Object.Destroy(texture);Object.Destroy(go);}
        }
        // Along the board's flat heading from the eye: right, up, ahead (m).
        static Vector3 FromEye(FireRescueGame game,Vector3 p)
        {
            var eye=game.Player.ViewCamera.transform.position;var flat=Vector3.ProjectOnPlane(game.Arena.forward,Vector3.up).normalized;
            var right=Vector3.Cross(Vector3.up,flat);var d=p-eye;return new Vector3(Vector3.Dot(d,right),d.y,Vector3.Dot(d,flat));
        }

        // Item 9 + 11: the default seat (-14 / +22 cm, tilted): front row 62 cm out, the pump cap 25 cm ahead and 30 cm under
        // the eye, the bell's knob over the field's front third within a seated arm; no hourglass on the rim.
        [UnityTest] public IEnumerator DefaultSeatKeepsThePumpAndTheBellInReach()
        {
            File.WriteAllText(Output+"/numbers.txt","");
            Assert.AreEqual(.22f,EmberdeepPlayArea.Distance,1e-5f);Assert.IsTrue(EmberdeepPlayArea.Tilted,"the default board is tilted");
            yield return Load(3);
            var game=Object.FindFirstObjectByType<FireRescueGame>();var run=game.Run;var hud=game.RimHud;
            Assert.AreEqual(FirePhase.Preparing,run.Phase);Assert.True(hud.BellVisible);Assert.True(game.Pump.gameObject.activeInHierarchy);
            var eye=game.Player.ViewCamera.transform.position;
            var front=FromEye(game,game.UprightPoint(new Vector3(0,0,EmberdeepBoardLayout.FrontRowZ)));
            var cap=FromEye(game,game.Pump.CapTop);var knob=FromEye(game,hud.BellTop);
            Note(string.Format(C,"front row {0:F3} m ahead, {1:F3} m under the eye",front.z,-front.y));
            Note(string.Format(C,"pump cap: {0:F3} m aside, {1:F3} m under the eye, {2:F3} m ahead; {3:F3} m from the eye",cap.x,-cap.y,cap.z,cap.magnitude));
            Note(string.Format(C,"bell knob: {0:F3} m aside, {1:F3} m under the eye, {2:F3} m ahead ({3:F1} deg down); {4:F3} m from the eye; over z {5:F2}",
                knob.x,-knob.y,knob.z,Down(eye,hud.BellTop),knob.magnitude,hud.Field.y));
            Assert.AreEqual(.62f,front.z,.01f,"front row 62 cm ahead (+10 cm)");
            Assert.AreEqual(EmberdeepBoardLayout.PumpAhead,cap.z,.005f,"pump cap 25 cm ahead");Assert.AreEqual(EmberdeepBoardLayout.PumpCapBelowEye,-cap.y,.005f);
            Assert.That(Mathf.Abs(cap.x),Is.InRange(.35f,.45f),"beside the player");
            // 2026-12-06 (owner: "bell is still too far"): BellAhead .30 flat in the world, held aside of the vane's line.
            Assert.AreEqual(EmberdeepRimHud.BellAhead,knob.z,.01f,"bell knob BellAhead ahead of the eye");Assert.Less(knob.magnitude,.5f,"bell well within a seated arm");
            Assert.IsNull(GameObject.Find("Rim hourglass"),"no hourglass on the rim (item 11)");
            // From the seat: toward the pump and the bell together, and straight over the board.
            yield return Wait(.3f);
            Capture(game,"1-seat-default-pump-and-bell",(game.Pump.CapTop+hud.BellTop)*.5f+Vector3.down*.05f,100);
            Capture(game,"1b-seat-default-board",game.Arena.TransformPoint(new Vector3(0,0,4.7f)));
        }

        // Item 12: the rim's sheep icons count losses only: cream while alive (waiting, running, saved), dark when lost.
        [UnityTest] public IEnumerator RimStripSheepGoDarkOnlyWhenLost()
        {
            yield return Load(3);
            var game=Object.FindFirstObjectByType<FireRescueGame>();var run=game.Run;var hud=game.RimHud;
            Assume.That(run.Animals.Length,Is.AtLeast(3),"needs three sheep");
            Assert.True(game.StrikeBell());EmberdeepTestFlow.StartPrepared(run);yield return null;yield return null;
            Assert.AreEqual(FirePhase.Fighting,run.Phase);
            run.Animals[0].State=AnimalState.Rescued;run.Animals[1].State=AnimalState.Lost;yield return Wait(.3f);
            Assert.AreEqual(EmberdeepRimHud.SheepAlive,hud.SheepColor(0),"saved: cream, no green");
            Assert.AreEqual(EmberdeepRimHud.SheepLost,hud.SheepColor(1),"lost: dark");
            Assert.AreEqual(EmberdeepRimHud.SheepAlive,hud.SheepColor(2),"waiting: cream");
            Capture(game,"2-rim-losses",hud.Strip.position,40);
        }

        // Item 16: SETTINGS from the results and from the level select; live values; BACK to where it was opened.
        [UnityTest] public IEnumerator SettingsPanelFromTheResultsAndTheLevelSelect()
        {
            yield return Load(3);
            var game=Object.FindFirstObjectByType<FireRescueGame>();var run=game.Run;var hud=game.RimHud;
            Assert.False(game.OpenSettings(),"not in Plan: the settings open from the results and the level select only");
            Assert.True(game.StrikeBell());EmberdeepTestFlow.StartPrepared(run);yield return null;
            for(int i=0;i<200 && run.Phase==FirePhase.Fighting;i++){Clear(run);run.Tick(.05f,false);}
            Assert.AreEqual(FirePhase.Cleared,run.Phase);run.EvacuateSafeAnimals();
            yield return Wait(FireRescueGame.ResultsDelay+FireRescueGame.ResultsRise+.9f);Assert.True(game.ResultsVisible);
            var results=Panel(game,"Results panel");var settings=Panel(game,"Settings panel");
            var gear=Button(game,"Results settings");Assert.True(gear.gameObject.activeInHierarchy,"a small SETTINGS button on the results");
            Capture(game,"3-results-settings-button",results.position,50);

            // Open from the results.
            gear.Press();yield return null;yield return null;
            Assert.True(game.SettingsOpen);Assert.AreEqual(FireRescueGame.SettingsOrigin.Results,game.SettingsFrom);
            Assert.True(game.SettingsVisible);Assert.False(game.ResultsVisible,"the results step aside");
            Assert.True(game.RayAllowed);Assert.False(hud.StripVisible,"the rim stands down under it, as under the upgrades");
            if(game.Weathervane)Assert.False(game.Weathervane.gameObject.activeSelf,"the vane stands down under it");
            Assert.AreEqual(FireRescueGame.PauseDim,game.Feedback.Outcome.Dim,1e-4f,"dimmed like the pause, so the board reads under it");
            Assert.False(game.OpenPause(),"no pause over it");
            Assert.AreEqual("0 cm",game.SettingsValueLabel("Height"));Assert.AreEqual("0 cm",game.SettingsValueLabel("Distance"));
            Assert.AreEqual(FireRescueGame.VolumeLabel(EmberdeepAudioSettings.Music),game.SettingsValueLabel("Music"));
            Assert.True(game.SettingsChosen("Settings board tilted"),"tilted lit: the default");
            Assert.AreEqual(EmberdeepWaterHand.Left,game.SettingsChosen("Settings water hand left"));
            var eye=game.Player.ViewCamera.transform.position;
            Note(string.Format(C,"settings panel from the results: centre {0:F1} deg down, {1:F3} m from the eye",Down(eye,settings.position),Vector3.Distance(eye,settings.position)));
            Capture(game,"4-results-settings-open",settings.position,50);Capture(game,"4b-results-settings-and-board",settings.position+Vector3.down*.35f,92);

            // Live: the distance moves the board under the panel, which holds still (as the pause panel does, it re-places only
            // when the board comes up into it: pushed back, the tilted board's top rises in view); tilt, water hand, volume, hints.
            var held=settings.position;var arena=game.Arena.position;
            // A button takes one press per .45 s (WorkshopButton): the second step through the same path the buttons take.
            Button(game,"Settings distance down").Press();game.SettingsNudgeDistance(-1);yield return null;yield return null;
            Assert.AreEqual(EmberdeepPlayArea.DefaultDistance-.04f,EmberdeepPlayArea.Distance,1e-4f);Assert.AreEqual("-4 cm",game.SettingsValueLabel("Distance"));
            Assert.Greater(Vector3.Distance(arena,game.Arena.position),.03f,"the board came nearer");
            Assert.Less(Vector3.Distance(held,settings.position),1e-4f,"the panel holds still");
            yield return Wait(.5f);
            Button(game,"Settings distance up").Press();game.SettingsNudgeDistance(1);yield return null;yield return null;
            Assert.AreEqual(EmberdeepPlayArea.DefaultDistance,EmberdeepPlayArea.Distance,1e-4f);Assert.AreEqual("0 cm",game.SettingsValueLabel("Distance"));
            Assert.Less(Vector3.Distance(arena,game.Arena.position),1e-3f,"the board back at the default");
            Button(game,"Settings board flat").Press();yield return null;
            Assert.False(EmberdeepPlayArea.Tilted);Assert.True(game.SettingsChosen("Settings board flat"));Assert.AreEqual(0,game.BoardTilt,1e-4f);
            Button(game,"Settings board tilted").Press();yield return null;Assert.True(EmberdeepPlayArea.Tilted);
            bool left=EmberdeepWaterHand.Left;var pumpSide=Mathf.Sign(FromEye(game,game.Pump.CapTop).x);
            Button(game,left?"Settings water hand right":"Settings water hand left").Press();yield return null;yield return null;
            Assert.AreEqual(!left,EmberdeepWaterHand.Left);Assert.AreEqual(!left,game.WaterHandLeft,"the gem and pump follow at once");
            Assert.AreEqual(-pumpSide,Mathf.Sign(FromEye(game,game.Pump.CapTop).x),"the pump swaps sides");
            Assert.True(game.SettingsChosen(left?"Settings water hand right":"Settings water hand left"));
            Button(game,left?"Settings water hand left":"Settings water hand right").Press();yield return null;Assert.AreEqual(left,EmberdeepWaterHand.Left);
            float music=EmberdeepAudioSettings.Music;Button(game,"Settings music down").Press();yield return null;
            Assert.AreEqual(Mathf.Max(0,music-.1f),EmberdeepAudioSettings.Music,1e-4f);Assert.AreEqual(FireRescueGame.VolumeLabel(EmberdeepAudioSettings.Music),game.SettingsValueLabel("Music"));
            PlayerPrefs.SetInt(EmberdeepFirstHints.Key(EmberdeepFirstHints.Move.Bell),2);yield return null;
            Assert.False(game.SettingsHintsDimmed,"a hint was used up: SHOW HINTS lit");
            Button(game,"Settings show hints").Press();yield return null;
            Assert.True(EmberdeepFirstHints.AllFresh,"the hints come back");Assert.True(game.SettingsHintsDimmed);
            Button(game,"Settings recenter").Press();yield return Wait(.3f);Assert.True(game.SettingsVisible,"still open after a recenter");

            // BACK: the results again.
            Button(game,"Settings back").Press();yield return null;
            Assert.False(game.SettingsOpen);Assert.False(game.SettingsVisible);Assert.True(game.ResultsVisible,"back on the results");
            Assert.True(hud.StripVisible,"the rim is back");

            // The level select: its own SETTINGS button; BACK returns to the carousel. The slap hint plays there (fresh), not
            // over the settings panel.
            PlayerPrefs.DeleteKey(EmberdeepFirstHints.Key(EmberdeepFirstHints.Move.Slap));
            Button(game,"Results next").Press();yield return Wait(.8f);Assert.True(game.LevelSelectVisible);
            var select=Panel(game,"Level select");var selectGear=Button(game,"Level settings");
            Assert.True(selectGear.gameObject.activeInHierarchy,"a small SETTINGS button on the level select");
            Capture(game,"5-level-select-settings-button",select.position+Vector3.down*.05f,60);
            int level=game.SelectedLevel;
            selectGear.Press();yield return null;yield return null;
            Assert.True(game.SettingsOpen);Assert.AreEqual(FireRescueGame.SettingsOrigin.LevelSelect,game.SettingsFrom);
            Assert.True(game.LevelSelectOpen,"the select stays open under it");Assert.False(game.LevelSelectVisible);Assert.True(game.SettingsVisible);
            Assert.AreEqual(FireRescueGame.PauseDim,game.Feedback.Outcome.Dim,1e-4f,"lighter than the select's dim, so the board reads");
            game.BrowseLevel(1);Assert.AreEqual(level,game.SelectedLevel,"no browsing under it");
            yield return null;
            Assert.False(game.Hints.Visible && game.Hints.Showing==EmberdeepFirstHints.Move.Slap,"no slap ghost over the settings");
            Capture(game,"6-level-select-settings-open",settings.position,50);
            Button(game,"Settings back").Press();yield return null;
            Assert.False(game.SettingsOpen);Assert.True(game.LevelSelectVisible,"back on the level select");Assert.AreEqual(level,game.SelectedLevel);
            Assert.AreEqual(FireRescueGame.SelectDim,game.Feedback.Outcome.Dim,1e-4f);
        }
    }
}
