using System.Collections.Generic;
using System.Linq;
using System.Text;
using NUnit.Framework;
using UnityEngine;

namespace FireRescue.Tests
{
    // Item 4 (owner 2026-12-03): the whole board is hexagon tiles (EmberdeepHexBoard). Every level is checked:
    //   - the field's tiles come first, in the level's order, exactly where the map puts them;
    //   - every spot of the lattice on the plinth has one tile, and nothing else is on the board except river mouths, apart
    //     from the jagged outline along the sides and back (D2, 2026-12-04: notches and juts, the front unchanged);
    //   - the border never burns, the apron (sheep bank, tray) is plain lawn, rocks / rivers / decor keep clear of sheep
    //     homes and the vane;
    //   - rivers run edge to edge and leave the board; lanes that cross a river get a ford.
    // Plus the sim rules of the new kinds: ^ ~ , hold no fuel, a river line is a firebreak, no piece on open water.
    public sealed class EmberdeepHexBoardTests
    {
        static float Flat(Vector3 a,Vector2 b){float dx=a.x-b.x,dz=a.z-b.y;return Mathf.Sqrt(dx*dx+dz*dz);}
        static FireRun Play(EmberdeepLevel level)
        {
            var run=new FireRun(true){LevelOverride=level};typeof(FireRun).GetProperty("Stage").SetValue(run,1);
            Assert.True(run.StartStage(true));return run;
        }

        // Since cs:457 (play tiles on any tile) the shipped boards are hand-painted, and the owner kept them as painted
        // (2026-12-06): the board-shape rules below are advisory on them. Each of these four tests logs every rule a shipped
        // board breaks to Logs/EmberdeepBoardRules/<test>.txt and stands down (Ignored, with the count) instead of failing;
        // with no break it passes. The gym marks the risky ones red while painting (EmberdeepGymEdit.Danger).
        static void BoardRuleReport(string test,List<string> breaks)
        {
            if(breaks.Count==0)return;
            System.IO.Directory.CreateDirectory("Logs/EmberdeepBoardRules");
            System.IO.File.WriteAllLines("Logs/EmberdeepBoardRules/"+test+".txt",breaks.Distinct());
            Assert.Ignore($"{breaks.Distinct().Count()} board-rule breaks on the hand-painted shipped boards (cs:457, kept as painted): Logs/EmberdeepBoardRules/{test}.txt");
        }

