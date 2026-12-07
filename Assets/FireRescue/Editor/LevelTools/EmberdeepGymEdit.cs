using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

namespace FireRescue
{
    // What the level gym's palette paints (Docs/Emberdeep/LevelGym.md). Field kinds go in the play area (they must sit in
    // the field's lattice); border kinds are scenery; the two erasers act on existing tiles only; the objects are not
    // tiles (sheep homes, cabins off the grid, Plan hints); Turn cabin turns a cabin tile or spot (2026-12-06).
    public enum GymBrush
    {
        Tree, TreeOnFire, Grass, GrassOnFire, Clearing, Cabin, Rock, River, Lawn,
        BorderLawn, BorderRock, BorderRiver,
        EraseToLawn, Remove,
        SheepHome, CabinSpot, TowerHint,
        CabinTurn,
    }
    // How a brush is laid: click and drag, flood fill, a column x row rectangle, height steps, or a region to copy.
    public enum GymTool { Paint, Fill, Rectangle, Height, Select }

    // One problem the gym lists (Validate, the order, its own checks). Spot / Point say where it is, when it is somewhere.
    public readonly struct GymProblem
    {
        public readonly string Message;public readonly bool Error;public readonly Vector2Int? Spot;public readonly Vector2? Point;
        public GymProblem(string message,bool error,Vector2Int? spot=null,Vector2? point=null){Message=message;Error=error;Spot=spot;Point=point;}
        public override string ToString()=>(Error?"error: ":"warning: ")+Message;
    }

    // The level gym's edits on a level asset, without UI: hex picking, what a brush, the fill, a rectangle, a paste or a
    // height step does to EmberdeepLevelAsset.Tiles, the object lists (homes, cabin spots, hints), the field's lattice,
    // the order, and the gym's own checks and stats. Each edit records Undo on the asset first (Undo.RecordObject: one
    // undo group per stroke, the window collapses them) and Invalidate()s it after. The window (EmberdeepLevelGym) and the
    // EditMode tests (EmberdeepLevelGymTests) both go through here.
    public static class EmberdeepGymEdit
    {
        public const int MinHeight=-4, MaxHeight=8;
        // Snap radii (board units): a click this near an existing home / cabin spot / hint removes it.
        public const float HomeSnap=.35f, CabinSnap=.35f;
        // Sheep lines a home may sit on (behind the back field line, RowSpacing apart).
        public const int SheepLines=3;
        // The tile mesh budget (HEIGHTS2-scale.md: 16.5-26.7k per shipped level).
        public const int VertexBudget=30000;

        // ---- Hex lattice --------------------------------------------------------------------------------------------
        // The lattice spot whose hexagon holds board point (x, z): the nearest centre (EmberdeepHexBoard.TileAt's search,
        // for spots with or without a tile).
        public static Vector2Int Spot(float x,float z,int columns)
        {
            int c0=Mathf.RoundToInt(x/EmberdeepBoardLayout.ColumnSpacing+(columns-1)*.5f);
            var best=Vector2Int.zero;float bestD=float.PositiveInfinity;
            for(int c=c0-1;c<=c0+1;c++)
            {
                int r0=Mathf.RoundToInt((z-EmberdeepBoardLayout.FrontRowZ)/EmberdeepBoardLayout.RowSpacing-((c&1)!=0?.5f:0));
                for(int r=r0-1;r<=r0+1;r++)
                {
                    var p=EmberdeepHexBoard.Centre(c,r,columns);float d=(p.x-x)*(p.x-x)+(p.y-z)*(p.y-z);
                    if(d<bestD){bestD=d;best=new Vector2Int(c,r);}
                }
            }
            return best;
        }
        public static Vector2 Centre(EmberdeepLevelAsset asset,Vector2Int spot)=>EmberdeepHexBoard.Centre(spot.x,spot.y,asset.Columns);
        // Offset (column, row; odd columns half a row back) <-> axial coordinates, where a shift keeps a shape's shape
        // (copy / paste at any column parity).
        public static Vector2Int ToAxial(Vector2Int spot)=>new Vector2Int(spot.x,spot.y-(spot.x-(spot.x&1))/2);
        public static Vector2Int FromAxial(Vector2Int axial)=>new Vector2Int(axial.x,axial.y+(axial.x-(axial.x&1))/2);
        // In the field's lattice: columns 0..Columns-1, field lines 0..FieldLines-1 (line = 2 row + odd column).
        public static bool InField(EmberdeepLevelAsset asset,Vector2Int spot)
        {
            int line=2*spot.y+(spot.x&1);
            return spot.x>=0 && spot.x<asset.Columns && line>=0 && line<asset.FieldLines;
        }
        public static int IndexOf(EmberdeepLevelAsset asset,Vector2Int spot)
        {
            var tiles=asset.Tiles;for(int i=0;i<tiles.Count;i++)if(tiles[i].Column==spot.x && tiles[i].Row==spot.y)return i;
            return -1;
        }
        public static bool TryTile(EmberdeepLevelAsset asset,Vector2Int spot,out EmberdeepTileData tile)
        {
            int i=IndexOf(asset,spot);tile=i>=0?asset.Tiles[i]:default;return i>=0;
        }
        static readonly Vector2Int[] probe=new Vector2Int[6];
        public static Vector2Int[] Neighbours(Vector2Int spot){var n=new Vector2Int[6];EmberdeepHexBoard.Neighbours(spot.x,spot.y,n);return n;}

