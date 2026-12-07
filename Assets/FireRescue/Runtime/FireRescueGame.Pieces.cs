using System.Collections.Generic;
using Oculus.Interaction.Input;
using UnityEngine;
using UnityEngine.InputSystem;

namespace FireRescue
{
    // LoopSpec §5 pieces and §6 Plan look, game side (workstream L3). Spell flow only.
    // - Water towers are taken from the tray by hand (EmberdeepPieceGrasp: a pinch or a grab near the tower's visible box,
    //   with a hover highlight first) and set in the middle of a tile with a placement ghost (tile centres, ember-towers3
    //   2026-12-05): the tile under the tower, outlined; a tile no tower takes shows red. Never by ray (the hand ray is off in
    //   Plan and Fight anyway, §11b). In Plan a placed tower can be picked up again, by the same rules.
    // - Letting go (item 10, 2026-12-05): the tower goes where the ghost was DropLookBack before the hand opened (opening
    //   moves the fingers, and the ghost with them), and the hand can't take it straight back (EmberdeepPieceGrasp re-take
    //   guard).
    // - Interplay (headset test 3): a sheep and a piece within the same hand's reach go to the nearer (Rival /
    //   PieceClaimsHand); the bell never takes a carrying hand (PieceOwnsHand); palm water never comes from a hand that
    //   carries, is about to take, or has just let go of a piece (PieceBlocksWater); a hand in the pump's strike zone never
    //   takes a piece.
    // - The tower tip (headset test 3): a short text over the tray's first tower in Plan, until a tower is set down.
    // - Item 17 (2026-12-05): while the level select or the shop is open the frame stops before the pieces' tick; the
    //   pieces still render then, hidden (RenderBoardPiecesBlocked), so no tray tower or freshly built tower lingers.
    // - Desktop: drag with the mouse. Tests use CarryPiece / MoveCarried / DropCarried, or synthetic hands through
    //   SetScriptPieceHands (the tracked-hand path).
    public sealed partial class FireRescueGame
    {
        public const float CarryHeight=.35f;      // arena units: a mouse-carried piece floats this far over the board
        public const float CarrySnap=25;          // 1/s: a taken piece glides into the fingers instead of jumping
        public const float ReleaseSpraySeconds=.35f; // an opening hand is both the release and the spray: hold the water this long
        public const float DropLookBack=.1f;      // s: a hand's release drops the tower where it was carried this long before
        const int DesktopHand=2,ScriptHand=3; // the mouse, and tests/dev calls (never touched by the mouse path)
        EmberdeepPieceView pieceView;EmberdeepPlanLook planLook;
        readonly EmberdeepPieceGrasp pieceGrasp=new EmberdeepPieceGrasp();
        readonly List<EmberdeepPieceGrasp.Candidate> pieceCandidates=new List<EmberdeepPieceGrasp.Candidate>();
        readonly EmberdeepPieceGrasp.Hand[] pieceHands=new EmberdeepPieceGrasp.Hand[2];
        readonly float[] pieceReleasedAt={-10,-10};
        bool scriptHandsSet;EmberdeepPieceGrasp.Hand scriptLeft,scriptRight;
        int desktopHover=-1;
        public EmberdeepPieceView PieceView=>pieceView;
        public EmberdeepPlanLook PlanLook=>planLook;
        public EmberdeepPieceGrasp PieceGrasp=>pieceGrasp;
        public int CarriedPiece {get;private set;}=-1;
        // The spot (FireRun.Spots) the carried tower would go on, or -1; GhostTile: with no spot under it, the board tile
        // it is over (a red ghost: no tower goes there), or -1.
        public int GhostSpot {get;private set;}=-1;
        public int GhostTile {get;private set;}=-1;
        public FirePlaceBlock GhostBlock {get;private set;}=FirePlaceBlock.NoSpot;
        // Tower v2 (2026-12-04): what a carried tower would face on the ghost spot (red / amber ghost, warning pin).
        public TowerRisk GhostRisk {get;private set;}
        public int PiecesPlaced {get;private set;}
        // The spot the last hand release dropped on (or tried to), from the trail DropLookBack back: tests.
        public int LastDropSpot {get;private set;}=-1;
        Vector3 carriedWorld,grabLocal;int carryHand=-1;
        // Where the carried tower was over the last moments (piece clock, world point), for the release (DropLookBack).
        readonly List<(float time,Vector3 world)> carryTrail=new List<(float,Vector3)>();float pieceClock;
        // Time stopped (Plan): FireRescueGame.Hands.cs holds the environment clock with it.
        bool PlanFrozen=>planLook && planLook.Planning;
        bool PieceOwnsHand(int hand)=>pieceGrasp.OwnsHand(hand) || carryHand==hand;
        // Also a hand about to take a piece: hovering one nearer than any sheep it could grab (the sheep pass leaves it).
        bool PieceClaimsHand(int hand)=>PieceOwnsHand(hand) || hand>=0 && hand<2 && pieceGrasp.Hover(hand)>=0;
        // Palm water (FireRescueGame.Magic.cs) checks this for the water hand.
        public bool PieceBlocksWater(int hand)=>PieceClaimsHand(hand) || hand>=0 && hand<2 && Time.unscaledTime-pieceReleasedAt[hand]<ReleaseSpraySeconds;

