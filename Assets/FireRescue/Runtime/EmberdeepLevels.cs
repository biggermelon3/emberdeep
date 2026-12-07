using System;
using System.Collections.Generic;
using UnityEngine;

namespace FireRescue
{
    // What a hex tile is. Tree and Grass carry fuel; every other kind never burns (fire only ever spreads fuel to
    // neighbouring fuel, FireRun.Board.cs, so a fuel-less tile is a firebreak). Rock, River and Lawn came with the
    // whole-board hex tiles (2026-12-03, EmberdeepHexBoard); Lawn is also every border tile's default.
    public enum HexTileKind { Tree, Grass, Clearing, Cabin, Rock, River, Lawn }

    // LoopSpec §8 (workstream LV): the hand-authored Emberdeep levels. Each level brings in one new thing and teaches it
    // through the board itself, with no text. Since LEVELDATA (2026-12-05) they are EmberdeepLevelAsset files in
    // Assets/FireRescue/Levels, played in the order of Resources/EmberdeepLevelOrder (EmberdeepLevels.Stages below); each
    // asset's Notes carry its design history (what used to be the comments of the code table here). FireRun.StartStage
    // builds the Emberdeep board from the campaign only; the legacy tool flow keeps its generated field (FireRun.cs
    // Counts/Starts). The map key below is the map-text import/export format (EmberdeepLevelAsset.ImportMap / MapText).
    //
    // The board is hexagon tiles with straight columns (EmberdeepBoardLayout, 2026-12-02; the maps were a square grid
    // before): every odd column sits half a row farther back, so the rows zigzag.
    // MAP: one string per line, the far side of the board on top (as the seated player sees it), the front line last.
    // Width 2*columns+1: column c is character 2c+1, the lane g between columns g-1 and g is character 2g. Each field
    // line is one half-row and holds only the columns of its parity: the front (last) line the even columns 0, 2, 4..,
    // the line above it the odd columns 1, 3, 5.., and so on; row r of column c is field line 2r+(c&1) counted from the
    // front. Every other character of a field line is a space, so a map reads as the staggered board itself:
    //     "   T   T   T "   odd columns, row 1
    //     " T   T   T   "   even columns, row 1
    //     "   T   T   T "   odd columns, row 0
    //     " T   T   T   "   even columns, row 0 (front)
    //   Tiles:       T tree   F tree on fire at the start   g meadow grass   G grass on fire at the start
    //                . bare clearing   H cabin   ^ rock   ~ river   , lawn (short grass that never burns)
    //                (space) not part of the field: a plain border tile (see "The whole board" below)
    //                Only T F g G burn. . H ^ ~ , hold no fuel, so fire never enters them: a line of them is a
    //                firebreak. ~ reads as one: lay river tiles edge to edge (tiles in one column share an edge; a
    //                tile and the one half a row ahead or behind in the next column share one too). A sheep lane that
    //                crosses a river tile gets a ford (stepping stones) on it, so lanes may cross rivers. A water tower
    //                stands in the middle of a . , or ^ tile (or a border lawn or rock tile touching the field), never
    //                on T F g G H ~ (FireRun.Spots).
    //   Sheep lines (above the field, only S and spaces): S in a lane = a sheep home. The lowest sheep line is 1.05
    //                behind the back field line, each line above it 1.15 further back.
    // The whole board (2026-12-03, EmberdeepHexBoard): every spot of the hex lattice on the plinth that the map leaves
    // empty is a border tile, out to the plinth's edge (ragged on purpose: a few tiles stick out). Border tiles never
    // burn and are drawn in lower contrast than the field: lawn, a few rocks round the rim, the front apron (the sheep's
    // bank, the piece tray) as plain lawn, and a river. Two ways to get border river:
    //   - RiverSide -1 / +1: a river runs down that side of the board from the back edge and leaves through the side
    //     edge level with the front row. 0: none.
    //   - A ~ tile on the field's back line or outer column carries on through the border to the board's edge (straight
    //     back, or sideways), unless it would pass a sheep home or the weathervane.
    // Positions (arena units, EmberdeepBoardLayout.HexX/HexZ): column x=(c-(columns-1)/2)*.996, tile z=3+(r+(c odd?.5:0))
    // *1.15. Neighbouring tiles are 1.15 apart and fire spreads tile to tile (FireRun.Board.cs). The field is at most
    // 8 columns by 7 half-rows (§5 Reach: even columns 4 tiles deep, odd columns 3).
    // Jagged play areas (JAGGED 2026-12-04, owner: "jagged edges, instead of just straight row/column"): no field is a
    // full block of its columns and half-rows. Bays of one or two tiles are cut out of the back, the sides and the front
    // (a space: the spot is border lawn, 1.4 mm under the field, or a rock), which leaves the tiles beside them as bumps.
    // Every level is cut differently. Cut only tiles that hold no starting fire, never leave a field tile with no field
    // neighbour, and keep each level's Columns and field lines (the border's notches and juts hash on Columns, the sheep
    // homes and the vane stand behind the back field line). A cut beside a fire can reorder the whole fire (STONE FORD's
    // back-left corner tree turned 29 s into 46 s and made its river worthless), so re-bot every cut (EmberdeepLevelTests).
    //
    // Fire clocks are per level: TreeCatch is the seconds between tree catches (one new tree per tick over the whole
    // board; keep it a whole number so tree catches never tie the half-second grass clock), TreeBurn the seconds a tree
    // burns before it chars. Grass keeps EmberdeepBoardTuning.Grass. Wind shifts stay off whole and half seconds.
    //
    // Hints are what a reasonable player does in Plan: the EditMode level gate (EmberdeepLevelTests) places the towers
    // there and plays the level with a scripted hand. A tower hint is a tile (EmberdeepSpot: column, row of the lattice)
    // whose middle the tower stands on: one with no tree, cabin or water (tile centres since ember-towers3 2026-12-05; tile
    // corners before; grass since round 3).
    //
    // LEVELDATA (2026-12-05): the levels are assets now (EmberdeepLevelAsset in Assets/FireRescue/Levels, ordered by the
    // EmberdeepLevelOrder in Resources; Docs/Emberdeep/LevelData.md). An asset holds the WHOLE board explicitly (BoardTiles:
    // field and border tile by tile, with height steps), so the map text above is now the import/export format
    // (EmberdeepLevelAsset.ImportMap / MapText) and the way tests write small boards. A map level (Map set, BoardTiles null)
    // still gets today's generated border and heights (EmberdeepHexBoard.AutoBoard).
    public sealed class EmberdeepLevel
    {
        // ---- Identity and presentation (from the asset; empty on a map level) ----------------------------------------
        // Id: stable key, progress is saved by it (EmberdeepSave). Name / Chip: English (CAPS, phrase-matched for the
        // text pass); NameZh / ChipZh: zh-Hans, optional (EmberdeepLocalizedText takes them over the table's phrase).
        public string Id="",Name="",NameZh="",Chip="",ChipZh="";
        public EmberdeepChipIcon ChipIcon;
        // What the level teaches: the palm lesson, the Plan spirit's topics (tower, wind, fan) and the gym's order checks
        // read it instead of the level's position.
        public EmberdeepLesson Lesson;
        // Time of day in hours (EmberdeepTimeOfDay); < 0: the default schedule by campaign position.
        public float Hour=-1;
        // Stars (FireRun.CheckOutcome): 1 for a clear, +1 with at most Star2MaxBurnt trees burnt, +1 within Par with every
        // cabin standing (and, when MinSheep > 0, at least that many sheep alive).
        public int Star2MaxBurnt, MinSheep;
        // Coins for the clear and per saved sheep; < 0: by campaign position (FireRun's curve, what the code levels paid).
        public int ClearCoins=-1, SheepCoins=-1;