        // ---- Brushes ------------------------------------------------------------------------------------------------
        // The tile a brush lays (false: not a tile brush).
        public static bool TileOf(GymBrush brush,out HexTileKind kind,out bool field,out bool burning)
        {
            field=true;burning=false;kind=HexTileKind.Lawn;
            switch(brush)
            {
                case GymBrush.Tree:kind=HexTileKind.Tree;return true;
                case GymBrush.TreeOnFire:kind=HexTileKind.Tree;burning=true;return true;
                case GymBrush.Grass:kind=HexTileKind.Grass;return true;
                case GymBrush.GrassOnFire:kind=HexTileKind.Grass;burning=true;return true;
                case GymBrush.Clearing:kind=HexTileKind.Clearing;return true;
                case GymBrush.Cabin:kind=HexTileKind.Cabin;return true;
                case GymBrush.Rock:kind=HexTileKind.Rock;return true;
                case GymBrush.River:kind=HexTileKind.River;return true;
                case GymBrush.Lawn:kind=HexTileKind.Lawn;return true;
                case GymBrush.BorderLawn:kind=HexTileKind.Lawn;field=false;return true;
                case GymBrush.BorderRock:kind=HexTileKind.Rock;field=false;return true;
                case GymBrush.BorderRiver:kind=HexTileKind.River;field=false;return true;
                default:return false;
            }
        }
        public static bool IsTileBrush(GymBrush brush)=>brush<=GymBrush.Remove;
        public static bool IsObjectBrush(GymBrush brush)=>brush>=GymBrush.SheepHome;

        // Lays one brush on one spot, no Undo (the callers record it). Returns true when the asset changed; why says why
        // a spot was refused (no brush refuses a spot since 2026-12-05; kept for the callers).
        static bool Apply(EmberdeepLevelAsset asset,Vector2Int spot,GymBrush brush,ref string why)
        {
            int i=IndexOf(asset,spot);
            if(brush==GymBrush.Remove)
            {
                if(i<0)return false;
                asset.Tiles.RemoveAt(i);return true;
            }
            if(brush==GymBrush.EraseToLawn)
            {
                if(i<0)return false;
                var old=asset.Tiles[i];var lawn=new EmberdeepTileData(spot.x,spot.y,HexTileKind.Lawn,false,false,old.Height);
                if(Same(old,lawn))return false;
                asset.Tiles[i]=lawn;return true;
            }
            if(!TileOf(brush,out var kind,out bool field,out bool burning))return false;
            // Any tile takes any brush (user request 2026-12-05): a field tile outside the lattice plays like one inside
            // (EmberdeepLevel.ParseExplicit); Danger marks the spots where it gets in the way.
            var tile=new EmberdeepTileData(spot.x,spot.y,kind,field,burning,i>=0?asset.Tiles[i].Height:0);
            if(i>=0 && asset.Tiles[i].Kind==kind)tile.Yaw=asset.Tiles[i].Yaw; // a cabin painted over a cabin keeps its facing
            if(i<0){asset.Tiles.Add(tile);return true;}
            if(Same(asset.Tiles[i],tile))return false;
            asset.Tiles[i]=tile;return true;
        }
        // A brush that lays a play tile (field tiles: trees, grass, fires, clearings, cabins, rock, river, lawn).
        public static bool LaysFieldTile(GymBrush brush)=>TileOf(brush,out _,out bool field,out _) && field;
        // Where a play tile gets in the way (red in the gym; nothing is refused): the flat strip in front of the field (the
        // tower tray, the pump and the sheep bank stand there), a sheep home's reach, or past the board's edge. why: which.
        public static bool Danger(EmberdeepLevelAsset asset,Vector2Int spot,out string why)
        {
            why=null;var p=Centre(asset,spot);
            if(p.y<EmberdeepBoardLayout.FrontRowZ-.05f){why="the front strip: the tower tray, the pump and the sheep bank stand here";return true;}
            foreach(var h in asset.SheepHomes)if((h-p).sqrMagnitude<EmberdeepHexBoard.HomeKeepOut*EmberdeepHexBoard.HomeKeepOut){why="a sheep home: the sheep stand here";return true;}
            if(!EmberdeepHexBoard.OnPlinth(p)){why="past the board's edge";return true;}
            return false;
        }
        static bool Same(EmberdeepTileData a,EmberdeepTileData b)=>a.Column==b.Column && a.Row==b.Row && a.Kind==b.Kind && a.Field==b.Field && a.Burning==b.Burning && a.Height==b.Height && a.Yaw==b.Yaw;
        static void Record(UnityEngine.Object o,string what){if(o)Undo.RecordObject(o,what);}
        static bool Done(EmberdeepLevelAsset asset,bool changed)
        {
            if(changed){asset.Invalidate();EditorUtility.SetDirty(asset);}
            return changed;
        }

