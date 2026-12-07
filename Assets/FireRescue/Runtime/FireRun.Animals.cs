using System;
using UnityEngine;

namespace FireRescue
{
    public enum AnimalState { Waiting, Running, Celebrating, Rescued, Lost }
    public sealed partial class FireRun
    {
        public sealed class Animal
        {
            public Vector3 Position,Home,Refuge,Velocity;
            public bool OnFire;
            public float Health=1,Wetness,Threat,StateTime,AnimationTime,WaterReaction;
            public AnimalState State;
            public int HeldBy=-1;
            public float Affection,PetCooldown;
            public bool ReturningToGround;
            public Vector3 Landing;
            // Where a rescued sheep settles on the safe bank, within reach for petting.
            public Vector3 Pasture;
            // Its reward is in Coins: on arrival, or for every survivor at once when the forest is saved (PaySafeAnimals).
            public bool Paid;
            // Which animal it is (owner 2026-12-05): a level deals all six (EmberdeepAnimalMix, AnimalSeed); the camp's are sheep.
            public EmberdeepAnimal Kind;
            // A menu can settle the reward before the walk ends. River feedback waits for physical arrival.
            public bool AtRiver=>State==AnimalState.Celebrating || (State==AnimalState.Rescued && Position.z<=Refuge.z+.02f);
        }
        // A pet sets Affection to PetAffection (it decays 1/s) and blocks the next pet for PetCooldownSeconds.
        public const float PetAffection=1.5f,PetCooldownSeconds=.8f;
        // Rescued sheep stay on the board: after the coin pops at the refuge (the creek's far bank, z 2.65) they
        // wade across the creek (z 1.62-2.58) to a pasture spot on the near bank, within reach, and graze.
        public const float PastureDelay=.6f,PastureWalkSpeed=.8f,PastureZ=1.05f,PastureRowStep=.55f,PastureRowSide=.35f,PastureMaxX=2.7f;
        public static bool CanHold(Animal a)=>a.State==AnimalState.Waiting || a.State==AnimalState.Running || a.State==AnimalState.Celebrating;
        public static bool CanPet(Animal a)=>CanHold(a) || a.State==AnimalState.Rescued;
        static readonly int[] FlockCounts={3,4,5,6,8};
        // Coins per saved sheep, by IncidentIndex. 10 levels since 2026-12-03 (LEVELS): HAYFIELD's 65 and up by 5 a level to
        // EMBERDEEP's 90 (it was 80 as the sixth level). Later stages repeat the last.
        static readonly int[] FlockRewards={25,40,55,65,70,75,80,85,90};
        public Animal[] Animals { get; private set; }=Array.Empty<Animal>();
        public const float AnimalHeight=.30f, AnimalRadius=.24f;
        // A burning sheep loses this much Health a second (lost at 0, ~42 s from full); its flame pin's bar shows it.
        public const float SheepBurnPerSecond=.024f;
        // A waiting sheep is threatened by burning trees this close (flat). The hex field packs its columns .996 apart (the
        // square field: 1.18), so 1.9 would reach the trees two lanes over from a home behind the back row; 1.75 keeps it to
        // the columns beside its lane, as on the square field. Off a level (legacy, camp) it stays 1.9.
        public float SheepThreatRadius=>Level!=null?1.75f:1.9f;
        public int AnimalsOnFire {get {int n=0;foreach(var a in Animals)if(a.OnFire && a.State!=AnimalState.Lost)n++;return n;}}
        // The level's SheepCoins (LEVELDATA 2026-12-05), else by campaign position (the code levels' curve above).
        public int AnimalReward=>Level!=null && Level.SheepCoins>=0?Level.SheepCoins:FlockRewards[Mathf.Min(IncidentIndex,FlockRewards.Length-1)];
        // What the code levels paid per sheep at an incident index (the export, EmberdeepLevelAsset.SheepCoins).
        public static int FlockRewardAt(int incident)=>FlockRewards[Mathf.Clamp(incident,0,FlockRewards.Length-1)];
        public int AnimalsSaved { get {int n=0;foreach(var a in Animals)if(a.State==AnimalState.Rescued)n++;return n;} }
        // The count the player sees (rim strip, banner, results). A sheep at or past the creek is safe, and once the forest
        // is saved every surviving sheep is: nothing can burn it any more (owner 2026-11-28: the counter waited for the
        // last walkers to reach the creek). AnimalsSaved stays the arrivals count (the plane's charge reads it).
        public bool SheepSafe(Animal a)=>a!=null && (a.State==AnimalState.Rescued || a.State==AnimalState.Celebrating
            || ((Phase==FirePhase.Cleared || Phase==FirePhase.Won) && a.State!=AnimalState.Lost));
        public int AnimalsSafe { get {int n=0;foreach(var a in Animals)if(SheepSafe(a))n++;return n;} }
        public int AnimalsLost { get {int n=0;foreach(var a in Animals)if(a.State==AnimalState.Lost)n++;return n;} }
        public event Action<int> AnimalRescued;
        // Keep the whole sheep outside the back row's canopy, including when it panics or is put down.
        public const float SheepTreeClearance=1.05f;
        float waitingFront;
        bool SheepWaitBehindGrove=>CompactBoard && (Phase==FirePhase.Preparing || Phase==FirePhase.Fighting);
        Vector3 WaitingSpot(Vector3 point)
        {
            return OnSheepGround(new Vector3(Mathf.Clamp(point.x,-5.2f,5.2f),0,Mathf.Clamp(point.z,waitingFront,BoardZ(12))));
        }
        internal Vector3 SheepLanding(Vector3 position)
        {
            if(SheepWaitBehindGrove)return WaitingSpot(position);
            return OnSheepGround(new Vector3(Mathf.Clamp(position.x,-5.2f,5.2f),0,Mathf.Clamp(position.z,BoardZ(2.65f),BoardZ(12))));
        }
        // The ground a sheep stands on (heights, 2026-12-05): the tile's lift, eased across a step (EmberdeepHexBoard
        // .SmoothLiftAt), so a walking sheep climbs and steps down instead of popping. 0 off a level.
        public float SheepGround(float x,float z)=>Board.SmoothLiftAt(x,z);
        public Vector3 OnSheepGround(Vector3 p)=>new Vector3(p.x,SheepGround(p.x,p.z),p.z);
        void BuildAnimals()
        {
            BuildFlock();
            if(CompactBoard)
            {
                waitingFront=float.MinValue;
                foreach(var tree in Trees)waitingFront=Mathf.Max(waitingFront,tree.Position.z+SheepTreeClearance);
                foreach(var animal in Animals)animal.Position=animal.Home=WaitingSpot(animal.Home);
            }
            SpreadPastures();
            foreach(var animal in Animals)
            {
                animal.Home=OnSheepGround(animal.Home);animal.Position=OnSheepGround(animal.Position);
                animal.Refuge=OnSheepGround(animal.Refuge);animal.Pasture=OnSheepGround(animal.Pasture);
            }
        }
        // A level's animals are dealt from its id (2026-12-06: was its display name, so a rename reshuffled them), else its
        // name (a level built in code with no id); the code levels' from their stage.
        public string AnimalSeed=>Level!=null && !string.IsNullOrEmpty(Level.Id)?Level.Id:Level!=null && !string.IsNullOrEmpty(Level.Name)?Level.Name:"stage "+IncidentIndex;
        void BuildFlock()
        {
            BuildFlockHomes();
            for(int i=0;i<Animals.Length;i++)Animals[i].Kind=EmberdeepAnimalMix.At(AnimalSeed,i);
        }
        void BuildFlockHomes()
        {
            if(Level!=null){BuildLevelAnimals(Level.SheepHomes);return;}
            float back=3;foreach(var t in Trees)back=Mathf.Max(back,t.Position.z);
            Animals=new Animal[FlockCounts[Mathf.Min(IncidentIndex,FlockCounts.Length-1)]];
            // Inter-column lanes leave tree trunks and the front river clear (FieldLanes: the gaps of the generated field).
            float[] lanes=FieldLanes();
            for(int i=0;i<Animals.Length;i++)
            {
                float x=lanes[i%lanes.Length];
                int row=i/lanes.Length;
                var home=new Vector3(x,0,back+1.05f+row*1.15f);
                // Rows alternate sides of the lane, so a later sheep never walks through an earlier one.
                // Refuge and pasture are authored board z; BoardZ moves them onto the compact board's apron (§5 Reach).
                var pasture=new Vector3(Mathf.Clamp(x+(row%2==0?-PastureRowSide:PastureRowSide),-PastureMaxX,PastureMaxX),0,BoardZ(PastureZ-row*PastureRowStep));
                Animals[i]=new Animal{Home=home,Position=home,Refuge=new Vector3(x,0,BoardZ(2.65f)),Pasture=pasture,AnimationTime=i*.73f};
            }
        }
        // Authored homes (EmberdeepLevels): each sheep runs straight down its own lane to the creek. The n-th sheep of a
        // lane takes the n-th pasture row, alternating sides of the lane as in the generated flock above.
        void BuildLevelAnimals(Vector2[] homes)
        {
            Animals=new Animal[homes.Length];
            for(int i=0;i<homes.Length;i++)
            {
                float x=homes[i].x;int row=0;
                for(int j=0;j<i;j++)if(Mathf.Abs(homes[j].x-x)<.01f)row++;
                var home=new Vector3(x,0,homes[i].y);
                var pasture=new Vector3(Mathf.Clamp(x+(row%2==0?-PastureRowSide:PastureRowSide),-PastureMaxX,PastureMaxX),0,BoardZ(PastureZ-row*PastureRowStep));
                Animals[i]=new Animal{Home=home,Position=home,Refuge=new Vector3(x,0,BoardZ(2.65f)),Pasture=pasture,AnimationTime=i*.73f};
            }
        }
        // Owner 2026-11-28: sheep overlapped on the bank at the end. The lane offsets above clamp to +-PastureMaxX, so the
        // outer lanes of the wide levels piled up there (TOWER HILL 0.10 apart, EMBERDEEP two on one spot). Now the spots
        // are dealt in lane order, at least PastureSpacing apart and inside +-PastureMaxX, each as near its lane as that
        // allows; PastureRowSlots per row, a further row behind (toward the player) only past that. Same-lane sheep
        // take neighbouring spots on one row, so a later one never walks through an earlier one (both come straight down
        // the lane to the refuge, then out to their own spot).
        public const float PastureSpacing=.62f; // > 2 x AnimalRadius
        public static int PastureRowSlots=>Mathf.FloorToInt(2*PastureMaxX/PastureSpacing+1e-4f)+1;
        void SpreadPastures()
        {
            int n=Animals.Length;if(n==0)return;
            var order=new int[n];for(int i=0;i<n;i++)order[i]=i;
            Array.Sort(order,(a,b)=>{int c=Animals[a].Home.x.CompareTo(Animals[b].Home.x);return c!=0?c:a.CompareTo(b);});
            int slots=PastureRowSlots,rows=(n+slots-1)/slots;
            var x=new float[slots];
            for(int row=0;row<rows;row++)
            {
                int start=row*n/rows,count=(row+1)*n/rows-start; // rows share the flock evenly
                for(int j=0;j<count;j++)x[j]=Mathf.Clamp(Animals[order[start+j]].Home.x,-PastureMaxX,PastureMaxX);
                for(int j=1;j<count;j++)x[j]=Mathf.Max(x[j],x[j-1]+PastureSpacing);       // push right
                x[count-1]=Mathf.Min(x[count-1],PastureMaxX);
                for(int j=count-2;j>=0;j--)x[j]=Mathf.Min(x[j],x[j+1]-PastureSpacing);    // then back inside the bank
                float z=BoardZ(PastureZ-row*PastureRowStep);
                for(int j=0;j<count;j++)Animals[order[start+j]].Pasture=new Vector3(x[j],0,z);
            }
        }
        // The one splash rule for sheep: ApplyAnimalWater, the palm water preview and the level bot all use it.
        public static bool WaterReachesSheep(Animal a,Vector3 point,float radius)=>a!=null && Vector3.Distance(a.Position+Vector3.up*AnimalHeight,point)<=radius+AnimalRadius;
        // Water can still put this sheep out (ApplyAnimalWater): on fire, on the ground (Waiting/Running) and not in a hand.
        public static bool CanDouseSheep(Animal a)=>a!=null && a.OnFire && a.HeldBy<0 && (a.State==AnimalState.Waiting || a.State==AnimalState.Running);
        public void ApplyAnimalWater(Vector3 point,float amount,float radius)=>ApplyAnimalWater(point,amount,radius,default);
        // watered: sheep this water already reached on its way (FireRun.ApplyWater, SheepTarget indices) take no second share.
        public void ApplyAnimalWater(Vector3 point,float amount,float radius,WaterJet.TargetSet watered)
        {
            if(Phase!=FirePhase.Fighting || !PositiveFinite(amount) || !Finite(radius) || radius<0 || !Finite(point.sqrMagnitude))return;
            for(int i=0;i<Animals.Length;i++)
            {
                var a=Animals[i];
                if(a.State!=AnimalState.Waiting && a.State!=AnimalState.Running)continue;
                if(watered.Has(SheepTarget(i)) || !WaterReachesSheep(a,point,radius))continue;
                WaterSheep(a,amount);
            }
        }
        // One sheep takes water: a splash in reach, or goddess water flying through it (ApplyPassingWater).
        static void WaterSheep(Animal a,float amount)
        {
            if(a.Wetness<1)a.WaterReaction=.85f;
            a.Wetness=Mathf.Min(6,a.Wetness+amount*.4f);a.OnFire=false;
            a.Health=Mathf.Min(1,a.Health+amount*.001f);
        }
        bool EscapeClear(Animal a)
        {
            var segment=a.Refuge-a.Position;
            foreach(var t in Trees)
            {
                if(t.State!=TreeState.Burning)continue;
                var p=t.Position;p.y=0;
                float u=segment.sqrMagnitude>.001f?Mathf.Clamp01(Vector3.Dot(p-a.Position,segment)/segment.sqrMagnitude):0;
                if(Vector3.Distance(p,a.Position+segment*u)<1.05f)return false;
            }
            return true;
        }
        void TickAnimals(float dt)
        {
            if(Phase==FirePhase.Lost || Phase==FirePhase.Ready || Phase==FirePhase.Preparing)return;
            for(int i=0;i<Animals.Length;i++)
            {
                var a=Animals[i];a.AnimationTime+=dt;a.StateTime+=dt;a.Velocity=Vector3.zero;
                a.WaterReaction=Mathf.Max(0,a.WaterReaction-dt);
                a.Affection=Mathf.Max(0,a.Affection-dt);a.PetCooldown=Mathf.Max(0,a.PetCooldown-dt);
                if(a.State==AnimalState.Rescued){if(a.HeldBy<0 && a.StateTime>=PastureDelay)MoveAnimal(a,a.Pasture,dt,PastureWalkSpeed);continue;}
                if(a.State==AnimalState.Lost)continue;
                if(a.State==AnimalState.Celebrating)
                {if(a.StateTime>=1.15f)RewardAnimal(i);continue;}
                a.Wetness=Mathf.Max(0,a.Wetness-dt);a.Threat=0;
                if(Phase==FirePhase.Fighting)
                    foreach(var t in Trees)
                        if(t.State==TreeState.Burning && Vector2.Distance(new Vector2(t.Position.x,t.Position.z),new Vector2(a.Position.x,a.Position.z))<SheepThreatRadius)a.Threat++;
                if(a.Wetness<=0 && Elapsed>8 && a.Threat>0 && !StillLesson)a.OnFire=true;
                if(a.OnFire)a.Health=Mathf.Max(0,a.Health-dt*SheepBurnPerSecond);
                if(a.Health<=0){a.State=AnimalState.Lost;a.StateTime=0;a.OnFire=false;a.HeldBy=-1;continue;}
                if(a.HeldBy>=0)continue;
                if(a.ReturningToGround)
                {SettleAnimal(a,dt);continue;}
                float ground=SheepGround(a.Position.x,a.Position.z);
                if(a.Position.y<ground)a.Position=new Vector3(a.Position.x,ground,a.Position.z);
                if(a.Position.y>ground+1e-4f)
                {a.Position=new Vector3(a.Position.x,Mathf.MoveTowards(a.Position.y,ground,dt*5),a.Position.z);continue;}
                if(SheepWaitBehindGrove || a.OnFire || (!CompactBoard && !EscapeClear(a)))
                {
                    a.State=AnimalState.Waiting;
                    // Bounded, individually phased wandering behind the trees.
                    // Panic changes destination more often and runs four times faster.
                    float cycle=a.OnFire?.72f:3.8f;
                    int step=Mathf.FloorToInt(a.AnimationTime/cycle);
                    float seed=(i+1)*17.37f+step*12.79f;
                    var target=a.Home+new Vector3(Mathf.Sin(seed)*(a.OnFire?.65f:.28f),0,Mathf.Cos(seed*1.71f)*(a.OnFire?.45f:.23f));
                    if(a.OnFire)target=a.Home+new Vector3(Mathf.Sin(a.AnimationTime*4+i)*.65f,0,Mathf.Cos(a.AnimationTime*5+i)*.45f);
                    if(SheepWaitBehindGrove)target=WaitingSpot(target);
                    if(a.OnFire || a.AnimationTime%cycle>1.15f)MoveAnimal(a,target,dt,a.OnFire?2.1f:.38f);
                    continue;
                }
                bool queued=false;
                foreach(var ahead in Animals)
                {
                    if(ReferenceEquals(a,ahead) || ahead.HeldBy>=0 || ahead.ReturningToGround || ahead.State==AnimalState.Lost || (ahead.State==AnimalState.Rescued && ahead.StateTime>.45f))continue;
                    if(Mathf.Abs(ahead.Position.x-a.Position.x)<.5f && ahead.Position.z<a.Position.z && a.Position.z-ahead.Position.z<1.1f){queued=true;break;}
                }
                if(queued){a.State=AnimalState.Waiting;continue;}
                // Brief individual reaction, followed by a staggered escape.
                if(a.AnimationTime<i*.73f+.6f+i*.14f)continue;
                a.State=AnimalState.Running;
                MoveAnimal(a,a.Refuge,dt,1.25f);
                if(Vector3.Distance(a.Position,a.Refuge)<.01f){a.State=AnimalState.Celebrating;a.StateTime=0;}
            }
        }
        void MoveAnimal(Animal a,Vector3 target,float dt,float speed)
        {
            var next=Vector3.MoveTowards(a.Position,target,dt*speed);next.y=SheepGround(next.x,next.z);
            a.Velocity=(next-a.Position)/dt;a.Position=next;
        }
        internal static void SettleAnimal(Animal a,float dt)
        {
            a.Position=Vector3.MoveTowards(a.Position,a.Landing,dt*8);
            if(Vector3.Distance(a.Position,a.Landing)<.001f){a.Position=a.Landing;a.ReturningToGround=false;}
        }
        void RewardAnimal(int i)
        {
            var a=Animals[i];if(a.State==AnimalState.Rescued || a.State==AnimalState.Lost)return;
            a.State=AnimalState.Rescued;a.HeldBy=-1;a.StateTime=0;Pay(a);AnimalRescued?.Invoke(i);
        }
        void Pay(Animal a){if(a.Paid)return;a.Paid=true;Coins+=AnimalReward;}
        // The forest is saved: every surviving sheep's reward lands now, so the results' coins are final when they show.
        // The walkers still go home and pop their reward on arrival (RewardAnimal), without paying twice.
        void PaySafeAnimals(){foreach(var a in Animals)if(a.State!=AnimalState.Lost)Pay(a);}
        // Leaving a contained incident cannot strand a surviving sheep or lose its
        // earned reward while its arrival animation is playing. Retry rewinds Coins.
        public void EvacuateSafeAnimals()
        {
            if(Phase!=FirePhase.Cleared && Phase!=FirePhase.Won)return;
            for(int i=0;i<Animals.Length;i++)RewardAnimal(i);
        }
    }
}
