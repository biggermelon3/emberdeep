using UnityEngine;

namespace FireRescue
{
    // Camp tutorial voice-over (owner's script v2, 2026-11-22): the forest spirit's lines. English audio voiced by the
    // owner, subtitles en + zh-Hans (each card has a Translations.tsv row; EmberdeepSpiritVoiceTests checks).
    // Clips: Resources/EmberdeepVoice/<Id, . -> _>.wav, cut from one take and processed by .agents/local/tools/vo-clean
    // (clean.py --preset spirit, split.py): +3 semitones, smaller-creature formants, open-air tail, each line -18 LUFS.
    // - Seconds: the clip's length.
    // - SpeechEnd: where the voice really stops (the rest of the clip is the reverb tail).
    // - Cards: subtitle cards, each with when its first word starts.
    // - PauseAfter: the silence before the next line may start.
    // Timing measured against the audio (owner's headset test 2026-11-22: cards ran ahead of the voice, and chained lines had
    // no gap). Each card start is the first word's time from word alignment against the script (.agents/local/tools/vo-clean:
    // sapi_words.ps1 + card_times.py: the offline Windows recognizer constrained to the line's own words), checked against
    // speech onsets. SpeechEnd is the last speech energy within 38 dB of the line's loud speech. +.02 s for the
    // pitch shifter's latency. The first cut had guessed both from pauses alone (intro.1's cards were 1.5 and 1.7 s early,
    // ends up to .35 s early).
    public sealed class EmberdeepSpiritLine
    {
        public readonly string Id;
        public readonly float Seconds,SpeechEnd,PauseAfter;
        public readonly (float At,string Text)[] Cards;
        public EmberdeepSpiritLine(string id,float seconds,float speechEnd,float pauseAfter,params (float At,string Text)[] cards)
        {Id=id;Seconds=seconds;SpeechEnd=speechEnd;PauseAfter=pauseAfter;Cards=cards;}
        public string Resource=>"EmberdeepVoice/"+Id.Replace('.','_');
        // The line counts as said just after its last word; the tail rings on into the pause that follows.
        public float DoneAt=>Mathf.Min(Seconds,SpeechEnd+EmberdeepSpiritLines.AfterWords);
        // The card on screen at t seconds into the line (the last card stays up to the end).
        public string CardAt(float t)
        {
            string card=null;
            foreach(var c in Cards)if(t>=c.At)card=c.Text;
            return card;
        }
        public override string ToString()=>Id;

        // ---- Draft timing (finale, LoopSpec §9): lines written before they are recorded --------------------------------
        // A draft line is timed from its text at DraftWordsPerSecond (the script's "about 2.5 words a second"), cards back to
        // back with DraftCardGap between them, so its subtitles play on their own with no clip. Once the owner records it
        // (Resources/EmberdeepVoice/<id>.wav), FitTo times it on the clip instead: the clip's length, the voice ending
        // DraftTail before it (the processed clips' reverb tail, ~.73 s measured on the camp lines), the cards spread over
        // the speech by word count. Measuring the cards (vo-clean: sapi_words.ps1 + card_times.py) then replaces the draft
        // with a measured line, as for the camp lines.
        public const float DraftWordsPerSecond=2.5f,DraftCardGap=.3f,DraftTail=.7f,DraftMinCard=1.6f;
        public bool Draft {get;private set;}
        public static EmberdeepSpiritLine Drafted(string id,float pauseAfter,params string[] cards)
        {
            var timed=new (float At,string Text)[cards.Length];float t=0;
            for(int i=0;i<cards.Length;i++)
            {
                timed[i]=(t,cards[i]);
                t+=Mathf.Max(DraftMinCard,Words(cards[i])/DraftWordsPerSecond)+(i<cards.Length-1?DraftCardGap:0);
            }
            return new EmberdeepSpiritLine(id,t+DraftTail,t,pauseAfter,timed){Draft=true};
        }
        // This draft line timed on a recorded clip of clipSeconds (a measured line is returned as it is).
        public EmberdeepSpiritLine FitTo(float clipSeconds)
        {
            if(!Draft || !(clipSeconds>.1f) || float.IsInfinity(clipSeconds))return this;
            float speech=Mathf.Max(clipSeconds*.6f,clipSeconds-DraftTail);
            int total=0;foreach(var c in Cards)total+=Words(c.Text);total=Mathf.Max(1,total);
            var timed=new (float At,string Text)[Cards.Length];int before=0;
            for(int i=0;i<Cards.Length;i++){timed[i]=(speech*before/total,Cards[i].Text);before+=Words(Cards[i].Text);}
            return new EmberdeepSpiritLine(Id,clipSeconds,speech,PauseAfter,timed);
        }
        public static int Words(string text)
        {
            int n=0;bool inWord=false;
            foreach(char c in text??""){bool letter=!char.IsWhiteSpace(c);if(letter && !inWord)n++;inWord=letter;}
            return n;
        }
    }