        // One brush on one spot (a click, or one spot of a drag).
        public static bool Paint(EmberdeepLevelAsset asset,Vector2Int spot,GymBrush brush,out string why)
        {
            why=null;Record(asset,"Gym paint "+brush);
            return Done(asset,Apply(asset,spot,brush,ref why));
        }
        // Every spot of a column x row rectangle (offset coordinates, so its top and bottom zigzag with the columns).
        public static int Rectangle(EmberdeepLevelAsset asset,Vector2Int a,Vector2Int b,GymBrush brush,out string why)
        {
            why=null;Record(asset,"Gym rectangle "+brush);int n=0;string refused=null;
            foreach(var s in RectSpots(a,b))if(Apply(asset,s,brush,ref refused))n++;
            if(refused!=null)why=n>0?"spots outside the field's lattice were left as they were":refused;
            Done(asset,n>0);return n;
        }
        public static IEnumerable<Vector2Int> RectSpots(Vector2Int a,Vector2Int b)
        {
            int c0=Mathf.Min(a.x,b.x),c1=Mathf.Max(a.x,b.x),r0=Mathf.Min(a.y,b.y),r1=Mathf.Max(a.y,b.y);
            for(int r=r0;r<=r1;r++)for(int c=c0;c<=c1;c++)yield return new Vector2Int(c,r);
        }
        // Flood fill from a spot: over the connected tiles that match it (kind, field, burning), or over the connected
        // empty spots on the plinth when it has no tile. At most MaxFill spots.
        public const int MaxFill=400;
        public static int Fill(EmberdeepLevelAsset asset,Vector2Int start,GymBrush brush,out string why)
        {
            why=null;var spots=FillSpots(asset,start);
            Record(asset,"Gym fill "+brush);int n=0;string refused=null;
            foreach(var s in spots)if(Apply(asset,s,brush,ref refused))n++;
            if(refused!=null)why=n>0?"spots outside the field's lattice were left as they were":refused;
            Done(asset,n>0);return n;
        }
        public static List<Vector2Int> FillSpots(EmberdeepLevelAsset asset,Vector2Int start)
        {
            var map=new Dictionary<Vector2Int,EmberdeepTileData>();foreach(var t in asset.Tiles)map[new Vector2Int(t.Column,t.Row)]=t;
            bool empty=!map.TryGetValue(start,out var like);
            bool Match(Vector2Int s)
            {
                if(empty)return !map.ContainsKey(s) && EmberdeepHexBoard.OnPlinth(EmberdeepHexBoard.Centre(s.x,s.y,asset.Columns));
                return map.TryGetValue(s,out var t) && t.Kind==like.Kind && t.Field==like.Field && t.Burning==like.Burning;
            }
            var list=new List<Vector2Int>();var seen=new HashSet<Vector2Int>{start};var queue=new Queue<Vector2Int>();
            if(!Match(start))return list;
            queue.Enqueue(start);
            while(queue.Count>0 && list.Count<MaxFill)
            {
                var s=queue.Dequeue();list.Add(s);
                EmberdeepHexBoard.Neighbours(s.x,s.y,probe);
                foreach(var n in probe)if(seen.Add(n) && Match(n))queue.Enqueue(n);
            }
            return list;
        }
        // One height step up (+1) or down (-1) on a tile (none on an empty spot).
        public static bool Raise(EmberdeepLevelAsset asset,Vector2Int spot,int steps)
        {
            int i=IndexOf(asset,spot);if(i<0 || steps==0)return false;
            var t=asset.Tiles[i];int h=Mathf.Clamp(t.Height+steps,MinHeight,MaxHeight);if(h==t.Height)return false;
            Record(asset,steps>0?"Gym raise":"Gym lower");t.Height=h;asset.Tiles[i]=t;return Done(asset,true);
        }

        // ---- Copy and paste -----------------------------------------------------------------------------------------
        // A copied region: every spot of the selection (axial offset from its first corner), with its tile or empty.
        public sealed class Clip
        {
            public readonly List<Vector2Int> Offsets=new List<Vector2Int>();
            public readonly List<EmberdeepTileData?> Tiles=new List<EmberdeepTileData?>();
            public int Count=>Offsets.Count;
            public int TileCount{get{int n=0;foreach(var t in Tiles)if(t.HasValue)n++;return n;}}
        }
        public static Clip Copy(EmberdeepLevelAsset asset,Vector2Int a,Vector2Int b)
        {
            var clip=new Clip();var origin=ToAxial(new Vector2Int(Mathf.Min(a.x,b.x),Mathf.Min(a.y,b.y)));
            foreach(var s in RectSpots(a,b))
            {
                clip.Offsets.Add(ToAxial(s)-origin);
                clip.Tiles.Add(TryTile(asset,s,out var t)?t:(EmberdeepTileData?)null);
            }
            return clip;
        }
        // The spots a paste at `at` (the clip's first corner) covers.
        public static IEnumerable<Vector2Int> PasteSpots(Clip clip,Vector2Int at)
        {
            var origin=ToAxial(at);foreach(var o in clip.Offsets)yield return FromAxial(origin+o);
        }
        // Lays the clip with its first corner at `at`: its tiles replace what is there, its empty spots clear it. Play
        // tiles land anywhere (since 2026-12-05); skipped stays 0 and is kept for the callers.
        public static int Paste(EmberdeepLevelAsset asset,Clip clip,Vector2Int at,out int skipped)
        {
            skipped=0;if(clip==null || clip.Count==0)return 0;
            Record(asset,"Gym paste");var origin=ToAxial(at);int n=0;
            for(int k=0;k<clip.Count;k++)
            {
                var s=FromAxial(origin+clip.Offsets[k]);int i=IndexOf(asset,s);
                if(!clip.Tiles[k].HasValue){if(i>=0){asset.Tiles.RemoveAt(i);n++;}continue;}
                var t=clip.Tiles[k].Value;t.Column=s.x;t.Row=s.y;
                if(i<0){asset.Tiles.Add(t);n++;}
                else if(!Same(asset.Tiles[i],t)){asset.Tiles[i]=t;n++;}
            }
            Done(asset,n>0);return n;
        }

