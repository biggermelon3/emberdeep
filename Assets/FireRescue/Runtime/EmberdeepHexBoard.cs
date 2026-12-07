using System;
using System.Collections.Generic;
using UnityEngine;

namespace FireRescue
{
    // Item 4 (owner 2026-12-03: "I need them visible, like in Civilization. Every tile, be it tree, stone, river,
    // whatever, should follow this hexagon tile system"): the WHOLE compact board is hexagon tiles. The level's field
    // (EmberdeepLevel.Tiles, the map) sits in the middle; every other spot of the same hex lattice whose centre is on the
    // plinth is a border tile, out to the plinth's edge. The edge is left ragged on purpose ("one or two tiles sticking
    // out, so it's obvious these are hexagon tiles"): a tile is on the board when its centre is, and river mouths stick
    // out past the edge.
    // D2 (2026-12-04): the plinth is hidden and the tile cluster itself is the island, so its outline is the island's
    // edge. Along the sides and the back it goes in and out further (Jagged outline below); the front keeps today's.
    //
    // Border tiles never burn and carry no sim state; they are scenery the field reads against (EmberdeepHexTileView draws
    // them in lower contrast). Kinds: Lawn (the default; the front apron, where the sheep graze and the piece tray sits, is
    // always plain lawn), Rock (a few round the rim), River (EmberdeepLevel.RiverSide and the continuation of the map's
    // own ~ tiles). Decor (the terrain's rim growth and lanterns, the rim grove trees) only ever stands on a border lawn
    // tile's centre (DecorSlots); the terrain's loose rocks, path and creek are hidden on the compact board
    // (EmberdeepBoardFit).
    //
    // Arena units, compact board (EmberdeepBoardLayout). Lattice: column c, row r as EmberdeepBoardLayout.HexX/HexZ, with
    // the field's columns 0..Columns-1; border columns run negative and past the field, border rows negative (the apron)
    // and past the back. Pure data, rebuilt per level (FireRun.BuildTiles).
    public sealed class EmberdeepHexBoard
    {
        public readonly struct Tile
        {
            public readonly int Column, Row;
            public readonly HexTileKind Kind;
            // Index in the level's tiles (= FireRun.Tiles), -1 for a border tile.
            public readonly int Field;
            public readonly Vector3 Position; // centre, y 0
            // Edge: a neighbouring spot is off the board, so the tile shows its sides (drawn deep). OffBoard: its own centre
            // is past the plinth's edge (a river mouth sticking out).
            // Jut: a border tile past the plinth's edge by the jagged outline (not a river mouth).
            public readonly bool Edge, OffBoard, Apron, Jut;
            // Arena y of the ground on this tile (Heights below): the tile view draws its top at TopOf + Lift, and whatever
            // stands on the tile stands at Lift. Position keeps y 0 (the lattice).
            public readonly float Lift;
            public bool Border=>Field<0;
            public Tile(int column,int row,HexTileKind kind,int field,Vector3 position,bool edge,bool offBoard,bool apron,bool jut,float lift)
            {Column=column;Row=row;Kind=kind;Field=field;Position=position;Edge=edge;OffBoard=offBoard;Apron=apron;Jut=jut;Lift=lift;}
        }
        // A sheep lane's crossing of a river tile: stepping stones from A to B (board x, z).
        public readonly struct Ford
        {
            public readonly int Tile;public readonly Vector2 A, B;
            public Ford(int tile,Vector2 a,Vector2 b){Tile=tile;A=a;B=b;}
        }

        public Tile[] Tiles { get; private set; }=Array.Empty<Tile>();
        // The highest and lowest lift of any tile (0 on an empty board).
        public float MaxLift { get; private set; }
        public float MinLift { get; private set; }
        public Ford[] Fords { get; private set; }=Array.Empty<Ford>();
        // Border lawn tiles a decoration may stand on (centre), nearest the board's rim first is up to the caller.
        public int[] DecorSlots { get; private set; }=Array.Empty<int>();
        public int Columns { get; private set; }
        // Where the weathervane stands (EmberdeepWeathervane.AnchorFor): kept clear of rocks, rivers and decor.
        public Vector2 VaneAnchor { get; private set; }
        readonly Dictionary<long,int> index=new Dictionary<long,int>();

        // ---- Plinth outline (compact board, the squeezed EDV2_Terrain moss cap, measured 2026-12-03) ------------------
        // Half width of the board top at a board z; 0 outside [Front, Back]. A rounded rectangle: the front is squeezed
        // (EmberdeepBoardFit), so its corners are flatter than the back's.
        public const float Front=1.16f, Back=10.24f;
        static readonly Vector2[] Outline=
        {
            new Vector2(1.16f,2.0f),new Vector2(1.3f,2.9f),new Vector2(1.5f,3.9f),new Vector2(1.75f,4.4f),new Vector2(2.0f,4.8f),
            new Vector2(2.3f,5.2f),new Vector2(8.6f,5.2f),new Vector2(9.0f,4.95f),new Vector2(9.5f,4.5f),new Vector2(9.75f,4.2f),
            new Vector2(10.0f,3.7f),new Vector2(10.24f,2.6f),
        };
        public static float HalfWidth(float z)
        {
            if(z<Front || z>Back)return 0;
            for(int i=1;i<Outline.Length;i++)
                if(z<=Outline[i].x)return Mathf.Lerp(Outline[i-1].y,Outline[i].y,Mathf.InverseLerp(Outline[i-1].x,Outline[i].x,z));
            return Outline[Outline.Length-1].y;
        }
        public static bool OnBoard(float x,float z)=>z>=Front && z<=Back && Mathf.Abs(x)<=HalfWidth(z);
        // How far inside the plinth's side or back edge a point is (negative: outside). Used past JagFrom only.
        public static float EdgeMargin(float x,float z)=>Mathf.Min(HalfWidth(Mathf.Clamp(z,Front,Back))-Mathf.Abs(x),Back-z);

