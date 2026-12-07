using System.Collections.Generic;
using UnityEngine;

namespace FireRescue
{
    // Plan-phase voice-over in the fireground (owner, 2026-11-22). The camp's forest spirit (EmberdeepForestSpirit: orb,
    // voice, subtitles, ducking) appears when the Plan phase of TOWER HILL, WINDY RIDGE or GREAT PASTURE (the Rain Fan,
    // three lines in a row, 2026-12-03) starts, says that topic's lines once per campaign (EmberdeepPlanSpirit), and goes
    // when the Plan ends (the bell, or leaving the level).
    // - "Starts" means the player sees the Plan: never under the level select or the upgrades (the board behind them is
    //   already in Plan). It waits for them to close; if one opens mid-line, the spirit goes and the line is not heard.
    // Ship-safe:
    // - PlanVoice turns the whole path off.
    // - A recorded line (tower, wind) without its clip never plays; with no line due, no spirit is created and nothing else
    //   in the fireground changes.
    // - The fan's drafted lines play as subtitles until the owner records them (owner's playtest 2026-12-05, T2): the
    //   spirit, the spotlight and the bell lock as for a voiced line, timed on the text, with no voice and no duck
    //   (EmberdeepForestSpirit.Voiced).
    // Placement, level frame (Arena), like the hints:
    // - it comes up from the board's back corner on the water-hand side, and hovers over the back edge on that side,
    //   PlanSpiritBelowEye under the eye;
    // - its subtitle hangs 11 cm under it (EmberdeepForestSpirit.SubtitleBelow);
    // - this keeps it clear of the bell (field centre), the tray (one centred row on the front lip) and the weathervane
    //   (x 0, behind);
    // - board session check (2026-11-22, default Tilted seat): the PLAN banner card sits over the tray, 32-41° down,
    //   x ~0. This band is ~24° down, -34..-6° across, so they are >= 6° apart (EmberdeepPlanBanner.cs).
    public sealed partial class FireRescueGame
    {
        public const bool PlanVoice=true;
        public const float PlanSpiritBelowEye=.25f,PlanSpiritSide=.85f,PlanSpiritBack=.6f; // m, fraction of the half width, arena units
        public EmberdeepForestSpirit PlanSpirit {get;private set;}
        // The line this Plan phase is saying or said (null: none due).
        public EmberdeepSpiritLine PlanLine {get;private set;}
        EmberdeepSpiritLine planSay;
        bool planWasOn;
        // Owner 2026-11-28: while the intro line plays, everything but its subject greys out. The board's ash veil
        // (EmberdeepOutcomeView.Dim, over the Plan's chalk grade) dims the board, the sheep, the pump and the other pieces;
        // the subject draws over it in colour: the tray's tower for TOWER HILL (EmberdeepPieceView.SetSpotlight), the
        // weathervane for WINDY RIDGE (EmberdeepWeathervane.SetSpotlight, out of the chalk grade too). The spirit's subtitle
        // band rises over the veil (EmberdeepForestSpirit.SetOverVeil). The rim strip and the bell stand down
        // (EmberdeepRimHud.StandDown): the bell can't start the fire mid-line (StrikeBell). The pause token stays. The trees'
        // fire readout stands down; the PLAN card and the tower tip wait for the line's end (the card sits over the tray).
        // On from the spirit's arrival with a due line to the line's end, eased over SpotlightFadeSeconds. The Rain Fan's
        // subject is the player's own hands, so its lines grey the whole board (no piece or vane in colour).
        public const float SpotlightFadeSeconds=.4f,SpotlightDim=.18f;
        public bool IntroPlaying {get;private set;}
        public float Spotlight {get;private set;}
        static readonly Dictionary<string,bool> planClips=new();
        // Fresh each play session (a recording imported mid-session is picked up even with domain reload off).
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] static void ForgetPlanClips()=>planClips.Clear();
        static bool PlanClip(EmberdeepSpiritLine line)
        {
            if(!planClips.TryGetValue(line.Id,out var has)){has=Resources.Load<AudioClip>(line.Resource);planClips[line.Id]=has;}
            return has;
        }
        // A drafted line (the fan lesson, until measured) is timed on its recorded clip (EmberdeepSpiritLine.FitTo); with no
        // clip it keeps its drafted timing and plays as subtitles only.
        static EmberdeepSpiritLine Timed(EmberdeepSpiritLine line)
        {
            if(line==null || !line.Draft)return line;
            var clip=Resources.Load<AudioClip>(line.Resource);
            return clip?line.FitTo(clip.length):line;
        }
        static bool Same(EmberdeepSpiritLine a,EmberdeepSpiritLine b)=>a!=null && b!=null && a.Id==b.Id;