        // ---- The board ---------------------------------------------------------------------------------------------
        // A map level: Map (the key above), border and heights generated. An explicit level (EmberdeepLevelAsset):
        // BoardTiles (every tile of the board, field and border, with its height steps), Homes (sheep homes, board x, z),
        // FieldColumns x FieldLines (the field's lattice: columns 0..FieldColumns-1 centred on the board, field lines
        // 0..FieldLines-1 from the front) and FixedSeed (decor; AutoBoard's heights). Map then reads back as map text.
        public string[] Map{get=>map??(BoardTiles!=null?mapText??=MapText():null);set{map=value;mapText=null;parsed=false;}}
        string[] map,mapText;
        public EmberdeepTileData[] BoardTiles;
        public Vector2[] Homes;
        public int FieldColumns, FieldLines;
        public int? FixedSeed;
        public bool Explicit=>BoardTiles!=null && map==null;
        // Decor and the generated heights hash on it (EmberdeepHexBoard.SeedOf): an explicit level's FixedSeed, else the map's.
        public int Seed
        {
            get
            {
                if(FixedSeed.HasValue)return FixedSeed.Value;
                var m=Map;if(m==null)return 0;
                unchecked{int h=17;foreach(var line in m)foreach(char ch in line)h=h*31+ch;return h&0xFFFF;}
            }
        }
        public float TreeCatch=10, TreeBurn=60, StartHeat=100;
        public FireWindPlan Wind;
        public FirePieceSet Pieces;
        public int BurnLimit=1;
        // Three-star time. The LV2 rule (re-applied by JAGGED 2026-12-04 on the jagged maps and tower v2): 1.5 x the
        // nine-player median of the plain bot (EmberdeepLevelBot.PlayPathSpread), rounded up to 5 s, and at least 1.15 x
        // each water path's median (EmberdeepUpgradePathTests), and every one of the nine within it. Re-set again after the
        // waiting flock (cs:416). CLOVER MEADOW's (sheep-meadow, named SHEEP MEADOW until 2026-12-06) 35 is the rule's now (it said 30 before cs:416, and LV2 kept 35 there: the
        // first level stays generous for a player still learning to aim). Re-set for the 2.5x tile steps (HEIGHTS2
        // 2026-12-05, EmberdeepHexBoard.HeightScale): WELL HOLLOW 50 -> 25, the rest unchanged; 3x gives the same ten, 2x
        // today's (WELL HOLLOW 50).
        public float Par=60;
        // RAIN FAN (ember-fan 2026-12-03, LoopSpec §3.8): on for the fan lesson (GREAT PASTURE, the level whose Lesson is
        // Fan) and every level after it; FireRun.FanUnlocked. FireRun.FanDevOverride (F7) tries it
        // anywhere.
        public bool Fan;
        public EmberdeepSpot[] TowerHints=Array.Empty<EmberdeepSpot>();
        // Cabins off the tile grid (board x, z), after the map's H tiles. Keep them .55+ from trunks and on the board.
        public Vector2[] CabinSpots=Array.Empty<Vector2>();
        // Each cabin spot's facing (degrees, as EmberdeepTileData.Yaw), by index; a missing entry faces 0.
        public float[] CabinSpotYaws=Array.Empty<float>();
        // The border river's side (-1 left, +1 right, 0 none); see "The whole board" above. Scenery only: no sim effect.
        public int RiverSide;

