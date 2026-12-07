using System;
using System.Collections.Generic;
using UnityEngine;

namespace FireRescue
{
    // World-space SI units. Rendered droplets and damage use these same moving packets.
    public sealed class WaterJet
    {
        // Position/Velocity/Age: where it is now (the VFX draws it). The flight itself runs on a fixed grid of Cell-second
        // chords from emission (CellStart/CellVelocity at chord CellIndex, CellDistance flown before it), the grid Predict
        // flies too, so a preview and the packet it predicts cross and land on exactly the same chords whatever the frame
        // steps (owner 2026-12-03: the preview reports exactly what the spray does).
        public struct Packet { public Vector3 Position, Velocity; public float Amount, Age, Distance, Range, Radius, Wetness; public FireDelivery Delivery; public bool Magic; public TargetSet Watered;
            public Vector3 CellStart, CellVelocity; public int CellIndex; public float CellDistance; }
        // The flight grid: chords of Cell seconds, at most MaxCells of them (~1.5 s of flight).
        public const float Cell=.008f; public const int MaxCells=188;
        static Vector3 CellEnd(Vector3 start,Vector3 velocity)=>start+velocity*Cell+Gravity*(.5f*Cell*Cell);
        // Passing: goddess water flew through this target (Tree) and goes on; only that target takes it. Otherwise the packet
        // ends here (a splash, or a solid target). Watered: the targets this packet already watered on its way (PassesThrough),
        // which take no second share from its splash.
        public struct Impact { public Vector3 Point, Normal; public float Amount, Radius, Wetness; public int Tree; public FireDelivery Delivery; public bool Magic; public bool Passing; public TargetSet Watered; }
        public readonly Packet[] Packets = new Packet[256];
        public int Count { get; private set; }
        int pattern;
        public static readonly Vector3 Gravity = new Vector3(0,-9.81f,0);

        // Owner 2026-12-03 (LoopSpec §3.2): goddess water is not stopped by trees or sheep. The palm aims at the ground, and
        // every packet of the palm's magic Foam and the Rain Fan flies through the trees and sheep on its way: each one it
        // crosses takes that packet's water once (an Impact with Passing), and the packet lands on the board, where its splash
        // waters everything in reach that it has not watered yet. Bolts, orbs, tools and towers keep their solid targets.
        public static bool PassesThrough(FireDelivery delivery,bool magic)=>magic && (delivery==FireDelivery.Foam || delivery==FireDelivery.Fan);
        // The visible shape a pass-through target is crossed at, in arena units: an upright core cylinder from just under the
        // board (Base.y - CoreSink) up to CoreTop over Base (a trunk; a sheep's wool and flames), and an optional ellipsoid
        // shell from ShellLow to ShellTop over Base (a crown). Zero radii: nothing to cross (a burnt or dug tree, a sheep in a
        // hand or off the board). Through false: a solid target as before, its sphere stops the water (cabins, towers).
        public struct Body { public bool Through; public Vector3 Base; public float CoreRadius, CoreTop, ShellRadius, ShellLow, ShellTop; }
        public const float CoreSink=.1f;
        // Indexed like the targets. Shorter than the targets (empty by default: the camp, tests, the legacy flow): every
        // target past its end is solid. FireRescueGame sets it each frame (EmberdeepPalmAim.Bodies).
        public Body[] Bodies = Array.Empty<Body>();
        // The board's ground (heights, 2026-12-05): water lands on the top of the tile under it (EmberdeepHexBoard.LiftAt).
        // Null or an empty board (the camp, tests, the legacy flow): the flat board top at arena y 0, as before.
        public EmberdeepHexBoard Ground;
        // Up to Capacity targets one packet has watered; a target index past that never lets water through (stays solid).
        public struct TargetSet
        {
            public const int Capacity=128;
            public ulong Low, High;
            public bool Has(int i)=>i>=0 && i<64?((Low>>i)&1UL)!=0:i>=64 && i<Capacity && ((High>>(i-64))&1UL)!=0;
            public void Add(int i){if(i>=0 && i<64)Low|=1UL<<i;else if(i>=64 && i<Capacity)High|=1UL<<(i-64);}
            public bool Any=>(Low|High)!=0;
        }
        static bool Passable(Body[] bodies,int i)=>bodies!=null && i>=0 && i<bodies.Length && i<TargetSet.Capacity && bodies[i].Through;
        public void Clear() => Count=0;