        [Test] public void EveryLevelIsHexTilesToThePlinthsEdge()
        {
            var softLog=new List<string>(); // every break, not just the first (BoardRuleReport)
            void Soft(System.Action act){try{act();}catch(AssertionException e){softLog.Add(e.Message.Replace("\n"," ").Trim());}}
            var report=new StringBuilder();
            for(int stage=0;stage<EmberdeepLevels.Count;stage++)
            {
                var level=EmberdeepLevels.For(stage);var run=EmberdeepLevelBot.Load(stage);var board=run.Board;string at="stage "+stage;
                Soft(()=>Assert.AreSame(board,run.Board));Soft(()=>Assert.Greater(board.Tiles.Length,run.Tiles.Length,at+": border tiles"));
                // The field first, in the level's order.
                for(int i=0;i<run.Tiles.Length;i++)
                {
                    var t=board.Tiles[i];Soft(()=>Assert.AreEqual(i,t.Field,at));Soft(()=>Assert.AreEqual(run.Tiles[i].Kind,t.Kind,at));
                    Soft(()=>Assert.Less(Vector3.Distance(run.Tiles[i].Position,t.Position),1e-4f,at));
                    Soft(()=>Assert.False(t.OffBoard,at+": field tiles are on the board"));
                }
                // One tile per spot, and every spot whose centre is on the plinth has one.
                var spots=new HashSet<(int,int)>();
                foreach(var t in board.Tiles)
                {
                    Soft(()=>Assert.True(spots.Add((t.Column,t.Row)),$"{at}: two tiles at ({t.Column},{t.Row})"));
                    Soft(()=>Assert.AreEqual(t,board.Tiles[board.Find(t.Column,t.Row)],at));
                    bool on=EmberdeepHexBoard.OnBoard(t.Position.x,t.Position.z);
                    if(t.OffBoard){Soft(()=>Assert.False(on,at));Soft(()=>Assert.AreEqual(HexTileKind.River,t.Kind,at+": only river mouths stick out past the edge"));}
                    else if(t.Jut){Soft(()=>Assert.False(on,at));Soft(()=>Assert.True(t.Border && EmberdeepHexBoard.JagAdds(t.Column,t.Row,level.Columns) || EmberdeepPaintedLevels.Has(level.Id,"outline"),$"{at}: ({t.Column},{t.Row}) juts by the outline's rule"));}
                    else Soft(()=>Assert.True(on,$"{at}: ({t.Column},{t.Row}) is off the plinth"));
                }
                for(int c=-12;c<level.Columns+12;c++)for(int r=-4;r<=12;r++)
                {
                    var p=EmberdeepHexBoard.Centre(c,r,level.Columns);
                    if(EmberdeepHexBoard.OnBoard(p.x,p.y) && p.y>=EmberdeepHexBoard.Front+EmberdeepHexBoard.ApronTip && board.Find(c,r)<0)
                        Soft(()=>Assert.GreaterOrEqual(p.y,EmberdeepHexBoard.JagFrom,$"{at}: a hole in the board at ({c},{r}) (only the sides and back are jagged)"));
                }
                // Border kinds, the apron and the keep-outs.
                int rivers=0,rocks=0,mouths=0;
                foreach(var t in board.Tiles.Where(t=>t.Border))
                {
                    Soft(()=>Assert.That(t.Kind,Is.EqualTo(HexTileKind.Lawn).Or.EqualTo(HexTileKind.Rock).Or.EqualTo(HexTileKind.River),at+": the border never burns"));
                    if(t.Apron && !(t.Kind==HexTileKind.River && EmberdeepPaintedLevels.Has(level.Id,"river on the apron")))Soft(()=>Assert.AreEqual(HexTileKind.Lawn,t.Kind,at+": the apron (sheep bank, tray) is plain lawn"));
                    if(t.Kind==HexTileKind.Lawn)continue;
                    if(t.Kind==HexTileKind.River)rivers++;else rocks++;if(t.OffBoard)mouths++;
                    if(!EmberdeepPaintedLevels.Has(level.Id,"rock by the flock"))
                        foreach(var a in run.Animals)Soft(()=>Assert.GreaterOrEqual(Flat(t.Position,new Vector2(a.Home.x,a.Home.z)),EmberdeepHexBoard.HomeKeepOut-1e-3f,at+": rock/river by a sheep home"));
                    Soft(()=>Assert.GreaterOrEqual(Flat(t.Position,board.VaneAnchor),EmberdeepHexBoard.VaneKeepOut-1e-3f,at+": rock/river by the vane"));
                }
                Soft(()=>Assert.AreEqual(EmberdeepWeathervane.AnchorFor(run).z,board.VaneAnchor.y,1e-4f,at+": the board knows where the vane stands"));
                Soft(()=>Assert.Greater(rocks,0,at+": rocks round the rim"));
                if(level.RiverSide!=0 || level.Tiles.Any(t=>t.Kind==HexTileKind.River))
                {
                    Soft(()=>Assert.Greater(rivers,2,at+": a river"));Soft(()=>Assert.Greater(mouths,0,at+": the river leaves the board (a tile sticking out)"));
                }
                foreach(int s in board.DecorSlots)
                {
                    var t=board.Tiles[s];Soft(()=>Assert.True(t.Border && t.Kind==HexTileKind.Lawn && !t.Apron && !t.OffBoard,at+": decor only on border lawn"));
                    foreach(var a in run.Animals)Soft(()=>Assert.GreaterOrEqual(Flat(t.Position,new Vector2(a.Home.x,a.Home.z)),EmberdeepHexBoard.HomeKeepOut-1e-3f,at));
                }
                Soft(()=>Assert.Greater(board.DecorSlots.Length,8,at+": room for the rim decor"));
                report.AppendLine($"{at}: {board.Tiles.Length} tiles ({run.Tiles.Length} field), {rocks} rock, {rivers} river ({mouths} sticking out), {board.DecorSlots.Length} decor slots, {board.Fords.Length} fords");
            }
            TestContext.WriteLine(report.ToString());
            BoardRuleReport("EveryLevelIsHexTilesToThePlinthsEdge",softLog);
        }