        // ---- Objects: sheep homes, cabins off the grid, Plan hints --------------------------------------------------
        // Sheep homes sit in the lanes between columns (lane g: half a column left of column g), on sheep lines behind the
        // back field line (EmberdeepLevel's map key: 1.05 behind it, then RowSpacing apart).
        public static float LaneX(int lane,int columns)=>EmberdeepBoardLayout.HexX(lane,columns)-EmberdeepBoardLayout.ColumnSpacing*.5f;
        public static float SheepLineZ(int line,int fieldLines)=>EmberdeepLevel.LineZ(fieldLines-1)+1.05f+line*EmberdeepBoardLayout.RowSpacing;
        public static Vector2 SnapHome(EmberdeepLevelAsset asset,Vector2 p)
        {
            int lane=Mathf.Clamp(Mathf.RoundToInt((p.x-LaneX(0,asset.Columns))/EmberdeepBoardLayout.ColumnSpacing),0,asset.Columns);
            int line=Mathf.Clamp(Mathf.RoundToInt((p.y-SheepLineZ(0,asset.FieldLines))/EmberdeepBoardLayout.RowSpacing),0,SheepLines-1);
            return new Vector2(LaneX(lane,asset.Columns),SheepLineZ(line,asset.FieldLines));
        }
        static int Nearest(List<Vector2> list,Vector2 p,float within)
        {
            int best=-1;float bestD=within*within;
            for(int i=0;i<list.Count;i++){float d=(list[i]-p).sqrMagnitude;if(d<=bestD){bestD=d;best=i;}}
            return best;
        }
        // A click with the sheep home brush: removes the home there, else adds one (snapped to a lane unless free).
        public static bool ToggleHome(EmberdeepLevelAsset asset,Vector2 p,bool free=false)
        {
            Record(asset,"Gym sheep home");
            int i=Nearest(asset.SheepHomes,p,HomeSnap);
            if(i>=0)asset.SheepHomes.RemoveAt(i);else asset.SheepHomes.Add(free?Round(p):SnapHome(asset,p));
            return Done(asset,true);
        }
        public static bool ToggleCabinSpot(EmberdeepLevelAsset asset,Vector2 p)
        {
            Record(asset,"Gym cabin spot");
            int i=Nearest(asset.CabinSpots,p,CabinSnap);
            if(i>=0){asset.CabinSpots.RemoveAt(i);if(i<asset.CabinSpotYaws.Count)asset.CabinSpotYaws.RemoveAt(i);}
            else asset.CabinSpots.Add(Round(p));
            SyncSpotYaws(asset);
            return Done(asset,true);
        }
        // One facing per cabin spot (a new spot faces 0).
        static void SyncSpotYaws(EmberdeepLevelAsset asset)
        {
            asset.CabinSpotYaws??=new List<float>();
            while(asset.CabinSpotYaws.Count<asset.CabinSpots.Count)asset.CabinSpotYaws.Add(0);
            if(asset.CabinSpotYaws.Count>asset.CabinSpots.Count)asset.CabinSpotYaws.RemoveRange(asset.CabinSpots.Count,asset.CabinSpotYaws.Count-asset.CabinSpots.Count);
        }

