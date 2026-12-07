using UnityEngine;

namespace FireRescue
{
    // Gesture spells (WATER BOLT, RAIN FAN, WATER ORB). LoopSpec §11 cuts the bolt and the orb from the production flow:
    // they are only owned with PlaytestAllSpells, each with its own tank, which refills at stage start and recovers slowly.
    // The RAIN FAN is back (owner 2026-12-03, LoopSpec §3.8): it draws from the gem like palm water, a level unlocks it
    // (EmberdeepLevel.Fan, no shop), and its water follows its own rule (ApplyFanWater).
    public sealed partial class FireRun
    {
        public const float SpellRecoveryDelaySeconds=2,SpellRecoverySeconds=45;
        public const float FanFlow=12,FanSpreadDegrees=16;
        // Owner 2026-12-06: the fan is several streams that sprout from the air across a wider front, not one point between
        // the palms. FanStreams lanes, their launch points FanFront (m) across the aim and FanAhead (m) along it from the
        // palms' midpoint, the outer ones FanSpreadDegrees out (was 5 lanes, one point, 20 deg): about 25% wider where it
        // lands, the same water spread over it (WaterJet.Lane).
        public const int FanStreams=7;public const float FanFront=.18f,FanAhead=.12f;
        // Each of the seven streams carries what one of the old five did (the gem's cost unchanged): wider, not thinner.
        public const float FanStreamWater=FanStreams/5f;
        // *tune* Rain Fan. Gem units/s while it sprays: 1.5x palm water's GemFlow, so a full 60 gem fans for ~2.9 s (palm
        // water ~4.3 s). It is the wide, soft tool: everything the spray reaches is soaked (FullSoak, the palm's 8 s of
        // "won't catch"), grass and burning sheep go out, but a burning tree cools at only 1/FanTreeSlowdown of palm water's
        // rate (MagicPower), so it takes ~3x the palm's spray time.
        public const float FanGemFlow=EmberdeepWaterTuning.GemFlow*1.5f, FanTreeSlowdown=3;
        // A tree cools per second of fan contact, not per packet: five lanes overlap and a pass-through packet can cross a
        // tree and then splash beside it. FanDoseStep caps one contact's dose (the first touch, or one after a pause).
        public const float FanDoseStep=.05f;
        // Dev/desktop: the fan on every level (F7 in the editor and development builds; tests, captures). Not saved.
        public static bool FanDevOverride;
        public bool SpellMode=>GoddessTutorial;
        // The fan is on this level: the level's flag (the fan lesson and every level after it), the dev override, or the
        // playtest switch.
        public bool FanUnlocked=>SpellMode && (playtestAllSpells || FanDevOverride || Level!=null && Level.Fan);
        public bool CanFan=>FanUnlocked && Phase==FirePhase.Fighting && !Supply.Locked && !GemEmpty;
        // Fan gem water used (tests, the bot).
        public float FanConsumed {get;private set;}
        bool playtestAllSpells;
        // Playtest switch: every spell is owned and full from the first level.
        public bool PlaytestAllSpells
        {
            get=>playtestAllSpells;
            set{playtestAllSpells=value;if(value)GrantAllSpells();}
        }
        void GrantAllSpells(){for(int i=0;i<4;i++){owned[i]=true;tanks[i]=CapacityFor((FireEquipmentId)i);}}
        // Legacy tool flow: the station works once the palm lessons are done.
        public bool StationOpen=>SpellMode || !IsPalmLesson;
        // Production flow sells no spells; the playtest switch grants them all instead.
        public bool SpellsCut=>SpellMode && !playtestAllSpells;
        bool SpellCut(FireEquipmentId id)=>SpellsCut && id!=FireEquipmentId.Extinguisher;
        readonly float[] spellIdle=new float[4];
        public float PowerFor(FireEquipmentId id)=>FireEquipment.Get(id).Power+upgrades[(int)id]*27;
        public float WidthFor(FireEquipmentId id)=>FireEquipment.Get(id).Width+upgrades[(int)id]*.16f;
        public float RangeFor(FireEquipmentId id)=>FireEquipment.Get(id).Range+upgrades[(int)id]*2.5f;
        public float SpeedFor(FireEquipmentId id)=>FireEquipment.Get(id).Speed+upgrades[(int)id]*.2f;
        public float SpellWater(FireEquipmentId id)=>id==FireEquipmentId.Extinguisher?MagicWater:WaterFor(id);
        public float SpellCapacity(FireEquipmentId id)=>id==FireEquipmentId.Extinguisher?MagicCapacity:CapacityFor(id);
        public float SpellFill01(FireEquipmentId id)=>Owns(id)?Mathf.Clamp01(SpellWater(id)/Mathf.Max(1,SpellCapacity(id))):0;
        public static EmberdeepInteractionDemo.Action LessonFor(FireEquipmentId id)=>id==FireEquipmentId.PulsePistol?EmberdeepInteractionDemo.Action.Bolt:
            id==FireEquipmentId.RainFan?EmberdeepInteractionDemo.Action.Fan:id==FireEquipmentId.PressureCannon?EmberdeepInteractionDemo.Action.Orb:EmberdeepInteractionDemo.Action.Goddess;
        // The newest purchased spell that has not yet put out a fire; -1 when every owned spell is learned.
        public int SpellLesson
        {
            get
            {
                if(!SpellMode)return -1;
                for(int i=1;i<4;i++)if(owned[i] && NeedsTutorial(LessonFor((FireEquipmentId)i)))return i;
                return -1;
            }
        }
        public bool CanCast(FireEquipmentId id)=>SpellMode && Owns(id) && Phase==FirePhase.Fighting && !Supply.Locked;
        float Spend(FireEquipmentId id,float amount)
        {
            int i=(int)id;float used=Mathf.Min(tanks[i],amount);
            tanks[i]-=used;ConsumedWater+=used;spellIdle[i]=0;return used;
        }
        void BeginSpellStage()
        {
            fanContact=System.Array.Empty<float>(); // the new level's trees (rebuilt on the first fan splash)
            if(!SpellMode)return;
            for(int i=1;i<4;i++)if(owned[i])tanks[i]=CapacityFor((FireEquipmentId)i);
            System.Array.Clear(spellIdle,0,spellIdle.Length);
        }
        public static float BoltCost(float charge)=>3+7*Mathf.Clamp01(charge);
        // One shot per release. A weak crystal fires a proportionally weaker shot.
        public bool CastBolt(float charge,out float amount,out float radius)
        {
            amount=radius=0;var id=FireEquipmentId.PulsePistol;
            if(!CanCast(id) || !float.IsFinite(charge) || tanks[(int)id]<1)return false;
            charge=Mathf.Clamp01(charge);float cost=BoltCost(charge),paid=Spend(id,cost);
            amount=PowerFor(id)*(.3f+.9f*charge)*paid/cost;radius=.5f+.6f*charge+WidthFor(id);
            return amount>0;
        }
        // Continuous wide spray from the gem. Like palm water it stops the passive refill clock (GemIdleSeconds). Returns the
        // spray's power for this frame (gem water x MagicPower / MagicFlow, as palm water): the caller splits it across the
        // packets, and only sheep read it (ApplyFanWater).
        public float TickFan(float dt,bool cast)
        {
            if(!cast || !CanFan || !float.IsFinite(dt) || dt<=0)return 0;
            dt=Mathf.Min(dt,.1f);GemIdleSeconds=0;
            float used=Mathf.Min(MagicWater,FanGemFlow*dt);
            MagicWater-=used;MagicConsumed+=used;FanConsumed+=used;
            return used*MagicPower/MagicFlow*FanStreamWater;
        }
        // A fan splash here reaches something on fire (the impact's "hot" hiss).
        public bool FanReachesFire(Vector3 point,float radius)
        {
            foreach(var tree in Trees)if(tree.State==TreeState.Burning && WaterReaches(tree,point,radius,true))return true;
            foreach(var grass in Grass)if(grass.State==TreeState.Burning && Vector3.Distance(grass.Position,point)<=radius)return true;
            foreach(var a in Animals)if(CanDouseSheep(a) && WaterReachesSheep(a,point,radius))return true;
            return false;
        }
        // Heat a burning tree loses per second under the fan.
        public float FanCoolingPerSecond=>MagicPower/FanTreeSlowdown;
        float[] fanContact=System.Array.Empty<float>(); // Elapsed at each tree's last fan dose
        // The fan's water rule (FireRescueGame.OnFanImpact; arena-local point, forest-unit radius), for a packet's splash on
        // the board. Trees: reached along their column (WaterReaches column, as all goddess water), soaked to FullSoak, and a
        // burning one cools FanCoolingPerSecond for each second of contact (FanTouchTree). Grass: soaked, and a burning patch
        // goes out. Sheep: palm water's rule with the packet's amount, which puts a burning one out. A packet's crossings on
        // its way down (WaterJet.Impact.Passing) come through ApplyFanCrossing; a tree both crossed and splashed in the same
        // frame cools once.
        // watered: the targets the packet already crossed (WaterJet.Impact.Watered): its sheep take no second share.
        public void ApplyFanWater(Vector3 point,float amount,float radius,WaterJet.TargetSet watered=default)
        {
            if(Phase!=FirePhase.Fighting || !Finite(point.x) || !Finite(point.y) || !Finite(point.z) || !Finite(radius) || radius<0 || !Finite(amount))return;
            float soak=EmberdeepBoardTuning.FullSoak;
            for(int i=0;i<Trees.Length;i++)if(WaterReaches(Trees[i],point,radius,true))FanTouchTree(i);
            if(BoardRules)
                foreach(var grass in Grass)
                {
                    if(Vector3.Distance(grass.Position,point)>radius)continue;
                    if(soak>grass.Wetness){grass.Wetness=soak;version++;}
                    if(grass.State!=TreeState.Burning)continue;
                    grass.Heat=0;grass.State=TreeState.Saved;Score+=EmberdeepBoardTuning.GrassScore;version++;
                }
            if(amount>0)ApplyAnimalWater(point,amount,radius,watered);
            CheckOutcome();
        }
        // A fan packet flying through one water target on its way down (target: a water-target index, as
        // FireRescueGame.UpdateTargets lays them out): a tree takes the fan's contact rule, a sheep palm water's
        // (ApplyPassingWater: a burning one goes out), a cabin or tower the packet's water.
        public void ApplyFanCrossing(int target,float amount)
        {
            if(Phase!=FirePhase.Fighting)return;
            if(target>=0 && target<Trees.Length){FanTouchTree(target);CheckOutcome();}
            else if(target>=Trees.Length && target<Trees.Length+Props.Length)ApplyPropWater(target-Trees.Length,amount);
            else ApplyPassingWater(target,amount,EmberdeepBoardTuning.FullSoak);
        }
        // One fan contact on tree i: soaked to FullSoak; burning, it cools for the sim time since its last fan contact, at most
        // FanDoseStep (palm water's own bookkeeping, WaterTree, puts it out).
        void FanTouchTree(int i)
        {
            if(fanContact.Length!=Trees.Length){fanContact=new float[Trees.Length];for(int k=0;k<fanContact.Length;k++)fanContact[k]=float.NegativeInfinity;}
            float dose=0;
            if(Trees[i].State==TreeState.Burning){dose=Mathf.Clamp(Elapsed-fanContact[i],0,FanDoseStep);fanContact[i]=Elapsed;}
            WaterTree(i,FanCoolingPerSecond*dose,EmberdeepBoardTuning.FullSoak);
        }
        public static float OrbCost(float charge)=>8+20*Mathf.Clamp01(charge);
        public bool CastOrb(float charge,out float amount,out float radius)
        {
            amount=radius=0;var id=FireEquipmentId.PressureCannon;
            if(!CanCast(id) || !float.IsFinite(charge) || tanks[(int)id]<1)return false;
            charge=Mathf.Clamp01(charge);float cost=OrbCost(charge),paid=Spend(id,cost);
            amount=PowerFor(id)*(.6f+charge)*paid/cost;radius=1.2f+2*charge+upgrades[(int)id]*.2f;
            return amount>0;
        }
        public void TickSpellRecovery(float dt,bool eligible)
        {
            if(!SpellMode || !eligible || !float.IsFinite(dt) || dt<=0 || (Phase!=FirePhase.Fighting && Phase!=FirePhase.Cleared))return;
            dt=Mathf.Min(dt,.1f);
            for(int i=1;i<4;i++)
            {
                if(!owned[i])continue;
                spellIdle[i]+=dt;float capacity=CapacityFor((FireEquipmentId)i);
                if(spellIdle[i]<SpellRecoveryDelaySeconds || tanks[i]>=capacity)continue;
                tanks[i]=Mathf.Min(capacity,tanks[i]+capacity/SpellRecoverySeconds*dt);
            }
        }
    }
}
