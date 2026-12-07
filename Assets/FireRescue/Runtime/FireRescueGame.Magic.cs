using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace FireRescue
{
    // LoopSpec §3 water loop: the water hand's open palm aims, a fingertip of the other hand
    // on its gem sprays, the gem is the only water store, and a fist-hammer pump beside the
    // player refills it. EmberdeepWaterHand picks which hand is the water hand.
    public sealed partial class FireRescueGame
    {
        readonly EmberdeepPalmGesture palmMagic=new();
        EmberdeepManaCrystal manaCrystal;
        EmberdeepPalmAimVfx palmMotes;
        EmberdeepInteractionDemo palmLessonDemo;
        readonly Vector3[] magicTouchTips=new Vector3[5];
        EmberdeepHammerPumpView pumpView;
        readonly EmberdeepFistHammer hammer=new();
        readonly EmberdeepPumpRhythm rhythm=new();
        EmberdeepWaterAudio waterAudio;
        float gemDisplay=-1,gemPulse;
        int magicRenderFrame=-1;
        bool waterLeft=false; // EmberdeepWaterHand: right by default
        // Desktop has no hand: the gem sits low-left in view, beside the palm-water origin.
        static readonly Vector3 DesktopGemLocal=new(-.165f,-.112f,.42f), DesktopPalmLocal=new(-.12f,-.14f,.30f);
        public bool MagicSpraying {get;private set;}
        public bool MagicAiming=>palmMagic.Aiming;
        public EmberdeepManaCrystal ManaCrystal=>manaCrystal;
        public EmberdeepHammerPumpView Pump=>pumpView;
        public EmberdeepFistHammer Hammer=>hammer;
        public EmberdeepPumpRhythm PumpRhythm=>rhythm;
        public EmberdeepPalmAimVfx AimVfx=>palmMotes;
        public EmberdeepWaterAudio WaterAudio=>waterAudio;
        public bool WaterHandLeft=>waterLeft;
        public bool GemSputtering {get;private set;}
        public float GemDisplayFill=>Mathf.Max(0,gemDisplay);
        public int PumpStrikes {get;private set;}
        public int PumpBeatStrikes {get;private set;}
        int WaterHand=>waterLeft?0:1;
        int OtherHand=>waterLeft?1:0;
        string GemName=>waterLeft?"Left hand mana crystal":"Right hand mana crystal";
        bool MagicOwnsHand(int hand)=>(palmMagic.Aiming && (hand==WaterHand || palmMagic.Casting)) || SpellOwnsHand(hand);
        void BuildMagic()
        {
            waterLeft=EmberdeepWaterHand.Left;
            manaCrystal=new GameObject(GemName).AddComponent<EmberdeepManaCrystal>();
            manaCrystal.transform.SetParent(transform,false);manaCrystal.transform.localScale=Vector3.one*EmberdeepWaterTuning.GemScale;
            manaCrystal.gameObject.SetActive(false);manaCrystal.FollowHand(handVisuals,waterLeft);
            palmMotes=new GameObject("Palm to target water motes").AddComponent<EmberdeepPalmAimVfx>();palmMotes.transform.SetParent(transform,false);
            palmLessonDemo=new GameObject("Goddess hand visual lesson").AddComponent<EmberdeepInteractionDemo>();
            palmLessonDemo.transform.SetParent(transform,false);palmLessonDemo.Show(EmberdeepInteractionDemo.Action.Goddess);palmLessonDemo.SetCaptionVisible(false);
            pumpView=new GameObject("Hammer pump").AddComponent<EmberdeepHammerPumpView>();pumpView.transform.SetParent(transform,false);
            pumpView.Build(PanelMaterial,PanelMaterial,WaterMaterial,art);pumpView.SplashLanded+=OnSplashLanded;
            pumpView.gameObject.SetActive(Run.SpellMode);
            waterAudio=gameObject.AddComponent<EmberdeepWaterAudio>();waterAudio.Initialize();
            MirrorLessonDemo();PositionPump();ConfigureHandOcclusion();
        }
        // Called from PositionWaterStations: beside the player on the FREE-hand side (EmberdeepWaterTuning.PumpLeft), so
        // the free fist strikes while the gem on the water hand stays in view.
        void PositionPump()
        {
            if(!pumpView || !Arena)return;
            float side=EmberdeepWaterTuning.PumpSide(waterLeft);
            // A real fist strikes it: on a Tilted board it stays world-upright where the flat board puts it (the upright
            // frame, FireRescueGame.Placement.cs); flat, that frame is the arena itself.
            // Height follows the play-area height option in part (EmberdeepBoardLayout.PumpHeightFor); the distance option does
            // not move it off its spot ahead of the eye (PumpForwardFor, 2026-12-05). The legacy board has neither.
            bool compact=Run!=null && Run.CompactBoard;
            float height=EmberdeepBoardLayout.PumpHeightFor(compact?EmberdeepPlayArea.Height:EmberdeepPlayArea.DefaultHeight);
            float forward=compact?EmberdeepBoardLayout.PumpForwardFor(EmberdeepPlayArea.Distance):EmberdeepWaterTuning.PumpForward;
            var local=new Vector3(side*EmberdeepWaterTuning.PumpSideX,height,forward);
            bool tilted=BoardTilt!=0;
            pumpView.transform.position=tilted?UprightPoint(local):Arena.TransformPoint(local);
            pumpView.SetSide(EmberdeepWaterTuning.PumpLeft(waterLeft),tilted?UprightRotation:Arena.rotation);
        }
        // EmberdeepHandVisuals.Seen: the ISDK chain bridges a lost hand at its last pose; palm magic must not aim from it.
        bool HandSeen(bool left)=>!handVisuals || handVisuals.Seen(left);
        // The setting can change from anywhere (camp page, dev key); the fireground follows it.
        void SyncWaterHand()
        {
            bool left=EmberdeepWaterHand.Left;
            if(left==waterLeft || !manaCrystal)return;
            waterLeft=left;palmMagic.Reset();MagicSpraying=false;hammer.Reset();
            manaCrystal.FollowHand(handVisuals,left);manaCrystal.name=GemName;
            foreach(var crystal in spellCrystals)if(crystal)crystal.FollowHand(handVisuals,left);
            MirrorLessonDemo();PositionPump();
        }
        void MirrorLessonDemo()
        {
            // The blue demonstration hands are authored left-palm; a mirrored copy teaches the right.
            if(palmLessonDemo)palmLessonDemo.transform.localScale=new Vector3(waterLeft?1:-1,1,1);
        }
        void ProcessWaterDevKeys()
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            var keys=Keyboard.current;if(keys==null)return;
            if(keys.f8Key.wasPressedThisFrame)EmberdeepWaterHand.Toggle();
            if(keys.f9Key.wasPressedThisFrame){EmberdeepWaterTuning.RhythmEnabled=!EmberdeepWaterTuning.RhythmEnabled;rhythm.Reset();}
#endif
        }
        internal static bool? ControllerWater(CloudGarden.Integration.MetaShadowPlayer hands,bool left,ref FireToolManipulation.Hand water)
        {
            if (!hands.ReadController(left,out var pad)) return null;
            // The palm gesture aims along local up. Rotate just this copy so the controller aims along its pointer.
            water.GripRotation=pad.AimPose.rotation*Quaternion.Euler(90,0,0);
            water.Contact=pad.Tip;
            return pad.TriggerHeld;
        }
        void ReadMagicHands(float dt)
        {
            SyncWaterHand();
            // The pause / level-select panels freeze the board like the shop: no palm water, and the menu ray keeps the hand.
            bool free=!ShopOpen && !QuitConfirmationOpen && !QuitRequested && !RimBlocksPlay && !Run.Supply.Locked && !refill.OwnsControl
                && !ToolOwnsHand(0) && !ToolOwnsHand(1) && !sheepInteraction.OwnsHand(0) && !sheepInteraction.OwnsHand(1) && Run.Phase==FirePhase.Fighting && !SpellBusy
                && HandSeen(waterLeft) && !PieceBlocksWater(WaterHand); // a hand carrying or just releasing a piece never sprays (towers)
            bool open=EmberdeepHandGrasp.Open(hands,waterLeft);
            int mask=0;if(HandSeen(!waterLeft))for(int i=0;i<5;i++)if(hands.TryReadFingertip(!waterLeft,i,out magicTouchTips[i]))mask|=1<<i;
            var waterHand=toolHands[WaterHand];
            bool? cast=ControllerWater(hands,waterLeft,ref waterHand);
            palmMagic.Ground=Run.Board;
            palmMagic.Sample(waterHand,magicTouchTips,mask,open,free && !(cast.HasValue && interfacePhysicalBlocked[WaterHand]),Arena,Run.MagicRange,dt,cast);
            if(palmMagic.Casting)introStarted=true;
            LogPalmEdges(toolHands[WaterHand].Closure,mask);
        }
        // Development device builds: one EMBERDEEP_GEM line per aim or press edge (headset test 3 tuning: the openness the
        // aim starts and stops at, and whether a press rode a blink of the water hand).
        bool loggedAim,loggedCast;
        void LogPalmEdges(float closure,int tips)
        {
            if(palmMagic.Aiming==loggedAim && palmMagic.Casting==loggedCast)return;
            bool aimEdge=palmMagic.Aiming!=loggedAim;loggedAim=palmMagic.Aiming;loggedCast=palmMagic.Casting;
            if(!EmberdeepHandRayMenu.DeviceLog)return;
            Debug.Log(string.Format(System.Globalization.CultureInfo.InvariantCulture,"EMBERDEEP_GEM {0} hand={1} open={2:F2} tips={3} bridged={4} presses={5}",
                aimEdge?(palmMagic.Aiming?"aim=on":"aim=off"):(palmMagic.Casting?"press":"lift"),waterLeft?'L':'R',
                EmberdeepPalmGesture.Openness(closure),tips,palmMagic.Bridged?1:0,palmMagic.Presses));
        }
        // Production pump input, called once per live frame. XR: tracked fists. Desktop: R.
        void ProcessHammerPump(float dt)
        {
            if(!pumpView || !pumpView.gameObject.activeInHierarchy || Run.Phase!=FirePhase.Fighting){hammer.Reset();return;}
            if(!Player.IsXR)
            {
                if(!interfaceHovered && Keyboard.current!=null && Keyboard.current.rKey.wasPressedThisFrame)StrikePump();
                return;
            }
            if(hammer.Sample(PumpHand(0),PumpHand(1),pumpView.CapTop,pumpView.Up,dt))StrikePump();
        }
        EmberdeepFistHammer.Hand PumpHand(int index)
        {
            var hand=toolHands[index];
            bool free=hand.Usable && !sheepInteraction.OwnsHand(index) && !interfacePhysicalBlocked[index] && !SpellOwnsHand(index);
            return EmberdeepFistHammer.Hand.Of(hand,free); // fist or flat-hand slap
        }
        // Synthetic hand samples (tests, simulator scripts) use the same strike rules as tracking.
        public bool SamplePumpHands(EmberdeepFistHammer.Hand left,EmberdeepFistHammer.Hand right,float dt)
        {
            if(!pumpView || !pumpView.gameObject.activeInHierarchy || Run.Phase!=FirePhase.Fighting){hammer.Reset();return false;}
            if(!hammer.Sample(left,right,pumpView.CapTop,pumpView.Up,dt))return false;
            StrikePump();return true;
        }
        void StrikePump()
        {
            var grade=rhythm.StrikeGraded(Time.unscaledTimeAsDouble,EmberdeepWaterTuning.RhythmEnabled);
            bool onBeat=grade==EmberdeepPumpGrade.OnBeat;
            float units=Run.PumpGem(Run.PumpStrikeUnits(onBeat)); // PUMP upgrade (FireRun.Progression)
            introStarted=true;PumpStrikes++;if(onBeat)PumpBeatStrikes++;
            pumpView.Strike(units,grade);if(waterAudio)waterAudio.Strike(grade);
        }
        void OnSplashLanded(float units,bool onBeat)
        {
            gemPulse=onBeat?1:.7f;
            if(waterAudio)waterAudio.Gulp(onBeat);
        }
        void ResetMagic()
        {
            palmMagic.Reset();MagicSpraying=false;GemSputtering=false;if(palmMotes)palmMotes.Hide();
            hammer.Reset();rhythm.Reset();if(pumpView)pumpView.ClearSplashes();gemDisplay=-1;
            if(waterAudio)waterAudio.Silence();
            if(manaCrystal)manaCrystal.gameObject.SetActive(false);
        }
        void RenderMagic()
        {
            if(!manaCrystal || !Player)return;
            // ConfigureHandOcclusion also lands here; time and keys advance once per frame.
            bool fresh=magicRenderFrame!=Time.frameCount;magicRenderFrame=Time.frameCount;
            if(fresh)ProcessWaterDevKeys();
            SyncWaterHand();
            bool available=focused && !paused && !acquiringPose && !returningToCamp && hands && hands.HeadReady;
            float dt=fresh?Time.unscaledDeltaTime:0;
            var camera=Player.ViewCamera;
            bool live=available && Run.Phase==FirePhase.Fighting && !ShopOpen && !QuitConfirmationOpen && !RimBlocksPlay;
            bool visible=available && Player.IsXR && toolHands[WaterHand].Usable && HandSeen(waterLeft); // not on a lost hand's last pose
            bool desktopGem=available && !Player.IsXR && Run.GemMode && !ShopOpen && !QuitConfirmationOpen && Arena && Arena.gameObject.activeInHierarchy;
            manaCrystal.gameObject.SetActive(visible || desktopGem);
            if(visible)
            {
                var h=toolHands[WaterHand];var frame=h.GripRotation;var center=h.Contact;
                manaCrystal.transform.SetPositionAndRotation(center-frame*Vector3.up*.016f,frame);
            }
            else if(desktopGem)
            {
                var view=camera.transform;
                manaCrystal.transform.SetPositionAndRotation(view.TransformPoint(DesktopGemLocal),Quaternion.LookRotation(view.up,view.forward));
            }
            RenderGem(dt,live);
            RenderPump(dt,available,live);
            RenderAim(dt,available,live);
            // Spell flow: the first-time ghost hints (FireRescueGame.Hints.cs) teach the palm instead.
            palmLessonDemo.gameObject.SetActive(!Run.SpellMode && available && !Run.PalmTutorialComplete && Run.IsPalmLesson && Run.Phase==FirePhase.Fighting && !ShopOpen && !QuitConfirmationOpen);
            if(palmLessonDemo.gameObject.activeSelf)
            {palmLessonDemo.transform.position=Arena.TransformPoint(new Vector3(waterLeft?-2.5f:2.5f,4.6f,3.8f));palmLessonDemo.transform.rotation=camera.transform.rotation;}
        }
        void RenderGem(float dt,bool live)
        {
            dt=float.IsFinite(dt)?Mathf.Clamp(dt,0,.1f):0;
            // Water still flying from the spout is shown when it lands, not when the strike lands.
            float inFlight=pumpView?pumpView.InFlightUnits/Mathf.Max(1,Run.MagicCapacity):0;
            float target=Mathf.Clamp01(Run.GemFill01-inFlight);
            // Outside a fight the gem only changes by being filled whole (the clear, an upgrade, a level start): show it at
            // once, with no fill tone (owner 2026-11-28: the tone after a saved forest confused players).
            bool settled=Run.GemMode && Run.Phase!=FirePhase.Fighting;
            if(gemDisplay<0 || settled)gemDisplay=target;
            if(settled && waterAudio)waterAudio.ResetFill();
            bool rising=target>gemDisplay+.002f;
            gemDisplay=Mathf.MoveTowards(gemDisplay,target,dt*(rising?1.4f:2.5f));
            gemPulse=Mathf.MoveTowards(gemPulse,0,dt*3);
            float flow=MagicSpraying || FanSpraying?-1:rising?1:Run.GemPassiveRefilling?.45f:0;
            bool trying=live && (Player.IsXR?palmMagic.Casting:Keyboard.current!=null && Keyboard.current.spaceKey.isPressed);
            GemSputtering=trying && Run.GemMode && Run.GemEmpty;
            manaCrystal.SetState(gemDisplay,flow,Run.GemMode && gemDisplay<.01f && Run.GemEmpty,gemPulse);
            if(waterAudio){waterAudio.Tick(GemSputtering,dt);if(Run.GemMode)waterAudio.Fill(gemDisplay,dt);}
        }
        void RenderPump(float dt,bool available,bool live)
        {
            if(!pumpView)return;
            bool shown=Run.SpellMode && Arena && Arena.gameObject.activeInHierarchy;
            if(pumpView.gameObject.activeSelf!=shown)pumpView.gameObject.SetActive(shown);
            if(!shown)return;
            double now=Time.unscaledTimeAsDouble;
            bool beat=live && EmberdeepWaterTuning.RhythmEnabled && rhythm.Active(now);
            // LoopSpec §3.1: an empty gem lights the pump up.
            bool glow=live && Run.GemEmpty && gemDisplay<.03f;
            pumpView.Render(dt,available?Player.ViewCamera:null,manaCrystal.transform.position,glow,live && hammer.Hovering,beat,rhythm.Phase01(now),beat && rhythm.InWindow(now));
        }
        void RenderAim(float dt,bool available,bool live)
        {
            var camera=Player.ViewCamera;
            bool clear=live && !SpellBusy && !fan.Ready && Arena;
            bool aiming;Vector3 origin,target;
            if(Player.IsXR){aiming=clear && palmMagic.Aiming;origin=palmMagic.Origin;target=palmMagic.Target;}
            else
            {
                aiming=clear && Run.GemMode && !grip.Held && !interfaceHovered && Mouse.current!=null;
                origin=camera.transform.TransformPoint(DesktopPalmLocal);
                target=aiming?WaterJet.MouseGround(camera.ScreenPointToRay(Mouse.current.position.ReadValue()),Arena,Run.Board):origin;
            }
            if(!aiming){palmMotes.Hide();return;}
            var shot=SolvePalmShot(origin,target,aimReach,aimSheep);LastPalmShot=shot;
            // Owner 2026-12-03 (item 5): no aim rings round trees or sheep. Owner 2026-12-05 (round 2, item 18): no splash circle
            // either; a ground mark on the tile under each tree and burning sheep this shot waters (the spray's own list), with
            // the arc and the landing marker. The forecast ember ring over the next tree to catch is EmberdeepTreeReadout's.
            BuildAimMarks();
            palmMotes.ShowAim(true,origin,shot.Velocity,Run.MagicRange,shot.Hit,shot.Impact,shot.Normal,camera,!Run.GemEmpty,MagicSpraying,dt,Arena.up,aimMarks);
        }
        // The shot's ground marks: one per tile under the trees (aimReach) and burning sheep (aimSheep) SolvePalmShot lists, each
        // tile once, on the tile's top; off the board (legacy, no tiles) right under the target, a tile's size.
        readonly List<EmberdeepPalmAimVfx.GroundMark> aimMarks=new();readonly HashSet<int> aimMarkTiles=new();
        public IReadOnlyList<EmberdeepPalmAimVfx.GroundMark> AimMarks=>aimMarks;
        // Tests: the live aim's list (SolvePalmShot): trees and burning sheep the shot waters.
        public IReadOnlyList<int> AimTrees=>aimReach;
        public IReadOnlyList<int> AimSheep=>aimSheep;
        void BuildAimMarks()
        {
            aimMarks.Clear();aimMarkTiles.Clear();
            foreach(int i in aimReach)if(i<Run.Trees.Length)AddAimMark(Run.Trees[i].Position);
            foreach(int i in aimSheep)if(i<Run.Animals.Length)AddAimMark(Run.Animals[i].Position);
        }
        void AddAimMark(Vector3 local)
        {
            var board=Run.Board;int tile=board.TileAt(local.x,local.z);Vector3 ground;
            if(tile>=0)
            {
                if(!aimMarkTiles.Add(tile))return;
                var t=board.Tiles[tile];ground=new Vector3(t.Position.x,t.Lift+EmberdeepHexTileView.TopOf(t.Kind,t.Border),t.Position.z);
            }
            else ground=new Vector3(local.x,Run.GroundAt(local.x,local.z),local.z);
            float r=EmberdeepBoardLayout.HexRadius*EmberdeepPalmAimVfx.MarkTileShare;
            aimMarks.Add(new EmberdeepPalmAimVfx.GroundMark{Center=Arena.TransformPoint(ground),Right=Arena.TransformVector(Vector3.right*r),Forward=Arena.TransformVector(Vector3.forward*r)});
        }
        // Palm water flight speed (m/s). The spray in FireRescueGame.cs launches with the same WaterJet.AimVelocity call.
        public const float PalmWaterSpeed=2.8f;
        public struct PalmShot
        {
            public bool Aiming,Hit;public Vector3 Origin,Target,Velocity,Impact,Normal;
            public int ImpactTarget; // waterTargets index the water lands on (-1: the board; a cabin or tower), valid while Hit
            public int Crossed;      // water targets it flies through on the way (trees and sheep, any state)
        }
        readonly List<int> aimReach=new(),aimSheep=new(),shotCrossed=new();
        // One flight for the preview and the spray (owner 2026-12-03): the same velocity and pass-through bodies as the jet's
        // packets (WaterJet.Predict = Advance). The stream waters every tree and sheep it flies through on the way, then lands:
        // on the board its splash waters every tree (FireRun.WaterReaches column) and sheep (WaterReachesSheep) in reach that
        // it has not watered yet; on a cabin or a tower only that (OnWaterImpact). reached: the trees the stream waters, in
        // index order (burnt and dug trees aside: water changes nothing on them); sheep: the burning sheep it puts out.
        PalmShot SolvePalmShot(Vector3 origin,Vector3 target,List<int> reached,List<int> sheep=null)
        {
            var shot=new PalmShot{Aiming=true,Origin=origin,Target=target,ImpactTarget=-1};
            shot.Velocity=WaterJet.AimVelocity(origin,target,PalmWaterSpeed);
            reached?.Clear();sheep?.Clear();
            shot.Hit=WaterJet.Predict(origin,shot.Velocity,Run.MagicRange,Arena,waterTargets,out var impact,jet.Bodies,shotCrossed,Run.Board);
            shot.Crossed=shotCrossed.Count;int sheepBase=Run.SheepTarget(0);
            foreach(int t in shotCrossed)
            {
                if(t<Run.Trees.Length){if(Waterable(Run.Trees[t]))reached?.Add(t);}
                else if(t>=sheepBase && t-sheepBase<Run.Animals.Length && FireRun.CanDouseSheep(Run.Animals[t-sheepBase]))sheep?.Add(t-sheepBase);
            }
            if(shot.Hit)
            {
                shot.Impact=impact.Point;shot.Normal=impact.Normal;shot.ImpactTarget=impact.Tree;
                bool prop=impact.Tree>=Run.Trees.Length && impact.Tree<sheepBase;
                var local=Arena.InverseTransformPoint(impact.Point);
                if(!prop && reached!=null)for(int i=0;i<Run.Trees.Length;i++)
                    if(!impact.Watered.Has(i) && Waterable(Run.Trees[i]) && FireRun.WaterReaches(Run.Trees[i],local,Run.MagicRadius,true))reached.Add(i);
                if(!prop && sheep!=null)for(int i=0;i<Run.Animals.Length;i++)
                    if(!impact.Watered.Has(sheepBase+i) && FireRun.CanDouseSheep(Run.Animals[i]) && FireRun.WaterReachesSheep(Run.Animals[i],local,Run.MagicRadius))sheep.Add(i);
            }
            reached?.Sort();sheep?.Sort();
            return shot;
        }
        static bool Waterable(FireRun.Tree tree)=>tree.State!=TreeState.Burnt && tree.State!=TreeState.Cleared;
        public PalmShot LastPalmShot {get;private set;}
        readonly EmberdeepPalmGesture previewGesture=new();
        // Test/tool hook: what the live aim would do for this water-hand pose right now (same gesture, bodies and flight as
        // RenderAim and the spray). reached gets the trees the stream would water (on the way and by its splash), sheep the
        // burning sheep it puts out. False when the palm aims at nothing.
        public bool PreviewPalmShot(FireToolManipulation.Hand waterHand,List<int> reached,out PalmShot shot,List<int> sheep=null)
        {
            shot=default;shot.ImpactTarget=-1;reached?.Clear();sheep?.Clear();
            if(!Arena || Run==null)return false;
            UpdateTargets(); // the water spheres and bodies where the sim has the trees and sheep now (a caller may have moved them)
            previewGesture.Reset();previewGesture.Ground=Run.Board;
            previewGesture.Sample(waterHand,null,0,true,true,Arena,Run.MagicRange,.02f);
            if(!previewGesture.Aiming)return false;
            shot=SolvePalmShot(previewGesture.Origin,previewGesture.Target,reached,sheep);
            return true;
        }
        // Test hook: the jet's live targets and bodies (UpdateTargets), to fly a packet exactly as the spray does.
        public Vector3[] WaterTargets=>waterTargets;
        public WaterJet.Body[] WaterBodies=>jet.Bodies;

        // The measured tree shapes (EmberdeepPalmAim): goddess water's pass-through bodies.
        readonly EmberdeepPalmAim palmAim=new();
        Transform palmAimGrove;
        public EmberdeepPalmAim PalmAim{get{EnsurePalmAim();return palmAim;}}
        void EnsurePalmAim()
        {
            if(palmAimGrove==grove && palmAim.Count==trees.Count)return;
            var roots=new Transform[trees.Count];for(int i=0;i<roots.Length;i++)roots[i]=trees[i].Root;
            palmAim.Build(Arena,roots);palmAimGrove=grove;
        }
        // UpdateTargets: the bodies goddess water flies through, laid out like the water targets.
        void UpdateWaterBodies(){jet.Bodies=EmberdeepPalmAim.Fill(jet.Bodies,Run,Arena && grove?PalmAim:null);jet.Ground=Run.Board;}
        // Goddess water (the palm's Foam and the Rain Fan, WaterJet.PassesThrough) counts along the tree's column
        // (FireRun.WaterReaches column); spells, tools, towers and the plane keep the point.
        static bool GoddessWater(WaterJet.Impact hit)=>WaterJet.PassesThrough(hit.Delivery,hit.Magic);
        // A goddess splash on the board that reaches a burning tree or sheep it has not watered on the way is a hit on fire
        // (OnWaterImpact: the sizzle, the palm lesson), as a hit on a sphere is.
        bool GoddessSplashReachesFire(WaterJet.Impact hit)
        {
            if(!GoddessWater(hit))return false;var local=Arena.InverseTransformPoint(hit.Point);
            for(int i=0;i<Run.Trees.Length;i++)
                if(!hit.Watered.Has(i) && Run.Trees[i].State==TreeState.Burning && FireRun.WaterReaches(Run.Trees[i],local,hit.Radius,true))return true;
            for(int i=0;i<Run.Animals.Length;i++)
                if(!hit.Watered.Has(Run.SheepTarget(i)) && FireRun.CanDouseSheep(Run.Animals[i]) && FireRun.WaterReachesSheep(Run.Animals[i],local,hit.Radius))return true;
            return false;
        }
        // Goddess water flying through a tree or a sheep on its way to the board (owner 2026-12-03): that target alone takes
        // the packet's water (FireRun.ApplyPassingWater). Water through calm leaves and wool makes no sound or splash (the
        // landing does); through fire it sizzles and steams, and counts as a hit on fire.
        void OnWaterPassing(WaterJet.Impact hit)
        {
            int sheep=hit.Tree-Run.SheepTarget(0);
            bool hot=(hit.Tree>=0 && hit.Tree<Run.Trees.Length && Run.Trees[hit.Tree].State==TreeState.Burning)
                || (sheep>=0 && sheep<Run.Animals.Length && FireRun.CanDouseSheep(Run.Animals[sheep]));
            Run.ApplyPassingWater(hit.Tree,hit.Amount,hit.Wetness);
            if(!hot)return;
            LearnFireHit(hit);
            Effects.Impact(hit,true);Feedback.Impact(true);
        }
        void LearnFireHit(WaterJet.Impact hit)
        {
            if(!hit.Magic)Run.LearnWeapon(Run.Equipped);
            else if(hit.Delivery==FireDelivery.Foam)Run.CompletePalmTutorial();
            // The orb is the only charged spell cast with a soaking splash.
            else Run.Learn(hit.Delivery==FireDelivery.Fan?EmberdeepInteractionDemo.Action.Fan:hit.Wetness>=1.5f?EmberdeepInteractionDemo.Action.Orb:EmberdeepInteractionDemo.Action.Bolt);
        }
        void ConfigurePalmLesson()
        {
            bool lesson=Run.IsPalmLesson;
            if(lesson){ReturnEquipment();introStarted=false;}
            if(rack)rack.gameObject.SetActive(!Run.SpellMode);
            if(rackView)rackView.gameObject.SetActive(!lesson && !grip.Held);
            if(hydrantStation)hydrantStation.gameObject.SetActive(!Run.SpellMode);
            if(creekStation)creekStation.gameObject.SetActive(!Run.GoddessTutorial && Run.Stage>0);
            if(pumpView)pumpView.gameObject.SetActive(Run.SpellMode);
            hammer.Reset();rhythm.Reset();if(pumpView)pumpView.ClearSplashes();gemDisplay=-1;if(waterAudio)waterAudio.ResetFill();
        }
        string PalmHint=>waterLeft?"Open left palm: aim. Touch its back with any right fingertip: water.":"Open right palm: aim. Touch its back with any left fingertip: water.";
        string TouchHint=>waterLeft?"Touch the back of your left hand with any right fingertip. Lift to stop.":"Touch the back of your right hand with any left fingertip. Lift to stop.";
        const string GemEmptyHint="GEM EMPTY - hammer the pump with your fist";
        const string DesktopGemHint="Mouse: aim / hold SPACE: spray / R: hammer the pump";
        void RefreshMagicText()
        {
            // LoopSpec §3.1: in the gem flow the gem itself is the water meter.
            if(Run.GemMode){if(Run.IsPalmLesson)economy.text=$"$ {Run.Coins}";}
            else if(Run.IsPalmLesson)economy.text=$"$ {Run.Coins}  |  MANA {Run.MagicWater:0}/{Run.MagicCapacity:0}";
            else economy.text+=$"  |  MANA {Run.MagicWater:0}/{Run.MagicCapacity:0}";
            if(Run.IsPalmLesson && Run.Phase==FirePhase.Fighting)
            {
                status.text=$"{Run.Stage+1}/{Run.StageCount}  {Run.StageName}";
                help.text=Run.PalmTutorialComplete?"PALM WATER READY":Player.IsXR?PalmHint:Run.GemMode?DesktopGemHint:"Mouse: aim / hold SPACE: palm water";
                tactics.text=Run.GemMode?(Run.GemEmpty?GemEmptyHint:"Lift your fingertip to stop. Rest or hammer the pump to refill."):
                    Run.PalmTutorialComplete?$"FULL RECHARGE {Run.MagicFillSeconds:0}s":"Lift your fingertip to stop. Crystal refills over time.";
            }
            else if(Run.GoddessTutorial && !Run.SpellMode && Run.Stage==3 && !grip.Held && Run.Phase==FirePhase.Fighting)
                help.text="Right hand: gold handle. Left hand: nozzle. Squeeze to spray.";
            else if(palmMagic.Aiming)help.text=Run.MagicWater<.01f?(Run.GemMode?GemEmptyHint:"MANA EMPTY - let the crystal recharge"):TouchHint;
            if(Run.NeedsMagicUpgrade){actionText.text="UPGRADE YOUR MAGIC >";help.text="Visit the shop and buy your first magic upgrade.";}
            // The first incident is stage FireRun.PalmLessons+1 since the stage cut (was level 4); phrase-matched in Translations.tsv.
            if(Run.IsPalmLesson && rackLabel){rackLabel.gameObject.SetActive(true);rackLabel.text="EQUIPMENT FROM LEVEL 2";}
            handText.transform.gameObject.SetActive(!Run.IsPalmLesson);
            foreach(var b in buttons)if(b.Command=="Return equipment")b.gameObject.SetActive(!Run.IsPalmLesson);
        }
    }
}