        // ---- Jagged outline (D2, 2026-12-04) ----------------------------------------------------------------------
        // Owner's reference: a cosy tile-placement cluster with an irregular outline. From JagFrom back, a rim spot (one
        // with a missing neighbour) whose centre is within JagIn of the plinth's edge is dropped (a notch) for NotchShare of
        // the lattice, and a free spot up to JagOut past the edge, touching the board on two sides, gets a tile (a jut) for
        // JutShare. Never dropped: field tiles and their neighbours, rivers, anything inside a sheep home's or the vane's
        // keep-out. Juts stay inside JutMaxX / JutMaxZ (the sky window's plinth footprint and the outcome veil). The front
        // (apron, the front corners by the pump, the tray, the pause token, the sheep pasture) keeps today's outline.
        // The lattice's outermost columns sit anywhere from ~.2 to ~.8 inside or outside the plinth's side depending on the
        // level's column count, so the bands are most of a column wide.
        public const float JagFrom=EmberdeepBoardLayout.FrontRowZ+.3f,JagIn=.8f,JagOut=.85f,NotchShare=.3f,JutShare=.35f;
        public const float JutMaxX=6.0f,JutMaxZ=10.75f;
        public static bool JagDrops(int column,int row,int columns)
        {
            var p=Centre(column,row,columns);
            return p.y>=JagFrom && EdgeMargin(p.x,p.y)<JagIn && Hash(column*5+13,row*11-7)<NotchShare;
        }
        public static bool JagAdds(int column,int row,int columns)
        {
            var p=Centre(column,row,columns);float m=EdgeMargin(p.x,p.y);
            return p.y>=JagFrom && m<0 && m>=-JagOut && Mathf.Abs(p.x)<=JutMaxX && p.y<=JutMaxZ && Hash(column*5+13,row*11-7)>1-JutShare;
        }

        // ---- Lattice -----------------------------------------------------------------------------------------------
        public static Vector2 Centre(int column,int row,int columns)=>new Vector2(EmberdeepBoardLayout.HexX(column,columns),EmberdeepBoardLayout.HexZ(column,row));
        static long Key(int column,int row)=>((long)column<<32)^(uint)row;
        // The tile at a lattice spot, or -1.
        public int Find(int column,int row)=>index.TryGetValue(Key(column,row),out int i)?i:-1;
        // The six neighbouring spots (flat-top hexes, odd columns half a row back): back, front, then the side ones.
        public static void Neighbours(int column,int row,Vector2Int[] into)
        {
            int front=(column&1)!=0?row:row-1; // the row index of the side neighbours half a row in front
            into[0]=new Vector2Int(column,row+1);into[1]=new Vector2Int(column,row-1);
            into[2]=new Vector2Int(column-1,front);into[3]=new Vector2Int(column-1,front+1);
            into[4]=new Vector2Int(column+1,front);into[5]=new Vector2Int(column+1,front+1);
        }
        // Lattice spots one step "sideways" from a tile (side +1 right, -1 left): (column+side, row) alternates between the
        // neighbour half a row behind (from an even column) and the one half a row ahead (from an odd one), so a run of
        // them stays level.
        static Vector2Int Sideways(Vector2Int at,int side)=>new Vector2Int(at.x+side,at.y);

        // The tiles meeting at a corner point (board x, z): the up to three whose centres are one hex radius away.
        public int TilesAt(Vector2 corner,int[] into)
        {
            int n=0;float r=EmberdeepBoardLayout.HexRadius;
            for(int i=0;i<Tiles.Length && n<into.Length;i++)
            {
                var p=Tiles[i].Position;float dx=p.x-corner.x,dz=p.z-corner.y;
                if(Mathf.Abs(dx*dx+dz*dz-r*r)<.02f)into[n++]=i;
            }
            return n;
        }
        readonly int[] around=new int[3];
        // Pieces never stand where three river tiles meet (FireRun.CanPlace).
        public bool AllRiver(Vector2 corner)
        {
            int n=TilesAt(corner,around);if(n<3)return false;
            for(int i=0;i<n;i++)if(Tiles[around[i]].Kind!=HexTileKind.River)return false;
            return true;
        }

        // ---- Build -----------------------------------------------------------------------------------------------
        // Keep-outs: rocks, border river and decor stay this far from a sheep home and the weathervane.
        public const float HomeKeepOut=.75f, VaneKeepOut=1.0f;
        // Rocks: share of the rim tiles and of the inner border tiles (by a lattice hash, so every board is fixed).
        public const float RimRockShare=.3f, InnerRockShare=.08f;
        // A tile is on the board when its centre is on the plinth, and (front) at least this far behind the front tip.
        public const float ApronTip=.25f;

