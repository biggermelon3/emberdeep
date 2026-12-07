using System.Collections.Generic;
using PhysicalAssembly;
using UnityEngine;

namespace FireRescue
{
    // Owner's playtest round 2 (2026-12-05), item 16: the camp's settings inside a level (LoopSpec §10, §11b). Before, they
    // were only at camp; the pause panel has the board placement rows but only from the bell on. A small SETTINGS button on
    // the results panel (right end of its button row) and on the level select (bottom row, left of CAMP) opens this panel; BACK returns
    // to where it was opened. It is built with the pause panel's row helpers (FireRescueGame.PauseBoard.cs) in its columns:
    //   [icon] SETTINGS
    //   [icon] HEIGHT      [-] ====o====== [+]  value      board placement, live (EmberdeepPlayArea.Changed)
    //   [icon] DISTANCE    [-] ======o==== [+]  value
    //   [icon] TILT        [ FLAT ][ TILTED ]
    //   [icon] WATER HAND  [ LEFT ][ RIGHT ]             EmberdeepWaterHand: gem, aim, pump side, rim mirror follow live
    //   [icon] MUSIC       [-] =======o=== [+]  80%      EmberdeepAudioSettings
    //   [icon] SOUND       [-] ==========o [+]  100%
    //   [ RECENTER ]  [ SHOW HINTS ]  [ BACK ]
    // Every value applies live and is saved like the camp page's (sliders on release, the rest at once); the camp page shows
    // the same values. It stands where the upgrades page does (behind the board, over the forest's skyline) and, like the
    // pause panel, holds still while open, because its rows move the board under it (PlaceHeld). While it is open the board
    // is frozen (RimBlocksPlay), the ray is on (RayAllowed), the board dims as under the pause panel (so the placement reads),
    // and the rim and the weathervane stand down, as under the upgrades. SHOW HINTS dims while no hint was used up yet.
    public sealed partial class FireRescueGame
    {
        public enum SettingsOrigin{None,Results,LevelSelect}
        // Panel units. The rows use the pause panel's columns (PauseIconX .. PauseValueX) and row height; SettingsRowStep
        // leaves .025 between rows. The bottom pills are big buttons (icon + word on the pill), so no caption hangs under them.
        public const float SettingsWidth=2.1f,SettingsHalfHeight=.72f,SettingsTitleY=.6f,SettingsFirstRowY=.42f,SettingsRowStep=.165f;
        public const float SettingsBottomY=-.57f,SettingsPillWidth=.6f,SettingsPillHeight=.13f,SettingsPillStep=.66f;
        // Degrees from the panel's centre to its lowest edge at PanelUnitFor's angular size (atan(.72 x .38 / 1.384) = 11.2),
        // plus a margin, as UpgradesBelow.
        public const float SettingsBelow=11.9f;
        // The SETTINGS buttons: a small pill (a gear, caption under it) at the right end of the results' button row (in both
        // layouts: NEXT RETRY UPGRADES SETTINGS / RETRY CAMP SETTINGS); its first spot, the top-right corner, stood 1.7 deg
        // over eye level from the seat, and every between-level button stays between eye level and 15 deg below
        // (EmberdeepSeatedViewPlayTests). On the level select: left of CAMP, under the previous-level arrow.
        public static readonly Vector3 ResultsSettingsAt=new(.74f,ResultsRowY,0),SelectSettingsAt=new(-1.1f,-.62f,0);
        public static readonly Vector2 SmallSettingsSize=new(.24f,.2f);

        public bool SettingsOpen {get;private set;}
        public SettingsOrigin SettingsFrom {get;private set;}
        public bool SettingsVisible=>settingsRoot && settingsRoot.gameObject.activeInHierarchy;
        // TextMesh keeps 8-bit colour, so tests read this flag (as EmberdeepCamp.ShowHintsDimmed).
        public bool SettingsHintsDimmed {get;private set;}
        Transform settingsRoot;
        PauseSlider settingsHeight,settingsDistance,settingsMusic,settingsSound;
        WorkshopButton settingsFlat,settingsTilted,settingsWaterLeft,settingsWaterRight;
        TextMesh settingsFlatLabel,settingsTiltedLabel,settingsWaterLeftLabel,settingsWaterRightLabel,settingsHintsLabel;
        static readonly Color SettingsHintsDim=new(.55f,.62f,.62f);