        // BuildIncident: the level's pieces.
        void BuildBoardPieces()
        {
            if(!Run.SpellMode)return;
            if(!planLook){planLook=gameObject.AddComponent<EmberdeepPlanLook>();planLook.Initialize(this);}
            if(!pieceView)
            {
                pieceView=new GameObject("Board pieces").AddComponent<EmberdeepPieceView>();pieceView.transform.SetParent(Arena,false);
                pieceView.Initialize(Effects);
            }
            pieceView.Bind(Run);pieceView.Build(Run);
            if(!planBanner){planBanner=new GameObject("Plan banner").AddComponent<EmberdeepPlanBanner>();planBanner.transform.SetParent(pieceView.transform,false);planBanner.Bind(PlanBannerFrame);}
            planBannerWas=false; // every level build (a retry from the pause panel too) opens with the PLAN card
            pieceGrasp.Reset();CarriedPiece=-1;carryHand=-1;GhostSpot=GhostTile=-1;desktopHover=-1;carryTrail.Clear();
        }

        // Update, every live frame in Plan and Fight (after the rim input), before the fight sim ticks.
        void TickBoardPieces(float dt)
        {
            if(!pieceView)return;
            bool active=Run.BoardRules && Run.HasPieces && (Run.Phase==FirePhase.Preparing || Run.Phase==FirePhase.Fighting);
            if(!active){CancelCarry();pieceGrasp.Reset();desktopHover=-1;}
            else if(scriptHandsSet)StepPieceHands(scriptLeft,scriptRight,dt);
            else if(Player.IsXR)StepPieceHands(pieceHands[0],pieceHands[1],dt);
            else DesktopPieces();
            RenderBoardPieces(dt);
        }
        // Item 17: Update stops before TickBoardPieces while a panel owns the frame (FireRescueGame.cs). With the level select
        // or the shop open the pieces still render, hidden (nothing carried, no hover, no tip, no warning pin).
        void RenderBoardPiecesBlocked()
        {
            if(!pieceView || !(LevelSelectOpen || ShopOpen))return;
            CancelCarry();pieceGrasp.Reset();desktopHover=-1;
            RenderBoardPieces(Time.unscaledDeltaTime,true);
        }
        void RenderBoardPieces(float dt,bool hidden=false)
        {
            if(!pieceView)return;
            var board=RimHud && RimHud.Built?RimHud.Board:EmberdeepRimHud.DefaultBoard;
            var carry=EmberdeepPieceView.Carry.None;
            if(CarriedPiece>=0 && !hidden)
            {
                carry.Id=CarriedPiece;carry.Local=Arena.InverseTransformPoint(carriedWorld);carry.Spot=GhostSpot;carry.Tile=GhostTile;
                carry.Valid=GhostBlock==FirePlaceBlock.None;carry.Risk=GhostRisk;
            }
            // The warning pin over the ghost (EmberdeepTreeReadout): only where the tower may go down; cleared the frame it
            // is set down, moved off or let go.
            if(TreeReadout)
            {
                bool warn=!hidden && CarriedPiece>=0 && carry.Valid && GhostSpot>=0 && GhostRisk!=TowerRisk.Safe;
                TreeReadout.SetTowerPreview(warn?Run.Spots[GhostSpot]:Vector3.zero,warn?GhostRisk:TowerRisk.Safe);
            }
            if(!hidden)
            {
                if(scriptHandsSet || Player.IsXR){carry.Hover0=pieceGrasp.Hover(0);carry.Hover1=pieceGrasp.Hover(1);}
                else carry.Hover0=CarriedPiece<0?desktopHover:-1;
            }
            pieceView.Render(Run,board,carry,Player?Player.ViewCamera:null,dt,hidden);
            if(hidden){if(pieceView.Tip)pieceView.Tip.Hide();}
            else RenderTowerTip();
        }