        public static EmberdeepHexBoard For(EmberdeepLevel level)
        {
            var board=new EmberdeepHexBoard();if(level!=null)board.Build(level);return board;
        }
        void Build(EmberdeepLevel level)
        {
            Columns=level.Columns;int columns=Columns;
            VaneAnchor=VaneFor(level);
            var homes=level.SheepHomes;var vane=VaneAnchor;
            bool Clear(Vector2 p)=>ClearOf(homes,vane,p);
            var cells=level.Tiles;var field=new Dictionary<long,int>();
            for(int i=0;i<cells.Length;i++)field[Key(cells[i].Column,cells[i].Row)]=i;
            var kinds=new Dictionary<long,HexTileKind>();var off=new HashSet<long>();var jut=new HashSet<long>();
            var probe=new Vector2Int[6];
            Dictionary<long,int> steps;
            if(level.Explicit)
            {
                // LEVELDATA (2026-12-05): the asset's whole board as it is. A border tile whose centre is off the plinth is a
                // river mouth (River) or a jut of the jagged outline (anything else), as the generator marks them.
                steps=new Dictionary<long,int>();
                foreach(var t in level.BoardTiles)
                {
                    long k=Key(t.Column,t.Row);kinds[k]=t.Kind;steps[k]=t.Height;
                    if(field.ContainsKey(k) || OnPlinth(Centre(t.Column,t.Row,columns)))continue;
                    if(t.Kind==HexTileKind.River)off.Add(k);else jut.Add(k);
                }
            }
            else
            {
                Generate(level,kinds,field,off,jut);
                steps=AutoSteps(level,kinds,field);
            }
            // Heights (2026-12-05): the steps plus the board's rules (LiftsFromSteps).
            var lifts=LiftsFromSteps(kinds,field,steps,columns);

            // Tiles: the field in its own order (so Tile i of the level is board tile i), then the border front to back.
            var list=new List<Tile>(kinds.Count);
            for(int i=0;i<cells.Length;i++)list.Add(Make(cells[i].Column,cells[i].Row,cells[i].Kind,i));
            var rest=new List<long>();foreach(long k in kinds.Keys)if(!field.ContainsKey(k))rest.Add(k);
            rest.Sort((a,b)=>
            {
                var pa=Centre((int)(a>>32),(int)(uint)(a&0xFFFFFFFF),columns);var pb=Centre((int)(b>>32),(int)(uint)(b&0xFFFFFFFF),columns);
                int z=pa.y.CompareTo(pb.y);return z!=0?z:pa.x.CompareTo(pb.x);
            });
            foreach(long k in rest)list.Add(Make((int)(k>>32),(int)(uint)(k&0xFFFFFFFF),kinds[k],-1));
            Tile Make(int c,int r,HexTileKind kind,int f)
            {
                var p=Centre(c,r,columns);long k=Key(c,r);
                Neighbours(c,r,probe);bool edge=false;
                foreach(var s in probe)if(!kinds.ContainsKey(Key(s.x,s.y)) || off.Contains(Key(s.x,s.y)))edge=true;
                return new Tile(c,r,kind,f,new Vector3(p.x,0,p.y),edge||off.Contains(k),off.Contains(k),p.y<EmberdeepBoardLayout.FrontRowZ-.05f,jut.Contains(k),lifts.TryGetValue(k,out float lift)?lift:0);
            }
            Tiles=list.ToArray();index.Clear();MaxLift=MinLift=0;
            for(int i=0;i<Tiles.Length;i++){index[Key(Tiles[i].Column,Tiles[i].Row)]=i;MaxLift=Mathf.Max(MaxLift,Tiles[i].Lift);MinLift=Mathf.Min(MinLift,Tiles[i].Lift);}

            BuildFords(level);
            var slots=new List<int>();
            for(int i=0;i<Tiles.Length;i++)
            {
                var t=Tiles[i];
                if(t.Border && t.Kind==HexTileKind.Lawn && !t.Apron && !t.OffBoard && Clear(new Vector2(t.Position.x,t.Position.z)))slots.Add(i);
            }
            DecorSlots=slots.ToArray();
        }

