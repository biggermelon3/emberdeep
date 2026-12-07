using System.Linq;
using NUnit.Framework;
using UnityEngine;
using Lines=FireRescue.EmberdeepSpiritLines;

namespace FireRescue.Tests
{
    // Plan-phase voice-over (2026-11-22): one line per topic level, once per campaign (2026-12-05, T1; was once per
    // install); a recorded line only with its clip, a drafted one (the fan lesson) as subtitles until recorded (T2).
    // NEW GAME, SHOW HINTS and How to play (EmberdeepFirstHints.Reset) bring them back.
    public sealed class EmberdeepPlanSpiritTests
    {
        int?[] saved;int[] hints;int? tip,firstPlay;
        static readonly EmberdeepFirstHints.Move[] Moves=(EmberdeepFirstHints.Move[])System.Enum.GetValues(typeof(EmberdeepFirstHints.Move));
        static int? Get(string key)=>PlayerPrefs.HasKey(key)?PlayerPrefs.GetInt(key):null;
        static void Put(string key,int? value){if(value.HasValue)PlayerPrefs.SetInt(key,value.Value);else PlayerPrefs.DeleteKey(key);}
        [SetUp] public void Save()
        {
            saved=Lines.Plan.Select(l=>Get(EmberdeepPlanSpirit.Key(l))).ToArray();
            hints=Moves.Select(m=>PlayerPrefs.GetInt(EmberdeepFirstHints.Key(m),-1)).ToArray();
            tip=Get(EmberdeepTowerTip.Key);firstPlay=Get(EmberdeepCamp.TutorialPrefsKey);
            EmberdeepPlanSpirit.ResetAll();
        }
        [TearDown] public void Restore()
        {
            for(int i=0;i<Lines.Plan.Length;i++)Put(EmberdeepPlanSpirit.Key(Lines.Plan[i]),saved[i]);
            for(int i=0;i<Moves.Length;i++)if(hints[i]<0)PlayerPrefs.DeleteKey(EmberdeepFirstHints.Key(Moves[i]));else PlayerPrefs.SetInt(EmberdeepFirstHints.Key(Moves[i]),hints[i]);
            Put(EmberdeepTowerTip.Key,tip);Put(EmberdeepCamp.TutorialPrefsKey,firstPlay);
            PlayerPrefs.Save();
        }
        // LEVELDATA (2026-12-05): the topic is the level's Lesson, not its slot. The stage constants are the shipped order's
        // slots (for tests), and a reordered campaign takes its lines along.
        [Test] public void TheTopicFollowsTheLevelsLessonWhereverTheOrderPutsIt()
        {
            Assert.AreEqual(EmberdeepLevels.FirstWith(EmberdeepLesson.Tower),EmberdeepPlanSpirit.TowerStage);
            Assert.AreEqual(EmberdeepLevels.FirstWith(EmberdeepLesson.Wind),EmberdeepPlanSpirit.WindStage);
            Assert.AreEqual(EmberdeepLevels.FirstWith(EmberdeepLesson.Fan),EmberdeepPlanSpirit.FanStage);
            Assert.AreEqual(EmberdeepLesson.Tower,EmberdeepPlanSpirit.LessonOf(Lines.PlanTower));Assert.AreEqual(EmberdeepLesson.Fan,EmberdeepPlanSpirit.LessonOf(Lines.PlanFanHow));
            var reversed=ScriptableObject.CreateInstance<EmberdeepLevelOrder>();
            try
            {
                reversed.Levels=Enumerable.Reverse(EmberdeepLevelOrder.Default.Levels).ToList();EmberdeepLevels.OrderOverride=reversed;
                int last=EmberdeepLevels.Count-1;
                Assert.AreSame(Lines.PlanTower,EmberdeepPlanSpirit.LineFor(last-EmberdeepPlanSpirit.TowerStage),"TOWER HILL's line moved with it");
                Assert.AreSame(Lines.PlanWind,EmberdeepPlanSpirit.LineFor(last-EmberdeepPlanSpirit.WindStage));
                Assert.IsNull(EmberdeepPlanSpirit.LineFor(EmberdeepPlanSpirit.TowerStage),"its old slot says nothing");
                Assert.AreEqual(last-EmberdeepPlanSpirit.TowerStage,EmberdeepPlanSpirit.TopicOf(Lines.PlanTower));
                var run=new FireRun(true);Assert.False(run.IsPalmLesson,"slot 0 is EMBERDEEP now");
                typeof(FireRun).GetProperty("Stage").SetValue(run,last);Assert.True(run.IsPalmLesson,"the palm lesson is CLOVER MEADOW, wherever it is");
            }
            finally{EmberdeepLevels.OrderOverride=null;Object.DestroyImmediate(reversed);}
        }
        [Test] public void TowerHillAndWindyRidgeEachHaveTheirLine()
        {
            Assert.AreEqual("TOWER HILL",FireRun.LevelNames[EmberdeepPlanSpirit.TowerStage]);
            Assert.AreEqual("WINDY RIDGE",FireRun.LevelNames[EmberdeepPlanSpirit.WindStage]);
            Assert.AreSame(Lines.PlanTower,EmberdeepPlanSpirit.LineFor(EmberdeepPlanSpirit.TowerStage));
            Assert.AreSame(Lines.PlanWind,EmberdeepPlanSpirit.LineFor(EmberdeepPlanSpirit.WindStage));
            for(int other=0;other<EmberdeepLevels.Count;other++)
                if(other!=EmberdeepPlanSpirit.TowerStage && other!=EmberdeepPlanSpirit.WindStage && other!=EmberdeepPlanSpirit.FanStage)
                    Assert.IsNull(EmberdeepPlanSpirit.LineFor(other),"stage "+other);
            foreach(var l in Lines.Plan)Assert.IsFalse(Lines.All.Contains(l),l.Id+" stays out of the camp's list");
        }
        [Test] public void ALineIsSaidOnceAndOnlyWithItsClip()
        {
            System.Func<EmberdeepSpiritLine,bool> recorded=_=>true,missing=_=>false;
            Assert.IsNull(EmberdeepPlanSpirit.Due(EmberdeepPlanSpirit.TowerStage,missing),"a recorded topic with no clip: no line (ship-safe)");
            Assert.IsNull(EmberdeepPlanSpirit.Due(EmberdeepPlanSpirit.WindStage,missing),"a recorded topic with no clip: no line (ship-safe)");
            Assert.AreSame(Lines.PlanTower,EmberdeepPlanSpirit.Due(EmberdeepPlanSpirit.TowerStage,recorded));
            EmberdeepPlanSpirit.MarkHeard(Lines.PlanTower);
            Assert.IsNull(EmberdeepPlanSpirit.Due(EmberdeepPlanSpirit.TowerStage,recorded),"once per campaign");
            Assert.AreSame(Lines.PlanWind,EmberdeepPlanSpirit.Due(EmberdeepPlanSpirit.WindStage,recorded),"each topic on its own");
            Assert.IsNull(EmberdeepPlanSpirit.Due(1,recorded));
        }
        [Test] public void TheLevelSelectAndUpgradesHoldTheSpiritBack()
        {
            // The board behind the level select (results NEXT, browsing) and the upgrades is already in Plan.
            Assert.IsTrue(EmberdeepPlanSpirit.BoardInView(true,false,false),"Plan, nothing over the board");
            Assert.IsFalse(EmberdeepPlanSpirit.BoardInView(true,true,false),"level select open");
            Assert.IsFalse(EmberdeepPlanSpirit.BoardInView(true,false,true),"upgrades open");
            Assert.IsFalse(EmberdeepPlanSpirit.BoardInView(false,false,false),"not in Plan");
        }
        [Test] public void ALineCutByAScreenComesBackButNotOneCutByTheBell()
        {
            System.Func<EmberdeepSpiritLine,bool> recorded=_=>true;
            EmberdeepPlanSpirit.MarkHeard(Lines.PlanTower); // as the line starts
            Assert.IsTrue(EmberdeepPlanSpirit.CutByScreen(true,true,false),"level select mid-line");
            Assert.IsTrue(EmberdeepPlanSpirit.CutByScreen(true,false,true),"upgrades mid-line");
            Assert.IsFalse(EmberdeepPlanSpirit.CutByScreen(false,true,false),"the line had ended: heard");
            Assert.IsFalse(EmberdeepPlanSpirit.CutByScreen(true,false,false),"the bell or leaving the level: heard");
            EmberdeepPlanSpirit.Forget(Lines.PlanTower);
            Assert.AreSame(Lines.PlanTower,EmberdeepPlanSpirit.Due(EmberdeepPlanSpirit.TowerStage,recorded),"due again after a cut");
        }
        [Test] public void ShowHintsBringsThePlanLinesBack()
        {
            EmberdeepPlanSpirit.Hook();EmberdeepPlanSpirit.Hook(); // idempotent
            foreach(var l in Lines.Plan)EmberdeepPlanSpirit.MarkHeard(l);
            EmberdeepFirstHints.ResetAll();
            foreach(var l in Lines.Plan)Assert.IsFalse(EmberdeepPlanSpirit.Heard(l),l.Id);
        }
        // The Rain Fan lesson (LEVELS 2026-12-03): GREAT PASTURE, the first level with the fan, says three lines in a row.
        // Drafted, they play as subtitles until the owner records them (T2, 2026-12-05; was: never without clips).
        [Test] public void GreatPastureSaysTheFanLessonsThreeLinesInOrder()
        {
            Assert.AreEqual("GREAT PASTURE",FireRun.LevelNames[EmberdeepPlanSpirit.FanStage]);
            Assert.True(EmberdeepLevels.For(EmberdeepPlanSpirit.FanStage).Fan);Assert.False(EmberdeepLevels.For(EmberdeepPlanSpirit.FanStage-1).Fan,"the first fan level");
            var lines=EmberdeepPlanSpirit.LinesFor(EmberdeepPlanSpirit.FanStage);
            CollectionAssert.AreEqual(new[]{Lines.PlanFanIntro,Lines.PlanFanHow,Lines.PlanFanWhy},lines);
            foreach(var l in lines){Assert.Contains(l,Lines.Plan,"SHOW HINTS resets it");Assert.AreEqual(EmberdeepPlanSpirit.FanStage,EmberdeepPlanSpirit.TopicOf(l));Assert.IsFalse(l.Draft,l.Id+": recorded by the owner (2026-12-06)");}
            Assert.AreEqual(EmberdeepPlanSpirit.TowerStage,EmberdeepPlanSpirit.TopicOf(Lines.PlanTower));Assert.AreEqual(-1,EmberdeepPlanSpirit.TopicOf(Lines.Intro1));
            System.Func<EmberdeepSpiritLine,bool> recorded=_=>true,missing=_=>false;
            // Each line counts as heard as it starts, so asking again walks the topic in order. Recorded since 2026-12-06:
            // like the tower and wind lines, a line needs its clip (none without them).
            EmberdeepPlanSpirit.ResetAll();Assert.IsNull(EmberdeepPlanSpirit.Due(EmberdeepPlanSpirit.FanStage,missing),"no clips: nothing said");
            foreach(var clips in new[]{recorded})
            {
                EmberdeepPlanSpirit.ResetAll();
                foreach(var l in lines){Assert.AreSame(l,EmberdeepPlanSpirit.Due(EmberdeepPlanSpirit.FanStage,clips));Assert.IsTrue(EmberdeepPlanSpirit.CanSay(l,clips));EmberdeepPlanSpirit.MarkHeard(l);}
                Assert.IsNull(EmberdeepPlanSpirit.Due(EmberdeepPlanSpirit.FanStage,clips),"once per campaign");
            }
            // A line cut by a screen comes back on its own; a line whose clip is missing is skipped.
            EmberdeepPlanSpirit.Forget(Lines.PlanFanHow);
            Assert.AreSame(Lines.PlanFanHow,EmberdeepPlanSpirit.Due(EmberdeepPlanSpirit.FanStage,recorded));
            EmberdeepPlanSpirit.ResetAll();
            Assert.AreSame(Lines.PlanFanHow,EmberdeepPlanSpirit.Due(EmberdeepPlanSpirit.FanStage,l=>l!=Lines.PlanFanIntro),"intro's clip missing: skipped");
        }
        [Test] public void ThePlanLinesAreRecordedOrDrafted()
        {
            // Ship-safe: with the real Resources/EmberdeepVoice, a recorded topic's line is due exactly when its clip exists;
            // the fan's drafted lines are always due (subtitles until recorded).
            System.Func<EmberdeepSpiritLine,bool> real=x=>Resources.Load<AudioClip>(x.Resource);
            Assert.IsFalse(Lines.PlanTower.Draft);Assert.IsFalse(Lines.PlanWind.Draft);
            Assert.AreEqual(real(Lines.PlanTower),EmberdeepPlanSpirit.Due(EmberdeepPlanSpirit.TowerStage,real)!=null,"plan.tower");
            Assert.AreEqual(real(Lines.PlanWind),EmberdeepPlanSpirit.Due(EmberdeepPlanSpirit.WindStage,real)!=null,"plan.wind");
            Assert.AreSame(Lines.PlanFanIntro,EmberdeepPlanSpirit.Due(EmberdeepPlanSpirit.FanStage,real),"plan.fan.*");
        }
        // T1 (owner's playtest 2026-12-05): tutorials are once per campaign. NEW GAME brings every lesson a campaign teaches
        // back (the Plan lines, the tower tip, the ghost-hand hints); the first-play HOW TO PLAY question stays once per
        // install.
        [Test] public void ANewCampaignBringsEveryLessonBackButNotTheFirstPlayQuestion()
        {
            EmberdeepPlanSpirit.Hook();
            foreach(var l in Lines.Plan)EmberdeepPlanSpirit.MarkHeard(l);
            foreach(var m in Moves)PlayerPrefs.SetInt(EmberdeepFirstHints.Key(m),EmberdeepFirstHints.Shows);
            EmberdeepTowerTip.MarkDone();PlayerPrefs.SetInt(EmberdeepCamp.TutorialPrefsKey,1);
            Assert.IsFalse(EmberdeepTowerTip.Needed);Assert.IsFalse(Moves.Any(EmberdeepFirstHints.Needed));
            EmberdeepFirstHints.NewCampaign();
            foreach(var l in Lines.Plan)Assert.IsFalse(EmberdeepPlanSpirit.Heard(l),l.Id+" due again");
            foreach(var m in Moves)Assert.AreEqual(EmberdeepFirstHints.Shows,EmberdeepFirstHints.Remaining(m),m+" hint due again");
            Assert.IsTrue(EmberdeepTowerTip.Needed,"the tower tip is due again");
            Assert.IsTrue(EmberdeepCamp.TutorialSeen,"the HOW TO PLAY question stays answered (once per install)");
        }
        // T2: a drafted line with no recording plays as subtitles only, on its drafted timing (2.5 words a second, a card at
        // least 1.6 s): no voice, nothing ducks; the orb still pulses. A recorded line ducks as before.
        [Test] public void AFanLineWithNoRecordingIsSubtitlesOnlyAndNothingDucks()
        {
            // Every plan and finale line has a clip since the owner's take (2026-12-06): a drafted line that has none.
            var line=EmberdeepSpiritLine.Drafted("plan.unrecorded",1,"So, a new trick.","Push both open palms toward the fire.","Close your hands to stop.");
            Assert.IsTrue(line.Draft);Assert.IsFalse(Resources.Load<AudioClip>(line.Resource),"no clip for this one");
            for(int i=0;i<line.Cards.Length;i++)
            {
                float shown=(i+1<line.Cards.Length?line.Cards[i+1].At:line.SpeechEnd)-line.Cards[i].At;
                Assert.GreaterOrEqual(shown+1e-4f,Mathf.Max(EmberdeepSpiritLine.DraftMinCard,EmberdeepSpiritLine.Words(line.Cards[i].Text)/EmberdeepSpiritLine.DraftWordsPerSecond),line.Cards[i].Text+": reading time");
            }
            var go=new GameObject("Spirit test");float speed=EmberdeepForestSpirit.VoiceSpeed;
            try
            {
                EmberdeepForestSpirit.VoiceSpeed=2;var spirit=go.AddComponent<EmberdeepForestSpirit>();EmberdeepAudioSettings.SetDuck(1);
                spirit.Say(line);Assert.IsTrue(spirit.Speaking);Assert.IsFalse(spirit.Voiced,"no recording: subtitles only");
                var cards=new System.Collections.Generic.List<string>();float level=0;
                for(float t=0;t<line.DoneAt/2+.2f;t+=.01f)
                {
                    spirit.Tick(.01f,false,true,null,Vector3.zero,Vector3.up,Vector3.up);
                    if(spirit.Card!=null && (cards.Count==0 || cards[cards.Count-1]!=spirit.Card))cards.Add(spirit.Card);
                    Assert.AreEqual(1f,EmberdeepAudioSettings.Ducking,1e-4f,"nothing ducks under a silent line");level=Mathf.Max(level,spirit.Level);
                }
                CollectionAssert.AreEqual(line.Cards.Select(c=>c.Text).ToArray(),cards,"every card, in order");
                Assert.IsFalse(spirit.Speaking,"the line ends on its drafted timing");Assert.Greater(level,.1f,"the orb pulses with the cards");
                spirit.Say(Lines.Intro1);Assert.IsTrue(spirit.Voiced,"a recorded line");
                for(int i=0;i<30;i++)spirit.Tick(.01f,false,true,null,Vector3.zero,Vector3.up,Vector3.up);
                Assert.Less(EmberdeepAudioSettings.Ducking,1f,"ducks the rest while it speaks");
            }
            finally{EmberdeepForestSpirit.VoiceSpeed=speed;Object.DestroyImmediate(go);EmberdeepAudioSettings.SetDuck(1);}
        }
    }
}
