using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
using UnityEngine.Rendering;
using Move=FireRescue.EmberdeepAnimalMotion.Move;

namespace FireRescue
{
    // The flock (owner 2026-12-05: the Quirky Series animals replace the sculpted sheep, EmberdeepAnimalKit). Each animal is
    // its rigged model under a root that keeps the old contract: the root stands at the animal's position, turns to its
    // heading and carries the .65 scale (callers such as the credits and the finale move the root). Every model is brought
    // to the old sheep's size (SheepHeight x SheepLength) times its kind's Size, facing -z like the sheep did.
    // No physics bodies, navigation agents or health bars. The domain clock (Animal.AnimationTime) owns all animation
    // time: each animal plays its clips through a manual PlayableGraph, sampled every Render, so the flock stops with
    // gameplay and tests step it exactly. What plays:
    //   lost: Death (and the old shrink); held: Swim (legs paddling); burning: Run, or Fear standing; walking: Walk, Run
    //   past RunSpeed; the clear's river dance and Dance(): Bounce on the beat; grazing on the bank: Eat; frightened: Fear;
    //   otherwise Idle_A with now and then Idle_B or Idle_C. A change of clip cross-fades over FadeSeconds.
    // A pet (Affection jumping up, from hands or Pet()) plays a random reaction (Jump, Spin, Bounce, Roll or Clicked; never
    // the same twice running) over whatever else plays, with the pet sound. The eyes are blend shapes: a blink now and then,
    // happy while petted or celebrating, shrunk with fear, dead when lost.
    // Rescued animals stay on the safe bank, grazing, so they can be petted.
    public sealed class EmberdeepSheepView : MonoBehaviour
    {
        // The old sculpted sheep, model units under the .65 root: ~.98 high and ~1.23 long.
        public const float RootScale=.65f,SheepHeight=.98f,SheepLength=1.23f;
        // Board units per second past which a walk becomes a run.
        public const float RunSpeed=1f;
        const float GrazeCycle=5.5f,BlinkSeconds=.13f;
        static readonly string[] ShapeNames={"eyes.blink","eyes.happy","eyes.shrink","eyes.dead","sweat-1.L","sweat-1.R"};
        const int Blink=0,Happy=1,Shrink=2,Dead=3,SweatL=4,SweatR=5;
        static readonly int MoveCount=EmberdeepAnimalMotion.ClipNames.Length;
        sealed class Sheep
        {
            public Transform Root,Model,Body,Coin,Heart;
            public EmberdeepAnimal Kind;
            public SkinnedMeshRenderer Skin;
            public PlayableGraph Graph;public AnimationMixerPlayable Mixer;
            public bool[] Has;public float[] Weight;
            public Move Base=Move.IdleA,Previous=Move.IdleA;
            public float BaseTime,PreviousTime,Fade=1,Clock=float.NaN;
            public Move? Reaction,LastReaction;public float ReactionStart;public int Pets;
            public float Scale=1,Height=SheepHeight;
            public int[] Shape;public float[] ShapeWeight;
            public bool Welcomed,RewardSent;
            public float FlightStart,NextSpark;
            public Vector3 FlightOrigin;
            public Transform Destination;
        }
        readonly List<Sheep> flock=new();
        readonly List<Mesh> meshes=new();
        Material material;
        FireRun run;
        Mesh coin,heart;
        readonly Dictionary<Mesh,Material[]> kitMaterials=new();
        // True when the animals are the rigged kit (EmberdeepAnimalKit), false when it could not load (bare roots).
        public bool Authored {get;private set;}
        readonly List<Vector3> verts=new(),normals=new();
        readonly List<Color> colors=new();readonly List<int> triangles=new();
        static readonly Color Pink=new(.93f,.49f,.44f);
        public int Count=>flock.Count;
        public EmberdeepSheepAudio Audio {get;private set;}
        float[] lastAffection;
        float nextFlight,nextFirework;
        int bankFireworks;
        const float FlightDuration=1.12f;
        // Each arriving sheep sends one golden trail. Origins stay on the board if the player recentres.
        // The endpoint follows the actual results panel through its rise animation.
        internal void RiverRewards(FireRescueVfx fx,Transform destination,float now)
        {
            for(int i=0;i<flock.Count;i++)
            {
                var s=flock[i];var a=run.Animals[i];
                if(!a.AtRiver)continue;
                if(!fx){s.Destination=null;continue;}
                var wool=a.Position+Vector3.up*.58f;
                if(!s.Welcomed)
                {
                    s.Welcomed=true;
                    if(bankFireworks<3 && now>=nextFirework)
                    {
                        fx.Firework(transform.TransformPoint(wool)+transform.up*.08f,bankFireworks++);
                        nextFirework=now+.85f;
                    }
                }
                if(!s.RewardSent && destination && now>=nextFlight)
                {
                    s.RewardSent=true;s.FlightOrigin=wool;s.FlightStart=s.NextSpark=now;
                    s.Destination=destination;nextFlight=now+.38f;
                }
                if(!s.Destination)continue;
                if(s.Destination!=destination){s.Destination=null;continue;}
                if(now<s.NextSpark)continue;
                float u=Mathf.Clamp01((now-s.FlightStart)/FlightDuration);
                var from=transform.TransformPoint(s.FlightOrigin);
                var to=destination.position-destination.forward*.008f;
                var position=Vector3.Lerp(from,to,Mathf.SmoothStep(0,1,u))+transform.up*(.24f*4*u*(1-u));
                fx.RewardSpark(position,u>=1);
                s.NextSpark=now+.022f;
                if(u>=1)s.Destination=null;
            }
        }
        public Transform SheepRoot(int i)=>flock[i].Root;
        public EmberdeepAnimal KindOf(int i)=>flock[i].Kind;
        // The animal's body bone (follows its clips), else its root.
        public Transform BodyOf(int i)=>flock[i].Body?flock[i].Body:flock[i].Root;
        // The model's height and its half width at the body, root units (the .65 root scale not applied).
        public float HeightOf(int i)=>flock[i].Height;
        // A point on the animal's +x flank at its body bone (root space): FlankWidth of its widest half width, so a credits
        // name patch sits on the fur, not in it.
        public const float FlankWidth=1.04f;
        public Vector3 FlankOf(int i)
        {
            var s=flock[i];if(!s.Skin)return new Vector3(.39f,.49f,.04f);
            var box=s.Skin.localBounds;var bone=s.Skin.rootBone?s.Skin.rootBone:s.Skin.transform;float half=0;
            for(int c=0;c<8;c++)
            {
                var corner=box.center+Vector3.Scale(box.extents,new Vector3((c&1)==0?-1:1,(c&2)==0?-1:1,(c&4)==0?-1:1));
                half=Mathf.Max(half,Mathf.Abs(s.Root.InverseTransformPoint(bone.TransformPoint(corner)).x));
            }
            var body=s.Root.InverseTransformPoint(s.Body?s.Body.position:bone.position);
            return new Vector3(half*FlankWidth,body.y,body.z);
        }
        // The pet reaction playing (or the start of one) on animal i.
        public bool Hopping(int i)=>i>=0 && i<flock.Count && flock[i].Reaction.HasValue;
        public Move? ReactionOf(int i)=>i>=0 && i<flock.Count?flock[i].Reaction:null;
        public Move BaseMoveOf(int i)=>flock[i].Base;
        // Scripted pet (camp tutorial, tests): same cooldown and effect as a hand pet.
        public bool Pet(int i)=>run!=null && i>=0 && i<run.Animals.Length && EmberdeepSheepInteraction.TryPet(run.Animals[i]);
        public void Initialize(FireRun source)
        {
            run=source;
            lastAffection=new float[run.Animals.Length];
            var kinds=new EmberdeepAnimal[run.Animals.Length];
            for(int i=0;i<kinds.Length;i++){lastAffection[i]=run.Animals[i].Affection;kinds[i]=run.Animals[i].Kind;}
            BuildFlock(kinds.Length,kinds);
            Audio=gameObject.AddComponent<EmberdeepSheepAudio>();Audio.Initialize(run);
            Render();
        }
        // count animals, of kinds (null or short: sheep). Without Initialize (the credits) the caller poses them (Dance).
        internal void BuildFlock(int count,EmberdeepAnimal[] kinds=null)
        {
            material=new Material(Resources.Load<Shader>("EmberdeepSheep")){name="Warm wool and cocoa faces",enableInstancing=true};
            LoadKit();
            var kit=EmberdeepAnimalKit.Load();
            Authored=kit!=null;
            for(int i=0;i<count;i++)
            {
                var s=new Sheep{Root=new GameObject("Rescue animal "+(i+1)).transform,Kind=kinds!=null && i<kinds.Length?kinds[i]:EmberdeepAnimal.Sheep};
                s.Root.SetParent(transform,false);
                var kind=kit?kit.Of(s.Kind):null;
                if(kind!=null)BuildModel(s,kind,i);
                s.Coin=Part(s.Root,coin,"Rescue coin",Vector3.up*s.Height*.82f);s.Coin.gameObject.SetActive(false);
                s.Heart=Part(s.Root,heart,"Affection heart",Vector3.up*(s.Height+.12f));s.Heart.gameObject.SetActive(false);
                s.Root.localScale=Vector3.one*RootScale;
                flock.Add(s);
            }
        }
        void BuildModel(Sheep s,EmberdeepAnimalKit.Kind kind,int index)
        {
            var size=Measure(kind);
            s.Scale=Mathf.Sqrt(SheepHeight*SheepLength)/Mathf.Sqrt(Mathf.Max(.01f,size.y*size.z))*Mathf.Max(.2f,kind.Size)*(.94f+index%3*.04f);
            s.Height=size.y*s.Scale;
            s.Model=Instantiate(kind.Model,s.Root,false).transform;s.Model.name=kind.Animal+" model";
            s.Model.localPosition=Vector3.zero;s.Model.localRotation=Quaternion.Euler(0,180,0);s.Model.localScale=Vector3.one*s.Scale;
            s.Body=FindDeep(s.Model,"body");
            s.Skin=s.Model.GetComponentInChildren<SkinnedMeshRenderer>(true);
            if(s.Skin)
            {
                if(kind.Material)s.Skin.sharedMaterial=kind.Material;
                s.Skin.shadowCastingMode=ShadowCastingMode.Off;s.Skin.receiveShadows=false;
                s.Skin.lightProbeUsage=LightProbeUsage.Off;s.Skin.reflectionProbeUsage=ReflectionProbeUsage.Off;
                var mesh=s.Skin.sharedMesh;s.Shape=new int[ShapeNames.Length];s.ShapeWeight=new float[ShapeNames.Length];
                for(int k=0;k<ShapeNames.Length;k++)s.Shape[k]=mesh?mesh.GetBlendShapeIndex(ShapeNames[k]):-1;
            }
            var animator=s.Model.GetComponent<Animator>();if(!animator)animator=s.Model.gameObject.AddComponent<Animator>();
            animator.runtimeAnimatorController=null;animator.applyRootMotion=false;animator.cullingMode=AnimatorCullingMode.AlwaysAnimate;
            s.Graph=PlayableGraph.Create(name+" "+kind.Animal);s.Graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
            var output=AnimationPlayableOutput.Create(s.Graph,"Animal",animator);
            s.Mixer=AnimationMixerPlayable.Create(s.Graph,MoveCount);output.SetSourcePlayable(s.Mixer);
            s.Has=new bool[MoveCount];s.Weight=new float[MoveCount];
            for(int m=0;m<MoveCount;m++)
            {
                var clip=kind.Clip(EmberdeepAnimalMotion.ClipNames[m]);if(!clip)continue;
                var playable=AnimationClipPlayable.Create(s.Graph,clip);playable.SetApplyFootIK(false);playable.SetApplyPlayableIK(false);
                s.Graph.Connect(playable,0,s.Mixer,m);s.Has[m]=true;
            }
            Pose(s,0,0);
        }
        // A kind's bind-pose size (x width, y height, z length), model units, measured once on a bare instance.
        static readonly Dictionary<GameObject,Vector3> sizes=new();
        static Vector3 Measure(EmberdeepAnimalKit.Kind kind)
        {
            if(sizes.TryGetValue(kind.Model,out var size))return size;
            var probe=Instantiate(kind.Model);probe.hideFlags=HideFlags.HideAndDontSave;
            probe.transform.SetPositionAndRotation(Vector3.zero,Quaternion.identity);
            var skin=probe.GetComponentInChildren<SkinnedMeshRenderer>(true);
            size=skin?skin.bounds.size:new Vector3(.6f,.8f,1.1f);
            DestroyImmediate(probe);
            return sizes[kind.Model]=size;
        }
        static Transform FindDeep(Transform t,string name)
        {
            if(t.name==name)return t;
            foreach(Transform child in t){var found=FindDeep(child,name);if(found)return found;}
            return null;
        }

