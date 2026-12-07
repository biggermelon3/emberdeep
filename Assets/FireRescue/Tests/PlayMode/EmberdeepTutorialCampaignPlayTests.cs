using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using PhysicalAssembly;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Lines=FireRescue.EmberdeepSpiritLines;

namespace FireRescue.Tests
{
    // Tutorials once per campaign (owner's playtest 2026-12-05). The owner "reinstalled" (Build and Run: adb install -r,
    // which keeps PlayerPrefs) and the new campaign had no tower / wind lessons: every lesson was once per install.
    // - T1: the camp's NEW GAME brings the Plan lessons, the tower tip and the ghost-hand hints back; CONTINUE keeps them
    //   done; the first-play HOW TO PLAY question stays once per install.
    // - T2: the Rain Fan's drafted lines play as subtitles under the spirit, with the whole board greyed, until recorded.
    // The real flow: the camp's buttons, the level select, TOWER HILL, WINDY RIDGE and GREAT PASTURE.
    public sealed class EmberdeepTutorialCampaignPlayTests
    {
        EmberdeepTutorialPrefs.Snapshot saved;
        [SetUp] public void Save(){saved=EmberdeepTutorialPrefs.Take();EmberdeepForestSpirit.VoiceSpeed=30;EmberdeepPlanSpirit.Enabled=true;}
        [TearDown] public void Restore()
        {
            EmberdeepForestSpirit.VoiceSpeed=1;EmberdeepPlanSpirit.Enabled=EmberdeepPlayTestDefaults.PlanIntro;EmberdeepCamp.TutorialPromptOnDesktop=false;
            EmberdeepAudioSettings.SetDuck(1);saved.Restore();
        }

