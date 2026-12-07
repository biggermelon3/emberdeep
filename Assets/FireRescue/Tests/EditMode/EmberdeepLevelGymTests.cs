using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;

namespace FireRescue.Tests
{
    // The level gym (Docs/Emberdeep/LevelGym.md): its edits on a level asset without the UI (EmberdeepGymEdit: hex picking,
    // brushes, fill, rectangle, height, copy and paste at either column parity, the objects, the field's lattice, map
    // text, the order and its lesson checks), Undo per stroke, the fire preview, and a smoke test that opens the window
    // on the gym scene. Every test edits an in-memory level or order (never a shipped asset); the ones that read the
    // shipped levels only read them.
    public sealed class EmberdeepLevelGymTests
    {
        readonly List<Object> made=new List<Object>();
        [TearDown] public void Clean(){foreach(var o in made)if(o)Object.DestroyImmediate(o);made.Clear();}

        // The starter grove EmberdeepLevelTools.Create makes, in memory.
        EmberdeepLevelAsset Starter()
        {
            var a=ScriptableObject.CreateInstance<EmberdeepLevelAsset>();made.Add(a);
            a.Id="gym-test";a.NameEn="GYM TEST";
            a.ImportMap(new[]{"    S   S    ","   T   T   T "," T   F   T   ","   T   T   F "," T   T   T   "},0);
            a.AutoBorder();a.AutoHeights();a.BurnLimit=3;a.Par=60;a.Invalidate();
            return a;
        }
        EmberdeepLevelAsset Copy(string id)
        {
            var a=Object.Instantiate(EmberdeepLevelTools.Order.Levels.First(l=>l.Id==id));made.Add(a);return a;
        }
        static EmberdeepTileData Tile(EmberdeepLevelAsset a,int c,int r){Assert.True(EmberdeepGymEdit.TryTile(a,new Vector2Int(c,r),out var t),$"no tile at ({c},{r})");return t;}

        // ---- Hex picking --------------------------------------------------------------------------------------------
        [Test] public void APointPicksTheHexItIsIn([Values(3,6,7,8)] int columns)
        {
            var offsets=new[]{Vector2.zero,new Vector2(.3f,.2f),new Vector2(-.35f,-.15f),new Vector2(.1f,-.45f),new Vector2(-.5f,.1f)};
            for(int c=-3;c<columns+3;c++)for(int r=-3;r<8;r++)
            {
                var centre=EmberdeepHexBoard.Centre(c,r,columns);
                foreach(var o in offsets)Assert.AreEqual(new Vector2Int(c,r),EmberdeepGymEdit.Spot(centre.x+o.x,centre.y+o.y,columns),$"({c},{r}) + {o}");
            }
        }
        [Test] public void AxialShiftsKeepEveryNeighbour()
        {
            var n=new Vector2Int[6];
            for(int c=-3;c<9;c++)for(int r=-2;r<6;r++)
            {
                var s=new Vector2Int(c,r);Assert.AreEqual(s,EmberdeepGymEdit.FromAxial(EmberdeepGymEdit.ToAxial(s)));
                EmberdeepHexBoard.Neighbours(c,r,n);
                foreach(var shift in new[]{new Vector2Int(1,0),new Vector2Int(3,-1),new Vector2Int(-5,2),new Vector2Int(2,2)})
                {
                    var to=EmberdeepGymEdit.FromAxial(EmberdeepGymEdit.ToAxial(s)+shift);
                    var around=EmberdeepGymEdit.Neighbours(to);
                    foreach(var k in n)Assert.Contains(EmberdeepGymEdit.FromAxial(EmberdeepGymEdit.ToAxial(k)+shift),around,$"{k} of {s} shifted {shift}");
                }
            }
        }

