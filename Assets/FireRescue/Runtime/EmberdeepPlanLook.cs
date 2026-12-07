using UnityEngine;

namespace FireRescue
{
    // LoopSpec §6 "Plan phase look: time stopped" (workstream L3), spell flow only.
    // - Entering Plan: the board goes to a whitish chalk grade, fire and smoke freeze mid-motion (paused particles and
    //   a stopped shader clock), the board's ambience drops to a low hum.
    // - The fire resuming (bell -> countdown -> Fighting): colour floods back from the board centre with a whoosh and
    //   the crackle of the fire comes up.
    // All board-local: three shader globals read by the V2 surface, particle and creek shaders (no post pass, Quest 2),
    // plus FireRescueVfx.SetFrozen and a stopped environment clock. Pieces, sheep, the rim UI and the forecast rings use
    // other shaders, so they stay in colour: what you can touch in Plan is what keeps its colour.
    // (It also owned a rim hourglass by the token until the owner's playtest round 2, 2026-12-05: decoration only, it ran
    // out over the 3 s countdown and duplicated the bell's digit. Removed.)
    [DefaultExecutionOrder(10040)]
    public sealed class EmberdeepPlanLook : MonoBehaviour
    {
        public static readonly int ClockId=Shader.PropertyToID("_EmberdeepClock"),ClockOnId=Shader.PropertyToID("_EmberdeepClockOn");
        public static readonly int GradeId=Shader.PropertyToID("_EmberdeepPlanGrade"),FloodId=Shader.PropertyToID("_EmberdeepPlanFlood");
        FireRescueGame game;
        float clock,grade,floodClock=-1,stopClock=-1;bool wasPlanning;
        AudioSource hum,crackle,oneShot;

        public bool Planning {get;private set;}
        public float Grade=>grade;
        // World-space flood front (m); 0 while time is stopped, growing from the board centre after Start.
        public float FloodRadius {get;private set;}
        public bool Flooding=>floodClock>=0;
        public float HumVolume=>hum?hum.volume:0;
        public float CrackleVolume=>crackle?crackle.volume:0;
        public int Whooshes {get;private set;}

        public void Initialize(FireRescueGame owner)
        {
            game=owner;
            hum=Voice("Plan hum",true,HumClip,0);crackle=Voice("Fire crackle bed",true,CrackleClip,0);oneShot=Voice("Plan whoosh",false,null,1);
        }
        AudioSource Voice(string name,bool loop,AudioClip clip,float volume)
        {
            var go=new GameObject(name);go.transform.SetParent(transform,false);
            var s=go.AddComponent<AudioSource>();s.playOnAwake=false;s.loop=loop;s.clip=clip;s.volume=volume;s.spatialBlend=.35f;s.dopplerLevel=0;
            if(loop)s.Play();return s;
        }
        // Domain reload or a crash in Play must never leave the editor's board grey or its clock stopped.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetGlobals(){Shader.SetGlobalFloat(ClockOnId,0);Shader.SetGlobalFloat(GradeId,0);Shader.SetGlobalVector(FloodId,Vector4.zero);}

        void LateUpdate()
        {
            if(!game || !game.Arena || game.Effects==null)return;
            var run=game.Run;float dt=Mathf.Min(Time.unscaledDeltaTime,.1f);
            bool live=run.SpellMode && run.Trees.Length>0 && game.Arena.gameObject.activeInHierarchy;
            Planning=live && run.Phase==FirePhase.Preparing;
            game.Effects.SetFrozen(Planning);
            if(!Planning)clock+=dt;
            Shader.SetGlobalFloat(ClockOnId,live?1:0);Shader.SetGlobalFloat(ClockId,clock);
            if(Planning && !wasPlanning){stopClock=0;floodClock=-1;}
            if(!Planning && wasPlanning && run.Phase==FirePhase.Fighting){floodClock=0;Whooshes++;if(oneShot)oneShot.PlayOneShot(WhooshClip,EmberdeepPieceTuning.WhooshVolume);}
            wasPlanning=Planning;
            // Time stopping eases in (a level loading in Plan starts fully graded); the flood eases out from the centre.
            if(Planning){stopClock+=dt;grade=EmberdeepPieceTuning.Grade*Mathf.Clamp01(stopClock/.35f);if(stopClock<.05f)grade=EmberdeepPieceTuning.Grade;FloodRadius=0;}
            else if(floodClock>=0)
            {
                floodClock+=dt;float t=Mathf.Clamp01(floodClock/EmberdeepPieceTuning.FloodSeconds);
                FloodRadius=EmberdeepPieceTuning.FloodReach*(1-(1-t)*(1-t));grade=EmberdeepPieceTuning.Grade;
                if(t>=1){floodClock=-1;grade=0;FloodRadius=0;}
            }
            else{grade=0;FloodRadius=0;}
            if(!live)grade=0;
            var centre=game.Arena.TransformPoint(FieldCentre(run));
            Shader.SetGlobalFloat(GradeId,grade);Shader.SetGlobalVector(FloodId,new Vector4(centre.x,centre.y,centre.z,FloodRadius));
            // Ambience: a low hum while time is stopped; the fire's crackle (scaled by what burns) while it runs.
            float humTarget=Planning?EmberdeepPieceTuning.HumVolume:0;
            float crackleTarget=live && run.Phase==FirePhase.Fighting?EmberdeepPieceTuning.CrackleVolume*Mathf.Clamp01((run.Burning+run.GrassBurning*.5f)/6f):0;
            if(hum){hum.volume=Mathf.MoveTowards(hum.volume,humTarget,dt*(Planning?.4f:.8f));hum.transform.position=centre;}
            if(crackle){crackle.volume=Mathf.MoveTowards(crackle.volume,crackleTarget,dt*.25f);crackle.transform.position=centre;}
        }
        static Vector3 FieldCentre(FireRun run)
        {
            float z=0;foreach(var t in run.Trees)z+=t.Position.z;
            return new Vector3(0,0,run.Trees.Length>0?z/run.Trees.Length:6);
        }