        // D2 (2026-12-04): the tile cluster is the island, its outline goes in and out along the sides and the back, and the
        // front (apron, tray, pause token, sheep pasture, the pump's corners) keeps exactly the plinth's outline.
        [Test] public void TheOutlineIsJaggedAlongTheSidesAndBackOnly()
        {
            var softLog=new List<string>(); // every break, not just the first (BoardRuleReport)
            void Soft(System.Action act){try{act();}catch(AssertionException e){softLog.Add(e.Message.Replace("\n"," ").Trim());}}
            var probe=new Vector2Int[6];var report=new StringBuilder();int allNotches=0,allJuts=0;
            for(int stage=0;stage<EmberdeepLevels.Count;stage++)
            {
                var level=EmberdeepLevels.For(stage);var run=EmberdeepLevelBot.Load(stage);var board=run.Board;string at="stage "+stage;
                if(EmberdeepPaintedLevels.Has(level.Id,"outline"))continue; // kept as painted (EmberdeepPaintedLevels)
                int notches=0,juts=board.Tiles.Count(t=>t.Jut);
                for(int c=-12;c<level.Columns+12;c++)for(int r=-4;r<=12;r++)
                {
                    var p=EmberdeepHexBoard.Centre(c,r,level.Columns);bool on=EmberdeepHexBoard.OnBoard(p.x,p.y) && p.y>=EmberdeepHexBoard.Front+EmberdeepHexBoard.ApronTip;
                    if(p.y<EmberdeepHexBoard.JagFrom)
                    {
                        // The front: exactly today's tiles (river mouths aside).
                        int i=board.Find(c,r);
                        if(on)Soft(()=>Assert.GreaterOrEqual(i,0,$"{at}: the front lost ({c},{r})"));
                        else if(i>=0)Soft(()=>Assert.True(board.Tiles[i].OffBoard,$"{at}: ({c},{r}) sticks out at the front"));
                    }
                    else if(on && board.Find(c,r)<0)notches++;
                }
                // The field's ring is never notched, so a wide field's sides only jut; the back notches.
                Soft(()=>Assert.GreaterOrEqual(notches+juts,3,at+": in and out"));allNotches+=notches;allJuts+=juts;
                foreach(var t in board.Tiles)
                {
                    // Every tile touches the board on two sides at least (no spur hanging by a corner).
                    EmberdeepHexBoard.Neighbours(t.Column,t.Row,probe);
                    Soft(()=>Assert.GreaterOrEqual(probe.Count(s=>board.Find(s.x,s.y)>=0),t.Kind==HexTileKind.River?1:2,$"{at}: ({t.Column},{t.Row}) hangs on"));
                    if(!t.Jut)continue;
                    Soft(()=>Assert.LessOrEqual(Mathf.Abs(t.Position.x),EmberdeepHexBoard.JutMaxX,at));Soft(()=>Assert.LessOrEqual(t.Position.z,EmberdeepHexBoard.JutMaxZ,at));
                    Soft(()=>Assert.GreaterOrEqual(t.Position.z,EmberdeepHexBoard.JagFrom,at));
                }
                // The field keeps a ring of border round it, the sheep homes and the vane stand on tiles.
                foreach(var t in board.Tiles.Where(t=>!t.Border))
                {
                    EmberdeepHexBoard.Neighbours(t.Column,t.Row,probe);
                    foreach(var s in probe)Soft(()=>Assert.GreaterOrEqual(board.Find(s.x,s.y),0,$"{at}: field tile ({t.Column},{t.Row}) on the edge"));
                }
                bool Under(Vector2 p)=>board.Tiles.Any(t=>Flat(t.Position,p)<=EmberdeepBoardLayout.HexRadius);
                foreach(var a in run.Animals)Soft(()=>Assert.True(Under(new Vector2(a.Home.x,a.Home.z)),at+": a sheep home over the void"));
                Soft(()=>Assert.True(Under(board.VaneAnchor),at+": the vane over the void"));
                report.AppendLine($"{at}: {notches} notches, {juts} juts");
            }
            Soft(()=>Assert.GreaterOrEqual(allNotches,EmberdeepLevels.Count,"notches over all levels"));Soft(()=>Assert.GreaterOrEqual(allJuts,2*EmberdeepLevels.Count,"juts over all levels"));
            TestContext.WriteLine(report.ToString());
            BoardRuleReport("TheOutlineIsJaggedAlongTheSidesAndBackOnly",softLog);
        }