        // From the results (an outcome on the board) or the level select; refused over the pause, the upgrades or the quit page.
        public bool OpenSettings()
        {
            if(!RimUi || SettingsOpen || PauseOpen || ShopOpen || QuitConfirmationOpen)return false;
            var from=LevelSelectOpen?SettingsOrigin.LevelSelect:OutcomeOnBoard?SettingsOrigin.Results:SettingsOrigin.None;
            if(from==SettingsOrigin.None)return false;
            // screensPlaced reset: placed (and held) at once, before a row can move the board.
            SettingsOpen=true;SettingsFrom=from;settingsHold.Locked=false;screensPlaced=default;heldStepper=null;slap.Reset();handMenu?.ResetInput();
            Refresh();return true;
        }
        // BACK: to the results or the level select it was opened from. Anything still unsaved (a drag cut short) is saved.
        public void CloseSettings()
        {
            if(!SettingsOpen)return;
            SettingsOpen=false;SettingsFrom=SettingsOrigin.None;settingsHold.Locked=false;screensPlaced=default;heldStepper=null;stepperHold.Release();
            EmberdeepPlayArea.Commit();EmberdeepAudioSettings.Commit();handMenu?.ResetInput();Refresh();
        }
        bool OutcomeOnBoard=>Run.Phase==FirePhase.Cleared || Run.Phase==FirePhase.Won || Run.Phase==FirePhase.Lost;
        // TickRimInput: the panel closes with what it stands on (a level select closed elsewhere, a phase change).
        void KeepSettingsOrigin()
        {
            if(!SettingsOpen)return;
            bool there=SettingsFrom==SettingsOrigin.LevelSelect?LevelSelectOpen:OutcomeOnBoard && !LevelSelectOpen;
            if(!there)CloseSettings();
        }