        static void Focus(){var g=Object.FindFirstObjectByType<FireRescueGame>();if(g)g.SendMessage("OnApplicationFocus",true);}
        static IEnumerator Wait(float seconds){float until=Time.realtimeSinceStartup+seconds;while(Time.realtimeSinceStartup<until){Focus();yield return null;}}
        static IEnumerator WaitScene(string name)
        {float deadline=Time.realtimeSinceStartup+15;while(SceneManager.GetActiveScene().name!=name && Time.realtimeSinceStartup<deadline)yield return null;Assert.AreEqual(name,SceneManager.GetActiveScene().name);yield return null;yield return null;}
        static IEnumerator LoadCamp()
        {
            yield return SceneManager.LoadSceneAsync(EmberdeepSession.CampScene);yield return null;yield return null;
            var camp=Object.FindFirstObjectByType<EmberdeepCamp>();Assert.NotNull(camp);camp.SendMessage("OnApplicationFocus",true);
            float deadline=Time.realtimeSinceStartup+10;while(!camp.IsPlaced && Time.realtimeSinceStartup<deadline)yield return null;
            Assert.IsTrue(camp.IsPlaced,"camp placed");yield return null;
        }
        static WorkshopButton CampButton(string command)=>Object.FindFirstObjectByType<EmberdeepCamp>().GetComponentsInChildren<WorkshopButton>(true).Single(b=>b.Command==command);
        static IEnumerator EnterFireground()
        {
            yield return WaitScene(EmberdeepSession.FireScene);
            var game=Object.FindFirstObjectByType<FireRescueGame>();Assert.NotNull(game);Focus();yield return Wait(.5f);
        }
        static void Clear(FireRun run){foreach(var a in run.Animals)run.ApplyAnimalWater(a.Position,100,.6f);foreach(var t in run.Trees)if(t.State==TreeState.Burning)run.ApplyWater(t.Position,1000,.1f);}
        // Plays the level to its clear (the fire put out by hand), buys a due upgrade, then picks a level on the level
        // select and PLAYs it.
        static IEnumerator ClearAndSelect(FireRescueGame game,int next)
        {
            var run=game.Run;
            EmberdeepTestFlow.StartPrepared(run);yield return null;
            for(int i=0;i<400 && run.Phase==FirePhase.Fighting;i++){Clear(run);run.Tick(.05f,false);}
            Assert.AreEqual(FirePhase.Cleared,run.Phase,FireRun.LevelNames[run.Stage]+" cleared");
            for(int i=0;i<400 && run.AnimalsSaved<run.Animals.Length;i++)run.Tick(.05f,false);
            if(run.NeedsMagicUpgrade)Assert.IsTrue(run.BuyMagicUpgrade());
            game.OpenLevelSelect(next);yield return null;Assert.IsTrue(game.LevelSelectOpen);
            Assert.IsTrue(game.PlaySelectedLevel(),"PLAY "+FireRun.LevelNames[next]);yield return null;
            Assert.AreEqual(next,run.Stage);Assert.AreEqual(FirePhase.Preparing,run.Phase);
        }
        // What one Plan showed: the spirit's new lines, the subtitles, the grey-out, the duck, the bell, the tower tip.
        // The duck: as this Plan's first line starts (the last level's voiced line has let go by then: ~.5 s of release
        // against the spirit's 1.8 s arrival) and the lowest while this Plan's lines speak. Watching starts a few frames
        // after the last Plan's line ended, so the duck seen at the very start can still be releasing.
        sealed class Seen
        {
            public int Lines;public bool Tip,BellHeld,PieceLit,VaneLit;public float Spotlight,LowestDuck=1,DuckAtFirstLine=-1;
            public readonly List<string> Cards=new();
            public override string ToString()=>"lines "+Lines+", spotlight "+Spotlight.ToString("0.00")+", duck at first line "+DuckAtFirstLine.ToString("0.000")
                +", lowest while speaking "+LowestDuck.ToString("0.000")+", tip "+Tip+", cards "+Cards.Count;
        }
        // Watches the Plan for up to seconds: until the intro is over (and, with tip, until the tower tip shows).
        static IEnumerator Watch(FireRescueGame game,Seen seen,float seconds,bool tip=false)
        {
            int before=game.PlanSpirit?game.PlanSpirit.LinesStarted:0;
            float until=Time.realtimeSinceStartup+seconds;bool started=false;
            while(Time.realtimeSinceStartup<until)
            {
                Focus();var spirit=game.PlanSpirit;
                if(spirit){seen.Lines=spirit.LinesStarted-before;started|=seen.Lines>0;}
                if(started && seen.DuckAtFirstLine<0)seen.DuckAtFirstLine=EmberdeepAudioSettings.Ducking;
                if(started && spirit.Speaking)seen.LowestDuck=Mathf.Min(seen.LowestDuck,EmberdeepAudioSettings.Ducking);
                seen.Spotlight=Mathf.Max(seen.Spotlight,game.Spotlight);
                if(game.IntroPlaying && game.Spotlight>=1)
                {
                    seen.BellHeld|=game.RimHud && !game.RimHud.BellVisible;
                    seen.PieceLit|=game.PieceView && game.PieceView.Spotlit;seen.VaneLit|=game.Weathervane && game.Weathervane.Spotlit>0;
                }
                var card=spirit && spirit.SubtitleShown!=null?spirit.Card:null;
                if(card!=null && (seen.Cards.Count==0 || seen.Cards[^1]!=card))seen.Cards.Add(card);
                if(game.PieceView && game.PieceView.Tip && game.PieceView.Tip.Visible)seen.Tip=true;
                bool introOver=started && !game.IntroPlaying && !(spirit && spirit.Speaking);
                if(tip?seen.Tip:introOver)break;
                yield return null;
            }
        }
        static IEnumerator NewGameToTowerHill()
        {
            EmberdeepSession.NewExpedition();yield return LoadCamp();
            CampButton("New Game").Press();
            Assert.IsTrue(EmberdeepTutorialPrefs.AllLessonsDue,"NEW GAME: every per-campaign lesson is due again");
            yield return EnterFireground();
            var game=Object.FindFirstObjectByType<FireRescueGame>();Assert.AreEqual(0,game.Run.Stage,"a new campaign");
            yield return ClearAndSelect(game,1);
            yield return ClearAndSelect(game,EmberdeepPlanSpirit.TowerStage);
        }