        // ---- Generators (the code levels' rules; AutoBoard hands them to the gym as explicit data) ----------------------
        // Where the weathervane stands: centred, BehindField past the back of the trees and the sheep homes.
        public static Vector2 VaneFor(EmberdeepLevel level)
        {
            float back=float.NegativeInfinity;
            foreach(var t in level.Trees)back=Mathf.Max(back,EmberdeepLevel.TileZ(t.Column,t.Row));
            foreach(var h in level.SheepHomes)back=Mathf.Max(back,h.y);
            return new Vector2(0,back+EmberdeepWeathervane.BehindField);
        }
        // Rocks, border river and decor keep out of a sheep home's and the vane's reach.
        static bool ClearOf(Vector2[] homes,Vector2 vane,Vector2 p)
        {
            foreach(var h in homes)if((h-p).sqrMagnitude<HomeKeepOut*HomeKeepOut)return false;
            return (vane-p).sqrMagnitude>=VaneKeepOut*VaneKeepOut;
        }
        // A spot whose centre is on the plinth (and behind its front tip): where the generator lays border lawn.
        public static bool OnPlinth(Vector2 p)=>OnBoard(p.x,p.y) && p.y>=Front+ApronTip;
        // The border the code levels had (2026-12-03 whole board, D2 jagged outline): lawn on every on-board spot left over,
        // the map's rivers carried on, the side river (RiverSide), rocks by hash, notches and juts. off: river tiles past
        // the edge (mouths); jut: tiles added past it.
        static void Generate(EmberdeepLevel level,Dictionary<long,HexTileKind> kinds,Dictionary<long,int> field,HashSet<long> off,HashSet<long> jut)
        {
            int columns=level.Columns;var homes=level.SheepHomes;var vane=VaneFor(level);
            bool Clear(Vector2 p)=>ClearOf(homes,vane,p);
            // Kinds by lattice spot: the field first, then every on-board spot left over as border lawn.
            var cells=level.Tiles;
            for(int i=0;i<cells.Length;i++){long k=Key(cells[i].Column,cells[i].Row);kinds[k]=cells[i].Kind;field[k]=i;}
            // The apron keeps to the plinth's front tip (ApronTip): a tile hanging over the front would sit in the player's
            // lap, under the piece tray and the hands; the notches between the front tiles show the plinth instead.
            int minC=-12,maxC=columns+12;
            for(int c=minC;c<=maxC;c++)for(int r=-4;r<=14;r++)
            {
                var p=Centre(c,r,columns);long k=Key(c,r);
                if(!kinds.ContainsKey(k) && OnBoard(p.x,p.y) && p.y>=Front+ApronTip)kinds[k]=HexTileKind.Lawn;
            }
            bool IsField(Vector2Int s)=>field.ContainsKey(Key(s.x,s.y));
            bool Has(Vector2Int s)=>kinds.ContainsKey(Key(s.x,s.y));
            // River through the border: a run of spots until (and including) the first one off the board.
            void Run(Vector2Int from,Func<Vector2Int,Vector2Int> step)
            {
                var at=from;
                for(int guard=0;guard<16;guard++)
                {
                    at=step(at);long k=Key(at.x,at.y);
                    if(field.ContainsKey(k))return;
                    var p=Centre(at.x,at.y,columns);
                    if(!Clear(p) || p.y<EmberdeepBoardLayout.FrontRowZ-.05f)return;
                    bool on=kinds.ContainsKey(k);
                    kinds[k]=HexTileKind.River;if(!on){off.Add(k);return;}
                }
            }
            // 1. The map's own river carries on through the border from the field's back line and outer columns.
            for(int i=0;i<cells.Length;i++)
            {
                if(cells[i].Kind!=HexTileKind.River)continue;var s=new Vector2Int(cells[i].Column,cells[i].Row);
                if(!IsField(new Vector2Int(s.x,s.y+1)))Run(s,a=>new Vector2Int(a.x,a.y+1));
                if(s.x==0)Run(s,a=>Sideways(a,-1));
                if(s.x==columns-1)Run(s,a=>Sideways(a,1));
            }
            // 2. The level's side river: down the outermost border column that is on the board beside the field, from the back
            //    edge to the front row, then out through the side edge. Both ends stick out.
            if(level.RiverSide!=0)
            {
                int side=level.RiverSide>0?1:-1;float mid=EmberdeepBoardLayout.FrontRowZ+(EmberdeepBoardLayout.MaxRows-1)*.5f*EmberdeepBoardLayout.RowSpacing;
                int column=side>0?columns:-1;
                for(int c=column;Mathf.Abs(c)<40;c+=side)
                {
                    var p=Centre(c,0,columns);if(!OnBoard(p.x,mid))break;column=c;
                }
                if(column>=0 && column<columns)column=side>0?columns:-1; // no border column on the board: hug the field
                int top=int.MinValue,bottom=int.MaxValue;
                for(int r=-4;r<=12;r++)
                {
                    var p=Centre(column,r,columns);long k=Key(column,r);
                    if(!kinds.ContainsKey(k) || field.ContainsKey(k) || p.y<EmberdeepBoardLayout.FrontRowZ-.05f || !Clear(p))continue;
                    kinds[k]=HexTileKind.River;top=Mathf.Max(top,r);bottom=Mathf.Min(bottom,r);
                }
                if(top>=bottom)
                {
                    Run(new Vector2Int(column,top),a=>new Vector2Int(a.x,a.y+1));
                    // Out through the side: the outer neighbour half a row in front, unless that is already in the apron's
                    // band (then the one half a row behind), so the mouth stays level with the front row.
                    var mouth=new Vector2Int(column+side,(column&1)!=0?bottom:bottom-1);
                    if(Centre(mouth.x,mouth.y,columns).y<EmberdeepBoardLayout.FrontRowZ-.05f)mouth.y++;
                    long k=Key(mouth.x,mouth.y);
                    if(!field.ContainsKey(k)){if(!kinds.ContainsKey(k))off.Add(k);kinds[k]=HexTileKind.River;}
                }
            }
            // 3. Rocks: a few rim tiles and the odd inner border tile, never in the apron, by a river mouth, by a sheep home or
            //    the vane.
            var spots=new List<long>(kinds.Keys);
            var probe=new Vector2Int[6];
            foreach(long k in spots)
            {
                if(field.ContainsKey(k) || kinds[k]!=HexTileKind.Lawn)continue;
                int c=(int)(k>>32),r=(int)(uint)(k&0xFFFFFFFF);var p=Centre(c,r,columns);
                if(p.y<EmberdeepBoardLayout.FrontRowZ-.05f || !Clear(p))continue;
                Neighbours(c,r,probe);bool rim=false,byRiver=false;
                foreach(var s in probe){long n=Key(s.x,s.y);if(!kinds.ContainsKey(n))rim=true;else if(kinds[n]==HexTileKind.River && off.Contains(n))byRiver=true;}
                if(byRiver)continue;
                if(Hash(c,r)<(rim?RimRockShare:InnerRockShare))kinds[k]=HexTileKind.Rock;
            }
            // 4. The jagged outline (sides and back): notches first, then juts, both against the outline as it was.
            {
                var keep=new HashSet<long>();
                foreach(long k in field.Keys)
                {
                    Neighbours((int)(k>>32),(int)(uint)(k&0xFFFFFFFF),probe);
                    foreach(var s in probe)keep.Add(Key(s.x,s.y));
                }
                int Around(int c,int r){Neighbours(c,r,probe);int n=0;foreach(var s in probe)if(kinds.ContainsKey(Key(s.x,s.y)))n++;return n;}
                var drop=new List<long>();var add=new List<long>();
                foreach(long k in kinds.Keys)
                {
                    int c=(int)(k>>32),r=(int)(uint)(k&0xFFFFFFFF);
                    if(field.ContainsKey(k) || keep.Contains(k) || off.Contains(k) || kinds[k]==HexTileKind.River || !Clear(Centre(c,r,columns)))continue;
                    if(Around(c,r)<6 && JagDrops(c,r,columns))drop.Add(k);
                }
                for(int c=minC;c<=maxC;c++)for(int r=-4;r<=14;r++)
                {
                    long k=Key(c,r);
                    if(kinds.ContainsKey(k) || !JagAdds(c,r,columns) || !Clear(Centre(c,r,columns)) || Around(c,r)<2)continue;
                    Neighbours(c,r,probe);bool byMouth=false;foreach(var s in probe)if(off.Contains(Key(s.x,s.y)))byMouth=true;
                    if(!byMouth)add.Add(k);
                }
                foreach(long k in drop)kinds.Remove(k);
                foreach(long k in add)
                {
                    int c=(int)(k>>32),r=(int)(uint)(k&0xFFFFFFFF);
                    if(Around(c,r)<2)continue; // its anchors were notched away
                    kinds[k]=Hash(c,r)<RimRockShare?HexTileKind.Rock:HexTileKind.Lawn;jut.Add(k);
                }
                // A border tile left hanging by one edge (or none) after the notches goes too.
                for(int pass=0;pass<2;pass++)
                {
                    drop.Clear();
                    foreach(long k in kinds.Keys)
                    {
                        if(field.ContainsKey(k) || keep.Contains(k) || off.Contains(k) || kinds[k]==HexTileKind.River)continue;
                        if(Around((int)(k>>32),(int)(uint)(k&0xFFFFFFFF))<=1)drop.Add(k);
                    }
                    foreach(long k in drop){kinds.Remove(k);jut.Remove(k);}
                }
            }
        }

