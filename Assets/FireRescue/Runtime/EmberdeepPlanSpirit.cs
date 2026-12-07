using UnityEngine;

namespace FireRescue
{
    // Plan-phase voice-over (owner, 2026-11-22). The camp's forest spirit introduces towers in TOWER HILL and wind in
    // WINDY RIDGE: one line each, once per campaign, as that level's Plan phase starts. Since LEVELDATA (2026-12-05) the
    // topic is the level's Lesson (Tower, Wind, Fan), not its slot. Plan time is frozen until the bell,
    // so the line always finishes. The Rain Fan (GREAT PASTURE, 2026-12-03) has three lines, said in a row.
    // - Once per campaign (owner's playtest 2026-12-05, T1; was once per install): NEW GAME
    //   (EmberdeepFirstHints.NewCampaign), SHOW HINTS and How to play (EmberdeepFirstHints.Reset) bring the lines back;
    //   CONTINUE keeps them heard.
    // - A recorded line (tower, wind) whose clip is missing never plays: FireRescueGame.Spirit.cs then never creates the
    //   spirit (ship-safe).
    // - A drafted line (the fan lesson, EmberdeepSpiritLine.Drafted) plays as subtitles with no voice until the owner
    //   records it (T2, 2026-12-05; was: never), timed on its text (its drafted timing); its clip, once imported, voices
    //   and times it (EmberdeepSpiritLine.FitTo).
    public static class EmberdeepPlanSpirit
    {
        // The topics are the level's Lesson (LEVELDATA 2026-12-05): Tower, Wind, Fan, wherever the order puts that level.
        // These are the slots of TOWER HILL, WINDY RIDGE and GREAT PASTURE in the shipped order, for tests (attributes need
        // constants); EmberdeepPlanSpiritTests checks them against EmberdeepLevels.FirstWith.
        public const int TowerStage=2,WindStage=3,FanStage=6;
        // Automated tests only: the Plan intro (its line, the grey-out, the bell lock) is off in the PlayMode suite outside
        // the Plan-spirit tests (EmberdeepPlayTestDefaults), so tests about other things see TOWER HILL / WINDY RIDGE as
        // plain levels whatever the editor's saved hint keys are. Always true in the game.
        public static bool Enabled=true;
        public const string KeyPrefix="Emberdeep.Spirit.v1.";
        public static string Key(EmberdeepSpiritLine line)=>KeyPrefix+line.Id;
        public static bool Heard(EmberdeepSpiritLine line)=>PlayerPrefs.GetInt(Key(line),0)==1;
        public static void MarkHeard(EmberdeepSpiritLine line){PlayerPrefs.SetInt(Key(line),1);PlayerPrefs.Save();}
        public static void Forget(EmberdeepSpiritLine line){PlayerPrefs.DeleteKey(Key(line));PlayerPrefs.Save();}
        // The Plan as the player sees it: the board in Plan with no screen over it. The level select lays the next or browsed
        // level out in Plan behind its carousel (results NEXT starts that Plan, then opens the select), and the upgrades can
        // stand over a Plan board too, so Preparing alone also holds there (owner, PICO build 2026-11-22: the lines started
        // on the level select).
        public static bool BoardInView(bool planning,bool levelSelectOpen,bool upgradesOpen)=>planning && !levelSelectOpen && !upgradesOpen;
        // The Plan view ended mid-line. A screen put over the board cut it, so it was not heard and comes back with the
        // next Plan. The bell, or leaving the level, keep it heard (once per campaign).
        public static bool CutByScreen(bool speaking,bool levelSelectOpen,bool upgradesOpen)=>speaking && (levelSelectOpen || upgradesOpen);
        public static void ResetAll(){foreach(var l in EmberdeepSpiritLines.Plan)PlayerPrefs.DeleteKey(Key(l));PlayerPrefs.Save();}
        // Subscribed at startup in every scene (the camp's NEW GAME and SHOW HINTS must clear them too). Idempotent.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void Hook(){EmberdeepFirstHints.Reset-=ResetAll;EmberdeepFirstHints.Reset+=ResetAll;}
        static readonly EmberdeepSpiritLine[] TowerTopic={EmberdeepSpiritLines.PlanTower},WindTopic={EmberdeepSpiritLines.PlanWind};
        static readonly EmberdeepLesson[] Topics={EmberdeepLesson.Tower,EmberdeepLesson.Wind,EmberdeepLesson.Fan};
        // A topic's lines in the order they are said (null: the lesson has no Plan lines).
        public static EmberdeepSpiritLine[] LinesFor(EmberdeepLesson lesson)=>lesson==EmberdeepLesson.Tower?TowerTopic:lesson==EmberdeepLesson.Wind?WindTopic:
            lesson==EmberdeepLesson.Fan?EmberdeepSpiritLines.PlanFan:null;
        // The lines of the campaign's level at a stage (its Lesson).
        public static EmberdeepSpiritLine[] LinesFor(int stage)=>LinesFor(EmberdeepLevels.LessonAt(stage));
        // The topic's first line.
        public static EmberdeepSpiritLine LineFor(EmberdeepLesson lesson){var lines=LinesFor(lesson);return lines!=null && lines.Length>0?lines[0]:null;}
        public static EmberdeepSpiritLine LineFor(int stage)=>LineFor(EmberdeepLevels.LessonAt(stage));
        // The next line to say at a level's Plan, or null: its topic's first line not heard yet that can be said. A line
        // counts as heard as it starts (MarkHeard), so asking again after each one walks the topic in order.
        public static EmberdeepSpiritLine Due(EmberdeepLesson lesson,System.Func<EmberdeepSpiritLine,bool> hasClip)
        {
            var lines=LinesFor(lesson);if(lines==null || hasClip==null)return null;
            foreach(var line in lines)if(!Heard(line) && CanSay(line,hasClip))return line;
            return null;
        }
        public static EmberdeepSpiritLine Due(int stage,System.Func<EmberdeepSpiritLine,bool> hasClip)=>Due(EmberdeepLevels.LessonAt(stage),hasClip);
        // A recorded line needs its clip; a drafted one plays as subtitles until it has one (T2).
        public static bool CanSay(EmberdeepSpiritLine line,System.Func<EmberdeepSpiritLine,bool> hasClip)=>line!=null && (line.Draft || hasClip(line));
        // The topic a line belongs to (the spotlight's subject: the tower or the vane), or None. Every frame of a Plan intro
        // (FireRescueGame.ApplySpotlight), so no allocation.
        public static EmberdeepLesson LessonOf(EmberdeepSpiritLine line)
        {
            if(line==null)return EmberdeepLesson.None;
            foreach(var lesson in Topics)foreach(var l in LinesFor(lesson))if(l.Id==line.Id)return lesson;
            return EmberdeepLesson.None;
        }
        // The campaign slot of the first level that says a line, or -1.
        public static int TopicOf(EmberdeepSpiritLine line){var lesson=LessonOf(line);return lesson==EmberdeepLesson.None?-1:EmberdeepLevels.FirstWith(lesson);}
    }
}