        // ---- Brushes ------------------------------------------------------------------------------------------------
        [Test] public void EveryTileBrushLaysItsTileAndKeepsTheHeight()
        {
            var a=Starter();var spot=new Vector2Int(2,1);
            var t0=Tile(a,2,1);t0.Height=2;a.Tiles[EmberdeepGymEdit.IndexOf(a,spot)]=t0;
            foreach(GymBrush b in System.Enum.GetValues(typeof(GymBrush)))
            {
                if(!EmberdeepGymEdit.TileOf(b,out var kind,out bool field,out bool burning))continue;
                EmberdeepGymEdit.Paint(a,spot,b,out string why);Assert.IsNull(why,b.ToString());
                var t=Tile(a,2,1);
                Assert.AreEqual(kind,t.Kind,b.ToString());Assert.AreEqual(field,t.Field,b.ToString());Assert.AreEqual(burning,t.Burning,b.ToString());Assert.AreEqual(2,t.Height,b.ToString());
            }
        }
        [Test] public void APlayTileOutsideTheLatticePaintsInPlaceAndPlays()
        {
            // User request 2026-12-05: trees and grass go on any tile; the level still builds and the run places them.
            var a=Starter();int columns=a.Columns,lines=a.FieldLines;
            var left=new Vector2Int(-1,0);var behind=new Vector2Int(2,2);
            Assert.True(EmberdeepGymEdit.Paint(a,left,GymBrush.Tree,out string why));Assert.IsNull(why);
            Assert.True(EmberdeepGymEdit.Paint(a,behind,GymBrush.GrassOnFire,out why),"field line 4 of a 4-line field");Assert.IsNull(why);
            Assert.AreEqual(columns,a.Columns);Assert.AreEqual(lines,a.FieldLines,"the lattice does not change");
            var t=Tile(a,-1,0);Assert.AreEqual(HexTileKind.Tree,t.Kind);Assert.True(t.Field);
            var level=a.ToLevel();
            var tree=level.Trees.Single(c=>c.Column==-1 && c.Row==0);
            var run=new FireRun(goddessTutorial:true);Assert.True(run.StartPlaytest(level,0));
            var expected=new Vector2(EmberdeepBoardLayout.HexX(-1,columns),EmberdeepBoardLayout.HexZ(-1,0));
            Assert.True(run.Trees.Any(r=>(new Vector2(r.Position.x,r.Position.z)-expected).magnitude<1e-3f),"the run plants the tree on its own tile");
            Assert.AreEqual(-1,run.FieldTree(-1,0),"FieldTree knows only the lattice");
            Assert.DoesNotThrow(()=>EmberdeepHexBoard.For(level));
            Assert.True(EmberdeepGymEdit.Paint(a,new Vector2Int(-1,0),GymBrush.BorderRock,out why),"a border tile goes anywhere too");
            Assert.AreEqual(HexTileKind.Rock,Tile(a,-1,0).Kind);Assert.False(Tile(a,-1,0).Field);
            CollectionAssert.IsEmpty(a.Validate());
        }
        [Test] public void TheFrontStripAndTheSheepHomesAreRed()
        {
            var a=Starter();
            Assert.True(EmberdeepGymEdit.Danger(a,new Vector2Int(0,-1),out string why),"in front of the field");StringAssert.Contains("front strip",why);
            Assert.False(EmberdeepGymEdit.Danger(a,new Vector2Int(0,0),out _),"the front field line");
            Assert.False(EmberdeepGymEdit.Danger(a,new Vector2Int(-1,0),out _),"beside the field");
            var home=a.SheepHomes[0];int near=-1;
            for(int i=0;i<a.Tiles.Count;i++){var s=new Vector2Int(a.Tiles[i].Column,a.Tiles[i].Row);if((EmberdeepGymEdit.Centre(a,s)-home).magnitude<EmberdeepHexBoard.HomeKeepOut){near=i;break;}}
            Assert.GreaterOrEqual(near,0,"a tile within a home's reach");
            Assert.True(EmberdeepGymEdit.Danger(a,new Vector2Int(a.Tiles[near].Column,a.Tiles[near].Row),out why));StringAssert.Contains("sheep home",why);
        }
        [Test] public void EraseTurnsATileToBorderLawnAndRemoveDropsIt()
        {
            var a=Starter();
            Assert.True(EmberdeepGymEdit.Paint(a,new Vector2Int(2,1),GymBrush.EraseToLawn,out _));
            var t=Tile(a,2,1);Assert.AreEqual(HexTileKind.Lawn,t.Kind);Assert.False(t.Field);Assert.False(t.Burning);
            Assert.True(EmberdeepGymEdit.Paint(a,new Vector2Int(2,1),GymBrush.Remove,out _));
            Assert.AreEqual(-1,EmberdeepGymEdit.IndexOf(a,new Vector2Int(2,1)));
            Assert.False(EmberdeepGymEdit.Paint(a,new Vector2Int(2,1),GymBrush.Remove,out _),"nothing left to remove");
            Assert.False(EmberdeepGymEdit.Paint(a,new Vector2Int(2,1),GymBrush.EraseToLawn,out _),"erase never makes a tile");
        }
        [Test] public void ARectangleCoversItsColumnsAndRows()
        {
            var a=Starter();
            int n=EmberdeepGymEdit.Rectangle(a,new Vector2Int(3,1),new Vector2Int(1,0),GymBrush.Grass,out string why);
            Assert.AreEqual(6,n);Assert.IsNull(why);
            for(int c=1;c<=3;c++)for(int r=0;r<=1;r++)Assert.AreEqual(HexTileKind.Grass,Tile(a,c,r).Kind);
            Assert.AreEqual(HexTileKind.Tree,Tile(a,0,0).Kind);
            n=EmberdeepGymEdit.Rectangle(a,new Vector2Int(4,0),new Vector2Int(7,1),GymBrush.Clearing,out why);
            Assert.AreEqual(8,n,"columns 6 and 7, outside a 6-column field, take play tiles too (since 2026-12-05)");Assert.IsNull(why);
            Assert.True(Tile(a,7,1).Field);
        }
        [Test] public void FillFloodsOnlyTheConnectedMatchingTiles()
        {
            var a=Starter();
            EmberdeepGymEdit.Rectangle(a,new Vector2Int(0,0),new Vector2Int(1,1),GymBrush.Grass,out _);
            int n=EmberdeepGymEdit.Fill(a,new Vector2Int(0,0),GymBrush.Clearing,out _);
            Assert.AreEqual(4,n);
            Assert.AreEqual(HexTileKind.Tree,Tile(a,2,0).Kind,"the trees next to the grass stay");
            // An empty spot floods empty spots on the plinth only, and stops at MaxFill.
            var empty=ScriptableObject.CreateInstance<EmberdeepLevelAsset>();made.Add(empty);empty.Columns=6;empty.FieldLines=4;
            var spots=EmberdeepGymEdit.FillSpots(empty,new Vector2Int(2,0));
            Assert.That(spots.Count,Is.InRange(20,EmberdeepGymEdit.MaxFill));
            foreach(var s in spots)Assert.True(EmberdeepHexBoard.OnPlinth(EmberdeepHexBoard.Centre(s.x,s.y,6)));
        }
        [Test] public void HeightStepsClampAndInvalidateTheLevel()
        {
            var a=Starter();var before=a.Level;var spot=new Vector2Int(1,0);int h=Tile(a,1,0).Height;
            Assert.True(EmberdeepGymEdit.Raise(a,spot,1));Assert.AreEqual(h+1,Tile(a,1,0).Height);
            Assert.AreNotSame(before,a.Level,"the cached runtime level is rebuilt");
            for(int i=0;i<20;i++)EmberdeepGymEdit.Raise(a,spot,1);
            Assert.AreEqual(EmberdeepGymEdit.MaxHeight,Tile(a,1,0).Height);
            Assert.False(EmberdeepGymEdit.Raise(a,spot,1));
            for(int i=0;i<30;i++)EmberdeepGymEdit.Raise(a,spot,-1);
            Assert.AreEqual(EmberdeepGymEdit.MinHeight,Tile(a,1,0).Height);
            Assert.False(EmberdeepGymEdit.Raise(a,new Vector2Int(20,20),1),"no tile, no step");
        }

