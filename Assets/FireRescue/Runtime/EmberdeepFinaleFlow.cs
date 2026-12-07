using System.Collections.Generic;
using UnityEngine;

namespace FireRescue
{
    // LoopSpec §9 finale (owner item 11, 2026-12-03: "an end celebration scene, with the spirit and VO, for beating all the
    // levels"; decided: in the camp, at night). Pure steps; EmberdeepCamp.Finale.cs plays them (night look, spirit, flock,
    // sign).
    // - Dusk: the night falls; then the spirit drifts in (Arrive) and settles before its first word.
    // - Talk: the end.* lines in order, each once the spirit is quiet (a line's PauseAfter included). The saved flock gathers
    //   round the campfire as end.sheep starts. SKIP shows once the first line has been said.
    // - Roll: RollDelay after the last line the credits open (FOREST SAVED) and the spirit leaves.
    // A line with no recording still plays (draft timing, EmberdeepSpiritLine.Drafted), so the finale always finishes on
    // its own. Timers run on live time only (camp placed and tracked), as the spirit's own clock does.
    public sealed class EmberdeepFinaleFlow
    {
        public enum Step { Off, Dusk, Arrive, Talk, Roll }
        public const float DuskSeconds=2.4f,ArriveSeconds=EmberdeepForestSpirit.ArriveSeconds+.5f,RollDelay=.5f;
        // end.sheep: the flock gathers as it starts.
        public const int GatherLine=1;
        readonly EmberdeepSpiritLine[] lines;
        public EmberdeepFinaleFlow(EmberdeepSpiritLine[] script=null){lines=script??EmberdeepSpiritLines.Finale;}
        public IReadOnlyList<EmberdeepSpiritLine> Lines=>lines;
        public Step Current {get;private set;}
        public bool Active=>Current!=Step.Off;
        public float StepTime {get;private set;}
        public int LinesStarted {get;private set;}
        public bool Skipped {get;private set;}
        // The step entered on the last Tick (or Begin / Skip), until the next Tick: Arrive = the spirit appears, Roll = the
        // credits open.
        public Step Entered {get;private set;}
        public bool FirstLineSaid {get;private set;}
        public bool SkipShown=>Current==Step.Talk && FirstLineSaid;
        public bool Gathered=>Skipped || Current==Step.Roll || LinesStarted>GatherLine;
        public bool Rolling=>Current==Step.Roll;

        public void Begin(){Current=Entered=Step.Dusk;StepTime=0;LinesStarted=0;Skipped=FirstLineSaid=false;}
        public void Stop(){Current=Entered=Step.Off;StepTime=0;}
        // SKIP: straight to the credits (the caller silences the spirit and sends it off).
        public bool Skip()
        {
            if(!SkipShown)return false;
            Skipped=true;Enter(Step.Roll);return true;
        }
        // One frame. speaking: a line is being said; busy: speaking or in the pause after it. Returns the line to start now.
        public EmberdeepSpiritLine Tick(float dt,bool speaking,bool busy)
        {
            Entered=Step.Off;
            if(!Active)return null;
            if(!(dt>=0) || float.IsInfinity(dt))dt=0;
            StepTime+=dt;
            if(LinesStarted>0 && (LinesStarted>1 || !speaking))FirstLineSaid=true;
            switch(Current)
            {
                case Step.Dusk:if(StepTime>=DuskSeconds)Enter(Step.Arrive);break;
                case Step.Arrive:if(StepTime>=ArriveSeconds)Enter(Step.Talk);break;
                case Step.Talk:
                    if(busy){StepTime=0;break;}
                    if(LinesStarted<lines.Length){StepTime=0;return lines[LinesStarted++];}
                    if(StepTime>=RollDelay)Enter(Step.Roll);
                    break;
            }
            return null;
        }
        void Enter(Step step){Current=Entered=step;StepTime=0;}

        // ---- The gathered flock (EmberdeepFinaleFlock: where each sheep may wander) -----------------------------------
        public const int MinFlock=3;
        public static int MaxFlock=>EmberdeepFinaleFlock.Patches.Length;
        // The run's saved sheep, capped to the patches, at least a few (a desktop jump or a flockless run still gets a flock).
        public static int FlockSize(int saved)=>Mathf.Clamp(saved,MinFlock,MaxFlock);
    }