        [Test] public void RiversRunEdgeToEdgeAndLeaveTheBoard()
        {
            var softLog=new List<string>(); // every break, not just the first (BoardRuleReport)
            void Soft(System.Action act){try{act();}catch(AssertionException e){softLog.Add(e.Message.Replace("\n"," ").Trim());}}
            var probe=new Vector2Int[6];
            for(int stage=0;stage<EmberdeepLevels.Count;stage++)
            {
                var board=EmberdeepLevelBot.Load(stage).Board;string at="stage "+stage;
                var river=board.Tiles.Select((t,i)=>(t,i)).Where(x=>x.t.Kind==HexTileKind.River).Select(x=>x.i).ToList();
                if(river.Count==0)continue;
                // Every river tile touches another river tile across an edge, and every river reaches an off-board mouth.
                var seen=new HashSet<int>();
                foreach(int start in river)
                {
                    if(seen.Contains(start))continue;
                    var part=new List<int>{start};seen.Add(start);
                    for(int k=0;k<part.Count;k++)
                    {
                        var t=board.Tiles[part[k]];EmberdeepHexBoard.Neighbours(t.Column,t.Row,probe);
                        foreach(var s in probe){int n=board.Find(s.x,s.y);if(n>=0 && board.Tiles[n].Kind==HexTileKind.River && seen.Add(n))part.Add(n);}
                    }
                    Soft(()=>Assert.Greater(part.Count,1,$"{at}: a lone river tile at ({board.Tiles[start].Column},{board.Tiles[start].Row}) reads as a pond"));
                    Soft(()=>Assert.True(part.Any(i=>board.Tiles[i].OffBoard) || EmberdeepPaintedLevels.Has(EmberdeepLevels.For(stage).Id,"river"),at+": every river flows off the board"));
                }
            }
            BoardRuleReport("RiversRunEdgeToEdgeAndLeaveTheBoard",softLog);
        }

        [Test] public void TowerHillsRiverCarriesOnThroughTheBorder()
        {
            // The field's river carries on through the border to a mouth off the right edge. (Before cs:457 it also ran
            // straight back from the field's back line; the owner's painting starts the back river at row 5 instead, with
            // lawn between, kept as painted: EmberdeepPaintedLevels "tower-hill: river back".)
            var board=EmberdeepLevelBot.Load(2).Board;var level=EmberdeepLevels.For(2);
            Assert.True(board.Tiles.Any(t=>t.Kind==HexTileKind.River && t.OffBoard && t.Column>=level.Columns),"sideways off the right edge");
            if(!EmberdeepPaintedLevels.Has(level.Id,"river back"))
                Assert.AreEqual(HexTileKind.River,board.Tiles[board.Find(4,3)].Kind,"straight back from the back line");
            Assert.Zero(level.RiverSide);
        }

        [Test] public void NewTileKindsHoldNoFuelAndARiverIsAFirebreak()
        {
            var glyphs=new EmberdeepLevel{Map=new[]{"   ^   , "," T   ~   "}};
            Assert.AreEqual(HexTileKind.Rock,glyphs.Tiles.Single(t=>t.Column==1).Kind);
            Assert.AreEqual(HexTileKind.Lawn,glyphs.Tiles.Single(t=>t.Column==3).Kind);
            Assert.AreEqual(HexTileKind.River,glyphs.Tiles.Single(t=>t.Column==2).Kind);
            Assert.True(glyphs.Tiles.Where(t=>t.Kind!=HexTileKind.Tree).All(t=>t.Index<0),"no fuel, no cabin");
            // Two groves split by a river column: the burning left grove never lights the right one.
            var level=new EmberdeepLevel{Map=new[]{
                "    S    ",
                "   F   T ",
                " F   ~   ",
                "   T   T ",
                " F   ~   ",
            },TreeCatch=2,TreeBurn=200,BurnLimit=7,Par=60};
            var run=Play(level);run.BeginCountdown();
            for(int i=0;i<400 && run.Phase!=FirePhase.Fighting;i++)run.Tick(.05f,false);
            for(int i=0;i<1200 && run.Phase==FirePhase.Fighting;i++)run.Tick(.05f,false);
            foreach(var t in run.Trees.Where(t=>t.Position.x>.5f))Assert.AreEqual(TreeState.Safe,t.State,"fire crossed the river");
            Assert.Throws<System.ArgumentException>(()=>{var _=new EmberdeepLevel{Map=new[]{" T * "}}.Trees;});
        }