        // ---- PLAN banner (headset test 4) ------------------------------------------------------------------------------
        // Each level's Plan shows the PLAN card at the top of the view (round 3, 2026-12-05) until the bell (the countdown)
        // or the end of Plan. The tower tip waits EmberdeepPlanBanner.BigSeconds after it opens (PlanCardBig).
        EmberdeepPlanBanner planBanner;bool planBannerWas;
        public EmberdeepPlanBanner PlanBanner=>planBanner;
        public bool PlanBannerWanted
        {
            get
            {
                var cam=Player?Player.ViewCamera:null;
                return cam && pieceView && PlanFrozen && Run.BoardRules && Run.Phase==FirePhase.Preparing && Run.CountdownRemaining<0
                    && focused && !paused && !acquiringPose && !returningToCamp
                    && !QuitConfirmationOpen && !PauseOpen && !ShopOpen && !RimBlocksPlay
                    && !IntroPlaying; // the Plan intro's grey-out (TOWER HILL's tray is its subject): the card waits
            }
        }
        // The card just opened (or a new Plan's card is about to): the tower tip holds back for its first seconds.
        public bool PlanCardBig=>planBanner && PlanBannerWanted
            && (!planBannerWas || planBanner.Age<EmberdeepPlanBanner.BigSeconds);
        // Polled by the banner's LateUpdate (EmberdeepPlanBanner.Frame), every frame, whatever Update did.
        bool PlanBannerFrame(out Vector3 ahead,out Camera eye,out bool hasPieces,out bool restart)
        {
            ahead=default;eye=null;hasPieces=false;restart=false;
            if(!pieceView || !pieceView.Tray || Run==null)return false;
            bool plan=PlanFrozen && Run.Phase==FirePhase.Preparing && !IntroPlaying; // after a Plan intro the card opens fresh
            restart=plan && !planBannerWas;planBannerWas=plan;
            if(!PlanBannerWanted)return false;
            ahead=Vector3.ProjectOnPlane(Arena.forward,Vector3.up);
            eye=Player.ViewCamera;hasPieces=Run.Pieces.Length>0;
            return true;
        }