    // The finale's flock wanders the camp (owner item 5, 2026-12-05: "scatter the sheep around the camp a bit, have them
    // wandering around; right now they are overlapping a bit"; was 8 fixed spots, the front four ~.3 apart). Pure, island
    // units (EmberdeepCamp.CampKit space: x right, z away from the player); EmberdeepCampPlay moves the gathered flock by it
    // and EmberdeepCampFinaleView turns and dances each sheep by it.
    // - The camp, measured 2026-12-05 on the kit's meshes (a 5 cm raster of everything below a sheep's height): Props =
    //   each prop's footprint as a convex outline, Discs = the sapling's crown and the two stumps at the back, Ground = the
    //   flat moss (and the path's stones) inside the rim's rocks, flowers and mounds, Holes = flower clumps inside it.
    //   The outlines hug the raster from outside and the ground from inside (never more room than the raster has).
    // - A sheep is its body seen from above: a capsule along its heading (nose .262, tail .235, half-width .167 island
    //   units at the biggest sheep size, EmberdeepSheepView), and four hooves. A pose is Clear when the body keeps
    //   PropMargin off every prop and the centre and hooves stand on the ground. Two bodies keep Gap apart.
    // - Each sheep has its own patch (Patches, a capsule A-B with a radius), nearest the player first: the first two on the
    //   strip between the front log and the island's edge (the only ground in a seated arm's reach: the edge is ~.55 m
    //   ahead, the log leaves a lane where a sheep stands side-on and cannot turn round, so these two shuffle along it), the
    //   others round the open clearing behind the fire, by the tent and toward the trees. A small flock (3) is the two at
    //   the front and one just behind the fire.
    // - In its patch a sheep grazes (EmberdeepSheepView dips its head while it stands), turns on the spot toward a new spot
    //   and walks there, sometimes looks round, sometimes does a little jig. A goal is only taken when the turn to it and
    //   the straight path to it are clear; one it cannot turn to (the lane) it reaches by shuffling back a little.
    // - Every step and turn is checked: Clear, inside the patch (with slack) and Gap from every other body (a dancing
    //   sheep counts with its sway), or it is not taken and the sheep rests and picks again. So no two ever overlap and none
    //   walks through a prop or off the moss, whatever the frame rate.
    // - Gather: the flock pops in at the patch starts (EmberdeepCampFinaleView), dances for DanceSeconds (plus a stagger),
    //   then wanders off one by one. A pat stops a walking sheep for PetPause.
    public sealed class EmberdeepFinaleFlock
    {
        public readonly struct Patch
        {
            public readonly string Where;public readonly Vector2 A,B,Start;public readonly float Radius,Yaw;
            public Patch(string where,Vector2 a,Vector2 b,float radius,Vector2 start,float yaw){Where=where;A=a;B=b;Radius=radius;Start=start;Yaw=yaw;}
            // How far p is outside the patch (negative: inside).
            public float Outside(Vector2 p)=>Vector2.Distance(p,ClosestOnSegment(p,A,B))-Radius;
        }
        // Yaw: EmberdeepSheepView's (0 faces the player, -z; 90 faces -x).
        public static readonly Patch[] Patches=
        {
            new("front strip, left",new(-.5f,-2.6f),new(-.36f,-2.6f),.01f,new(-.42f,-2.6f),90),
            new("front strip, right",new(.15f,-2.6f),new(.3f,-2.6f),.006f,new(.22f,-2.6f),-90),
            new("behind the fire",new(.22f,-.82f),new(.18f,-.65f),.18f,new(.2f,-.75f),-25),
            new("tent clearing",new(-.4f,-.42f),new(-.2f,-.52f),.15f,new(-.3f,-.48f),35),
            new("by the side log",new(.55f,-.5f),new(.75f,-.3f),.12f,new(.6f,-.45f),-45),
            new("meadow, middle",new(-.05f,-.1f),new(.15f,-.2f),.18f,new(.05f,-.15f),-10),
            new("meadow, left",new(-1f,.05f),new(-.95f,-.2f),.1f,new(-1f,0),20),
            new("meadow, right",new(.95f,.1f),new(1.35f,.1f),.05f,new(1.1f,.1f),-70),
        };
        public static readonly (string Name,Vector2[] Outline)[] Props=
        {
            ("Tent",new Vector2[]{new(-1.916f,-1.755f),new(-1.814f,-1.857f),new(-1.253f,-2.214f),new(-1.049f,-2.316f),new(-.794f,-2.367f),new(-.539f,-2.316f),new(-.131f,-1.653f),new(-.029f,-1.194f),new(-.131f,-1.041f),new(-.947f,-.531f),new(-1.457f,-.531f),new(-1.559f,-.633f),new(-1.916f,-1.194f),new(-1.967f,-1.551f)}),
            ("Campfire",new Vector2[]{new(.18f,-1.655f),new(.338f,-1.866f),new(.653f,-1.918f),new(.863f,-1.76f),new(.915f,-1.603f),new(.915f,-1.498f),new(.863f,-1.341f),new(.653f,-1.183f),new(.39f,-1.183f),new(.18f,-1.393f)}),
            ("Front log",new Vector2[]{new(-.45f,-2.4f),new(.6f,-2.4f),new(.6f,-2.05f),new(-.45f,-2.05f)}),
            ("Side log",new Vector2[]{new(.75f,-.95f),new(.95f,-1.35f),new(1.25f,-1.95f),new(1.45f,-1.95f),new(1.6f,-1.85f),new(1.6f,-1.7f),new(1.1f,-.75f),new(.95f,-.75f),new(.75f,-.85f)}),
            ("Crate",new Vector2[]{new(1.369f,-1.309f),new(1.424f,-1.472f),new(1.751f,-1.472f),new(1.969f,-1.363f),new(2.023f,-1.309f),new(2.023f,-1.145f),new(1.969f,-.982f),new(1.86f,-.927f),new(1.642f,-.982f),new(1.369f,-1.091f)}),
            ("Rock",new Vector2[]{new(.973f,-.502f),new(1.291f,-.766f),new(1.45f,-.82f),new(1.715f,-.661f),new(1.821f,-.502f),new(1.821f,-.396f),new(1.768f,-.342f),new(1.45f,-.183f),new(1.185f,-.183f),new(.973f,-.396f)}),
            ("Fern",new Vector2[]{new(-1.919f,-.249f),new(-1.762f,-.46f),new(-1.5f,-.617f),new(-1.447f,-.617f),new(-1.29f,-.46f),new(-1.237f,-.249f),new(-1.237f,-.144f),new(-1.342f,.013f),new(-1.552f,.118f),new(-1.815f,.066f)}),
            ("Sapling trunk",new Vector2[]{new(1.05f,-2.4f),new(1.25f,-2.4f),new(1.25f,-2.3f),new(1.05f,-2.3f)}),
        };
        public static readonly (string Name,Vector2 At,float Radius)[] Discs=
        {
            ("Sapling crown",new Vector2(1.15f,-2.35f),.27f),("Stump left",new Vector2(-.52f,.02f),.15f),("Stump right",new Vector2(.5f,.02f),.16f),
        };
        public static readonly Vector2[] Ground=
        {
            new(-1.95f,-.2f),new(-1.85f,-.1f),new(-1.8f,.2f),new(-1.7f,.25f),new(1.9f,.25f),new(1.9f,.05f),new(1.75f,0),new(1.75f,-.35f),new(1.85f,-.35f),new(1.9f,-.75f),
            new(1.8f,-.85f),new(1.8f,-1f),new(1.9f,-1.05f),new(1.95f,-1.25f),new(1.9f,-1.35f),new(1.7f,-1.4f),new(1.7f,-1.65f),new(1.9f,-1.8f),new(1.75f,-1.9f),new(1.7f,-1.75f),
            new(1.55f,-1.75f),new(1.5f,-1.9f),new(1.2f,-1.9f),new(1.05f,-2.1f),new(.8f,-2.05f),new(.8f,-2.15f),new(.7f,-2.15f),new(.65f,-2.25f),new(.68f,-2.5f),new(.66f,-2.56f),
            new(.58f,-2.62f),new(.45f,-2.67f),new(.07f,-2.73f),new(.05f,-2.68f),new(-.25f,-2.68f),new(-.27f,-2.73f),new(-.68f,-2.73f),new(-.78f,-2.66f),new(-.85f,-2.55f),new(-.9f,-2.25f),
            new(-1.1f,-2.25f),new(-1.1f,-2.15f),new(-1.35f,-2.05f),new(-1.4f,-1.95f),new(-1.6f,-1.95f),new(-1.6f,-1.85f),new(-1.95f,-1.6f),new(-1.85f,-1.25f),new(-1.75f,-1.2f),new(-1.8f,-.75f),
            new(-1.95f,-.7f),
        };
        public static readonly (Vector2 At,float Radius)[] Holes={(new Vector2(-.72f,-2.46f),.13f),(new Vector2(.12f,.12f),.05f),(new Vector2(-.77f,-.33f),.05f)};
        public const float Nose=.262f,Tail=.235f,HalfWidth=.167f,HoofSide=.086f,HoofFront=.094f,HoofBack=.0975f;
        public const float PropMargin=.015f,Gap=.03f;
        // Island units per second (an island unit is 27 cm at camp scale): an amble, a body length in ~3 s.
        public const float WalkSpeed=.16f,BackSpeed=.08f,TurnDegrees=140,ArriveDistance=.03f,MinHop=.06f,MaxBack=.2f,FacingSlack=12;
        // A turn on the spot is checked every SweepStep degrees when it is picked, and every frame (2-3 degrees) as it turns.
        public const float SweepStep=6;
        public const float DanceSeconds=4f,JigSeconds=1.8f,JigChance=.22f,JigSway=16,PetPause=2.6f,WalkLimit=8,TurnLimit=4;
        public const float GrazeMin=2.2f,GrazeMax=6.5f,BlockedMin=.7f,BlockedMax=1.6f,CrowdDistance=.45f;
        public enum Mode { Dance, Graze, Walk, Turn, Jig }

