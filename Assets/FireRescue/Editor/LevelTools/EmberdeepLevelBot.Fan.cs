using UnityEngine;

namespace FireRescue
{
    // The Rain Fan (LoopSpec §3.8) for the level bot, on levels that unlock it (EmberdeepLevel.Fan; LEVELS 2026-12-03).
    // The fan is the wide, soft tool: it puts out burning grass and burning sheep at the first touch and soaks everything
    // it reaches, but cools a burning tree at a third of palm water's rate. So the bot fans when the footprint is worth it
    // (a meadow alight, several sheep on fire) and goes back to palm water for the trees.
    //   - Worth of an aim: burning grass patches the footprint reaches (1 each) + burning sheep (SheepWorth each) + burning
    //     trees (TreeWorth each, the slow cooling). It looks at every burning grass patch and sheep as an aim point, every
    //     FanLookSeconds while not fanning.
    //   - Fan when the best aim is worth FanWorth or more. Switching costs AimSeconds (hands off the gem, both palms up) plus
    //     the gesture's own arming second (EmberdeepFanGesture.ArmSeconds); no water lands meanwhile.
    //   - While fanning it re-aims every FanLookSeconds and sweeps the footprint there at FanSweep board units a second,
    //     spraying all the while; it stops when the best aim is worth under FanStopWorth, or the gem runs dry (then the pump
    //     or the wait, as palm water), and takes AimSeconds back to palm water.
    // The flight is the game's: the desktop fan origin in front of the chest, a launch at the fan's speed aimed at the ground
    // point (WaterJet.AimVelocity), FireRun.FanStreams lanes from their own launch points in the air (WaterJet.Lane, as the
    // game's fan since 2026-12-06), each through trees and sheep to the board (WaterJet.Predict with the bodies): crossings
    // -> FireRun.ApplyFanCrossing, the splash -> FireRun.ApplyFanWater, each lane an equal share of the frame's water.
    public sealed partial class EmberdeepLevelBot
    {
        public bool UseFan=true;
        public float FanWorth=3, FanStopWorth=1, SheepWorth=2, TreeWorth=.25f;
        public float FanLookSeconds=.25f, FanSweep=6;
        // The fan's origin: between the palms, in front of the chest (FireRescueGame.DesktopSpells' origin, centred).
        public static Vector3 SeatFan=>SeatEye+new Vector3(0,-.14f,.30f)/FireMiniature.Scale;
        public const int FanLanes=FireRun.FanStreams;
        // Report: seconds spent spraying the fan and how often it was started.
        public float FanSeconds {get;private set;}
        public int FanStarts {get;private set;}

        float fanLook;Vector3 fanAim;
        readonly Vector3[] fanLanding=new Vector3[FanLanes];

        static float FanSpeed(FireRun run)=>run.SpeedFor(FireEquipmentId.RainFan)*.75f;
        static float FanRadius(FireRun run)=>.6f+run.WidthFor(FireEquipmentId.RainFan);
        static float FanRange(FireRun run)=>run.RangeFor(FireEquipmentId.RainFan)*FireMiniature.Scale;
        // The lanes' launch points (offsets from the fan origin, m) and velocities for an aim at board point ground (arena =
        // bot arena: board units x Scale).
        static void FanLanesToward(FireRun run,Vector3 ground,Vector3[] velocities,Vector3[] offsets)
        {
            var seat=SeatFan*FireMiniature.Scale;ground.y=run.GroundAt(ground.x,ground.z);
            var origin=WaterJet.AimFanFrom(seat,ground*FireMiniature.Scale,FanSpeed(run),FireRun.FanAhead,out var velocity);
            for(int lane=0;lane<FanLanes;lane++)
            {
                WaterJet.Lane(lane,FanLanes,origin,velocity,FireRun.FanSpreadDegrees,FireRun.FanFront,FireRun.FanAhead,out var start,out velocities[lane]);
                offsets[lane]=start-seat;
            }
        }
        readonly Vector3[] laneVelocity=new Vector3[FanLanes],laneOffset=new Vector3[FanLanes];
        // Where the lanes land on the board (board units), flying through everything: a cheap read for choosing an aim.
        void FanFootprint(FireRun run,Vector3 ground)
        {
            FanLanesToward(run,ground,laneVelocity,laneOffset);
            for(int lane=0;lane<FanLanes;lane++)
            {
                // y(t)=c+b t+a t^2 = the aim's ground (heights, 2026-12-05: the tile top under the aim, a cheap read)
                var origin=SeatFan*FireMiniature.Scale+laneOffset[lane];
                var v=laneVelocity[lane];float a=-.5f*9.81f,b=v.y,c=origin.y-run.GroundAt(ground.x,ground.z)*FireMiniature.Scale;
                float t=(-b-Mathf.Sqrt(Mathf.Max(0,b*b-4*a*c)))/(2*a);
                fanLanding[lane]=(origin+new Vector3(v.x,0,v.z)*t)/FireMiniature.Scale;fanLanding[lane].y=0;
            }
        }
        float FanAimWorth(FireRun run,Vector3 ground)
        {
            FanFootprint(run,ground);float radius=FanRadius(run),worth=0;
            bool Reached(Vector3 p,float extra)
            {
                for(int lane=0;lane<FanLanes;lane++)if(Flat(fanLanding[lane],p)<=radius+extra)return true;
                return false;
            }
            foreach(var g in run.Grass)if(g.State==TreeState.Burning && Reached(g.Position,0))worth+=1;
            foreach(var a in run.Animals)if(FireRun.CanDouseSheep(a) && Reached(a.Position,FireRun.AnimalRadius))worth+=SheepWorth;
            foreach(var t in run.Trees)if(t.State==TreeState.Burning && Reached(t.Position,0))worth+=TreeWorth;
            return worth;
        }
        // The best aim among the burning grass patches and sheep (their ground points), and its worth; false if none.
        bool BestFanAim(FireRun run,out Vector3 aim,out float worth)
        {
            Vector3 bestAim=default;float best=0;bool any=false;
            void Try(Vector3 p)
            {
                p.y=0;float w=FanAimWorth(run,p);
                if(!any || w>best){any=true;best=w;bestAim=p;}
            }
            foreach(var g in run.Grass)if(g.State==TreeState.Burning)Try(g.Position);
            foreach(var a in run.Animals)if(FireRun.CanDouseSheep(a))Try(a.Position);
            aim=bestAim;worth=best;return any;
        }
        bool FanAvailable(FireRun run,bool waiting)=>UseFan && Act && run.FanUnlocked && !run.GemEmpty && !waiting;
        // One frame of fan water toward the current aim: the game's lanes, crossings and splashes.
        void FanWater(FireRun run,Vector3 ground,float amount)
        {
            var arena=PrepareFlight(run);FanLanesToward(run,ground,laneVelocity,laneOffset);
            var origin=arena.TransformPoint(SeatFan);float share=amount/FanLanes,radius=FanRadius(run),range=FanRange(run);
            for(int lane=0;lane<FanLanes;lane++)
            {
                bool landed=WaterJet.Predict(origin+laneOffset[lane],laneVelocity[lane],range,arena,targets,out var hit,bodies,crossed,run.Board);
                foreach(int c in crossed)run.ApplyFanCrossing(c,share);
                if(!landed)continue;
                if(hit.Tree>=run.Trees.Length && hit.Tree<run.SheepTarget(0))run.ApplyPropWater(hit.Tree-run.Trees.Length,share);
                run.ApplyFanWater(arena.InverseTransformPoint(hit.Point),share,radius,hit.Watered);
            }
        }
    }
}
