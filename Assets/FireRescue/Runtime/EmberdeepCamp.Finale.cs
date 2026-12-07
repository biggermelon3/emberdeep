using UnityEngine;
using UnityEngine.InputSystem;

namespace FireRescue
{
    // LoopSpec §9 finale (owner item 11, 2026-12-03): beating the last level returns to a camp at night. The sign folds to
    // the tutorial's plank, night falls (EmberdeepCampFinaleView), the forest spirit drifts in from the trees and says the
    // end.* lines (EmberdeepFinaleFlow; subtitles with no clip, a recorded clip drives the timing), the saved flock pops in
    // round the camp, dances, then wanders it (EmberdeepFinaleFlock; pettable as at camp), and then the credits roll as
    // FOREST SAVED, still at night.
    // BACK from the credits (or any other page) brings the day back and the two camp sheep.
    // SKIP (the tutorial's plank pill) shows once the first line has been said and goes straight to the credits.
    // Entry: EmberdeepSession.TakeVictoryCredits (FireRescueGame.Screens.VictoryCredits after the last level's results);
    // editor/development builds: F9 at camp; tests: BeginFinale().
    public sealed partial class EmberdeepCamp
    {
        public EmberdeepFinaleFlow Finale {get;}=new();
        public EmberdeepCampFinaleView FinaleView {get;private set;}
        public bool FinaleActive=>Finale.Active;
        public bool FinaleSkipShown=>finaleSkip && finaleSkip.activeInHierarchy;
        // Where the spirit comes from (the trees behind the sign, high) and where it hovers (over the front of the island,
        // left of the fire), camp-set metres.
        public static readonly Vector3 FinaleSpiritHome=new(.30f,1.0f,.55f),FinaleSpiritHover=new(-.08f,.40f,-.2f);
        // Owner 2026-12-05: the title sat left of centre (x -.12, room for the tutorial's SKIP at .24). Now centred on the
        // plank; "E M B E R D E E P" in the title face at .026 is .39 wide (x +-.194; Chinese +-.115), so the finale's SKIP
        // is a narrower pill at the plank's right end (x .235-.415, .035 in from the edge), 4 cm clear of the last letter.
        public const float FinaleTitleX=0,FinaleSkipX=.325f;
        public static readonly Vector2 FinaleSkipSize=new(.18f,.062f);
        Transform finalePage;
        GameObject finaleSkip;
        bool nightCredits;

        void BuildFinale()
        {
            finalePage=Page("Night finale");
            var plank=Shape("Finale board",finalePage,new Vector3(0,TutorialBoardY,0),new Vector3(TutorialBoardWidth,TutorialBoardHeight,.025f),boardMaterial);
            EmberdeepForestUi.Apply(plank);
            EmberdeepLocalizedText.Title(Text(finalePage,"E M B E R D E E P",new Vector3(FinaleTitleX,TutorialBoardY,-.035f),.026f,new Color(1,.73f,.38f)));
            finaleSkip=new GameObject("Finale skip");finaleSkip.transform.SetParent(finalePage,false);
            Control(finaleSkip.transform,"Skip finale","SKIP",new Vector3(FinaleSkipX,SkipY,ControlZ),FinaleSkipSize,SkipFinale,EmberdeepUiIcons.Chevron,.018f);
            finaleSkip.SetActive(false);
            finalePage.gameObject.SetActive(false);
            FinaleView=gameObject.AddComponent<EmberdeepCampFinaleView>();FinaleView.Initialize(this,Play,ImmersiveSky);
        }