    public static class EmberdeepSpiritLines
    {
        // Silence between the last word and the next line's first: AfterWords + PauseAfter + the next clip's .12 s lead.
        // Default PauseAfter .8 (~1.1 s heard); 1.0-1.2 after a joke or a question, so it can land.
        public const float AfterWords=.15f,Pause=.8f,PauseLong=1.15f;
        // ---- Intro: the spirit has just come out of the tent ----------------------------------------------------------
        // Re-recorded 2026-12-06 (owner's DJI take, .agents/local/vo/take-2026-12-06): card times from word/sentence alignment.
        public static readonly EmberdeepSpiritLine Intro1=new("intro.1",13.65f,12.85f,PauseLong,
            (0,"Hmm. Ah, I see. So YOU'RE the new forest guardian they sent?"),
            (6.12f,"And your name is... You know what, I don't care."),
            (9.46f,"Let's get your orientation over with, so you can leave me in peace."));
        public static readonly EmberdeepSpiritLine Intro2=new("intro.2",6.85f,6.36f,Pause,
            (0,"See that blue gem on the back of your hand?"),
            (4.66f,"That's where your water lives. You'll need it to protect the forest."));
        // ---- Campfire: palm water --------------------------------------------------------------------------------------
        public static readonly EmberdeepSpiritLine FireAim=new("fire.aim",9.5f,8.67f,1f,
            (0,"Now, see that unattended, unauthorized campfire?"),
            (4.03f,"Open your hand and aim your palm at it."),
            (6.45f,"Like in that movie... Metal Man."));
        public static readonly EmberdeepSpiritLine FirePress=new("fire.press",5.24f,4.47f,Pause,
            (0,"Then press the gem with a finger from your other hand, and keep it there."));
        public static readonly EmberdeepSpiritLine FireFirstSpray=new("fire.first_spray",6.64f,5.99f,Pause,
            (0,"What's that? Too fiddly?"),
            (2.26f,"Well, it's either that, or you soak everything you wave at."));
        public static readonly EmberdeepSpiritLine FireNag1=new("fire.nag1",7.98f,7.37f,Pause,
            (0,"You gonna... you gonna put that fire out?"),
            (2.76f,"Palm at the fire, finger on the gem."),
            (4.73f,"Or are you too good for target practice?"));
        public static readonly EmberdeepSpiritLine FireNag2=new("fire.nag2",5.03f,4.21f,Pause,
            (0,"Palm. Fire. Finger. Gem."),
            (1.64f,"I'll wait. I'm a spirit, waiting is all I do."));
        // ---- Pump ------------------------------------------------------------------------------------------------------
        public static readonly EmberdeepSpiritLine PumpJoke=new("pump.joke",7.83f,7.16f,PauseLong,
            (0,"You didn't think water was unlimited, did you?"),
            (2.72f,"Or has living around humans made you take everything for granted?"));
        public static readonly EmberdeepSpiritLine PumpHow=new("pump.how",5.71f,4.92f,Pause,
            (0,"When you run low, make a fist and pound that pump next to you."),
            (3.97f,"Go on, top it up."));
        public static readonly EmberdeepSpiritLine PumpNag=new("pump.nag",5f,4.29f,Pause,
            (0,"The pump. Next to you. Make a fist and hit it."),
            (3.34f,"It won't hit itself."));
        public static readonly EmberdeepSpiritLine PumpDone=new("pump.done",3.19f,2.49f,Pause,
            (0,"There. Full. Try not to waste it."));
        // ---- Sheep -----------------------------------------------------------------------------------------------------
        public static readonly EmberdeepSpiritLine SheepFire=new("sheep.fire",7.59f,6.77f,Pause,
            (0,"Oh, you fluffy idiot. Trying to turn yourself into roast lamb?"),
            (3.35f,"Guardian, quick! Put out the sheep, and the tree, before it spreads."));
        public static readonly EmberdeepSpiritLine SheepNag=new("sheep.nag",4.92f,4.1f,Pause,
            (0,"Still burning. The sheep. And the tree."),
            (2.52f,"Palm, gem, water. You know this."));
        public static readonly EmberdeepSpiritLine PetHow=new("pet.how",6.51f,5.7f,Pause,
            (0,"Now go on, give it a pat."),
            (1.67f,"Teach it a lesson about how close it came to becoming someone's dinner today."));
        // ---- Done ------------------------------------------------------------------------------------------------------
        public static readonly EmberdeepSpiritLine Outro=new("outro",15.86f,15.05f,.5f,
            (0,"...and send the new guardian off with words of encouragement..."),
            (3.92f,"Right. That's your orientation. I'm sure you'll do fine."),
            (7.72f,"It's not like anyone cares about nature these days."),
            (11.25f,"Am I right, ladies and gentlemen?"),
            (14.07f,"...Okay. Get out of here."));

        public static readonly EmberdeepSpiritLine[] All=
            {Intro1,Intro2,FireAim,FirePress,PumpJoke,PumpHow,PumpDone,SheepFire,PetHow,Outro};