        // ---- Parsed from Map ----------------------------------------------------------------------------------------
        public readonly struct TreeCell
        {
            public readonly int Column, Row;public readonly bool Burning;
            public TreeCell(int column,int row,bool burning){Column=column;Row=row;Burning=burning;}
        }
        public readonly struct GrassPatch
        {
            public readonly Vector2 At;public readonly bool Burning;
            public GrassPatch(Vector2 at,bool burning){At=at;Burning=burning;}
        }
        // Every tile of the field, front line first, left to right. Index: its place in Trees, Grass or Cabins (-1 for a
        // tile without fuel or cabin: clearing, rock, river, lawn).
        public readonly struct TileCell
        {
            public readonly int Column, Row, Index;public readonly HexTileKind Kind;public readonly Vector2 At;
            public TileCell(int column,int row,HexTileKind kind,int index,Vector2 at){Column=column;Row=row;Kind=kind;Index=index;At=at;}
        }
        public int Columns{get{Parse();return columns;}}
        // Tiles deep in the even columns (odd columns hold one fewer when HalfRows is odd), and field lines (half-rows).
        public int Rows{get{Parse();return rows;}}
        public int HalfRows{get{Parse();return halfRows;}}
        // Front line first, left to right: the order of FireRun.Trees.
        public TreeCell[] Trees{get{Parse();return trees;}}
        public TileCell[] Tiles{get{Parse();return tiles;}}
        public Vector2[] Cabins{get{Parse();return cabins;}}            // board x, z
        // Each cabin's facing (degrees about up, 0: the kit's own, door toward the player), in the order of Cabins: a cabin
        // tile's EmberdeepTileData.Yaw (a map level's are 0), then CabinSpotYaws. Looks only (FireRun.Prop.Yaw).
        public float[] CabinYaws{get{Parse();return cabinYaws;}}
        public Vector2[] SheepHomes{get{Parse();return sheep;}}         // nearest the field first, then left to right
        public GrassPatch[] Grass{get{Parse();return grass;}}
        public int Starts{get{int n=0;foreach(var t in Trees)if(t.Burning)n++;foreach(var g in Grass)if(g.Burning)n++;return n;}}