        // ---- Tower tip (headset test 3) ------------------------------------------------------------------------------
        // Plan only (never text in a fight, §13), before the bell, over the tray's first tower, until a tower is set on the
        // board (EmberdeepTowerTip.MarkDone in EndCarry). SHOW HINTS / HOW TO PLAY bring it back (EmberdeepFirstHints.Reset).
        public int TowerTipPiece=>System.Array.FindIndex(Run.Pieces,p=>p.Kind==FirePieceKind.Tower && !p.Placed);
        public bool TowerTipWanted
        {
            get
            {
                var cam=Player?Player.ViewCamera:null;
                return cam && pieceView && EmberdeepTowerTip.Needed && Run.BoardRules && Run.Phase==FirePhase.Preparing && Run.CountdownRemaining<0
                    && TowerTipPiece>=0 && pieceView.TrayVisible && focused && !paused && !acquiringPose && !returningToCamp
                    && !QuitConfirmationOpen && !PauseOpen && !ShopOpen && !RimBlocksPlay && !PlanCardBig && !IntroPlaying;
            }
        }
        void RenderTowerTip()
        {
            var tip=pieceView.Tip;if(!tip)return;
            if(!TowerTipWanted){tip.Hide();return;}
            var anchor=pieceView.TipAnchor(TowerTipPiece);var cam=Player.ViewCamera;
            tip.Show(anchor,cam,TipClearance(anchor,cam,Mathf.Max(tip.Size.x,.12f)*.5f));
        }
        public const float TipClearAngle=1.5f; // degrees between the tip's lower edge and the top of what stands in front of it
        readonly List<Renderer> tipOccluders=new List<Renderer>();Object tipOccluderSource;
        // From the seat the pump stands in front of the tray (headset test 3 capture, tilted board): how much higher (m) the
        // tip's lower edge must be to clear, by TipClearAngle, every part of it that is nearer than the tip and inside its
        // width in view. 0 when nothing is in the way.
        float TipClearance(Vector3 anchor,Camera cam,float halfWidth)
        {
            if(!cam || !pumpView || !pumpView.gameObject.activeInHierarchy)return 0;
            if(tipOccluderSource!=pumpView){tipOccluders.Clear();pumpView.GetComponentsInChildren(false,tipOccluders);tipOccluderSource=pumpView;}
            var eye=cam.transform.position;var flat=anchor-eye;flat.y=0;float horiz=flat.magnitude;if(horiz<.05f)return 0;
            var forward=flat/horiz;var side=Vector3.Cross(Vector3.up,forward);float halfYaw=Mathf.Atan2(halfWidth,horiz);
            float top=float.NegativeInfinity;
            foreach(var r in tipOccluders)
            {
                if(!r || !r.enabled || !r.gameObject.activeInHierarchy)continue;
                var b=r.bounds;float yawMin=float.PositiveInfinity,yawMax=float.NegativeInfinity,elevation=float.NegativeInfinity,nearest=float.PositiveInfinity;
                for(int i=0;i<8;i++)
                {
                    var d=b.center+Vector3.Scale(b.extents,new Vector3((i&1)==0?-1:1,(i&2)==0?-1:1,(i&4)==0?-1:1))-eye;
                    float along=Vector3.Dot(d,forward),across=Vector3.Dot(d,side);if(along<=.01f)continue;
                    float yaw=Mathf.Atan2(across,along);yawMin=Mathf.Min(yawMin,yaw);yawMax=Mathf.Max(yawMax,yaw);
                    elevation=Mathf.Max(elevation,Mathf.Atan2(d.y,new Vector2(along,across).magnitude));nearest=Mathf.Min(nearest,along);
                }
                if(nearest>=horiz || yawMax<-halfYaw || yawMin>halfYaw)continue; // behind the tip, or beside it
                top=Mathf.Max(top,elevation);
            }
            if(float.IsNegativeInfinity(top))return 0;
            float want=horiz*Mathf.Tan(top+TipClearAngle*Mathf.Deg2Rad)-(anchor.y+EmberdeepTowerTip.Lift-eye.y);
            return Mathf.Clamp(want,0,.3f);
        }

