using System.Collections.Generic;
using UnityEngine;

namespace FireRescue
{
    // LoopSpec §9 finale: the camp at night and the gathered flock's dance (EmberdeepCamp.Finale.cs drives it).
    // Night (0 day .. 1 night, eased over the dusk; back to day when the player leaves for the menu):
    // - the sky window: EmberdeepImmersiveSky.Night (night palette, stars, a moon in the window);
    // - the island and every Emberdeep art mesh: the V2 surface shader's moonlit grade and up to three warm glows
    //   (globals _EmberdeepNight, _EmberdeepGlowA-C): the campfire (flickering, off while it is out) and two lanterns hung
    //   on the sign posts for the night;
    // - fireflies over the island, halos round the lanterns and the campfire: one FX mesh, one draw.
    // Mobile budget: no extra lights, cameras, passes or textures. The shader work sits behind a uniform branch that is
    // skipped by day; the night adds ~30 ALU to the art's fragments and one ~40-quad transparent draw.
    // Every global goes back to 0 when the night has lifted, and on disable/destroy, so the fireground never inherits it.
    // Time of day (LoopSpec §8.1, 2026-12-04): the camp shows the last level's time, dusk after the last one, so the night
    // falls from dusk: EmberdeepDaylight.Night fades the day grade out and eases the sun back to the old evening lamp, and
    // the sky's night palette takes over from its dusk palette. Full night is the look approved on 2026-12-03.
    [DefaultExecutionOrder(105)]
    public sealed class EmberdeepCampFinaleView : MonoBehaviour
    {
        public const float FallSeconds=EmberdeepFinaleFlow.DuskSeconds,RiseSeconds=1.6f;
        // Fireflies drift in a box over the island (island units), blinking.
        public const int Fireflies=22;
        static readonly Vector3 FlyMin=new(-1.9f,.25f,-2.7f),FlyMax=new(1.9f,1.7f,.4f);
        // Lanterns on the sign posts, camp-set metres (the posts stand at +-EmberdeepCamp.SignPostX).
        public const float LanternY=.26f,LanternScale=.7f;
        // Glow reach, metres: the campfire's pool and the lanterns'.
        public const float CampfireReach=.30f,LanternReach=.22f;
        static readonly Color CampfireLight=new(1.7f,.78f,.26f),LanternLight=new(1.2f,.78f,.34f);
        static readonly Color FlyCore=new(.9f,1f,.55f,1),FlyHalo=new(.65f,1f,.35f,.28f),LanternHalo=new(1f,.72f,.35f,.30f),FireHalo=new(1f,.55f,.18f,.16f),OrbHalo=new(.45f,.78f,1f,.22f);
        // The flock pops in one by one (seconds apart), dances on a shared beat with a per-sheep offset while
        // EmberdeepFinaleFlock says so (the gather, a jig), and otherwise faces the way it walks.
        public const float PopStagger=.22f,PopSeconds=.45f,DanceBeat=.62f,DanceHop=.08f;
        static readonly int NightId=Shader.PropertyToID("_EmberdeepNight");
        static readonly int[] GlowIds={Shader.PropertyToID("_EmberdeepGlowA"),Shader.PropertyToID("_EmberdeepGlowB"),Shader.PropertyToID("_EmberdeepGlowC")};
        static readonly int[] GlowColorIds={Shader.PropertyToID("_EmberdeepGlowColorA"),Shader.PropertyToID("_EmberdeepGlowColorB"),Shader.PropertyToID("_EmberdeepGlowColorC")};

        public float Night {get;private set;}
        public bool NightWanted {get;private set;}
        public bool IsNight=>Night>=.999f;
        public bool IsDay=>Night<=0;
        public float GatherClock {get;private set;}
        public Transform[] Lanterns=>lanterns;
        EmberdeepCamp camp;EmberdeepCampPlay play;EmberdeepImmersiveSky sky;EmberdeepDaylight daylight;
        EmberdeepFxBuilder fx;GameObject fxHost;
        Transform[] lanterns=System.Array.Empty<Transform>();
        readonly List<Transform> boardLanterns=new(),scan=new();
        float nextLanternScan;
        float clock;bool globalsSet,popSparkled;