        // The owner's report on a device that had played every lesson: NEW GAME now brings them all back, once.
        [UnityTest] public IEnumerator NewGameBringsTheLessonsBackOnce()
        {
            EmberdeepTutorialPrefs.MarkLessonsDone();PlayerPrefs.SetInt(EmberdeepCamp.TutorialPrefsKey,1);
            yield return NewGameToTowerHill();
            Assert.IsTrue(EmberdeepCamp.TutorialSeen,"the HOW TO PLAY question stays once per install");
            var game=Object.FindFirstObjectByType<FireRescueGame>();var run=game.Run;

            var tower=new Seen();yield return Watch(game,tower,EmberdeepForestSpirit.ArriveSeconds+15,tip:true);
            Assert.AreEqual(1,tower.Lines,"TOWER HILL: its line ("+tower+")");Assert.AreSame(Lines.PlanTower,game.PlanLine);
            Assert.AreEqual(1,tower.Spotlight,1e-3f,"the board greys out round the tower");Assert.IsTrue(tower.PieceLit,"the tray's tower in colour");Assert.IsTrue(tower.BellHeld);
            Assert.AreEqual(Lines.PlanTower.Cards.Length,tower.Cards.Count,"its subtitles");Assert.Less(tower.LowestDuck,1,"the recorded voice ducks the board");
            Assert.IsTrue(tower.Tip,"then the tower tip");

            yield return ClearAndSelect(game,EmberdeepPlanSpirit.WindStage);
            var wind=new Seen();yield return Watch(game,wind,EmberdeepForestSpirit.ArriveSeconds+8);
            Assert.AreEqual(1,wind.Lines,"WINDY RIDGE: its line ("+wind+")");Assert.AreSame(Lines.PlanWind,game.PlanLine);
            Assert.AreEqual(1,wind.Spotlight,1e-3f);Assert.IsTrue(wind.VaneLit,"the weathervane in colour");

            for(int s=EmberdeepPlanSpirit.WindStage+1;s<=EmberdeepPlanSpirit.FanStage;s++)yield return ClearAndSelect(game,s);
            Assert.IsTrue(run.FanUnlocked,"GREAT PASTURE: the fan's level");
            EmberdeepForestSpirit.VoiceSpeed=6; // slow enough to see every card
            Debug.Log("EMBERDEEP_TUTORIAL_DUCK at GREAT PASTURE's Plan start "+EmberdeepAudioSettings.Ducking.ToString("0.000")+" (WINDY RIDGE's line still letting go)");
            var fan=new Seen();yield return Watch(game,fan,EmberdeepForestSpirit.ArriveSeconds+20);
            Debug.Log("EMBERDEEP_TUTORIAL_DUCK GREAT PASTURE "+fan);
            Assert.AreEqual(3,fan.Lines,"GREAT PASTURE: the fan's three lines ("+fan+")");Assert.AreSame(Lines.PlanFanWhy,game.PlanLine,"in order, the last one last");
            CollectionAssert.AreEqual(Lines.PlanFan.SelectMany(l=>l.Cards).Select(c=>c.Text).ToArray(),fan.Cards,"every subtitle card, in order");
            Assert.AreEqual(1,fan.Spotlight,1e-3f,"the whole board greys out");Assert.IsFalse(fan.PieceLit || fan.VaneLit,"its subject is the player's hands");
            Assert.IsTrue(fan.BellHeld,"the bell waits for the lesson");
            Assert.AreEqual(1,fan.DuckAtFirstLine,1e-3f,"WINDY RIDGE's voiced line has let the duck go ("+fan+")");
            if(!Lines.PlanFan.Any(l=>Resources.Load<AudioClip>(l.Resource)))Assert.AreEqual(1,fan.LowestDuck,1e-3f,"no voice yet: nothing ducks ("+fan+")");
            foreach(var l in Lines.PlanFan)Assert.IsTrue(EmberdeepPlanSpirit.Heard(l),l.Id);
            yield return Wait(FireRescueGame.SpotlightFadeSeconds+.4f);Assert.IsTrue(game.RimHud.BellVisible,"then the bell is back");

            // Once: the same campaign plays GREAT PASTURE again (cleared, then picked on the level select).
            yield return ClearAndSelect(game,EmberdeepPlanSpirit.FanStage);
            var again=new Seen();yield return Watch(game,again,EmberdeepForestSpirit.ArriveSeconds+1);
            Assert.AreEqual(0,again.Lines,"once per campaign");Assert.IsFalse(game.IntroPlaying);Assert.Zero(again.Spotlight);
        }

        // CONTINUE carries on the campaign in memory, and its lessons stay done.
        [UnityTest] public IEnumerator ContinueKeepsTheLessonsDone()
        {
            EmberdeepTutorialPrefs.MarkLessonsDone();
            EmberdeepSession.NewExpedition();var run=EmberdeepSession.Run;
            Assert.IsTrue(run.StartStage(true));EmberdeepTestFlow.StartPrepared(run);
            for(int i=0;i<400 && run.Phase==FirePhase.Fighting;i++){Clear(run);run.Tick(.05f,false);}
            for(int i=0;i<400 && run.AnimalsSaved<run.Animals.Length;i++)run.Tick(.05f,false);
            if(run.NeedsMagicUpgrade)Assert.IsTrue(run.BuyMagicUpgrade());
            Assert.AreEqual(FirePhase.Cleared,run.Phase,"a campaign under way");
            yield return LoadCamp();
            CampButton("Continue").Press();
            Assert.IsTrue(EmberdeepTutorialPrefs.AllLessonsDone,"CONTINUE keeps every lesson done");
            yield return EnterFireground();
            var game=Object.FindFirstObjectByType<FireRescueGame>();Assert.AreSame(run,game.Run,"the same campaign");
            yield return ClearAndSelect(game,1);
            yield return ClearAndSelect(game,EmberdeepPlanSpirit.TowerStage);
            var tower=new Seen();yield return Watch(game,tower,EmberdeepForestSpirit.ArriveSeconds+4);
            Assert.AreEqual(0,tower.Lines,"no tower lesson ("+tower+")");Assert.IsNull(game.PlanLine);Assert.Zero(tower.Spotlight);
            Assert.IsFalse(tower.Tip,"no tower tip");Assert.IsTrue(EmberdeepTutorialPrefs.AllLessonsDone);
        }