        // ---- Cabin facing (owner item 5, 2026-12-06) ------------------------------------------------------------------
        // A cabin's facing is degrees about up, clockwise seen from above; 0 is the kit's own, the door toward the player.
        // A cabin tile keeps it in its EmberdeepTileData.Yaw, a cabin spot in CabinSpotYaws. Looks only: the game turns the
        // model (FireDiorama.CreateCabin), nothing in the sim reads it, the Fingerprint leaves it out.
        // The Turn cabin brush: a click turns one hex side (TurnStep), Ctrl half a side (FineStep), Shift the other way;
        // dragging from a cabin aims its door at the mouse in FineStep steps (Ctrl: free, whole degrees).
        public const float TurnStep=60, FineStep=30, CabinPick=.6f;
        // A cabin the gym can turn: an off-grid spot (Index into CabinSpots) or a cabin tile (Index into Tiles); At = its
        // board x, z (a tile's middle).
        public readonly struct GymCabin
        {
            public readonly bool Spot;public readonly int Index;public readonly Vector2 At;
            public GymCabin(bool spot,int index,Vector2 at){Spot=spot;Index=index;At=at;}
            public override string ToString()=>Spot?$"cabin spot {Index+1}":$"cabin tile {Index}";
        }
        // The cabin at board point p: a cabin spot within CabinPick first (a spot may stand on any tile), else the cabin
        // tile under p.
        public static bool FindCabin(EmberdeepLevelAsset asset,Vector2 p,out GymCabin cabin)
        {
            int s=Nearest(asset.CabinSpots,p,CabinPick);
            if(s>=0){cabin=new GymCabin(true,s,asset.CabinSpots[s]);return true;}
            var spot=Spot(p.x,p.y,asset.Columns);int i=IndexOf(asset,spot);
            if(i>=0 && asset.Tiles[i].Kind==HexTileKind.Cabin){cabin=new GymCabin(false,i,Centre(asset,spot));return true;}
            cabin=default;return false;
        }
        // Every cabin in the game's order (FireRun.Props, EmberdeepLevel.Cabins): the field's cabin tiles front line first,
        // left to right, then the spots.
        public static List<GymCabin> Cabins(EmberdeepLevelAsset asset)
        {
            var list=new List<GymCabin>();var tiles=new List<int>();
            for(int i=0;i<asset.Tiles.Count;i++)if(asset.Tiles[i].Field && asset.Tiles[i].Kind==HexTileKind.Cabin)tiles.Add(i);
            int Line(int i)=>2*asset.Tiles[i].Row+(asset.Tiles[i].Column&1);
            tiles.Sort((a,b)=>Line(a)!=Line(b)?Line(a).CompareTo(Line(b)):asset.Tiles[a].Column.CompareTo(asset.Tiles[b].Column));
            foreach(int i in tiles)list.Add(new GymCabin(false,i,Centre(asset,new Vector2Int(asset.Tiles[i].Column,asset.Tiles[i].Row))));
            for(int s=0;s<asset.CabinSpots.Count;s++)list.Add(new GymCabin(true,s,asset.CabinSpots[s]));
            return list;
        }
        public static float YawOf(EmberdeepLevelAsset asset,GymCabin cabin)
        {
            if(cabin.Spot)return cabin.Index<asset.CabinSpotYaws.Count?asset.CabinSpotYaws[cabin.Index]:0;
            return cabin.Index>=0 && cabin.Index<asset.Tiles.Count?asset.Tiles[cabin.Index].Yaw:0;
        }
        // 0 <= yaw < 360, to a tenth of a degree.
        public static float NormalizeYaw(float yaw)
        {
            yaw%=360;if(yaw<0)yaw+=360;yaw=Mathf.Round(yaw*10)/10;
            return yaw>=360 || yaw==0?0:yaw; // never -0
        }
        // Sets a cabin's facing (Undo, Invalidate). False: it already faces that way.
        public static bool SetCabinYaw(EmberdeepLevelAsset asset,GymCabin cabin,float yaw)
        {
            yaw=NormalizeYaw(yaw);if(Mathf.Abs(Mathf.DeltaAngle(YawOf(asset,cabin),yaw))<.05f)return false;
            Record(asset,"Gym turn cabin");
            if(cabin.Spot){SyncSpotYaws(asset);asset.CabinSpotYaws[cabin.Index]=yaw;}
            else{var t=asset.Tiles[cabin.Index];t.Yaw=yaw;asset.Tiles[cabin.Index]=t;}
            return Done(asset,true);
        }
        // A Turn cabin click at board point p: the cabin there turns by degrees (clockwise from above; negative: back).
        public static bool TurnCabin(EmberdeepLevelAsset asset,Vector2 p,float degrees)
            =>FindCabin(asset,p,out var cabin) && SetCabinYaw(asset,cabin,YawOf(asset,cabin)+degrees);
        // The facing that points a cabin's door from `from` toward `toward` (the door faces -z at 0), in `snap` degree steps
        // (0: whole degrees).
        public static float AimYaw(Vector2 from,Vector2 toward,float snap)
        {
            var d=toward-from;if(d.sqrMagnitude<1e-8f)return 0;
            float yaw=Mathf.Atan2(-d.x,-d.y)*Mathf.Rad2Deg;
            yaw=snap>0?Mathf.Round(yaw/snap)*snap:Mathf.Round(yaw);
            return NormalizeYaw(yaw);
        }
        static Vector2 Round(Vector2 p)=>new Vector2(Mathf.Round(p.x*20)/20,Mathf.Round(p.y*20)/20);
        // A click with the tower hint brush: removes the hint on the tile under p, else makes that tile one (a tower stands in
        // its middle; any tile with no tree, cabin or water takes one: clearing, grass, lawn or rock, in the field or on the
        // border within two rings of it, never the front apron; the checks say so). Towers follows the hints.
        public static bool ToggleTowerHint(EmberdeepLevelAsset asset,Vector2 p)
        {
            Record(asset,"Gym tower hint");var at=Spot(p.x,p.y,asset.Columns);
            int i=asset.TowerHints.FindIndex(h=>h.Column==at.x && h.Row==at.y);
            if(i>=0)asset.TowerHints.RemoveAt(i);else asset.TowerHints.Add(new EmberdeepSpot(at.x,at.y));
            asset.Towers=asset.TowerHints.Count;return Done(asset,true);
        }
        // An object brush's click at board point p (free: a sheep home off the lanes).
        public static bool PlaceObject(EmberdeepLevelAsset asset,GymBrush brush,Vector2 p,bool free=false)
        {
            switch(brush)
            {
                case GymBrush.SheepHome:return ToggleHome(asset,p,free);
                case GymBrush.CabinSpot:return ToggleCabinSpot(asset,p);
                case GymBrush.TowerHint:return ToggleTowerHint(asset,p);
                default:return false;
            }
        }