        public void Initialize(EmberdeepCamp owner,EmberdeepCampPlay hands,EmberdeepImmersiveSky window)
        {
            camp=owner;play=hands;sky=window;daylight=owner.GetComponent<EmberdeepDaylight>();
            fxHost=new GameObject("Camp night glow and fireflies");fxHost.transform.SetParent(transform,false);
            fx=new EmberdeepFxBuilder(fxHost,"Camp night glow and fireflies");fx.Renderer.enabled=false;
            var art=EmberdeepArtLibrary.Load();
            if(art && camp.CampSet && art.Find("SignLantern"))
            {
                lanterns=new Transform[2];
                for(int side=0;side<2;side++)
                {
                    float x=(side==0?-1:1)*EmberdeepCamp.SignPostX;
                    // On the post's front face, the bracket toward the player.
                    var l=art.Create("SignLantern",camp.CampSet,new Vector3(x,LanternY,EmberdeepCamp.SignPostZ-.016f),LanternScale);
                    l.name="Night lantern "+(side==0?"left":"right");l.localRotation=Quaternion.Euler(0,90,0);
                    foreach(var r in l.GetComponentsInChildren<Renderer>(true))r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
                    l.gameObject.SetActive(false);lanterns[side]=l;
                }
            }
            if(play)play.FlockRendered+=OnFlockRendered;
        }
        public void Fall(){NightWanted=true;}
        public void Rise(){NightWanted=false;}
        // Tests and captures: straight to day or night.
        public void Snap(bool night){NightWanted=night;Night=night?1:0;Apply(0);}
        public void BeginGather(){GatherClock=0;popSparkled=false;}

        void LateUpdate()
        {
            // The fade keeps to the clock through slow frames (a load hitch, a throttled editor); the animation clock clamps.
            float fade=Mathf.Min(Time.unscaledDeltaTime,.25f),dt=Mathf.Min(Time.unscaledDeltaTime,.1f);
            float target=NightWanted?1:0;
            if(Night!=target)Night=Mathf.MoveTowards(Night,target,fade/(NightWanted?FallSeconds:RiseSeconds));
            Apply(dt);
        }
        public static float Ease(float night)=>Mathf.SmoothStep(0,1,night);
        void Apply(float dt)
        {
            clock+=dt;
            float n=Ease(Night);
            if(sky)sky.Night=n;
            if(daylight)daylight.Night=n;
            foreach(var l in lanterns)if(l && l.gameObject.activeSelf!=(n>0))l.gameObject.SetActive(n>0);
            bool shown=camp && camp.CampSet && camp.CampSet.gameObject.activeInHierarchy;
            if(n<=0 || !shown)
            {
                if(n<=0)ClearGlobals();else Shader.SetGlobalFloat(NightId,n);
                if(fx!=null)fx.Renderer.enabled=false;return;
            }
            Shader.SetGlobalFloat(NightId,n);globalsSet=true;
            // Glow A: the campfire, flickering, off while it is out. B, C: the post lanterns.
            float flicker=.82f+.12f*Mathf.Sin(clock*7.3f)+.06f*Mathf.Sin(clock*17.1f+1.3f);
            bool lit=play && play.Built && play.CampfireLit;
            var fire=play && play.Built?play.FireWorld(EmberdeepCampPlay.Campfire)+play.Frame.up*.03f:camp.CampSet.position;
            SetGlow(0,fire,CampfireReach,CampfireLight*(lit?flicker:0));
            for(int i=0;i<2;i++)
            {
                var glass=i<lanterns.Length && lanterns[i]?LanternGlass(lanterns[i]):camp.CampSet.position;
                SetGlow(i+1,glass,LanternReach,i<lanterns.Length && lanterns[i]?LanternLight*(.94f+.06f*Mathf.Sin(clock*3.1f+i*2)):Color.black);
            }
            RenderFx(n,fire,lit,flicker);
        }
        // The lantern's glass ball, world (EDV2_SignLantern: the glow at bracket-local (.06,-.034,0)).
        static Vector3 LanternGlass(Transform lantern)=>lantern.TransformPoint(new Vector3(.06f,-.034f,0));
        static void SetGlow(int i,Vector3 at,float reach,Color color)
        {
            Shader.SetGlobalVector(GlowIds[i],new Vector4(at.x,at.y,at.z,1/(reach*reach)));
            Shader.SetGlobalVector(GlowColorIds[i],new Vector4(color.r,color.g,color.b,1));
        }
        void ClearGlobals()
        {
            if(!globalsSet)return;globalsSet=false;
            Shader.SetGlobalFloat(NightId,0);
            for(int i=0;i<GlowIds.Length;i++){Shader.SetGlobalVector(GlowIds[i],Vector4.zero);Shader.SetGlobalVector(GlowColorIds[i],Vector4.zero);}
        }
        public static float GlobalNight=>Shader.GetGlobalFloat(NightId);