        // ---- Undo ---------------------------------------------------------------------------------------------------
        [Test] public void AStrokeIsOneUndoStepAndRedoBringsItBack()
        {
            var a=Starter();var before=a.Fingerprint();
            Undo.IncrementCurrentGroup();int group=Undo.GetCurrentGroup();
            EmberdeepGymEdit.Paint(a,new Vector2Int(0,0),GymBrush.GrassOnFire,out _);
            EmberdeepGymEdit.Paint(a,new Vector2Int(1,0),GymBrush.GrassOnFire,out _);
            EmberdeepGymEdit.Raise(a,new Vector2Int(2,0),1);
            EmberdeepGymEdit.ToggleTowerHint(a,EmberdeepGymEdit.Centre(a,new Vector2Int(2,0))+new Vector2(.5f,0));
            Undo.CollapseUndoOperations(group);
            var after=a.Fingerprint();Assert.AreNotEqual(before,after);
            Undo.PerformUndo();a.Invalidate();
            Assert.AreEqual(before,a.Fingerprint(),"one undo takes the whole stroke back");
            Assert.AreEqual(0,a.Towers);Assert.AreEqual(0,a.Level.Grass.Length);
            Undo.PerformRedo();a.Invalidate();
            Assert.AreEqual(after,a.Fingerprint());Assert.AreEqual(1,a.Towers);
        }