        // ---- The field's lattice ------------------------------------------------------------------------------------
        // Resizes the field to columns x lines, growing or shrinking on the right and at the back. The lattice is centred,
        // so every tile keeps its spot and the board moves sideways by half a column per column changed: the sheep homes
        // and cabin spots move with it. Play tiles left outside stay as they are (they play anywhere since 2026-12-05).
        public static bool ResizeField(EmberdeepLevelAsset asset,int columns,int lines)
        {
            columns=Mathf.Clamp(columns,1,EmberdeepBoardLayout.MaxColumns);lines=Mathf.Clamp(lines,1,EmberdeepBoardLayout.MaxHalfRows);
            if(columns==asset.Columns && lines==asset.FieldLines)return false;
            Record(asset,"Gym resize field");
            float dx=EmberdeepBoardLayout.HexX(0,columns)-EmberdeepBoardLayout.HexX(0,asset.Columns);
            float dz=SheepLineZ(0,lines)-SheepLineZ(0,asset.FieldLines);
            asset.Columns=columns;asset.FieldLines=lines;
            for(int i=0;i<asset.SheepHomes.Count;i++)asset.SheepHomes[i]+=new Vector2(dx,dz);
            for(int i=0;i<asset.CabinSpots.Count;i++)asset.CabinSpots[i]+=new Vector2(dx,0);
            return Done(asset,true);
        }
        public static bool AutoBorder(EmberdeepLevelAsset asset){Record(asset,"Gym auto border");asset.AutoBorder();return Done(asset,true);}
        public static bool AutoHeights(EmberdeepLevelAsset asset){Record(asset,"Gym auto heights");asset.AutoHeights();return Done(asset,true);}
        // Map text import (the field and the homes; the border and heights generated). Throws ArgumentException on bad text
        // before anything changes.
        public static void ImportMap(EmberdeepLevelAsset asset,string text,int riverSide)
        {
            var lines=new List<string>();var raws=(text??"").Replace("\r","").Split('\n');
            bool quoted=false;foreach(var raw in raws)if(raw.IndexOf('"')>=0 && raw.LastIndexOf('"')>raw.IndexOf('"'))quoted=true;
            foreach(var raw in raws)
            {
                string line=raw;int q0=line.IndexOf('"'),q1=line.LastIndexOf('"');
                if(quoted) // pasted C# (Map=new[]{"  S   S  ",...}): the quoted rows only
                {
                    if(q0<0 || q1<=q0)continue;
                    line=line.Substring(q0+1,q1-q0-1);
                }
                if(line.Trim().Length==0 && lines.Count==0)continue;
                lines.Add(line);
            }
            while(lines.Count>0 && lines[lines.Count-1].Trim().Length==0)lines.RemoveAt(lines.Count-1);
            var probeAsset=ScriptableObject.CreateInstance<EmberdeepLevelAsset>();
            try{probeAsset.ImportMap(lines.ToArray(),riverSide);}
            finally{UnityEngine.Object.DestroyImmediate(probeAsset);}
            Record(asset,"Gym import map");asset.ImportMap(lines.ToArray(),riverSide);Done(asset,true);
        }

        // ---- The order ----------------------------------------------------------------------------------------------
        public static bool MoveInOrder(EmberdeepLevelOrder order,int from,int to)
        {
            if(!order || from<0 || from>=order.Levels.Count)return false;
            to=Mathf.Clamp(to,0,order.Levels.Count-1);if(to==from)return false;
            Record(order,"Gym reorder levels");var a=order.Levels[from];order.Levels.RemoveAt(from);order.Levels.Insert(to,a);
            return OrderDone(order);
        }
        public static bool AddToOrder(EmberdeepLevelOrder order,EmberdeepLevelAsset asset,int at=-1)
        {
            if(!order || !asset || order.Levels.Contains(asset))return false;
            Record(order,"Gym add level");if(at<0 || at>order.Levels.Count)at=order.Levels.Count;order.Levels.Insert(at,asset);
            return OrderDone(order);
        }
        public static bool RemoveFromOrder(EmberdeepLevelOrder order,int index)
        {
            if(!order || index<0 || index>=order.Levels.Count)return false;
            Record(order,"Gym remove level");order.Levels.RemoveAt(index);return OrderDone(order);
        }
        static bool OrderDone(EmberdeepLevelOrder order){EmberdeepLevels.Invalidate();EditorUtility.SetDirty(order);return true;}

