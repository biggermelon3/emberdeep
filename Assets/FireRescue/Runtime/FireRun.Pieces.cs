using System;
using System.Collections.Generic;
using UnityEngine;

namespace FireRescue
{
    // One placement system (ember-towers3, 2026-12-05): the water tower. The excavator and the plane were cut for the store
    // build (owner 2026-11-22; no level has handed them out since) and their code went with tile-centre towers.
    public enum FirePieceKind { Tower }
    // Why a tower can't go on a spot; the placement ghost shows it.
    public enum FirePlaceBlock { None, Phase, NoSpot, Burning, Occupied, Spent }
    // Tower v2 (owner 2026-12-04, D3): what a tower set on a spot faces right now (FireRun.TowerRiskAt). Doomed: a
    // neighbouring tile burns (it would burn the tower down). AtRisk: one of the fire's next forecast catches lands on its
    // tile or a neighbouring one (since 2026-12-06). Placement is allowed either way; the ghost shows it (red / amber).
    public enum TowerRisk { Safe, AtRisk, Doomed }

    // LoopSpec §5-§6 + the Plan bits of §11b (workstream L3): every piece, Plan-look and piece-upgrade number in one
    // block. All values are *tune*. Pieces exist in the Emberdeep (goddess) flow only; the legacy tool flow keeps its
    // pre-placed spray-to-fill reservoirs (§11).
    public static class EmberdeepPieceTuning
    {
        // ---- Spots (ember-towers3 2026-12-05, owner items 13 + 14) ---------------------------------------------------
        // A tower stands in the MIDDLE of a tile with no tree, cabin or water (FireRun.Spots, round 3 2026-12-05): a field
        // clearing, grass, lawn or rock tile, or a border lawn or rock tile within two rings of the field, never the front
        // apron (tray, sheep bank, pump) nor rim decor. One tile, one height: the tower stands on its tile's top. Before
        // this it stood on tile corners (between three trees), and the field's rim had none.
        public const float BurningSpotRadius=.6f; // a burning sheep this close (on the tile: the apothem is .575) makes it a burning spot
        public const float CabinKeepOut=.6f;      // a cabin keeps towers off the tile it stands on (a cabin TILE is never a spot);
                                                  // .9 until the headset check 2026-12-06 also took the tile next to STONE FORD's
        public const float SheepKeepOut=.6f;      // a waiting or running sheep on the tile takes it
        public const float VaneKeepOut=EmberdeepHexBoard.VaneKeepOut; // rocks and decor keep this far; a tower only the vane's own tile

        // ---- Water tower (arrives full, rains once on its own; burns down when fire reaches the tiles round it) ------
        // Tile centres (2026-12-05): 2.1 rains on its own tile and the 12 nearest (the 6 neighbours at 1.15 and the next 6
        // at 1.99; the ring after is 2.30 out), the count the corner towers had at 2.3. Measured flat (FireRun.InRain: the
        // shower is a column), so a raised or sunken tile is in or out by where it stands, not by its height.
        public const float TowerRadius=2.1f, TowerRadiusPerLevel=.4f, TowerSeconds=4, TowerRainPerSecond=35;
        public const float TowerWetness=EmberdeepBoardTuning.FullSoak; // soaks like palm water: 8 s of protection after
        public const float PointRadius=.05f; // the rain lands on each fuel and sheep in its column: a splash this wide on each
        public const float RainHeight=.7f; // the rain point's height over the tile (tree anchor height): sounds and splashes
        // Tower v2 (owner 2026-12-04, D3: a defensive placement, not place-and-win). Fire entering its radius sets it off:
        // it creaks and shakes for TowerWindUpSeconds, then rains the full TowerSeconds. Burning tiles among its (up to six)
        // neighbouring tiles drain its health: TowerBurnSeconds[n-1] from full to destroyed with n of them burning; a
        // burning sheep on its tile counts as one, TowerMaxBurners at most. At 0 it collapses to a charred stump: the rain
        // stops, and the stump stays on its tile for the rest of the level. Nothing heals it; water on the burning tiles
        // only stops the damage (they stop burning).
        // Placed ahead of the fire (fire in its radius, none next to it) it rains the full 4 s before the next catch can
        // reach its neighbours (catches come every 6 s or more on every level, and the rain soaks them). Dropped in next to
        // burning tiles it dies in the wind-up or after a sliver of rain: with one, at 1.5 s = .75 s wind-up + .75 s of rain
        // (19% of a full rain); with two 1.2 s (11%); with three 1 s (6%); four or more fall in the wind-up.
        // Tuning (2026-12-04): the owner's first numbers were ~3 s with one, ~1 s with three. On the real levels nearly every
        // red spot has ONE burning neighbour (the starting fires stand alone), and 3 s gave such a tower .75 + 2.25 s = 56%
        // of its rain before it fell; 1.5 s keeps it to a sliver. Tile centres (2026-12-05) have six neighbours, not three
        // tiles at a corner: four to six burning go on down by .1 s each (.9, .8, .7), all inside the wind-up.
        public const float TowerWindUpSeconds=.75f;
        public static readonly float[] TowerBurnSeconds={1.5f,1.2f,1,.9f,.8f,.7f};
        public const int TowerMaxBurners=6;