        // ---- Copy and paste -----------------------------------------------------------------------------------------
        [Test] public void PasteKeepsTheShapeAtEitherColumnParity([Values(0,1)] int parity)
        {
            var a=Starter();EmberdeepGymEdit.ResizeField(a,6,6); // room behind: from an odd anchor the clip's back tile lands a line further back
            EmberdeepGymEdit.Paint(a,new Vector2Int(0,0),GymBrush.Rock,out _);
            EmberdeepGymEdit.Paint(a,new Vector2Int(1,0),GymBrush.Grass,out _);
            EmberdeepGymEdit.Paint(a,new Vector2Int(0,1),GymBrush.River,out _);
            EmberdeepGymEdit.Raise(a,new Vector2Int(1,0),2);
            var clip=EmberdeepGymEdit.Copy(a,new Vector2Int(0,0),new Vector2Int(1,1));
            Assert.AreEqual(4,clip.Count);Assert.AreEqual(4,clip.TileCount);
            var at=new Vector2Int(2+parity,0);
            int n=EmberdeepGymEdit.Paste(a,clip,at,out int skipped);
            Assert.AreEqual(0,skipped);Assert.Greater(n,0);
            // Rock at the anchor; grass on its back-right neighbour (two steps up); river on the tile behind the anchor.
            var backRight=EmberdeepGymEdit.Neighbours(at)[5];
            Assert.AreEqual(HexTileKind.Rock,Tile(a,at.x,at.y).Kind);
            Assert.AreEqual(HexTileKind.Grass,Tile(a,backRight.x,backRight.y).Kind);
            Assert.AreEqual(Tile(a,1,0).Height,Tile(a,backRight.x,backRight.y).Height);
            Assert.AreEqual(HexTileKind.River,Tile(a,at.x,at.y+1).Kind);
        }
        [Test] public void APasteLandsFieldTilesOutsideTheFieldToo()
        {
            var a=Starter();var clip=EmberdeepGymEdit.Copy(a,new Vector2Int(0,0),new Vector2Int(1,1));
            EmberdeepGymEdit.Paste(a,clip,new Vector2Int(5,1),out int skipped);
            Assert.AreEqual(0,skipped);
            Assert.True(a.Tiles.Any(t=>t.Field && !EmberdeepGymEdit.InField(a,new Vector2Int(t.Column,t.Row))),"a field tile landed outside the lattice");
            Assert.DoesNotThrow(()=>{var l=a.ToLevel();_=l.Trees;});
        }
        [Test] public void EmptySpotsInAClipClearWhatTheyLandOn()
        {
            var a=Starter();
            EmberdeepGymEdit.Paint(a,new Vector2Int(-2,0),GymBrush.Remove,out _);
            var clip=EmberdeepGymEdit.Copy(a,new Vector2Int(-2,0),new Vector2Int(-2,0));
            Assert.AreEqual(0,clip.TileCount);
            EmberdeepGymEdit.Paste(a,clip,new Vector2Int(-4,0),out _);
            Assert.AreEqual(-1,EmberdeepGymEdit.IndexOf(a,new Vector2Int(-4,0)));
        }