        // What each lesson brings in (EmberdeepLesson): does a level use it?
        public static bool Uses(EmberdeepLevelAsset a,EmberdeepLesson lesson)
        {
            switch(lesson)
            {
                case EmberdeepLesson.Tower:return a.Towers>0;
                case EmberdeepLesson.Wind:return a.Wind.Strength>0 || (a.Wind.Shifts && a.Wind.ShiftStrength>0);
                case EmberdeepLesson.Fan:return a.Fan;
                case EmberdeepLesson.Grass:foreach(var t in a.Tiles)if(t.Field && t.Kind==HexTileKind.Grass)return true;return false;
                case EmberdeepLesson.River:foreach(var t in a.Tiles)if(t.Field && t.Kind==HexTileKind.River)return true;return false;
                default:return false;
            }
        }
        // River is not checked: a river may part a board before STONE FORD teaches fords and river firebreaks (TOWER HILL's pocket).
        static readonly EmberdeepLesson[] Taught={EmberdeepLesson.Tower,EmberdeepLesson.Wind,EmberdeepLesson.Grass,EmberdeepLesson.Fan};
        // The order's problems: order.Validate() (errors) and the lesson checks (warnings): a level that uses towers, wind,
        // grass tiles or the fan before the level that teaches it, a thing used with no level teaching it, the palm
        // lesson not first, the finale not last.
        public static List<GymProblem> OrderProblems(EmberdeepLevelOrder order)
        {
            var list=new List<GymProblem>();if(!order)return list;
            foreach(var p in order.Validate())list.Add(new GymProblem(p,true));
            var levels=order.Levels;
            string Name(int i)=>$"slot {i+1} {(levels[i]?levels[i].NameEn:"(empty)")}";
            foreach(var lesson in Taught)
            {
                int teach=-1;for(int i=0;i<levels.Count;i++)if(levels[i] && levels[i].Lesson==lesson){teach=i;break;}
                for(int i=0;i<levels.Count;i++)
                {
                    if(!levels[i] || !Uses(levels[i],lesson))continue;
                    if(teach<0){list.Add(new GymProblem($"{Name(i)} uses {Thing(lesson)}, but no level teaches {lesson}",false));break;}
                    if(i<teach)list.Add(new GymProblem($"{Name(i)} uses {Thing(lesson)} before {Name(teach)} teaches it",false));
                }
            }
            for(int i=0;i<levels.Count;i++)
            {
                if(!levels[i])continue;
                if(levels[i].Lesson==EmberdeepLesson.Palm && i!=0)list.Add(new GymProblem($"{Name(i)} is the palm lesson: the campaign opens on it (slot 1)",false));
                if(levels[i].Lesson==EmberdeepLesson.Finale && i!=levels.Count-1)list.Add(new GymProblem($"{Name(i)} is the finale lesson but not the last level (the camp's night finale follows the last)",false));
            }
            return list;
        }
        static string Thing(EmberdeepLesson lesson)=>lesson switch
        {
            EmberdeepLesson.Tower=>"towers",EmberdeepLesson.Wind=>"wind",EmberdeepLesson.Grass=>"grass tiles",
            EmberdeepLesson.River=>"river tiles in the field",EmberdeepLesson.Fan=>"the fan",_=>lesson.ToString(),
        };