        // ---- Carry -----------------------------------------------------------------------------------------------
        bool BeginCarry(int id,int hand)
        {
            if(CarriedPiece>=0 || id<0 || id>=Run.Pieces.Length)return false;
            var p=Run.Pieces[id];
            if(p.Placed && !Run.LiftPiece(id))return false; // Plan: picked back up off the board
            if(p.Used)return false;
            CarriedPiece=id;carryHand=hand;GhostSpot=GhostTile=-1;GhostBlock=FirePlaceBlock.NoSpot;carryTrail.Clear();
            return true;
        }
        // A hand just took the carried piece: it hangs from where the fingers met its box (clamped onto the box, so it
        // glides into a hand that closed a few cm off), carried at full size, upright on the board.
        void HoldFrom(int hand)
        {
            var root=pieceView.Piece(CarriedPiece);
            var anchor=Arena.InverseTransformPoint(pieceGrasp.Anchor(hand));
            if(!root){grabLocal=Vector3.up*.5f;carriedWorld=pieceGrasp.Anchor(hand);return;}
            var basePoint=Arena.InverseTransformPoint(root.position);float s=Mathf.Max(root.localScale.x,1e-3f);
            var box=pieceView.LocalBox(CarriedPiece);var local=(anchor-basePoint)/s;
            grabLocal=new Vector3(Mathf.Clamp(local.x,box.min.x,box.max.x),Mathf.Clamp(local.y,box.min.y,box.max.y),Mathf.Clamp(local.z,box.min.z,box.max.z));
            carriedWorld=root.position;
        }
        // Where the carried piece's base belongs this frame: the hand's anchor minus the held point.
        Vector3 CarryTarget(int hand)=>Arena.TransformPoint(Arena.InverseTransformPoint(pieceGrasp.Anchor(hand))-grabLocal);
        // The tile under the carried tower: its spot, or (no spot there) the tile itself for the red ghost. Not over the front
        // apron (the tray and the sheep's bank) nor past the board's edge: lifting a tower out of the tray shows no ghost.
        void UpdateGhost()
        {
            var local=Arena.InverseTransformPoint(carriedWorld);
            int tile=local.y>-1 && local.y<8?Run.Board.TileAt(local.x,local.z):-1;
            if(tile>=0 && (Run.Board.Tiles[tile].Apron || Run.Board.Tiles[tile].OffBoard))tile=-1;
            GhostSpot=Run.SpotOfTile(tile);GhostTile=GhostSpot<0?tile:-1;
            GhostBlock=Run.CanPlace(CarriedPiece,GhostSpot);
            GhostRisk=GhostSpot>=0?Run.TowerRiskAt(GhostSpot):TowerRisk.Safe;
        }
        // Puts the carried tower down on the ghost spot if it fits; otherwise it goes back to the tray.
        bool EndCarry()
        {
            if(CarriedPiece<0)return false;
            UpdateGhost();
            bool placed=GhostSpot>=0 && GhostBlock==FirePlaceBlock.None && Run.PlacePiece(CarriedPiece,GhostSpot);
            if(placed){PiecesPlaced++;pieceView.PlayPlace(Arena.TransformPoint(Run.Spots[GhostSpot]));EmberdeepTowerTip.MarkDone();}
            CarriedPiece=-1;carryHand=-1;GhostSpot=GhostTile=-1;GhostBlock=FirePlaceBlock.NoSpot;GhostRisk=TowerRisk.Safe;carryTrail.Clear();
            return placed;
        }
        void CancelCarry()
        {
            if(carryHand>=0 && carryHand<2)pieceGrasp.Cancel(carryHand);
            CarriedPiece=-1;carryHand=-1;GhostSpot=GhostTile=-1;GhostRisk=TowerRisk.Safe;carryTrail.Clear();
        }
        // Item 10: the carried point DropLookBack ago (the newest sample at least that old; the oldest if the carry is younger).
        Vector3 CarriedBefore(float seconds)
        {
            if(carryTrail.Count==0)return carriedWorld;
            float at=pieceClock-seconds;var best=carryTrail[0].world;
            foreach(var s in carryTrail){if(s.time>at+1e-5f)break;best=s.world;}
            return best;
        }
        void Trail(float dt)
        {
            carryTrail.Add((pieceClock,carriedWorld));
            // Keep a little more than DropLookBack (and at least one sample that old).
            while(carryTrail.Count>2 && carryTrail[1].time<pieceClock-DropLookBack-.15f)carryTrail.RemoveAt(0);
        }