        // ---- Heights (owner 2026-12-05: "some tiles a bit higher, some a bit lower") ----------------------------------
        // Every tile gets a Lift. Steps of Step (12 mm at HeightScale 2.5; 1 arena unit = 8 cm); a field tile is at most one step up or
        // down, and no tile next to a field tile is more than one step from it (a piece's corner never spans more than a
        // step and the ramp); border tiles go one down to BorderUp up, higher the farther they are from the field (a
        // shallow bowl round the play area); the board rises BackRise from the front row to the back row (the back rows
        // show better from the seat). The apron (sheep bank, tray, pump) stays flat at 0. A river is one flat water level,
        // the lowest of the land along it (its banks get taller where the land rises). Lifts are whole Quantums, seeded by
        // the level's map, so every board is fixed. Flat (dev: before/after) and the 12-02 LegacyLook: every lift 0.
        // Item 3 (owner 2026-12-05, round 2: "tile height difference should be 2 or 3x more, right now it's barely
        // noticeable"): HeightScale multiplies the 12-05 BaseStep (4.8 mm); the step counts and every rule stay. 2.5 = 12 mm
        // steps. The board's rise (BackRise) and the Quantum stay as picked in round 1: a 2.5x rise lifted every level's back
        // canopies .5-1.4 deg toward the panels over the board (the level select sank under WINDY RIDGE's skyline,
        // EmberdeepSeatedViewPlayTests), and the ask was the difference between tiles. Another pick is DefaultHeightScale
        // plus a par re-measure (LoopSpec §8). Dev and the capture test may set HeightScale (2x / 3x sheets): boards built
        // after that read it.
        public const float BaseStep=.06f,DefaultHeightScale=2.5f,Quantum=BaseStep*.5f,BackRise=.12f;
        public static float HeightScale=DefaultHeightScale;
        public static float Step=>BaseStep*HeightScale;
        public const int BorderUp=3,BorderDown=1;
        // Border bowl: steps added per arena unit past BowlFrom from the nearest field tile centre, at most BowlMax.
        public const float BowlFrom=.9f,BowlPerUnit=.75f,BowlMax=2.2f,BackFall=2f;
        // Field steps: round(noise x FieldNoise + per-tile hash nudge), clamped to one step. *tune*
        public const float FieldNoise=1.5f,FieldNudge=1.4f;
        public static bool Flat;
        public static float Ramp(float z)=>BackRise*Mathf.SmoothStep(0,1,Mathf.InverseLerp(EmberdeepBoardLayout.FrontRowZ,EmberdeepBoardLayout.BackRowZ,z));
        public static int SeedOf(EmberdeepLevel level)=>level==null?0:level.Seed;
        // Smooth value noise over the board (two octaves, about two tiles and one tile across), -1..1.
        public static float Noise(float x,float z,int seed)
        {
            float n=0,amp=1,norm=0,cell=2.3f;
            for(int o=0;o<2;o++)
            {
                float fx=x/cell+o*.37f,fz=z/cell-o*.61f;int ix=Mathf.FloorToInt(fx),iz=Mathf.FloorToInt(fz);
                float tx=fx-ix,tz=fz-iz;tx=tx*tx*(3-2*tx);tz=tz*tz*(3-2*tz);
                int s=seed+o*1013;
                float a=Hash(ix*7+s,iz*13-s),b=Hash((ix+1)*7+s,iz*13-s),c=Hash(ix*7+s,(iz+1)*13-s),d=Hash((ix+1)*7+s,(iz+1)*13-s);
                n+=(Mathf.Lerp(Mathf.Lerp(a,b,tx),Mathf.Lerp(c,d,tx),tz)*2-1)*amp;norm+=amp;amp*=.5f;cell*=.5f;
            }
            return Mathf.Clamp(n/norm*1.6f,-1,1);
        }
        static Dictionary<long,int> AutoSteps(EmberdeepLevel level,Dictionary<long,HexTileKind> kinds,Dictionary<long,int> field)
        {
            int columns=level.Columns,seed=SeedOf(level);var probe=new Vector2Int[6];
            var fieldCentres=new List<Vector2>(field.Count);
            foreach(long k in field.Keys)fieldCentres.Add(Centre((int)(k>>32),(int)(uint)(k&0xFFFFFFFF),columns));
            // Field: the noise's slow rise and fall plus a per-tile nudge, so neighbours differ too ("some tiles a bit
            // higher, some a bit lower"), centred on the level's own mean so no field sits sunk or raised as a whole.
            var raw=new Dictionary<long,float>(field.Count);float mean=0;
            foreach(long k in field.Keys)
            {
                var p=Centre((int)(k>>32),(int)(uint)(k&0xFFFFFFFF),columns);
                float f=Noise(p.x,p.y,seed)*FieldNoise+(Hash((int)(k>>32)*3+seed,(int)(uint)(k&0xFFFFFFFF)*7-seed)-.5f)*FieldNudge;
                raw[k]=f;mean+=f;
            }
            if(raw.Count>0)mean/=raw.Count;
            // Steps: the field's, then the border's noise plus the bowl outside the field.
            var steps=new Dictionary<long,int>(kinds.Count);var pull=new Dictionary<long,float>(kinds.Count);
            foreach(var pair in kinds)
            {
                long k=pair.Key;var p=Centre((int)(k>>32),(int)(uint)(k&0xFFFFFFFF),columns);
                if(p.y<EmberdeepBoardLayout.FrontRowZ-.05f){steps[k]=0;pull[k]=0;continue;} // the apron
                if(raw.TryGetValue(k,out float own)){own-=mean;steps[k]=Mathf.Clamp(Mathf.RoundToInt(own),-1,1);pull[k]=own;continue;}
                float n=Noise(p.x,p.y,seed);
                float near=float.PositiveInfinity;foreach(var f in fieldCentres)near=Mathf.Min(near,(f-p).magnitude);
                float bowl=Mathf.Clamp((near-BowlFrom)*BowlPerUnit,0,BowlMax);
                steps[k]=Mathf.Clamp(Mathf.RoundToInt(n*1.6f+bowl),-BorderDown,BorderUp);pull[k]=n+bowl;
            }
            // No tile more than one step from a field neighbour: the one whose noise asked for less gives way, until settled.
            for(int pass=0;pass<8;pass++)
            {
                bool changed=false;
                foreach(long k in field.Keys)
                {
                    Neighbours((int)(k>>32),(int)(uint)(k&0xFFFFFFFF),probe);
                    foreach(var s in probe)
                    {
                        long o=Key(s.x,s.y);if(!steps.ContainsKey(o))continue;
                        int a=steps[k],b=steps[o];if(Mathf.Abs(a-b)<=1)continue;
                        bool moveOther=!field.ContainsKey(o) || Mathf.Abs(pull[o])<Mathf.Abs(pull[k]);
                        if(moveOther)steps[o]=b+(a>b?1:-1);else steps[k]=a+(b>a?1:-1);
                        changed=true;
                    }
                }
                if(!changed)break;
            }
            return steps;
        }