        void RenderFx(float n,Vector3 fire,bool lit,float flicker)
        {
            var cam=camp.Player?camp.Player.ViewCamera:null;
            if(!cam || fx==null){if(fx!=null)fx.Renderer.enabled=false;return;}
            var island=camp.CampIsland;
            var right=cam.transform.right;var up=cam.transform.up;
            fx.Renderer.transform.SetPositionAndRotation(Vector3.zero,Quaternion.identity);fx.Renderer.transform.localScale=Vector3.one;
            fx.Begin();
            if(lit)fx.Dot(fire+island.up*.03f,right,up,.07f*(.9f+.1f*flicker),Fade(FireHalo,n*flicker));
            foreach(var l in lanterns)if(l)
            {
                var g=LanternGlass(l);
                fx.Dot(g,right,up,.032f,Fade(LanternHalo,n));fx.Dot(g,right,up,.009f,Fade(new Color(1,.9f,.6f,.9f),n));
            }
            // The sign's own lanterns glow too; since the forest skin (2026-12-03) the board's orb socket instead.
            if(clock>=nextLanternScan)
            {
                nextLanternScan=clock+.5f;boardLanterns.Clear();
                if(camp.MenuRoot)camp.MenuRoot.GetComponentsInChildren(false,scan);
                foreach(var t in scan)if(t.name.StartsWith("EDV2_SignLantern") || t.name=="Forest orb")boardLanterns.Add(t);
            }
            foreach(var t in boardLanterns)if(t && t.gameObject.activeInHierarchy)
            {
                if(t.name=="Forest orb")fx.Dot(t.position,right,up,.05f,Fade(OrbHalo,n));
                else fx.Dot(LanternGlass(t),right,up,.024f,Fade(LanternHalo,n*.8f));
            }
            float unit=island?island.lossyScale.x:EmberdeepCamp.CampScale;
            for(int i=0;i<Fireflies;i++)
            {
                float h1=Hash(i*1.7f),h2=Hash(i*3.1f+.4f),h3=Hash(i*5.3f+.9f);
                // Slow Lissajous drift inside the box, each on its own rates.
                var p=new Vector3(
                    Mathf.Lerp(FlyMin.x,FlyMax.x,.5f+.5f*Mathf.Sin(clock*(.11f+.07f*h1)+h2*20)),
                    Mathf.Lerp(FlyMin.y,FlyMax.y,.5f+.5f*Mathf.Sin(clock*(.17f+.09f*h2)+h3*20)),
                    Mathf.Lerp(FlyMin.z,FlyMax.z,.5f+.5f*Mathf.Sin(clock*(.09f+.06f*h3)+h1*20)));
                var at=island?island.TransformPoint(p):p;
                float blink=Mathf.SmoothStep(0,1,Mathf.Clamp01(Mathf.Sin(clock*(1.1f+.8f*h1)+h2*30)*1.6f-.2f));
                if(blink<=.01f)continue;
                fx.Dot(at,right,up,.014f*unit/EmberdeepCamp.CampScale,Fade(FlyHalo,n*blink));
                fx.Dot(at,right,up,.0035f*unit/EmberdeepCamp.CampScale,Fade(FlyCore,n*blink));
            }
            fx.End();fx.Renderer.enabled=true;
        }
        static Color Fade(Color c,float k){c.a=Mathf.Clamp01(c.a*k);return c;}
        static float Hash(float x){float s=Mathf.Sin(x*127.1f+311.7f)*43758.5453f;return s-Mathf.Floor(s);}

