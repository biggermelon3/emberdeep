using System.Collections.Generic;
using UnityEngine;

namespace FireRescue
{
    // Owner 2026-12-03 (LoopSpec §3.2): goddess water flies through trees and sheep. Stream on (the default) models it as
    // the game does: the palm water flies from the seated reach palm (EmberdeepPalmAimPlayTests' "reach" pose on the compact
    // board at the default play-area height and distance, flat) to the board just in front of the target (the root a player
    // sees, a burning sheep's feet, a grass patch). Every tree and sheep the arc crosses takes the water (WaterJet bodies;
    // EmberdeepPalmAim.Typical crowns: there are no tree views here), then the splash waters the rest in reach (FireRun
    // WaterReaches column; a cabin or tower in the way takes it alone). Off: the 2026-11-21 model, all of it at the target's
    // .7 point with the point rule (in practice one tree a shot).
    public sealed partial class EmberdeepLevelBot
    {
        public bool Stream=true;
        // Arena units (x FireMiniature.Scale = metres). The board top sits EyeDrop - height below the eye, the front row
        // EyeToFrontRow + distance ahead of it (FireMiniature.PlaceCompact); the reach palm is 6 cm left, 15 cm down and 32 cm
        // ahead of the eye.
        // ParSeatDistance: the distance offset every par was measured from, the default play area until 2026-12-05 (+12 cm).
        // The owner's playtest round 2 moved the default 10 cm farther (EmberdeepPlayArea.DefaultDistance .22); from there the
        // bot's arcs change and two pars would move (HAYFIELD 50 -> 60, FERN SLOPE 45 -> 70; the other eight hold). Until
        // the owner decides whether pars follow the new seat, the bot keeps the measured one, so a par re-measure for any
        // other reason (tower spots) does not also carry the seat. To follow the default: ParSeatDistance = DefaultDistance.
        public const float ParSeatDistance=.12f;
        public static Vector3 SeatEye=>new Vector3(0,(EmberdeepBoardLayout.EyeDrop-EmberdeepPlayArea.DefaultHeight)/FireMiniature.Scale,
            EmberdeepBoardLayout.FrontRowZ-(EmberdeepBoardLayout.EyeToFrontRow+ParSeatDistance)/FireMiniature.Scale);
        public static Vector3 SeatPalm=>SeatEye+new Vector3(-.06f,-.15f,.32f)/FireMiniature.Scale;
        // The aim point: the board this far in front of the target's ground point, toward the palm.
        public const float AimShort=.15f;
        // Shots the bot fired (one per sim step of spraying) and the trees and sheep they watered on the way (report).
        public int StreamShots {get;private set;}
        public int StreamCrossings {get;private set;}
        static Transform streamArena;
        WaterJet.Body[] bodies;Vector3[] targets=System.Array.Empty<Vector3>();readonly List<int> crossed=new(),crownCrossed=new();
        // Where the bot aims over a cabin or tower in the way: this share of the tree's crown top over its ground (the crown's
        // middle for every look). CrownShots: the shots it took that way (report).
        public const float CrownAim=.6f;
        public int CrownShots {get;private set;}

        void Water(FireRun run,Target t,float amount)
        {
            if(!Stream){run.ApplyWater(Where(run,t),amount,run.MagicRadius,EmberdeepBoardTuning.FullSoak);return;}
            var arena=PrepareFlight(run);
            var palm=SeatPalm;var ground=Where(run,t);
            var toward=new Vector3(palm.x-ground.x,0,palm.z-ground.z);if(toward.sqrMagnitude>1e-6f)ground+=toward.normalized*AimShort;
            ground.y=run.GroundAt(ground.x,ground.z); // the tile top there (heights, 2026-12-05), as the palm ray finds it
            var origin=arena.TransformPoint(palm);
            var velocity=WaterJet.AimVelocity(origin,arena.TransformPoint(ground),FireRescueGame.PalmWaterSpeed);
            bool landed=WaterJet.Predict(origin,velocity,run.MagicRange,arena,targets,out var hit,bodies,crossed,run.Board);
            // A cabin or tower between the seat and a burning tree takes the shot at the ground in front of it; a player aims
            // at the crown and the water flies over the roof through it (2026-12-06: cs:457's WINDY RIDGE stands its cabin in
            // that line, and every one of the nine shots hit the roof until the tree burnt down at 66 s).
            if(landed && t.Kind==1 && hit.Tree>=run.Trees.Length && hit.Tree<run.SheepTarget(0) && !crossed.Contains(t.Index))
            {
                var tree=run.Trees[t.Index];
                var crown=new Vector3(tree.Position.x,run.GroundAt(tree.Position.x,tree.Position.z)+CrownAim*EmberdeepTreeLook.TypicalTop*tree.Height,tree.Position.z);
                var over=WaterJet.AimVelocity(origin,arena.TransformPoint(crown),FireRescueGame.PalmWaterSpeed);
                bool overLanded=WaterJet.Predict(origin,over,run.MagicRange,arena,targets,out var overHit,bodies,crownCrossed,run.Board);
                if(crownCrossed.Contains(t.Index)){landed=overLanded;hit=overHit;crossed.Clear();crossed.AddRange(crownCrossed);CrownShots++;}
            }
            StreamShots++;StreamCrossings+=crossed.Count;
            foreach(int c in crossed)run.ApplyPassingWater(c,amount,EmberdeepBoardTuning.FullSoak);
            if(!landed)return;
            if(hit.Tree>=run.Trees.Length && hit.Tree<run.SheepTarget(0)){run.ApplyPropWater(hit.Tree-run.Trees.Length,amount);return;}
            run.ApplyWater(arena.InverseTransformPoint(hit.Point),amount,run.MagicRadius,EmberdeepBoardTuning.FullSoak,true,hit.Watered);
        }
        // The water targets and pass-through bodies as FireRescueGame.UpdateTargets lays them out, on the bot's arena (palm
        // water here, the Rain Fan in EmberdeepLevelBot.Fan.cs).
        Transform PrepareFlight(FireRun run)
        {
            if(!streamArena)
            {
                streamArena=new GameObject("Level bot arena"){hideFlags=HideFlags.HideAndDontSave}.transform;
                streamArena.localScale=Vector3.one*FireMiniature.Scale;
            }
            var arena=streamArena;
            int count=run.Trees.Length+run.Props.Length+run.Animals.Length;
            if(targets.Length!=count)targets=new Vector3[count];
            for(int i=0;i<run.Trees.Length;i++)targets[i]=arena.TransformPoint(run.Trees[i].State==TreeState.Cleared?new Vector3(0,-1000,0):run.Trees[i].Position);
            for(int i=0;i<run.Props.Length;i++)targets[run.Trees.Length+i]=arena.TransformPoint(run.Props[i].Position);
            for(int i=0;i<run.Animals.Length;i++)
            {
                var a=run.Animals[i];bool active=a.State==AnimalState.Waiting || a.State==AnimalState.Running;
                targets[run.SheepTarget(i)]=arena.TransformPoint(active?a.Position+Vector3.up*FireRun.AnimalHeight:new Vector3(0,-1000,0));
            }
            bodies=EmberdeepPalmAim.Fill(bodies,run,null);
            return arena;
        }
    }
}
