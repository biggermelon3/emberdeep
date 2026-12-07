using System;
using UnityEngine;

namespace FireRescue
{
    public enum FirePhase { Ready, Fighting, Cleared, Lost, Won, Preparing }
    public enum TreeState { Safe, Burning, Saved, Burnt, Cleared } // Cleared: dug by the excavator (cut 2026-12-05: nothing sets it now), never charred
    public enum FirePropKind { Reservoir, Cabin }

    // All economy and fire simulation live here so desktop and hands share the same rules.
    public sealed partial class FireRun
    {
        public sealed class Tree
        {
            public Vector3 Position;
            public TreeState State;
            public float Heat, Wetness, Fuel = 100;
            public FireFuel Kind; // Grass patches reuse this record (FireRun.Board.cs)
            // Item 4 (2026-12-06): its height over the 2026-12-05 typical tree, from its look (FireRun.TreeLooks.cs,
            // EmberdeepTreeLook; 1 for a tree laid out by hand). Its splash column (ColumnPoint) and its flames follow it;
            // the fire rules never read it.
            public float Height = 1;
        }
        public sealed class Prop
        {
            public FirePropKind Kind;
            public Vector3 Position;
            // A cabin's facing, degrees about up (EmberdeepLevel.CabinYaws; 0: the kit's own). Looks only: the sim reads Position.
            public float Yaw;
            public float Charge01, ActiveRemaining, Health01 = 1, Wetness;
            public bool Used;
        }
        public const float ReservoirCapacity = 70;
        public const float ReservoirDuration = 4;
        public const float ReservoirRadius = 2.4f;
        public const int CabinReward = 50;
        public const float RecoveryDelaySeconds=3,RecoveryUnitsPerSecond=.25f;
        static readonly float[] ParTimes = { 25, 50, 70, 90, 110 };
        static readonly string[] Objectives = {
            "Put out three fires. Dock at the free water station to refill.",
            "Fill the blue tower to rain on the whole grove.",
            "Save the woodland cabin. Its roof shows its health.",
            "Split your attention: two towers and a threatened cabin.",
            "Save both cabins. Chain water towers across the forest."
        };
        static readonly string[] Hints = {
            "Keep the landing dot on the fire until it turns green.",
            "Spray the blue tank: a full tank rains for four seconds.",
            "Clear nearby flames or cool the cabin directly. Save it for $50.",
            "Fill a tower, then fight another pocket while it rains.",
            "Use cannon splashes on clusters and towers on separate fronts."
        };
        public Prop[] Props { get; private set; } = Array.Empty<Prop>();
        public string Objective => IsPalmLesson?"PALM RESCUE: cool the grove and protect the sheep.":CompactBoard?"Put out the fires in the grove and on the sheep.":$"RESCUE {Animals.Length} SHEEP - clear their escape paths. Spray to protect.";
        public string Hint => IsPalmLesson?"Open left palm: aim. Touch its back with any right fingertip: water.":GoddessTutorial && Stage==3 && !SpellMode?"Right hand: gold handle. Left hand: nozzle. Squeeze to spray.":Hints[Mathf.Min(IncidentIndex,Hints.Length-1)];
        public int Combo { get; private set; }
        public int BestCombo { get; private set; }
        public int Score { get; private set; }
        public int Stars { get; private set; }
        public int StageBonus { get; private set; }
        public float Elapsed { get; private set; }
        public float ParTime => Level!=null?Level.Par:ParTimes[IncidentIndex];
        // LEVELDATA (2026-12-05): the level's own star rules and rewards. Star 2: at most Star2MaxBurnt trees burnt (0 on the
        // code levels and the legacy flow). Star 3: within par, every cabin standing, and (MinSheep > 0) that many sheep alive.
        public int Star2MaxBurnt=>Level!=null?Mathf.Max(0,Level.Star2MaxBurnt):0;
        bool SheepAliveFor3=>Level==null || Level.MinSheep<=0 || Animals.Length-AnimalsLost>=Level.MinSheep;
        // Coins for a clear: the level's ClearCoins, else 25 per incident by campaign position (the code levels' curve).
        public int ClearReward=>Level!=null && Level.ClearCoins>=0?Level.ClearCoins:25*(IncidentIndex+1);
        // Stars per stage (level select), by campaign position. One slot per level of the campaign (10 since 2026-12-03),
        // at least the legacy 5; grows if the campaign does (the gym's order in Play mode). Saved by level id (EmberdeepSave).
        public int[] IncidentStars
        {
            get
            {
                int n=Math.Max(GoddessTutorial?EmberdeepLevels.Count:0,Names.Length);
                if(incidentStars.Length<n)Array.Resize(ref incidentStars,n);
                return incidentStars;
            }
        }
        int[] incidentStars=Array.Empty<int>();
        public int CabinsSaved { get { int count=0; foreach(var prop in Props) if(prop.Kind==FirePropKind.Cabin && prop.Health01>0) count++; return count; } }
        public int CabinsTotal { get { int count=0; foreach(var prop in Props) if(prop.Kind==FirePropKind.Cabin) count++; return count; } }
        float comboRemaining;
        public event Action<int> PropActivated;
        public event Action<int> CabinLost;
        public static readonly string[] Names = { "FIRST RESPONSE", "PARK PATROL", "THE GROVE", "FOREST FRONT", "FOREST INFERNO" };
        static readonly int[] Counts = { 3, 9, 18, 30, 42 };
        static readonly int[] Starts = { 3, 5, 8, 12, 18 };
        // The Emberdeep board is the compact one (EmberdeepBoardLayout); authored board z goes through BoardZ.
        public bool CompactBoard => GoddessTutorial;
        public float BoardZ(float authored) => CompactBoard ? EmberdeepBoardLayout.Z(authored) : authored;
        // Emberdeep flow: the hand-authored level being played (EmberdeepLevels, LoopSpec §8); null in the legacy tool
        // flow, which keeps the generated field (Counts/Starts above).
        public EmberdeepLevel Level { get; private set; }
        // Dev/test/gym: play this level for every stage instead of the campaign's (like WindOverride, per run).
        public EmberdeepLevel LevelOverride { get; set; }
        // The level at the current stage: the one being played, or the campaign's before StartStage builds it (a fresh or
        // restarted run, a stage just selected). Null in the legacy tool flow.
        public EmberdeepLevel StageLevel=>!GoddessTutorial?null:Level!=null && levelStage==Stage?Level:LevelOverride??EmberdeepLevels.For(Stage);
        int levelStage=-1;
        public int FieldColumns { get; private set; }
        public int FieldRows { get; private set; }
        // The field's grid: column x and tile z (arena units). On a level the tiles are hexagons with straight columns,
        // every odd column half a row farther back (EmberdeepBoardLayout.HexZ); the legacy field is square (one z per
        // row). An authored level can leave cells without a tree (clearings, grass, cabins, no tile), so Trees holds
        // only real trees; FieldTree maps a grid cell to its tree index, or -1.
        float[] fieldX=Array.Empty<float>(),fieldZ=Array.Empty<float>();
        int[] fieldTree=Array.Empty<int>();
        public float FieldX(int column)=>column>=0 && column<fieldX.Length?fieldX[column]:0;
        public float FieldZ(int column,int row)=>Level!=null?EmberdeepLevel.TileZ(column,row):row>=0 && row<fieldZ.Length?fieldZ[row]:0;
        public int FieldTree(int column,int row)=>column>=0 && column<FieldColumns && row>=0 && row<FieldRows && column+row*FieldColumns<fieldTree.Length?fieldTree[column+row*FieldColumns]:-1;
        // Every hex tile of the level (none in the legacy flow): what stands on it and where. Cell: the tree's index in
        // Trees, a grass tile's cell (Trees.Length + its Grass index), a cabin's index in Props, -1 for a clearing.
        public readonly struct Tile
        {
            public readonly int Column, Row, Cell;public readonly HexTileKind Kind;public readonly Vector3 Position;
            public Tile(int column,int row,HexTileKind kind,int cell,Vector3 position){Column=column;Row=row;Kind=kind;Cell=cell;Position=position;}
        }
        public Tile[] Tiles { get; private set; }=Array.Empty<Tile>();
        // The whole board as hex tiles (item 4, 2026-12-03): the field's tiles above (board tile i = Tiles[i]) plus the
        // border tiles out to the plinth's edge. Empty off a level.
        public EmberdeepHexBoard Board { get; private set; }=new EmberdeepHexBoard();
        // Sheep lanes: x of the gaps between neighbouring columns of the front row (one column: either side of it).
        public float[] FieldLanes()
        {
            if(Level!=null && FieldColumns>=2)
            {
                var gaps=new float[FieldColumns-1];
                for(int c=0;c+1<FieldColumns;c++)gaps[c]=(fieldX[c]+fieldX[c+1])*.5f;
                return gaps;
            }
            int columns=Mathf.Min(FieldColumns,Trees.Length);
            if(columns<2)return new[]{-EmberdeepBoardLayout.LegacyColumnSpacing*.5f,EmberdeepBoardLayout.LegacyColumnSpacing*.5f};
            var lanes=new float[columns-1];
            for(int c=0;c+1<columns;c++)lanes[c]=(Trees[c].Position.x+Trees[c+1].Position.x)*.5f;
            return lanes;
        }
        static readonly int[] Prices = { 75, 200, 400, 700 };
        public Tree[] Trees { get; private set; } = Array.Empty<Tree>();
        public FirePhase Phase { get; private set; } = FirePhase.Ready;
        public int Stage { get; private set; }
        public int Coins { get; private set; }
        public WaterStationTier StationTier { get; private set; }=WaterStationTier.LeverWell;
        public int StationUpgradeCost=>StationTier==WaterStationTier.LeverWell?100:StationTier==WaterStationTier.RotaryHydrant?200:0;
        // The mandatory first magic upgrade comes before any other spending.
        public bool CanUpgradeStation=>!GemMode && StationOpen && !NeedsMagicUpgrade && InSupply && !Supply.Locked && StationUpgradeCost>0 && Coins>=StationUpgradeCost;
        public bool BuyStationUpgrade()
        {
            if(!CanUpgradeStation)return false;
            Coins-=StationUpgradeCost;StationTier=(WaterStationTier)((int)StationTier+1);ResetRecovery();return true;
        }
        readonly bool[] owned={true,false,false,false};
        readonly int[] upgrades=new int[4];
        readonly float[] tanks={60,0,0,0};
        public EmberdeepWaterSupply Supply { get; }
        public float SuppliedWater { get; private set; }
        public float ConsumedWater { get; private set; }
        double recoveredWater,recoveryElapsed,recoveryRemainder;
        public float RecoveredWater=>(float)recoveredWater;
        public bool RecoveryWaiting { get; private set; }
        public bool RecoveryActive { get; private set; }
        public float RecoveryDelayRemaining=>(float)Math.Max(0,RecoveryDelaySeconds-recoveryElapsed);
        public int AssistedRefills { get; internal set; }
        bool triggerNeedsOpen;
        EntryCheckpoint entryCheckpoint;
        sealed class EntryCheckpoint
        {
            public float[] Tanks;
            public bool[] Owned;
            public int[] Upgrades;
            public WaterStationTier StationTier;
            public FireEquipmentId Equipped;
            public float Supplied, Consumed;
            public double Recovered;
            public int Coins, Score, Rescued, BestCombo, Assisted, MagicLevel;
            public float MagicConsumed;
        }
        public FireRun(bool goddessTutorial=false){GoddessTutorial=goddessTutorial;Supply=new EmberdeepWaterSupply(this);MagicWater=MagicCapacity;}
        public float WaterFor(FireEquipmentId id)=>Owns(id)?tanks[(int)id]:0;
        public float CapacityFor(FireEquipmentId id)=>FireEquipment.Get(id).Capacity+upgrades[(int)id]*25;
        public FireEquipmentId Equipped { get; private set; }
        public FireEquipment Equipment => FireEquipment.Get(Equipped);
        public int Upgrade => upgrades[(int)Equipped];
        public int ClearedIncidents => Stage+(Phase==FirePhase.Cleared || Phase==FirePhase.Won?1:0);
        public bool InSupply => Phase==FirePhase.Ready || Phase==FirePhase.Cleared || Phase==FirePhase.Preparing;
        public float Charge01 { get; private set; }
        float cooldown;
        bool wasTrigger;
        float triggerChargeSeconds;
        bool chargeReady;
        public bool Owns(FireEquipmentId id) => (int)id>=0 && (int)id<owned.Length && owned[(int)id];
        public bool CanBuy(FireEquipmentId id) => (int)id>=0 && (int)id<owned.Length && !SpellCut(id) && !Supply.Locked && InSupply && !Owns(id) && EquipmentIncidents>=FireEquipment.Get(id).Unlock && Coins>=FireEquipment.Get(id).Price;
        public bool BuyEquipment(FireEquipmentId id)
        {if(!CanBuy(id))return false;Coins-=FireEquipment.Get(id).Price;owned[(int)id]=true;if(SpellMode)tanks[(int)id]=CapacityFor(id);ResetRecovery();return true;}
        public bool Equip(FireEquipmentId id)
        {if(!Owns(id) || Supply.Locked)return false;CancelTrigger();Equipped=id;ResetRecovery();return true;}
        public void CancelTrigger(){Charge01=0;wasTrigger=false;SprayAmount=0;triggerChargeSeconds=0;chargeReady=false;}
        public bool PrimeCannon(float charge)
        {
            if(PositiveFinite(charge))ResetRecovery();
            if(Supply.Locked || triggerNeedsOpen || Phase!=FirePhase.Fighting || Equipment.Delivery!=FireDelivery.Charge || cooldown>0 || Water<8 || !PositiveFinite(charge))return false;
            Charge01=Mathf.Max(Charge01,Mathf.Min(AffordableCharge01,Mathf.Clamp01(charge)));chargeReady|=charge>.1f;wasTrigger=true;return true;
        }
        public float Speed => Equipment.Speed+Upgrade*.2f;
        public float ShotRadius { get; private set; }
        public float ShotWetness { get; private set; }
        public float ShotSpread => Equipment.Delivery==FireDelivery.Fan?14:Equipment.Delivery==FireDelivery.Foam?4:0;
        public int Rescued { get; private set; }
        public float Water { get=>tanks[(int)Equipped]; private set {ConsumedWater+=Mathf.Max(0,tanks[(int)Equipped]-value);tanks[(int)Equipped]=value;} }
        public float AffordableCharge01=>Mathf.Clamp01((Water-8)/20);
        // Manual supply and slow recovery are the only grant transactions.
        // Direct hits and visual effects cannot fill a tank.
        internal float TransferWater(EmberdeepWaterSupply authority,float requested)
        {
            if(!ReferenceEquals(authority,Supply) || !Supply.Locked || Supply.Tool!=Equipped || !PositiveFinite(requested) || Phase==FirePhase.Lost)return 0;
            float actual=Mathf.Min(requested,Mathf.Max(0,Capacity-Water));
            ResetRecovery();
            tanks[(int)Equipped]+=actual;SuppliedWater+=actual;
            if(actual>0)Learn(Supply.Kind==WaterSourceKind.Creek?EmberdeepInteractionDemo.Action.Pump:
                StationTier==WaterStationTier.LeverWell?EmberdeepInteractionDemo.Action.Lever:StationTier==WaterStationTier.RotaryHydrant?EmberdeepInteractionDemo.Action.Valve:EmberdeepInteractionDemo.Action.Button);
            return actual;
        }
        internal void CancelSupplyInput(){CancelTrigger();triggerNeedsOpen=true;ResetRecovery();}
        public void ResetRecovery()
        {recoveryElapsed=recoveryRemainder=0;RecoveryWaiting=RecoveryActive=false;}
        // GD-WATER-10/11: the caller supplies live fireground eligibility and
        // raw held input, including a dry trigger. Call once after Tick; no clock
        // or coroutine may accumulate missed/background intervals for this API.
        public float TickRecovery(float dt,bool eligible,bool triggerActive)
        {
            if(!PositiveFinite(dt) || !eligible || triggerActive || !Owns(Equipped)
                || (Phase!=FirePhase.Fighting && Phase!=FirePhase.Cleared)
                || Supply.Locked || wasTrigger || Charge01>0 || SprayAmount>0)
            {ResetRecovery();return 0;}
            if(Water>=Capacity){ResetRecovery();return 0;}
            double accepted=Math.Min(dt,.1f),remaining=Math.Max(0,RecoveryDelaySeconds-recoveryElapsed);
            double delayed=Math.Min(accepted,remaining);
            recoveryElapsed=Math.Min(RecoveryDelaySeconds,recoveryElapsed+delayed);
            // Exact nominal boundaries (30 x .1, 180 x 1/60) must not leak a
            // float-rounding-sized grant before the three-second wait is over.
            double active=accepted-delayed;
            if(remaining>0 && active<.000001)active=0;
            if(RecoveryDelaySeconds-recoveryElapsed<.000001)recoveryElapsed=RecoveryDelaySeconds;
            RecoveryWaiting=recoveryElapsed<RecoveryDelaySeconds;RecoveryActive=!RecoveryWaiting;
            if(active<=0)return 0;
            double exact=Math.Min(Capacity,(double)Water+recoveryRemainder+active*RecoveryUnitsPerSecond);
            float after=(float)exact,actual=after-Water;
            recoveryRemainder=exact-after; // Carry sub-float rounding across frames.
            tanks[(int)Equipped]=after;recoveredWater+=actual;
            if(after>=Capacity){RecoveryWaiting=RecoveryActive=false;recoveryRemainder=0;}
            return actual;
        }
        public float Capacity => Equipment.Capacity + Upgrade * 25;
        public float Range => Equipment.Range + Upgrade * 2.5f;
        public float Power => Equipment.Power + Upgrade * 27;
        public float Width => Equipment.Width + Upgrade * .16f;
        public int UpgradeFor(FireEquipmentId id)=>upgrades[(int)id];
        public int UpgradeCostFor(FireEquipmentId id)=>upgrades[(int)id]<Prices.Length?Prices[upgrades[(int)id]]:0;
        public int UpgradeCost => Upgrade < Prices.Length ? Prices[Upgrade] : 0;
        public int BurnLimit => Level!=null?Mathf.Max(1,Level.BurnLimit):Mathf.Max(1, Mathf.CeilToInt(Trees.Length * .3f));
        public int Burnt { get { int n=0; foreach(var t in Trees) if(t.State==TreeState.Burnt)n++; return n; } }
        public int Burning { get { int n=0; foreach(var t in Trees) if(t.State==TreeState.Burning)n++; return n; } }
        public bool CanUpgrade => !IsPalmLesson && !Supply.Locked && InSupply && Upgrade < Prices.Length && Coins >= UpgradeCost;
        float spreadTime;
        public event Action<int> Extinguished;