        // Solid-target aim (the legacy tools, bolts and orbs): the first water sphere the mouse ray meets, else a plane .7 up.
        public static Vector3 MouseTarget(Ray ray,Transform arena,Vector3[] targets)
        {
            float nearest=float.PositiveInfinity;Vector3 target=default;
            foreach(var center in targets)
            {
                var offset=ray.origin-center;float b=Vector3.Dot(offset,ray.direction);
                float d=b*b-offset.sqrMagnitude+.038f*.038f;if(d<0)continue;
                float t=-b-Mathf.Sqrt(d);if(t<0 || t>=nearest)continue;
                nearest=t;target=center;
            }
            if(!float.IsPositiveInfinity(nearest))return target;
            var plane=new Plane(arena.up,arena.TransformPoint(Vector3.up*.7f));
            return plane.Raycast(ray,out float distance)?ray.GetPoint(distance):ray.GetPoint(1);
        }
        // Goddess water's desktop aim, as the palm ray (owner 2026-12-03): where the mouse ray meets the board top (arena
        // y 0). Trees, sheep and their water spheres never catch it. A ray that never meets the board: 1 m along it.
        public static Vector3 MouseGround(Ray ray,Transform arena,EmberdeepHexBoard board=null)
        {
            return EmberdeepHexBoard.RayToGround(ray,arena,board,out float distance) && distance>0?ray.GetPoint(distance):ray.GetPoint(1);
        }