        int columns,rows,halfRows;bool parsed;
        TreeCell[] trees;TileCell[] tiles;Vector2[] cabins,sheep;GrassPatch[] grass;float[] cabinYaws;
        // Cabin spots after the field's cabins, with their yaws (both parsers).
        void AddCabinSpots(List<Vector2> cabinList,List<float> yawList)
        {
            if(CabinSpots==null)return;
            for(int i=0;i<CabinSpots.Length;i++){cabinList.Add(CabinSpots[i]);yawList.Add(CabinSpotYaws!=null && i<CabinSpotYaws.Length?CabinSpotYaws[i]:0);}
        }

        public float ColumnX(int c){Parse();return X(c);}
        public static float TileZ(int column,int row)=>EmberdeepBoardLayout.HexZ(column,row);
        // The z of field line k (half-row k from the front).
        public static float LineZ(int line)=>EmberdeepBoardLayout.FrontRowZ+line*EmberdeepBoardLayout.RowSpacing*.5f;
        // The lane g between columns g-1 and g (half a column outside the field at either end).
        public float GapX(int g){Parse();return Gap(g);}
        float X(int c)=>EmberdeepBoardLayout.HexX(c,columns);
        float Gap(int g)=>X(g)-EmberdeepBoardLayout.ColumnSpacing*.5f;
        // A tile's middle on this board (x, 0, z): where a tower on that spot stands.
        public Vector3 Point(EmberdeepSpot spot){Parse();var p=spot.Point(columns);return new Vector3(p.x,0,p.y);}