        // ---- Checks -------------------------------------------------------------------------------------------------
        static readonly Regex SpotText=new Regex(@"\((-?\d+),(-?\d+)\)");
        // Everything the gym checks on a level at a campaign slot: the asset's Validate() (errors; "(c,r)" in a message is
        // its spot), then warnings: zh glyphs the title face lacks (font: ZCOOL XiaoWei), hints the Plan refuses, homes off
        // the lanes, cabin spots off the board or on a trunk, a field tile with no field neighbour, the vertex budget.
        public static List<GymProblem> Problems(EmberdeepLevelAsset asset,int stage,Font zhFont=null,int vertices=0)
        {
            var list=new List<GymProblem>();if(!asset)return list;
            foreach(var p in asset.Validate())
            {
                var m=SpotText.Match(p);
                list.Add(new GymProblem(p,true,m.Success?new Vector2Int(int.Parse(m.Groups[1].Value),int.Parse(m.Groups[2].Value)):(Vector2Int?)null));
            }
            string glyphs=asset.MissingGlyphs(zhFont);
            if(glyphs.Length>0)list.Add(new GymProblem($"zh name/chip: the title face has no glyph for {glyphs} (add a Translations.tsv row and rebuild the font: LevelData.md)",false));
            if(!string.IsNullOrEmpty(asset.NameEn) && asset.NameEn!=asset.NameEn.ToUpperInvariant())list.Add(new GymProblem("the English name should be CAPS (the text pass matches it)",false));
            // Field tiles: each needs a field neighbour (JAGGED rule).
            var field=new HashSet<Vector2Int>();foreach(var t in asset.Tiles)if(t.Field)field.Add(new Vector2Int(t.Column,t.Row));
            foreach(var s in field)
            {
                EmberdeepHexBoard.Neighbours(s.x,s.y,probe);bool any=false;foreach(var n in probe)if(field.Contains(n))any=true;
                if(!any && field.Count>1)list.Add(new GymProblem($"({s.x},{s.y}) is a field tile with no field neighbour",false,s));
            }
            // Homes and cabin spots.
            for(int i=0;i<asset.SheepHomes.Count;i++)
            {
                var h=asset.SheepHomes[i];
                if((SnapHome(asset,h)-h).sqrMagnitude>.0001f)list.Add(new GymProblem($"sheep home {i+1} is off the lanes (the map text leaves it out)",false,null,h));
                if(!EmberdeepHexBoard.OnBoard(h.x,h.y))list.Add(new GymProblem($"sheep home {i+1} is off the board",true,null,h));
            }
            EmberdeepLevel level=null;
            try{level=asset.ToLevel();_=level.Trees;}catch(ArgumentException){level=null;}
            for(int i=0;i<asset.CabinSpots.Count;i++)
            {
                var c=asset.CabinSpots[i];
                if(!EmberdeepHexBoard.OnBoard(c.x,c.y))list.Add(new GymProblem($"cabin spot {i+1} is off the board",false,null,c));
                if(level!=null)foreach(var t in level.Trees)
                {
                    var p=new Vector2(level.ColumnX(t.Column),EmberdeepLevel.TileZ(t.Column,t.Row));
                    if((p-c).sqrMagnitude<.55f*.55f){list.Add(new GymProblem($"cabin spot {i+1} is closer than .55 to the tree at ({t.Column},{t.Row})",false,null,c));break;}
                }
            }
            // Plan hints: the bot sets the pieces there; a refused hint means the level gate cannot play it.
            if(level!=null && asset.TowerHints.Count>0)
            {
                try
                {
                    var run=EmberdeepLevelBot.Load(Mathf.Max(0,stage),level);var why=new System.Text.StringBuilder();
                    if(!EmberdeepLevelBot.PlaceHints(run,level,why,readGhost:false))list.Add(new GymProblem("Plan hints: "+why.ToString().TrimEnd(' ',';'),true));
                }
                catch(Exception e){list.Add(new GymProblem("Plan hints: the level did not lay out ("+e.Message+")",true));}
            }
            if(vertices>VertexBudget)list.Add(new GymProblem($"the tile mesh has {vertices} vertices, over the {VertexBudget} budget",false));
            return list;
        }

        // ---- Stats --------------------------------------------------------------------------------------------------
        public struct Stats
        {
            public int Trees,TreeFires,Grass,GrassFires,CabinTiles,CabinSpots,Sheep,FieldTiles,BorderTiles,FieldRivers,FieldRocks,Clearings,MinHeight,MaxHeight;
            public int Fires=>TreeFires+GrassFires;public int Cabins=>CabinTiles+CabinSpots;
        }
        public static Stats Count(EmberdeepLevelAsset asset)
        {
            var s=new Stats{Sheep=asset.SheepHomes.Count,CabinSpots=asset.CabinSpots.Count};bool any=false;
            foreach(var t in asset.Tiles)
            {
                if(!any){s.MinHeight=s.MaxHeight=t.Height;any=true;}else{s.MinHeight=Mathf.Min(s.MinHeight,t.Height);s.MaxHeight=Mathf.Max(s.MaxHeight,t.Height);}
                if(!t.Field){s.BorderTiles++;continue;}
                s.FieldTiles++;
                switch(t.Kind)
                {
                    case HexTileKind.Tree:s.Trees++;if(t.Burning)s.TreeFires++;break;
                    case HexTileKind.Grass:s.Grass++;if(t.Burning)s.GrassFires++;break;
                    case HexTileKind.Cabin:s.CabinTiles++;break;
                    case HexTileKind.River:s.FieldRivers++;break;
                    case HexTileKind.Rock:s.FieldRocks++;break;
                    case HexTileKind.Clearing:s.Clearings++;break;
                }
            }
            return s;
        }
        // The campaign slot a level plays at: its place in the order, else -1.
        public static int SlotOf(EmberdeepLevelOrder order,EmberdeepLevelAsset asset)=>order && asset?order.Levels.IndexOf(asset):-1;
        // A file name for a new level id ("misty-hollow" -> "MistyHollow").
        public static string FileNameFor(string id)
        {
            var sb=new System.Text.StringBuilder();bool up=true;
            foreach(char ch in id??"")
            {
                if(char.IsLetterOrDigit(ch)){sb.Append(up?char.ToUpperInvariant(ch):ch);up=false;}else up=true;
            }
            return sb.Length>0?sb.ToString():"NewLevel";
        }
        // A level id from a name ("MISTY HOLLOW" -> "misty-hollow").
        public static string IdFor(string name)
        {
            var sb=new System.Text.StringBuilder();
            foreach(char ch in (name??"").Trim().ToLowerInvariant())
            {
                if(char.IsLetterOrDigit(ch))sb.Append(ch);else if(sb.Length>0 && sb[sb.Length-1]!='-')sb.Append('-');
            }
            return sb.ToString().Trim('-');
        }
    }
}