        // ---- Hands -------------------------------------------------------------------------------------------------
        // Tracked hands: palm centre and closure (the same sample as the sheep and the pump), fingertips, thumb-index pinch.
        void ReadPieceHand(int i,bool poseValid,float pinch,bool pinchValid)
        {
            bool left=i==0;var h=EmberdeepPieceGrasp.Hand.From(toolHands[i]);
            if(poseValid)
            {
                for(int f=0;f<5;f++)if(hands.TryReadFingertip(left,f,out var tip))h.SetTip(f,tip);
                if(pinchValid && float.IsFinite(pinch)){h.PinchValid=true;h.Pinch=pinch;}
                if(hands.ReadController(left,out var pad)){h.PinchPointValid=true;h.PinchPoint=pad.Tip;}
                else if(h.HasTip(0) && h.HasTip(1)){h.PinchPointValid=true;h.PinchPoint=(h.Thumb+h.Index)*.5f;}
                else if(!hands.UsesPortableGrip)
                {
                    // Pinching tips often drop to low confidence as they meet; Meta still poses them (the pinch reading
                    // uses the same joints), so the pinch point comes from there.
                    var tracked=hands.TrackedHand(left);
                    if(tracked && tracked.GetJointPose(HandJointId.HandThumbTip,out var thumb) && tracked.GetJointPose(HandJointId.HandIndexTip,out var index))
                    {h.PinchPointValid=true;h.PinchPoint=(thumb.position+index.position)*.5f;}
                }
            }
            pieceHands[i]=h;
        }
        void StepPieceHands(EmberdeepPieceGrasp.Hand left,EmberdeepPieceGrasp.Hand right,float dt)
        {
            pieceClock+=Mathf.Max(0,dt);
            pieceHands[0]=left;pieceHands[1]=right;
            pieceCandidates.Clear();
            if(CarriedPiece<0)
                for(int i=0;i<Run.Pieces.Length;i++)
                {
                    var p=Run.Pieces[i];
                    if(!p.Placed || Run.CanLift(i))pieceCandidates.Add(pieceView.GraspBox(i));
                }
            pieceGrasp.Rival[0]=SheepRival(left);pieceGrasp.Rival[1]=SheepRival(right);
            pieceGrasp.Step(left,right,pieceCandidates,dt,PieceHandBlocked(0,left),PieceHandBlocked(1,right));
            for(int h=0;h<2;h++)
            {
                if(pieceGrasp.Grabbed[h]>=0)
                {
                    if(BeginCarry(pieceGrasp.Grabbed[h],h))HoldFrom(h);else pieceGrasp.Cancel(h);
                }
                if(pieceGrasp.Released[h]>=0)
                {
                    pieceReleasedAt[h]=Time.unscaledTime;
                    // Opening the hand moves the fingers: the tower goes where it was carried a moment before.
                    if(carryHand==h){carriedWorld=CarriedBefore(DropLookBack);EndCarryFromHand();}
                }
            }
            if(carryHand>=0 && carryHand<2 && pieceGrasp.OwnsHand(carryHand))
            {
                carriedWorld=Vector3.Lerp(carriedWorld,CarryTarget(carryHand),1-Mathf.Exp(-Mathf.Max(dt,0)*CarrySnap));
                UpdateGhost();Trail(dt);
            }
            else if(carryHand>=0 && carryHand<2)CancelCarry();
        }
        void EndCarryFromHand(){UpdateGhost();LastDropSpot=GhostSpot;EndCarry();}
        bool PieceHandBlocked(int h,in EmberdeepPieceGrasp.Hand hand)
        {
            if(sheepInteraction.OwnsHand(h) || SpellOwnsHand(h) || (palmMagic.Casting && h==WaterHand) || (carryHand>=0 && carryHand!=h))return true;
            return InPumpStrike(hand);
        }
        // A fist over the pump cap hammers; it never takes a tray piece on the way. Fight only (the pump only strikes then):
        // in Plan a hand reaching over the pump to the tray's front slot still picks up.
        bool InPumpStrike(in EmberdeepPieceGrasp.Hand hand)
        {
            if(Run.Phase!=FirePhase.Fighting || !hand.Usable || !pumpView || !pumpView.gameObject.activeInHierarchy)return false;
            var d=hand.Palm-pumpView.CapTop;float along=Vector3.Dot(d,pumpView.Up);
            return along>-.03f && along<.25f && (d-pumpView.Up*along).magnitude<EmberdeepWaterTuning.StrikeRadius;
        }
        // The nearest sheep this hand could grab right now (its own rule: the palm within PickRadius of its middle), as a
        // surface distance from the hand's nearest point; a piece farther than that loses (the closest target wins).
        float SheepRival(in EmberdeepPieceGrasp.Hand hand)
        {
            if(!hand.Usable || !Arena)return float.PositiveInfinity;
            float best=float.PositiveInfinity,scale=Mathf.Abs(Arena.lossyScale.x),radius=FireRun.AnimalRadius*scale;
            foreach(var a in Run.Animals)
            {
                if(!FireRun.CanHold(a) || a.HeldBy>=0)continue;
                var centre=Arena.TransformPoint(EmberdeepSheepInteraction.Center(a));
                float d=Vector3.Distance(hand.Palm,centre);
                float pinch=hand.PinchPointValid && SheepPinchPhase(Run.Phase)?Vector3.Distance(hand.PinchPoint,centre):float.PositiveInfinity;
                if(d>EmberdeepSheepInteraction.PickRadius && pinch>radius+EmberdeepPieceGrasp.PinchReach)continue;
                d=Mathf.Min(d,pinch);
                for(int f=0;f<5;f++)if(hand.HasTip(f))d=Mathf.Min(d,Vector3.Distance(hand.Tip(f),centre));
                best=Mathf.Min(best,d-radius);
            }
            return best;
        }
        // Grasp at the piece's visible middle (the mouse path picks by it).
        Vector3 GraspPoint(int i)=>pieceView.GraspBox(i).Center;