        // ---- The gathered flock: pop in one by one, dance, wander (after EmberdeepCampPlay rendered it this frame) -------
        // EmberdeepSheepView turns a standing sheep to face the player; a wandering one keeps the heading it walked with
        // (EmberdeepFinaleFlock.Yaw), and dances only while the flock says so, swaying no further than it has room for.
        void OnFlockRendered(float dt)
        {
            if(!play || !play.FlockGathered)return;
            var flock=play.Flock;var scene=play.Scene;var wander=play.Wander;if(!flock || scene==null)return;
            GatherClock+=dt;
            if(!popSparkled && play.Effects)
            {
                popSparkled=true;var points=new Vector3[scene.Animals.Length];
                for(int i=0;i<points.Length;i++)points[i]=play.SheepWorld(i)+play.Frame.up*.02f;
                play.Effects.Celebrate(points,play.Frame.up,PopStagger*points.Length+.8f);
            }
            for(int i=0;i<flock.Count && i<scene.Animals.Length;i++)
            {
                var root=flock.SheepRoot(i);var a=scene.Animals[i];
                float appear=Mathf.Clamp01((GatherClock-i*PopStagger)/PopSeconds);
                if(appear<1)root.localScale*=Mathf.Max(.001f,Back(appear));
                bool walker=wander!=null && i<wander.Count;
                float yaw=walker?wander.Yaw[i]:0,sway=!walker?16:wander.State[i]==EmberdeepFinaleFlock.Mode.Jig?EmberdeepFinaleFlock.JigSway:wander.Sway[i];
                bool dancing=!walker || wander.Dancing(i);
                if(walker)root.localRotation=Quaternion.Euler(0,yaw,0);
                if(!dancing || flock.Hopping(i) || a.Affection>0 || a.HeldBy>=0 || a.OnFire)continue;
                float beat=GatherClock*Mathf.PI*2/DanceBeat+i*.9f;
                root.localPosition+=Vector3.up*Mathf.Abs(Mathf.Sin(beat))*DanceHop*appear;
                root.localRotation=Quaternion.Euler(0,yaw+Mathf.Sin(beat*.5f+i)*sway,Mathf.Sin(beat)*6);
                flock.Dance(i,beat,.15f);
            }
        }
        // Overshooting pop (ease-out back).
        static float Back(float t){const float c=1.9f;t-=1;return 1+(c+1)*t*t*t+c*t*t;}

        void OnDisable(){if(fx!=null)fx.Renderer.enabled=false;ForceClear();}
        void OnDestroy()
        {
            if(play)play.FlockRendered-=OnFlockRendered;
            ForceClear();fx?.Destroy();
        }
        void ForceClear(){globalsSet=true;ClearGlobals();if(sky)sky.Night=0;if(daylight)daylight.Night=0;}
        // A camp or test that ends mid-night never leaves the globals set (scene loads, domain reload).
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetGlobals(){Shader.SetGlobalFloat(NightId,0);}
    }
}