        public bool StartStage(bool prepare=false)
        {
            if(NeedsMagicUpgrade || (Phase!=FirePhase.Ready && Phase!=FirePhase.Cleared)) return false;
            if(Phase==FirePhase.Cleared)EvacuateSafeAnimals();
            Supply.Interrupt("Sector changed");
            ResetRecovery();
            if(Phase==FirePhase.Cleared) Stage++;
            entryCheckpoint=new EntryCheckpoint{Tanks=(float[])tanks.Clone(),Owned=(bool[])owned.Clone(),Upgrades=(int[])upgrades.Clone(),StationTier=StationTier,Equipped=Equipped,Supplied=SuppliedWater,Consumed=ConsumedWater,Recovered=recoveredWater,
                Coins=Coins,Score=Score,Rescued=Rescued,BestCombo=BestCombo,Assisted=AssistedRefills,MagicLevel=MagicLevel,MagicConsumed=MagicConsumed};
            FillGemForStage();BeginSpellStage();
            int incident=IncidentIndex;
            int columns;
            // Emberdeep: the hand-authored level (EmberdeepLevels). Legacy tool flow: the generated field below.
            Level=CompactBoard?LevelOverride??EmberdeepLevels.For(Stage):null;levelStage=Stage;
            if(Level!=null)columns=BuildLevelField(Level);
            else
            {
                int count=Counts[incident];columns=incident<2?3:incident==4?7:6;
                FieldColumns=columns;FieldRows=count/columns;
                fieldX=new float[columns];fieldZ=new float[FieldRows];fieldTree=new int[count];
                Trees=new Tree[count];
                for(int i=0;i<count;i++)
                {
                    float x=(i%columns-(columns-1)*.5f)*EmberdeepBoardLayout.LegacyColumnSpacing;
                    float z=EmberdeepBoardLayout.FrontRowZ+(i/columns)*EmberdeepBoardLayout.RowSpacing;
                    // Later incidents have two groves separated by an access lane.
                    if(incident>=2 && columns%2==0)x+=Mathf.Sign(x)*EmberdeepBoardLayout.AccessLane;
                    if(incident==4)z+=Mathf.Sin((i%columns)*1.2f)*.16f;
                    Trees[i]=new Tree { Position=new Vector3(x,.7f,z), State=TreeState.Safe };
                    fieldX[i%columns]=x;fieldZ[i/columns]=EmberdeepBoardLayout.FrontRowZ+(i/columns)*EmberdeepBoardLayout.RowSpacing;fieldTree[i]=i;
                }
                // Distribute the initial fires throughout the forest, deterministically.
                int starts=Starts[incident];
                for(int i=0;i<starts;i++) { var tree=Trees[i*count/starts]; tree.State=TreeState.Burning; tree.Heat=100; }
            }
            BuildGrass(columns);
            BuildProps();
            BuildTiles();
            ApplyTreeLooks(); // each tree's look and height, on its tile's lift (FireRun.TreeLooks.cs, item 4 2026-12-06)
            BuildAnimals();
            BuildPieces(); // tray pieces and the board's squares (FireRun.Pieces.cs)
            Combo=Stars=StageBonus=0;Elapsed=comboRemaining=0;
            CountdownRemaining=-1;Phase=prepare?FirePhase.Preparing:FirePhase.Fighting; spreadTime=0;CancelTrigger();cooldown=0;
            Restored=false;CampaignBoundary(); // a level laid out: the campaign is saved "at" it (FireRun.Campaign.cs)
            return true;
        }
        // Production replay retains earnings and upgrades. Historical equipment
        // fixtures keep checkpoint rollback for their isolated accounting tests.
        public bool RetryStage(bool prepare=false)
        {
            if(GoddessTutorial)
            {
                if(Trees.Length==0)return false;
                EvacuateSafeAnimals();Supply.Interrupt("Replay incident");
                for(int i=0;i<tanks.Length;i++)if(owned[i])tanks[i]=CapacityFor((FireEquipmentId)i);
                Phase=FirePhase.Ready;return StartStage(prepare);
            }
            if(entryCheckpoint==null || (Phase!=FirePhase.Fighting && Phase!=FirePhase.Lost))return false;
            Supply.Interrupt("Retry checkpoint");
            Array.Copy(entryCheckpoint.Tanks,tanks,tanks.Length);
            Array.Copy(entryCheckpoint.Owned,owned,owned.Length);
            Array.Copy(entryCheckpoint.Upgrades,upgrades,upgrades.Length);
            StationTier=entryCheckpoint.StationTier;MagicLevel=entryCheckpoint.MagicLevel;MagicConsumed=entryCheckpoint.MagicConsumed;
            Equipped=entryCheckpoint.Equipped;
            SuppliedWater=entryCheckpoint.Supplied;ConsumedWater=entryCheckpoint.Consumed;
            recoveredWater=entryCheckpoint.Recovered;
            Coins=entryCheckpoint.Coins;Score=entryCheckpoint.Score;Rescued=entryCheckpoint.Rescued;
            BestCombo=entryCheckpoint.BestCombo;AssistedRefills=entryCheckpoint.Assisted;
            Phase=FirePhase.Ready;
            return StartStage(prepare);
        }
        // The authored field: one tree per tree tile, front line first (EmberdeepLevel.Trees), fires as the map says.
        // Grass, cabins, sheep, the tiles and the piece corners follow from the same level (BuildGrass, BuildProps,
        // BuildTiles, BuildAnimals, BuildPieces).
        int BuildLevelField(EmberdeepLevel level)
        {
            int columns=level.Columns,rows=level.Rows;
            FieldColumns=columns;FieldRows=rows;
            fieldX=new float[columns];fieldZ=Array.Empty<float>();fieldTree=new int[columns*rows];
            for(int c=0;c<columns;c++)fieldX[c]=level.ColumnX(c);
            for(int i=0;i<fieldTree.Length;i++)fieldTree[i]=-1;
            var cells=level.Trees;Trees=new Tree[cells.Length];
            for(int i=0;i<cells.Length;i++)
            {
                var cell=cells[i];
                // A tree may stand outside the lattice (EmberdeepLevel.ParseExplicit): its x from its own column, and FieldTree
                // (the lattice's grid) only knows the ones inside.
                Trees[i]=new Tree{Position=new Vector3(level.ColumnX(cell.Column),.7f,EmberdeepLevel.TileZ(cell.Column,cell.Row)),State=cell.Burning?TreeState.Burning:TreeState.Safe,Heat=cell.Burning?level.StartHeat:0};
                if(cell.Column>=0 && cell.Column<columns && cell.Row>=0 && cell.Row<rows)fieldTree[cell.Column+cell.Row*columns]=i;
            }
            return columns;
        }
        // After the trees, grass and cabins: the level's tiles with what stands on each (FireRun.Tiles).
        void BuildTiles()
        {
            if(Level==null){Tiles=Array.Empty<Tile>();Board=new EmberdeepHexBoard();return;}
            var cells=Level.Tiles;Tiles=new Tile[cells.Length];Board=EmberdeepHexBoard.For(Level);
            for(int i=0;i<cells.Length;i++)
            {
                var t=cells[i];
                int cell=t.Kind==HexTileKind.Tree?t.Index:t.Kind==HexTileKind.Grass?Trees.Length+t.Index:t.Kind==HexTileKind.Cabin?t.Index:-1;
                Tiles[i]=new Tile(t.Column,t.Row,t.Kind,cell,new Vector3(t.At.x,0,t.At.y));
            }
            // Heights (owner 2026-12-05): whatever stands on a tile stands on its lift (EmberdeepHexBoard). Trees, grass and
            // cabins were laid out on flat ground (y .7, GrassHeight, .7) just before this.
            foreach(var tree in Trees)tree.Position.y+=Board.LiftAt(tree.Position.x,tree.Position.z);
            foreach(var patch in Grass)patch.Position.y+=Board.LiftAt(patch.Position.x,patch.Position.z);
            foreach(var prop in Props)prop.Position.y+=Board.LiftAt(prop.Position.x,prop.Position.z);
        }
        // Ground height (arena y) at a board point: the lift of the tile there (0 off the board and off a level).
        public float GroundAt(float x,float z)=>Board.LiftAt(x,z);
        void BuildProps()
        {
            int incident=IncidentIndex;
            // §5: towers come from the tray now (FireRun.Pieces.cs); the board flow pre-places only the level's cabins.
            if(Level!=null){var at=Level.Cabins;var yaw=Level.CabinYaws;Props=new Prop[at.Length];for(int i=0;i<at.Length;i++){Props[i]=Cabin(at[i].x,at[i].y);Props[i].Yaw=yaw[i];}return;}
            if(incident==0){Props=Array.Empty<Prop>();return;}
            // Legacy tool flow: spray-to-fill reservoirs and cabins on the generated field.
            if(incident==1){Props=new[]{Reservoir(-.59f,3.575f)};return;}
            if(incident==2){Props=new[]{Reservoir(-2.6f,3.575f),Cabin(4.25f,4.15f)};return;}
            if(incident==3){Props=new[]{Reservoir(-2.6f,3.575f),Reservoir(2.6f,5.875f),Cabin(4.25f,5.3f)};return;}
            Props=new[]{Reservoir(-2.95f,3.65f),Reservoir(2.95f,5.915f),Reservoir(.59f,8.1f),Cabin(-4.7f,5.3f),Cabin(4.7f,7.6f)};
        }
        // Elevated tanks are visible and hittable above the front tree collision targets.
        static Prop Reservoir(float x,float z)=>new Prop{Kind=FirePropKind.Reservoir,Position=new Vector3(x,1.45f,z)};
        static Prop Cabin(float x,float z)=>new Prop{Kind=FirePropKind.Cabin,Position=new Vector3(x,.7f,z)};
        public bool BuyUpgrade()
        {
            if(!CanUpgrade)return false;
            Coins-=UpgradeCost; upgrades[(int)Equipped]++;ResetRecovery();return true;
        }
        public void Restart()
        {
            Supply.Interrupt("New expedition");entryCheckpoint=null;SuppliedWater=ConsumedWater=0;recoveredWater=0;ResetRecovery();AssistedRefills=0;triggerNeedsOpen=false;
            MagicLevel=0;MagicWater=MagicCapacity;MagicConsumed=MagicPumped=0;PalmTutorialComplete=false;Array.Clear(LearnedActions,0,LearnedActions.Length);
            Stage=Coins=Rescued=0;Restored=false;Equipped=FireEquipmentId.Extinguisher;StationTier=WaterStationTier.LeverWell;
            for(int i=0;i<4;i++){owned[i]=i==0;upgrades[i]=0;tanks[i]=i==0?60:0;}
            Trees=Array.Empty<Tree>();Grass=Array.Empty<Tree>();Tiles=Array.Empty<Tile>();Board=new EmberdeepHexBoard();Phase=FirePhase.Ready;spreadTime=grassSpreadTime=cooldown=0;version++;CancelTrigger();
            Props=Array.Empty<Prop>();ResetPieces();ResetPieceUpgrades();ResetWaterUpgrades();Combo=BestCombo=Score=Stars=StageBonus=0;Elapsed=comboRemaining=0;Array.Clear(IncidentStars,0,IncidentStars.Length);
            Animals=Array.Empty<Animal>();
            if(playtestAllSpells)GrantAllSpells();
        }
        public float SprayAmount { get; private set; }
        public bool Tick(float dt, bool spraying, bool manualCharge=false)
        {
            SprayAmount=0;
            if(spraying || manualCharge || Supply.Locked)ResetRecovery();
            if(float.IsNaN(dt) || float.IsInfinity(dt) || dt<=0)return false;
            dt=Mathf.Min(dt,.1f); // No catch-up burst after a pause or lost focus.
            if(Phase!=FirePhase.Fighting){if(Phase==FirePhase.Cleared || Phase==FirePhase.Won)TickAnimals(dt);return false;}
            if(Supply.Locked && Supply.Assisted){CancelTrigger();return false;}
            if(Supply.Locked){CancelTrigger();spraying=false;}
            else if(triggerNeedsOpen){if(!spraying)triggerNeedsOpen=false;CancelTrigger();spraying=false;}
            Elapsed+=dt;comboRemaining=Mathf.Max(0,comboRemaining-dt);if(comboRemaining<=0)Combo=0;
            cooldown=Mathf.Max(0,cooldown-dt);
            ShotRadius=.6f+Width;ShotWetness=Equipment.Delivery==FireDelivery.Foam?3:1;
            if(Equipment.Delivery==FireDelivery.Charge)
            {
                if(spraying && !manualCharge && Water>=8 && cooldown<=0)
                {
                    triggerChargeSeconds+=dt;chargeReady|=triggerChargeSeconds>=.12f;
                    Charge01=Mathf.Min(AffordableCharge01,Charge01+dt/1.2f);
                }
                if(!spraying && wasTrigger && chargeReady && cooldown<=0)
                {
                    float cost=8+20*Charge01;
                    if(Water+.00001f>=cost){Water-=Mathf.Min(Water,cost);SprayAmount=Power*(.6f+Charge01);ShotRadius=1.2f+2*Charge01+Upgrade*.2f;cooldown=.6f;}
                    Charge01=0;
                }
                if(!spraying){Charge01=0;triggerChargeSeconds=0;chargeReady=false;}
            }
            else if(Equipment.Delivery==FireDelivery.Pulse)
            {
                if(spraying && cooldown<=0 && Water>=3){Water-=3;SprayAmount=Power*.22f;cooldown=.22f;}
            }
            else if(spraying && Water>0)
            {
                float used=Mathf.Min(Water,Equipment.Flow*dt);Water-=used;SprayAmount=Power*used/Equipment.Flow;
            }
            wasTrigger=spraying;
            if(BoardRules)TickBoard(dt); // grass, wind, lasting wetness: FireRun.Board.cs
            else
            {
                foreach(var tree in Trees)
                {
                    tree.Wetness=Mathf.Max(0,tree.Wetness-dt*.7f);
                    if(tree.State!=TreeState.Burning)continue;
                    if(!(IsPalmLesson && Stage==0))tree.Fuel-=dt*(.8f+IncidentIndex*.15f);
                    if(tree.Fuel<=0)tree.State=TreeState.Burnt;
                }
                spreadTime+=dt;
                if(!(IsPalmLesson && Stage==0) && spreadTime>=10-IncidentIndex) { spreadTime=0; Spread(); }
            }
            TickProps(dt);
            TickPieces(dt); // water towers (FireRun.Pieces.cs)
            TickAnimals(dt);
            CheckOutcome();
            return Phase==FirePhase.Fighting && SprayAmount>0;
        }
        void CheckOutcome()
        {
            if(Phase!=FirePhase.Fighting)return;
            if(Burnt>=BurnLimit){Phase=FirePhase.Lost;CancelTrigger();}
            else if(Burning==0 && AnimalsOnFire==0)
            {
                StageBonus=CabinsSaved*CabinReward;
                Coins+=ClearReward+StageBonus;
                Stars=1+(Burnt<=Star2MaxBurnt?1:0)+(CabinsSaved==CabinsTotal && Elapsed<=ParTime && SheepAliveFor3?1:0);
                IncidentStars[Stage]=Stars;
                Score+=Stars*250+CabinsSaved*200;
                Phase=Stage==StageCount-1?FirePhase.Won:FirePhase.Cleared;
                CancelTrigger();
                // Owner 2026-11-28: a saved forest fills the gem at once. Passive refill after the clear read as a
                // mystery rising tone; FireRescueGame.RenderGem shows the jump without the fill sound.
                if(GemMode)FillGem();
                PaySafeAnimals(); // the sheep count and coins are final at the clear (FireRun.SheepSafe)
                RecordSheepSaved(); // the camp finale's flock (FireRun.Finale.cs)
            }
            if(Phase!=FirePhase.Fighting){ResetRecovery();foreach(var prop in Props)prop.ActiveRemaining=0;version++;}
            if(Phase==FirePhase.Cleared || Phase==FirePhase.Won)SmotherGrass();
            if(Phase!=FirePhase.Fighting)CampaignBoundary(); // results: saved (FireRun.Campaign.cs)
        }
        // The one splash-reach rule: ApplyWater, the palm water preview (FireRescueGame.SolvePalmShot) and the level bot use it.
        public static bool WaterReaches(Tree tree,Vector3 point,float radius)=>tree!=null && Vector3.Distance(tree.Position,point)<=radius;
        // Goddess water (playtest 2026-11-22, "the root doesn't count"): against the .7-up point a ground splash only reached
        // ~.43 from the trunk (MagicRadius .82). column: the distance is to the tree's column instead, from the ground
        // (Position - TrunkColumn) up through the crown (Position + CrownColumn, ~1.9 up, the crowns' tops), so a splash at
        // the root counts and a splash between two trees counts for both. FireRescueGame.OnWaterImpact passes it for goddess
        // water (palm and fan); tower rain, the plane, tools, bolts and orbs keep the point.
        // Item 4 (2026-12-06): trees differ in height; the column follows its own tree, (TrunkColumn + CrownColumn) x
        // Tree.Height from the ground (Height 1: exactly as before).
        public const float TrunkColumn=.7f;
        public const float CrownColumn=1.2f;
        public static Vector3 ColumnPoint(Tree tree,Vector3 point)
        {
            var p=tree.Position;float top=tree.Height==1?CrownColumn:(TrunkColumn+CrownColumn)*Mathf.Max(0,tree.Height)-TrunkColumn;
            return new Vector3(p.x,Mathf.Clamp(point.y,p.y-TrunkColumn,p.y+Mathf.Max(top,-TrunkColumn)),p.z);
        }
        public static bool WaterReaches(Tree tree,Vector3 point,float radius,bool column)=>
            column?tree!=null && Vector3.Distance(ColumnPoint(tree,point),point)<=radius:WaterReaches(tree,point,radius);
        public void ApplyWater(Vector3 point,float amount,float radius=-1,float wetness=1)=>ApplyWater(point,amount,radius,wetness,false);
        public void ApplyWater(Vector3 point,float amount,float radius,float wetness,bool column)=>ApplyWater(point,amount,radius,wetness,column,default);
        // watered: the water targets this water already reached on its way (goddess water flies through trees and sheep,
        // WaterJet.Impact.Watered; indices as FireRescueGame.UpdateTargets: trees, props, then sheep, SheepTarget). They take
        // no second share of it: one packet waters each target once.
        public void ApplyWater(Vector3 point,float amount,float radius,float wetness,bool column,WaterJet.TargetSet watered)
        {
            if(Phase!=FirePhase.Fighting || !PositiveFinite(amount) || !Finite(point.x) || !Finite(point.y) || !Finite(point.z) || !Finite(radius) || !Finite(wetness))return;
            if(radius<0)radius=.6f+Width;
            for(int i=0;i<Trees.Length;i++)
                if(!watered.Has(i) && WaterReaches(Trees[i],point,radius,column))WaterTree(i,amount,wetness);
            if(BoardRules && ApplyGrassWater(point,amount,radius,wetness))version++;
            ApplyAnimalWater(point,amount,radius,watered);
            CheckOutcome();
        }
        // Owner 2026-12-03: goddess water flying through one tree or sheep on its way to the board (WaterJet.Impact.Passing).
        // That target alone takes the packet's water, exactly as a splash reaching it would. target: a water-target index.
        public void ApplyPassingWater(int target,float amount,float wetness)
        {
            if(Phase!=FirePhase.Fighting || !PositiveFinite(amount) || !Finite(wetness))return;
            if(target>=0 && target<Trees.Length)WaterTree(target,amount,wetness);
            else if(target>=SheepTarget(0) && target<SheepTarget(Animals.Length))
            {
                var a=Animals[target-SheepTarget(0)];
                if(a.State==AnimalState.Waiting || a.State==AnimalState.Running)WaterSheep(a,amount);
            }
            else return;
            CheckOutcome();
        }
        // The water-target index of sheep i: FireRescueGame.UpdateTargets lays out the trees, the props, then the sheep.
        public int SheepTarget(int i)=>Trees.Length+Props.Length+i;
        void WaterTree(int i,float amount,float wetness)
        {
            var tree=Trees[i];
            if(wetness>tree.Wetness){tree.Wetness=wetness;version++;}
            if(tree.State!=TreeState.Burning)return;
            tree.Heat=Mathf.Max(0,tree.Heat-amount);version++;
            if(tree.Heat>0)return;
            tree.State=TreeState.Saved;Rescued++;
            Combo++;BestCombo=Mathf.Max(BestCombo,Combo);comboRemaining=3;
            Score+=100+Mathf.Min(Combo-1,9)*20;
            Extinguished?.Invoke(i);
        }
        // Only a direct projectile collision fills a tower. Area water still affects trees,
        // but a sprinkler cannot charge itself or another tower through its own spray.
        public void ApplyPropWater(int index,float amount)
        {
            if(Phase!=FirePhase.Fighting || index<0 || index>=Props.Length || !PositiveFinite(amount))return;
            var prop=Props[index];
            if(prop.Kind==FirePropKind.Reservoir)
            {
                if(prop.Used)return;
                prop.Charge01=Mathf.Min(1,prop.Charge01+amount/ReservoirCapacity);
                if(prop.Charge01>=1){prop.Used=true;prop.ActiveRemaining=ReservoirDuration;PropActivated?.Invoke(index);}
            }
            else if(prop.Health01>0)
            {
                prop.Health01=Mathf.Min(1,prop.Health01+amount*.0009f);
                prop.Wetness=Mathf.Min(3,prop.Wetness+amount*.045f);
            }
        }
        void TickProps(float dt)
        {
            for(int i=0;i<Props.Length && Phase==FirePhase.Fighting;i++)
            {
                var prop=Props[i];
                if(prop.Kind==FirePropKind.Reservoir)
                {
                    if(prop.ActiveRemaining<=0)continue;
                    float duration=Mathf.Min(dt,prop.ActiveRemaining);
                    prop.ActiveRemaining=Mathf.Max(0,prop.ActiveRemaining-duration);
                    ApplyWater(prop.Position,duration*35,ReservoirRadius,2);
                }
                else if(prop.Health01>0)
                {
                    prop.Wetness=Mathf.Max(0,prop.Wetness-dt);
                    if(prop.Wetness>0)continue;
                    int threats=0;
                    foreach(var tree in Trees)if(tree.State==TreeState.Burning && Vector3.Distance(tree.Position,prop.Position)<2)threats++;
                    prop.Health01=Mathf.Max(0,prop.Health01-threats*dt*.012f);
                    if(prop.Health01<=0)CabinLost?.Invoke(i);
                }
            }
        }
        static bool Finite(float value)=>!float.IsNaN(value) && !float.IsInfinity(value);
        static bool PositiveFinite(float value)=>value>0 && Finite(value);
        void Spread()
        {
            // One new ignition per interval; do not cascade through a forest in one frame.
            for(int i=0;i<Trees.Length;i++) if(Trees[i].State==TreeState.Burning)
                for(int j=0;j<Trees.Length;j++) if(Trees[j].State==TreeState.Safe && Trees[j].Wetness<.2f && Vector3.Distance(Trees[i].Position,Trees[j].Position)<1.7f)
                { Trees[j].State=TreeState.Burning; Trees[j].Heat=100; return; }
        }
    }
}