        void Parse()
        {
            if(parsed)return;
            if(Explicit){ParseExplicit();return;}
            if(Map==null || Map.Length<1)throw new ArgumentException("level map needs at least one field line");
            int width=Map[0].Length;
            if(width<3 || width%2==0)throw new ArgumentException($"level map width {width}: must be 2*columns+1");
            columns=(width-1)/2;
            foreach(var line in Map)if(line.Length!=width)throw new ArgumentException($"level map line \"{line}\" is not {width} wide");
            // Sheep lines: only spaces and S. The rest are field lines, front line last.
            int top=0;
            while(top<Map.Length && IsSheepLine(Map[top]))top++;
            halfRows=Map.Length-top;rows=(halfRows+1)/2;
            if(halfRows<1)throw new ArgumentException("level map has no field lines");
            if(halfRows>EmberdeepBoardLayout.MaxHalfRows || columns>EmberdeepBoardLayout.MaxColumns)throw new ArgumentException($"level map {columns} columns x {halfRows} lines is larger than the board");
            var treeList=new List<TreeCell>();var tileList=new List<TileCell>();var cabinList=new List<Vector2>();var sheepList=new List<Vector2>();var grassList=new List<GrassPatch>();
            var yawList=new List<float>();
            for(int k=0;k<halfRows;k++)
            {
                string line=Map[Map.Length-1-k];int r=k/2;
                for(int i=0;i<width;i++)
                {
                    char ch=line[i];int c=(i-1)/2;
                    bool cell=i%2==1 && (c&1)==(k&1);
                    if(!cell)
                    {
                        if(ch!=' ')throw new ArgumentException($"level map line \"{line}\": '{ch}' at {i} is off this half-row's tiles (field line {k} from the front holds the {(k%2==0?"even":"odd")} columns)");
                        continue;
                    }
                    var at=new Vector2(X(c),TileZ(c,r));
                    switch(ch)
                    {
                        case 'T':case 'F':tileList.Add(new TileCell(c,r,HexTileKind.Tree,treeList.Count,at));treeList.Add(new TreeCell(c,r,ch=='F'));break;
                        case 'g':case 'G':tileList.Add(new TileCell(c,r,HexTileKind.Grass,grassList.Count,at));grassList.Add(new GrassPatch(at,ch=='G'));break;
                        case 'H':tileList.Add(new TileCell(c,r,HexTileKind.Cabin,cabinList.Count,at));cabinList.Add(at);yawList.Add(0);break;
                        case '.':tileList.Add(new TileCell(c,r,HexTileKind.Clearing,-1,at));break;
                        case '^':tileList.Add(new TileCell(c,r,HexTileKind.Rock,-1,at));break;
                        case '~':tileList.Add(new TileCell(c,r,HexTileKind.River,-1,at));break;
                        case ',':tileList.Add(new TileCell(c,r,HexTileKind.Lawn,-1,at));break;
                        case ' ':break;
                        default:throw new ArgumentException($"level map: '{ch}' is not a tile glyph (T F g G . H ^ ~ , or space)");
                    }
                }
            }
            // Sheep behind the field, nearest line first.
            for(int line=top-1;line>=0;line--)
            {
                float z=LineZ(halfRows-1)+1.05f+(top-1-line)*EmberdeepBoardLayout.RowSpacing;
                for(int g=0;g<=columns;g++)if(Map[line][2*g]=='S')sheepList.Add(new Vector2(Gap(g),z));
            }
            AddCabinSpots(cabinList,yawList);
            trees=treeList.ToArray();tiles=tileList.ToArray();cabins=cabinList.ToArray();cabinYaws=yawList.ToArray();sheep=sheepList.ToArray();grass=grassList.ToArray();
            if(trees.Length==0)throw new ArgumentException("level map has no trees");
            parsed=true;
        }
        static bool IsSheepLine(string line)
        {
            bool any=false;
            for(int i=0;i<line.Length;i++){char k=line[i];if(k=='S' && i%2==0)any=true;else if(k!=' ')return false;}
            return any;
        }
        // An explicit board: the field tiles of BoardTiles in the map's order (front line first, left to right: the order
        // of FireRun.Trees, which the sim's catch order depends on), the homes as given.
        void ParseExplicit()
        {
            columns=FieldColumns;halfRows=FieldLines;rows=(halfRows+1)/2;
            if(columns<1 || halfRows<1)throw new ArgumentException($"level {Id}: field lattice {columns} columns x {halfRows} lines");
            if(halfRows>EmberdeepBoardLayout.MaxHalfRows || columns>EmberdeepBoardLayout.MaxColumns)throw new ArgumentException($"level {Id}: {columns} columns x {halfRows} lines is larger than the board");
            // A field tile may stand anywhere on the board, inside the lattice or not (user request 2026-12-05: paint trees and
            // grass on any tile). The lattice still places the board (centring, the front line) and the sheep lanes; fire
            // spreads by distance, so a tile outside it plays like any other.
            var field=new List<EmberdeepTileData>();
            foreach(var t in BoardTiles)if(t.Field)field.Add(t);
            field.Sort((a,b)=>{int ka=2*a.Row+(a.Column&1),kb=2*b.Row+(b.Column&1);return ka!=kb?ka.CompareTo(kb):a.Column.CompareTo(b.Column);});
            var treeList=new List<TreeCell>();var tileList=new List<TileCell>();var cabinList=new List<Vector2>();var grassList=new List<GrassPatch>();
            var yawList=new List<float>();
            foreach(var t in field)
            {
                int c=t.Column,r=t.Row;var at=new Vector2(X(c),TileZ(c,r));
                switch(t.Kind)
                {
                    case HexTileKind.Tree:tileList.Add(new TileCell(c,r,HexTileKind.Tree,treeList.Count,at));treeList.Add(new TreeCell(c,r,t.Burning));break;
                    case HexTileKind.Grass:tileList.Add(new TileCell(c,r,HexTileKind.Grass,grassList.Count,at));grassList.Add(new GrassPatch(at,t.Burning));break;
                    case HexTileKind.Cabin:tileList.Add(new TileCell(c,r,HexTileKind.Cabin,cabinList.Count,at));cabinList.Add(at);yawList.Add(t.Yaw);break;
                    default:tileList.Add(new TileCell(c,r,t.Kind,-1,at));break;
                }
            }
            AddCabinSpots(cabinList,yawList);
            trees=treeList.ToArray();tiles=tileList.ToArray();cabins=cabinList.ToArray();cabinYaws=yawList.ToArray();sheep=Homes!=null?(Vector2[])Homes.Clone():Array.Empty<Vector2>();grass=grassList.ToArray();
            if(trees.Length==0)throw new ArgumentException($"level {Id}: no trees");
            parsed=true;
        }
        // Forget what was read from the board (after changing BoardTiles, Homes, the lattice or CabinSpots in place).
        public void Reparse(){parsed=false;mapText=null;}

