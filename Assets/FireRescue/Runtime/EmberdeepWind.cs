using UnityEngine;

namespace FireRescue
{
    // LoopSpec §4.2 wind look (owner 2026-12-05 round 2, items 20-21). Presentation only: it reads the sim's wind
    // (FireRun.WindAt) and never writes it, so the forecast, the bot and the pars don't move.
    // - One global _EmberdeepWind: xyz = world downwind x strength (0..1), w = gust swell (0..1). EmberdeepV2Surface leans
    //   foliage downwind by it (crowns, grass, rim growth: the vertex-alpha sway weight; trunks, stone and ground stay), in
    //   the shadow pass too, with gusts rolling downwind across the board.
    // - Eased through a shift: the direction turns at TurnDegreesPerSecond, the strength moves at StrengthPerSecond. Outside
    //   the fight (Plan, results) it snaps to the run's wind, so Plan shows the level's lean at once (time stopped there).
    // - Zero on calm levels, in the legacy flow, under the level select and the shop (menus over the board), and wherever no
    //   driver runs (camp, main menu): the global goes back to 0 on disable/destroy and at subsystem registration, like
    //   _EmberdeepDayGrade (EmberdeepTimeOfDay).
    // - A steady wind bed (one synthesized loop, 2D) whose level follows the strength and swells through a shift's warning;
    //   the weathervane's one-shot gust still marks the warning itself.
    // EmberdeepEnvironmentVfx adds it on its own object and ticks it with the board clock (no new child objects).
    public sealed class EmberdeepWind : MonoBehaviour
    {
        public static readonly int WindId=Shader.PropertyToID("_EmberdeepWind");
        // *tune*: turn rate (as the streaks before), strength easing, gust swell rise/fall per second.
        public const float TurnDegreesPerSecond=110,StrengthPerSecond=.8f,SwellRise=1.1f,SwellFall=.55f;
        // The shader's motion (metres, world; EmberdeepV2Surface EmberdeepSway): static lean x strength at a crown top /
        // grass tip, plus rolling gusts x strength x (1 + swell). The sway weight is squared (a bend), so a crown's base
        // (weight ~.3) moves a tenth of its top: far under the trunk radius (~8 mm).
        public const float LeanMetres=.0035f,GustMetres=.0022f;
        // Steady wind bed: volume at full strength in the fight, its share outside the fight (Plan, results), the swell's
        // boost, how fast the level follows (per second).
        public const float BedVolume=.17f,BedOutsideFight=.45f,BedSwellBoost=.8f,BedFollow=.6f;

        public static Vector4 Global=>Shader.GetGlobalVector(WindId);
        // The eased world wind (downwind x strength) and swell the shader shows; zero without an active driver. The fire
        // particles lean by it (FireRescueVfx), so flames, smoke and leaves agree through a shift.
        public static Vector3 World {get;private set;}
        public static float Swelling {get;private set;}
        public static bool Active=>active>0;
        static int active;
        public static void ClearGlobals(){World=Vector3.zero;Swelling=0;Shader.SetGlobalVector(WindId,Vector4.zero);}
        // A scene or test that ends mid-level never leaves the wind set (scene loads, domain reload off, other games).
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetSession(){active=0;ClearGlobals();}

        // Board yaw of the eased downwind (0 = +z, away from the seat; 90 = +x), strength 0..1, swell 0..1.
        public float Degrees {get;private set;}=90;
        public float Strength {get;private set;}
        public float Swell {get;private set;}
        public Vector4 Applied {get;private set;}
        public float BedLevel=>bed?bed.volume:0;
        public bool BedPlaying=>bed && bed.isPlaying;
        public float BedTarget {get;private set;}
        bool seen;
        AudioSource bed;AudioClip bedClip;

        void OnEnable(){active++;}
        void OnDisable(){active=Mathf.Max(0,active-1);ClearGlobals();Applied=Vector4.zero;if(bed)bed.Stop();}
        void OnDestroy(){ClearGlobals();if(bedClip)Drop(bedClip);}
        static void Drop(Object o){if(Application.isPlaying)Destroy(o);else DestroyImmediate(o);}