        readonly System.Random random;
        public int Count {get;}
        public readonly Vector2[] Position;
        public readonly float[] Yaw;
        public readonly Mode[] State;
        // Dance sway (degrees) each sheep has room for at its start (EmberdeepCampFinaleView sways the gather dance by it).
        public readonly float[] Sway;
        readonly float[] timer,target,walkFor,turnSign;
        readonly Vector2[] goal;
        readonly bool[] backing,stepping;
        public float Clock {get;private set;}
        public int Blocks {get;private set;}
        public EmberdeepFinaleFlock(int count,int seed=20261205)
        {
            Count=Mathf.Clamp(count,0,Patches.Length);random=new System.Random(seed);
            Position=new Vector2[Count];Yaw=new float[Count];State=new Mode[Count];Sway=new float[Count];
            timer=new float[Count];target=new float[Count];walkFor=new float[Count];turnSign=new float[Count];
            goal=new Vector2[Count];backing=new bool[Count];stepping=new bool[Count];
            for(int i=0;i<Count;i++){Position[i]=goal[i]=Patches[i].Start;Yaw[i]=Patches[i].Yaw;State[i]=Mode.Dance;timer[i]=DanceSeconds+Range(.2f,2.4f);}
            for(int i=0;i<Count;i++)
                Sway[i]=RoomToSway(i,JigSway+4)?JigSway:RoomToSway(i,10)?JigSway*.5f:0;
        }
        bool RoomToSway(int i,float degrees)=>Valid(i,Position[i],Yaw[i]-degrees) && Valid(i,Position[i],Yaw[i]+degrees);
        public Vector3 Island(int i)=>new(Position[i].x,0,Position[i].y);
        public static Vector2 Heading(float yaw){float r=yaw*Mathf.Deg2Rad;return new Vector2(-Mathf.Sin(r),-Mathf.Cos(r));}
        public static float YawOf(Vector2 d)=>Mathf.Atan2(-d.x,-d.y)*Mathf.Rad2Deg;
        // Stepping or turning this frame (legs move).
        public bool Moving(int i)=>stepping[i];
        public bool Backing(int i)=>stepping[i] && backing[i] && State[i]==Mode.Walk;
        // Island units per second along the way it went this frame (EmberdeepSheepView: legs and bounce while moving).
        public Vector2 Velocity(int i)=>!stepping[i]?Vector2.zero:Heading(Yaw[i])*(State[i]==Mode.Turn?.05f:backing[i]?-BackSpeed:WalkSpeed);
        public bool Dancing(int i)=>State[i]==Mode.Dance || State[i]==Mode.Jig;
        // A pat stops a walking or turning sheep (it stands and enjoys it); a dancing one keeps dancing.
        public void Pet(int i)
        {
            if(i<0 || i>=Count || Dancing(i))return;
            State[i]=Mode.Graze;timer[i]=Mathf.Max(timer[i],PetPause);stepping[i]=false;
        }

