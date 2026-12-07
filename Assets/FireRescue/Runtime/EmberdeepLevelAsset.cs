using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace FireRescue
{
    // One Emberdeep level as an asset (LEVELDATA 2026-12-05; Docs/Emberdeep/LevelData.md). The game plays the levels of the
    // EmberdeepLevelOrder in Resources, each through Level (the runtime EmberdeepLevel, built once and cached). Everything a
    // level does lives here: the whole board tile by tile (field and border, height steps), sheep homes, cabins off the grid,
    // fire clocks, wind, towers and their Plan hints, the fan, the hour, the stars, the rewards, its name and card chip
    // (en + zh-Hans) and what it teaches. Its position in the order only decides the order (unlocks, next level, the finale
    // after the last).
    //
    // Editing: change the fields, then Invalidate() (OnValidate does it for edits through the inspector / SerializedObject).
    // The generators the code levels used are here as explicit-data tools: ImportMap (map text), AutoBorder, AutoHeights.
    public sealed class EmberdeepLevelAsset : ScriptableObject
    {
        [Tooltip("Stable key: the campaign save keeps stars and sheep by it. Never reuse or rename a shipped id.")]
        public string Id="";
        [Tooltip("Level name, English (CAPS: the text pass matches it)")] public string NameEn="NEW LEVEL";
        [Tooltip("Level name, zh-Hans (optional: falls back to the Translations.tsv phrase, then English). New hanzi need the font rebuilt (LevelData.md).")]
        public string NameZh="";
        [Tooltip("Level card chip, English (one CAPS word)")] public string ChipEn="";
        [Tooltip("Level card chip, zh-Hans (optional)")] public string ChipZh="";
        public EmberdeepChipIcon ChipIcon=EmberdeepChipIcon.Tree;
        [Tooltip("What the level teaches: the palm lesson, the Plan spirit's tower / wind / fan topics and the gym's order checks read it")]
        public EmberdeepLesson Lesson;
        [TextArea(2,12)] public string Notes="";

        [Header("Board")]
        [Tooltip("The field's lattice: columns 0..Columns-1, centred on the board (max 8)")] public int Columns=5;
        [Tooltip("Field lines (half-rows) from the front (max 7): even columns hold (FieldLines+1)/2 tiles")] public int FieldLines=4;
        [Tooltip("Every tile of the board: field tiles (the play area) and border tiles (scenery)")] public List<EmberdeepTileData> Tiles=new List<EmberdeepTileData>();
        [Tooltip("Sheep homes, board x, z (behind the field, in the lanes between columns)")] public List<Vector2> SheepHomes=new List<Vector2>();
        [Tooltip("Cabins off the tile grid, board x, z (after the field's cabin tiles)")] public List<Vector2> CabinSpots=new List<Vector2>();
        [Tooltip("Each cabin spot's facing, degrees clockwise from above (by index; missing = 0, the kit's facing: door toward the player). A cabin tile's facing is its tile's Yaw. Looks only.")]
        public List<float> CabinSpotYaws=new List<float>();
        [Tooltip("Decor seed (rim growth, tile props) and the Auto heights noise")] public int Seed;
        [Tooltip("Auto border only: a river down this side of the border (-1 left, +1 right, 0 none)")] public int AutoRiverSide;

        [Header("Fire")]
        [Tooltip("Seconds between tree catches (whole seconds)")] public float TreeCatch=10;
        [Tooltip("Seconds a tree burns before it chars")] public float TreeBurn=60;
        [Tooltip("Heat of a starting fire (water to put it out)")] public float StartHeat=100;
        [Tooltip("Burnt trees that lose the level")] public int BurnLimit=3;
        public FireWindPlan Wind;
        [Tooltip("Water towers in the tray (one tower hint each)")] public int Towers;
        [Tooltip("The Rain Fan is on")] public bool Fan;
        [Tooltip("Plan hints: one tile per tower, a tile with no tree, cabin or water (the level gate's reasonable player sets the tower in its middle)")]
        public List<EmberdeepSpot> TowerHints=new List<EmberdeepSpot>();

        [Header("Time and stars")]
        [Tooltip("Time of day, hours (7.5 morning .. 19.4 dusk); < 0: the default schedule by campaign position")] public float Hour=-1;
        [Tooltip("Three-star time, seconds (Measure par: the LV2 rule)")] public float Par=60;
        [Tooltip("Star 2: at most this many trees burnt")] public int Star2MaxBurnt;
        [Tooltip("Star 3 also needs this many sheep alive at the clear (0: off)")] public int MinSheep;

        [Header("Rewards")]
        [Tooltip("Coins for the clear; < 0: by campaign position (25 x incident)")] public int ClearCoins=-1;
        [Tooltip("Coins per saved sheep; < 0: by campaign position")] public int SheepCoins=-1;

        // ---- The runtime level ---------------------------------------------------------------------------------------
        [NonSerialized] EmberdeepLevel level;
        // Built once and cached (FireRun.Level is this object). Invalidate after editing.
        public EmberdeepLevel Level=>level??=ToLevel();
        public void Invalidate(){level=null;EmberdeepLevels.Invalidate();}
        void OnValidate()=>Invalidate();
        void OnEnable()=>level=null;
        // A fresh runtime level from the fields (throws ArgumentException on a board it cannot read: Validate says why).
        public EmberdeepLevel ToLevel()
        {
            var l=new EmberdeepLevel
            {
                Id=Id??"",Name=NameEn??"",NameZh=NameZh??"",Chip=ChipEn??"",ChipZh=ChipZh??"",ChipIcon=ChipIcon,Lesson=Lesson,Hour=Hour,
                Star2MaxBurnt=Star2MaxBurnt,MinSheep=MinSheep,ClearCoins=ClearCoins,SheepCoins=SheepCoins,
                BoardTiles=Tiles.ToArray(),Homes=SheepHomes.ToArray(),FieldColumns=Columns,FieldLines=FieldLines,FixedSeed=Seed,
                CabinSpots=CabinSpots.ToArray(),CabinSpotYaws=CabinSpotYaws!=null?CabinSpotYaws.ToArray():Array.Empty<float>(),RiverSide=AutoRiverSide,
                TreeCatch=TreeCatch,TreeBurn=TreeBurn,StartHeat=StartHeat,BurnLimit=BurnLimit,Wind=Wind,
                Pieces=new FirePieceSet(Towers),Fan=Fan,Par=Par,
                TowerHints=TowerHints!=null && TowerHints.Count>0?TowerHints.ToArray():Array.Empty<EmberdeepSpot>(),
            };
            return l;
        }

        // ---- Copy from a runtime level (the export of the code levels, map-text import) ------------------------------
        // Everything a runtime level carries. A map level's border and heights are generated (EmberdeepHexBoard.AutoBoard)
        // exactly as the game built them for it, and its seed is the map's: the asset then builds the same board.
        public void CopyFrom(EmberdeepLevel source)
        {
            Columns=source.Columns;FieldLines=source.HalfRows;
            Tiles=new List<EmberdeepTileData>(source.Explicit?source.BoardTiles:EmberdeepHexBoard.AutoBoard(source));
            SheepHomes=new List<Vector2>(source.SheepHomes);
            CabinSpots=new List<Vector2>(source.CabinSpots??Array.Empty<Vector2>());
            CabinSpotYaws=new List<float>(source.CabinSpotYaws??Array.Empty<float>());
            Seed=source.Seed;AutoRiverSide=source.RiverSide;
            TreeCatch=source.TreeCatch;TreeBurn=source.TreeBurn;StartHeat=source.StartHeat;BurnLimit=source.BurnLimit;Wind=source.Wind;
            Towers=source.Pieces.Towers;Fan=source.Fan;
            TowerHints=new List<EmberdeepSpot>(source.TowerHints??Array.Empty<EmberdeepSpot>());
            Par=source.Par;Star2MaxBurnt=source.Star2MaxBurnt;MinSheep=source.MinSheep;Hour=source.Hour;
            ClearCoins=source.ClearCoins;SheepCoins=source.SheepCoins;
            if(!string.IsNullOrEmpty(source.Id))Id=source.Id;
            if(!string.IsNullOrEmpty(source.Name)){NameEn=source.Name;NameZh=source.NameZh;ChipEn=source.Chip;ChipZh=source.ChipZh;ChipIcon=source.ChipIcon;Lesson=source.Lesson;}
            Invalidate();
        }
        // ---- Map text (EmberdeepLevels.cs key) --------------------------------------------------------------------------
        // The field and the sheep homes as map text: border tiles, heights, cabin spots and the seed are not in it; losses
        // lists what did not fit (homes off the lanes).
        public string[] MapText(out List<string> losses)=>ToLevel().MapText(out losses);
        public string MapTextJoined()=>string.Join("\n",MapText(out _));
        // Replaces the field and the sheep homes with a map's, the border and heights generated as the code levels had them
        // (riverSide: AutoRiverSide), the seed from the map text. Clocks, pieces, hints, stars and the rest stay.
        public void ImportMap(string[] map,int riverSide)
        {
            var parsed=new EmberdeepLevel{Map=map,RiverSide=riverSide,CabinSpots=CabinSpots.ToArray()};
            _=parsed.Trees; // throws on a bad map before anything changes
            Columns=parsed.Columns;FieldLines=parsed.HalfRows;
            Tiles=new List<EmberdeepTileData>(EmberdeepHexBoard.AutoBoard(parsed));
            SheepHomes=new List<Vector2>(parsed.SheepHomes);
            Seed=parsed.Seed;AutoRiverSide=riverSide;
            Invalidate();
        }

        // ---- Generators (the gym's Auto border / Auto heights) ----------------------------------------------------------
        // Lays the border the code levels' rules give for this field and sheep homes (AutoRiverSide's river, rocks, the
        // jagged outline), every border tile at height 0 (AutoHeights after it for the generated bowl). Field tiles stay.
        public void AutoBorder()
        {
            var board=EmberdeepHexBoard.AutoBoard(ToLevel(),border:true,heights:false);
            var heights=new Dictionary<Vector2Int,int>();var yaws=new Dictionary<Vector2Int,float>();
            foreach(var t in Tiles)if(t.Field){heights[new Vector2Int(t.Column,t.Row)]=t.Height;yaws[new Vector2Int(t.Column,t.Row)]=t.Yaw;}
            for(int i=0;i<board.Length;i++)
            {
                var t=board[i];
                t.Height=t.Field && heights.TryGetValue(new Vector2Int(t.Column,t.Row),out int h)?h:0;
                t.Yaw=t.Field && yaws.TryGetValue(new Vector2Int(t.Column,t.Row),out float yaw)?yaw:0; // a cabin keeps its facing
                board[i]=t;
            }
            Tiles=new List<EmberdeepTileData>(board);Invalidate();
        }
        // Every tile's height steps by the code levels' rules (seeded noise per tile, a bowl round the field, at most one
        // step between a field tile and its neighbours), on the board as it is now.
        public void AutoHeights()
        {
            var board=EmberdeepHexBoard.AutoBoard(ToLevel(),border:false,heights:true);
            var steps=new Dictionary<Vector2Int,int>();foreach(var t in board)steps[new Vector2Int(t.Column,t.Row)]=t.Height;
            for(int i=0;i<Tiles.Count;i++)
            {
                var t=Tiles[i];t.Height=steps.TryGetValue(new Vector2Int(t.Column,t.Row),out int h)?h:0;Tiles[i]=t;
            }
            Invalidate();
        }

        // ---- Validation (the gym shows these; empty = playable) -------------------------------------------------------
        public List<string> Validate()
        {
            var problems=new List<string>();
            if(string.IsNullOrWhiteSpace(Id))problems.Add("no id");
            if(string.IsNullOrWhiteSpace(NameEn))problems.Add("no English name");
            var seen=new HashSet<Vector2Int>();int fieldTiles=0,trees=0,fires=0;
            foreach(var t in Tiles)
            {
                var at=new Vector2Int(t.Column,t.Row);
                if(!seen.Add(at))problems.Add($"two tiles at ({t.Column},{t.Row})");
                if(t.Burning && (!t.Field || (t.Kind!=HexTileKind.Tree && t.Kind!=HexTileKind.Grass)))problems.Add($"{t}: only field trees and grass burn");
                if(!t.Field && t.Kind!=HexTileKind.Lawn && t.Kind!=HexTileKind.Rock && t.Kind!=HexTileKind.River)problems.Add($"{t}: a border tile is lawn, rock or river");
                if(t.Field){fieldTiles++;if(t.Kind==HexTileKind.Tree){trees++;if(t.Burning)fires++;}else if(t.Kind==HexTileKind.Grass && t.Burning)fires++;}
            }
            if(trees==0)problems.Add("no trees");
            if(fires==0)problems.Add("no starting fire");
            if(BurnLimit<1)problems.Add("burn limit under 1");
            else if(BurnLimit>=trees && trees>0)problems.Add($"burn limit {BurnLimit} is not reachable with {trees} trees");
            if(Par<=0)problems.Add("no par");
            if(TreeCatch<=0 || TreeBurn<=0)problems.Add("fire clocks must be positive");
            else if(Mathf.Abs(TreeCatch%1)>1e-4f)problems.Add("tree catch: keep it whole seconds (grass catches on the half second)");
            if(Wind.Shifts && Mathf.Abs((Wind.ShiftAt*2)%1)<1e-4f)problems.Add("wind shift: keep it off whole and half seconds");
            if(TowerHints.Count!=Towers)problems.Add($"{Towers} towers, {TowerHints.Count} tower hints");
            var hinted=new HashSet<Vector2Int>();
            foreach(var h in TowerHints)
            {
                if(!hinted.Add(new Vector2Int(h.Column,h.Row)))problems.Add($"two tower hints on {h}");
                int at=Tiles.FindIndex(t=>t.Column==h.Column && t.Row==h.Row);
                if(at<0)problems.Add($"tower hint {h}: no tile there");
                else if(!FireRun.SpotKind(Tiles[at].Kind))problems.Add($"tower hint {h}: a tower never stands on a {Tiles[at].Kind.ToString().ToLowerInvariant()} tile");
            }
            try{var l=ToLevel();_=l.Trees;}
            catch(ArgumentException e){problems.Add(e.Message);}
            return problems;
        }
        // Characters of the zh text (name, chip) the given font has no glyph for (the gym checks against the Caps / Title
        // face, ZCOOL XiaoWei, which build_fonts.py cuts to the Chinese the game uses: LevelData.md).
        public string MissingGlyphs(Font font)
        {
            if(!font)return "";
            var sb=new StringBuilder();
            foreach(char c in (NameZh??"")+(ChipZh??""))if(!char.IsWhiteSpace(c) && !font.HasCharacter(c) && sb.ToString().IndexOf(c)<0)sb.Append(c);
            return sb.ToString();
        }

        // ---- Fingerprint ----------------------------------------------------------------------------------------------
        // Every field that changes how the level plays, as text (EmberdeepLevelDataTests: the export's parity proof retires
        // for a level edited since). Names, chips, notes, the icon and the cabins' facing (tile Yaw, CabinSpotYaws: looks
        // only) are left out.
        public string Fingerprint()
        {
            var c=System.Globalization.CultureInfo.InvariantCulture;var sb=new StringBuilder();
            string F(float v)=>v.ToString("R",c);
            sb.Append(Lesson).Append('|').Append(Columns).Append('x').Append(FieldLines).Append('|').Append(Seed).Append('|');
            foreach(var t in Tiles)sb.Append(t.Column).Append(',').Append(t.Row).Append(',').Append((int)t.Kind).Append(',').Append(t.Field?1:0).Append(t.Burning?1:0).Append(',').Append(t.Height).Append(';');
            sb.Append('|');foreach(var h in SheepHomes)sb.Append(F(h.x)).Append(',').Append(F(h.y)).Append(';');
            sb.Append('|');foreach(var h in CabinSpots)sb.Append(F(h.x)).Append(',').Append(F(h.y)).Append(';');
            sb.Append('|').Append(F(TreeCatch)).Append(',').Append(F(TreeBurn)).Append(',').Append(F(StartHeat)).Append(',').Append(BurnLimit);
            sb.Append('|').Append(F(Wind.Degrees)).Append(',').Append(F(Wind.Strength)).Append(',').Append(F(Wind.ShiftAt)).Append(',').Append(F(Wind.ShiftDegrees)).Append(',').Append(F(Wind.ShiftStrength));
            // ",0,False" and the empty "|" after the tower hints: where the excavators, the plane and the dig hint were (cut
            // 2026-12-05), so a level that never had them keeps its fingerprint (EmberdeepLevelParity).
            sb.Append('|').Append(Towers).Append(",0,False,").Append(Fan);
            sb.Append('|');foreach(var h in TowerHints)sb.Append(h).Append(';');
            sb.Append('|');
            sb.Append('|').Append(F(Hour)).Append(',').Append(F(Par)).Append(',').Append(Star2MaxBurnt).Append(',').Append(MinSheep).Append(',').Append(ClearCoins).Append(',').Append(SheepCoins);
            return sb.ToString();
        }
    }

    // A tile of the hex lattice (column, row as EmberdeepTileData): a tower hint, whose middle the tower stands on
    // (FireRun.Spots). Tile corners until ember-towers3 (2026-12-05); the serialized Column / Row carried over.
    [Serializable]
    public struct EmberdeepSpot : IEquatable<EmberdeepSpot>
    {
        public int Column, Row;
        public EmberdeepSpot(int column,int row){Column=column;Row=row;}
        // Board x, z of the tile's middle on a field of `columns` columns.
        public Vector2 Point(int columns)=>EmberdeepHexBoard.Centre(Column,Row,columns);
        public bool Equals(EmberdeepSpot other)=>Column==other.Column && Row==other.Row;
        public override bool Equals(object obj)=>obj is EmberdeepSpot o && Equals(o);
        public override int GetHashCode()=>Column*397^Row;
        public override string ToString()=>$"({Column},{Row})";
    }
}