        // ---- Upgrades (§7) ----------------------------------------------------------------------------------
        public static readonly int[] SlotPrices={120,240};     // SLOT: +1 tower on every level that hands out pieces
        public static readonly int[] TowerPrices={80,160,260}; // TOWER: +TowerRadiusPerLevel rain radius

        // ---- Plan look (§6, EmberdeepPlanLook) -------------------------------------------------------------------
        public const float Grade=.15f;              // strength of the whitish grade while time is stopped
        public const float FloodSeconds=.9f;     // colour floods back from the board centre when the fire resumes
        public const float FloodEdge=.05f;       // m, the soft, warm front of the flood
        public const float FloodReach=.75f;      // m, a radius past the farthest board corner from the centre
        public const float ParticleGrade=.3f;    // the frozen fire keeps most of its colour (it is the thing to read)
        public const float WarmupSeconds=.7f;    // fire and smoke are simulated this long before they freeze
        public const float HumVolume=.16f, CrackleVolume=.11f, WhooshVolume=.55f;
    }

    // One level's pieces: its towers (EmberdeepLevel.Pieces).
    public readonly struct FirePieceSet
    {
        public readonly int Towers;
        public FirePieceSet(int towers){Towers=towers;}
        public bool Any=>Towers>0;
        public override string ToString()=>Towers+" towers";
    }

    public sealed partial class FireRun
    {
        // Keyed by IncidentIndex: the incident stages' sets, authored with the levels (EmberdeepLevels, workstream LV).
        public static FirePieceSet[] PieceSets=>EmberdeepLevels.IncidentPieceSets();
        public sealed class Piece
        {
            public FirePieceKind Kind;
            public int Spot=-1; // index into Spots; -1 while in the tray
            public bool Placed=>Spot>=0;
            // Used: it went off (wind-up, rain) or burnt down; it never goes off again. Tower v2 (2026-12-04): Health 1 -> 0
            // while tiles next to it burn (Burners of them last tick); Destroyed at 0 (the stump). RainedSeconds: how much of
            // its TowerSeconds it got to rain.
            public bool Raining, Used, Winding, Destroyed;
            public float RainRemaining, WindUpRemaining, Health=1, RainedSeconds;
            public int Burners;
            public bool Damaged=>Health<1;
        }

