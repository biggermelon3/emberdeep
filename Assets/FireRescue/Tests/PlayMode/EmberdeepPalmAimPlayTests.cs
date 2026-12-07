using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace FireRescue.Tests
{
    // Owner 2026-12-03 (LoopSpec §3.2, §3.7, §4.6) on the real fireground, flat and Tilted boards (EmberdeepPlayArea):
    //  - goddess water is not blocked by trees: the palm ray lands on the board, and the stream waters every tree and sheep
    //    it flies through on the way, then splashes where it lands;
    //  - the preview (FireRescueGame.PreviewPalmShot / SolvePalmShot) is exactly what the spray does: every shot is flown as
    //    a real jet packet (the game's water targets and bodies) and the watered trees and sheep must match;
    //  - no aim rings are drawn round trees or sheep;
    //  - a burning sheep carries the trees' flame pin, its bar = Health.
    // From the seated eye, for every tree of a few levels, an open water palm points its palm normal at the visible root,
    // mid-trunk, crown and upper crown (the side facing the player); burning sheep get the same at their feet, body and
    // flames. Points hidden from the eye behind another tree are reported apart. Writes Logs/EmberdeepPalmAim/*.txt.
    public sealed class EmberdeepPalmAimPlayTests
    {
        const string Folder="Logs/EmberdeepPalmAim";
        static readonly string[] Kinds={"root","trunk","crown","crown top"};
        static readonly string[] SheepKinds={"feet","body","flames"};
        // Water-hand (left) palm positions from the eye: right, up, ahead along the board's flat heading (m).
        static readonly Vector3[] Palms={new(-.10f,-.20f,.22f),new(-.06f,-.15f,.32f),new(-.14f,-.10f,.16f)};
        static readonly string[] PalmNames={"low","reach","high"};
        // *measured 2026-12-03* (Logs/EmberdeepPalmAim/report.txt): a root aim lands at the root, so its splash always
        // reaches the tree unless a cabin or tower sphere in the way takes the water. Feet aims at a burning sheep likewise.
        const float RootShare=.97f,FeetShare=.97f;
        bool hadHand,hadTilt;int savedHand,savedTilt;

        [SetUp] public void Setup()
        {
            hadHand=PlayerPrefs.HasKey(EmberdeepWaterHand.PrefsKey);savedHand=PlayerPrefs.GetInt(EmberdeepWaterHand.PrefsKey,0);
            hadTilt=PlayerPrefs.HasKey(EmberdeepPlayArea.TiltedKey);savedTilt=PlayerPrefs.GetInt(EmberdeepPlayArea.TiltedKey,0);
            EmberdeepWaterHand.Set(true);
        }
        [TearDown] public void Cleanup()
        {
            if(hadHand)PlayerPrefs.SetInt(EmberdeepWaterHand.PrefsKey,savedHand);else PlayerPrefs.DeleteKey(EmberdeepWaterHand.PrefsKey);
            if(hadTilt)PlayerPrefs.SetInt(EmberdeepPlayArea.TiltedKey,savedTilt);else PlayerPrefs.DeleteKey(EmberdeepPlayArea.TiltedKey);
            EmberdeepWaterHand.Reload();EmberdeepPlayArea.Reload();EmberdeepSession.NewExpedition();
        }
        static SortedSet<int> Stages=>new SortedSet<int>{1,EmberdeepLevels.Count/2,EmberdeepLevels.Count-2,EmberdeepLevels.Count-1};
        static IEnumerator Enter(int stage)
        {
            EmberdeepSession.NewExpedition();var run=EmberdeepSession.Run;
            typeof(FireRun).GetProperty("Stage").SetValue(run,stage);Assert.IsTrue(run.StartStage(true));
            yield return SceneManager.LoadSceneAsync(EmberdeepSession.FireScene);yield return null;yield return null;
            var game=Object.FindFirstObjectByType<FireRescueGame>();Assert.NotNull(game);Assert.AreSame(run,game.Run);
            game.SendMessage("OnApplicationFocus",true);
            EmberdeepTestFlow.StartPrepared(run);game.Refresh();yield return null;yield return null;
            Assert.AreEqual(FirePhase.Fighting,run.Phase);
        }
        static FireRescueGame Game=>Object.FindFirstObjectByType<FireRescueGame>();

        public struct Tally {public int Shots,NoAim,Hidden,HiddenWet,Visible,VisibleWet,Crossings,Mismatch,OnCabin;}
        [UnityTest] public IEnumerator TheStreamWatersWhatItFliesThroughAndThePreviewIsTheSpray()
        {
            Directory.CreateDirectory(Folder);var log=new StringBuilder();var totals=new SortedDictionary<string,Tally>(System.StringComparer.Ordinal);
            foreach(bool tilted in new[]{false,true})
            {
                PlayerPrefs.SetInt(EmberdeepPlayArea.TiltedKey,tilted?1:0);EmberdeepPlayArea.Reload();
                foreach(int stage in Stages)
                {
                    yield return Enter(stage);var game=Game;
                    log.AppendLine($"== {(tilted?"tilted":"flat")} stage {stage} ({game.Run.StageName}): {game.Run.Trees.Length} trees");
                    MeasureTrees(game,log,totals,tilted?"tilted":"flat");
                    game.ReturnToMenu();yield return Wait(.3f);
                }
            }
            var summary=new StringBuilder("== tree aims (visible points; hidden in brackets). wet = the aimed tree takes the water; crossed = the stream flies through at least one tree\n");
            var failures=new StringBuilder();int mismatches=0;
            foreach(var pair in totals)
            {
                var t=pair.Value;mismatches+=t.Mismatch;
                summary.AppendLine(string.Format(CultureInfo.InvariantCulture,"{0,-18} wet {1,3}/{2,3} ({3:P0})  [hidden {4}/{5}]  crossed {6,3}  no-aim {7}  on cabin/tower {8}  preview!=spray {9}",
                    pair.Key,t.VisibleWet,t.Visible,t.Visible>0?t.VisibleWet/(float)t.Visible:1,t.HiddenWet,t.Hidden,t.Crossings,t.NoAim,t.OnCabin,t.Mismatch));
                if(pair.Key.EndsWith(" root") && t.VisibleWet<RootShare*t.Visible)failures.AppendLine($"{pair.Key}: root aims water the tree {t.VisibleWet}/{t.Visible}");
            }
            if(mismatches>0)failures.AppendLine($"{mismatches} shots where the preview and the spray differ");
            log.Insert(0,summary+"\n");
            File.WriteAllText(Folder+"/report.txt",log.ToString());Debug.Log("[EmberdeepPalmAim]\n"+summary);
            Assert.IsEmpty(failures.ToString(),"Ground stream:\n"+summary);
        }
        static void MeasureTrees(FireRescueGame game,StringBuilder log,IDictionary<string,Tally> totals,string board)
        {
            var arena=game.Arena;var run=game.Run;var eye=game.Player.ViewCamera.transform.position;
            var profiles=Profiles(game);
            var flat=Vector3.ProjectOnPlane(arena.forward,Vector3.up).normalized;var right=Vector3.Cross(Vector3.up,flat);
            var reached=new List<int>();var sheep=new List<int>();var flownTrees=new List<int>();var flownSheep=new List<int>();var eyeLocal=arena.InverseTransformPoint(eye);
            for(int pose=0;pose<Palms.Length;pose++)
            {
                var palm=eye+right*Palms[pose].x+Vector3.up*Palms[pose].y+flat*Palms[pose].z;var palmLocal=arena.InverseTransformPoint(palm);
                for(int i=0;i<run.Trees.Length;i++)
                {
                    if(run.Trees[i].State==TreeState.Cleared)continue;
                    var pr=profiles[i];var toward=new Vector3(palmLocal.x-pr.Base.x,0,palmLocal.z-pr.Base.z).normalized;
                    for(int k=0;k<Kinds.Length;k++)
                    {
                        var local=pr.Base+k switch
                        {
                            0=>toward*pr.TrunkRadius*.8f+Vector3.up*.04f,
                            1=>toward*Mathf.Min(.12f,pr.TrunkRadius)+Vector3.up*pr.CrownLow*.5f,
                            2=>toward*pr.CrownRadius*.75f+Vector3.up*(pr.CrownLow+pr.Top)*.5f,
                            _=>toward*pr.CrownRadius*.45f+Vector3.up*Mathf.Lerp(pr.CrownLow,pr.Top,.8f),
                        };
                        bool hidden=Hidden(profiles,i,eyeLocal,local);
                        string key=$"{board} {Kinds[k]}";totals.TryGetValue(key,out var t);t.Shots++;
                        bool aiming=game.PreviewPalmShot(Aim(palm,arena.TransformPoint(local)),reached,out var shot,sheep);
                        if(!aiming){t.NoAim++;totals[key]=t;continue;}
                        OnTheGround(run,arena.InverseTransformPoint(shot.Target),"the aim is a point on the board");
                        bool wet=shot.Hit && reached.Contains(i);if(shot.Crossed>0)t.Crossings++;
                        if(shot.Hit && shot.ImpactTarget>=run.Trees.Length && shot.ImpactTarget<run.SheepTarget(0))t.OnCabin++;
                        if(hidden){t.Hidden++;if(wet)t.HiddenWet++;}
                        else
                        {
                            t.Visible++;if(wet)t.VisibleWet++;
                            else if(k==0)log.AppendLine(string.Format(CultureInfo.InvariantCulture,"  {0} palm, tree {1} root: lands {2} on target {3}, waters [{4}]",
                                PalmNames[pose],i,shot.Hit?arena.InverseTransformPoint(shot.Impact).ToString("F2"):"nowhere",shot.ImpactTarget,string.Join(",",reached)));
                        }
                        bool landed=Fly(game,shot,flownTrees,flownSheep);
                        if(landed!=shot.Hit || !Same(reached,flownTrees) || !Same(sheep,flownSheep))
                        {
                            t.Mismatch++;
                            log.AppendLine($"  MISMATCH {PalmNames[pose]} palm, tree {i} {Kinds[k]}: preview {(shot.Hit?"lands":"none")} [{string.Join(",",reached)}] sheep [{string.Join(",",sheep)}], spray {(landed?"lands":"none")} [{string.Join(",",flownTrees)}] sheep [{string.Join(",",flownSheep)}]");
                        }
                        totals[key]=t;
                    }
                }
            }
        }

        public struct SheepTally {public int Shots,Hidden,HiddenWet,Visible,VisibleWet,NoAim,Crossed,Mismatch;}
        // A burning sheep at each gap behind a front-row tree (straight behind it and .35 to either side) and at each of the
        // level's homes behind the back row. The palm points at the ground at its feet (toward the palm), at its body and at
        // its flames; the ray goes on to the board. A shot counts when the stream puts it out (flies through it, or splashes
        // within FireRun.WaterReachesSheep). Writes Logs/EmberdeepPalmAim/sheep-report.txt.
        [UnityTest] public IEnumerator BurningSheepGoOutWhenTheStreamLandsAtTheirFeetOrFliesThroughThem()
        {
            Directory.CreateDirectory(Folder);var log=new StringBuilder();var totals=new SortedDictionary<string,SheepTally>(System.StringComparer.Ordinal);
            foreach(bool tilted in new[]{false,true})
            {
                PlayerPrefs.SetInt(EmberdeepPlayArea.TiltedKey,tilted?1:0);EmberdeepPlayArea.Reload();
                foreach(int stage in Stages)
                {
                    yield return Enter(stage);var game=Game;Assert.Greater(game.Run.Animals.Length,0);
                    log.AppendLine($"== {(tilted?"tilted":"flat")} stage {stage} ({game.Run.StageName}): {game.Run.Trees.Length} trees, {game.Run.Animals.Length} sheep");
                    MeasureSheep(game,log,totals,tilted?"tilted":"flat");
                    game.ReturnToMenu();yield return Wait(.3f);
                }
            }
            var summary=new StringBuilder("== burning sheep (visible points; hidden in brackets). wet = put out\n");var failures=new StringBuilder();
            foreach(var pair in totals)
            {
                var t=pair.Value;
                summary.AppendLine(string.Format(CultureInfo.InvariantCulture,"{0,-18} wet {1,3}/{2,3} ({3:P0})  [hidden {4}/{5}]  through it {6,3}  no-aim {7}  preview!=spray {8}",
                    pair.Key,t.VisibleWet,t.Visible,t.Visible>0?t.VisibleWet/(float)t.Visible:1,t.HiddenWet,t.Hidden,t.Crossed,t.NoAim,t.Mismatch));
                if(pair.Key.EndsWith(" feet") && t.VisibleWet<FeetShare*t.Visible)failures.AppendLine($"{pair.Key}: feet aims put it out {t.VisibleWet}/{t.Visible}");
                if(t.Mismatch>0)failures.AppendLine($"{pair.Key}: {t.Mismatch} preview/spray mismatches");
            }
            log.Insert(0,summary+"\n");
            File.WriteAllText(Folder+"/sheep-report.txt",log.ToString());Debug.Log("[EmberdeepPalmAim sheep]\n"+summary);
            Assert.IsEmpty(failures.ToString(),"Burning sheep:\n"+summary);
        }
        static void MeasureSheep(FireRescueGame game,StringBuilder log,IDictionary<string,SheepTally> totals,string board)
        {
            var arena=game.Arena;var run=game.Run;var eye=game.Player.ViewCamera.transform.position;
            var profiles=Profiles(game);
            var flat=Vector3.ProjectOnPlane(arena.forward,Vector3.up).normalized;var right=Vector3.Cross(Vector3.up,flat);
            var eyeLocal=arena.InverseTransformPoint(eye);var reached=new List<int>();var sheepReached=new List<int>();var flownTrees=new List<int>();var flownSheep=new List<int>();var passed=new List<int>();
            float front=float.MaxValue;foreach(var tr in run.Trees)if(tr.State!=TreeState.Cleared)front=Mathf.Min(front,tr.Position.z);
            var spots=new List<(string Name,Vector3 At)>();
            for(int i=0;i<run.Trees.Length;i++)
            {
                if(run.Trees[i].State==TreeState.Cleared || run.Trees[i].Position.z>front+.5f)continue;
                foreach(float dx in new[]{-.35f,0,.35f})spots.Add(("gap",run.OnSheepGround(new Vector3(run.Trees[i].Position.x+dx,0,run.Trees[i].Position.z+.62f))));
            }
            // Sheep stand on their tile's ground (heights, 2026-12-05), as FireRun puts them.
            foreach(var a in run.Animals)spots.Add(("home",run.OnSheepGround(new Vector3(a.Home.x,0,a.Home.z))));
            var saved=new (Vector3 Position,bool OnFire,AnimalState State,int HeldBy)[run.Animals.Length];
            for(int j=0;j<saved.Length;j++){var a=run.Animals[j];saved[j]=(a.Position,a.OnFire,a.State,a.HeldBy);a.OnFire=false;a.Position=a.Home;}
            var sheep=run.Animals[0];
            try
            {
                foreach(var spot in spots)
                {
                    sheep.Position=spot.At;sheep.OnFire=true;sheep.State=AnimalState.Waiting;sheep.HeldBy=-1;
                    for(int pose=0;pose<Palms.Length;pose++)
                    {
                        var palm=eye+right*Palms[pose].x+Vector3.up*Palms[pose].y+flat*Palms[pose].z;var palmLocal=arena.InverseTransformPoint(palm);
                        var toward=new Vector3(palmLocal.x-spot.At.x,0,palmLocal.z-spot.At.z).normalized;
                        var feet=spot.At+toward*.2f;feet.y=run.GroundAt(feet.x,feet.z); // the tile top in front of it
                        var aims=new[]{feet,spot.At+toward*.15f+Vector3.up*.35f,spot.At+Vector3.up*.85f};
                        for(int k=0;k<aims.Length;k++)
                        {
                            string key=$"{board} {SheepKinds[k]}";totals.TryGetValue(key,out var t);t.Shots++;
                            bool hidden=Hidden(profiles,-1,eyeLocal,aims[k]);
                            bool aiming=game.PreviewPalmShot(Aim(palm,arena.TransformPoint(aims[k])),reached,out var shot,sheepReached);
                            if(!aiming){t.NoAim++;totals[key]=t;continue;}
                            bool wet=sheepReached.Contains(0);
                            // A cabin or tower in the line of fire stops the water (solid), as a tree hides it: on raised tiles
                            // (heights, 2026-12-05) a cabin can stand between the palm and a sheep's feet behind it.
                            if(!wet && shot.Hit && shot.ImpactTarget>=run.Trees.Length && shot.ImpactTarget<run.SheepTarget(0))hidden=true;
                            if(hidden){t.Hidden++;if(wet)t.HiddenWet++;}
                            else
                            {
                                t.Visible++;if(wet)t.VisibleWet++;
                                else if(k==0)log.AppendLine(string.Format(CultureInfo.InvariantCulture,"  {0} palm, {1} ({2:F2},{3:F2}) feet: lands {4} on target {5}",
                                    PalmNames[pose],spot.Name,spot.At.x,spot.At.z,shot.Hit?arena.InverseTransformPoint(shot.Impact).ToString("F2"):"nowhere",shot.ImpactTarget));
                            }
                            bool landed=Fly(game,shot,flownTrees,flownSheep,passed);
                            if(passed.Contains(run.SheepTarget(0)))t.Crossed++;
                            if(landed!=shot.Hit || !Same(reached,flownTrees) || !Same(sheepReached,flownSheep))
                            {
                                t.Mismatch++;
                                log.AppendLine($"  MISMATCH {PalmNames[pose]} palm, {spot.Name} {SheepKinds[k]}: preview [{string.Join(",",reached)}] sheep [{string.Join(",",sheepReached)}], spray [{string.Join(",",flownTrees)}] sheep [{string.Join(",",flownSheep)}]");
                            }
                            totals[key]=t;
                        }
                    }
                }
            }
            finally{for(int j=0;j<saved.Length;j++){var a=run.Animals[j];(a.Position,a.OnFire,a.State,a.HeldBy)=saved[j];}}
        }

        // EmberdeepPalmAim.Typical stands in for the measured crowns where there is no view (the level bot): it must stay
        // near the art. Logs the mean over every tree view of the six levels.
        [UnityTest] public IEnumerator TreeShapesMatchTheTypicalCrown()
        {
            float low=0,top=0,radius=0;int n=0;var sb=new StringBuilder();
            for(int stage=0;stage<EmberdeepLevels.Count;stage++)
            {
                yield return Enter(stage);var game=Game;var shapes=game.PalmAim;
                for(int i=0;i<shapes.Count;i++){var v=shapes[i];if(!v.Measured)continue;low+=v.CrownLow;top+=v.Top;radius+=v.CrownRadius;n++;
                    sb.AppendLine(string.Format(CultureInfo.InvariantCulture,"stage {0} tree {1}: crown {2:F2}-{3:F2} r {4:F2}",stage,i,v.CrownLow,v.Top,v.CrownRadius));}
                game.ReturnToMenu();yield return Wait(.3f);
            }
            Assert.Greater(n,0);low/=n;top/=n;radius/=n;
            var typical=EmberdeepPalmAim.Typical;
            string line=string.Format(CultureInfo.InvariantCulture,"mean of {0} views: crown {1:F2}-{2:F2} r {3:F2}; Typical {4:F2}-{5:F2} r {6:F2}",n,low,top,radius,typical.CrownLow,typical.Top,typical.CrownRadius);
            Directory.CreateDirectory(Folder);File.WriteAllText(Folder+"/tree-shapes.txt",line+"\n"+sb);Debug.Log("[EmberdeepPalmAim shapes] "+line);
            // Top within .2, radius within .1: since the tree looks and cs:457's painted levels, the sight, cabin and token rules
            // cut more crowns (mean 2.20 x .74 against Typical's 2.35 x .82); the bot flies real crowns now, Typical only backs
            // BotTypicalCrowns and Off.
            Assert.AreEqual(low,typical.CrownLow,.12f,line);Assert.AreEqual(top,typical.Top,.2f,line);Assert.AreEqual(radius,typical.CrownRadius,.1f,line);
        }

        // Item 5: the aim draws only the arc and the landing marker, plus (round 2, item 18) a ground mark on the tile under
        // each tree and burning sheep the shot waters. Desktop pointer at every burning tree's crown and root and at a burning
        // sheep: every vertex of the aim mesh lies on the arc's ribbon, flat round the landing point or flat in a ground mark;
        // none rings a crown or a sheep, and the marks are exactly the shot's list.
        [UnityTest] public IEnumerator NoAimRingIsEverDrawn()
        {
            var mouse=InputSystem.AddDevice<Mouse>();
            var background=InputSystem.settings.backgroundBehavior;var editor=InputSystem.settings.editorInputBehaviorInPlayMode;
            InputSystem.settings.backgroundBehavior=InputSettings.BackgroundBehavior.IgnoreFocus;
            InputSystem.settings.editorInputBehaviorInPlayMode=InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            try
            {
                yield return Enter(EmberdeepLevels.Count-1);var game=Game;var run=game.Run;var arena=game.Arena;var camera=game.Player.ViewCamera;
                for(int i=0;i<run.Trees.Length;i+=3)if(run.Trees[i].State==TreeState.Safe){run.Trees[i].State=TreeState.Burning;run.Trees[i].Heat=80;}
                var a=run.Animals[0];a.OnFire=true;a.State=AnimalState.Waiting;a.Health=1;
                var points=new List<Vector3>();
                for(int i=0;i<run.Trees.Length;i++)if(run.Trees[i].State==TreeState.Burning)
                {points.Add(run.Trees[i].Position+Vector3.up*.6f);points.Add(run.Trees[i].Position-Vector3.up*FireRun.TrunkColumn);}
                points.Add(a.Position+Vector3.up*.3f);
                int checkedAims=0,marked=0;
                foreach(var p in points)
                {
                    var screen=camera.WorldToScreenPoint(arena.TransformPoint(p));if(screen.z<=0)continue;
                    for(int f=0;f<3;f++){InputSystem.QueueStateEvent(mouse,new MouseState{position=new Vector2(screen.x,screen.y)});yield return null;}
                    var vfx=game.AimVfx;if(!vfx.GetComponent<Renderer>().enabled)continue;
                    OnTheGround(game.Run,arena.InverseTransformPoint(game.LastPalmShot.Target),"the desktop aim is a point on the board too");
                    Assert.True(vfx.LastHasImpact,$"no landing for the aim at {p} (board), target {arena.InverseTransformPoint(game.LastPalmShot.Target)}, screen {screen} of {Screen.width}x{Screen.height}, eye {arena.InverseTransformPoint(camera.transform.position)}, range {run.MagicRange}");
                    Assert.That(Unexplained(vfx,arena),Is.Zero,"aim geometry beyond the arc, the landing and the ground marks (an aim ring)");
                    marked+=MarksMatchTheShot(game);
                    checkedAims++;
                }
                Assert.GreaterOrEqual(checkedAims,points.Count/2,"most aims drew");
                Assert.Greater(marked,0,"some shots marked what they water");
            }
            finally
            {
                InputSystem.RemoveDevice(mouse);InputSystem.settings.backgroundBehavior=background;InputSystem.settings.editorInputBehaviorInPlayMode=editor;
            }
        }
        // Round 2 (item 18): the aim's ground marks are exactly the shot's list (SolvePalmShot: the trees and burning sheep it
        // waters), one per tile, each flat on its tile's top (never at crown height), and each watered trunk / sheep stands
        // inside its mark's tile. Returns the number of marks.
        public static int MarksMatchTheShot(FireRescueGame game)
        {
            var run=game.Run;var arena=game.Arena;var vfx=game.AimVfx;var board=run.Board;
            var tiles=new HashSet<int>();var free=new List<Vector3>();
            foreach(int i in game.AimTrees){var p=run.Trees[i].Position;int t=board.TileAt(p.x,p.z);if(t<0)free.Add(p);else tiles.Add(t);}
            foreach(int i in game.AimSheep){var p=run.Animals[i].Position;int t=board.TileAt(p.x,p.z);if(t<0)free.Add(p);else tiles.Add(t);}
            Assert.AreEqual(tiles.Count+free.Count,vfx.LastMarkCount,"one ground mark per watered tile");
            foreach(var m in vfx.LastMarks)
            {
                var c=arena.InverseTransformPoint(m.Center);int t=board.TileAt(c.x,c.z);
                Assert.True(t>=0 && tiles.Contains(t) || free.Exists(f=>new Vector2(f.x-c.x,f.z-c.z).magnitude<.01f),$"a mark at {c} marks nothing the shot waters");
                if(t>=0)
                {
                    var tile=board.Tiles[t];
                    Assert.AreEqual(tile.Lift+EmberdeepHexTileView.TopOf(tile.Kind,tile.Border),c.y,.002f,"the mark lies on its tile's top");
                    Assert.AreEqual(0,new Vector2(tile.Position.x-c.x,tile.Position.z-c.z).magnitude,.002f,"centred on its tile");
                }
                Assert.Less(c.y,EmberdeepPalmAim.Typical.CrownLow*.5f,"a ground mark, not a crown ring");
            }
            return vfx.LastMarkCount;
        }
        // Aim-mesh vertices that are neither on the arc's ribbon (+ its motes), nor flat round the landing point, nor flat
        // inside one of the ground marks.
        public static int Unexplained(EmberdeepPalmAimVfx vfx,Transform arena)
        {
            var mesh=vfx.AimMesh;var toWorld=vfx.transform.localToWorldMatrix;var arc=vfx.LastArc;
            float ribbon=EmberdeepWaterTuning.ArcWidth*1.25f+.0075f;
            float landing=EmberdeepWaterTuning.ImpactMarkerRadius*1.15f*2.5f+.0014f+.002f;
            int bad=0;
            foreach(var local in mesh.vertices)
            {
                var v=toWorld.MultiplyPoint3x4(local);
                var off=v-vfx.LastImpact;
                if(vfx.LastHasImpact && off.magnitude<=landing)continue;
                bool onMark=false;
                foreach(var m in vfx.LastMarks)
                {
                    var d=v-m.Center;float lift=Vector3.Dot(d,arena.up);
                    if(lift>=-.0005f && lift<=EmberdeepPalmAimVfx.MarkLift+.0005f && Vector3.ProjectOnPlane(d,arena.up).magnitude<=m.Right.magnitude+.0005f){onMark=true;break;}
                }
                if(onMark)continue;
                float near=float.MaxValue;
                for(int i=0;i+1<arc.Count;i++){var s=arc[i+1]-arc[i];float u=s.sqrMagnitude>1e-12f?Mathf.Clamp01(Vector3.Dot(v-arc[i],s)/s.sqrMagnitude):0;near=Mathf.Min(near,Vector3.Distance(v,arc[i]+s*u));}
                if(near<=ribbon)continue;
                bad++;
            }
            return bad;
        }

        // Item 3: a burning sheep carries the trees' flame pin, in the same mesh; its bar is its Health and it runs with it.
        [UnityTest] public IEnumerator ABurningSheepShowsAPinWhoseBarFallsWithHealth()
        {
            yield return Enter(1);var game=Game;var run=game.Run;var readout=game.TreeReadout;Assert.NotNull(readout);
            var keep=-1;for(int i=0;i<run.Trees.Length;i++)if(run.Trees[i].State==TreeState.Burning){if(keep<0)keep=i;else{run.Trees[i].State=TreeState.Safe;run.Trees[i].Heat=0;}}
            Assert.GreaterOrEqual(keep,0,"one tree burns (the fight stays on)");
            var a=run.Animals[0];a.OnFire=true;a.State=AnimalState.Waiting;a.HeldBy=-1;a.Health=.9f;
            yield return null;yield return null;
            Assert.AreEqual(1,readout.SheepPins,"one pin over the burning sheep");Assert.AreEqual(run.Burning,readout.Markers,"the trees keep theirs");
            Assert.AreEqual(a.Health,readout.SheepBarOf(0),.002f,"its bar is its health");
            Assert.AreEqual(1,readout.GetComponentsInChildren<MeshRenderer>().Length,"one mesh, one draw");
            float before=a.Health;a.Health=.4f;yield return null;
            Assert.AreEqual(a.Health,readout.SheepBarOf(0),.002f);Assert.Less(readout.SheepBarOf(0),before,"the bar falls with Health");
            // It runs with the sheep: only the sheep's pin left, the mesh stands over it.
            run.Trees[keep].Heat=100;var filter=readout.GetComponentInChildren<MeshFilter>();
            readout.SetTop(keep,-1000); // tree pin far below the board: the bounds above the sheep are its own pin
            // Tree looks (2026-12-06): the forecast ring over the next tree to catch, sized by that tree's own crown, can pass
            // through the column over the sheep's home (WELL HOLLOW: tree 6's ring, 2 units up). No tree is left to catch, so
            // only the sheep's pin stands there.
            for(int i=0;i<run.Trees.Length;i++)if(i!=keep && run.Trees[i].State==TreeState.Safe)run.Trees[i].State=TreeState.Saved;
            run.InvalidateForecast();yield return null;yield return null;
            Assert.Zero(readout.Rings,"no forecast ring near the sheep");
            var up=game.Arena.up;var view=game.Player.ViewCamera.transform;
            foreach(var dx in new[]{0f,.3f})
            {
                a.Position=new Vector3(a.Home.x+dx,0,a.Home.z);yield return null;
                var at=game.Arena.TransformPoint(a.Position);var pin=Vector3.zero;int n=0;
                var foot=new List<Vector3>();
                foreach(var local in filter.sharedMesh.vertices)
                {
                    var off=filter.transform.TransformPoint(local)-at;
                    if(Vector3.ProjectOnPlane(off,up).magnitude<.045f && Vector3.Dot(off,up)>EmberdeepPalmAim.SheepTop*game.Arena.lossyScale.y){pin+=off;n++;foot.Add(off);}
                }
                Assert.GreaterOrEqual(n,40,"the pin (bar + flame) stands over the sheep, above its flames");
                // The pin faces the camera, so it rises along the view's up, which leans off the board's up by the view's
                // pitch (and the board's tilt): its vertices' mean drifts toward the eye in the board's plane (~1.3 cm flat,
                // ~1.9 cm tilted). Centred = across the view, and its foot (the bar's bottom edge, its two lowest vertices)
                // right over the sheep.
                var across=Vector3.ProjectOnPlane(view.right,up).normalized;
                Assert.Less(Mathf.Abs(Vector3.Dot(pin/n,across)),.01f,"centred on it across the view, wherever it runs");
                foot.Sort((p,q)=>Vector3.Dot(p,up).CompareTo(Vector3.Dot(q,up)));
                Assert.Less(Vector3.ProjectOnPlane((foot[0]+foot[1])*.5f,up).magnitude,.005f,"its foot stands over it, wherever it runs");
            }
            a.OnFire=false;yield return null;
            Assert.Zero(readout.SheepPins,"out: no pin");Assert.AreEqual(-1,readout.SheepBarOf(0));
            a.OnFire=true;a.Health=.001f;float until=Time.realtimeSinceStartup+1.5f;
            while(a.State!=AnimalState.Lost && Time.realtimeSinceStartup<until){run.Tick(.05f,false);yield return null;}
            Assert.AreEqual(AnimalState.Lost,a.State,"Health 0: lost");yield return null;
            Assert.Zero(readout.SheepPins,"a lost sheep has no pin");
        }

        // A real jet packet along the shot (the game's water targets and bodies), applied as FireRescueGame.OnWaterImpact
        // hands water to FireRun: the trees and burning sheep it would water, sorted. False: it never lands.
        // passed (optional): every water target the packet flew through, in order.
        // On the board's ground (heights, 2026-12-05): never above the tile top there, and no deeper than the step a ray can
        // meet on a raised tile's side.
        static void OnTheGround(FireRun run,Vector3 local,string what)
        {
            float ground=run.GroundAt(local.x,local.z);
            Assert.LessOrEqual(local.y,ground+.002f,what+" (not over the tile)");
            Assert.GreaterOrEqual(local.y,ground-EmberdeepHexBoard.Step*2-EmberdeepHexBoard.BackRise,what+" (not under the tile)");
        }
        static bool Fly(FireRescueGame game,FireRescueGame.PalmShot shot,List<int> trees,List<int> sheep,List<int> passed=null)
        {
            trees.Clear();sheep.Clear();passed?.Clear();var run=game.Run;var arena=game.Arena;int sheepBase=run.SheepTarget(0);bool landed=false;
            var jet=new WaterJet{Bodies=game.WaterBodies,Ground=run.Board};var targets=game.WaterTargets;
            void On(WaterJet.Impact h)
            {
                if(h.Passing)
                {
                    passed?.Add(h.Tree);
                    if(h.Tree<run.Trees.Length){if(Waterable(run.Trees[h.Tree]))trees.Add(h.Tree);}
                    else if(h.Tree>=sheepBase && h.Tree-sheepBase<run.Animals.Length && FireRun.CanDouseSheep(run.Animals[h.Tree-sheepBase]))sheep.Add(h.Tree-sheepBase);
                    return;
                }
                landed=true;
                if(h.Tree>=run.Trees.Length && h.Tree<sheepBase)return; // a cabin or a tower takes it alone
                var local=arena.InverseTransformPoint(h.Point);
                for(int i=0;i<run.Trees.Length;i++)if(!h.Watered.Has(i) && Waterable(run.Trees[i]) && FireRun.WaterReaches(run.Trees[i],local,run.MagicRadius,true))trees.Add(i);
                for(int i=0;i<run.Animals.Length;i++)if(!h.Watered.Has(sheepBase+i) && FireRun.CanDouseSheep(run.Animals[i]) && FireRun.WaterReachesSheep(run.Animals[i],local,run.MagicRadius))sheep.Add(i);
            }
            jet.Emit(1/160f,shot.Origin,shot.Velocity,1,run.MagicRange,arena,targets,On,run.MagicRadius,3,0,FireDelivery.Foam,true);
            for(int f=0;f<200 && jet.Count>0;f++)jet.Step(1/72f,shot.Origin,shot.Velocity,0,run.MagicRange,arena,targets,On,run.MagicRadius,3,0,FireDelivery.Foam,true);
            trees.Sort();sheep.Sort();return landed;
        }
        static bool Waterable(FireRun.Tree tree)=>tree.State!=TreeState.Burnt && tree.State!=TreeState.Cleared;
        static bool Same(List<int> a,List<int> b){if(a.Count!=b.Count)return false;for(int i=0;i<a.Count;i++)if(a[i]!=b[i])return false;return true;}

        // Arena-local visual profile of one tree view: crown = the widest renderer (as EmberdeepTreeReadout).
        public struct Profile {public Vector3 Base;public float CrownLow,Top,CrownRadius,TrunkRadius;}
        static Profile[] Profiles(FireRescueGame game)
        {
            var forest=game.Arena.Find("Incident forest");Assert.NotNull(forest,"tree views");
            var profiles=new Profile[game.Run.Trees.Length];
            for(int i=0;i<profiles.Length;i++)profiles[i]=Visual(game.Arena,forest.Find("Tree "+i));
            return profiles;
        }
        public static Profile Visual(Transform arena,Transform tree)
        {
            var p=new Profile{Base=arena.InverseTransformPoint(tree.position),CrownLow=.4f,Top=2,CrownRadius=.6f,TrunkRadius=.2f};
            float widest=-1;
            foreach(var filter in tree.GetComponentsInChildren<MeshFilter>())
            {
                if(!filter.sharedMesh)continue;var b=filter.sharedMesh.bounds;
                var min=Vector3.one*1e9f;var max=-min;
                for(int c=0;c<8;c++)
                {
                    var corner=b.center+Vector3.Scale(b.extents,new Vector3((c&1)==0?-1:1,(c&2)==0?-1:1,(c&4)==0?-1:1));
                    var local=arena.InverseTransformPoint(filter.transform.TransformPoint(corner))-p.Base;min=Vector3.Min(min,local);max=Vector3.Max(max,local);
                }
                float half=Mathf.Max(max.x-min.x,max.z-min.z)*.5f;
                if(half>widest){widest=half;p.CrownLow=min.y;p.Top=max.y;p.CrownRadius=half;}
            }
            foreach(var filter in tree.GetComponentsInChildren<MeshFilter>())
            {
                if(!filter.sharedMesh)continue;var b=filter.sharedMesh.bounds;var e=Vector3.Scale(b.extents,filter.transform.lossyScale)/arena.lossyScale.x;
                float half=Mathf.Max(e.x,e.z);if(half<widest-.001f)p.TrunkRadius=half;
            }
            return p;
        }
        static FireToolManipulation.Hand Aim(Vector3 palm,Vector3 point)
        {
            var rotation=Quaternion.FromToRotation(Vector3.up,(point-palm).normalized);
            return new FireToolManipulation.Hand{Valid=true,HasGripFrame=true,GripRotation=rotation,Contact=palm,Palm=new Pose(palm,rotation),Closure=0};
        }
        // Eye-to-point segment through another tree's crown or trunk (a little inside their outline).
        static bool Hidden(Profile[] profiles,int self,Vector3 eye,Vector3 point)
        {
            for(int j=0;j<profiles.Length;j++)
            {
                if(j==self)continue;var p=profiles[j];
                for(int s=1;s<40;s++)
                {
                    var at=Vector3.Lerp(eye,point,s/40f)-p.Base;float r=new Vector2(at.x,at.z).magnitude;
                    if(at.y>=p.CrownLow && at.y<=p.Top && r<p.CrownRadius*.85f)return true;
                    if(at.y>=0 && at.y<p.CrownLow && r<p.TrunkRadius*.7f)return true;
                }
            }
            return false;
        }
        static IEnumerator Wait(float seconds){float until=Time.realtimeSinceStartup+seconds;while(Time.realtimeSinceStartup<until)yield return null;}
    }
}