        // The ground of every tile from its steps: the board's rise (Ramp) plus steps x Step, the apron flat at 0, border
        // behind the field no higher than the rise fading out over BackFall, whole Quantums, and each river run one flat
        // water level, the lowest of the land beside it. Flat and the 12-02 LegacyLook: every lift 0.
        static Dictionary<long,float> LiftsFromSteps(Dictionary<long,HexTileKind> kinds,Dictionary<long,int> field,Dictionary<long,int> steps,int columns)
        {
            var lifts=new Dictionary<long,float>(kinds.Count);
            if(Flat || EmberdeepHexTileView.LegacyLook){foreach(long k in kinds.Keys)lifts[k]=0;return lifts;}
            var probe=new Vector2Int[6];
            var fieldCentres=new List<Vector2>(field.Count);
            foreach(long k in field.Keys)fieldCentres.Add(Centre((int)(k>>32),(int)(uint)(k&0xFFFFFFFF),columns));
            foreach(long k in kinds.Keys)if(!steps.ContainsKey(k))steps[k]=0;
            // Behind the field the border falls back to flat over BackFall (the board's far edge is what the between-level
            // panels clear from the seat, EmberdeepUpgradeScreensPlayTests): no higher there than the rise fading out.
            float fieldBack=float.NegativeInfinity;foreach(var f in fieldCentres)fieldBack=Mathf.Max(fieldBack,f.y);
            foreach(var pair in steps)
            {
                long k=pair.Key;var p=Centre((int)(k>>32),(int)(uint)(k&0xFFFFFFFF),columns);
                float lift=p.y<EmberdeepBoardLayout.FrontRowZ-.05f?0:Ramp(p.y)+pair.Value*Step;
                if(!field.ContainsKey(k) && p.y>fieldBack)lift=Mathf.Min(lift,BackRise*(1-Mathf.Clamp01((p.y-fieldBack)/BackFall)));
                lifts[k]=Mathf.Round(lift/Quantum)*Quantum;
            }
            // Rivers: each connected run is one level, the lowest of the land beside it.
            var seen=new HashSet<long>();var queue=new Queue<long>();var run=new List<long>();
            foreach(long start in kinds.Keys)
            {
                if(kinds[start]!=HexTileKind.River || !seen.Add(start))continue;
                run.Clear();queue.Enqueue(start);float level0=float.PositiveInfinity;
                while(queue.Count>0)
                {
                    long k=queue.Dequeue();run.Add(k);
                    Neighbours((int)(k>>32),(int)(uint)(k&0xFFFFFFFF),probe);
                    foreach(var s in probe)
                    {
                        long o=Key(s.x,s.y);if(!kinds.TryGetValue(o,out var kind))continue;
                        if(kind==HexTileKind.River){if(seen.Add(o))queue.Enqueue(o);}
                        else level0=Mathf.Min(level0,lifts[o]);
                    }
                }
                if(float.IsPositiveInfinity(level0))level0=0;
                foreach(long k in run)lifts[k]=level0;
            }
            return lifts;
        }