        public Piece[] Pieces { get; private set; }=Array.Empty<Piece>();
        // Tower spots: tile centres (arena units, y the tile's lift), front to back, then left to right.
        public Vector3[] Spots { get; private set; }=Array.Empty<Vector3>();
        int[] spotTile=Array.Empty<int>(),tileSpot=Array.Empty<int>(),spotField=Array.Empty<int>();int[][] spotNeighbours=Array.Empty<int[]>();
        // Board tiles the view keeps for its rim decor (lanterns, rim bushes, grove trees: FireRescueGame.DressBoard): a
        // tower never stands there. Kept per board, so a rebuilt board starts clear until its decor is placed again.
        EmberdeepHexBoard blockedBoard;readonly HashSet<int> blockedTiles=new HashSet<int>();
        public FirePieceSet PieceSet=>!BoardRules || IsPalmLesson?default:Level!=null?Level.Pieces:PieceSets[Mathf.Clamp(IncidentIndex,0,PieceSets.Length-1)];
        public bool HasPieces=>Pieces.Length>0;
        public int PiecesInTray { get { int n=0; foreach(var p in Pieces) if(!p.Placed)n++; return n; } }
        public event Action<int> TowerCreaked;      // piece index: fire entered its radius, the wind-up starts
        public event Action<int> TowerRained;       // piece index: the rain starts (after the wind-up)
        public event Action<int> TowerFell;         // piece index: burnt down to a stump

        // ---- Upgrades -----------------------------------------------------------------------------------------
        public int SlotLevel { get; private set; }
        public int TowerLevel { get; private set; }
        public int SlotLevels=>EmberdeepPieceTuning.SlotPrices.Length;
        public int TowerLevels=>EmberdeepPieceTuning.TowerPrices.Length;
        public float TowerRadius=>EmberdeepPieceTuning.TowerRadius+TowerLevel*EmberdeepPieceTuning.TowerRadiusPerLevel;
        public int SlotUpgradeCost=>SlotLevel<SlotLevels?EmberdeepPieceTuning.SlotPrices[SlotLevel]:0;
        public int TowerUpgradeCost=>TowerLevel<TowerLevels?EmberdeepPieceTuning.TowerPrices[TowerLevel]:0;
        // Playtest 2026-11-22: SLOT and TOWER were for sale before the player had ever seen a tower. Both stay locked until
        // the level that introduces towers: in its Plan (the tray shows them), or for good once it has been cleared.
        // The first level of the campaign with towers in its tray (position: an unlock).
        public static int TowerStage=>Mathf.Max(0,Array.FindIndex(EmberdeepLevels.Stages,l=>l.Pieces.Towers>0));
        public bool TowersIntroduced=>Stage>=TowerStage || HighestUnlockedStage>TowerStage;
        public bool CanUpgradeSlot=>GemMode && InSupply && !Supply.Locked && !NeedsMagicUpgrade && TowersIntroduced && SlotUpgradeCost>0 && Coins>=SlotUpgradeCost;
        public bool CanUpgradeTower=>GemMode && InSupply && !Supply.Locked && !NeedsMagicUpgrade && TowersIntroduced && TowerUpgradeCost>0 && Coins>=TowerUpgradeCost;
        // A bought slot shows up in the tray of the level being planned right now.
        public bool BuySlotUpgrade()
        {
            if(!CanUpgradeSlot)return false;
            Coins-=SlotUpgradeCost;SlotLevel++;
            if(Phase==FirePhase.Preparing && PieceSet.Towers>0)AddTower();
            CampaignBoundary();return true;
        }
        public bool BuyTowerUpgrade()
        {
            if(!CanUpgradeTower)return false;
            Coins-=TowerUpgradeCost;TowerLevel++;version++;CampaignBoundary();return true;
        }
        void ResetPieceUpgrades(){SlotLevel=TowerLevel=0;}
        void ResetPieces(){Pieces=Array.Empty<Piece>();Spots=Array.Empty<Vector3>();spotTile=tileSpot=spotField=Array.Empty<int>();spotNeighbours=Array.Empty<int[]>();}

        // After the trees, grass, cabins and sheep of a new level are built (StartStage).
        void BuildPieces()
        {
            ResetPieces();
            var set=PieceSet;if(!set.Any)return;
            BuildSpots();if(Spots.Length==0)return;
            var list=new List<Piece>();
            int towers=set.Towers+SlotLevel;
            for(int i=0;i<towers;i++)list.Add(new Piece{Kind=FirePieceKind.Tower});
            Pieces=list.ToArray();
        }
        void AddTower()
        {
            var list=new List<Piece>(Pieces){new Piece{Kind=FirePieceKind.Tower}};Pieces=list.ToArray();
        }