        // ---- Objects ------------------------------------------------------------------------------------------------
        [Test] public void SheepHomesSnapToTheLanesAndAClickTogglesThem()
        {
            var a=Starter();int homes=a.SheepHomes.Count;
            var lane=new Vector2(EmberdeepGymEdit.LaneX(3,a.Columns),EmberdeepGymEdit.SheepLineZ(1,a.FieldLines));
            EmberdeepGymEdit.ToggleHome(a,lane+new Vector2(.2f,-.25f));
            Assert.AreEqual(homes+1,a.SheepHomes.Count);Assert.AreEqual(lane,a.SheepHomes[homes]);
            a.MapText(out var losses);CollectionAssert.IsEmpty(losses,"a snapped home is in the map text");
            EmberdeepGymEdit.ToggleHome(a,lane);Assert.AreEqual(homes,a.SheepHomes.Count);
            EmberdeepGymEdit.ToggleHome(a,lane+new Vector2(.25f,0),free:true);
            Assert.That((a.SheepHomes[homes]-(lane+new Vector2(.25f,0))).magnitude,Is.LessThan(.03f),"free: where clicked (to .05)");
        }
        [Test] public void EveryShippedHomeIsWhereTheLaneSnapPutsIt()
        {
            foreach(var l in EmberdeepLevelTools.Order.Levels)
                foreach(var h in l.SheepHomes)Assert.That((EmberdeepGymEdit.SnapHome(l,h)-h).magnitude,Is.LessThan(1e-4f),$"{l.NameEn} home {h}");
        }
        [Test] public void TowerHintsToggleOnTilesAndKeepTheTowerCount()
        {
            var a=Starter();var c=EmberdeepGymEdit.Centre(a,new Vector2Int(2,0));
            EmberdeepGymEdit.ToggleTowerHint(a,c+new Vector2(.35f,.05f));
            Assert.AreEqual(1,a.Towers);Assert.AreEqual(new EmberdeepSpot(2,0),a.TowerHints[0],"the tile under the click");
            // Anywhere on the same tile takes it off again.
            EmberdeepGymEdit.ToggleTowerHint(a,c+new Vector2(-.3f,-.2f));
            Assert.AreEqual(0,a.Towers);CollectionAssert.IsEmpty(a.TowerHints);
            // A tree tile is no tower spot: the checks say so (the bot refuses it).
            EmberdeepGymEdit.ToggleTowerHint(a,c);
            Assert.True(a.Validate().Any(p=>p.Contains("never stands on a tree tile")),string.Join(";",a.Validate()));
        }
        [Test] public void CabinSpotsAddAndRemove()
        {
            var a=Starter();
            EmberdeepGymEdit.ToggleCabinSpot(a,new Vector2(3.21f,4.43f));
            Assert.AreEqual(new Vector2(3.2f,4.45f),a.CabinSpots[0]);
            EmberdeepGymEdit.ToggleCabinSpot(a,new Vector2(3.3f,4.4f));CollectionAssert.IsEmpty(a.CabinSpots);
        }
        // ---- Turn cabin (owner item 5, 2026-12-06) --------------------------------------------------------------------
        [Test] public void ACabinTurnsByHexSidesAndAimsItsDoorAndUndoes()
        {
            var a=Starter();var spot=new Vector2Int(2,1);
            Assert.True(EmberdeepGymEdit.Paint(a,spot,GymBrush.Cabin,out _));var at=EmberdeepGymEdit.Centre(a,spot);
            Assert.True(EmberdeepGymEdit.FindCabin(a,at+new Vector2(.3f,.2f),out var cabin),"anywhere on the cabin's tile");
            Assert.False(cabin.Spot);Assert.AreEqual(0,EmberdeepGymEdit.YawOf(a,cabin),"a new cabin faces the player");
            Assert.False(EmberdeepGymEdit.FindCabin(a,EmberdeepGymEdit.Centre(a,new Vector2Int(0,0)),out _),"no cabin on a tree");
            Assert.True(EmberdeepGymEdit.TurnCabin(a,at,EmberdeepGymEdit.TurnStep));Assert.AreEqual(60,Tile(a,2,1).Yaw);
            Assert.True(EmberdeepGymEdit.TurnCabin(a,at,-EmberdeepGymEdit.TurnStep*2));Assert.AreEqual(300,Tile(a,2,1).Yaw,"back past 0 wraps");
            Assert.True(EmberdeepGymEdit.TurnCabin(a,at,EmberdeepGymEdit.FineStep));Assert.AreEqual(330,Tile(a,2,1).Yaw);
            Assert.False(EmberdeepGymEdit.TurnCabin(a,at,360),"a full turn changes nothing");
            Assert.False(EmberdeepGymEdit.TurnCabin(a,new Vector2(-30,-30),60),"no cabin there");
            Assert.AreEqual(330,a.ToLevel().CabinYaws[0],"the level reads it at once");
            // Aim: the door (0: toward the player, -z) points from the cabin to the mouse.
            Assert.AreEqual(0,EmberdeepGymEdit.AimYaw(Vector2.zero,new Vector2(0,-1),0));
            Assert.AreEqual(180,EmberdeepGymEdit.AimYaw(Vector2.zero,new Vector2(0,1),0));
            Assert.AreEqual(270,EmberdeepGymEdit.AimYaw(Vector2.zero,new Vector2(1,0),0),"door to the right");
            Assert.AreEqual(90,EmberdeepGymEdit.AimYaw(Vector2.zero,new Vector2(-1,0),0));
            Assert.AreEqual(330,EmberdeepGymEdit.AimYaw(Vector2.zero,new Vector2(.3f,-1),EmberdeepGymEdit.FineStep),"snapped to 30°");
            Assert.AreEqual(343,EmberdeepGymEdit.AimYaw(Vector2.zero,new Vector2(.3f,-1),0),"free: whole degrees");
            var door=Quaternion.Euler(0,EmberdeepGymEdit.AimYaw(Vector2.zero,new Vector2(.6f,.8f),0),0)*Vector3.back;
            Assert.AreEqual(.6f,door.x,.02f);Assert.AreEqual(.8f,door.z,.02f);
            // One turn is one undo step.
            Undo.IncrementCurrentGroup();EmberdeepGymEdit.TurnCabin(a,at,EmberdeepGymEdit.TurnStep);Assert.AreEqual(30,Tile(a,2,1).Yaw);
            Undo.PerformUndo();Assert.AreEqual(330,Tile(a,2,1).Yaw);
            Undo.PerformRedo();Assert.AreEqual(30,Tile(a,2,1).Yaw);
        }
        [Test] public void ACabinKeepsItsFacingThroughPaintPasteAutoBorderAndSpotEdits()
        {
            var a=Starter();var spot=new Vector2Int(2,1);
            EmberdeepGymEdit.Paint(a,spot,GymBrush.Cabin,out _);EmberdeepGymEdit.TurnCabin(a,EmberdeepGymEdit.Centre(a,spot),120);
            Assert.False(EmberdeepGymEdit.Paint(a,spot,GymBrush.Cabin,out _),"painting a cabin on it again changes nothing");
            Assert.AreEqual(120,Tile(a,2,1).Yaw);
            EmberdeepGymEdit.AutoBorder(a);EmberdeepGymEdit.AutoHeights(a);Assert.AreEqual(120,Tile(a,2,1).Yaw,"the generators keep it");
            var clip=EmberdeepGymEdit.Copy(a,spot,spot);
            Assert.True(EmberdeepGymEdit.Paint(a,new Vector2Int(4,1),GymBrush.Cabin,out _));Assert.AreEqual(0,Tile(a,4,1).Yaw);
            Assert.AreEqual(1,EmberdeepGymEdit.Paste(a,clip,new Vector2Int(4,1),out _),"a pasted cabin brings its facing over a plain one");
            Assert.AreEqual(120,Tile(a,4,1).Yaw);
            EmberdeepGymEdit.Paint(a,spot,GymBrush.Tree,out _);EmberdeepGymEdit.Paint(a,spot,GymBrush.Cabin,out _);
            Assert.AreEqual(0,Tile(a,2,1).Yaw,"a new cabin on a tree's tile faces the player");
            // Spots: one facing each, kept in step as they come and go.
            EmberdeepGymEdit.ToggleCabinSpot(a,new Vector2(-3.5f,2.4f));EmberdeepGymEdit.ToggleCabinSpot(a,new Vector2(3.5f,2.4f));
            Assert.AreEqual(2,a.CabinSpotYaws.Count);
            Assert.True(EmberdeepGymEdit.TurnCabin(a,new Vector2(3.4f,2.5f),-60));
            CollectionAssert.AreEqual(new[]{0f,300f},a.CabinSpotYaws);
            EmberdeepGymEdit.ToggleCabinSpot(a,new Vector2(-3.5f,2.4f));
            CollectionAssert.AreEqual(new[]{300f},a.CabinSpotYaws,"the removed spot's facing goes with it");
            var cabins=EmberdeepGymEdit.Cabins(a);
            CollectionAssert.AreEqual(a.ToLevel().CabinYaws,cabins.Select(c=>EmberdeepGymEdit.YawOf(a,c)).ToArray(),"the gym lists the cabins in the game's order");
            Assert.True(EmberdeepGymEdit.ResizeField(a,3,2));Assert.AreEqual(300,a.CabinSpotYaws[0],"a spot moves with the board, facing kept");
        }