        void BuildSettingsPanel()
        {
            Board(settingsRoot,"Settings board",new Vector2(SettingsWidth,SettingsHalfHeight*2));
            UiIconAt(settingsRoot,SettingsGear,new Vector3(-.4f,SettingsTitleY,-.04f),.1f,UiCream);
            Word(settingsRoot,"SETTINGS",new Vector3(.05f,SettingsTitleY,-.04f),.06f,1.1f);
            float y=SettingsFirstRowY;
            settingsHeight=HeightRow(settingsRoot,"Settings",y);y-=SettingsRowStep;
            settingsDistance=DistanceRow(settingsRoot,"Settings",y);y-=SettingsRowStep;
            PairRow("TILT",EmberdeepUiIcons.Tilt,y,"Settings board flat","FLAT",()=>SetBoardTilted(false),out settingsFlat,out settingsFlatLabel,
                "Settings board tilted","TILTED",()=>SetBoardTilted(true),out settingsTilted,out settingsTiltedLabel);
            y-=SettingsRowStep;
            PairRow("WATER HAND",EmberdeepUiIcons.Drop,y,"Settings water hand left","LEFT",()=>SetSettingsWaterHand(true),out settingsWaterLeft,out settingsWaterLeftLabel,
                "Settings water hand right","RIGHT",()=>SetSettingsWaterHand(false),out settingsWaterRight,out settingsWaterRightLabel);
            y-=SettingsRowStep;
            settingsMusic=SliderRow(settingsRoot,"Settings","Music","MUSIC",EmberdeepCamp.SettingsIcons.Music,y,steps=>SettingsVolumeNudge(steps,true),
                ()=>EmberdeepAudioSettings.Music,t=>EmberdeepAudioSettings.SetMusic(t,false),EmberdeepAudioSettings.Steps,-1,
                ()=>VolumeLabel(EmberdeepAudioSettings.Music),EmberdeepAudioSettings.Commit);
            y-=SettingsRowStep;
            settingsSound=SliderRow(settingsRoot,"Settings","Sound","SOUND",EmberdeepCamp.SettingsIcons.Speaker,y,steps=>SettingsVolumeNudge(steps,false),
                ()=>EmberdeepAudioSettings.Sfx,t=>EmberdeepAudioSettings.SetSfx(t,false),EmberdeepAudioSettings.Steps,-1,
                ()=>VolumeLabel(EmberdeepAudioSettings.Sfx),EmberdeepAudioSettings.Commit);
            SettingsPill("Settings recenter",-SettingsPillStep,EmberdeepUiIcons.Target,"RECENTER",RimRecenter);
            settingsHintsLabel=SettingsPill("Settings show hints",0,EmberdeepUiIcons.Retry,"SHOW HINTS",SettingsShowHints);
            SettingsPill("Settings back",SettingsPillStep,EmberdeepUiIcons.Back,"BACK",CloseSettings);
        }
        // A bottom-row pill: icon left, one word in one size for all three (UiButton's big pill fits each word on its own,
        // which drew BACK at twice the size of SHOW HINTS). The word may take PillWordWidth; a longer one shrinks to it.
        public const float PillWordSize=.04f,PillWordWidth=.42f;
        TextMesh SettingsPill(string command,float x,Mesh icon,string word,System.Action press)
        {
            var at=new Vector3(x,SettingsBottomY,0);
            var go=Shape(command,PrimitiveType.Cube,settingsRoot,at,new Vector3(SettingsPillWidth,SettingsPillHeight,.055f),PanelMaterial,true);
            EmberdeepForestUi.Apply(go,true);
            var button=go.AddComponent<WorkshopButton>();button.Command=command;button.Pressed=press;buttons.Add(button);
            var face=new GameObject(command+" face").transform;face.SetParent(settingsRoot,false);face.localPosition=at+Vector3.back*.04f;
            UiIconAt(face,icon,new Vector3(-SettingsPillWidth*.5f+SettingsPillHeight*.5f,0,0),SettingsPillHeight*.46f,UiCream);
            return Word(face,word,new Vector3(SettingsPillHeight*.5f*.9f,0,0),PillWordSize,PillWordWidth);
        }
        // A label and icon in the slider rows' columns, then a pair of word tiles where the pause panel has its FLAT / TILTED.
        void PairRow(string label,Mesh icon,float y,string commandA,string wordA,System.Action pressA,out WorkshopButton a,out TextMesh labelA,
            string commandB,string wordB,System.Action pressB,out WorkshopButton b,out TextMesh labelB)
        {
            UiIconAt(settingsRoot,icon,new Vector3(PauseIconX,y,-.04f),.065f,UiCream);
            // No [-] stepper on a pair row: its label may run to the first tile (WATER HAND shrank to ~70% in the slider column).
            var word=Word(settingsRoot,label,new Vector3(PauseLabelX,y,-.04f),.032f,PairLabelWidth);word.anchor=TextAnchor.MiddleLeft;word.alignment=TextAlignment.Left;
            a=WordButton(commandA,settingsRoot,new Vector3(-.2f+PairShift,y,0),new Vector2(.36f,PauseRowHeight),wordA,pressA);labelA=FaceWord(a);
            b=WordButton(commandB,settingsRoot,new Vector3(.2f+PairShift,y,0),new Vector2(.36f,PauseRowHeight),wordB,pressB);labelB=FaceWord(b);
        }
        // The pairs sit over the tracks' middle (the pause panel's TILT row has no label, so its pair is centred on the panel).
        public const float PairShift=(PauseTrackLeft+PauseTrackRight)*.5f;
        public const float PairLabelWidth=-.2f+PairShift-.18f-.03f-PauseLabelX; // .46: to the first tile, less a gap
        void SetSettingsWaterHand(bool left)
        {
            if(EmberdeepWaterHand.Left!=left){EmberdeepWaterHand.Set(left);if(Feedback)Feedback.Impact(false);}
            SyncWaterHand();RefreshSettingsPanel(); // the gem, the pump and the rim follow at once (RenderMagic also syncs every frame)
        }
        void SettingsVolumeNudge(int steps,bool music)
        {
            if(music)EmberdeepAudioSettings.NudgeMusic(steps);else EmberdeepAudioSettings.NudgeSfx(steps);
            if(Feedback)Feedback.Impact(false);RefreshSettingsPanel();
        }
        void SettingsShowHints(){EmberdeepFirstHints.ResetAll();if(Feedback)Feedback.Impact(false);RefreshSettingsPanel();}
        public static string VolumeLabel(float volume)=>Mathf.RoundToInt(volume*100)+"%";
        // Tests and scripts: the same steps the buttons take.
        public void SettingsNudgeDistance(int steps){if(SettingsOpen)BoardNudge(0,steps);}
        public void SettingsSetTilted(bool tilted){if(SettingsOpen)SetBoardTilted(tilted);}
        public void SettingsSetWaterHand(bool left){if(SettingsOpen)SetSettingsWaterHand(left);}
        public string SettingsValueLabel(string row)
        {
            var r=row switch{"Height"=>settingsHeight,"Distance"=>settingsDistance,"Music"=>settingsMusic,"Sound"=>settingsSound,_=>null};
            return r!=null && r.Value?r.Value.text:"";
        }
        public bool SettingsChosen(string command)
        {
            WorkshopButton b=null;foreach(var x in new[]{settingsFlat,settingsTilted,settingsWaterLeft,settingsWaterRight})if(x && x.Command==command)b=x;
            var skin=b?b.GetComponent<EmberdeepForestUi>():null;return skin && skin.Pick==EmberdeepForestUi.Choice.Chosen;
        }