        // ---- Spots ------------------------------------------------------------------------------------------------
        // What a tile must be for a tower (LoopSpec §5): no tree, no water, no cabin. Owner's playtest round 3 (2026-12-05):
        // a grass tile reads as an empty tile, so it takes a tower too; its grass still burns, and fire on the tower's own
        // tile burns the tower down like fire next to it (SpotBurning).
        public static bool SpotKind(HexTileKind kind)=>kind==HexTileKind.Clearing || kind==HexTileKind.Grass || kind==HexTileKind.Lawn || kind==HexTileKind.Rock;
        // Every tile a tower may stand on (its centre): field clearings, grass, lawn and rock, and every border lawn and rock
        // tile on the board (headset check 2026-12-06, owner: any empty tile takes a tower, "even if it has no effect"; until
        // then only the border tiles whose rain reached the field, and none within VaneKeepOut of the vane), but not the
        // front apron (tray, pump, pause token), not past the board's edge and not the weathervane's own tile; a border tile
        // holding rim decor is taken (BlockTiles). Each spot's field neighbours (indices
        // into Tiles) are what can burn it down; spotField is its own field tile (-1 on the border).
        void BuildSpots()
        {
            var board=Board;var probe=new Vector2Int[6];int vaneTile=board.TileAt(board.VaneAnchor.x,board.VaneAnchor.y);
            var tiles=new List<int>();var around=new List<int[]>();var near=new List<int>(6);
            for(int i=0;i<board.Tiles.Length;i++)
            {
                var t=board.Tiles[i];
                if(t.OffBoard || t.Apron || !SpotKind(t.Kind))continue;
                if(i==vaneTile)continue;
                EmberdeepHexBoard.Neighbours(t.Column,t.Row,probe);near.Clear();
                foreach(var n in probe){int j=board.Find(n.x,n.y);if(j>=0 && !board.Tiles[j].Border && board.Tiles[j].Field<Tiles.Length)near.Add(board.Tiles[j].Field);}
                tiles.Add(i);around.Add(near.ToArray());
            }
            // Front to back, then left to right, so a map always numbers its spots the same way.
            var order=new int[tiles.Count];for(int i=0;i<order.Length;i++)order[i]=i;
            int Line(int k)=>Mathf.RoundToInt(board.Tiles[tiles[k]].Position.z*2/EmberdeepBoardLayout.RowSpacing);
            Array.Sort(order,(a,b)=>{int c=Line(a).CompareTo(Line(b));return c!=0?c:board.Tiles[tiles[a]].Position.x.CompareTo(board.Tiles[tiles[b]].Position.x);});
            Spots=new Vector3[order.Length];spotTile=new int[order.Length];spotField=new int[order.Length];spotNeighbours=new int[order.Length][];
            tileSpot=new int[board.Tiles.Length];for(int i=0;i<tileSpot.Length;i++)tileSpot[i]=-1;
            for(int k=0;k<order.Length;k++)
            {
                var t=board.Tiles[tiles[order[k]]];
                Spots[k]=new Vector3(t.Position.x,t.Lift,t.Position.z);spotTile[k]=tiles[order[k]];spotNeighbours[k]=around[order[k]];
                spotField[k]=!t.Border && t.Field<Tiles.Length?t.Field:-1;
                tileSpot[spotTile[k]]=k;
            }
        }
        public bool ValidSpot(int spot)=>spot>=0 && spot<Spots.Length;
        // The board tile (index into Board.Tiles) a spot is the middle of, or -1.
        public int SpotTile(int spot)=>ValidSpot(spot)?spotTile[spot]:-1;
        // The field tiles next to a spot (indices into Tiles): up to six; fewer on the field's rim.
        public int[] SpotNeighbours(int spot)=>ValidSpot(spot)?spotNeighbours[spot]:Array.Empty<int>();
        // The spot's own field tile (index into Tiles), or -1 on the border.
        public int SpotField(int spot)=>ValidSpot(spot)?spotField[spot]:-1;
        // The view's rim decor stands on these board tiles (FireRescueGame.DressBoard): no tower there.
        public void BlockTiles(EmberdeepHexBoard board,IEnumerable<int> tiles)
        {
            blockedBoard=board;blockedTiles.Clear();if(tiles!=null)foreach(int t in tiles)blockedTiles.Add(t);version++;
        }
        public bool TileBlocked(int tile)=>blockedBoard==Board && blockedTiles.Contains(tile);
        // The spot nearest a board point (arena units), or -1 if it is farther than maxDistance from every spot. The
        // default is a little over a tile's corner radius (.664): a point anywhere on a spot's tile finds it.
        public int NearestSpot(Vector3 point,float maxDistance=.7f)
        {
            int best=-1;float bestD=maxDistance*maxDistance;
            for(int i=0;i<Spots.Length;i++){float d=Flat2(Spots[i],point);if(d<bestD){bestD=d;best=i;}}
            return best;
        }
        // The spot at exactly this point, or -1.
        public int SpotAt(Vector3 point)=>NearestSpot(point,.05f);
        // The spot on lattice tile (column, row) (a level's tower hint), or -1 when that tile is no spot.
        public int SpotAt(int column,int row)=>SpotOfTile(Board.Find(column,row));
        public int SpotAt(EmberdeepSpot spot)=>SpotAt(spot.Column,spot.Row);
        // The spot on a board tile (index into Board.Tiles), or -1.
        public int SpotOfTile(int tile)=>tile>=0 && tile<tileSpot.Length?tileSpot[tile]:-1;
        // The spot of the tile under a board point (arena units), or -1: the tile a carried tower is over.
        public int SpotUnder(Vector3 point)=>SpotOfTile(Board.TileAt(point.x,point.z));
        static float Flat2(Vector3 a,Vector3 b){float dx=a.x-b.x,dz=a.z-b.z;return dx*dx+dz*dz;}
        // The fuel cell on tile t (a tree or a grass patch), or -1.
        int TileFuel(int tile)
        {
            var t=Tiles[tile];
            return (t.Kind==HexTileKind.Tree || t.Kind==HexTileKind.Grass) && t.Cell>=0 && t.Cell<CellCount?t.Cell:-1;
        }
        // Fire on the spot's own tile: its grass (round 3: grass tiles are spots) or a burning sheep standing on it.
        public bool SpotBurning(int spot)
        {
            if(!ValidSpot(spot))return false;
            int own=spotField[spot]>=0?TileFuel(spotField[spot]):-1;if(own>=0 && Cell(own).State==TreeState.Burning)return true;
            var at=Spots[spot];float r2=EmberdeepPieceTuning.BurningSpotRadius*EmberdeepPieceTuning.BurningSpotRadius;
            foreach(var a in Animals)if(a.OnFire && a.State!=AnimalState.Lost && Flat2(a.Position,at)<r2)return true;
            return false;
        }
        // Another piece, an off-grid cabin, rim decor or a waiting or running sheep is on that spot.
        public bool SpotTaken(int spot,int exceptPiece=-1)
        {
            if(!ValidSpot(spot))return true;
            if(TileBlocked(spotTile[spot]))return true;
            for(int i=0;i<Pieces.Length;i++)if(i!=exceptPiece && Pieces[i].Spot==spot)return true;
            var at=Spots[spot];
            foreach(var prop in Props)if(prop.Kind==FirePropKind.Cabin && Flat2(prop.Position,at)<EmberdeepPieceTuning.CabinKeepOut*EmberdeepPieceTuning.CabinKeepOut)return true;
            foreach(var a in Animals)
                if((a.State==AnimalState.Waiting || a.State==AnimalState.Running) && a.HeldBy<0
                    && Flat2(a.Position,at)<EmberdeepPieceTuning.SheepKeepOut*EmberdeepPieceTuning.SheepKeepOut)return true;
            return false;
        }