        // dt: the board's step (0 when time is stopped or the view is not live). calm: a menu covers the board. live: the
        // view is live (focused, not paused) for the wind bed.
        public void Tick(float dt,FireRun run,Transform arena,bool calm,bool live)
        {
            dt=float.IsFinite(dt)?Mathf.Clamp(dt,0,.1f):0;
            bool board=run!=null && run.BoardRules && !calm;
            float target=board?run.WindStrength:0;var downwind=board?run.WindDirection:Vector3.forward;
            float targetDegrees=target>0?Mathf.Atan2(downwind.x,downwind.z)*Mathf.Rad2Deg:Degrees;
            bool fight=board && run.Phase==FirePhase.Fighting;
            if(!seen || !fight){Degrees=targetDegrees;Strength=target;seen=true;}
            else
            {
                // Through a shift: turn and blow up/down over about a second, never snapping the crowns across.
                Degrees=Strength<.02f?targetDegrees:Mathf.MoveTowardsAngle(Degrees,targetDegrees,dt*TurnDegreesPerSecond);
                Strength=Mathf.MoveTowards(Strength,target,dt*StrengthPerSecond);
            }
            bool warning=fight && run.WindWarning;
            Swell=fight?Mathf.MoveTowards(Swell,warning?1:0,dt*(warning?SwellRise:SwellFall)):0;
            var board3=new Vector3(Mathf.Sin(Degrees*Mathf.Deg2Rad),0,Mathf.Cos(Degrees*Mathf.Deg2Rad));
            var world=(arena?arena.TransformDirection(board3):board3)*Strength;
            Applied=Strength>1e-4f || Swell>1e-4f?new Vector4(world.x,world.y,world.z,Swell):Vector4.zero;
            World=world;Swelling=Swell;Shader.SetGlobalVector(WindId,Applied);
            TickBed(fight,live);
        }

        void TickBed(bool fight,bool live)
        {
            BedTarget=live && Strength>.01f?BedVolume*Mathf.Pow(Strength,1.2f)*(fight?1:BedOutsideFight)*(1+BedSwellBoost*Swell):0;
            if(!bed && BedTarget<=0)return;
            if(!bed)BuildBed();
            float dt=Mathf.Clamp(Time.unscaledDeltaTime,0,.1f);
            bed.volume=Mathf.MoveTowards(bed.volume,BedTarget,dt*BedFollow*BedVolume*2);
            bed.pitch=.86f+.22f*Strength+.10f*Swell;
            if(bed.volume>.001f){if(!bed.isPlaying)bed.Play();}
            else if(bed.isPlaying && BedTarget<=0)bed.Stop();
        }
        void BuildBed()
        {
            bed=gameObject.AddComponent<AudioSource>();bed.playOnAwake=false;bed.loop=true;bed.clip=bedClip=SynthesizeBed();
            bed.spatialBlend=0;bed.dopplerLevel=0;bed.priority=150;bed.volume=0;
        }

        // A soft, steady wind: band-limited noise breathing on whole cycles of the loop, the tail cross-faded into the head
        // so it loops without a click. Placeholder synth (owner: fine for now).
        static AudioClip SynthesizeBed()
        {
            const int rate=22050;const float seconds=6;const int fade=rate/2;
            int count=Mathf.RoundToInt(seconds*rate);var raw=new float[count+fade];
            uint random=40503u;float low=0,lower=0,whistle=0;
            for(int i=0;i<raw.Length;i++)
            {
                float u=(i%count)/(float)count;
                random=random*1664525u+1013904223u;float noise=((random>>8)/16777215f)*2-1;
                // Breathing on 2 and 3 cycles per loop; the filter opens a little with it ("hoooo").
                float breath=.70f+.18f*Mathf.Sin(u*Mathf.PI*4)+.12f*Mathf.Sin(u*Mathf.PI*6+1.3f);
                low=Mathf.Lerp(low,noise,.035f+.03f*breath);lower=Mathf.Lerp(lower,low,.12f);
                whistle=Mathf.Lerp(whistle,low-lower,.3f);
                raw[i]=(lower*2.6f+whistle*.9f)*breath;
            }
            var samples=new float[count];
            for(int i=0;i<count;i++)
            {
                float s=raw[i];
                if(i<fade){float k=i/(float)fade;s=s*k+raw[count+i]*(1-k);}
                samples[i]=Mathf.Clamp(s,-.9f,.9f);
            }
            var clip=AudioClip.Create("Emberdeep steady wind",count,1,rate,false);clip.SetData(samples,0);return clip;
        }
    }
}