        // ---- The camp's geometry -----------------------------------------------------------------------------------
        // The body: a capsule from just behind the nose to just in front of the tail, HalfWidth round it.
        public static void Body(Vector2 at,float yaw,out Vector2 front,out Vector2 back)
        {var h=Heading(yaw);front=at+h*(Nose-HalfWidth);back=at-h*(Tail-HalfWidth);}
        public static Vector2 Hoof(Vector2 at,float yaw,int i)
        {var h=Heading(yaw);var side=new Vector2(-h.y,h.x);return at+h*(i<2?HoofFront:-HoofBack)+side*(i%2==0?HoofSide:-HoofSide);}
        public static bool OnGround(Vector2 p)
        {
            if(!Inside(Ground,p))return false;
            foreach(var hole in Holes)if(Vector2.Distance(p,hole.At)<hole.Radius)return false;
            return true;
        }
        // Each outline's bounding circle (a body farther than its reach from it cannot touch it).
        static readonly (Vector2 Centre,float Radius)[] propBounds=BoundProps();
        static (Vector2,float)[] BoundProps()
        {
            var bounds=new (Vector2,float)[Props.Length];
            for(int i=0;i<Props.Length;i++)
            {
                var outline=Props[i].Outline;var centre=Vector2.zero;foreach(var v in outline)centre+=v;centre/=outline.Length;
                float radius=0;foreach(var v in outline)radius=Mathf.Max(radius,Vector2.Distance(v,centre));
                bounds[i]=(centre,radius);
            }
            return bounds;
        }
        // Off every prop by PropMargin, centre and hooves on the ground.
        public static bool Clear(Vector2 at,float yaw)
        {
            if(!OnGround(at))return false;
            for(int k=0;k<4;k++)if(!OnGround(Hoof(at,yaw,k)))return false;
            Body(at,yaw,out var a,out var b);
            for(int i=0;i<Props.Length;i++)
            {
                // Every point of the body lies within Nose of its centre.
                if(Vector2.Distance(at,propBounds[i].Centre)>propBounds[i].Radius+Nose+PropMargin)continue;
                if(SegmentToConvex(a,b,Props[i].Outline)<HalfWidth+PropMargin)return false;
            }
            foreach(var disc in Discs)if(SegmentToPoint(disc.At,a,b)<HalfWidth+PropMargin+disc.Radius)return false;
            return true;
        }
        // Space between two bodies (negative: they overlap).
        public static float BodyGap(Vector2 p,float yaw,Vector2 q,float otherYaw)
        {
            Body(p,yaw,out var a,out var b);Body(q,otherYaw,out var c,out var d);
            return SegmentToSegment(a,b,c,d)-2*HalfWidth;
        }
        public bool InPatch(int i,Vector2 p,float slack=0)=>Patches[i].Outside(p)<=slack;
        // Closest pair of bodies right now (tests).
        public float ClosestGap()
        {
            float best=float.MaxValue;
            for(int i=0;i<Count;i++)for(int j=0;j<i;j++)best=Mathf.Min(best,BodyGap(Position[i],Yaw[i],Position[j],Yaw[j]));
            return best;
        }
        bool Valid(int i,Vector2 p,float yaw,float slack=.05f)
        {
            if(!InPatch(i,p,slack) || !Clear(p,yaw))return false;
            for(int j=0;j<Count;j++)
            {
                if(j==i)continue;
                // A dancing neighbour takes up its sway as well.
                float sway=Dancing(j)?(State[j]==Mode.Jig?JigSway:Sway[j]):0;
                if(Vector2.Distance(p,Position[j])>2*Nose+Gap)continue; // too far apart to touch, whichever way they face
                if(BodyGap(p,yaw,Position[j],Yaw[j])<Gap)return false;
                if(sway>0 && (BodyGap(p,yaw,Position[j],Yaw[j]-sway)<Gap || BodyGap(p,yaw,Position[j],Yaw[j]+sway)<Gap))return false;
            }
            return true;
        }