        // ---- Placing (by hand only: the game never calls this from the ray) ---------------------------------------
        // Plan: every tower. Fight: the ones still in the tray (a placed tower stays put once the fire runs).
        public FirePlaceBlock CanPlace(int piece,int spot)
        {
            if(piece<0 || piece>=Pieces.Length)return FirePlaceBlock.Spent;
            if(Phase!=FirePhase.Preparing && Phase!=FirePhase.Fighting)return FirePlaceBlock.Phase;
            var p=Pieces[piece];
            if(p.Used || p.Raining || p.Placed && Phase==FirePhase.Fighting)return FirePlaceBlock.Spent;
            if(!ValidSpot(spot))return FirePlaceBlock.NoSpot;
            if(SpotBurning(spot))return FirePlaceBlock.Burning;
            if(SpotTaken(spot,piece))return FirePlaceBlock.Occupied;
            return FirePlaceBlock.None;
        }
        public bool PlacePiece(int piece,int spot)
        {
            if(CanPlace(piece,spot)!=FirePlaceBlock.None)return false;
            Pieces[piece].Spot=spot;version++;return true;
        }
        // Plan only: pick a placed tower back up (it goes back to the tray).
        public bool CanLift(int piece)=>Phase==FirePhase.Preparing && piece>=0 && piece<Pieces.Length && Pieces[piece].Placed && !Pieces[piece].Used;
        public bool LiftPiece(int piece)
        {
            if(!CanLift(piece))return false;
            Pieces[piece].Spot=-1;version++;return true;
        }