        // ---- Map text (import / export) ----------------------------------------------------------------------------
        static char Glyph(HexTileKind kind,bool burning)=>kind switch
        {
            HexTileKind.Tree=>burning?'F':'T',HexTileKind.Grass=>burning?'G':'g',HexTileKind.Cabin=>'H',HexTileKind.Rock=>'^',
            HexTileKind.River=>'~',HexTileKind.Lawn=>',',_=>'.',
        };
        // The explicit field and homes as map text (the key above). Lossy: border tiles, heights and the seed are not in
        // it, and a home off the lanes or the sheep lines is left out (MapTextLosses says which).
        string[] MapText()=>MapText(out _);
        public string[] MapText(out List<string> losses)
        {
            losses=new List<string>();
            int cols=FieldColumns,lines=FieldLines,width=2*cols+1;
            var field=new char[lines][];for(int k=0;k<lines;k++)field[k]=new string(' ',width).ToCharArray();
            foreach(var t in BoardTiles)
            {
                if(!t.Field)continue;int k=2*t.Row+(t.Column&1);
                if(t.Column<0 || t.Column>=cols || k<0 || k>=lines){losses.Add($"field tile ({t.Column},{t.Row}) off the field");continue;}
                field[k][2*t.Column+1]=Glyph(t.Kind,t.Burning);
            }
            var sheepLines=new List<char[]>();
            float baseZ=LineZ(lines-1)+1.05f;
            foreach(var h in Homes??Array.Empty<Vector2>())
            {
                int line=Mathf.RoundToInt((h.y-baseZ)/EmberdeepBoardLayout.RowSpacing),lane=-1;
                for(int g=0;g<=cols;g++)if(Mathf.Abs(EmberdeepBoardLayout.HexX(g,cols)-EmberdeepBoardLayout.ColumnSpacing*.5f-h.x)<.01f)lane=g;
                if(line<0 || lane<0 || Mathf.Abs(baseZ+line*EmberdeepBoardLayout.RowSpacing-h.y)>.01f){losses.Add($"sheep home {h} is off the lanes");continue;}
                while(sheepLines.Count<=line)sheepLines.Add(new string(' ',width).ToCharArray());
                sheepLines[line][2*lane]='S';
            }
            var map=new List<string>();
            for(int line=sheepLines.Count-1;line>=0;line--)
            {
                if(Array.IndexOf(sheepLines[line],'S')<0){losses.Add($"sheep line {line} is empty (map text needs an S on every sheep line)");continue;}
                map.Add(new string(sheepLines[line]));
            }
            for(int k=lines-1;k>=0;k--)map.Add(new string(field[k]));
            return map.ToArray();
        }
    }

    // One hex tile of a level's whole board (EmberdeepLevelAsset.Tiles, EmberdeepLevel.BoardTiles).
    [Serializable]
    public struct EmberdeepTileData
    {
        // Lattice spot: EmberdeepBoardLayout.HexX(Column, the level's FieldColumns) / HexZ(Column, Row). The field is columns
        // 0..FieldColumns-1, rows from 0 at the front; border spots run negative and past the field.
        public int Column, Row;
        public HexTileKind Kind;
        // Part of the play area (the sim's trees, grass, cabins, firebreaks); false: border scenery (never burns).
        public bool Field;
        // A field Tree or Grass tile alight when the fight starts.
        public bool Burning;
        // Height in steps of EmberdeepHexBoard.Step (one global HeightScale). The board's rise, the fall behind the field,
        // the flat apron and the rivers' water level are rules applied on top (EmberdeepHexBoard.LiftsFromSteps).
        public int Height;
        // Which way what stands on the tile faces, degrees about up (clockwise seen from above). Cabins only today: 0 is the
        // kit's own facing, the door toward the player (owner item 5, 2026-12-06; the gym's Turn cabin brush sets it). Looks
        // only: no rule reads it, and the level's Fingerprint leaves it out.
        public float Yaw;
        public EmberdeepTileData(int column,int row,HexTileKind kind,bool field,bool burning=false,int height=0)
        {Column=column;Row=row;Kind=kind;Field=field;Burning=burning;Height=height;Yaw=0;}
        public override string ToString()=>$"({Column},{Row}) {Kind}{(Field?" field":"")}{(Burning?" burning":"")} h{Height}{(Yaw!=0?$" yaw{Yaw:0.#}":"")}";
    }
    // What a level teaches (EmberdeepLevel.Lesson): the chips of the 10 code levels, plus None.
    public enum EmberdeepLesson { None, Palm, Pump, Tower, Wind, Grass, River, Fan, Flock, Storm, Finale }
    // The level card's chip icon (EmberdeepUiIcons).
    public enum EmberdeepChipIcon { Drop, Fist, Up, Sheep, Star, Tree }