        // ---- The field's lattice, generators, map text --------------------------------------------------------------
        [Test] public void ResizingTheFieldMovesTheHomesWithTheBoardAndStillBuilds()
        {
            var a=Starter();var home=a.SheepHomes[0];int lane=Mathf.RoundToInt((home.x-EmberdeepGymEdit.LaneX(0,a.Columns))/EmberdeepBoardLayout.ColumnSpacing);
            Assert.True(EmberdeepGymEdit.ResizeField(a,8,6));
            Assert.AreEqual(8,a.Columns);Assert.AreEqual(6,a.FieldLines);
            Assert.That((a.SheepHomes[0]-new Vector2(EmberdeepGymEdit.LaneX(lane,8),EmberdeepGymEdit.SheepLineZ(0,6))).magnitude,Is.LessThan(1e-4f),"the home keeps its lane and sheep line");
            CollectionAssert.IsEmpty(a.Validate());
            var field=a.Tiles.Where(t=>t.Field).ToList();
            Assert.True(EmberdeepGymEdit.ResizeField(a,4,2));
            CollectionAssert.AreEquivalent(field,a.Tiles.Where(t=>t.Field).ToList(),"a smaller lattice keeps every play tile (they play outside it)");
            Assert.True(a.Tiles.Any(t=>t.Field && !EmberdeepGymEdit.InField(a,new Vector2Int(t.Column,t.Row))));
            Assert.DoesNotThrow(()=>EmberdeepHexBoard.For(a.ToLevel()));
        }
        [Test] public void MapTextImportTakesPastedCodeAndRefusesBadText()
        {
            var a=Starter();var before=a.Fingerprint();
            Assert.Throws<System.ArgumentException>(()=>EmberdeepGymEdit.ImportMap(a,"  T Q  \n T   T ",0));
            Assert.AreEqual(before,a.Fingerprint(),"a bad map changes nothing");
            EmberdeepGymEdit.ImportMap(a,"Map=new[]{\n    \"  S S  \",\n    \" F   T \",\n    \"   g   \",\n    \" T   T \"},",1);
            Assert.AreEqual(3,a.Columns);Assert.AreEqual(3,a.FieldLines);Assert.AreEqual(2,a.SheepHomes.Count);Assert.AreEqual(1,a.AutoRiverSide);
            CollectionAssert.AreEqual(new[]{"  S S  "," F   T ","   g   "," T   T "},a.MapText(out _));
        }
        // Since cs:457 every shipped level carries hand-painted border tiles (play tiles on any tile), so none is its own
        // auto board any more; Auto border and Auto heights must still settle: a second run changes nothing.
        [Test] public void AutoBorderAndHeightsSettleOnAShippedLevel()
        {
            var a=Copy("stone-ford");
            EmberdeepGymEdit.AutoBorder(a);EmberdeepGymEdit.AutoHeights(a);var once=a.Fingerprint();
            EmberdeepGymEdit.AutoBorder(a);EmberdeepGymEdit.AutoHeights(a);
            Assert.AreEqual(once,a.Fingerprint());
        }