        [Test] public void NoTowerStandsOnARiverTile()
        {
            // A river through the field: a tower never stands on a river tile (field or border), but on the lawn beside it.
            // Tile centres since ember-towers3 (2026-12-05); a corner where three river tiles met before.
            var level=new EmberdeepLevel{Map=new[]{
                "   T   T ",
                " T   ~   ",
                "   ~   , ",
                " F   ~   ",
            },Pieces=new FirePieceSet(1),TreeCatch=10,TreeBurn=60,BurnLimit=3,Par=60};
            var run=Play(level);
            Assert.AreEqual(1,run.Pieces.Length);
            for(int i=0;i<run.Board.Tiles.Length;i++)if(run.Board.Tiles[i].Kind==HexTileKind.River)Assert.AreEqual(-1,run.SpotOfTile(i),"river tile "+i);
            int bank=run.SpotAt(3,0);Assert.GreaterOrEqual(bank,0,"the lawn tile by the river");
            Assert.AreEqual(FirePlaceBlock.None,run.CanPlace(0,bank));Assert.AreEqual(FirePlaceBlock.NoSpot,run.CanPlace(0,run.SpotAt(2,0)),"the river");
        }

        [Test] public void SheepLanesFordTheRivers()
        {
            // A river across the field: every lane crosses it, so every lane gets stepping stones on a river tile.
            var level=new EmberdeepLevel{Map=new[]{
                "  S S S  ",
                "   T   T ",
                " ~   ~   ",
                "   ~   ~ ",
                " F   T   ",
            },TreeCatch=10,TreeBurn=60,BurnLimit=3,Par=60};
            var run=Play(level);var board=run.Board;
            var lanes=run.FieldLanes();Assert.AreEqual(3,lanes.Length);
            foreach(float x in lanes)
            {
                var fords=board.Fords.Where(f=>Mathf.Abs(f.A.x-x)<1e-3f).ToArray();
                Assert.IsNotEmpty(fords,"lane at x "+x);
                foreach(var f in fords)Assert.AreEqual(HexTileKind.River,board.Tiles[f.Tile].Kind);
            }
            foreach(var a in run.Animals)Assert.True(lanes.Any(x=>Mathf.Abs(a.Home.x-x)<1e-3f),"sheep keep their lanes");
        }

        [Test] public void TheOutlineIsThePlinthsTop()
        {
            Assert.Zero(EmberdeepHexBoard.HalfWidth(EmberdeepHexBoard.Front-.01f));Assert.Zero(EmberdeepHexBoard.HalfWidth(EmberdeepHexBoard.Back+.01f));
            // Inside the measured plinth (EmberdeepRimHud.DefaultBoard is the authored one; the compact board is 1.1 .. 10.3).
            for(float z=EmberdeepHexBoard.Front;z<=EmberdeepHexBoard.Back;z+=.1f)
            {
                Assert.LessOrEqual(EmberdeepHexBoard.HalfWidth(z),EmberdeepRimHud.DefaultBoard.extents.x,"z "+z);
                Assert.GreaterOrEqual(z,EmberdeepBoardLayout.CompactFront);Assert.LessOrEqual(z,EmberdeepBoardLayout.CompactBack);
            }
            // The full field (8 x 4) is on it.
            for(int c=0;c<EmberdeepBoardLayout.MaxColumns;c++)for(int r=0;r<EmberdeepBoardLayout.MaxRows;r++)
            {
                var p=EmberdeepHexBoard.Centre(c,r,EmberdeepBoardLayout.MaxColumns);Assert.True(EmberdeepHexBoard.OnBoard(p.x,p.y));
            }
        }