    public static class EmberdeepLevels
    {
        // ---- The campaign (LEVELDATA 2026-12-05) -----------------------------------------------------------------------
        // Indexed by FireRun.Stage: the levels of the EmberdeepLevelOrder in Resources (or OrderOverride), in its order.
        // Position means order only: unlocks, "next level", the finale after the last. Everything else a level does is
        // its own (EmberdeepLevel: lesson, name, chip, hour, stars, rewards, board).
        public static EmberdeepLevel[] Stages
        {
            get
            {
                if(campaign==null || builtVersion!=Version)
                {
                    var order=Order;builtVersion=Version;
                    if(!order){Debug.LogError("Emberdeep: no level order (Resources/"+EmberdeepLevelOrder.ResourceName+")");campaign=Array.Empty<EmberdeepLevel>();}
                    else campaign=order.BuildCampaign();
                }
                return campaign;
            }
        }
        static EmberdeepLevel[] campaign;static int builtVersion=-1;
        // Bumped whenever a level asset or the order changes (their OnValidate, EmberdeepLevelAsset.Invalidate): the next
        // read rebuilds the campaign.
        public static int Version {get;private set;}
        public static void Invalidate()=>Version++;
        // The order the game plays: OrderOverride (the gym, tests) or the one in Resources.
        public static EmberdeepLevelOrder Order=>orderOverride?orderOverride:EmberdeepLevelOrder.Default;
        static EmberdeepLevelOrder orderOverride;
        public static EmberdeepLevelOrder OrderOverride {get=>orderOverride;set{orderOverride=value;Invalidate();}}
        // Campaign position of a level by id, or -1.
        public static int IndexOf(string id)
        {
            if(string.IsNullOrEmpty(id))return -1;
            var stages=Stages;for(int i=0;i<stages.Length;i++)if(stages[i].Id==id)return i;
            return -1;
        }
        // The first level that teaches this, or -1.
        public static int FirstWith(EmberdeepLesson lesson)
        {
            var stages=Stages;for(int i=0;i<stages.Length;i++)if(stages[i].Lesson==lesson)return i;
            return -1;
        }
        public static EmberdeepLesson LessonAt(int stage)=>stage>=0 && stage<Count?Stages[stage].Lesson:EmberdeepLesson.None;