        // ---- Order --------------------------------------------------------------------------------------------------
        EmberdeepLevelOrder ShippedOrderCopy(){var o=Object.Instantiate(EmberdeepLevelTools.Order);made.Add(o);return o;}
        [Test] public void TheShippedOrderHasNoProblems()
        {
            var problems=EmberdeepGymEdit.OrderProblems(EmberdeepLevelTools.Order);
            CollectionAssert.IsEmpty(problems.Select(p=>p.ToString()));
        }
        [Test] public void OrderEditsMoveAddAndRemoveWithUndo()
        {
            var o=ShippedOrderCopy();var ids=o.Levels.Select(l=>l.Id).ToList();
            Undo.IncrementCurrentGroup();
            Assert.True(EmberdeepGymEdit.MoveInOrder(o,2,5));
            Assert.AreEqual(ids[2],o.Levels[5].Id);Assert.AreEqual(ids[3],o.Levels[2].Id);
            Undo.PerformUndo();
            CollectionAssert.AreEqual(ids,o.Levels.Select(l=>l.Id));
            var extra=Starter();
            Assert.True(EmberdeepGymEdit.AddToOrder(o,extra,1));Assert.AreEqual(1,o.Levels.IndexOf(extra));
            Assert.False(EmberdeepGymEdit.AddToOrder(o,extra),"never twice");
            Assert.True(EmberdeepGymEdit.RemoveFromOrder(o,1));CollectionAssert.AreEqual(ids,o.Levels.Select(l=>l.Id));
        }
        [Test] public void ALevelBeforeTheLessonItNeedsIsFlagged()
        {
            var o=ShippedOrderCopy();
            int tower=o.Levels.FindIndex(l=>l.Lesson==EmberdeepLesson.Tower),wind=o.Levels.FindIndex(l=>l.Lesson==EmberdeepLesson.Wind);
            EmberdeepGymEdit.MoveInOrder(o,wind,tower); // WINDY RIDGE (towers) before TOWER HILL
            var warnings=EmberdeepGymEdit.OrderProblems(o).Where(p=>!p.Error).Select(p=>p.Message).ToList();
            Assert.True(warnings.Any(w=>w.Contains("uses towers before")),string.Join("\n",warnings));
            var palm=ShippedOrderCopy();EmberdeepGymEdit.MoveInOrder(palm,0,3);
            Assert.True(EmberdeepGymEdit.OrderProblems(palm).Any(p=>p.Message.Contains("palm lesson")));
            var finale=ShippedOrderCopy();EmberdeepGymEdit.MoveInOrder(finale,finale.Levels.Count-1,0);
            Assert.True(EmberdeepGymEdit.OrderProblems(finale).Any(p=>p.Message.Contains("finale")));
        }

        // ---- Checks and stats ---------------------------------------------------------------------------------------
        [Test] public void ProblemsSayWhereTheyAre()
        {
            var a=Starter();
            var t=Tile(a,-2,0);t.Burning=true;t.Kind=HexTileKind.Rock;a.Tiles[EmberdeepGymEdit.IndexOf(a,new Vector2Int(-2,0))]=t;
            a.SheepHomes.Add(new Vector2(.3f,8.1f));
            var problems=EmberdeepGymEdit.Problems(a,0);
            Assert.True(problems.Any(p=>p.Error && p.Spot==new Vector2Int(-2,0)),string.Join("\n",problems));
            Assert.True(problems.Any(p=>!p.Error && p.Point==new Vector2(.3f,8.1f) && p.Message.Contains("off the lanes")));
            a.Towers=1;a.TowerHints.Clear();
            Assert.True(EmberdeepGymEdit.Problems(a,0).Any(p=>p.Message.Contains("tower hints")));
        }
        [Test] public void NoShippedLevelHasAnError()
        {
            var font=AssetDatabase.LoadAssetAtPath<Font>("Assets/FireRescue/Localization/Fonts/ZCOOLXiaoWei-Regular.ttf");
            var order=EmberdeepLevelTools.Order;
            for(int i=0;i<order.Levels.Count;i++)
            {
                var problems=EmberdeepGymEdit.Problems(order.Levels[i],i,font,20000).Select(p=>p.ToString())
                    .Where(p=>!EmberdeepPaintedLevels.Has(order.Levels[i].Id,p));
                CollectionAssert.IsEmpty(problems,order.Levels[i].NameEn);
            }
        }
        [Test] public void StatsCountTheBoard()
        {
            var a=Starter();var s=EmberdeepGymEdit.Count(a);
            Assert.AreEqual(12,s.Trees);Assert.AreEqual(2,s.TreeFires);Assert.AreEqual(12,s.FieldTiles);Assert.AreEqual(2,s.Sheep);
            Assert.AreEqual(a.Tiles.Count-12,s.BorderTiles);
        }

        // ---- Fire preview -------------------------------------------------------------------------------------------
        [Test] public void TheFirePreviewIsTheSimsOwnSpread()
        {
            var a=Copy("tower-hill");int stage=EmberdeepLevelTools.Order.IndexOf("tower-hill");
            var fire=EmberdeepGymFire.Simulate(a,stage,false);var again=EmberdeepGymFire.Simulate(a,stage,false);
            Assert.IsNull(fire.Error);
            CollectionAssert.AreEqual(fire.CatchAt,again.CatchAt,"deterministic");
            var level=a.ToLevel();int starts=level.Starts;
            Assert.AreEqual(starts,fire.CatchAt.Where((t,i)=>fire.Fuel[i] && t==0).Count(),"the starting fires are alight at 0");
            Assert.That(fire.FirstCatch,Is.EqualTo(a.TreeCatch).Within(.06f),"the first tree catches one TreeCatch in");
            for(int i=0;i<fire.CatchAt.Length;i++)Assert.That(fire.BurntAt[i],Is.GreaterThanOrEqualTo(fire.CatchAt[i]));
            Assert.Greater(fire.LimitAt,0f,"unanswered, TOWER HILL is lost");
            Assert.GreaterOrEqual(fire.BurntTreesAt(fire.LimitAt),a.BurnLimit);Assert.Less(fire.BurntTreesAt(fire.LimitAt-EmberdeepGymFire.Step),a.BurnLimit);
            var hinted=EmberdeepGymFire.Simulate(a,stage,true);
            Assert.LessOrEqual(hinted.TreesCaught,fire.TreesCaught,"the hint tower holds some back");
            var broken=Starter();broken.Tiles.RemoveAll(t=>t.Kind==HexTileKind.Tree);
            StringAssert.Contains("no trees",EmberdeepGymFire.Simulate(broken,0,false).Error);
        }