        // Poses animal i in one move at seconds into it (tests, previews); the next Render takes over again.
        public void Preview(int index,Move move,float seconds)
        {
            var s=flock[index];if(!s.Graph.IsValid())return;
            s.Reaction=null;s.Base=s.Previous=move;s.Fade=1;
            s.BaseTime=s.PreviousTime=seconds*EmberdeepAnimalMotion.Speed[(int)move];
            Pose(s,0,0);
        }
        // The finale's and credits' dances: Bounce, one bounce per beat (radians), softened with Idle_A (the full Bounce
        // squashes an animal belly-flat), eyes happy. focus is the soloist's spotlight (the pose ignores it).
        public const float DanceBounce=.6f;
        internal void Dance(int index,float beat,float focus)
        {
            var s=flock[index];if(!s.Graph.IsValid())return;
            if(s.Reaction.HasValue)return;
            s.Base=Move.Bounce;s.Previous=Move.IdleA;s.Fade=DanceBounce;
            s.BaseTime=s.PreviousTime=Mathf.Repeat(beat/(Mathf.PI*2),1)*EmberdeepAnimalMotion.ClipLength;
            Eyes(s,1,0,0,0,false,1);
            Pose(s,0,0);
        }
        Transform Part(Transform parent,Mesh mesh,string label,Vector3 at)
        {
            var t=new GameObject(label).transform;t.SetParent(parent,false);t.localPosition=at;
            t.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
            var r=t.gameObject.AddComponent<MeshRenderer>();r.shadowCastingMode=ShadowCastingMode.Off;r.receiveShadows=false;
            if(mesh && kitMaterials.TryGetValue(mesh,out var authored))r.sharedMaterials=authored;else r.sharedMaterial=material;
            return t;
        }
        // The rescue coin and the affection heart from the Blender kit's sheep, else built here.
        void LoadKit()
        {
            var art=EmberdeepArtLibrary.Load();var kit=art?art.Find("Sheep"):null;
            if(kit)foreach(var filter in kit.GetComponentsInChildren<MeshFilter>(true))
            {
                var shared=filter.sharedMesh;var renderer=filter.GetComponent<Renderer>();if(!shared || !renderer)continue;
                if(filter.name.StartsWith("Coin"))coin=shared;else if(filter.name.StartsWith("Heart"))heart=shared;else continue;
                kitMaterials[shared]=renderer.sharedMaterials;
            }
            if(!coin){Begin();Ball(Vector3.zero,new Vector3(.15f,.15f,.035f),new Color(1,.63f,.10f));Ball(new Vector3(0,0,-.035f),new Vector3(.10f,.10f,.012f),new Color(1,.9f,.34f));coin=Finish("Rescue gold");}
            if(!heart)
            {
                Begin();Ball(new Vector3(-.065f,.035f,0),new Vector3(.09f,.09f,.035f),Pink);Ball(new Vector3(.065f,.035f,0),new Vector3(.09f,.09f,.035f),Pink);
                Ball(new Vector3(0,-.035f,0),new Vector3(.11f,.08f,.035f),Pink);Ball(new Vector3(0,-.09f,0),new Vector3(.055f,.06f,.03f),Pink);heart=Finish("Soft pink heart");
            }
        }
        public void Render()
        {
            if(run==null)return;
            for(int i=0;i<flock.Count;i++)
            {
                var s=flock[i];var a=run.Animals[i];float t=a.AnimationTime;
                float dt=float.IsNaN(s.Clock)?0:Mathf.Clamp(t-s.Clock,0,.1f);s.Clock=t;
                float speed=a.Velocity.magnitude;
                bool moving=speed>.03f,happy=a.State==AnimalState.Celebrating || (a.Affection>0 && !a.OnFire),done=a.State==AnimalState.Rescued,lost=a.State==AnimalState.Lost;
                float fear=a.OnFire?1:a.Threat>0 && a.Wetness<=0?.4f:0;
                if(a.Affection>lastAffection[i]+.05f && !lost)
                {
                    s.Reaction=EmberdeepAnimalMotion.Reaction(i,s.Pets++,s.LastReaction);s.LastReaction=s.Reaction;s.ReactionStart=t;
                    if(Audio)Audio.Pet(a.Kind,a.Position+Vector3.up*FireRun.AnimalHeight,.04f);
                }
                lastAffection[i]=a.Affection;
                if(s.Reaction.HasValue && (lost || a.HeldBy>=0 || t-s.ReactionStart>=EmberdeepAnimalMotion.ReactionSeconds(s.Reaction.Value)))s.Reaction=null;
                s.Root.localScale=Vector3.one*RootScale;
                s.Root.localPosition=a.Position;
                s.Root.localRotation=Quaternion.Slerp(s.Root.localRotation,Quaternion.Euler(0,moving?Mathf.Atan2(-a.Velocity.x,-a.Velocity.z)*Mathf.Rad2Deg:Mathf.Sin(t*.7f+i)*9,0),.22f);
                bool clear=run.Phase==FirePhase.Cleared || run.Phase==FirePhase.Won;
                bool dance=clear && a.HeldBy<0 && !s.Reaction.HasValue && a.AtRiver && !moving && (!done || a.StateTime<10);
                float pace=1;
                Move next;
                if(lost)next=Move.Death;
                else if(a.HeldBy>=0)next=Move.Swim;
                else if(a.OnFire)next=moving?Move.Run:Move.Fear;
                else if(moving){next=speed>RunSpeed?Move.Run:Move.Walk;pace=next==Move.Run?Mathf.Clamp(speed/1.8f,.8f,1.5f):Mathf.Clamp(speed/.6f,.7f,1.6f);}
                else if(dance)next=Move.Bounce;
                else if(done && Mathf.Sin((t+i*1.3f)*Mathf.PI*2/GrazeCycle)>.25f)next=Move.Eat;
                else if(fear>0)next=Move.Fear;
                else next=Idle(t,i);
                Choose(s,next);
                if(dance)
                {
                    float beat=t*7.2f+i*.8f,weight=Mathf.Sin(beat);
                    s.Root.localPosition=a.Position+new Vector3(.075f*weight,.16f*Mathf.Abs(Mathf.Cos(beat)),0);
                    s.Root.localRotation=Quaternion.Euler(0,13*weight,-9*weight);
                    s.BaseTime=Mathf.Repeat(beat/Mathf.PI,1)*EmberdeepAnimalMotion.ClipLength; // one bounce per hop of the root
                    s.Fade=Mathf.Min(1,s.Fade+(dt<=0?0:dt/EmberdeepAnimalMotion.FadeSeconds));s.PreviousTime+=dt*EmberdeepAnimalMotion.Speed[(int)s.Previous];
                }
                else Advance(s,dt,pace);
                if(s.Model)
                {
                    float size=1;if(lost)size=1-Mathf.SmoothStep(0,1,(a.StateTime-.35f)/.8f);
                    s.Model.localScale=Vector3.one*s.Scale*Mathf.Max(.001f,size);
                    s.Model.localRotation=Quaternion.Euler(0,180,Mathf.Sin(t*20)*a.WaterReaction*6);
                }
                float reaction=0,reactionTime=0;
                if(s.Reaction.HasValue)
                {
                    var r=s.Reaction.Value;float age=t-s.ReactionStart,length=EmberdeepAnimalMotion.ReactionSeconds(r);
                    reaction=Mathf.Clamp01(age/EmberdeepAnimalMotion.ReactionFadeIn)*Mathf.Clamp01((length-age)/EmberdeepAnimalMotion.ReactionFadeOut);
                    reactionTime=Mathf.Min(age*EmberdeepAnimalMotion.Speed[(int)r],EmberdeepAnimalMotion.ClipLength*EmberdeepAnimalMotion.Cycles(r)-1e-4f);
                    reactionTime=Mathf.Repeat(reactionTime,EmberdeepAnimalMotion.ClipLength);
                }
                Eyes(s,s.Reaction.HasValue || happy || dance?1:0,fear,lost?1:0,a.OnFire && !lost?1:0,!lost && !s.Reaction.HasValue && !happy,dt<=0?1:1-Mathf.Exp(-dt*18),t+i*1.7f);
                Pose(s,reaction,reactionTime);
                s.Coin.gameObject.SetActive(!run.SpellMode && done && a.StateTime<1);
                s.Coin.localPosition=new Vector3(0,s.Height*.82f+a.StateTime*1.3f,0);
                s.Coin.localRotation=Quaternion.Euler(0,t*220,0);
                s.Coin.localScale=Vector3.one*(1-Mathf.Clamp01((a.StateTime-.5f)*2));
                s.Heart.gameObject.SetActive(a.Affection>0 && !lost && !a.OnFire);
                s.Heart.localPosition=Vector3.up*(s.Height+.17f+(1.5f-a.Affection)*.22f);
                s.Heart.localScale=Vector3.one*Mathf.Min(1,a.Affection*3);
                if(Camera.main)s.Heart.rotation=Camera.main.transform.rotation;
            }
        }
        // Idle_A, and for one stretch in four or so Idle_B or Idle_C, different per animal.
        static Move Idle(float t,int i)
        {
            int slot=Mathf.FloorToInt((t+i*2.3f)/4.5f);
            uint h=EmberdeepAnimalMix.Hash("idle"+i+"/"+slot)%6;
            return h==0?Move.IdleB:h==1?Move.IdleC:Move.IdleA;
        }
        static void Choose(Sheep s,Move next)
        {
            if(next==s.Base)return;
            s.Previous=s.Base;s.PreviousTime=s.BaseTime;s.Base=next;s.BaseTime=0;s.Fade=0;
        }
        static void Advance(Sheep s,float dt,float pace)
        {
            s.Fade=Mathf.Min(1,s.Fade+(dt<=0?0:dt/EmberdeepAnimalMotion.FadeSeconds));
            s.BaseTime+=dt*EmberdeepAnimalMotion.Speed[(int)s.Base]*pace;
            s.PreviousTime+=dt*EmberdeepAnimalMotion.Speed[(int)s.Previous];
        }
        static float ClipTime(Move m,float time)=>EmberdeepAnimalMotion.Loops(m)?Mathf.Repeat(time,EmberdeepAnimalMotion.ClipLength):Mathf.Min(time,EmberdeepAnimalMotion.ClipLength-1e-4f);
        // Weights: the reaction over the cross-fade of the previous and current clips; samples the graph once.
        static void Pose(Sheep s,float reaction,float reactionTime)
        {
            if(!s.Graph.IsValid())return;
            for(int m=0;m<MoveCount;m++)s.Weight[m]=0;
            float rest=1-reaction;
            Add(s,s.Base,rest*s.Fade,ClipTime(s.Base,s.BaseTime));
            if(s.Previous!=s.Base)Add(s,s.Previous,rest*(1-s.Fade),ClipTime(s.Previous,s.PreviousTime));
            if(s.Reaction.HasValue)Add(s,s.Reaction.Value,reaction,reactionTime);
            float total=0;for(int m=0;m<MoveCount;m++)total+=s.Weight[m];
            if(total<=1e-4f){int idle=(int)Move.IdleA;if(s.Has[idle])s.Weight[idle]=total=1;}
            for(int m=0;m<MoveCount;m++)if(s.Has[m])s.Mixer.SetInputWeight(m,total>0?s.Weight[m]/total:0);
            s.Graph.Evaluate(0);
        }
        static void Add(Sheep s,Move m,float weight,float time)
        {
            // A clip has one time: when the reaction is the clip already playing, the reaction's time wins (added last).
            int k=(int)m;if(!s.Has[k] || weight<=0)return;
            s.Weight[k]+=weight;s.Mixer.GetInput(k).SetTime(time);
        }
        // Blend shape eyes toward their targets (0..1); blink: a quick blink every ~3.4 s on the given clock.
        static void Eyes(Sheep s,float happy,float fear,float dead,float sweat,bool blink,float k,float clock=0)
        {
            if(!s.Skin || s.Shape==null)return;
            float blinkTarget=0;
            if(blink){float phase=Mathf.Repeat(clock,3.4f);blinkTarget=phase<BlinkSeconds?Mathf.Sin(Mathf.PI*phase/BlinkSeconds):0;}
            Set(s,Blink,blinkTarget,1);Set(s,Happy,happy*(1-dead),k);Set(s,Shrink,fear*(1-happy)*(1-dead),k);Set(s,Dead,dead,k);
            Set(s,SweatL,sweat,k);Set(s,SweatR,sweat,k);
        }
        static void Set(Sheep s,int shape,float target,float k)
        {
            int index=s.Shape[shape];if(index<0)return;
            float w=Mathf.Lerp(s.ShapeWeight[shape],target*100,k);
            if(Mathf.Abs(w-s.ShapeWeight[shape])<.5f && Mathf.Abs(w-target*100)>.5f)return;
            s.ShapeWeight[shape]=w;s.Skin.SetBlendShapeWeight(index,w);
        }
        void Begin(){verts.Clear();normals.Clear();colors.Clear();triangles.Clear();}
        void Ball(Vector3 center,Vector3 radius,Color color)
        {
            const int sides=10,rings=6;int start=verts.Count;
            for(int y=0;y<=rings;y++)for(int x=0;x<=sides;x++)
            {
                float p=y*Mathf.PI/rings,q=x*Mathf.PI*2/sides;var n=new Vector3(Mathf.Sin(p)*Mathf.Cos(q),Mathf.Cos(p),Mathf.Sin(p)*Mathf.Sin(q));
                verts.Add(center+Vector3.Scale(n,radius));normals.Add(new Vector3(n.x/radius.x,n.y/radius.y,n.z/radius.z).normalized);colors.Add(color);
            }
            for(int y=0;y<rings;y++)for(int x=0;x<sides;x++)
            {int a=start+y*(sides+1)+x,b=a+sides+1;triangles.Add(a);triangles.Add(a+1);triangles.Add(b);triangles.Add(a+1);triangles.Add(b+1);triangles.Add(b);}
        }
        Mesh Finish(string label){var m=new Mesh{name=label};m.SetVertices(verts);m.SetNormals(normals);m.SetColors(colors);m.SetTriangles(triangles,0);m.RecalculateBounds();meshes.Add(m);return m;}
        void OnDestroy()
        {
            foreach(var s in flock)if(s.Graph.IsValid())s.Graph.Destroy();
            foreach(var m in meshes)if(m){if(Application.isPlaying)Destroy(m);else DestroyImmediate(m);}
            if(material){if(Application.isPlaying)Destroy(material);else DestroyImmediate(material);}
        }
    }
}