        // ---- A frame ------------------------------------------------------------------------------------------------
        public void Step(float dt)
        {
            if(!(dt>0) || float.IsInfinity(dt))return;
            dt=Mathf.Min(dt,.1f);Clock+=dt;
            bool picked=false; // one goal search a frame (each one checks a few hundred poses)
            for(int i=0;i<Count;i++)
            {
                stepping[i]=false;
                switch(State[i])
                {
                    case Mode.Dance:case Mode.Graze:case Mode.Jig:
                        timer[i]-=dt;
                        if(timer[i]<=0 && !picked){picked=true;Pick(i);}
                        break;
                    case Mode.Turn:TurnOnTheSpot(i,dt);break;
                    case Mode.Walk:Walk(i,dt);break;
                }
            }
        }
        void Pick(int i)
        {
            var patch=Patches[i];
            for(int tries=0;tries<10;tries++)
            {
                var p=Vector2.Lerp(patch.A,patch.B,(float)random.NextDouble())+InDisc(patch.Radius);
                var to=p-Position[i];float distance=to.magnitude;
                if(distance<MinHop || !InPatch(i,p) || Crowded(i,p))continue;
                float want=YawOf(to/distance);float sign=Sweep(i,want);bool back=false;
                if(sign==0)
                {
                    // It cannot turn round here (the lane): shuffle back a little instead.
                    if(Mathf.Abs(Mathf.DeltaAngle(Yaw[i]+180,want))>FacingSlack || distance>MaxBack || !PathClear(i,p,Yaw[i]))continue;
                    back=true;
                }
                else if(!PathClear(i,p,want))continue;
                goal[i]=p;State[i]=Mode.Walk;turnSign[i]=sign;walkFor[i]=0;backing[i]=back;return;
            }
            // Nowhere to go: look round (a turn on the spot), else wait.
            for(int tries=0;tries<4;tries++)
            {
                float want=Yaw[i]+(random.NextDouble()<.5?-1:1)*Range(20,70);float sign=Sweep(i,want);
                if(sign!=0){State[i]=Mode.Turn;target[i]=want;turnSign[i]=sign;walkFor[i]=0;return;}
            }
            Rest(i,BlockedMin,BlockedMax);
        }
        // The way to turn to want on the spot without touching anything (the short way first), 0 if neither.
        float Sweep(int i,float want)
        {
            float d=Mathf.DeltaAngle(Yaw[i],want);
            if(Mathf.Abs(d)<1)return 1;
            for(int k=0;k<2;k++)
            {
                float sign=(d>0)==(k==0)?1:-1;float span=sign==Mathf.Sign(d)?Mathf.Abs(d):360-Mathf.Abs(d);bool ok=true;
                for(float a=SweepStep;a<span+SweepStep && ok;a+=SweepStep)ok=Valid(i,Position[i],Yaw[i]+sign*Mathf.Min(a,span));
                if(ok)return sign;
            }
            return 0;
        }
        bool PathClear(int i,Vector2 to,float yaw)
        {
            int n=Mathf.Max(1,Mathf.CeilToInt(Vector2.Distance(to,Position[i])/.03f));
            for(int k=1;k<=n;k++)if(!Valid(i,Vector2.Lerp(Position[i],to,(float)k/n),yaw,0))return false;
            return true;
        }
        bool Crowded(int i,Vector2 p)
        {
            for(int j=0;j<Count;j++)if(j!=i && (Vector2.Distance(p,Position[j])<CrowdDistance || Vector2.Distance(p,goal[j])<CrowdDistance))return true;
            return false;
        }
        bool Turn(int i,float want,float dt)
        {
            float d=Mathf.DeltaAngle(Yaw[i],want);if(Mathf.Abs(d)<=.5f)return true;
            float left=turnSign[i]==Mathf.Sign(d)?Mathf.Abs(d):360-Mathf.Abs(d);
            float next=Yaw[i]+turnSign[i]*Mathf.Min(left,TurnDegrees*dt);
            if(!Valid(i,Position[i],next)){Blocked(i);return false;}
            Yaw[i]=Mathf.Repeat(next+180,360)-180;stepping[i]=true;return true;
        }
        void TurnOnTheSpot(int i,float dt)
        {
            walkFor[i]+=dt;
            if(Mathf.Abs(Mathf.DeltaAngle(Yaw[i],target[i]))<=.5f || walkFor[i]>TurnLimit){Rest(i,GrazeMin,GrazeMax);return;}
            Turn(i,target[i],dt);
        }
        void Walk(int i,float dt)
        {
            walkFor[i]+=dt;
            var to=goal[i]-Position[i];float distance=to.magnitude;
            if(walkFor[i]>WalkLimit){Blocked(i);return;}
            if(distance<=ArriveDistance){Arrive(i);return;}
            float want=YawOf(to/distance);
            if(backing[i])
            {
                // Shuffling back: the heading stays, the sheep backs straight along it.
                if(Mathf.Abs(Mathf.DeltaAngle(Yaw[i]+180,want))>FacingSlack+1){Rest(i,BlockedMin,BlockedMax);return;}
                Advance(i,to/distance,Mathf.Min(BackSpeed*dt,distance));return;
            }
            // Turn first, then walk straight to the goal (the path checked when it was picked).
            if(!Turn(i,want,dt))return;
            if(Mathf.Abs(Mathf.DeltaAngle(Yaw[i],want))>FacingSlack)return;
            Advance(i,to/distance,Mathf.Min(WalkSpeed*dt,distance));
        }
        void Advance(int i,Vector2 direction,float length)
        {
            var next=Position[i]+direction*length;
            if(!Valid(i,next,Yaw[i])){Blocked(i);return;}
            Position[i]=next;stepping[i]=true;
        }
        void Arrive(int i)
        {
            stepping[i]=false;
            if(random.NextDouble()<JigChance && Valid(i,Position[i],Yaw[i]-JigSway-4) && Valid(i,Position[i],Yaw[i]+JigSway+4))
            {State[i]=Mode.Jig;timer[i]=JigSeconds;}
            else Rest(i,GrazeMin,GrazeMax);
        }
        void Blocked(int i){Blocks++;Rest(i,BlockedMin,BlockedMax);}
        void Rest(int i,float min,float max){State[i]=Mode.Graze;timer[i]=Range(min,max);stepping[i]=false;}
        float Range(float min,float max)=>min+(max-min)*(float)random.NextDouble();
        Vector2 InDisc(float radius)
        {
            float a=(float)(random.NextDouble()*Mathf.PI*2),r=radius*Mathf.Sqrt((float)random.NextDouble());
            return new Vector2(Mathf.Cos(a),Mathf.Sin(a))*r;
        }