        // ---- Water tower -------------------------------------------------------------------------------------------
        public Vector3 RainPoint(Piece p)=>p.Placed?Spots[p.Spot]+Vector3.up*EmberdeepPieceTuning.RainHeight:Vector3.zero;
        // What a tower's rain reaches: fuel (a tree's or grass patch's position) within its radius of the rain point, measured
        // flat; a sheep within the radius plus its own.
        public static bool InRain(Vector3 rain,Vector3 fuel,float radius)=>Flat2(fuel,rain)<=radius*radius;
        static bool SheepInRain(Vector3 rain,Animal a,float radius){float r=radius+AnimalRadius;return Flat2(a.Position,rain)<=r*r;}
        // "Fire within its radius" = something burning that its rain would reach.
        bool FireWithin(Vector3 point,float radius)
        {
            for(int c=0;c<CellCount;c++){var fuel=Cell(c);if(fuel.State==TreeState.Burning && InRain(point,fuel.Position,radius))return true;}
            foreach(var a in Animals)
                if(a.OnFire && (a.State==AnimalState.Waiting || a.State==AnimalState.Running) && SheepInRain(point,a,radius))return true;
            return false;
        }
        // One step of a tower's shower: every fuel and sheep in its column gets the amount (as a splash on each).
        void RainOn(Vector3 point,float amount,float radius,float wetness)
        {
            for(int c=0;c<CellCount && Phase==FirePhase.Fighting;c++)
            {
                var fuel=Cell(c);if(fuel.State==TreeState.Cleared || !InRain(point,fuel.Position,radius))continue;
                ApplyWater(fuel.Position,amount,EmberdeepPieceTuning.PointRadius,wetness);
            }
            foreach(var a in Animals)
                if(Phase==FirePhase.Fighting && (a.State==AnimalState.Waiting || a.State==AnimalState.Running) && SheepInRain(point,a,radius))ApplyAnimalWater(a.Position+Vector3.up*AnimalHeight,amount,EmberdeepPieceTuning.PointRadius);
        }
        // Tower v2 (2026-12-04; tile centres 2026-12-05): burning tiles among the spot's neighbours, plus one for fire on its
        // own tile (its grass or a burning sheep, SpotBurning), at most TowerMaxBurners. They drain a tower there (TickTower, TowerBurnSeconds).
        public int BurnersAt(int spot)
        {
            if(!ValidSpot(spot))return 0;
            int n=0;
            foreach(int t in spotNeighbours[spot]){int c=TileFuel(t);if(c>=0 && Cell(c).State==TreeState.Burning)n++;}
            if(n<EmberdeepPieceTuning.TowerMaxBurners && SpotBurning(spot))n++;
            return Mathf.Min(n,EmberdeepPieceTuning.TowerMaxBurners);
        }
        // What a tower set here now would face (the ghost's yellow, the level bot's choice). Doomed: fire next to it or on
        // its tile (BurnersAt > 0). AtRisk: the fire's own forecast (ForecastCell, the same Choose() and clocks as play) puts
        // one of its next catches on the tower's tile or a neighbouring one. Headset check 2026-12-06 (owner: amber "on some
        // perfectly fine tile (it survives even)"): until then amber meant any unburnt neighbour within MaxReach of ANY
        // burning fuel, whatever the wind and the catch order, so most tiles near the fire read amber and few of them burned.
        public TowerRisk TowerRiskAt(int spot)
        {
            if(!ValidSpot(spot))return TowerRisk.Safe;
            if(BurnersAt(spot)>0)return TowerRisk.Doomed;
            int own=spotField[spot]>=0?TileFuel(spotField[spot]):-1;
            for(int slot=0;slot<EmberdeepBoardTuning.ForecastSlots;slot++)
            {
                int next=ForecastCell(slot);if(next<0)continue;
                if(next==own)return TowerRisk.AtRisk;
                foreach(int t in spotNeighbours[spot])if(TileFuel(t)==next)return TowerRisk.AtRisk;
            }
            return TowerRisk.Safe;
        }