        // Dev/test fixture (FireRun.LevelOverride): the generated compact field the board-sim, piece and layout tests were
        // written against before the levels were authored (workstreams L2, L3, O), on hex tiles since 2026-12-02. Full
        // fields of 3x1, 5x2, 6x3, 8x3 and 7x4 tiles (both column parities as deep, except the 4-row field: its odd
        // columns hold 3), fires every count/starts trees, grass tiles on a checker inside the field, the old cabins,
        // flocks, winds, tower counts and per-incident clocks. Not used by the game.
        public static EmberdeepLevel GeneratedGrid(int stage)
        {
            if(stage<FireRun.PalmLessons)
            {
                // T's PALM RESCUE grove: 5 trees, three fires, three sheep (the palm lesson's map, old clocks).
                return new EmberdeepLevel{Map=new[]{"  S    ","  S S  "," F   T ","   T   "," F   F "},Lesson=EmberdeepLesson.Palm,
                    TreeCatch=10,TreeBurn=100/.8f,StartHeat=FireRun.PalmLessonHeat,BurnLimit=2,Par=25};
            }
            int i=Mathf.Clamp(stage-FireRun.PalmLessons,0,4);
            int[] columnsOf={3,5,6,8,7},rowsOf={1,2,3,3,4},startsOf={3,5,8,10,12},flocks={3,4,5,6,8},parity={-1,0,1,0,1};
            float[] pars={25,50,70,90,110};
            int columns=columnsOf[i],rows=rowsOf[i],lines=Mathf.Min(2*rows,EmberdeepBoardLayout.MaxHalfRows);
            // Tiles front line first, left to right (the order of the level's tiles): grass on a checker of the inner tiles
            // (never the outer columns, the front row or the back row), trees elsewhere.
            var cells=new List<Vector2Int>();var grass=new HashSet<Vector2Int>();
            for(int k=0;k<lines;k++)for(int c=k&1;c<columns;c+=2)
            {
                int r=k/2;var cell=new Vector2Int(c,r);cells.Add(cell);
                int back=(lines-1-(c&1))/2;
                if(parity[i]>=0 && c>=2 && c<=columns-3 && r>=1 && r<back && ((c+r)&1)==parity[i])grass.Add(cell);
            }
            int count=cells.Count-grass.Count,starts=startsOf[i];
            var fire=new bool[count];for(int k=0;k<starts;k++)fire[k*count/starts]=true;
            int lanes=columns-1,sheepLines=(flocks[i]+lanes-1)/lanes;
            var map=new List<string>();
            for(int line=sheepLines-1;line>=0;line--)
            {
                var chars=new string(' ',2*columns+1).ToCharArray();
                for(int s=line*lanes;s<Mathf.Min(flocks[i],(line+1)*lanes);s++)chars[2*(1+s%lanes)]='S';
                map.Add(new string(chars));
            }
            var field=new char[lines][];for(int k=0;k<lines;k++)field[k]=new string(' ',2*columns+1).ToCharArray();
            int tree=0;
            foreach(var cell in cells)
            {
                int k=2*cell.y+(cell.x&1);
                field[k][2*cell.x+1]=grass.Contains(cell)?'g':fire[tree++]?'F':'T';
            }
            for(int k=lines-1;k>=0;k--)map.Add(new string(field[k]));
            var cabins=i==2?new[]{new Vector2(3.5f,4.75f)}:i==3?new[]{new Vector2(4.35f,5.6f)}:i==4?new[]{new Vector2(-4.2f,5.3f),new Vector2(4.2f,4.15f)}:Array.Empty<Vector2>();
            var winds=new[]{new FireWindPlan(0,0),new FireWindPlan(90,.45f),new FireWindPlan(0,.7f,30.25f,90,.7f),new FireWindPlan(270,.85f,26.25f,180,.85f),new FireWindPlan(180,1,22.25f,45,.9f)};
            var sets=new[]{new FirePieceSet(0),new FirePieceSet(1),new FirePieceSet(2),new FirePieceSet(2),new FirePieceSet(2)};
            return new EmberdeepLevel{Map=map.ToArray(),TreeCatch=Mathf.Max(1,10-i),TreeBurn=100/(.8f+.15f*i),BurnLimit=Mathf.Max(1,Mathf.CeilToInt(count*.3f)),
                Par=pars[i],Wind=winds[i],Pieces=sets[i],CabinSpots=cabins};
        }
        public static int Count=>Stages.Length;
        public static EmberdeepLevel For(int stage){var stages=Stages;return stages.Length==0?null:stages[Mathf.Clamp(stage,0,stages.Length-1)];}
        // FireRun's per-incident tables (FireRun.Winds, FireRun.PieceSets) read the incident stages.
        public static FireWindPlan[] IncidentWinds()
        {
            var winds=new FireWindPlan[Mathf.Max(0,Stages.Length-FireRun.PalmLessons)];
            for(int i=0;i<winds.Length;i++)winds[i]=Stages[FireRun.PalmLessons+i].Wind;
            return winds;
        }
        public static FirePieceSet[] IncidentPieceSets()
        {
            var sets=new FirePieceSet[Mathf.Max(0,Stages.Length-FireRun.PalmLessons)];
            for(int i=0;i<sets.Length;i++)sets[i]=Stages[FireRun.PalmLessons+i].Pieces;
            return sets;
        }
    }
}