        // ---- Smoke: the window on the gym scene ---------------------------------------------------------------------
        [UnityTest] public IEnumerator TheWindowBuildsTheRealBoardInTheGymScene()
        {
            var level=EmberdeepLevelTools.Order.Levels[2];
            bool wasDirty=EditorUtility.IsDirty(level);string fingerprint=level.Fingerprint();
            Assert.True(System.IO.File.Exists(EmberdeepGymPreview.ScenePath),"the gym scene is in the project");
            var scene=EditorSceneManager.OpenScene(EmberdeepGymPreview.ScenePath,OpenSceneMode.Additive);
            var open=Resources.FindObjectsOfTypeAll<EmberdeepLevelGym>();
            var previous=open.Length>0?open[0].Asset:null; // the designer's own window, if open: put its level back after
            EmberdeepLevelGym window=null;
            try
            {
                Assert.NotNull(EmberdeepGymPreview.FindRoot());
                window=EditorWindow.GetWindow<EmberdeepLevelGym>();window.Select(level);
                for(int i=0;i<30 && (window.Preview==null || window.Preview.Run==null || window.Preview.Run.Level?.Id!=level.Id);i++)yield return null;
                var preview=window.Preview;
                Assert.NotNull(preview.Run,preview.Error);Assert.AreEqual(level.Id,preview.Run.Level.Id);
                Assert.That(preview.Vertices,Is.InRange(1000,EmberdeepGymEdit.VertexBudget));
                var built=EmberdeepGymPreview.FindRoot().GetChild(0);
                Assert.AreEqual(level.ToLevel().Trees.Length,built.Find("Trees").childCount);
                Assert.True((built.gameObject.hideFlags&HideFlags.DontSaveInEditor)!=0,"the board is never saved into the scene");
                Assert.AreEqual(0,built.GetComponentsInChildren<AudioSource>(true).Length);
                Assert.AreEqual(EmberdeepTimeOfDay.HourOf(level.Level,2),preview.Hour,.001f);
                Assert.False(scene.isDirty,"building the board leaves the scene clean");
                window.Pick(GymBrush.Grass);window.Pick(GymTool.Fill);
                Assert.AreEqual(fingerprint,level.Fingerprint());Assert.AreEqual(wasDirty,EditorUtility.IsDirty(level),"looking never edits");
                // Every panel drawn for every shipped level: no control writes a value back just by being drawn.
                var order=EmberdeepLevelTools.Order;bool orderDirty=EditorUtility.IsDirty(order);var ids=order.Levels.Select(l=>l.Id).ToList();
                foreach(var l in order.Levels)
                {
                    string fp=l.Fingerprint(),text=l.Id+l.NameEn+l.NameZh+l.ChipEn+l.ChipZh+l.Notes+l.ChipIcon+string.Join(",",l.ToLevel().CabinYaws);bool dirty=EditorUtility.IsDirty(l);
                    window.Select(l);
                    foreach(EmberdeepLevelGym.Tab panel in System.Enum.GetValues(typeof(EmberdeepLevelGym.Tab)))
                    {
                        window.Panel=panel;
                        window.SendEvent(new Event{type=EventType.Layout});window.SendEvent(new Event{type=EventType.Repaint});
                    }
                    Assert.AreEqual(fp,l.Fingerprint(),l.NameEn);Assert.AreEqual(text,l.Id+l.NameEn+l.NameZh+l.ChipEn+l.ChipZh+l.Notes+l.ChipIcon+string.Join(",",l.ToLevel().CabinYaws),l.NameEn);
                    Assert.AreEqual(dirty,EditorUtility.IsDirty(l),l.NameEn+": drawn, not edited");
                }
                CollectionAssert.AreEqual(ids,order.Levels.Select(l=>l.Id));Assert.AreEqual(orderDirty,EditorUtility.IsDirty(order));
                window.Panel=EmberdeepLevelGym.Tab.Paint;
            }
            finally
            {
                if(window){if(open.Length>0)window.Select(previous);else window.Close();}
                EmberdeepTimeOfDay.ClearGlobals();
                EditorSceneManager.CloseScene(scene,true);
            }
        }
    }
}