        // The night finale, from the top. False (no camp art: no island to celebrate on) falls back to the credits.
        public bool BeginFinale()
        {
            if(Transitioning || QuitRequested)return false;
            pendingPlay=null;
            if(!Play || !Play.Built || !FinaleView){OpenCredits(true);return false;}
            if(Play.Flow.Active)Play.StopTutorial();
            Play.ReleaseFlock();
            Finale.Begin();nightCredits=true;
            ShowPage(MenuPage.Finale);
            FinaleView.Fall();
            Play.LightCampfire();
            Play.SpiritHomeAt=FinaleSpiritHome;Play.SpiritHoverAt=FinaleSpiritHover;
            Play.Spirit.Silence();Play.Spirit.Hide();
            if(!Player.IsXR && Player.ViewCamera)Player.ViewCamera.transform.rotation=Quaternion.Euler(DesktopTutorialPitch,0,0);
            Debug.Log($"EMBERDEEP_FINALE_BEGIN flock={FinaleFlockSize} saved={EmberdeepSession.Run.SheepSavedTotal}");
            return true;
        }
        public static int FinaleFlockSize=>EmberdeepFinaleFlow.FlockSize(EmberdeepSession.Run.SheepSavedTotal);
        public void SkipFinale()
        {
            if(!Finale.Skip())return;
            Debug.Log("EMBERDEEP_FINALE_SKIP");
            RollFinaleCredits();
        }
        void TickFinale(float dt)
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            // Desktop/dev path: the finale without playing ten levels.
            if(Keyboard.current!=null && Keyboard.current.f9Key.wasPressedThisFrame && !Finale.Active && ActivePage==MenuPage.Main)BeginFinale();
#endif
            if(!Finale.Active || !Play)return;
            var spirit=Play.Spirit;
            var line=Finale.Tick(dt,spirit.Speaking,spirit.Busy);
            if(Finale.Entered==EmberdeepFinaleFlow.Step.Arrive)spirit.Appear();
            if(line!=null){spirit.Say(Voiced(line));Debug.Log("EMBERDEEP_FINALE_LINE "+line.Id+(line.Draft?" draft":""));}
            if(Finale.Gathered && !Play.FlockGathered)GatherFinaleFlock();
            if(finaleSkip && finaleSkip.activeSelf!=Finale.SkipShown)finaleSkip.SetActive(Finale.SkipShown);
            if(Finale.Entered==EmberdeepFinaleFlow.Step.Roll)RollFinaleCredits();
        }
        // A recorded clip drives a draft line's timing (EmberdeepSpiritLine.FitTo); with no clip the draft plays as is.
        static EmberdeepSpiritLine Voiced(EmberdeepSpiritLine line)
        {
            if(!line.Draft || EmberdeepForestSpirit.VoiceSpeed!=1)return line;
            var clip=Resources.Load<AudioClip>(line.Resource);
            return clip?line.FitTo(clip.length):line;
        }
        // The saved flock pops in at its patches round the camp and then wanders them (EmberdeepFinaleFlock).
        void GatherFinaleFlock()
        {
            Play.GatherFlock(new EmberdeepFinaleFlock(FinaleFlockSize));FinaleView.BeginGather();
        }
        void RollFinaleCredits()
        {
            var spirit=Play?Play.Spirit:null;
            if(spirit){spirit.Silence();spirit.Leave();}
            if(Play && !Play.FlockGathered)GatherFinaleFlock();
            Finale.Stop();
            if(!Player.IsXR && Player.ViewCamera)Player.ViewCamera.transform.rotation=Quaternion.identity;
            Debug.Log("EMBERDEEP_FINALE_CREDITS");
            OpenCredits(true);
        }
        // Called by ShowPage: the night holds on the finale and its credits; any other page brings the day back.
        void SyncNight(MenuPage page)
        {
            if(!nightCredits || page==MenuPage.Finale || page==MenuPage.Credits)return;
            nightCredits=false;
            if(Finale.Active)Finale.Stop();
            if(FinaleView)FinaleView.Rise();
            if(Play)
            {
                if(Play.FlockGathered && Play.Effects && Play.Scene!=null)
                {
                    var points=new Vector3[Play.Scene.Animals.Length];
                    for(int i=0;i<points.Length;i++)points[i]=Play.SheepWorld(i)+Play.Frame.up*.02f;
                    Play.Effects.Celebrate(points,Play.Frame.up,1.2f);
                }
                Play.ReleaseFlock();Play.SpiritHomeAt=Play.SpiritHoverAt=null;
                if(Play.Spirit){Play.Spirit.Silence();Play.Spirit.Hide();}
            }
            if(!Player.IsXR && Player.ViewCamera)Player.ViewCamera.transform.rotation=Quaternion.identity;
            Debug.Log("EMBERDEEP_FINALE_DAY");
        }
        public bool NightShown=>nightCredits;
    }
}