        // ---- Desktop ---------------------------------------------------------------------------------------------
        void DesktopPieces()
        {
            var mouse=Mouse.current;if(mouse==null || !Player){desktopHover=-1;return;}
            var camera=Player.ViewCamera;var screen=mouse.position.ReadValue();var ray=camera.ScreenPointToRay(screen);
            bool onBoard=BoardPoint(ray,out var local);
            if(CarriedPiece<0)
            {
                int best=-1;float bestD=36*36;
                for(int i=0;i<Run.Pieces.Length;i++)
                {
                    var p=Run.Pieces[i];if(p.Placed && !Run.CanLift(i))continue;
                    var s=camera.WorldToScreenPoint(GraspPoint(i));if(s.z<=0)continue;
                    float d=((Vector2)s-screen).sqrMagnitude;if(d<bestD){bestD=d;best=i;}
                }
                desktopHover=best;
                if(best>=0 && mouse.leftButton.wasPressedThisFrame)BeginCarry(best,DesktopHand);
            }
            else desktopHover=-1;
            if(carryHand==DesktopHand)
            {
                if(onBoard)carriedWorld=Arena.TransformPoint(local+Vector3.up*CarryHeight);
                UpdateGhost();
                if(!mouse.leftButton.isPressed)EndCarry();
            }
        }
        // The mouse ray on the board's ground (the tile tops, heights 2026-12-05; arena y 0 off a level), arena units.
        bool BoardPoint(Ray ray,out Vector3 local)
        {
            local=default;var o=Arena.InverseTransformPoint(ray.origin);var d=Arena.InverseTransformDirection(ray.direction);
            if(!Run.Board.Raycast(o,d,float.PositiveInfinity,out float t))return false;
            local=o+d*t;return true;
        }

        // ---- Test / dev API (the desktop path) ---------------------------------------------------------------------
        // Carry a tray tower to a world point, as a hand or the mouse would.
        public bool CarryPiece(int id,Vector3 world)
        {
            if(!BeginCarry(id,ScriptHand))return false;
            MoveCarried(world);return true;
        }
        public void MoveCarried(Vector3 world)
        {
            if(CarriedPiece<0)return;
            carriedWorld=world;UpdateGhost();
        }
        // World point just above a spot's tile middle.
        public Vector3 SpotWorld(int spot)=>Arena.TransformPoint(Run.Spots[spot]+Vector3.up*CarryHeight);
        // World point just above any board tile's middle (a tile that is no spot: the red ghost).
        public Vector3 TileWorld(int tile)
        {
            var t=Run.Board.Tiles[tile];return Arena.TransformPoint(new Vector3(t.Position.x,t.Lift+CarryHeight,t.Position.z));
        }
        public bool DropCarried()=>EndCarry();
        // Synthetic tracked hands (tests, simulator scripts): the hand path (grasp, hover, carry) runs on these instead of
        // tracking or the mouse until cleared.
        public void SetScriptPieceHands(EmberdeepPieceGrasp.Hand left,EmberdeepPieceGrasp.Hand right){scriptLeft=left;scriptRight=right;scriptHandsSet=true;}
        public void ClearScriptPieceHands(){scriptHandsSet=false;pieceGrasp.Reset();if(carryHand==0 || carryHand==1)CancelCarry();}
        public EmberdeepPieceGrasp.Candidate PieceBox(int id)=>pieceView.GraspBox(id);
        public int CarryHand=>carryHand;
    }
}