        // ---- Audio, synthesized once ----------------------------------------------------------------------------------
        static AudioClip humClip,crackleClip,whooshClip;
        static AudioClip HumClip=>humClip?humClip:humClip=Loop("Plan hum",4,t=>
            (Mathf.Sin(2*Mathf.PI*55*t)*.55f+Mathf.Sin(2*Mathf.PI*82.5f*t)*.25f+Mathf.Sin(2*Mathf.PI*110.5f*t)*.12f)*(.75f+.25f*Mathf.Sin(2*Mathf.PI*.5f*t))*.5f);
        // Public: the collection menu's Emberdeep crystal carries this bed as its level sound.
        public static AudioClip CrackleClip
        {
            get
            {
                if(crackleClip)return crackleClip;
                var random=new System.Random(7);const int rate=22050;int n=rate*3;var data=new float[n];float hiss=0;
                for(int i=0;i<n;i++)
                {
                    hiss=hiss*.92f+(float)(random.NextDouble()*2-1)*.08f;data[i]=hiss*.35f;
                    // Sparse pops of a few milliseconds each.
                    if(random.NextDouble()<.0009){int len=random.Next(40,180);float amp=.3f+(float)random.NextDouble()*.5f;
                        for(int k=0;k<len && i+k<n;k++)data[i+k]+=amp*(float)(random.NextDouble()*2-1)*Mathf.Exp(-k/(len*.25f));}
                }
                crackleClip=AudioClip.Create("Fire crackle bed",n,1,rate,false);crackleClip.SetData(data,0);return crackleClip;
            }
        }
        // A rising, filtered rush of air: time starting again.
        static AudioClip WhooshClip
        {
            get
            {
                if(whooshClip)return whooshClip;
                var random=new System.Random(11);const int rate=44100;int n=Mathf.CeilToInt(rate*1.2f);var data=new float[n];float low=0,band=0;
                for(int i=0;i<n;i++)
                {
                    float t=i/(float)rate,u=t/1.2f;float cutoff=Mathf.Lerp(.02f,.35f,Mathf.Sin(u*Mathf.PI*.5f));
                    float noise=(float)(random.NextDouble()*2-1);low+=cutoff*(noise-low);band+=cutoff*(low-band);
                    float envelope=Mathf.Clamp01(t*5)*Mathf.Pow(1-u,1.6f);
                    data[i]=(low-band)*envelope*2.2f+Mathf.Sin(2*Mathf.PI*(70+90*u)*t)*envelope*.12f;
                }
                whooshClip=AudioClip.Create("Time resumes whoosh",n,1,rate,false);whooshClip.SetData(data,0);return whooshClip;
            }
        }
        static AudioClip Loop(string name,float seconds,System.Func<float,float> wave)
        {
            const int rate=22050;int n=Mathf.CeilToInt(seconds*rate);var data=new float[n];
            for(int i=0;i<n;i++)data[i]=wave(i/(float)rate);
            var clip=AudioClip.Create(name,n,1,rate,false);clip.SetData(data,0);return clip;
        }

        void OnDisable(){ResetGlobals();if(game && game.Effects)game.Effects.SetFrozen(false);}
        void OnDestroy()=>ResetGlobals();
    }
}