        // RefreshScreens, every frame the panel shows (and after any of its presses).
        void RefreshSettingsPanel()
        {
            if(settingsHeight==null || !SettingsOpen)return;
            RefreshPauseSlider(settingsHeight);RefreshPauseSlider(settingsDistance);RefreshPauseSlider(settingsMusic);RefreshPauseSlider(settingsSound);
            EmberdeepForestUi.Pair(settingsFlat,settingsFlatLabel,settingsTilted,settingsTiltedLabel,!EmberdeepPlayArea.Tilted);
            EmberdeepForestUi.Pair(settingsWaterLeft,settingsWaterLeftLabel,settingsWaterRight,settingsWaterRightLabel,EmberdeepWaterHand.Left);
            SettingsHintsDimmed=EmberdeepFirstHints.AllFresh;
            if(settingsHintsLabel)settingsHintsLabel.color=SettingsHintsDimmed?SettingsHintsDim:UiCream;
        }

        // ---- Held panels: pause and settings hold still while open ----------------------------------------------------
        // Their rows move the board under them, and a button that slid away mid-press would lose the ray. A held panel only
        // moves when the board came up into it (a higher board or the tilt raise what it must clear) or the seat moved (a
        // recenter places the board from a new anchor: seatVersion, FireRescueGame.Placement.cs).
        sealed class PanelHold {public bool Locked;public Vector3 Position;public Quaternion Rotation;public int Seat=-1;}
        readonly PanelHold pauseHold=new(),settingsHold=new();
        // anchor and eye in the level frame; floor: the line the panel's lowest edge must stay over (deg under eye level).
        void PlaceHeld(Transform root,PanelHold hold,bool open,Vector3 anchor,float floor,float below,Vector3 eye,Matrix4x4 level)
        {
            bool held=open && hold.Locked && hold.Seat==seatVersion;
            if(held)
            {
                float want=PanelCentreDown(floor,below),have=EmberdeepRimHud.Down(level.inverse.MultiplyPoint3x4(hold.Position),eye);
                held=!(want<have-PauseLiftSlack);
            }
            if(held){root.SetPositionAndRotation(hold.Position,hold.Rotation);return;}
            Place(root,anchor,eye,PanelUnitFor(anchor,eye,ResultsReference));
            if(open){hold.Locked=true;hold.Position=root.position;hold.Rotation=root.rotation;hold.Seat=seatVersion;}
        }

        // ---- A gear (the SETTINGS buttons and title): a ring with eight teeth, flat, two-sided, in a unit square ---------
        static Mesh settingsGear;
        public static Mesh SettingsGear
        {
            get
            {
                if(settingsGear)return settingsGear;
                var v=new List<Vector3>();var t=new List<int>();
                void Tri(int a,int b,int c){t.Add(a);t.Add(b);t.Add(c);t.Add(a);t.Add(c);t.Add(b);}
                const int n=32;const float inner=.17f,outer=.34f;
                for(int i=0;i<n;i++)
                {
                    float a=i*Mathf.PI*2/n,b=(i+1)*Mathf.PI*2/n;int s=v.Count;
                    v.Add(new Vector3(Mathf.Cos(a)*inner,Mathf.Sin(a)*inner));v.Add(new Vector3(Mathf.Cos(a)*outer,Mathf.Sin(a)*outer));
                    v.Add(new Vector3(Mathf.Cos(b)*inner,Mathf.Sin(b)*inner));v.Add(new Vector3(Mathf.Cos(b)*outer,Mathf.Sin(b)*outer));
                    Tri(s,s+1,s+3);Tri(s,s+3,s+2);
                }
                for(int k=0;k<8;k++)
                {
                    float a=k*Mathf.PI/4;var d=new Vector3(Mathf.Cos(a),Mathf.Sin(a));var side=new Vector3(-d.y,d.x);int s=v.Count;
                    const float from=.3f,to=.48f,half=.075f,tip=.06f;
                    v.Add(d*from-side*half);v.Add(d*to-side*tip);v.Add(d*to+side*tip);v.Add(d*from+side*half);
                    Tri(s,s+1,s+2);Tri(s,s+2,s+3);
                }
                settingsGear=new Mesh{name="Emberdeep settings gear",hideFlags=HideFlags.DontSave};
                settingsGear.SetVertices(v);settingsGear.SetTriangles(t,0);settingsGear.RecalculateNormals();settingsGear.RecalculateBounds();
                return settingsGear;
            }
        }
    }
}