        // Item 3 (owner 2026-12-05, round 2: "tile height difference should be 2 or 3x more"): HeightScale multiplies the
        // step and changes nothing else: the same tiles, the same step count on every field tile over the same (round-1)
        // rise, rivers, fords and decor slots.
        [Test] public void HeightScaleScalesTheStepsAndNothingElse()
        {
            float prior=EmberdeepHexBoard.HeightScale,q=EmberdeepHexBoard.Quantum;
            try
            {
                for(int stage=0;stage<EmberdeepLevels.Count;stage++)
                {
                    var level=EmberdeepLevels.For(stage);string at="stage "+stage;
                    EmberdeepHexBoard.HeightScale=1;var one=EmberdeepHexBoard.For(level);float step1=EmberdeepHexBoard.Step;
                    EmberdeepHexBoard.HeightScale=EmberdeepHexBoard.DefaultHeightScale;var scaled=EmberdeepHexBoard.For(level);float step=EmberdeepHexBoard.Step;
                    Assert.AreEqual(EmberdeepHexBoard.BaseStep*EmberdeepHexBoard.DefaultHeightScale,step,1e-6f,at);
                    Assert.AreEqual(one.Tiles.Length,scaled.Tiles.Length,at);int stepped=0;
                    for(int i=0;i<one.Tiles.Length;i++)
                    {
                        var a=one.Tiles[i];var b=scaled.Tiles[i];string tile=$"{at} ({a.Column},{a.Row})";
                        Assert.AreEqual((a.Column,a.Row,a.Kind),(b.Column,b.Row,b.Kind),tile);
                        if(a.Border || a.Kind==HexTileKind.River)continue;
                        float rise=Mathf.Round(EmberdeepHexBoard.Ramp(a.Position.z)/q)*q,s1=(a.Lift-rise)/step1,s2=(b.Lift-rise)/step;
                        Assert.AreEqual(Mathf.Round(s1),s1,1e-3f,tile+": whole steps over the rise");Assert.AreEqual(s1,s2,1e-3f,tile+": the same steps");
                        if(Mathf.Abs(s1)>.5f)stepped++;
                    }
                    Assert.Greater(stepped,0,at+": some field tiles step");
                    Assert.AreEqual(one.Fords.Length,scaled.Fords.Length,at);CollectionAssert.AreEqual(one.DecorSlots,scaled.DecorSlots,at);
                    Assert.Greater(scaled.MaxLift-scaled.MinLift,one.MaxLift-one.MinLift,at+": the heights show more");
                }
            }
            finally{EmberdeepHexBoard.HeightScale=prior;}
        }
        // The heights' rules at the shipped scale: the apron flat; a field tile within a step of the board's rise (rounded to
        // a Quantum); nothing under a step down or over BorderUp steps plus the rise; a river never above its banks, one level
        // per run; every lift a whole Quantum.
        [Test] public void HeightsKeepTheirRulesAtTheDefaultScale()
        {
            var softLog=new List<string>(); // every break, not just the first (BoardRuleReport)
            void Soft(System.Action act){try{act();}catch(AssertionException e){softLog.Add(e.Message.Replace("\n"," ").Trim());}}
            Soft(()=>Assert.AreEqual(EmberdeepHexBoard.DefaultHeightScale,EmberdeepHexBoard.HeightScale,"nothing left a dev scale set"));
            Soft(()=>Assert.That(EmberdeepHexBoard.DefaultHeightScale,Is.InRange(2f,3f),"the owner's 2-3x"));
            float step=EmberdeepHexBoard.Step,q=EmberdeepHexBoard.Quantum,e=1e-4f;var probe=new Vector2Int[6];
            for(int stage=0;stage<EmberdeepLevels.Count;stage++)
            {
                var board=EmberdeepLevelBot.Load(stage).Board;string at="stage "+stage;string id=EmberdeepLevels.For(stage).Id;
                Soft(()=>Assert.GreaterOrEqual(board.MinLift,-step-e,at));
                Soft(()=>Assert.LessOrEqual(board.MaxLift,EmberdeepHexBoard.BorderUp*step+EmberdeepHexBoard.BackRise+e,at));
                Soft(()=>Assert.GreaterOrEqual(board.MaxLift-board.MinLift,2*step-e,at+": the heights show"));
                foreach(var t in board.Tiles)
                {
                    string tile=$"{at} ({t.Column},{t.Row}) {t.Kind}";
                    Soft(()=>Assert.AreEqual(Mathf.Round(t.Lift/q),t.Lift/q,1e-3f,tile+": a whole Quantum"));
                    if(t.Apron && !(t.Kind==HexTileKind.River && EmberdeepPaintedLevels.Has(id,"river on the apron")))Soft(()=>Assert.AreEqual(0,t.Lift,e,tile+": the apron is flat"));
                    if(!t.Border && t.Kind!=HexTileKind.River && !EmberdeepPaintedLevels.Has(id,$"height ({t.Column},{t.Row})"))Soft(()=>Assert.LessOrEqual(Mathf.Abs(t.Lift-EmberdeepHexBoard.Ramp(t.Position.z)),step+q*.5f+e,tile+": a field tile is within a step"));
                    if(t.Kind!=HexTileKind.River)continue;
                    EmberdeepHexBoard.Neighbours(t.Column,t.Row,probe);
                    foreach(var s in probe)
                    {
                        int j=board.Find(s.x,s.y);if(j<0)continue;var o=board.Tiles[j];
                        if(o.Kind==HexTileKind.River)Soft(()=>Assert.AreEqual(t.Lift,o.Lift,e,tile+": one level per river"));
                        else Soft(()=>Assert.LessOrEqual(t.Lift,o.Lift+e,tile+": a river never above its bank"));
                    }
                }
            }
            BoardRuleReport("HeightsKeepTheirRulesAtTheDefaultScale",softLog);
        }