        void TickTower(int index,Piece p,float dt)
        {
            if(!p.Placed || p.Destroyed)return;
            var point=RainPoint(p);
            // Fire next to it burns it down, wind-up and rain or not (LoopSpec §5).
            p.Burners=BurnersAt(p.Spot);
            if(p.Burners>0)
            {
                p.Health=Mathf.Max(0,p.Health-dt/EmberdeepPieceTuning.TowerBurnSeconds[p.Burners-1]);
                if(p.Health<=0){Collapse(index,p);return;}
            }
            if(!p.Used && FireWithin(point,TowerRadius))
            {p.Used=p.Winding=true;p.WindUpRemaining=EmberdeepPieceTuning.TowerWindUpSeconds;version++;TowerCreaked?.Invoke(index);}
            if(p.Winding)
            {
                p.WindUpRemaining-=dt;if(p.WindUpRemaining>0)return;
                // The wind-up ends inside this frame: the rest of the frame rains.
                dt=-p.WindUpRemaining;p.WindUpRemaining=0;p.Winding=false;
                p.Raining=true;p.RainRemaining=EmberdeepPieceTuning.TowerSeconds;version++;TowerRained?.Invoke(index);
            }
            if(!p.Raining)return;
            float d=Mathf.Min(dt,p.RainRemaining);p.RainRemaining=Mathf.Max(0,p.RainRemaining-d);p.RainedSeconds+=d;
            if(d>0)RainOn(point,d*EmberdeepPieceTuning.TowerRainPerSecond,TowerRadius,EmberdeepPieceTuning.TowerWetness);
            if(p.RainRemaining<=0)p.Raining=false;
        }
        // Burnt down: a charred stump. No rain left (a shower stops mid-rain), never lifted or used again this level; it
        // keeps its spot (SpotTaken).
        void Collapse(int index,Piece p)
        {
            p.Health=0;p.Destroyed=p.Used=true;p.Raining=p.Winding=false;p.RainRemaining=p.WindUpRemaining=0;
            version++;TowerFell?.Invoke(index);
        }

        // Once per fighting frame, after the board (FireRun.Tick).
        void TickPieces(float dt)
        {
            if(!BoardRules || Phase!=FirePhase.Fighting)return;
            for(int i=0;i<Pieces.Length && Phase==FirePhase.Fighting;i++)TickTower(i,Pieces[i],dt);
        }

        // Board-plane distance from a point to a segment (x, z), for whoever needs it (a test's line of sight).
        public static float PointSegment(float px,float pz,float ax,float az,float bx,float bz)
        {
            float dx=bx-ax,dz=bz-az,len=dx*dx+dz*dz;
            float t=len>1e-8f?Mathf.Clamp01(((px-ax)*dx+(pz-az)*dz)/len):0;
            float x=ax+dx*t-px,z=az+dz*t-pz;return Mathf.Sqrt(x*x+z*z);
        }
    }
}