        // The Plan spirit's topic: the level being planned's Lesson (LEVELDATA 2026-12-05; the gym's override level too).
        EmberdeepLesson PlanLesson=>Run.StageLevel!=null?Run.StageLevel.Lesson:EmberdeepLesson.None;
        void RefreshSpirit()
        {
            float dt=Mathf.Min(Time.unscaledDeltaTime,.1f);
            // Not under the level select or the upgrades: both stand over a board that is already in Plan.
            bool plan=PlanVoice && EmberdeepPlanSpirit.Enabled && RimUi && EmberdeepPlanSpirit.BoardInView(Run.Phase==FirePhase.Preparing && PlanFrozen,LevelSelectOpen,ShopOpen);
            if(plan && !planWasOn)
            {
                // The Plan phase just started: the topic's line if it is due and recorded.
                PlanLine=planSay=EmberdeepPlanSpirit.Due(PlanLesson,PlanClip);
                if(planSay!=null)
                {
                    if(!PlanSpirit){PlanSpirit=new GameObject("Plan forest spirit").AddComponent<EmberdeepForestSpirit>();PlanSpirit.transform.SetParent(transform,false);}
                    PlanSpirit.Silence();PlanSpirit.Appear();
                }
            }
            else if(!plan && planWasOn)
            {
                // A line not yet started was never marked; one cut mid-speech by a screen is unmarked again.
                if(PlanSpirit && PlanLine!=null && EmberdeepPlanSpirit.CutByScreen(Same(PlanSpirit.Line,PlanLine),LevelSelectOpen,ShopOpen))
                    EmberdeepPlanSpirit.Forget(PlanLine);
                planSay=null;
                if(PlanSpirit){PlanSpirit.Silence();PlanSpirit.Leave();}
            }
            planWasOn=plan;
            IntroPlaying=plan && PlanLine!=null && (planSay!=null || (PlanSpirit && Same(PlanSpirit.Line,PlanLine)));
            Spotlight=Mathf.MoveTowards(Spotlight,IntroPlaying?1:0,dt/SpotlightFadeSeconds);
            ApplySpotlight();
            if(!PlanSpirit)return;
            // One line at a time, once the orb has settled and the last line's pause is over; each counts as heard as it
            // starts, and the topic's next due line (the fan lesson has three) queues behind it.
            if(planSay!=null && PlanSpirit.Phase==EmberdeepForestSpirit.State.Hovering && !PlanSpirit.Busy)
            {
                PlanSpirit.Say(Timed(planSay));EmberdeepPlanSpirit.MarkHeard(planSay);PlanLine=planSay;
                planSay=EmberdeepPlanSpirit.Due(PlanLesson,PlanClip);
            }
            var cam=Player?Player.ViewCamera:null;
            bool world=cam && Arena && Arena.gameObject.activeInHierarchy && focused && !paused && !acquiringPose && !returningToCamp && !QuitConfirmationOpen;
            bool live=world && !PauseOpen;
            if(!world || !PlanSpiritPoints(cam,out var home,out var hover)){PlanSpirit.Tick(dt,false,live,cam,default,default,Vector3.up);return;}
            PlanSpirit.Tick(dt,true,live,cam,home,hover,Vector3.up);
        }
        void ApplySpotlight()
        {
            var topic=EmberdeepPlanSpirit.LessonOf(PlanLine);
            bool tower=topic==EmberdeepLesson.Tower,wind=topic==EmberdeepLesson.Wind;
            if(Weathervane)Weathervane.SetSpotlight(wind?Spotlight:0);
            if(pieceView)pieceView.SetSpotlight(tower && Spotlight>0);
            if(RimHud)RimHud.StandDown=IntroPlaying;
            // The trees' flame pins, heat bars and forecast rings stand down too (bright UI over the grey); the PLAN card
            // and the tower tip wait for the line's end (FireRescueGame.Pieces.cs). The towers' pins and the carried tower's
            // warning stay (headset check 2026-12-06: a tower carried into the fire during the tower line gave no warning).
            if(TreeReadout)TreeReadout.TowersOnly=Spotlight>0;
            if(PlanSpirit)PlanSpirit.SetOverVeil(Spotlight>0);
        }
        // Home: the board's back corner on the water-hand side, at board level. Hover: over the back edge on that side,
        // PlanSpiritBelowEye under the eye.
        bool PlanSpiritPoints(Camera cam,out Vector3 home,out Vector3 hover)
        {
            home=hover=default;
            if(Run.Trees==null || Run.Trees.Length==0)return false;
            float minX=float.MaxValue,maxX=float.MinValue,maxZ=float.MinValue;
            foreach(var t in Run.Trees){minX=Mathf.Min(minX,t.Position.x);maxX=Mathf.Max(maxX,t.Position.x);maxZ=Mathf.Max(maxZ,t.Position.z);}
            float edgeX=waterLeft?minX:maxX,mid=(minX+maxX)*.5f;
            home=Arena.TransformPoint(new Vector3(edgeX,Run.GroundAt(edgeX,maxZ+PlanSpiritBack),maxZ+PlanSpiritBack));
            var over=Arena.TransformPoint(new Vector3(mid+(edgeX-mid)*PlanSpiritSide,0,maxZ));
            hover=new Vector3(over.x,cam.transform.position.y-PlanSpiritBelowEye,over.z);
            return true;
        }
    }
}