        // ---- AutoBoard (LEVELDATA 2026-12-05) -----------------------------------------------------------------------------
        // Today's generators as explicit data, for the asset export, map-text import and the gym's Auto border / Auto heights:
        // the level's field tiles (in its order) and border tiles (front to back), each with its height steps.
        //   border: lay the border the code levels had (from the field, the sheep homes and RiverSide); false keeps an explicit
        //           level's own border tiles (a map level always gets the generated one).
        //   heights: the generated steps (seeded by level.Seed); false keeps each tile's own Height (generated border: 0).
        // Building a level from the result (EmberdeepLevel.BoardTiles) gives the board today's code builds for it.
        public static EmberdeepTileData[] AutoBoard(EmberdeepLevel level,bool border=true,bool heights=true)
        {
            if(level==null)return Array.Empty<EmberdeepTileData>();
            int columns=level.Columns;var cells=level.Tiles;
            var field=new Dictionary<long,int>();for(int i=0;i<cells.Length;i++)field[Key(cells[i].Column,cells[i].Row)]=i;
            var kinds=new Dictionary<long,HexTileKind>();var own=new Dictionary<long,int>();
            if(level.Explicit)foreach(var t in level.BoardTiles)own[Key(t.Column,t.Row)]=t.Height;
            if(border || !level.Explicit)Generate(level,kinds,field,new HashSet<long>(),new HashSet<long>());
            else foreach(var t in level.BoardTiles)kinds[Key(t.Column,t.Row)]=t.Kind;
            var steps=heights?AutoSteps(level,kinds,field):null;
            int StepOf(long k)=>steps!=null?(steps.TryGetValue(k,out int s)?s:0):own.TryGetValue(k,out int o)?o:0;
            var list=new List<EmberdeepTileData>(kinds.Count);
            for(int i=0;i<cells.Length;i++)
            {
                var c=cells[i];bool burning=c.Kind==HexTileKind.Tree?level.Trees[c.Index].Burning:c.Kind==HexTileKind.Grass && level.Grass[c.Index].Burning;
                list.Add(new EmberdeepTileData(c.Column,c.Row,c.Kind,true,burning,StepOf(Key(c.Column,c.Row))));
            }
            var rest=new List<long>();foreach(long k in kinds.Keys)if(!field.ContainsKey(k))rest.Add(k);
            rest.Sort((a,b)=>
            {
                var pa=Centre((int)(a>>32),(int)(uint)(a&0xFFFFFFFF),columns);var pb=Centre((int)(b>>32),(int)(uint)(b&0xFFFFFFFF),columns);
                int z=pa.y.CompareTo(pb.y);return z!=0?z:pa.x.CompareTo(pb.x);
            });
            foreach(long k in rest)list.Add(new EmberdeepTileData((int)(k>>32),(int)(uint)(k&0xFFFFFFFF),kinds[k],false,false,StepOf(k)));
            return list.ToArray();
        }

