using System.Collections;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Localization.Settings;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace FireRescue.Tests
{
    // LoopSpec §5-§6 (workstream L3) in the fireground: the time-stopped Plan look and its flood back, the tray and the
    // placement ghost in the middle of a tile (ember-towers3 2026-12-05), a tower's rain, tower v2 on the real TOWER HILL.
    // Headset test 3: towers pinched and grabbed from the tray by synthetic tracked hands (hover highlight first), and the
    // tower tip (flat, tilted, right water hand, zh-Hans; off the bell). Item 10: letting go (where the ghost was, no
    // re-take); item 17 / 15: nothing behind the level select, the shop or the outcome. Writes seated-eye captures to
    // Logs/EmberdeepPieces/ (towers3/: the tile-centre placement on three real levels, seat and top-down).
    public sealed class EmberdeepPiecesPlayTests
    {
        const string Output="Logs/EmberdeepPieces";
        // The seated desktop eye looking down at the board (pitch) and turned toward the tray (yaw), headset-like fov.
        static void Capture(FireRescueGame game,string name,float pitch=46,float yaw=0,float fov=92,Quaternion? look=null)
        {
            Directory.CreateDirectory(Output);var camera=game.Player.ViewCamera;
            var rotation=camera.transform.rotation;float priorFov=camera.fieldOfView;var prior=camera.targetTexture;var active=RenderTexture.active;
            var target=new RenderTexture(1200,1100,24,RenderTextureFormat.ARGB32){antiAliasing=4};var texture=new Texture2D(1200,1100,TextureFormat.RGBA32,false);
            try
            {
                camera.transform.rotation=look??Quaternion.LookRotation(game.Arena.forward,Vector3.up)*Quaternion.Euler(pitch,yaw,0);camera.fieldOfView=fov;
                camera.targetTexture=target;camera.Render();RenderTexture.active=target;texture.ReadPixels(new Rect(0,0,1200,1100),0,0);texture.Apply();
                File.WriteAllBytes(Output+"/"+name+".png",texture.EncodeToPNG());
            }
            finally{camera.transform.rotation=rotation;camera.fieldOfView=priorFov;camera.targetTexture=prior;RenderTexture.active=active;target.Release();Object.Destroy(target);Object.Destroy(texture);}
        }
        static float Flat(Vector3 a,Vector3 b)=>new Vector2(a.x-b.x,a.z-b.z).magnitude;
        static IEnumerator Wait(float seconds){float until=Time.realtimeSinceStartup+seconds;while(Time.realtimeSinceStartup<until)yield return null;}
        static void Clear(FireRun run){foreach(var a in run.Animals)run.ApplyAnimalWater(a.Position,100,.6f);foreach(var t in run.Trees)if(t.State==TreeState.Burning)run.ApplyWater(t.Position,1000,.1f);run.ApplyWater(Vector3.zero,10000,100);}
        // Clears levels until the given incident is laid out in Plan (keyed by IncidentIndex, never Stage).
        static void AdvanceToIncident(FireRun run,int incident)
        {
            for(int guard=0;guard<20;guard++)
            {
                if(run.Phase==FirePhase.Ready && !run.StartStage(true))break;
                if(run.IncidentIndex==incident && !run.IsPalmLesson && run.Phase==FirePhase.Preparing)return;
                EmberdeepTestFlow.StartPrepared(run);
                for(int i=0;i<400 && run.Phase==FirePhase.Fighting;i++){Clear(run);run.Tick(.05f,false);}
                if(run.Phase!=FirePhase.Cleared)break;
                for(int i=0;i<400 && run.AnimalsSaved<run.Animals.Length;i++)run.Tick(.05f,false);
                if(run.NeedsMagicUpgrade && !run.BuyMagicUpgrade())break;
                if(!run.StartStage(true))break;
            }
            Assert.AreEqual(incident,run.IncidentIndex);Assert.AreEqual(FirePhase.Preparing,run.Phase);
        }
        FireRescueGame game;int[] hints;int waterHand,towerTip=-2;bool? tilted;
        static readonly EmberdeepFirstHints.Move[] Moves=(EmberdeepFirstHints.Move[])System.Enum.GetValues(typeof(EmberdeepFirstHints.Move));
        // tip: leave the tower tip new (shown); otherwise it is retired with the ghost hands, out of the captures.
        IEnumerator Load(int incident,bool tip=false)
        {
            // Retire the first-time ghost hands so they stay out of the captures (restored in TearDown).
            hints=Moves.Select(m=>PlayerPrefs.GetInt(EmberdeepFirstHints.Key(m),-1)).ToArray();
            foreach(var m in Moves)PlayerPrefs.SetInt(EmberdeepFirstHints.Key(m),99);
            towerTip=PlayerPrefs.GetInt(EmberdeepTowerTip.Key,-1);
            if(tip)PlayerPrefs.DeleteKey(EmberdeepTowerTip.Key);else PlayerPrefs.SetInt(EmberdeepTowerTip.Key,1);
            tilted=EmberdeepPlayArea.Tilted;if(tilted.Value)EmberdeepPlayArea.SetTilted(false);
            waterHand=PlayerPrefs.GetInt(EmberdeepWaterHand.PrefsKey,-1);EmberdeepWaterHand.Set(true);
            // The generated grid these piece tests were written against (levels are hand-authored since LV).
            EmberdeepSession.NewExpedition();EmberdeepSession.Run.LevelOverride=EmberdeepLevels.GeneratedGrid(incident+FireRun.PalmLessons);
            AdvanceToIncident(EmberdeepSession.Run,incident);
            // By path in the editor: the shared editor's build list is switched between this game and the legacy scenes by
            // several sessions, and these tests never leave the fireground.
#if UNITY_EDITOR
            yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/FireRescue/Scenes/"+EmberdeepSession.FireScene+".unity",new LoadSceneParameters(LoadSceneMode.Single));
#else
            yield return SceneManager.LoadSceneAsync(EmberdeepSession.FireScene);
#endif
            yield return null;yield return null;
            game=Object.FindFirstObjectByType<FireRescueGame>();game.SendMessage("OnApplicationFocus",true);
            yield return Wait(.6f);
            Assert.NotNull(game.PieceView);Assert.NotNull(game.PlanLook);
        }
        [TearDown] public void Restore()
        {
            if(hints!=null)for(int i=0;i<Moves.Length;i++)if(hints[i]<0)PlayerPrefs.DeleteKey(EmberdeepFirstHints.Key(Moves[i]));else PlayerPrefs.SetInt(EmberdeepFirstHints.Key(Moves[i]),hints[i]);
            if(waterHand<0)PlayerPrefs.DeleteKey(EmberdeepWaterHand.PrefsKey);else PlayerPrefs.SetInt(EmberdeepWaterHand.PrefsKey,waterHand);
            if(towerTip==-1)PlayerPrefs.DeleteKey(EmberdeepTowerTip.Key);else if(towerTip>=0)PlayerPrefs.SetInt(EmberdeepTowerTip.Key,towerTip);
            if(tilted.HasValue && EmberdeepPlayArea.Tilted!=tilted.Value)EmberdeepPlayArea.SetTilted(tilted.Value);
            if(game)game.ClearScriptPieceHands();
            PlayerPrefs.Save();EmberdeepWaterHand.Reload();hints=null;towerTip=-2;tilted=null;
        }
        // A free spot (tile centre) for the piece, the condition's first if one passes it, else any free one.
        int FreeSpot(int piece,System.Func<int,bool> also=null)
        {
            var run=game.Run;var free=Enumerable.Range(0,run.Spots.Length).Where(s=>run.CanPlace(piece,s)==FirePlaceBlock.None).ToArray();
            Assert.IsNotEmpty(free,"a free spot");
            return also==null?free[0]:free.Where(also).DefaultIfEmpty(free[0]).First();
        }
        // The real start: strike the bell, then the 3 s countdown runs out in the game's own Update (which is what starts
        // the fireground's sim clock).
        IEnumerator StartFight()
        {
            Assert.True(game.StrikeBell());
            for(float until=Time.realtimeSinceStartup+4.5f;Time.realtimeSinceStartup<until && game.Run.Phase==FirePhase.Preparing;)yield return null;
            Assert.AreEqual(FirePhase.Fighting,game.Run.Phase);yield return null;
        }
        static ParticleSystem Flames(FireRescueGame game)=>game.Effects.GetComponentsInChildren<ParticleSystem>().First(p=>p.name=="Turbulent flame particles");

        [UnityTest] public IEnumerator PlanStopsTimeThenColourFloodsBackWhenTheFireResumes()
        {
            yield return Load(2);
            var run=game.Run;var look=game.PlanLook;var flames=Flames(game);
            Assert.AreEqual(FirePhase.Preparing,run.Phase);Assert.True(look.Planning);
            Assert.That(Shader.GetGlobalFloat(EmberdeepPlanLook.GradeId),Is.InRange(.01f,.2f),"Preparation keeps most of the board colour");
            Assert.AreEqual(1,Shader.GetGlobalFloat(EmberdeepPlanLook.ClockOnId));
            Assert.True(game.Effects.Frozen);Assert.True(flames.isPaused,"Fire frozen mid-motion");Assert.Greater(game.Effects.VisibleFlames,30,"Warmed up, not empty");
            float clock=Shader.GetGlobalFloat(EmberdeepPlanLook.ClockId),env=game.EnvironmentVfx.Clock;int count=game.Effects.VisibleFlames;
            var before=new ParticleSystem.Particle[count];flames.GetParticles(before);
            yield return Wait(.5f);
            Assert.AreEqual(clock,Shader.GetGlobalFloat(EmberdeepPlanLook.ClockId),"Shader time stopped");
            Assert.AreEqual(env,game.EnvironmentVfx.Clock,"Creek, wind streaks and updrafts stopped");
            var after=new ParticleSystem.Particle[count];Assert.AreEqual(count,flames.GetParticles(after));
            for(int i=0;i<count;i++)Assert.AreEqual(before[i].position,after[i].position,"Every flame tongue holds still");
            Assert.Greater(look.HumVolume,.05f,"The ambience is a low hum");Assert.Zero(look.CrackleVolume);
            Capture(game,"1-PlanLook");
            // Start: the bell, the countdown (still stopped), then the fire resumes and colour floods back.
            Assert.True(game.StrikeBell());yield return null;Assert.True(look.Planning,"Time stays stopped through the countdown");
            EmberdeepTestFlow.StartPrepared(run);yield return null;yield return null;
            Assert.AreEqual(FirePhase.Fighting,run.Phase);Assert.False(game.Effects.Frozen);Assert.False(flames.isPaused);
            Assert.True(look.Flooding);Assert.AreEqual(1,look.Whooshes,"With a whoosh");
            yield return Wait(.3f);
            Assert.Greater(look.FloodRadius,.05f);Assert.Less(look.FloodRadius,EmberdeepPieceTuning.FloodReach);
            Capture(game,"1b-ColourFloodsBack");
            yield return Wait(EmberdeepPieceTuning.FloodSeconds);
            Assert.False(look.Flooding);Assert.Zero(Shader.GetGlobalFloat(EmberdeepPlanLook.GradeId));
            Assert.Greater(Shader.GetGlobalFloat(EmberdeepPlanLook.ClockId),clock,"The clock runs again");
            yield return Wait(.5f);Assert.Greater(look.CrackleVolume,0,"The fire's crackle comes up");Assert.Less(look.HumVolume,.05f);
            // Leaving the fireground hands the globals back (the camp runs on _Time, ungraded).
            Object.Destroy(look);yield return null;
            Assert.Zero(Shader.GetGlobalFloat(EmberdeepPlanLook.ClockOnId));Assert.Zero(Shader.GetGlobalFloat(EmberdeepPlanLook.GradeId));
        }

        [UnityTest] public IEnumerator TrayBesideTheBoardOnTheFreeHandSideAndAGhostOnTheDropTile()
        {
            yield return Load(2);
            var run=game.Run;var view=game.PieceView;var hud=game.RimHud;
            Assert.True(view.TrayVisible);Assert.AreEqual(2,run.Pieces.Length);
            // Headset test 4: the tray is one row centred on the board's front lip, in front of the front row.
            var tray=game.Arena.InverseTransformPoint(view.Tray.position);
            Assert.AreEqual(hud.Board.center.x,tray.x,.01f,"Centred");Assert.Less(tray.z+EmberdeepPieceView.TrayDepth*.5f,EmberdeepBoardLayout.FrontRowZ,"In front of the front row");
            Assert.AreEqual(2,view.TraySlotsShown,"One slot per piece");
            {
                // Seated numbers for the hand-over (default seat, whatever tilt the editor's prefs hold).
                var seat=game.Player.ViewCamera.transform.position;var fwd=Vector3.ProjectOnPlane(game.Arena.forward,Vector3.up).normalized;
                string SeatAt(Vector3 w){var d=w-seat;float f=Vector3.Dot(d,fwd);return $"{f:0.000} m out, {Mathf.Atan2(-d.y,f)*Mathf.Rad2Deg:0.0} deg down";}
                float backZ=run.Trees.Max(t=>t.Position.z);
                Debug.Log($"EMBERDEEP_TRAY_SEAT tilt={game.BoardTilt:0} tray: {SeatAt(view.Tray.position+game.Arena.up*EmberdeepPieceView.TrayLift*FireMiniature.Scale)} front row: {SeatAt(game.Arena.TransformPoint(new Vector3(0,0,EmberdeepBoardLayout.FrontRowZ)))} back row: {SeatAt(game.Arena.TransformPoint(new Vector3(0,0,backZ)))} 4th row: {SeatAt(game.Arena.TransformPoint(new Vector3(0,0,EmberdeepBoardLayout.FrontRowZ+3*EmberdeepBoardLayout.RowSpacing)))}");
            }
            // Within seated reach of the free hand: from about where that shoulder is (18 cm aside, 20 cm under the eye), the
            // palm centre must get within GrabReach of every tray piece's visible box (EmberdeepPieceGrasp's grab rule; a
            // fingertip or a pinch reaches further still). Since headset test 3 a hand takes a piece at its box, not at
            // its middle, so the tray's centre is no longer what the arm has to reach.
            var eye=game.Arena.InverseTransformPoint(game.Player.ViewCamera.transform.position);
            var shoulder=game.Arena.TransformPoint(eye+new Vector3(.18f,-.2f,0)/FireMiniature.Scale);
            float centre=Vector3.Distance(shoulder,view.Tray.position),reach=0;int farthest=-1;
            for(int i=0;i<run.Pieces.Length;i++)
            {
                if(run.Pieces[i].Placed)continue;
                float palm=view.GraspBox(i).Distance(shoulder)-EmberdeepPieceGrasp.GrabReach;
                if(palm>reach){reach=palm;farthest=i;}
            }
            Assert.GreaterOrEqual(farthest,0,"Tray pieces measured");
            Debug.Log($"EMBERDEEP_TRAY_REACH centre={centre:0.000} palm-to-farthest-piece={reach:0.000} piece={farthest}");
            Assert.Less(reach,.6f,$"Palm {reach:0.00} m from the free shoulder to grasp tray piece {farthest} (tray centre {centre:0.00} m)");
            Assert.False(game.RayAllowed,"No ray in Plan: pieces go by hand");
            // Carry a tower over a free spot: a valid ghost in the middle of that tile, with the rain radius.
            int square=FreeSpot(0,s=>run.Spots[s].z>4);
            Assert.True(game.CarryPiece(0,game.SpotWorld(square)));yield return null;
            Assert.AreEqual(square,game.GhostSpot);Assert.True(view.GhostVisible);Assert.True(view.GhostValid);
            Assert.AreEqual(run.TowerRadius,view.RingRadius,1e-4f);
            Assert.AreEqual(run.Spots[square].x,view.Ghost.localPosition.x,.01f,"In the middle of the tile");Assert.AreEqual(run.Spots[square].z,view.Ghost.localPosition.z,.01f);
            Capture(game,"2-TrayAndGhost",46,22);
            // Over a tree's tile: no spot. A red ghost on that tile, no rain ring, and it won't go down there.
            int treeTile=System.Array.FindIndex(run.Board.Tiles,t=>!t.Border && t.Kind==HexTileKind.Tree);
            game.MoveCarried(game.TileWorld(treeTile));yield return null;
            Assert.AreEqual(-1,game.GhostSpot);Assert.AreEqual(treeTile,game.GhostTile);Assert.AreEqual(FirePlaceBlock.NoSpot,game.GhostBlock);
            Assert.True(view.GhostVisible);Assert.False(view.GhostValid);Assert.Zero(view.RingRadius,"No rain ring where no tower goes");
            Assert.AreEqual(run.Board.Tiles[treeTile].Position.x,view.Ghost.localPosition.x,.01f);
            Capture(game,"2a-GhostOnATree",46,10);
            Assert.False(game.DropCarried(),"Never on a tree");Assert.False(run.Pieces[0].Placed,"Back to the tray");
            // Over a burning spot (a sheep on fire standing on it): red ghost, and it won't go down there.
            Assert.True(game.CarryPiece(0,game.SpotWorld(square)));
            int burning=FreeSpot(0,s=>s!=square);
            var sheep=run.Animals[0];var home=sheep.Position;sheep.Position=run.Spots[burning];sheep.OnFire=true;
            game.MoveCarried(game.SpotWorld(burning));yield return null;
            Assert.AreEqual(FirePlaceBlock.Burning,game.GhostBlock);Assert.False(view.GhostValid);
            Capture(game,"2b-GhostOnFire",46,10);
            Assert.False(game.DropCarried(),"Not on a burning spot");Assert.False(run.Pieces[0].Placed,"Back to the tray");
            sheep.Position=home;sheep.OnFire=false;
            // Down on the free spot; in Plan it can be picked up again and moved.
            Assert.True(game.CarryPiece(0,game.SpotWorld(square)));Assert.True(game.DropCarried());yield return null;
            Assert.AreEqual(square,run.Pieces[0].Spot);Assert.AreEqual(run.Spots[square].x,view.Piece(0).localPosition.x,.01f);
            Assert.AreEqual(run.Spots[square].y,view.Piece(0).localPosition.y,.001f,"On its tile's top: one tile, one height");
            // Regression: the set-down sound moves its own voice, never the board pieces' root.
            Assert.AreEqual(Vector3.zero,view.transform.localPosition);Assert.AreEqual(Quaternion.identity,view.transform.localRotation);
            Assert.That(Vector3.Distance(view.Tray.position,game.Arena.TransformPoint(EmberdeepPieceView.TrayCentre(hud.Board,EmberdeepPieceView.PumpSideNow))),Is.LessThan(.001f));
            int other=FreeSpot(0,s=>s!=square);
            Assert.True(game.CarryPiece(0,game.SpotWorld(other)));Assert.True(game.DropCarried());Assert.AreEqual(other,run.Pieces[0].Spot);
            // Right water hand: the tray stays where it is (centred); the pump goes to the left.
            var leftHandTray=tray;
            EmberdeepWaterHand.Set(false);yield return null;yield return null;
            tray=game.Arena.InverseTransformPoint(view.Tray.position);
            Assert.AreEqual(leftHandTray.x,tray.x,.001f,"Right water hand: the tray is still centred");Assert.AreEqual(leftHandTray.z,tray.z,.001f);
            Assert.AreEqual(hud.Board.min.z+EmberdeepPieceView.TrayInset+EmberdeepPieceView.TrayDepth*.5f,tray.z,.001f,"Front at the board's front");
            Assert.Less(game.Arena.InverseTransformPoint(game.Pump.CapTop).x,0,"The pump is on the free (left) side");
            EmberdeepWaterHand.Set(true);yield return null;
        }

        [UnityTest] public IEnumerator TowerRainsOnItsOwnWhenFireComesWithinItsRadius()
        {
            yield return Load(2);
            var run=game.Run;
            // Ahead of the fire (tower v2): fire in its radius, none next to it.
            int square=FreeSpot(0,s=>run.TowerRiskAt(s)!=TowerRisk.Doomed
                && run.Trees.Any(t=>t.State==TreeState.Burning && FireRun.InRain(run.Spots[s],t.Position,run.TowerRadius*.95f)));
            Assert.True(game.CarryPiece(0,game.SpotWorld(square)));Assert.True(game.DropCarried());
            yield return Wait(.3f);Assert.False(run.Pieces[0].Raining || run.Pieces[0].Winding,"Time is stopped in Plan");
            yield return StartFight();
            // The wind-up first: it creaks and shakes, then rains.
            for(float until=Time.realtimeSinceStartup+.4f;Time.realtimeSinceStartup<until && !run.Pieces[0].Winding;)yield return null;
            Assert.True(run.Pieces[0].Winding);Assert.AreEqual(1,game.PieceView.TowerCreaks);
            yield return null;Assert.Greater(game.PieceView.TowerLean(0),.1f,"it shakes through the wind-up");
            for(float until=Time.realtimeSinceStartup+2;Time.realtimeSinceStartup<until && !run.Pieces[0].Raining;)yield return null;
            Assert.True(run.Pieces[0].Raining);Assert.AreEqual(1,game.PieceView.TowerRains);
            yield return null; // the view draws before the sim ticks within a frame
            Assert.True(game.PieceView.Piece(0).Find("Tower rain").gameObject.activeSelf,"The shower shows");
            yield return Wait(1.2f);
            Capture(game,"3-TowerRain");
            yield return Wait(EmberdeepPieceTuning.TowerSeconds);
            Assert.False(run.Pieces[0].Raining);Assert.True(run.Pieces[0].Used);Assert.False(run.Pieces[0].Destroyed,"ahead of the fire it stands");
        }

        // ---- Tower v2 (owner 2026-12-04, D3) on the real TOWER HILL -------------------------------------------------------
        // Real levels, not the generated grid: clears the palm and pump levels to TOWER HILL's Plan.
        IEnumerator LoadTowerHill()
        {
            KeepPrefs();
            EmberdeepSession.NewExpedition();AdvanceToIncident(EmberdeepSession.Run,1);
            Assert.AreEqual("TOWER HILL",FireRun.LevelNames[EmberdeepSession.Run.Stage]);
            yield return OpenFireground();
        }
        // Any campaign level straight into its Plan (the bot's way: Stage set, the level laid out), for the captures.
        IEnumerator LoadStage(int stage)
        {
            KeepPrefs();
            EmberdeepSession.NewExpedition();var run=EmberdeepSession.Run;
            typeof(FireRun).GetProperty("Stage").SetValue(run,stage);Assert.True(run.StartStage(true));
            Assert.AreEqual(FirePhase.Preparing,run.Phase);
            yield return OpenFireground();
        }
        void KeepPrefs()
        {
            hints=Moves.Select(m=>PlayerPrefs.GetInt(EmberdeepFirstHints.Key(m),-1)).ToArray();
            foreach(var m in Moves)PlayerPrefs.SetInt(EmberdeepFirstHints.Key(m),99);
            towerTip=PlayerPrefs.GetInt(EmberdeepTowerTip.Key,-1);PlayerPrefs.SetInt(EmberdeepTowerTip.Key,1);
            tilted=EmberdeepPlayArea.Tilted;if(tilted.Value)EmberdeepPlayArea.SetTilted(false);
            waterHand=PlayerPrefs.GetInt(EmberdeepWaterHand.PrefsKey,-1);EmberdeepWaterHand.Set(true);
        }
        IEnumerator OpenFireground()
        {
#if UNITY_EDITOR
            yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/FireRescue/Scenes/"+EmberdeepSession.FireScene+".unity",new LoadSceneParameters(LoadSceneMode.Single));
#else
            yield return SceneManager.LoadSceneAsync(EmberdeepSession.FireScene);
#endif
            yield return null;yield return null;
            game=Object.FindFirstObjectByType<FireRescueGame>();game.SendMessage("OnApplicationFocus",true);
            yield return Wait(.6f);
            // A level's Plan intro (TOWER HILL: the spirit's tower lines, grey-out) waits for its clips; let it finish or skip.
            for(float until=Time.realtimeSinceStartup+20;Time.realtimeSinceStartup<until && game.IntroPlaying;)yield return null;
            Assert.NotNull(game.PieceView);Assert.False(game.IntroPlaying);
            // The PLAN card stands at the top of the view (round 3); the tower tip shows after its first seconds.
            yield return Wait(EmberdeepPlanBanner.BigSeconds+.3f);
        }
        const string TowerCaptures="Logs/EmberdeepPieces/towers3";
        // A close look at a spot from the seat (the eye stays; it turns toward the spot), and the seat view.
        void CaptureSpot(string name,int spot,float fov=48,float above=1.2f)
        {
            var at=game.Arena.TransformPoint(game.Run.Spots[spot]+Vector3.up*above);var eye=game.Player.ViewCamera.transform.position;
            Capture(game,"towers3/"+name,look:Quaternion.LookRotation(at-eye,Vector3.up),fov:fov);
        }
        // Straight down over the board (the field and its rim), as the level captures do.
        void CaptureAbove(string name)
        {
            var camera=game.Player.ViewCamera;var t=camera.transform;var position=t.position;var rotation=t.rotation;
            try
            {
                t.SetPositionAndRotation(game.Arena.TransformPoint(new Vector3(0,22,5.4f)),Quaternion.LookRotation(-game.Arena.up,game.Arena.forward));
                Capture(game,"towers3/"+name,0,0,40,t.rotation);
            }
            finally{t.SetPositionAndRotation(position,rotation);}
        }

        [UnityTest] public IEnumerator TowerGhostWarnsRedAndAmberThenATowerInTheFireBurnsDownToAStump()
        {
            yield return LoadTowerHill();Directory.CreateDirectory(TowerCaptures);
            var run=game.Run;var view=game.PieceView;var readout=game.TreeReadout;
            Assert.AreEqual(FirePhase.Preparing,run.Phase);Assert.AreEqual(1,run.Pieces.Length);
            var level=EmberdeepLevels.For(run.Stage);int hint=run.SpotAt(level.TowerHints[0]);
            // A spot beside a fire (the nearest to the hint): red, with the broken-tower pin. Still placeable.
            int red=Enumerable.Range(0,run.Spots.Length).Where(s=>run.CanPlace(0,s)==FirePlaceBlock.None && run.TowerRiskAt(s)==TowerRisk.Doomed)
                .OrderBy(s=>Vector3.Distance(run.Spots[s],run.Spots[hint])).First();
            Assert.True(game.CarryPiece(0,game.SpotWorld(red)));yield return null;yield return null;
            Assert.AreEqual(red,game.GhostSpot);Assert.AreEqual(TowerRisk.Doomed,game.GhostRisk);Assert.True(view.GhostValid,"red warns, it doesn't block");
            Assert.AreEqual(TowerRisk.Doomed,view.GhostRisk);Assert.AreEqual(TowerRisk.Doomed,readout.PreviewShown,"the broken-tower pin");
            CaptureSpot("1-ghost-red",red);Capture(game,"towers3/1b-ghost-red-seat",46,18);
            // One a catch away (amber): a neighbouring tile sits next to the fire.
            int amber=Enumerable.Range(0,run.Spots.Length).Where(s=>run.CanPlace(0,s)==FirePlaceBlock.None && run.TowerRiskAt(s)==TowerRisk.AtRisk)
                .OrderBy(s=>Vector3.Distance(run.Spots[s],run.Spots[hint])).First();
            game.MoveCarried(game.SpotWorld(amber));yield return null;yield return null;
            Assert.AreEqual(TowerRisk.AtRisk,game.GhostRisk);Assert.AreEqual(TowerRisk.AtRisk,readout.PreviewShown);
            CaptureSpot("2-ghost-amber",amber);
            // A safe spot (if the board has one; TOWER HILL's fires reach every spot within two tiles): the plain ghost, no pin.
            int safe=Enumerable.Range(0,run.Spots.Length).Where(s=>run.CanPlace(0,s)==FirePlaceBlock.None && run.TowerRiskAt(s)==TowerRisk.Safe).DefaultIfEmpty(-1).First();
            if(safe>=0)
            {
                game.MoveCarried(game.SpotWorld(safe));yield return null;yield return null;
                Assert.AreEqual(TowerRisk.Safe,game.GhostRisk);Assert.AreEqual(TowerRisk.Safe,readout.PreviewShown);
            }
            // Down in the fire anyway.
            game.MoveCarried(game.SpotWorld(red));yield return null;Assert.True(game.DropCarried());yield return null;
            Assert.AreEqual(TowerRisk.Safe,readout.PreviewShown,"no pin once it is down");
            yield return StartFight();
            var p=run.Pieces[0];
            // It creaks and burns at once; the pin and bar show its health.
            for(float until=Time.realtimeSinceStartup+1;Time.realtimeSinceStartup<until && p.Health>.55f;)yield return null;
            Assert.True(p.Damaged);Assert.Greater(p.Burners,0);yield return null;
            Assert.AreEqual(1,readout.TowerPins);Assert.AreEqual(p.Health,readout.TowerBarOf(0),.1f);
            CaptureSpot("3-damaged-bar",red);
            for(float until=Time.realtimeSinceStartup+3;Time.realtimeSinceStartup<until && !p.Destroyed;)yield return null;
            Assert.True(p.Destroyed);Assert.LessOrEqual(p.RainedSeconds,.2f*EmberdeepPieceTuning.TowerSeconds+.05f,"a sliver of rain at most");
            Assert.AreEqual(1,view.TowerFalls);
            // The collapse runs on the view's clock (frame steps clamped to .1 s): an unfocused editor at a few fps takes longer.
            for(float until=Time.realtimeSinceStartup+6;Time.realtimeSinceStartup<until && !view.StumpShown(0);)yield return null;
            Assert.True(view.StumpShown(0));Assert.False(view.StandingShown(0));
            Assert.False(run.Pieces[0].Raining);Assert.False(view.Piece(0).Find("Tower rain").gameObject.activeSelf,"no shower over a stump");
            CaptureSpot("4-stump",red,40,.4f);Capture(game,"towers3/4b-stump-seat",46,18);
            // Its grey cracked pin goes after a moment; the stump stays and can't be taken.
            yield return Wait(EmberdeepTreeReadout.FallenPinSeconds+.2f);Assert.Zero(readout.TowerPins);
            Assert.True(view.StumpShown(0));Assert.False(run.CanLift(0));Assert.AreEqual(FirePlaceBlock.Spent,run.CanPlace(0,red));
        }

        [UnityTest] public IEnumerator TowerPlacedAheadOfTheFireRainsItsFullShower()
        {
            yield return LoadTowerHill();Directory.CreateDirectory(TowerCaptures);
            var run=game.Run;var view=game.PieceView;
            var level=EmberdeepLevels.For(run.Stage);int hint=run.SpotAt(level.TowerHints[0]);
            Assert.GreaterOrEqual(hint,0,"the hint is a spot");Assert.AreNotEqual(TowerRisk.Doomed,run.TowerRiskAt(hint));
            Assert.True(game.CarryPiece(0,game.SpotWorld(hint)));Assert.True(game.DropCarried());
            yield return StartFight();
            var p=run.Pieces[0];
            for(float until=Time.realtimeSinceStartup+2;Time.realtimeSinceStartup<until && !p.Raining;)yield return null;
            Assert.True(p.Raining,"after the wind-up it rains");
            yield return Wait(1.3f);
            CaptureSpot("5-defensive-rain",hint,60,.9f);Capture(game,"towers3/5b-defensive-rain-seat",46,18);
            for(float until=Time.realtimeSinceStartup+EmberdeepPieceTuning.TowerSeconds+1;Time.realtimeSinceStartup<until && p.Raining;)yield return null;
            Assert.False(p.Raining);Assert.False(p.Destroyed);Assert.AreEqual(EmberdeepPieceTuning.TowerSeconds,p.RainedSeconds,.02f,"the full shower");
            Assert.AreEqual(1,p.Health,"fire never reached it");Assert.True(view.StandingShown(0));Assert.False(view.StumpShown(0));
        }

        // ember-towers3 (2026-12-05): the new placement on three real levels, from the seat and from above. The ghost over the
        // level's first hint tile (in the middle of the tile, rain ring, tile outline), a refused tree tile next to it (red),
        // then every hint set down. Logs/EmberdeepPieces/towers3/<level>-*.png and spots.txt (the hand-over's captures).
        [UnityTest] public IEnumerator CaptureTowerPlacementOnRealLevels([Values(2,4,9)] int stage)
        {
            yield return LoadStage(stage);Directory.CreateDirectory(TowerCaptures);
            var run=game.Run;var view=game.PieceView;var level=run.Level;string name=level.Id;
            Assert.AreEqual(level.TowerHints.Length,run.PieceSet.Towers);
            int hint=run.SpotAt(level.TowerHints[0]);Assert.GreaterOrEqual(hint,0,name+": the hint is a spot");
            Assert.True(game.CarryPiece(0,game.SpotWorld(hint)));yield return null;yield return null;
            Assert.True(view.GhostValid,name);Assert.AreEqual(run.TowerRadius,view.RingRadius,1e-4f);
            Capture(game,"towers3/"+name+"-1-ghost-seat",46,0);CaptureAbove(name+"-1-ghost-top");CaptureSpot(name+"-1-ghost-close",hint,40,.8f);
            // A tree tile beside the hint: red, refused.
            var spotTile=run.Board.Tiles[run.SpotTile(hint)];int tree=-1;float best=float.MaxValue;
            for(int i=0;i<run.Board.Tiles.Length;i++)
            {
                var t=run.Board.Tiles[i];if(t.Border || t.Kind!=HexTileKind.Tree)continue;
                float d=Vector3.Distance(t.Position,spotTile.Position);if(d<best){best=d;tree=i;}
            }
            if(tree>=0)
            {
                game.MoveCarried(game.TileWorld(tree));yield return null;yield return null;
                Assert.False(view.GhostValid,name+": a tree tile");Assert.AreEqual(tree,game.GhostTile);
                Capture(game,"towers3/"+name+"-2-refused-tree-seat",46,0);CaptureSpot(name+"-2-refused-tree-close",hint,44,.8f);
            }
            game.MoveCarried(game.SpotWorld(hint));Assert.True(game.DropCarried(),name);
            for(int i=1;i<level.TowerHints.Length;i++)
            {
                int s=run.SpotAt(level.TowerHints[i]);Assert.True(game.CarryPiece(i,game.SpotWorld(s)));Assert.True(game.DropCarried(),name+" hint "+i);
            }
            yield return null;yield return null;
            Capture(game,"towers3/"+name+"-3-placed-seat",46,0);CaptureAbove(name+"-3-placed-top");
            int field=0;for(int s=0;s<run.Spots.Length;s++)if(!run.Board.Tiles[run.SpotTile(s)].Border)field++;
            // The rim decor (rim growth, lanterns, the grove's trees) stands on border lawn tile centres. Round 3: never on a spot
            // touching the field, and a spot it does stand on (two rings out) takes no tower (FireRun.BlockTiles).
            var decorOn=new List<string>();int blocked=0;
            void Check(string what,Vector3 at)
            {
                int s=run.SpotUnder(at);if(s<0 || Flat(at,run.Spots[s])>=.05f)return;
                if(run.SpotNeighbours(s).Length>0)decorOn.Add(what+" beside the field");
                else if(run.CanPlace(0,s)!=FirePlaceBlock.Occupied)decorOn.Add(what+" on an open spot");
                else blocked++;
            }
            if(game.BoardFit)foreach(var d in game.BoardFit.PlacedAt)Check("decor "+d,new Vector3(d.x,0,d.y));
            var grove=game.Arena.Find("Decorative healthy rim grove");
            if(grove)foreach(Transform t in grove)if(t.gameObject.activeSelf)Check("grove "+t.name,t.localPosition);
            File.AppendAllLines(TowerCaptures+"/spots.txt",new[]{$"{name}: {run.Spots.Length} spots ({field} in the field), hints {string.Join(" ",level.TowerHints)} -> spots {string.Join(" ",level.TowerHints.Select(h=>run.SpotAt(h)))}, risk at Plan {string.Join(" ",level.TowerHints.Select(h=>run.TowerRiskAt(run.SpotAt(h))))}; decor on spots: {(decorOn.Count==0?"none":string.Join(", ",decorOn))}"});
            CollectionAssert.IsEmpty(decorOn,name+": no rim decor beside the field, and a decor tile takes no tower ("+blocked+" blocked)");
        }

        // ---- Headset test 3: pinch / grab by hand, the hover highlight, the tower tip ------------------------------------
        // Synthetic tracked hands in world space, arena-aligned: the pinch's palm sits behind and above it (toward the seat).
        EmberdeepPieceGrasp.Hand PinchAt(Vector3 at,float aperture,float closure=.25f)
        {
            var a=game.Arena;var palm=at+a.up*.03f-a.forward*.08f;
            var h=new EmberdeepPieceGrasp.Hand{Valid=true,Palm=palm,Closure=closure};
            h.SetTip(0,at-a.right*aperture*.5f);h.SetTip(1,at+a.right*aperture*.5f);h.SetTip(2,palm+a.right*.015f-a.up*.025f+a.forward*.06f);
            h.PinchFromTips();return h;
        }
        // An open or closing hand beside a box, on the player's side of the tray (the palm 4.5 cm off, fingers toward it):
        // the tray is one row across the front lip (headset test 4), so its neighbours are left and right.
        EmberdeepPieceGrasp.Hand Beside(EmberdeepPieceGrasp.Candidate box,float closure,float offset=0)
        {
            var a=game.Arena;var outward=-a.forward;
            var palm=box.Center+outward*(Mathf.Max(box.Extents.x,box.Extents.z)+.045f)+a.right*offset;
            var h=new EmberdeepPieceGrasp.Hand{Valid=true,Palm=palm,Closure=closure};
            h.SetTip(0,palm+a.up*.035f-outward*.02f-a.forward*.03f);h.SetTip(1,palm-outward*.03f+a.up*.012f);h.SetTip(2,palm-outward*.032f);
            h.SetTip(3,palm-outward*.03f-a.up*.012f);h.SetTip(4,palm-outward*.026f-a.up*.024f);
            return h;
        }
        static readonly EmberdeepPieceGrasp.Hand NoHand=new EmberdeepPieceGrasp.Hand();
        // The free hand (the water hand is LEFT in these tests).
        const int Free=1;
        void Hands(EmberdeepPieceGrasp.Hand free)=>game.SetScriptPieceHands(NoHand,free);
        // A pinch or palm anchor that hangs the carried piece's base over a spot.
        Vector3 Over(int square,float lift=2.2f)=>game.Arena.TransformPoint(game.Run.Spots[square]+Vector3.up*lift);
        // Seated eye turned toward the tray (yaw), for the hover captures.
        float TrayYaw(){var d=game.Arena.InverseTransformPoint(game.PieceView.Tray.position)-game.Arena.InverseTransformPoint(game.Player.ViewCamera.transform.position);return Mathf.Atan2(d.x,d.z)*Mathf.Rad2Deg;}
        float TrayPitch(){var d=game.Arena.InverseTransformPoint(game.PieceView.Tray.position)-game.Arena.InverseTransformPoint(game.Player.ViewCamera.transform.position);return Mathf.Atan2(-d.y,new Vector2(d.x,d.z).magnitude)*Mathf.Rad2Deg;}
        // A close-up toward a world point (fov in degrees) for the zoom shots.
        static void CaptureAt(FireRescueGame game,string name,Vector3 target,float fov)
        {
            // World up, like a level head (on the tilted board the arena's axes would roll the shot).
            var eye=game.Player.ViewCamera.transform.position;
            Capture(game,name,0,0,fov,Quaternion.LookRotation(target-eye,Vector3.up));
        }

        [UnityTest] public IEnumerator PinchATowerAtItsTopFromTheTrayAndSetItOnATile()
        {
            yield return Load(2);
            var run=game.Run;var view=game.PieceView;Assert.AreEqual(FirePieceKind.Tower,run.Pieces[0].Kind);
            int square=FreeSpot(0,s=>run.Spots[s].z>4);
            var box=game.PieceBox(0);var top=box.Center+game.Arena.up*(box.Extents.y-.008f); // the tank, under the cap
            // Thumb and index open around the tank: the hover highlight marks the tower that a pinch would take.
            Hands(PinchAt(top,.055f));yield return Wait(.15f);
            Assert.AreEqual(0,game.PieceGrasp.Hover(Free),"The open pinch hovers the tower");
            Assert.AreEqual(0,view.HoverShown(Free),"Its glow shows");Assert.AreEqual(-1,game.CarriedPiece);
            Assert.Greater(view.Piece(0).localScale.x,EmberdeepPieceView.TrayScale*1.05f,"It grows a little");
            Capture(game,"6-HoverPinch",TrayPitch(),TrayYaw());CaptureAt(game,"6a-HoverPinch-zoom",box.Center,34);
            // The tips meet: it's taken and glides into the fingers.
            Hands(PinchAt(top,.008f));yield return null;yield return null;
            Assert.AreEqual(0,game.CarriedPiece);Assert.AreEqual(Free,game.CarryHand);Assert.AreEqual(EmberdeepPieceGrasp.Mode.Pinch,game.PieceGrasp.HeldMode(Free));
            Assert.True(game.PieceBlocksWater(Free),"A carrying hand never sprays");
            Assert.AreEqual(-1,view.HoverShown(Free),"No glow on a carried piece");
            // Over the spot: the ghost; tips apart: it goes down there.
            Hands(PinchAt(Over(square),.008f));yield return Wait(.35f);
            Assert.AreEqual(square,game.GhostSpot);Assert.True(view.GhostValid);
            var held=game.Arena.InverseTransformPoint(view.Piece(0).position);
            Assert.AreEqual(run.Spots[square].x,held.x,.15f,"The piece hangs from the fingers over the spot");
            Capture(game,"6b-PinchCarry",46,10);
            Hands(PinchAt(Over(square),.06f));yield return null;yield return null;
            Assert.AreEqual(square,run.Pieces[0].Spot,"Set down where the ghost was");Assert.AreEqual(-1,game.CarriedPiece);
            Assert.True(game.PieceBlocksWater(Free),"The opening hand holds the water a moment");
            Assert.False(EmberdeepTowerTip.Needed,"A tower set down retires the tower tip");
            yield return Wait(FireRescueGame.ReleaseSpraySeconds+.1f);
            Hands(PinchAt(game.Arena.TransformPoint(new Vector3(0,6,-4)),.06f));yield return null;
            Assert.False(game.PieceBlocksWater(Free),"Then the hand is free");
        }

        [UnityTest] public IEnumerator GrabATowerFromTheSideOfTheTrayAndSetItOnATile()
        {
            yield return Load(2);
            var run=game.Run;var view=game.PieceView;Assert.AreEqual(FirePieceKind.Tower,run.Pieces[1].Kind);
            int square=FreeSpot(1,s=>run.Spots[s].z>4);
            var box=game.PieceBox(1);
            // Open hand beside the outer tower: hovered (its neighbour isn't).
            Hands(Beside(box,.1f));yield return Wait(.15f);
            Assert.AreEqual(1,game.PieceGrasp.Hover(Free));Assert.AreEqual(1,view.HoverShown(Free));
            float off=box.Distance(Beside(box,.1f).Palm);Assert.Greater(off,.03f,"The palm is outside the tower ("+off.ToString("0.000")+" m)");
            Capture(game,"6c-HoverGrab",TrayPitch(),TrayYaw());CaptureAt(game,"6d-HoverGrab-zoom",box.Center,34);
            // Close: grabbed after the short dwell.
            Hands(Beside(box,.7f));yield return Wait(.15f);
            Assert.AreEqual(1,game.CarriedPiece);Assert.AreEqual(EmberdeepPieceGrasp.Mode.Grab,game.PieceGrasp.HeldMode(Free));
            Assert.True(game.PieceBlocksWater(Free));
            var fist=Beside(box,.7f);fist.Palm=Over(square,1.8f);
            Hands(fist);yield return Wait(.35f);
            Assert.AreEqual(square,game.GhostSpot);Assert.True(view.GhostValid);
            // Item 10: a half-open hand (closure .3) still holds; .27 lets go.
            fist.Closure=.3f;Hands(fist);yield return null;yield return null;Assert.AreEqual(1,game.CarriedPiece,"Half open: held");
            fist.Closure=.27f;Hands(fist);yield return null;yield return null;
            Assert.AreEqual(square,run.Pieces[1].Spot,"Open: set down");
            // In Plan it comes back up the same way (a pinch on the placed tower's top), once the re-take guard has lifted.
            yield return Wait(EmberdeepPieceGrasp.RetakeSeconds+.1f);
            var placed=game.PieceBox(1);var cap=placed.Center+game.Arena.up*(placed.Extents.y-.01f);
            Hands(PinchAt(cap,.055f));yield return Wait(.1f);Assert.AreEqual(1,game.PieceGrasp.Hover(Free),"A placed tower hovers in Plan");
            Hands(PinchAt(cap,.008f));yield return null;yield return null;
            Assert.AreEqual(1,game.CarriedPiece);Assert.False(run.Pieces[1].Placed,"Lifted off the board");
            Hands(PinchAt(cap,.06f));yield return null;
        }

        // Item 10 (owner playtest 2026-12-05): letting go felt sticky. The tower goes where the ghost was DropLookBack before
        // the hand opened, a curled-finger pinch lets go at 2.5 cm, and the hand that just let go can't take it straight back.
        [UnityTest] public IEnumerator LettingGoDropsWhereTheGhostWasAndTheHandDoesNotTakeItStraightBack()
        {
            yield return Load(2);
            var run=game.Run;
            int a=FreeSpot(0,s=>run.Spots[s].z>4),b=FreeSpot(0,s=>s!=a && Vector3.Distance(run.Spots[s],run.Spots[a])>2);
            var box=game.PieceBox(0);var top=box.Center+game.Arena.up*(box.Extents.y-.008f);
            Hands(PinchAt(top,.055f));yield return Wait(.1f);Hands(PinchAt(top,.008f));yield return null;yield return null;
            Assert.AreEqual(0,game.CarriedPiece);
            // Carried over A, low (the tower's foot just over the tile); then in one frame the hand swings to B as it opens:
            // the tower lands on A, where the ghost was a moment before.
            Hands(PinchAt(Over(a,1.75f),.008f));yield return Wait(.4f);Assert.AreEqual(a,game.GhostSpot);
            Hands(PinchAt(Over(b,1.75f),.06f));yield return null;yield return null;
            Assert.AreEqual(a,run.Pieces[0].Spot,"Dropped where the ghost was before the hand opened");Assert.AreEqual(a,game.LastDropSpot);
            // Picked up again (after the guard) and let go over A again, by a relaxed pinch with curled fingers (closure .55):
            // 2.4 cm apart still holds, 2.6 cm lets go.
            yield return Wait(EmberdeepPieceGrasp.RetakeSeconds+.1f);
            var placed=game.PieceBox(0);var cap=placed.Center+game.Arena.up*(placed.Extents.y-.01f);
            Hands(PinchAt(cap,.055f));yield return Wait(.1f);Hands(PinchAt(cap,.008f));yield return null;yield return null;
            Assert.AreEqual(0,game.CarriedPiece,"Taken off the board again");
            var over=Over(a,1.75f);Hands(PinchAt(over,.008f,.55f));yield return Wait(.3f);
            Hands(PinchAt(over,.024f,.55f));yield return null;yield return null;Assert.AreEqual(0,game.CarriedPiece,"2.4 cm: still held");
            Hands(PinchAt(over,.026f,.55f));yield return null;yield return null;
            Assert.AreEqual(-1,game.CarriedPiece,"2.6 cm with curled fingers: let go");Assert.AreEqual(a,run.Pieces[0].Spot);
            // The same hand pinches again at once, still where it let go: the tower stays down.
            placed=game.PieceBox(0);cap=placed.Center+game.Arena.up*(placed.Extents.y-.01f);
            Hands(PinchAt(cap,.05f));yield return null;Hands(PinchAt(cap,.008f));yield return null;yield return null;
            Assert.AreEqual(-1,game.CarriedPiece,"No re-take straight after letting go");Assert.True(run.Pieces[0].Placed);
            // A moment later it can be taken again.
            yield return Wait(EmberdeepPieceGrasp.RetakeSeconds);
            Hands(PinchAt(cap,.05f));yield return Wait(.05f);Hands(PinchAt(cap,.008f));yield return null;yield return null;
            Assert.AreEqual(0,game.CarriedPiece,"Taken after the guard");
            Hands(PinchAt(cap,.06f));yield return null;
        }

        // Item 17: the level select (the Plan token's back arrow) and the shop hide every piece; item 15: nothing of a tower
        // shows after the win.
        [UnityTest] public IEnumerator PiecesHideBehindTheLevelSelectAndTheShopAndAfterTheWin()
        {
            yield return Load(2);
            var run=game.Run;var view=game.PieceView;
            int square=FreeSpot(0);Assert.True(game.CarryPiece(0,game.SpotWorld(square)));Assert.True(game.DropCarried());
            yield return null;yield return null;Assert.True(view.AnyShown);Assert.True(view.Piece(1).gameObject.activeInHierarchy,"Tray tower shown");
            Assert.True(game.BackToLevelSelect());yield return null;yield return null;
            Assert.True(game.LevelSelectOpen);Assert.False(view.AnyShown,"Nothing of the pieces behind the level select");
            Assert.True(run.Pieces[0].Placed,"The board waits in Plan as it was");
            game.OpenShop();yield return null;yield return null;
            if(game.ShopOpen)Assert.False(view.AnyShown,"Nor behind the shop");
            game.CloseShop();yield return null;
            game.CloseLevelSelect();yield return null;yield return null;
            Assert.True(view.AnyShown,"Back in Plan: shown again");Assert.True(view.Piece(0).gameObject.activeInHierarchy);
            // Win the level: no tower, stump, ghost or pin over the outcome.
            yield return StartFight();
            for(int i=0;i<400 && run.Phase==FirePhase.Fighting;i++){Clear(run);yield return null;}
            Assert.AreNotEqual(FirePhase.Fighting,run.Phase);yield return null;yield return null;
            Assert.False(view.AnyShown,"Nothing tower-related after the fight");Assert.Zero(game.TreeReadout.TowerPins);
        }

        [UnityTest] public IEnumerator TowerTipFloatsOverTheTrayFacingTheSeatUntilATowerIsSetDown()
        {
            yield return Load(2,tip:true);
            var run=game.Run;var tip=game.PieceView.Tip;Assert.True(EmberdeepTowerTip.Needed);
            // The PLAN card comes first (headset test 4); the tip waits its first seconds (it stands at the top, round 3).
            yield return Wait(.4f);Assert.True(game.PlanCardBig);Assert.False(tip.Visible,"The tip waits for the PLAN card");
            yield return Wait(EmberdeepPlanBanner.BigSeconds);
            Assert.True(game.TowerTipWanted);Assert.True(tip.Visible,"Plan, towers in the tray, never placed: the tip shows");
            Assert.AreEqual(EmberdeepTowerTip.Title,tip.TitleText.text);
            var numbers=new List<string>();
            yield return CheckTip("flat",numbers);
            Capture(game,"7-TowerTip",TrayPitch()-6,TrayYaw()*.6f);CaptureAt(game,"7a-TowerTip-zoom",tip.Center,30);
            // Tilted board: the tray tips with the board, the tip stays upright, turned to the eye, off the bell.
            EmberdeepPlayArea.SetTilted(true);yield return Wait(.9f);
            Assert.True(tip.Visible);yield return CheckTip("tilted",numbers);
            Capture(game,"7b-TowerTip-tilted",TrayPitch()-6,TrayYaw()*.6f);CaptureAt(game,"7c-TowerTip-tilted-zoom",tip.Center,30);
            EmberdeepPlayArea.SetTilted(false);yield return Wait(.4f);
            // Right water hand: the tray (and the tip) stay on the right, with the bell shifted right too; still off it.
            EmberdeepWaterHand.Set(false);yield return Wait(.9f);yield return CheckTip("right water hand",numbers);
            EmberdeepWaterHand.Set(true);yield return Wait(.3f);
            // zh-Hans: the words are translated, every glyph in the font.
            yield return Localize("zh-Hans");yield return Wait(.2f);
            foreach(var t in tip.Lines.Append(tip.TitleText))
            {
                Assert.False(Regex.IsMatch(t.text,"[A-Za-z]{3,}"),"English left in zh-Hans: "+t.text);
                foreach(char ch in t.text)if(ch>='一' && ch<='鿿')Assert.True(t.font.HasCharacter(ch),"Missing glyph "+ch);
            }
            numbers.Add("zh-Hans: "+string.Join(" / ",tip.TitleText.text,tip.Lines[0].text,tip.Lines[1].text));
            yield return CheckTip("zh-Hans",numbers);
            CaptureAt(game,"7d-TowerTip-zh-zoom",tip.Center,30);
            yield return Localize("en");
            // A tower set down: gone for good.
            int square=FreeSpot(0);Assert.True(game.CarryPiece(0,game.SpotWorld(square)));Assert.True(game.DropCarried());yield return null;yield return null;
            Assert.False(EmberdeepTowerTip.Needed);Assert.False(tip.Visible,"Gone once a tower is placed");
            // SHOW HINTS brings it back (tower 1 is still in the tray).
            EmberdeepFirstHints.ResetAll();yield return null;yield return null;
            Assert.True(EmberdeepTowerTip.Needed);Assert.True(tip.Visible,"Back after SHOW HINTS");
            // The bell struck (counting down to the fight): no text from here on.
            Assert.True(game.StrikeBell());yield return null;yield return null;Assert.False(tip.Visible,"Not once the countdown runs");
            Directory.CreateDirectory(Output);File.WriteAllLines(Output+"/tower-tip.txt",numbers);
        }
        // Headset test 4: PLAN at each level's start, gone with the bell. Round 3 (owner 2026-12-05: "bigger, and not shrink to
        // the bottom ... to the top"): the card stands at the top of the view, Grow x the old card's size, line and all, and
        // never shrinks. Flat and tilted; en and zh-Hans; clear of the bell, the readout strip and the vane from the seat.
        [UnityTest] public IEnumerator PlanCardStandsBigAtTheTopUntilTheBell()
        {
            yield return Load(2,tip:true);
            var banner=game.PlanBanner;Assert.NotNull(banner,"Made with the board pieces");
            yield return Wait(.5f);
            Assert.True(banner.Visible,"Shown in Plan");Assert.True(banner.Big);Assert.True(banner.LineShown);
            Assert.AreEqual(EmberdeepPlanBanner.Title,banner.TitleText.text);Assert.AreEqual(EmberdeepPlanBanner.Line,banner.LineText.text);
            Assert.False(game.PieceView.Tip.Visible,"The tower tip waits for the card");
            var numbers=new List<string>();
            yield return CheckPlanBanner("big flat",numbers);
            Capture(game,"8-PlanBanner",TrayPitch()-12,0);
            EmberdeepPlayArea.SetTilted(true);yield return Wait(.3f);
            yield return CheckPlanBanner("big tilted",numbers);
            Capture(game,"8a-PlanBanner-tilted",TrayPitch()-12,0);
            // An unfocused editor sends OnApplicationFocus(false), which holds the game (and the card's clock) still.
            var before=banner.Center;var sizeBefore=banner.ShownSize;
            for(float until=Time.realtimeSinceStartup+EmberdeepPlanBanner.BigSeconds+.5f;Time.realtimeSinceStartup<until;){game.SendMessage("OnApplicationFocus",true);yield return null;}
            Assert.False(banner.Big);Assert.True(banner.Visible,"Still up after its first seconds");Assert.True(banner.LineShown,"Line and all");
            Assert.Less(Vector3.Distance(before,banner.Center),.005f,"It stays where it stood (no shrink to the bottom)");
            Assert.AreEqual(sizeBefore.y,banner.ShownSize.y,.002f,"Same size");
            Assert.True(game.PieceView.Tip.Visible,"The tip shows after the card's first seconds");
            yield return CheckPlanBanner("after 3 s tilted",numbers);
            Capture(game,"8b-PlanCard-later-tilted",TrayPitch()-12,0);CaptureAt(game,"8c-PlanCard-zoom",banner.Center,30);
            EmberdeepPlayArea.SetTilted(false);yield return Wait(.2f);
            // zh-Hans: translated, every glyph in the font.
            yield return Localize("zh-Hans");yield return Wait(.2f);
            Assert.False(Regex.IsMatch(banner.TitleText.text,"[A-Za-z]{3,}"),"English left in zh-Hans: "+banner.TitleText.text);
            foreach(char ch in banner.TitleText.text+banner.LineText.text)if(ch>='一' && ch<='鿿')Assert.True(banner.TitleText.font.HasCharacter(ch),"Missing glyph "+ch);
            numbers.Add("zh-Hans: "+banner.TitleText.text+" / "+banner.LineText.text);
            yield return Localize("en");
            // The bell struck (counting down to the fight): gone.
            Assert.True(game.StrikeBell());yield return null;yield return null;Assert.False(banner.Visible,"Not once the countdown runs");
            Directory.CreateDirectory(Output);File.WriteAllLines(Output+"/plan-banner.txt",numbers);
        }
        IEnumerator CheckPlanBanner(string label,List<string> numbers)
        {
            yield return null;yield return null;
            var banner=game.PlanBanner;var eye=game.Player.ViewCamera.transform.position;
            Assert.Less(Vector3.Angle(banner.TitleText.transform.forward,banner.Center-eye),1f,label+": turned to the eye");
            Assert.Less(Mathf.Abs(Vector3.Dot(banner.TitleText.transform.right,Vector3.up)),.01f,label+": upright (no roll)");
            var corners=new Vector3[4];banner.Corners(corners);
            var forward=Vector3.ProjectOnPlane(game.Arena.forward,Vector3.up).normalized;var right=Vector3.Cross(Vector3.up,forward);
            Vector2 Angles(Vector3 p){var d=p-eye;float f=Vector3.Dot(d,forward),r=Vector3.Dot(d,right),u=Vector3.Dot(d,Vector3.up);
                return new Vector2(Mathf.Atan2(r,f),Mathf.Atan2(u,new Vector2(f,r).magnitude))*Mathf.Rad2Deg;}
            Rect Box(IEnumerable<Vector3> points){var a=points.Select(Angles).ToArray();float x0=a.Min(v=>v.x),x1=a.Max(v=>v.x),y0=a.Min(v=>v.y),y1=a.Max(v=>v.y);return Rect.MinMaxRect(x0,y0,x1,y1);}
            Rect RendererBox(Transform root){var pts=new List<Vector3>();foreach(var r in root.GetComponentsInChildren<Renderer>())if(r.enabled && r.gameObject.activeInHierarchy){var b=r.bounds;for(int i=0;i<8;i++)pts.Add(b.center+Vector3.Scale(b.extents,new Vector3((i&1)==0?-1:1,(i&2)==0?-1:1,(i&4)==0?-1:1)));}return pts.Count>0?Box(pts):Rect.zero;}
            var card=Box(corners);
            // At the top of the view: its centre a little over eye level, over the board's heading; Grow x the old card (.206 m
            // wide ~.55 m from the seat: ~21 deg).
            var mid=Angles(banner.Center);
            Assert.That(mid.y,Is.InRange(EmberdeepPlanBanner.TopUp-1.5f,EmberdeepPlanBanner.TopUp+1.5f),label+": its centre "+mid.y.ToString("0.0")+" deg up");
            Assert.Less(Mathf.Abs(mid.x),2f,label+": straight ahead");
            float oldWide=2*Mathf.Atan2(.103f,EmberdeepPlanBanner.OldDistance)*Mathf.Rad2Deg;
            Assert.Greater(card.width,oldWide*1.3f,label+": bigger than the old card ("+card.width.ToString("0.0")+" deg wide)");
            var vane=game.Weathervane;
            if(vane && vane.gameObject.activeInHierarchy){var v=RendererBox(vane.transform);Assert.False(card.Overlaps(v),label+": clear of the weathervane "+v+" card "+card);}
            var hud=game.RimHud;
            if(hud && hud.Bell && hud.Bell.gameObject.activeInHierarchy){var bell=RendererBox(hud.Bell);Assert.False(card.Overlaps(bell),label+": clear of the bell "+bell+" card "+card);}
            if(hud && hud.Strip && hud.Strip.gameObject.activeInHierarchy){var strip=RendererBox(hud.Strip);Assert.False(card.Overlaps(strip),label+": clear of the readout strip "+strip+" card "+card);}
            float distance=Vector3.Distance(eye,banner.Center);
            numbers.Add($"{label}: card {banner.ShownSize.x:0.000} x {banner.ShownSize.y:0.000} m at {distance:0.000} m, {-card.yMax:0.0}..{-card.yMin:0.0} deg down, {card.xMin:0.0}..{card.xMax:0.0} deg across");
        }

        // Faces the eye, hangs over the tower, readable, and its view box clear of the bell's (angles from the seat).
        IEnumerator CheckTip(string label,List<string> numbers)
        {
            yield return null;
            var tip=game.PieceView.Tip;var eye=game.Player.ViewCamera.transform.position;
            Assert.Less(Vector3.Angle(tip.Facing,tip.Center-eye),1f,label+": turned to the eye");
            var corners=new Vector3[4];tip.Corners(corners);
            var anchor=game.PieceView.TipAnchor(game.TowerTipPiece);
            Assert.Greater(corners.Min(c=>c.y),anchor.y,label+": above the tower");
            float distance=Vector3.Distance(eye,tip.Center);
            // Real world sizes (the tip hangs under the scaled arena): the panel as laid out, the line as rendered.
            Assert.AreEqual(tip.Size.x,Vector3.Distance(corners[1],corners[2]),.003f,label+": panel width in metres");
            var line=tip.Lines[0];float lineHeight=line.GetComponent<Renderer>().localBounds.size.y*line.transform.lossyScale.y;
            Assert.AreEqual(EmberdeepTowerTip.LineHeight,lineHeight,.002f,label+": prompt line height in metres");
            float letters=Mathf.Atan2(lineHeight,distance)*Mathf.Rad2Deg;
            Assert.Greater(letters,.8f,label+": prompt line "+letters.ToString("0.00")+" deg tall");
            Assert.Less(Mathf.Abs(Vector3.Dot(tip.TitleText.transform.right,Vector3.up)),.01f,label+": upright (no roll)");
            // Angular boxes from the seat, in the arena's heading.
            var forward=Vector3.ProjectOnPlane(game.Arena.forward,Vector3.up).normalized;var right=Vector3.Cross(Vector3.up,forward);
            Vector2 Angles(Vector3 p){var d=p-eye;float f=Vector3.Dot(d,forward),r=Vector3.Dot(d,right),u=Vector3.Dot(d,Vector3.up);
                return new Vector2(Mathf.Atan2(r,f),Mathf.Atan2(u,new Vector2(f,r).magnitude))*Mathf.Rad2Deg;}
            Rect Box(IEnumerable<Vector3> points){var a=points.Select(Angles).ToArray();float x0=a.Min(v=>v.x),x1=a.Max(v=>v.x),y0=a.Min(v=>v.y),y1=a.Max(v=>v.y);return Rect.MinMaxRect(x0,y0,x1,y1);}
            var tipBox=Box(corners);
            // Nothing nearer the eye stands in front of it: the pump (beside the tray) never covers the words.
            var pump=game.Pump;Assert.NotNull(pump);
            float tipRange=Vector3.Distance(eye,tip.Center);
            foreach(var r in pump.GetComponentsInChildren<Renderer>().Where(r=>r.enabled && r.gameObject.activeInHierarchy))
            {
                var b=r.bounds;var points=Enumerable.Range(0,8).Select(i=>b.center+Vector3.Scale(b.extents,new Vector3((i&1)==0?-1:1,(i&2)==0?-1:1,(i&4)==0?-1:1))).ToArray();
                if(points.Min(q=>Vector3.Distance(eye,q))>=tipRange)continue;
                var part=Box(points);
                Assert.False(part.Overlaps(tipBox),$"{label}: the pump's {r.name} ({part}) covers the tip ({tipBox})");
            }
            var hud=game.RimHud;Assert.True(hud && hud.BellVisible,"The bell hangs in Plan");
            var bellPoints=hud.Bell.GetComponentsInChildren<Renderer>().Where(r=>r.enabled && r.gameObject.activeInHierarchy).SelectMany(r=>{var b=r.bounds;
                return Enumerable.Range(0,8).Select(i=>b.center+Vector3.Scale(b.extents,new Vector3((i&1)==0?-1:1,(i&2)==0?-1:1,(i&4)==0?-1:1)));});
            var bellBox=Box(bellPoints);
            Assert.False(tipBox.Overlaps(bellBox),$"{label}: the tip ({tipBox}) covers the bell ({bellBox})");
            float gap=Mathf.Max(bellBox.xMin-tipBox.xMax,tipBox.xMin-bellBox.xMax,bellBox.yMin-tipBox.yMax,tipBox.yMin-bellBox.yMax);
            numbers.Add($"{label}: tip {tip.Size.x*100:0.0}x{tip.Size.y*100:0.0} cm at {distance:0.00} m, raised {tip.Clearance*100:0.0} cm over the pump, prompt letters {letters:0.00} deg; view box yaw {tipBox.xMin:0.0}..{tipBox.xMax:0.0} pitch {tipBox.yMin:0.0}..{tipBox.yMax:0.0}; bell yaw {bellBox.xMin:0.0}..{bellBox.xMax:0.0} pitch {bellBox.yMin:0.0}..{bellBox.yMax:0.0}; clear by {gap:0.0} deg");
        }
        IEnumerator Localize(string code)
        {
            yield return LocalizationSettings.InitializationOperation;
            LocalizationSettings.SelectedLocale=LocalizationSettings.AvailableLocales.GetLocale(code);
            var adapter=game.GetComponent<EmberdeepLocalizedText>();float until=Time.realtimeSinceStartup+10;
            while((!adapter.Ready || adapter.LocaleCode!=code) && Time.realtimeSinceStartup<until)yield return null;
            Assert.True(adapter.Ready);for(int i=0;i<3;i++)yield return null;adapter.RefreshLabels();yield return null;yield return null;
        }
    }
}