        // The first-play question: NEW GAME's reset comes with the press, before HOW TO PLAY, so the moves the camp tutorial
        // teaches stay done in the levels after it.
        [UnityTest] public IEnumerator TheFirstPlayTutorialKeepsWhatItTaught()
        {
            EmberdeepTutorialPrefs.MarkLessonsDone();EmberdeepCamp.ResetTutorialSeen();EmberdeepCamp.TutorialPromptOnDesktop=true;
            EmberdeepSession.NewExpedition();yield return LoadCamp();
            var camp=Object.FindFirstObjectByType<EmberdeepCamp>();Assert.IsTrue(camp.AsksBeforePlay);
            CampButton("New Game").Press();yield return null;
            Assert.AreEqual(EmberdeepCamp.MenuPage.TutorialPrompt,camp.ActivePage,"NEW GAME asks first");
            Assert.IsTrue(EmberdeepTutorialPrefs.AllLessonsDue,"the press brought the campaign's lessons back");
            CampButton("Prompt how to play").Press();yield return null;Assert.IsTrue(camp.TutorialActive);
            // The player puts the campfire out and tops the gem up at camp (EmberdeepCampPlay counts both hints).
            PlayerPrefs.SetInt(EmberdeepFirstHints.Key(EmberdeepFirstHints.Move.Water),EmberdeepFirstHints.Shows);
            PlayerPrefs.SetInt(EmberdeepFirstHints.Key(EmberdeepFirstHints.Move.Pump),EmberdeepFirstHints.Shows);
            CampButton("Skip tutorial").Press();yield return null;
            Assert.IsTrue(camp.Transitioning,"then the game starts");
            Assert.IsFalse(EmberdeepFirstHints.Needed(EmberdeepFirstHints.Move.Water),"taught at camp: stays done");
            Assert.IsFalse(EmberdeepFirstHints.Needed(EmberdeepFirstHints.Move.Pump),"taught at camp: stays done");
            Assert.IsTrue(EmberdeepFirstHints.Needed(EmberdeepFirstHints.Move.Bell));Assert.IsTrue(EmberdeepTowerTip.Needed);
            Assert.IsFalse(Lines.Plan.Any(EmberdeepPlanSpirit.Heard),"the Plan lessons are due");
            yield return EnterFireground();
        }
    }

    // The tutorial keys in the editor's PlayerPrefs: taken before a test and put back after it, so a test run never
    // changes what the developer's own editor has seen (EmberdeepPlayTestDefaults does it for the whole suite too).
    public static class EmberdeepTutorialPrefs
    {
        static readonly EmberdeepFirstHints.Move[] Moves=(EmberdeepFirstHints.Move[])System.Enum.GetValues(typeof(EmberdeepFirstHints.Move));
        public static IEnumerable<string> Keys
        {
            get
            {
                yield return EmberdeepCamp.TutorialPrefsKey;
                foreach(var m in Moves){yield return EmberdeepFirstHints.Key(m);yield return "Emberdeep.Hint."+m;} // v2 + the old v1 counts
                yield return EmberdeepTowerTip.Key;
                foreach(var l in Lines.Plan)yield return EmberdeepPlanSpirit.Key(l);
            }
        }
        public sealed class Snapshot
        {
            readonly Dictionary<string,int?> values=new();
            internal Snapshot(){foreach(var k in Keys)values[k]=PlayerPrefs.HasKey(k)?PlayerPrefs.GetInt(k):null;}
            public void Restore(){foreach(var kv in values){if(kv.Value.HasValue)PlayerPrefs.SetInt(kv.Key,kv.Value.Value);else PlayerPrefs.DeleteKey(kv.Key);}PlayerPrefs.Save();}
        }
        public static Snapshot Take()=>new();
        // Every per-campaign lesson done, as after a campaign that played them all.
        public static void MarkLessonsDone()
        {
            foreach(var m in Moves)PlayerPrefs.SetInt(EmberdeepFirstHints.Key(m),EmberdeepFirstHints.Shows);
            PlayerPrefs.SetInt(EmberdeepTowerTip.Key,1);
            foreach(var l in Lines.Plan)EmberdeepPlanSpirit.MarkHeard(l);
            PlayerPrefs.Save();
        }
        public static bool AllLessonsDone=>Moves.All(m=>!EmberdeepFirstHints.Needed(m)) && !EmberdeepTowerTip.Needed && Lines.Plan.All(EmberdeepPlanSpirit.Heard);
        public static bool AllLessonsDue=>Moves.All(m=>EmberdeepFirstHints.Remaining(m)==EmberdeepFirstHints.Shows) && EmberdeepTowerTip.Needed && !Lines.Plan.Any(EmberdeepPlanSpirit.Heard);
    }
}