        // ---- Ground queries ------------------------------------------------------------------------------------------
        // The tile whose hexagon holds board point (x, z) (the nearest lattice centre), or -1 (off the board, a notch).
        public int TileAt(float x,float z)
        {
            if(Tiles.Length==0)return -1;
            int c0=Mathf.RoundToInt(x/EmberdeepBoardLayout.ColumnSpacing+(Columns-1)*.5f);
            int bestC=0,bestR=0;float bestD=float.PositiveInfinity;
            for(int c=c0-1;c<=c0+1;c++)
            {
                int r0=Mathf.RoundToInt((z-EmberdeepBoardLayout.FrontRowZ)/EmberdeepBoardLayout.RowSpacing-((c&1)!=0?.5f:0));
                for(int r=r0-1;r<=r0+1;r++)
                {
                    var p=Centre(c,r,Columns);float d=(p.x-x)*(p.x-x)+(p.y-z)*(p.y-z);
                    if(d<bestD){bestD=d;bestC=c;bestR=r;}
                }
            }
            return Find(bestC,bestR);
        }
        // Ground height (arena y) at a board point: the lift of the tile there, 0 off the board.
        public float LiftAt(float x,float z){int i=TileAt(x,z);return i>=0?Tiles[i].Lift:0;}
        // A ray in arena space (d need not be unit) against the ground: the first s (point o + d*s) where it goes under, up
        // to maxS. Falling rays only, from above the ground (as the plane y 0 they replace: an empty board is that plane).
        public const float WallBite=.002f;
        public bool Raycast(Vector3 o,Vector3 d,float maxS,out float s)
        {
            s=0;
            if(Tiles.Length==0)
            {
                if(Mathf.Abs(d.y)<1e-9f)return false;s=-o.y/d.y;return s>0 && s<=maxS;
            }
            if(d.y>=-1e-9f)return false;
            float top=MaxLift+1e-4f,bottom=MinLift-1e-4f;
            float s0=o.y>top?(o.y-top)/-d.y:0,s1=Mathf.Min((o.y-bottom)/-d.y,maxS);
            if(s1<=0 || s0>s1)return false;
            float Above(float u){var x=o+d*u;return x.y-LiftAt(x.x,x.z);}
            if(Above(s0)<0)return false; // starts under the ground
            float flat=new Vector2(d.x,d.z).magnitude,step=flat>1e-9f?Mathf.Max(.06f/flat,(s1-s0)/256):s1-s0;
            float prev=s0;
            for(float u=s0+step;;u+=step)
            {
                u=Mathf.Min(u,s1);
                if(Above(u)<=0)
                {
                    float lo=prev,hi=u;
                    for(int i=0;i<12;i++){float mid=(lo+hi)*.5f;if(Above(mid)>0)lo=mid;else hi=mid;}
                    // A hit on a raised tile's side wall (the last interval crosses into another tile) ends ~1e-5 inside that
                    // tile, about the error of a trip through world space (the arena is scaled .08): bite WallBite further in,
                    // so the point a caller gets back reads as that tile (TileAt), not the lower one beside it (HEIGHTS2:
                    // walls 2.5x taller are hit 2.5x as often).
                    var a=o+d*lo;var b=o+d*hi;
                    s=TileAt(a.x,a.z)!=TileAt(b.x,b.z)?Mathf.Min(hi+WallBite/Mathf.Max(d.magnitude,1e-6f),s1):hi;return true;
                }
                if(u>=s1)return false;
                prev=u;
            }
        }
        // A world ray against the board's ground under arena: the world distance along it. No board (or an empty one): the
        // plane through the arena's origin, as before (Plane.Raycast).
        public static bool RayToGround(Ray ray,Transform arena,EmberdeepHexBoard board,out float distance)
        {
            if(board==null || board.Tiles.Length==0)return new Plane(arena.up,arena.position).Raycast(ray,out distance);
            distance=0;
            var o=arena.InverseTransformPoint(ray.origin);var d=arena.InverseTransformVector(ray.direction.normalized);
            return board.Raycast(o,d,float.PositiveInfinity,out distance);
        }
        // Ground for walkers (sheep): the tile's lift, raised toward a higher neighbour's within EaseBand of their shared edge
        // and all the way up at it, so a sheep climbs a step on the low side (its body clear of the step's wall) and steps
        // down once past the edge, rather than popping. Continuous across an edge (both sides meet at the higher lift).
        // EaseBand = the sheep's radius: it starts up as its front reaches the step. HEIGHTS2 (2026-12-05, 2.5x heights): the
        // 12-05 ease (.16 each side, halfway up at the edge) left the front half of a sheep resting by a 12 mm step inside it.
        public const float EaseBand=FireRun.AnimalRadius;
        readonly Vector2Int[] probe6=new Vector2Int[6];
        public float SmoothLiftAt(float x,float z)
        {
            int i=TileAt(x,z);if(i<0)return 0;
            var t=Tiles[i];float h=t.Lift,ground=h,apothem=EmberdeepBoardLayout.RowSpacing*.5f;
            Neighbours(t.Column,t.Row,probe6);
            foreach(var s in probe6)
            {
                var c=Centre(s.x,s.y,Columns);var n=new Vector2(c.x-t.Position.x,c.y-t.Position.z)/EmberdeepBoardLayout.RowSpacing;
                float e=apothem-((x-t.Position.x)*n.x+(z-t.Position.z)*n.y);if(e>=EaseBand)continue;
                int j=Find(s.x,s.y);if(j<0 || Tiles[j].Lift<=h)continue;
                ground=Mathf.Max(ground,Mathf.Lerp(h,Tiles[j].Lift,1-Mathf.Max(0,e)/EaseBand));
            }
            return ground;
        }
        // A piece corner (board x, z): high = the highest tile meeting there (the piece stands on it), low = the lowest land
        // tile there (its footing reaches down to it). Off the board both are 0.
        readonly int[] cornerTiles=new int[3];
        public float CornerLift(Vector2 corner,out float low)
        {
            int n=TilesAt(corner,cornerTiles);float high=float.NegativeInfinity;low=float.PositiveInfinity;
            for(int i=0;i<n;i++)
            {
                var t=Tiles[cornerTiles[i]];high=Mathf.Max(high,t.Lift);
                if(t.Kind!=HexTileKind.River)low=Mathf.Min(low,t.Lift);
            }
            if(n==0){low=0;return 0;}
            if(float.IsPositiveInfinity(low))low=high;
            return high;
        }
        public float CornerLift(Vector2 corner)=>CornerLift(corner,out _);
        // The highest lift of the tiles reaching within r of a board point (fieldOnly: the level's own tiles); 0 if none.
        public float MaxLiftWithin(Vector2 at,float r,bool fieldOnly)
        {
            float high=float.NegativeInfinity,reach=(r+EmberdeepBoardLayout.HexRadius)*(r+EmberdeepBoardLayout.HexRadius);
            foreach(var t in Tiles)
            {
                if(fieldOnly && t.Border)continue;
                float dx=t.Position.x-at.x,dz=t.Position.z-at.y;
                if(dx*dx+dz*dz<=reach)high=Mathf.Max(high,t.Lift);
            }
            return float.IsNegativeInfinity(high)?0:high;
        }

        // Sheep lanes (between neighbouring field columns, from the refuge at the field's front to the farthest home) where
        // they cross a river tile.
        void BuildFords(EmberdeepLevel level)
        {
            var fords=new List<Ford>();int columns=Columns;
            if(columns>=2)
            {
                float near=EmberdeepBoardLayout.Z(2.65f),far=near;
                foreach(var h in level.SheepHomes)far=Mathf.Max(far,h.y);
                float r=EmberdeepBoardLayout.HexRadius,apothem=EmberdeepBoardLayout.RowSpacing*.5f;
                for(int g=1;g<columns;g++)
                {
                    float x=level.GapX(g);
                    for(int i=0;i<Tiles.Length;i++)
                    {
                        if(Tiles[i].Kind!=HexTileKind.River)continue;var p=Tiles[i].Position;
                        float dx=Mathf.Abs(x-p.x);if(dx>=r)continue;
                        float half=dx<=r*.5f?apothem:(r-dx)*1.7320508f;
                        float a=Mathf.Max(p.z-half,near),b=Mathf.Min(p.z+half,far);
                        if(b-a>.05f)fords.Add(new Ford(i,new Vector2(x,a),new Vector2(x,b)));
                    }
                }
            }
            Fords=fords.ToArray();
        }

        // Deterministic 0-1 per lattice spot.
        public static float Hash(int column,int row)
        {
            uint h=(uint)(column*73856093)^(uint)(row*19349663)^0x9E3779B9u;
            h^=h>>16;h*=0x7FEB352Du;h^=h>>15;h*=0x846CA68Bu;h^=h>>16;
            return (h&0xFFFFFF)/16777216f;
        }
    }
}