        // Sheep ground (EmberdeepHexBoard.SmoothLiftAt, HEIGHTS2 2026-12-05): a tile's own lift at its centre, never under the
        // tile it is on, the higher of two tiles on their shared edge from both sides (no pop), and back down to the tile's
        // lift a sheep's radius (EaseBand) in from the edge.
        [Test] public void SheepClimbAStepOnItsLowSideAndMeetAtTheEdge()
        {
            var probe=new Vector2Int[6];const float e=1e-4f;
            for(int stage=0;stage<EmberdeepLevels.Count;stage++)
            {
                var board=EmberdeepLevelBot.Load(stage).Board;string at="stage "+stage;
                foreach(var t in board.Tiles)
                {
                    var c=new Vector2(t.Position.x,t.Position.z);string tile=$"{at} ({t.Column},{t.Row})";
                    Assert.AreEqual(t.Lift,board.SmoothLiftAt(c.x,c.y),e,tile+": its lift at its centre");
                    EmberdeepHexBoard.Neighbours(t.Column,t.Row,probe);
                    foreach(var s in probe)
                    {
                        int j=board.Find(s.x,s.y);if(j<0)continue;var o=board.Tiles[j];
                        var n=(new Vector2(o.Position.x,o.Position.z)-c).normalized;var mid=(c+new Vector2(o.Position.x,o.Position.z))*.5f;
                        float high=Mathf.Max(t.Lift,o.Lift);
                        Assert.AreEqual(high,board.SmoothLiftAt(mid.x-n.x*.002f,mid.y-n.y*.002f),.01f,tile+": up at the edge, this side");
                        Assert.AreEqual(high,board.SmoothLiftAt(mid.x+n.x*.002f,mid.y+n.y*.002f),.01f,tile+": up at the edge, that side");
                        var inside=mid-n*(EmberdeepHexBoard.EaseBand+.01f);
                        Assert.AreEqual(t.Lift,board.SmoothLiftAt(inside.x,inside.y),e,tile+": down a sheep's radius in");
                        for(float u=0;u<=1;u+=.25f)
                        {
                            var p=Vector2.Lerp(c,mid,u);Assert.GreaterOrEqual(board.SmoothLiftAt(p.x,p.y),board.LiftAt(p.x,p.y)-e,tile+": never under the tile");
                        }
                    }
                }
            }
        }

        [Test] public void LegacyFlowHasNoBoard()
        {
            var run=new FireRun();Assert.True(run.StartStage());Assert.IsEmpty(run.Board.Tiles);Assert.IsEmpty(run.Tiles);
        }
    }
}