        // ---- 2D helpers -----------------------------------------------------------------------------------------------
        public static Vector2 ClosestOnSegment(Vector2 p,Vector2 a,Vector2 b)
        {
            var ab=b-a;float l=ab.sqrMagnitude;if(l<1e-9f)return a;
            return a+ab*Mathf.Clamp01(Vector2.Dot(p-a,ab)/l);
        }
        public static float SegmentToPoint(Vector2 p,Vector2 a,Vector2 b)=>Vector2.Distance(p,ClosestOnSegment(p,a,b));
        static float Cross(Vector2 o,Vector2 a,Vector2 b)=>(a.x-o.x)*(b.y-o.y)-(a.y-o.y)*(b.x-o.x);
        public static float SegmentToSegment(Vector2 a,Vector2 b,Vector2 c,Vector2 d)
        {
            float d1=Cross(c,d,a),d2=Cross(c,d,b),d3=Cross(a,b,c),d4=Cross(a,b,d);
            if((d1>0)!=(d2>0) && (d3>0)!=(d4>0))return 0;
            return Mathf.Min(Mathf.Min(SegmentToPoint(a,c,d),SegmentToPoint(b,c,d)),Mathf.Min(SegmentToPoint(c,a,b),SegmentToPoint(d,a,b)));
        }
        // Any winding, convex outline.
        static bool InsideConvex(Vector2[] outline,Vector2 p)
        {
            int sign=0;
            for(int i=0;i<outline.Length;i++)
            {
                float c=Cross(outline[i],outline[(i+1)%outline.Length],p);
                if(Mathf.Abs(c)<1e-9f)continue;
                int s=c>0?1:-1;if(sign==0)sign=s;else if(s!=sign)return false;
            }
            return true;
        }
        public static float SegmentToConvex(Vector2 a,Vector2 b,Vector2[] outline)
        {
            if(InsideConvex(outline,a) || InsideConvex(outline,b))return 0;
            float best=float.MaxValue;
            for(int i=0;i<outline.Length;i++)best=Mathf.Min(best,SegmentToSegment(a,b,outline[i],outline[(i+1)%outline.Length]));
            return best;
        }
        // Even-odd rule (the ground is not convex).
        public static bool Inside(Vector2[] polygon,Vector2 p)
        {
            bool inside=false;
            for(int i=0,j=polygon.Length-1;i<polygon.Length;j=i++)
            {
                var a=polygon[i];var b=polygon[j];
                if((a.y>p.y)!=(b.y>p.y) && p.x<(b.x-a.x)*(p.y-a.y)/(b.y-a.y)+a.x)inside=!inside;
            }
            return inside;
        }
    }
}
