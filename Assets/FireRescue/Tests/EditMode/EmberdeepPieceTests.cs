using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace FireRescue.Tests
{
    // LoopSpec §5 pieces (workstream L3): per-level tower counts, tower spots (the middles of fuel-free tiles on or beside
    // the field since ember-towers3 2026-12-05; tile corners before, squares before that), placement rules, the tower's
    // auto-rain and tower v2 burn-down, the piece upgrades, and the hand grasp (headset test 3, item 10). The excavator and
    // the plane were cut (2026-11-22) and their code and tests went with tile centres.
    public sealed class EmberdeepPieceTests
    {
        // The run at an incident, in Plan or already fighting. The rules run on the generated grids these tests were
        // written against (EmberdeepLevels.GeneratedGrid via FireRun.LevelOverride; the levels are hand-authored since
        // LV), so retuning a level never moves them. The authored sets are checked on the real levels below.
        static FireRun At(int incident,bool plan=true)
        {
            var run=new FireRun(true);int stage=incident+FireRun.PalmLessons;
            typeof(FireRun).GetProperty("Stage").SetValue(run,stage);run.LevelOverride=EmberdeepLevels.GeneratedGrid(stage);
            Assert.True(run.StartStage(plan));Assert.AreEqual(incident,run.IncidentIndex);return run;
        }
        static FireRun Authored(int incident)
        {
            var run=new FireRun(true);typeof(FireRun).GetProperty("Stage").SetValue(run,incident+FireRun.PalmLessons);
            Assert.True(run.StartStage(true));return run;
        }
        static void Fight(FireRun run){if(run.Phase==FirePhase.Preparing){run.BeginCountdown();for(int i=0;i<31;i++)run.TickPreparation(.1f);}Assert.AreEqual(FirePhase.Fighting,run.Phase);}
        static void Coins(FireRun run,int coins)=>typeof(FireRun).GetProperty("Coins").SetValue(run,coins);
        static IEnumerable<FireRun.Tree> Fuel(FireRun run){for(int c=0;c<run.CellCount;c++)yield return run.Cell(c);}
        static void Calm(FireRun run,float degrees=0,float strength=0)=>run.WindOverride=new FireWindPlan(degrees,strength);
        // Every fuel to Saved (never catches again), so a test lights exactly what it needs.
        static void Quench(FireRun run){foreach(var f in Fuel(run)){f.State=TreeState.Saved;f.Heat=0;f.Wetness=0;}foreach(var a in run.Animals)a.OnFire=false;run.InvalidateForecast();}
        // A clearing ringed by six trees (column 2, row 1), a fire far off at (0,0), one sheep: the tile-centre burn-down tests.
        static FireRun Ring()
        {
            var level=new EmberdeepLevel{Map=new[]{"  S        "," T   T   T ","   T   T   "," T   .   T ","   T   T   "," F   T   T "},
                TreeCatch=10,TreeBurn=60,BurnLimit=8,Par=60,Pieces=new FirePieceSet(2)};
            var run=new FireRun(true);typeof(FireRun).GetProperty("Stage").SetValue(run,1+FireRun.PalmLessons);run.LevelOverride=level;
            Assert.True(run.StartStage(true));return run;
        }
        static float Flat(Vector3 a,Vector3 b)=>new Vector2(a.x-b.x,a.z-b.z).magnitude;

        [Test] public void EachIncidentHandsOutItsTowersAndOnlyCabinsArePreplaced()
        {
            for(int incident=0;incident<5;incident++)
            {
                var run=Authored(incident);var set=FireRun.PieceSets[incident];
                Assert.AreEqual(set.Towers,run.Pieces.Count(p=>p.Kind==FirePieceKind.Tower),$"incident {incident} towers");
                Assert.AreEqual(run.Pieces.Length,set.Towers,"towers only (the excavator and the plane are cut)");
                Assert.True(run.Pieces.All(p=>!p.Placed),"Everything starts in the tray");
                Assert.False(run.Props.Any(p=>p.Kind==FirePropKind.Reservoir),"No pre-placed reservoirs in the board flow");
            }
            // The authored sets (EmberdeepLevels): pump level none; towers from incident 1. FireRun.PieceSets is the levels' copy.
            for(int incident=0;incident<5;incident++)
                Assert.AreEqual(EmberdeepLevels.For(incident+FireRun.PalmLessons).Pieces,FireRun.PieceSets[incident],"incident "+incident);
            Assert.AreEqual(0,FireRun.PieceSets[0].Towers);Assert.Greater(FireRun.PieceSets[1].Towers,0);
            // Palm lessons share incident 0 but never get pieces; the legacy flow keeps its towers.
            var palm=new FireRun(true);palm.StartStage(true);Assert.True(palm.IsPalmLesson);Assert.IsEmpty(palm.Pieces);Assert.False(palm.HasPieces);
            var legacy=new FireRun();legacy.StartStage();legacy.ApplyWater(Vector3.zero,10000,100);legacy.StartStage();
            Assert.IsEmpty(legacy.Pieces);Assert.True(legacy.Props.Any(p=>p.Kind==FirePropKind.Reservoir));
        }

        // Items 13 + 14 (owner 2026-12-05): a tower stands in the middle of a tile. Round 3 (owner: "a perfectly fine empty
        // tile is red"): any tile with no tree, cabin or water: field clearings, grass, lawn and rock, and the border's lawn and
        // rock tiles whose rain reaches the field (two rings out), not the front apron, not past the edge, not by the vane.
        // Headset check 2026-12-06 ("even if it has no effect"): every border lawn and rock tile on the board, and only the
        // vane's own tile is out.
        [Test] public void SpotsAreTheMiddlesOfTreeFreeTilesOnOrNearTheField()
        {
            foreach(var run in new[]{At(3),Ring(),EmberdeepLevelBot.Load(5)}) // a generated grid, a clearing ringed by trees, STONE FORD (field rocks)
            {
                var board=run.Board;var probe=new Vector2Int[6];int field=0,border=0;
                for(int i=0;i<board.Tiles.Length;i++)
                {
                    var t=board.Tiles[i];int spot=run.SpotOfTile(i);
                    EmberdeepHexBoard.Neighbours(t.Column,t.Row,probe);
                    bool vane=i==board.TileAt(board.VaneAnchor.x,board.VaneAnchor.y);
                    bool want=FireRun.SpotKind(t.Kind) && !t.Apron && !t.OffBoard && !vane;
                    Assert.AreEqual(t.Kind!=HexTileKind.Tree && t.Kind!=HexTileKind.Cabin && t.Kind!=HexTileKind.River,FireRun.SpotKind(t.Kind),t.Kind.ToString());
                    Assert.AreEqual(want,spot>=0,$"{t.Column},{t.Row} {t.Kind} {(t.Border?"border":"field")}");
                    if(spot<0)continue;
                    if(t.Border)border++;else field++;
                    Assert.AreEqual(t.Position.x,run.Spots[spot].x,1e-4f);Assert.AreEqual(t.Position.z,run.Spots[spot].z,1e-4f);
                    Assert.AreEqual(t.Lift,run.Spots[spot].y,1e-5f,"on the tile's top: one tile, one height");
                    Assert.AreEqual(i,run.SpotTile(spot));Assert.AreEqual(spot,run.SpotAt(t.Column,t.Row));
                    // Its neighbours are the field tiles one tile away.
                    foreach(int n in run.SpotNeighbours(spot))Assert.AreEqual(EmberdeepBoardLayout.RowSpacing,Flat(run.Spots[spot],run.Tiles[n].Position),.01f);
                    Assert.AreEqual(probe.Count(q=>{int j=board.Find(q.x,q.y);return j>=0 && !board.Tiles[j].Border;}),run.SpotNeighbours(spot).Length);
                }
                Assert.Greater(border,0,"border tiles beside the field take towers (owner item 13)");
                Assert.True(run.Spots.Select((_,k)=>k).Any(k=>run.SpotNeighbours(k).Length==0 && board.Tiles[run.SpotTile(k)].Border),"and the next ring out (round 3)");
                foreach(var s in run.Spots)foreach(var tree in run.Trees)Assert.Greater(Flat(s,tree.Position),1.1f,"never on a tree's tile");
                TestContext.WriteLine($"{run.StageName}: {run.Spots.Length} spots, {field} in the field, {border} on the border");
            }
            var ring=Ring();int centre=ring.SpotAt(2,1);Assert.GreaterOrEqual(centre,0,"the clearing");Assert.AreEqual(6,ring.SpotNeighbours(centre).Length);
            Assert.True(ring.SpotNeighbours(centre).All(n=>ring.Tiles[n].Kind==HexTileKind.Tree));
            Assert.AreEqual(-1,ring.SpotAt(2,0),"a tree tile is no spot");
            var ford=EmberdeepLevelBot.Load(5);
            Assert.True(ford.Tiles.Where(t=>t.Kind==HexTileKind.Rock).All(t=>ford.SpotAt(t.Column,t.Row)>=0),"field rocks take towers");
            Assert.True(ford.Tiles.Where(t=>t.Kind==HexTileKind.River).All(t=>ford.SpotAt(t.Column,t.Row)<0),"rivers never");
            // The nearest spot of a board point is the tile it lies on, not the next one.
            var any=ring.Spots[centre];Assert.AreEqual(centre,ring.SpotUnder(any+new Vector3(.5f,0,0)));Assert.AreEqual(-1,ring.SpotUnder(any+new Vector3(0,0,.7f)),"on the tree tile behind it");
        }

        // The rain covers its own tile and the 12 nearest, flat (a shower is a column): on every real level, from every spot,
        // every tile of the first two rings (1.15 and 1.99 out) is in it and none of the third (2.30), whatever their heights.
        // Round 3 (2026-12-05): a grass tile takes a tower; the grass under it still burns, and fire on the tower's own tile
        // burns it down like fire next to it (one burner), turns its ghost yellow and refuses a new tower there.
        [Test] public void AGrassTileTakesATowerAndFireOnItsOwnTileBurnsItDown()
        {
            var level=new EmberdeepLevel{Map=new[]{"  S        "," T   T   T ","   T   T   "," T   g   T ","   T   T   "," F   T   T "},
                TreeCatch=10,TreeBurn=60,BurnLimit=8,Par=60,Pieces=new FirePieceSet(2)};
            var run=new FireRun(true);typeof(FireRun).GetProperty("Stage").SetValue(run,1+FireRun.PalmLessons);run.LevelOverride=level;
            Assert.True(run.StartStage(true));
            int spot=run.SpotAt(2,1);Assert.True(run.ValidSpot(spot),"the grass tile is a spot");
            int own=run.SpotField(spot);Assert.GreaterOrEqual(own,0,"a field spot knows its own tile");
            int cell=run.Tiles[own].Cell;Assert.AreEqual(HexTileKind.Grass,run.Tiles[own].Kind);
            Quench(run);foreach(var f in Fuel(run))f.State=TreeState.Safe;run.InvalidateForecast();
            Assert.AreEqual(FirePlaceBlock.None,run.CanPlace(0,spot));Assert.True(run.PlacePiece(0,spot));
            Assert.AreEqual(0,run.BurnersAt(spot));
            run.Cell(cell).State=TreeState.Burning;
            Assert.True(run.SpotBurning(spot),"its own grass burns");Assert.AreEqual(1,run.BurnersAt(spot),"one burner: its own tile");
            Assert.AreEqual(TowerRisk.Doomed,run.TowerRiskAt(spot));
            Assert.AreEqual(FirePlaceBlock.Burning,run.CanPlace(1,spot),"no new tower onto burning grass");
        }
        [Test] public void TheRainCoversItsOwnTileAndTheTwelveNearest()
        {
            Assert.AreEqual(2.1f,EmberdeepPieceTuning.TowerRadius,1e-5f);
            var sb=new System.Text.StringBuilder();
            for(int stage=0;stage<EmberdeepLevels.Count;stage++)
            {
                var level=EmberdeepLevels.For(stage);if(level.Pieces.Towers==0)continue;
                var run=EmberdeepLevelBot.Load(stage);int maxLift=0;
                for(int s=0;s<run.Spots.Length;s++)
                {
                    var rain=run.Spots[s]+Vector3.up*EmberdeepPieceTuning.RainHeight;int inside=0;
                    foreach(var t in run.Board.Tiles)
                    {
                        float flat=Flat(t.Position,rain);bool inRain=FireRun.InRain(rain,new Vector3(t.Position.x,t.Lift+.7f,t.Position.z),run.TowerRadius);
                        Assert.AreEqual(flat<2.1f,inRain,$"stage {stage} spot {s}: a tile {flat:0.00} out");
                        if(inRain)inside++;
                        if(Mathf.Abs(t.Lift-run.Spots[s].y)>.29f && flat<2.1f)maxLift++;
                    }
                    Assert.LessOrEqual(inside,13,"its own tile and the 12 nearest at most (fewer on the board's rim)");
                }
                // And the sim's fuel: every tree and grass patch on those tiles.
                for(int s=0;s<run.Spots.Length;s++)
                {
                    var rain=run.Spots[s]+Vector3.up*EmberdeepPieceTuning.RainHeight;
                    for(int c=0;c<run.CellCount;c++)Assert.AreEqual(Flat(run.Cell(c).Position,rain)<2.1f,FireRun.InRain(rain,run.Cell(c).Position,run.TowerRadius));
                }
                sb.AppendLine($"stage {stage}: {run.Spots.Length} spots, {maxLift} spot-tile pairs two steps apart in height inside the rain");
            }
            TestContext.WriteLine(sb.ToString());
        }

        [Test] public void TowersGoOnFreeSpotsNotBurningOnesAndOnlyLeftoversMoveInTheFight()
        {
            var run=At(3);Calm(run);
            int tower=0,other=1;
            int free=Enumerable.Range(0,run.Spots.Length).First(s=>!run.SpotBurning(s) && !run.SpotTaken(s));
            Assert.AreEqual(FirePlaceBlock.None,run.CanPlace(tower,free));Assert.True(run.PlacePiece(tower,free));
            Assert.AreEqual(FirePlaceBlock.Occupied,run.CanPlace(other,free),"One tower per tile");
            Assert.AreEqual(FirePlaceBlock.NoSpot,run.CanPlace(other,-1));Assert.AreEqual(FirePlaceBlock.NoSpot,run.CanPlace(other,run.Spots.Length));
            // A burning spot: a sheep on fire standing on it. Burning tiles all round never make one (the tile holds no fuel).
            int hot=Enumerable.Range(0,run.Spots.Length).First(s=>s!=free && run.CanPlace(other,s)==FirePlaceBlock.None);
            var sheep=run.Animals[0];var home=sheep.Position;
            foreach(var t in run.Trees){t.State=TreeState.Burning;t.Heat=100;}
            Assert.AreEqual(FirePlaceBlock.None,run.CanPlace(other,hot),"Burning tiles all round: still placeable");
            sheep.Position=run.Spots[hot];sheep.OnFire=true;
            Assert.True(run.SpotBurning(hot));Assert.AreEqual(FirePlaceBlock.Burning,run.CanPlace(other,hot));
            sheep.Position=home;sheep.OnFire=false;Quench(run);
            // An off-grid cabin keeps towers off the tiles round it.
            var cabin=run.Props.First(p=>p.Kind==FirePropKind.Cabin);int cabinSpot=run.NearestSpot(cabin.Position,2);
            if(cabinSpot>=0 && Flat(run.Spots[cabinSpot],cabin.Position)<EmberdeepPieceTuning.CabinKeepOut)Assert.AreEqual(FirePlaceBlock.Occupied,run.CanPlace(other,cabinSpot));
            // Plan: a placed tower can be picked back up and moved.
            Assert.True(run.CanLift(tower));Assert.True(run.LiftPiece(tower));Assert.False(run.Pieces[tower].Placed);Assert.True(run.PlacePiece(tower,free));
            // Fight: the leftover still goes down, a placed one stays put, nothing is lifted.
            Fight(run);
            int spare=Enumerable.Range(0,run.Spots.Length).First(s=>run.CanPlace(other,s)==FirePlaceBlock.None);
            Assert.True(run.PlacePiece(other,spare),"Leftovers are placeable during the fight");
            Assert.AreEqual(FirePlaceBlock.Spent,run.CanPlace(tower,spare==0?1:0));Assert.False(run.CanLift(tower));Assert.False(run.LiftPiece(tower));
            // Not between levels.
            run.ApplyWater(Vector3.zero,10000,100);Assert.AreNotEqual(FirePhase.Fighting,run.Phase);
            Assert.AreEqual(FirePlaceBlock.Phase,run.CanPlace(other,free));
        }

        [Test] public void TowerArrivesFullAndRainsOnceWhenFireComesWithinItsRadius()
        {
            var run=At(2);Calm(run);int tower=0;
            Quench(run);
            // The spot with the most trees in and out of its radius (a border tile beside the field).
            int square=Enumerable.Range(0,run.Spots.Length).OrderByDescending(s=>run.Trees.Count(t=>Flat(t.Position,run.Spots[s])<run.TowerRadius-.2f)).First();
            Assert.True(run.PlacePiece(tower,square));var p=run.Pieces[tower];
            var rain=run.RainPoint(p);Assert.AreEqual(EmberdeepPieceTuning.TowerRadius,run.TowerRadius);
            // Time is stopped in Plan: nothing rains, even with fire next to it.
            var near=run.Trees.Where(t=>Flat(t.Position,rain)<run.TowerRadius-.05f && Flat(t.Position,rain)>1.5f).OrderByDescending(t=>Flat(t.Position,rain)).First();
            var far=run.Trees.Where(t=>Flat(t.Position,rain)>run.TowerRadius+.05f).OrderBy(t=>Flat(t.Position,rain)).First();
            far.State=TreeState.Burning;far.Heat=100;run.InvalidateForecast();
            Fight(run);
            for(int i=0;i<10;i++)run.Tick(.1f,false);
            Assert.False(p.Used,"Fire outside the radius doesn't set it off");Assert.False(p.Raining);
            int rained=0,creaked=0;run.TowerRained+=_=>rained++;run.TowerCreaked+=_=>creaked++;
            near.State=TreeState.Burning;near.Heat=100;run.InvalidateForecast();
            Assert.Zero(run.BurnersAt(square),"The fire is in its radius, not next to it");
            float t0=run.Elapsed;run.Tick(.05f,false);
            // Tower v2: it goes off on its own, creaks through the wind-up, then rains.
            Assert.True(p.Used);Assert.True(p.Winding,"Fire within the radius: the wind-up starts");Assert.False(p.Raining);Assert.AreEqual(1,creaked);Assert.Zero(rained);
            while(p.Winding && run.Elapsed-t0<2)run.Tick(.05f,false);
            Assert.True(p.Raining);Assert.AreEqual(1,rained);
            Assert.AreEqual(EmberdeepPieceTuning.TowerWindUpSeconds,run.Elapsed-t0,.06f,"the rain starts after the wind-up");
            // It arrived full: 4 s of rain, enough to put that tree out and soak it.
            float rainFrom=run.Elapsed;
            for(int i=0;i<120 && p.Raining;i++)run.Tick(.05f,false);
            Assert.False(p.Raining);Assert.AreEqual(EmberdeepPieceTuning.TowerSeconds,run.Elapsed-rainFrom,.06f);
            Assert.AreEqual(EmberdeepPieceTuning.TowerSeconds,p.RainedSeconds,1e-3f,"the full shower");Assert.AreEqual(1,p.Health,"never touched by fire");Assert.False(p.Destroyed);
            Assert.AreEqual(TreeState.Saved,near.State);Assert.Greater(near.Wetness,1);
            Assert.AreEqual(TreeState.Burning,far.State,"Outside the radius stays alight");Assert.AreEqual(100,far.Heat,.01f);
            // Once only.
            var again=run.Trees.FirstOrDefault(t=>t!=near && t.State==TreeState.Saved && Flat(t.Position,rain)<run.TowerRadius && Flat(t.Position,rain)>1.5f);
            if(again!=null){again.State=TreeState.Burning;again.Heat=100;run.Tick(.1f,false);}
            Assert.False(p.Raining);Assert.False(p.Winding);Assert.AreEqual(1,rained);Assert.AreEqual(1,creaked);
            // A tower placed in the fight with fire in reach goes off at once (wind-up first).
            var fresh=At(2);Calm(fresh);Fight(fresh);
            int hot=Enumerable.Range(0,fresh.Spots.Length).First(s=>fresh.CanPlace(1,s)==FirePlaceBlock.None && fresh.TowerRiskAt(s)!=TowerRisk.Doomed
                && fresh.Trees.Any(t=>t.State==TreeState.Burning && Flat(t.Position,fresh.Spots[s])<2));
            Assert.True(fresh.PlacePiece(1,hot));fresh.Tick(.05f,false);Assert.True(fresh.Pieces[1].Winding);
            for(int i=0;i<16;i++)fresh.Tick(.05f,false);
            Assert.True(fresh.Pieces[1].Raining);
        }

        // Tower v2 (owner 2026-12-04, D3; tile centres 2026-12-05): burning tiles next to it burn it down; TowerBurnSeconds[n-1]
        // with n of them, one to six (Ring: a clearing whose six neighbours are trees, everything else quenched).
        static void Light(FireRun run,int tree){var t=run.Trees[tree];t.State=TreeState.Burning;t.Heat=100;t.Fuel=100;t.Wetness=0;run.InvalidateForecast();}
        static int RingSpot(FireRun run,out int[] trees)
        {
            int spot=run.SpotAt(2,1);Assert.GreaterOrEqual(spot,0);
            trees=run.SpotNeighbours(spot).Select(t=>run.Tiles[t].Cell).ToArray();Assert.AreEqual(6,trees.Length);return spot;
        }
        // The keep-alive fire: the tree farthest from the clearing (on the ring map, the far corner).
        static void KeepFar(FireRun run,int spot,int[] trees)
        {
            var keep=run.Trees.Select((t,i)=>i).Where(i=>!trees.Contains(i)).OrderByDescending(i=>Flat(run.Trees[i].Position,run.Spots[spot])).First();
            var k=run.Trees[keep];k.State=TreeState.Burning;k.Heat=100;k.Fuel=100;
        }

        [Test] public void FireNextToItBurnsATowerDownFasterWithMoreBurningTiles()
        {
            for(int n=1;n<=6;n++)
            {
                int fell=0;var run=Ring();Calm(run);Quench(run);int spot=RingSpot(run,out var trees);KeepFar(run,spot,trees);
                Assert.True(run.PlacePiece(0,spot));var p=run.Pieces[0];run.TowerFell+=_=>fell++;
                for(int k=0;k<n;k++)Light(run,trees[k]);
                Assert.AreEqual(n,run.BurnersAt(spot));Assert.AreEqual(TowerRisk.Doomed,run.TowerRiskAt(spot));
                Fight(run);float t0=run.Elapsed;
                while(!p.Destroyed && run.Elapsed-t0<6)run.Tick(.05f,false);
                float seconds=run.Elapsed-t0;
                Assert.True(p.Destroyed,n+" burning");Assert.AreEqual(1,fell);
                Assert.AreEqual(EmberdeepPieceTuning.TowerBurnSeconds[n-1],seconds,.06f,n+" burning tiles");
                // It went off as it was set down (fire in reach) but fell in the wind-up or after a sliver of rain.
                Assert.LessOrEqual(p.RainedSeconds,.2f*EmberdeepPieceTuning.TowerSeconds+.01f,n+" burning: a sliver at most");
                Assert.False(p.Raining);Assert.False(p.Winding);Assert.True(p.Used);Assert.Zero(p.Health);
                // The stump keeps its tile: nothing goes there, it never lifts or rains again.
                Assert.True(run.SpotTaken(p.Spot));Assert.AreEqual(FirePlaceBlock.Spent,run.CanPlace(0,p.Spot));Assert.False(run.CanLift(0));
                for(int i=0;i<20;i++)run.Tick(.05f,false);
                Assert.False(p.Raining);Assert.AreEqual(1,fell,"falls once");
            }
            Assert.AreEqual(EmberdeepPieceTuning.TowerMaxBurners,EmberdeepPieceTuning.TowerBurnSeconds.Length);
            for(int n=1;n<EmberdeepPieceTuning.TowerBurnSeconds.Length;n++)Assert.Greater(EmberdeepPieceTuning.TowerBurnSeconds[n-1],EmberdeepPieceTuning.TowerBurnSeconds[n]);
            // Nothing burning next to it: untouched.
            {
                var run=Ring();Calm(run);Quench(run);int spot=RingSpot(run,out var trees);KeepFar(run,spot,trees);
                Assert.True(run.PlacePiece(0,spot));Fight(run);for(int i=0;i<60;i++)run.Tick(.05f,false);
                Assert.AreEqual(1,run.Pieces[0].Health);Assert.False(run.Pieces[0].Destroyed);
            }
        }

        [Test] public void DyingMidRainStopsTheRainAndABurningSheepOnItsTileCounts()
        {
            // Placed ahead of the fire, then fire reaches a tile next to it while it rains: it burns down mid-shower.
            var run=Ring();Calm(run);Quench(run);int spot=RingSpot(run,out var trees);KeepFar(run,spot,trees);
            var ring=run.Trees.Select((t,i)=>i).First(i=>!trees.Contains(i) && Flat(run.Trees[i].Position,run.Spots[spot])>1.5f && Flat(run.Trees[i].Position,run.Spots[spot])<2.05f);
            Assert.True(run.PlacePiece(0,spot));var p=run.Pieces[0];
            Light(run,ring);Fight(run);
            for(int i=0;i<20 && !p.Raining;i++)run.Tick(.05f,false);
            Assert.True(p.Raining);run.Tick(.5f,false);
            // Fire next to it mid-rain (the rain soaks its neighbours, so a test lights one by hand, hot enough to outlast it).
            Light(run,trees[0]);float t0=run.Elapsed;run.Trees[trees[0]].Heat=1000;
            while(!p.Destroyed && run.Elapsed-t0<3)run.Tick(.05f,false);
            Assert.True(p.Destroyed);Assert.False(p.Raining,"the shower stops");Assert.Less(p.RainedSeconds,EmberdeepPieceTuning.TowerSeconds-.5f);
            float rainedAt=p.RainedSeconds;run.Tick(.5f,false);Assert.AreEqual(rainedAt,p.RainedSeconds,"no rain left");
            // A burning sheep standing on its tile counts as one burning tile.
            var other=Ring();Calm(other);Quench(other);int s2=RingSpot(other,out _);
            var sheep=other.Animals[0];sheep.Position=other.Spots[s2];sheep.OnFire=true;
            Assert.AreEqual(1,other.BurnersAt(s2));Assert.AreEqual(TowerRisk.Doomed,other.TowerRiskAt(s2));
        }

        [Test] public void WaterOnTheBurningTileStopsTheDamageAndNothingHealsIt()
        {
            var run=Ring();Calm(run);Quench(run);int spot=RingSpot(run,out var trees);KeepFar(run,spot,trees);
            Assert.True(run.PlacePiece(0,spot));var p=run.Pieces[0];
            Light(run,trees[0]);Fight(run);
            for(int i=0;i<10;i++)run.Tick(.05f,false);
            float hurt=p.Health;Assert.Less(hurt,1);Assert.Greater(hurt,0);Assert.AreEqual(1,p.Burners);
            // Palm water puts the burning tile out: the damage stops where it was.
            var tile=run.Trees[trees[0]];run.ApplyWater(tile.Position,1000,.2f,EmberdeepBoardTuning.FullSoak);Assert.AreEqual(TreeState.Saved,tile.State);
            for(int i=0;i<100;i++)run.Tick(.05f,false);
            Assert.AreEqual(hurt,p.Health,1e-5f,"no further damage, and no healing");Assert.Zero(p.Burners);Assert.False(p.Destroyed);
            Assert.AreEqual(EmberdeepPieceTuning.TowerSeconds,p.RainedSeconds,.06f,"it survived and rained its full shower");
        }

        [Test] public void TheGhostReadsRedWhereFireIsNextToItAndAmberWhereItIsOneCatchAway()
        {
            var run=Ring();Calm(run);Quench(run);int spot=RingSpot(run,out var trees);
            foreach(int t in trees)run.Trees[t].State=TreeState.Safe; // unburnt fuel (Quench leaves everything Saved: never catches)
            run.InvalidateForecast();
            Assert.AreEqual(TowerRisk.Safe,run.TowerRiskAt(spot));
            // Fire one tile beyond a neighbour: amber.
            int beyond=-1;
            foreach(int n in trees)if(beyond<0)beyond=run.Trees.Select((t,i)=>i).Where(i=>!trees.Contains(i) && Flat(run.Trees[i].Position,run.Trees[n].Position)<1.3f).DefaultIfEmpty(-1).First();
            Assert.GreaterOrEqual(beyond,0,"a tree one tile beyond the ring");
            Light(run,beyond);
            Assert.AreEqual(TowerRisk.AtRisk,run.TowerRiskAt(spot));Assert.Zero(run.BurnersAt(spot));
            // The neighbours next to it already Saved (never catch again): safe again.
            foreach(int t in trees)if(Flat(run.Trees[t].Position,run.Trees[beyond].Position)<EmberdeepBoardTuning.MaxReach)run.Trees[t].State=TreeState.Saved;
            run.InvalidateForecast();
            Assert.AreEqual(TowerRisk.Safe,run.TowerRiskAt(spot));
            foreach(int t in trees)run.Trees[t].State=TreeState.Safe;run.InvalidateForecast();
            // A neighbour alight: red.
            Light(run,trees[1]);Assert.AreEqual(TowerRisk.Doomed,run.TowerRiskAt(spot));Assert.AreEqual(1,run.BurnersAt(spot));
            // Red is a warning, not a block: it still goes down.
            Assert.AreEqual(FirePlaceBlock.None,run.CanPlace(0,spot));
            // All six alight: six burners.
            foreach(int t in trees)Light(run,t);Assert.AreEqual(6,run.BurnersAt(spot));
        }

        // The real levels (all ten): every authored tower hint is a spot off red, every red spot a tower could take in Plan
        // gives it a sliver of rain at most before it falls, and every other spot with fire in reach at the bell gives the
        // full shower before fire reaches it. No player: the board alone.
        [Test] public void OnTheRealLevelsATowerInTheFireFallsAndOneAheadOfItRainsInFull()
        {
            var sb=new System.Text.StringBuilder();
            for(int stage=0;stage<EmberdeepLevels.Count;stage++)
            {
                var level=EmberdeepLevels.For(stage);if(level.Pieces.Towers==0)continue;
                var plan=EmberdeepLevelBot.Load(stage);
                foreach(var h in level.TowerHints)
                {
                    int c=plan.SpotAt(h);Assert.GreaterOrEqual(c,0,$"stage {stage} hint {h}: a spot");
                    Assert.AreNotEqual(TowerRisk.Doomed,plan.TowerRiskAt(c),$"stage {stage} hint {h}: a red spot");
                }
                int red=0,ahead=0;float worst=0,least=float.MaxValue;
                for(int c=0;c<plan.Spots.Length;c++)
                {
                    if(plan.CanPlace(0,c)!=FirePlaceBlock.None)continue;
                    var risk=plan.TowerRiskAt(c);bool inReach=EmberdeepLevelBot.TowerCover(plan,c).Count>0;
                    if(risk!=TowerRisk.Doomed && !inReach)continue;
                    var run=EmberdeepLevelBot.Load(stage);Assert.True(run.PlacePiece(0,c));var p=run.Pieces[0];
                    EmberdeepLevelBot.StartFight(run);
                    for(int i=0;i<200 && run.Phase==FirePhase.Fighting && !p.Destroyed && !(p.Used && !p.Winding && !p.Raining);i++)run.Tick(.05f,false);
                    if(risk==TowerRisk.Doomed)
                    {
                        red++;worst=Mathf.Max(worst,p.RainedSeconds);
                        Assert.True(p.Destroyed,$"stage {stage} spot {c}: dropped in the fire it falls");
                        Assert.LessOrEqual(p.RainedSeconds,.2f*EmberdeepPieceTuning.TowerSeconds+.01f,$"stage {stage} spot {c}: a sliver at most");
                    }
                    else
                    {
                        ahead++;least=Mathf.Min(least,p.RainedSeconds);
                        Assert.False(p.Destroyed,$"stage {stage} spot {c} ({risk}): ahead of the fire it stands");
                        Assert.AreEqual(EmberdeepPieceTuning.TowerSeconds,p.RainedSeconds,.01f,$"stage {stage} spot {c} ({risk}): the full shower");
                    }
                }
                sb.AppendLine($"stage {stage} {FireRun.LevelNames[stage]}: {plan.Spots.Length} spots, red {red} (most rain {worst:0.00} s), ahead {ahead} (least rain {(ahead>0?least:0):0.00} s)");
            }
            TestContext.WriteLine(sb.ToString());
        }

        [Test] public void TowerRadiusUpgradeWidensWhatSetsItOffAndWhatItRainsOn()
        {
            var run=At(2);Coins(run,1000);
            Assert.True(run.CanUpgradeTower);Assert.True(run.BuyTowerUpgrade());Assert.AreEqual(1000-EmberdeepPieceTuning.TowerPrices[0],run.Coins);
            Assert.AreEqual(EmberdeepPieceTuning.TowerRadius+EmberdeepPieceTuning.TowerRadiusPerLevel,run.TowerRadius,1e-4f);
            Calm(run);Quench(run);
            // A spot with a tree between the plain radius and the upgraded one (the third ring of tiles, 2.30 out).
            int square=Enumerable.Range(0,run.Spots.Length).First(s=>run.Trees.Any(t=>{float d=Flat(t.Position,run.Spots[s]);return d>EmberdeepPieceTuning.TowerRadius+.05f && d<run.TowerRadius-.05f;}));
            Assert.True(run.PlacePiece(0,square));
            var rain=run.RainPoint(run.Pieces[0]);
            var edge=run.Trees.First(t=>{float d=Flat(t.Position,rain);return d>EmberdeepPieceTuning.TowerRadius+.05f && d<run.TowerRadius-.05f;});
            edge.State=TreeState.Burning;edge.Heat=100;Fight(run);run.Tick(.1f,false);
            Assert.True(run.Pieces[0].Winding,"Only the upgraded radius reaches it (the wind-up starts)");
            Assert.False(run.BuyTowerUpgrade(),"Not mid-fight");
            var shop=At(2);Coins(shop,1000);
            for(int i=0;i<4;i++)shop.BuyTowerUpgrade();Assert.AreEqual(shop.TowerLevels,shop.TowerLevel);Assert.Zero(shop.TowerUpgradeCost);Assert.False(shop.CanUpgradeTower);
        }

        [Test] public void SlotUpgradeAddsATowerToEveryLevelWithPieces()
        {
            var run=At(1);Coins(run,1000);int before=run.Pieces.Length;
            Assert.True(run.BuySlotUpgrade());Assert.AreEqual(before+1,run.Pieces.Length,"Shows up in the tray being planned");
            Assert.AreEqual(FirePieceKind.Tower,run.Pieces[before].Kind);
            Assert.True(run.RetryStage(true));Assert.AreEqual(before+1,run.Pieces.Length,"And on the next try");
            Assert.True(run.BuySlotUpgrade());Assert.False(run.CanUpgradeSlot,"Two slots at most");Assert.AreEqual(before+2,run.Pieces.Length);
            // A level without pieces stays without.
            var first=At(0);Coins(first,1000);first.BuySlotUpgrade();Assert.IsEmpty(first.Pieces);
            first.Restart();Assert.Zero(first.SlotLevel);Assert.Zero(first.TowerLevel);
        }

        // ---- Grasp (headset test 3: pinch or grab near the visible box) --------------------------------------------
        // A tray tower's visible box (world m): 4.9 cm wide, 11.4 cm tall, standing on the origin.
        static readonly EmberdeepPieceGrasp.Candidate Tower=new EmberdeepPieceGrasp.Candidate(7,new Vector3(0,.057f,0),Quaternion.identity,new Vector3(.0245f,.057f,.0245f));
        static List<EmberdeepPieceGrasp.Candidate> One=>new List<EmberdeepPieceGrasp.Candidate>{Tower};
        // A hand: palm centre, closure, then fingertips thumb..pinky (null = not tracked); pinch from the two tips.
        static EmberdeepPieceGrasp.Hand H(Vector3 palm,float closure,Vector3? thumb=null,Vector3? index=null,Vector3? middle=null,Vector3? ring=null,Vector3? pinky=null)
        {
            var h=new EmberdeepPieceGrasp.Hand{Valid=true,Palm=palm,Closure=closure};
            var tips=new[]{thumb,index,middle,ring,pinky};for(int f=0;f<5;f++)if(tips[f].HasValue)h.SetTip(f,tips[f].Value);
            h.PinchFromTips();return h;
        }
        // Thumb and index either side of a point, the palm 8 cm behind and above it, middle finger loosely in.
        static EmberdeepPieceGrasp.Hand Pinching(Vector3 at,float aperture,float closure=.25f)
        {
            var palm=at+new Vector3(0,.03f,-.08f);
            return H(palm,closure,at+Vector3.left*aperture*.5f,at+Vector3.right*aperture*.5f,palm+new Vector3(.015f,-.025f,.06f));
        }
        static readonly EmberdeepPieceGrasp.Hand None=new EmberdeepPieceGrasp.Hand();

        [Test] public void GraspBoxDistanceIsSignedAndFollowsTheBoxTurn()
        {
            var box=new EmberdeepPieceGrasp.Candidate(1,Vector3.zero,Quaternion.Euler(0,45,0),new Vector3(.1f,.1f,.1f));
            Assert.AreEqual(-.1f,box.Distance(Vector3.zero),1e-5f,"Centre: as deep as the half size");
            Assert.AreEqual(.05f,box.Distance(Vector3.up*.15f),1e-5f,"Above the top");
            // Turned 45 degrees: the corner points along +x, .1*sqrt2 out.
            Assert.AreEqual(.2f-.1f*Mathf.Sqrt(2),box.Distance(Vector3.right*.2f),1e-4f);
            Assert.AreEqual(0,box.Distance(box.Closest(new Vector3(.3f,.2f,-.1f))),1e-5f,"Closest lies on the box");
            Assert.AreEqual(.02f,new EmberdeepPieceGrasp.Candidate(2,Vector3.zero).Distance(Vector3.up*.02f),1e-6f,"A bare point");
        }

        [Test] public void PinchAtTheTopOfATowerTakesItAndPartingTheTipsLetsGo()
        {
            var grasp=new EmberdeepPieceGrasp();var top=new Vector3(0,.105f,0); // the tank, just under the cap
            grasp.Step(Pinching(top,.05f),None,One,.02f);
            Assert.AreEqual(7,grasp.Hover(0),"An open pinch around the tank hovers it");Assert.False(grasp.OwnsHand(0));
            grasp.Step(Pinching(top,.008f),None,One,.02f);
            Assert.AreEqual(7,grasp.Grabbed[0],"The tips meeting take it at once");Assert.AreEqual(EmberdeepPieceGrasp.Mode.Pinch,grasp.HeldMode(0));
            Assert.AreEqual(top.x,grasp.GrabAnchor(0).x,1e-4f);Assert.AreEqual(-1,grasp.Hover(0),"A carrying hand hovers nothing");
            // It follows the pinch point, and a fist closing around it meanwhile keeps it.
            var moved=top+new Vector3(.1f,.05f,0);grasp.Step(Pinching(moved,.01f),None,One,.02f);
            Assert.AreEqual(moved,grasp.Anchor(0));
            grasp.Step(Pinching(moved,.06f,.8f),None,One,.02f);Assert.True(grasp.OwnsHand(0),"Tips apart inside a fist: still held");
            grasp.Step(Pinching(moved,.06f,.25f),None,One,.02f);Assert.AreEqual(7,grasp.Released[0],"Tips parted: let go");
            // A pinch a little above the cap (within 3 cm of the box) still takes it.
            grasp.Reset();var over=new Vector3(0,.114f+.025f,0);
            grasp.Step(Pinching(over,.05f),None,One,.02f);grasp.Step(Pinching(over,.01f),None,One,.02f);Assert.True(grasp.OwnsHand(0),"2.5 cm over the cap");
        }

        [Test] public void ClosingTheHandBesideATowerGrabsItAndOpeningLetsGo()
        {
            var grasp=new EmberdeepPieceGrasp();
            // Palm 4.6 cm from the tower's side, fingers toward it (tips 1-2 cm off), thumb and index well apart (no pinch).
            var palm=new Vector3(-.07f,.06f,0);
            EmberdeepPieceGrasp.Hand Side(float closure)=>H(palm,closure,palm+new Vector3(.03f,.03f,.03f),palm+new Vector3(.035f,0,-.015f),
                palm+new Vector3(.034f,-.01f,0),palm+new Vector3(.032f,-.02f,.01f),palm+new Vector3(.028f,-.03f,.015f));
            grasp.Step(Side(.1f),None,One,.02f);grasp.Step(Side(.1f),None,One,.02f);
            Assert.AreEqual(7,grasp.Hover(0),"An open hand beside it hovers it");
            grasp.Step(Side(.6f),None,One,.02f);Assert.False(grasp.OwnsHand(0),"A short dwell first");
            for(int i=0;i<3 && !grasp.OwnsHand(0);i++)grasp.Step(Side(.6f),None,One,.02f);
            Assert.AreEqual(EmberdeepPieceGrasp.Mode.Grab,grasp.HeldMode(0));Assert.AreEqual(palm,grasp.Anchor(0));
            grasp.Step(Side(.3f),None,One,.02f);Assert.True(grasp.OwnsHand(0),"Half open: still held");
            grasp.Step(Side(.1f),None,One,.02f);Assert.AreEqual(7,grasp.Released[0],"Open: let go");
            // Palm only (no fingertips tracked): within 5 cm of the box, as before.
            grasp.Reset();var bare=new Vector3(-.07f,.06f,0);
            grasp.Step(H(bare,.1f),None,One,.02f);for(int i=0;i<5;i++)grasp.Step(H(bare,.7f),None,One,.02f);Assert.True(grasp.OwnsHand(0),"Palm 4.55 cm off");
            // Lost tracking drops it; a blocked hand (holding a sheep, casting) never grabs.
            for(int i=0;i<20;i++)grasp.Step(None,None,One,.02f);Assert.False(grasp.OwnsHand(0));
            grasp.Reset();grasp.Step(None,H(bare,.1f),One,.02f,false,true);for(int i=0;i<5;i++)grasp.Step(None,H(bare,.7f),One,.02f,false,true);
            Assert.False(grasp.OwnsHand(1));Assert.AreEqual(-1,grasp.Hover(1));
        }

        [Test] public void NearMissesFistsPointsAndSpentPinchesNeverTakeAPiece()
        {
            var grasp=new EmberdeepPieceGrasp();
            // Pinch closing 4.5 cm off the tank's side.
            var beside=new Vector3(-.0245f-.045f,.1f,0);
            grasp.Step(Pinching(beside,.05f),None,One,.02f);Assert.AreEqual(-1,grasp.Hover(0));
            grasp.Step(Pinching(beside,.008f),None,One,.02f);Assert.False(grasp.OwnsHand(0),"Pinch 4.5 cm off");
            // Closing hand whose nearest point is 6 cm off.
            grasp.Reset();var palm=new Vector3(-.0245f-.1f,.06f,0);
            EmberdeepPieceGrasp.Hand Off(float c)=>H(palm,c,palm+new Vector3(.02f,.03f,.04f),palm+new Vector3(.04f,0,0),palm+new Vector3(.035f,-.01f,0));
            grasp.Step(Off(.1f),None,One,.02f);for(int i=0;i<6;i++)grasp.Step(Off(.7f),None,One,.02f);Assert.False(grasp.OwnsHand(0),"Grab 6 cm off");
            // A fist that arrives closed (it never opened near a piece) never grabs, even pushed inside.
            grasp.Reset();grasp.Step(H(new Vector3(.3f,.06f,0),.1f),None,One,.02f);
            for(int i=0;i<6;i++)grasp.Step(H(new Vector3(.3f-i*.06f,.06f,0),.9f),None,One,.02f);
            for(int i=0;i<6;i++)grasp.Step(H(Vector3.up*.06f,.9f),None,One,.02f);Assert.False(grasp.OwnsHand(0),"Closed fist arriving");
            // A pointing hand: opened near, then the index out and the rest curled.
            grasp.Reset();var p=new Vector3(-.13f,.08f,0);
            EmberdeepPieceGrasp.Hand Point(float c,bool open)=>H(p,c,p+new Vector3(.03f,-.01f,.03f),p+new Vector3(.1f,0,0),open?p+new Vector3(.1f,-.01f,.01f):p+new Vector3(.03f,-.03f,0));
            grasp.Step(Point(.1f,true),None,One,.02f);
            Assert.True(Point(.6f,false).Pointing);
            for(int i=0;i<6;i++)grasp.Step(Point(.6f,false),None,One,.02f);Assert.False(grasp.OwnsHand(0),"A point is not a grab");
            Assert.AreEqual(-1,grasp.Hover(0),"Nor does it hover");
            // A pinch that closed in the air is spent: moved in closed, it takes nothing until it opens again.
            grasp.Reset();var air=new Vector3(0,.3f,0);
            grasp.Step(Pinching(air,.05f),None,One,.02f);grasp.Step(Pinching(air,.008f),None,One,.02f);
            for(int i=0;i<4;i++)grasp.Step(Pinching(new Vector3(0,.105f,0),.008f),None,One,.02f);Assert.False(grasp.OwnsHand(0),"Spent pinch");
            grasp.Step(Pinching(new Vector3(0,.105f,0),.05f),None,One,.02f);grasp.Step(Pinching(new Vector3(0,.105f,0),.008f),None,One,.02f);
            Assert.True(grasp.OwnsHand(0),"Opened and pinched again: taken");
        }

        [Test] public void TwoPiecesCloseTogetherGoToTheNearerOneAtATime()
        {
            // Two tray towers one slot apart (8 cm centres, 3.1 cm between the boxes).
            var b=new EmberdeepPieceGrasp.Candidate(8,new Vector3(.08f,.057f,0),Quaternion.identity,Tower.Extents);
            var both=new List<EmberdeepPieceGrasp.Candidate>{Tower,b};var grasp=new EmberdeepPieceGrasp();
            // Pinch point 0.6 cm off the first, 2.5 cm off the second: the first.
            var at=new Vector3(.031f,.1f,0);
            grasp.Step(Pinching(at,.05f),None,both,.02f);Assert.AreEqual(7,grasp.Hover(0));
            grasp.Step(Pinching(at,.008f),None,both,.02f);Assert.AreEqual(7,grasp.Held(0));
            // Inside one box and near the other: the one it is inside.
            var other=new EmberdeepPieceGrasp();var inB=new Vector3(.07f,.1f,0);
            other.Step(Pinching(inB,.05f),None,both,.02f);Assert.AreEqual(8,other.Hover(0));
            // Holding the first, the same hand closing again on the second takes nothing more.
            grasp.Step(Pinching(b.Center,.06f,.8f),None,both,.02f);grasp.Step(Pinching(b.Center,.008f,.8f),None,both,.02f);
            Assert.AreEqual(7,grasp.Held(0));Assert.AreEqual(-1,grasp.Grabbed[0]);
            // The other hand can't take the held one; it gets the free one.
            var heldNow=new EmberdeepPieceGrasp.Candidate(7,b.Center,Quaternion.identity,Tower.Extents);
            var list=new List<EmberdeepPieceGrasp.Candidate>{heldNow,b};
            grasp.Step(Pinching(b.Center,.01f,.8f),Pinching(b.Center+Vector3.left*.01f,.05f),list,.02f);Assert.AreEqual(8,grasp.Hover(1));
            grasp.Step(Pinching(b.Center,.01f,.8f),Pinching(b.Center+Vector3.left*.01f,.008f),list,.02f);
            Assert.AreEqual(8,grasp.Held(1));Assert.AreEqual(7,grasp.Held(0));
        }

        [Test] public void ANearerRivalTargetTakesTheHandInstead()
        {
            var grasp=new EmberdeepPieceGrasp();var top=new Vector3(0,.105f,0);
            grasp.Rival[0]=-.02f; // a sheep the palm is deeper in than the pinch point is in the tower
            grasp.Step(Pinching(top,.05f),None,One,.02f);Assert.AreEqual(-1,grasp.Hover(0));
            grasp.Step(Pinching(top,.008f),None,One,.02f);Assert.False(grasp.OwnsHand(0),"The sheep is nearer");
            grasp.Reset();grasp.Rival[0]=.02f; // the sheep is 2 cm off, the pinch point inside the tank
            grasp.Step(Pinching(top,.05f),None,One,.02f);Assert.AreEqual(7,grasp.Hover(0));
        }

        // Item 10 (owner playtest 2026-12-05: picking up and dropping felt sticky). A relaxed pinch lets go at 2.5 cm even
        // with the other fingers curled (closure up to the fist guard .7; it was the grab's .42, so a curled pinch held on),
        // a grab at closure .28 (was .20, a flat hand), and the hand that let go can't take that piece straight back.
        [Test] public void LettingGoIsCleanAndTheHandDoesNotTakeThePieceStraightBack()
        {
            var grasp=new EmberdeepPieceGrasp();var top=new Vector3(0,.105f,0);
            grasp.Step(Pinching(top,.05f),None,One,.02f);grasp.Step(Pinching(top,.008f),None,One,.02f);Assert.True(grasp.OwnsHand(0));
            grasp.Step(Pinching(top,.024f,.55f),None,One,.02f);Assert.True(grasp.OwnsHand(0),"2.4 cm: held");
            grasp.Step(Pinching(top,.026f,.55f),None,One,.02f);Assert.AreEqual(7,grasp.Released[0],"2.6 cm with curled fingers (closure .55): let go");
            grasp.Reset();grasp.Step(Pinching(top,.05f),None,One,.02f);grasp.Step(Pinching(top,.008f),None,One,.02f);
            grasp.Step(Pinching(top,.04f,.75f),None,One,.02f);Assert.True(grasp.OwnsHand(0),"a real fist (.75) keeps it through parted tips");
            grasp.Step(Pinching(top,.04f,.3f),None,One,.02f);Assert.AreEqual(7,grasp.Released[0]);
            // No re-take: the hand opens past the arm and closes again right there, at once.
            Assert.AreEqual(7,grasp.RetakeBlocked(0));
            grasp.Step(Pinching(top,.05f),None,One,.02f);Assert.AreEqual(-1,grasp.Hover(0),"no hover on the piece just let go");
            grasp.Step(Pinching(top,.008f),None,One,.02f);Assert.False(grasp.OwnsHand(0),"not taken straight back");
            // ... until the hand has moved RetakeMove away (and comes back),
            grasp.Step(Pinching(top+Vector3.right*(EmberdeepPieceGrasp.RetakeMove+.005f),.05f),None,One,.02f);Assert.AreEqual(-1,grasp.RetakeBlocked(0));
            grasp.Step(Pinching(top,.05f),None,One,.02f);grasp.Step(Pinching(top,.008f),None,One,.02f);Assert.True(grasp.OwnsHand(0),"after moving away and back");
            // ... or RetakeSeconds have passed with the hand still there.
            grasp.Step(Pinching(top,.06f),None,One,.02f);Assert.AreEqual(7,grasp.Released[0]);
            for(int i=0;i<3;i++)grasp.Step(Pinching(top,.05f),None,One,.1f);Assert.AreEqual(7,grasp.RetakeBlocked(0),".3 s: still blocked");
            for(int i=0;i<2;i++)grasp.Step(Pinching(top,.05f),None,One,.1f);Assert.AreEqual(-1,grasp.RetakeBlocked(0),".5 s: free (a step counts at most .1 s)");
            grasp.Step(Pinching(top,.008f),None,One,.02f);Assert.True(grasp.OwnsHand(0));
            // The guard is per piece: a neighbour is taken at once.
            var b=new EmberdeepPieceGrasp.Candidate(8,new Vector3(.08f,.057f,0),Quaternion.identity,Tower.Extents);
            var both=new List<EmberdeepPieceGrasp.Candidate>{Tower,b};var two=new EmberdeepPieceGrasp();
            two.Step(Pinching(top,.05f),None,both,.02f);two.Step(Pinching(top,.008f),None,both,.02f);two.Step(Pinching(top,.06f),None,both,.02f);
            Assert.AreEqual(7,two.Released[0]);var nb=new Vector3(.06f,.105f,0);
            two.Step(Pinching(nb,.05f),None,both,.02f);two.Step(Pinching(nb,.008f),None,both,.02f);Assert.AreEqual(8,two.Held(0),"the other tower, at once");
        }
        [Test] public void AGrabLetsGoAtAThirdClosed()
        {
            var grasp=new EmberdeepPieceGrasp();var palm=new Vector3(-.07f,.06f,0);
            EmberdeepPieceGrasp.Hand Side(float closure)=>H(palm,closure,palm+new Vector3(.03f,.03f,.03f),palm+new Vector3(.035f,0,-.015f),
                palm+new Vector3(.034f,-.01f,0),palm+new Vector3(.032f,-.02f,.01f),palm+new Vector3(.028f,-.03f,.015f));
            grasp.Step(Side(.1f),None,One,.02f);for(int i=0;i<5 && !grasp.OwnsHand(0);i++)grasp.Step(Side(.6f),None,One,.02f);
            Assert.AreEqual(EmberdeepPieceGrasp.Mode.Grab,grasp.HeldMode(0));
            grasp.Step(Side(.29f),None,One,.02f);Assert.True(grasp.OwnsHand(0),".29: held");
            grasp.Step(Side(.27f),None,One,.02f);Assert.AreEqual(7,grasp.Released[0],".27: let go (was under .20)");
            // Closing again right there takes nothing; a moment later it does.
            for(int i=0;i<5;i++)grasp.Step(Side(.6f),None,One,.02f);Assert.False(grasp.OwnsHand(0),"no re-take");
            for(int i=0;i<5;i++)grasp.Step(Side(.1f),None,One,.1f);for(int i=0;i<5 && !grasp.OwnsHand(0);i++)grasp.Step(Side(.6f),None,One,.02f);
            Assert.True(grasp.OwnsHand(0),"after RetakeSeconds");
        }

        [Test] public void TowerTipComesBackWithTheFirstTimeHintsUnderTheirKeyVersion()
        {
            EmberdeepTowerTip.Hook();
            int prior=PlayerPrefs.GetInt(EmberdeepTowerTip.Key,-1);
            var hints=((EmberdeepFirstHints.Move[])System.Enum.GetValues(typeof(EmberdeepFirstHints.Move))).Select(m=>PlayerPrefs.GetInt(EmberdeepFirstHints.Key(m),-1)).ToArray();
            try
            {
                StringAssert.Contains("."+EmberdeepFirstHints.KeyVersion+".",EmberdeepTowerTip.Key);
                PlayerPrefs.DeleteKey(EmberdeepTowerTip.Key);Assert.True(EmberdeepTowerTip.Needed,"New: shown");
                EmberdeepTowerTip.MarkDone();Assert.False(EmberdeepTowerTip.Needed,"A tower set down: gone");
                EmberdeepFirstHints.ResetAll();Assert.True(EmberdeepTowerTip.Needed,"SHOW HINTS brings it back");
            }
            finally
            {
                if(prior<0)PlayerPrefs.DeleteKey(EmberdeepTowerTip.Key);else PlayerPrefs.SetInt(EmberdeepTowerTip.Key,prior);
                var moves=(EmberdeepFirstHints.Move[])System.Enum.GetValues(typeof(EmberdeepFirstHints.Move));
                for(int i=0;i<moves.Length;i++)if(hints[i]>=0)PlayerPrefs.SetInt(EmberdeepFirstHints.Key(moves[i]),hints[i]);
                PlayerPrefs.Save();
            }
        }
    }
}