        public static Vector3 AimVelocity(Vector3 from, Vector3 to, float speed)
        {
            var delta=to-from;var horizontal=Vector3.ProjectOnPlane(delta,Vector3.up);float x=horizontal.magnitude;
            float square=speed*speed, discriminant=square*square-9.81f*(9.81f*x*x+2*delta.y*square);
            if(x<.001f || discriminant<0)return delta.normalized*speed;
            float angle=Mathf.Atan((square-Mathf.Sqrt(discriminant))/(9.81f*x));
            return (horizontal/x*Mathf.Cos(angle)+Vector3.up*Mathf.Sin(angle))*speed;
        }
        // Solve the trajectory and the rotating physical muzzle together. Repeatedly
        // aiming from a previous muzzle position oscillates when a long barrel is
        // close to its target; solving flight time avoids that fixed-point failure.
        public static Vector3 AimFromGrip(Vector3 grip,Vector3 target,float speed,Vector3 muzzleOffset)
        {
            var delta=target-grip;var flat=Vector3.ProjectOnPlane(delta,Vector3.up);
            float horizontal=flat.magnitude;
            if(speed<=0 || float.IsNaN(speed) || float.IsInfinity(speed) || horizontal<Mathf.Abs(muzzleOffset.x))
                return AimVelocity(grip,target,speed);
            float forwardDistance=Mathf.Sqrt(Mathf.Max(0,horizontal*horizontal-muzzleOffset.x*muzzleOffset.x));
            var flatDirection=horizontal>.00001f?flat/horizontal:Vector3.forward;
            if(Mathf.Abs(muzzleOffset.x)>.00001f)
                flatDirection=Quaternion.AngleAxis(-Mathf.Atan2(muzzleOffset.x,forwardDistance)*Mathf.Rad2Deg,Vector3.up)*flatDirection;

            // In the barrel's vertical plane, target + gravity compensation is
            // a rotated vector (muzzle forward + speed*time, muzzle up).
            float low=0,previous=FlightEquation(0,forwardDistance,delta.y,speed,muzzleOffset);
            float flight=0;bool found=Mathf.Abs(previous)<.0000001f;
            for(int sample=1;sample<=150 && !found;sample++)
            {
                float high=sample*.01f;
                float value=FlightEquation(high,forwardDistance,delta.y,speed,muzzleOffset);
                if((previous>0 && value<=0) || (previous<0 && value>=0))
                {
                    for(int iteration=0;iteration<22;iteration++)
                    {
                        float middle=(low+high)*.5f;
                        float atMiddle=FlightEquation(middle,forwardDistance,delta.y,speed,muzzleOffset);
                        if((previous>0 && atMiddle>0) || (previous<0 && atMiddle<0)){low=middle;previous=atMiddle;}
                        else high=middle;
                    }
                    flight=(low+high)*.5f;found=true;
                }
                else{low=high;previous=value;}
            }
            if(!found)return AimVelocity(grip,target,speed);
            float elevation=Mathf.Atan2(delta.y+4.905f*flight*flight,forwardDistance)
                -Mathf.Atan2(muzzleOffset.y,muzzleOffset.z+speed*flight);
            return (flatDirection*Mathf.Cos(elevation)+Vector3.up*Mathf.Sin(elevation))*speed;
        }
        static float FlightEquation(float time,float horizontal,float vertical,float speed,Vector3 offset)
        {
            float lifted=vertical+4.905f*time*time,travel=offset.z+speed*time;
            return horizontal*horizontal+lifted*lifted-travel*travel-offset.y*offset.y;
        }
        public void Step(float dt,Vector3 origin,Vector3 velocity,float amount,float range,Transform arena,Vector3[] targets,Action<Impact> impact,float radius=.82f,float wetness=1,float spread=0,FireDelivery delivery=FireDelivery.Pulse,bool magic=false)
        {
            dt=Mathf.Clamp(dt,0,.1f);
            for(int i=Count-1;i>=0;i--)if(!Advance(ref Packets[i],dt,arena,targets,Bodies,impact,Ground))Packets[i]=Packets[--Count];
            Emit(dt,origin,velocity,amount,range,arena,targets,impact,radius,wetness,spread,delivery,magic);
        }
        // Adds new packets without advancing the existing ones, so several
        // sources can share one jet in a frame after a single Step.
        // front, ahead, lanes: a fanned emission's launch points (Lane); 0, 0, 5 is the old single-point fan.
        public void Emit(float dt,Vector3 origin,Vector3 velocity,float amount,float range,Transform arena,Vector3[] targets,Action<Impact> impact,float radius=.82f,float wetness=1,float spread=0,FireDelivery delivery=FireDelivery.Pulse,bool magic=false,float front=0,float ahead=0,int lanes=5)
        {
            dt=Mathf.Clamp(dt,0,.1f);
            if(amount<=0 || dt<=0)return;
            int n=Mathf.Min(delivery==FireDelivery.Charge?1:Mathf.CeilToInt(dt*160),Packets.Length-Count);
            for(int i=0;i<n;i++)
            {
                int count=Mathf.Max(1,lanes);
                Lane(pattern++%count,count,origin,velocity,spread,front,ahead,out var start,out var v);
                var packet=new Packet{Position=start,Velocity=v,Amount=amount/n,Range=range,Radius=radius,Wetness=wetness,Delivery=delivery,Magic=magic,CellStart=start,CellVelocity=v};
                if(Advance(ref packet,dt*(i+.5f)/n,arena,targets,Bodies,impact,Ground))Packets[Count++]=packet;
            }
        }
        // One lane of a fanned emission (the Rain Fan): lanes evenly across +-spread degrees about the aim's up, launched
        // from points front (m) wide across the aim and ahead (m) along it, so each lane is its own stream starting in the air
        // (2026-12-06). One lane: straight on, from origin + ahead.
        public static void Lane(int lane,int lanes,Vector3 origin,Vector3 velocity,float spread,float front,float ahead,out Vector3 start,out Vector3 v)
        {
            var forward=velocity.normalized;var side=Vector3.Cross(forward,Vector3.up).normalized;var axis=Vector3.Cross(side,forward).normalized;
            float u=lanes>1?lane/(float)(lanes-1)*2-1:0;
            // A positive turn about axis swings forward toward Cross(axis, forward): each lane starts on the side it heads to
            // (offsetting along side instead crossed the streams over and narrowed the fan).
            v=Quaternion.AngleAxis(u*spread,axis)*velocity;start=origin+forward*ahead+Vector3.Cross(axis,forward).normalized*(u*front*.5f);
        }
        // An aimed fan (the desktop key, the level bot): the centre lane leaves from origin + ahead along its own launch, so
        // solve the launch from there and hand Lane the origin that puts its centre lane exactly there (an aim from origin
        // itself overshoots by ahead).
        public static Vector3 AimFanFrom(Vector3 origin,Vector3 target,float speed,float ahead,out Vector3 velocity)
        {
            var first=AimVelocity(origin,target,speed);var centre=origin+first.normalized*ahead;
            velocity=AimVelocity(centre,target,speed);return centre-velocity.normalized*ahead;
        }
        static bool Advance(ref Packet packet,float dt,Transform arena,Vector3[] targets,Body[] bodies,Action<Impact> callback,EmberdeepHexBoard ground)
        {
            if(!PassesThrough(packet.Delivery,packet.Magic))bodies=null;
            while(dt>0)
            {
                if(packet.CellIndex>=MaxCells)return false;
                // This frame's share of the current chord: s0..s1 of it (Predict tests whole chords, the same ones).
                float cellTime=packet.CellIndex*Cell,s0=Mathf.Clamp01((packet.Age-cellTime)/Cell);
                float used=Mathf.Min(dt,(1-s0)*Cell);dt-=used;
                float s1=Mathf.Clamp01(s0+used/Cell);
                var a=packet.CellStart;var b=CellEnd(a,packet.CellVelocity);float length=Vector3.Distance(a,b);
                if(packet.CellDistance+length>packet.Range)return false;
                bool landed=Segment(a,b,arena,targets,bodies,out var hit,out float end,s0,s1,ground);
                if(bodies!=null)Cross(a,b,arena,targets,bodies,landed?end:s1,ref packet,callback);
                if(landed)
                { hit.Amount=packet.Amount;hit.Radius=packet.Radius;hit.Wetness=packet.Wetness;hit.Delivery=packet.Delivery;hit.Magic=packet.Magic;hit.Watered=packet.Watered;callback?.Invoke(hit);return false; }
                if(s1>=1-1e-5f)
                {
                    packet.CellStart=b;packet.CellVelocity+=Gravity*Cell;packet.CellDistance+=length;packet.CellIndex++;
                    packet.Age=packet.CellIndex*Cell;s1=0;
                }
                else packet.Age=cellTime+s1*Cell;
                float tau=packet.Age-packet.CellIndex*Cell;
                packet.Position=packet.CellStart+packet.CellVelocity*tau+Gravity*(.5f*tau*tau);packet.Velocity=packet.CellVelocity+Gravity*tau;
                packet.Distance=packet.CellDistance+length*Mathf.Clamp01(tau/Cell);
            }
            return true;
        }
        // Every pass-through target the step crosses before end (its solid hit, as a fraction of the step) that the packet
        // has not watered yet: one Passing impact each, in step order.
        static void Cross(Vector3 from,Vector3 to,Transform arena,Vector3[] targets,Body[] bodies,float end,ref Packet packet,Action<Impact> callback)
        {
            var p=arena.InverseTransformPoint(from);var d=arena.InverseTransformPoint(to)-p;
            while(true)
            {
                int first=-1;float at=float.MaxValue;
                for(int i=0;i<Mathf.Min(bodies.Length,targets.Length);i++)
                    if(Passable(bodies,i) && !packet.Watered.Has(i) && Enter(p,d,end,bodies[i],out float u) && u<at){at=u;first=i;}
                if(first<0)return;
                var point=p+d*at;var b=bodies[first];
                var hit=new Impact{Point=arena.TransformPoint(point),Normal=arena.TransformDirection(Outward(point,b)).normalized,Amount=packet.Amount,Radius=packet.Radius,
                    Wetness=packet.Wetness,Tree=first,Delivery=packet.Delivery,Magic=packet.Magic,Passing=true,Watered=packet.Watered};
                packet.Watered.Add(first);
                callback?.Invoke(hit);
            }
        }
        // The solid-flight prediction (tools, bolts, orbs; and goddess water while no bodies are set).
        public static bool Predict(Vector3 from,Vector3 velocity,float range,Transform arena,Vector3[] targets,out Impact hit,EmberdeepHexBoard ground=null)=>
            Predict(from,velocity,range,arena,targets,out hit,null,null,ground);
        // Goddess water with bodies (PassesThrough): crossed gets every target the flight passes through on its way, in order;
        // hit is where it lands (the board, a cabin or a tower), its Watered the same set. The same flight as the jet's
        // packets (Advance). False: it lands nowhere in range (crossed still lists what it passed).
        public static bool Predict(Vector3 from,Vector3 velocity,float range,Transform arena,Vector3[] targets,out Impact hit,Body[] bodies,List<int> crossed,EmberdeepHexBoard ground=null)
        {
            float distance=0;hit=default;crossed?.Clear();var watered=new TargetSet();
            for(int i=0;i<MaxCells;i++)
            {
                var next=CellEnd(from,velocity);distance+=Vector3.Distance(from,next);
                if(distance>range)return false;
                bool landed=Segment(from,next,arena,targets,bodies,out hit,out float end,0,1,ground);
                if(bodies!=null)
                {
                    var p=arena.InverseTransformPoint(from);var d=arena.InverseTransformPoint(next)-p;
                    while(true)
                    {
                        int first=-1;float at=float.MaxValue;
                        for(int t=0;t<Mathf.Min(bodies.Length,targets.Length);t++)
                            if(Passable(bodies,t) && !watered.Has(t) && Enter(p,d,landed?end:1,bodies[t],out float u) && u<at){at=u;first=t;}
                        if(first<0)break;
                        watered.Add(first);crossed?.Add(first);
                    }
                }
                if(landed){hit.Watered=watered;return true;}
                from=next;velocity+=Gravity*Cell;
            }
            return false;
        }
        // The first solid surface on the chord between s0 and s1 (fractions of it): a water sphere (pass-through targets
        // excluded) or the board. end: the fraction of the chord the water reaches (the hit).
        static bool Segment(Vector3 from,Vector3 to,Transform arena,Vector3[] targets,Body[] bodies,out Impact hit,out float end,float s0,float s1,EmberdeepHexBoard ground)
        {
            hit=default;float best=2;var delta=to-from;float a=delta.sqrMagnitude;end=s1;
            if(a<1e-12f)return false;
            for(int i=0;i<targets.Length;i++)
            {
                if(Passable(bodies,i))continue;
                var offset=from-targets[i];float b=Vector3.Dot(offset,delta),c=offset.sqrMagnitude-.038f*.038f;
                float discriminant=b*b-a*c;if(discriminant<0)continue;
                float t=c<=0?0:(-b-Mathf.Sqrt(discriminant))/a;
                if(t<s0 || t>s1 || t>=best)continue;
                best=t;hit.Point=from+delta*t;hit.Normal=(hit.Point-targets[i]).normalized;hit.Tree=i;
            }
            var p=arena.InverseTransformPoint(from);var q=arena.InverseTransformPoint(to);
            if(GroundCrossing(p,q,ground,out float tg))
            {
                float t=tg;var point=Vector3.Lerp(p,q,t);
                if(t>=s0 && t<=s1 && t<best && Mathf.Abs(point.x)<=5.5f && point.z>=-.5f && point.z<=12.5f)
                { best=t;hit.Point=Vector3.Lerp(from,to,t);hit.Normal=arena.up;hit.Tree=-1; }
            }
            if(best<=s1){end=best;return true;}
            return false;
        }
        // Where the chord p -> q (arena space) first goes under the ground, as a fraction of it: the plane y 0 without a
        // board; with one, the tile tops (stepped: a chord meeting a step's side lands there). The chord must start above
        // the ground. Chords wholly over the board's highest tile skip the search.
        public static bool GroundCrossing(Vector3 p,Vector3 q,EmberdeepHexBoard ground,out float t)
        {
            t=0;
            if(ground==null || ground.Tiles.Length==0)
            {
                if(!(p.y>=0 && q.y<=0))return false;
                t=p.y-q.y>1e-9f?p.y/(p.y-q.y):0;return true;
            }
            if(Mathf.Min(p.y,q.y)>ground.MaxLift)return false;
            float Above(float s){var x=Vector3.LerpUnclamped(p,q,s);return x.y-ground.LiftAt(x.x,x.z);}
            float f0=Above(0);if(f0<0)return false;
            const int Samples=4;float prev=0;
            for(int k=1;k<=Samples;k++)
            {
                float s=k/(float)Samples;
                if(Above(s)>0){prev=s;continue;}
                float lo=prev,hi=s;
                for(int i=0;i<10;i++){float mid=(lo+hi)*.5f;if(Above(mid)>0)lo=mid;else hi=mid;}
                t=hi;return true;
            }
            return false;
        }
        // Segment p + d*u, u in [0, end] (arena units), against a body's core cylinder and crown shell: the first u inside.
        public static bool Enter(Vector3 p,Vector3 d,float end,in Body body,out float u)
        {
            u=float.MaxValue;var o=p-body.Base;
            if(body.CoreRadius>0 && Cylinder(o,d,end,body.CoreRadius,-CoreSink,body.CoreTop,out float c))u=c;
            if(body.ShellRadius>0 && body.ShellTop>body.ShellLow)
            {
                float half=(body.ShellTop-body.ShellLow)*.5f;var centre=new Vector3(0,body.ShellLow+half,0);
                var q=new Vector3((o.x-centre.x)/body.ShellRadius,(o.y-centre.y)/half,(o.z-centre.z)/body.ShellRadius);
                var e=new Vector3(d.x/body.ShellRadius,d.y/half,d.z/body.ShellRadius);
                float A=Vector3.Dot(e,e),B=Vector3.Dot(q,e),C=Vector3.Dot(q,q)-1,disc=B*B-A*C;
                if(C<=0)u=0;
                else if(A>1e-12f && disc>=0)
                {
                    float t=(-B-Mathf.Sqrt(disc))/A;
                    if(t>=0 && t<=end && t<u)u=t;
                }
            }
            return u<=end;
        }
        static bool Cylinder(Vector3 o,Vector3 d,float end,float radius,float low,float high,out float u)
        {
            u=float.MaxValue;float t0=0,t1=end;
            if(Mathf.Abs(d.y)<1e-9f){if(o.y<low || o.y>high)return false;}
            else
            {
                float a=(low-o.y)/d.y,b=(high-o.y)/d.y;if(a>b){var s=a;a=b;b=s;}
                t0=Mathf.Max(t0,a);t1=Mathf.Min(t1,b);if(t0>t1)return false;
            }
            float A=d.x*d.x+d.z*d.z,B=o.x*d.x+o.z*d.z,C=o.x*o.x+o.z*o.z-radius*radius;
            if(A<1e-12f){if(C>0)return false;}
            else
            {
                float disc=B*B-A*C;if(disc<0)return false;float root=Mathf.Sqrt(disc);
                t0=Mathf.Max(t0,(-B-root)/A);t1=Mathf.Min(t1,(-B+root)/A);if(t0>t1)return false;
            }
            u=t0;return true;
        }
        static Vector3 Outward(Vector3 point,in Body body)
        {
            var r=point-body.Base;r.y=body.ShellRadius>0 && r.y>body.ShellLow?(r.y-(body.ShellLow+body.ShellTop)*.5f)*.5f:0;
            return r.sqrMagnitude>1e-8f?r:Vector3.up;
        }
    }
}