        // ---- Plan phase (fireground; owner 2026-11-22) -------------------------------------------------------------------
        // One intro line per topic, said once when the Plan phase of the level that introduces it starts
        // (EmberdeepPlanSpirit, FireRescueGame.Spirit.cs). Text: the owner's script, reviewed (2026-11-22 20:40). Recorded
        // by phone (plan-take-1) and processed like the camp lines: spirit preset, -18 LUFS.
        // Card times come from word alignment (sapi_words.ps1, confidence .86 / .85), snapped to a speech onset up to
        // .35 s earlier, +.02 s for the pitch shifter. With no clip in Resources/EmberdeepVoice a line never plays
        // (ship-safe). Not in All: the camp's own tests walk All.
        // Owner's script and take 2026-12-06 (owner's DJI take, .agents/local/vo/take-2026-12-06): card times from word/sentence alignment.
        public static readonly EmberdeepSpiritLine PlanTower=new("plan.tower",20.29f,19.73f,Pause,
            (0,"Water towers! What do they do? Where do they come from?"),
            (4.38f,"And why 'water tower', not 'tower water'? Hmm. Anyway."),
            (9.99f,"Put one around the fire, on any open patch,"),
            (12.86f,"and it'll douse the fire nearby."),
            (15.13f,"You can set them down in the Plan phase,"),
            (17.01f,"or while you're actively handling all the fiascos."));
        public static readonly EmberdeepSpiritLine PlanWind=new("plan.wind",12.55f,11.83f,Pause,
            (0,"You know, my second girlfriend was actually a wind spirit."),
            (3.11f,"That vile and cruel creature."),
            (5.53f,"Anyway. Be careful of them. They help the fire spread."),
            (8.89f,"Watch the weathervane: the fire runs the way it points."));
        // The Rain Fan lesson (GREAT PASTURE, LEVELS 2026-12-03): three lines in a row at its Plan start. Text: draft script v3
        // section A (.agents/local/vo/script-v3.md), for the owner to rewrite and record; draft timing until then
        // (Drafted). Like the lines above, a line with no clip never plays.
        // Owner's script (2026-12-06, TODO page 1.3-1.5); "[chuckles]" is a direction, not a subtitle.
        // Recorded 2026-12-06 (owner's take, .agents/local/vo/take-2026-12-06): card times from word alignment.
        public static readonly EmberdeepSpiritLine PlanFanIntro=new("plan.fan.intro",8.45f,7.74f,PauseLong,
            (0,"...Second form: Rain Fan..."),
            (2.51f,"Oh, I didn't realize there were actually a few more pages"),
            (5.72f,"on how to use your gem here."));
        public static readonly EmberdeepSpiritLine PlanFanHow=new("plan.fan.how",7.75f,7.22f,Pause,
            (0,"So, let's see here..."),
            (1.47f,"Open both of your palms and push them towards the fire."),
            (5.21f,"And close your hands to stop."));
        public static readonly EmberdeepSpiritLine PlanFanWhy=new("plan.fan.why",6.35f,5.66f,Pause,
            (0,"Ah, seems to be a pretty neat trick"),
            (2.32f,"to use on big patches of grass or lots of animals."));
        public static readonly EmberdeepSpiritLine[] PlanFan={PlanFanIntro,PlanFanHow,PlanFanWhy};
        public static readonly EmberdeepSpiritLine[] Plan={PlanTower,PlanWind,PlanFanIntro,PlanFanHow,PlanFanWhy};

        // ---- Finale: camp at night after the last level (LoopSpec §9, EmberdeepFinaleFlow) ------------------------------
        // Text: draft script v3 section B (.agents/local/vo/script-v3.md), for the owner to rewrite and record. Draft timing:
        // they play as subtitles with no clip, and a recorded clip takes over the timing (FitTo). Not in All (the camp
        // tutorial's tests walk All and want clips).
        public static readonly EmberdeepSpiritLine EndArrive=EmberdeepSpiritLine.Drafted("end.arrive",PauseLong,
            "Well, well, well. Look at that. The forest is still here.",
            "I had a whole speech ready for when it wasn't.");
        public static readonly EmberdeepSpiritLine EndSheep=EmberdeepSpiritLine.Drafted("end.sheep",Pause,
            "Even the sheep made it. All of them.",
            "Against every instinct they have.");
        public static readonly EmberdeepSpiritLine EndPraise=EmberdeepSpiritLine.Drafted("end.praise",Pause,
            "And, um, I guess that's not bad for your first day here.",
            "Actually, you did pretty well, guardian.");
        public static readonly EmberdeepSpiritLine EndWarn=EmberdeepSpiritLine.Drafted("end.warn",PauseLong,
            "Now go and rest. The fire will be back.",
            "It always comes back.",
            "But so, apparently, do you.");
        public static readonly EmberdeepSpiritLine EndCredits=EmberdeepSpiritLine.Drafted("end.credits",.6f,
            "And now, the part where we pretend everyone reads the names.",
            "Roll it.");
        public static readonly EmberdeepSpiritLine[] Finale={EndArrive,EndPraise,EndCredits};
        // Owner's script cut (2026-12-06, the TODO page's VO rows): defined so they can come back, never played. Their camp
        // clips stay in Resources/EmberdeepVoice for now.
        public static readonly EmberdeepSpiritLine[] Cut={FireFirstSpray,FireNag1,FireNag2,PumpNag,SheepNag,EndSheep,EndWarn};
    }
}
