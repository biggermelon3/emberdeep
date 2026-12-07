using UnityEngine;

namespace FireRescue
{
    // LoopSpec §8.1 time of day (owner 2026-12-04, D4): the day moves on through the ten levels toward the night finale.
    // Each stage sits at an hour on one clock (StageHours); six keyframes on that clock, morning to dusk, give
    // - the sun: Light colour and intensity, elevation and azimuth over the board, shadow strength;
    // - the Unity ambient (only Unity-lit materials read it: the Emberdeep shaders keep their own sky/ground hemisphere and
    //   take the time's tone from the board grade);
    // - the sky window (EmberdeepImmersiveSky): gradient, the sun's glow and low disc, hills and clouds;
    // - the board grade, global _EmberdeepDayGrade (rgb tint, a strength; unset 0 = none):
    //   color.rgb=lerp(color.rgb,color.rgb*_EmberdeepDayGrade.rgb,_EmberdeepDayGrade.a) on the lit colour of the world
    //   shaders (V2 surface, hex tiles, creek, sheep). Flames, embers, heat bars, pins and UI stay ungraded.
    // EmberdeepDaylight applies a look to a scene. Night is the finale's alone (EmberdeepCampFinaleView): it falls from dusk.
    // Frames: the sun's azimuth/elevation are in the board's frame (fireground arena, camp set: +z away from the seat,
    // +x right), azimuth in degrees from +z toward +x and growing through the day (180 = behind the seat), so a lerp never
    // swings the long way round. The glow's azimuth/elevation are in the sky window's frame (forward = seat to board).
    // Sky colours are linear (the project is Linear and the sky shader writes them as they are); the sun colour is a Light
    // colour (sRGB, Unity converts). Budget: no light, camera, pass or texture; a few uniforms a level.
    public static class EmberdeepTimeOfDay
    {
        public enum Period { Morning, LateMorning, Afternoon, GoldenHour, Sunset, Dusk }

        public struct Look
        {
            public float Hour;
            public Color Sun;public float Intensity,Elevation,Azimuth,Shadow;
            public Color Ambient;
            public Color Horizon,Zenith;                     // sky gradient, linear
            public Color Glow;                               // sun glow rgb, linear; a: strength of the sun's disc
            public float GlowAzimuth,GlowElevation,GlowSpread;// degrees in the window's frame; spread 1 = the old evening glow
            public Color Hills,CloudBase,CloudTop;          // hills tint; cloud underside and top, linear
            public Color Grade;                              // board grade: rgb tint, a strength
        }

        // The default schedule by campaign position (stage 0-9, CLOVER MEADOW .. EMBERDEEP): 0-1 morning, 2-3 late morning, 4-5
        // afternoon, 6-7 golden hour, 8 sunset, 9 dusk (blue hour: still fully readable, the fires the brightest thing on the
        // board). Since LEVELDATA (2026-12-05) each level carries its hour (EmberdeepLevelAsset.Hour, exported from this
        // table); a level with Hour < 0 takes this schedule at its position (the last entry past the end).
        public static readonly float[] StageHours={7.5f,8.5f,10f,11.5f,13.5f,15f,17f,17.8f,18.7f,19.4f};
        // Period bands on the clock (start hour of LateMorning .. Dusk).
        static readonly float[] PeriodStarts={9.5f,12.5f,16.5f,18.4f,19.1f};

        public static readonly Look[] Keys=
        {
            // Morning: a cool clean light from the right, low enough for long-ish shadows; fresh blue sky, faint haze right.
            new Look{Hour=7.5f,Sun=new Color(1,.95f,.88f),Intensity=1f,Elevation=26,Azimuth=115,Shadow=.60f,Ambient=new Color(.62f,.69f,.72f),
                Horizon=new Color(.90f,.92f,.86f),Zenith=new Color(.40f,.69f,.95f),Glow=new Color(.08f,.075f,.05f,0),GlowAzimuth=48,GlowElevation=14,GlowSpread=.5f,
                Hills=new Color(.97f,1,1.04f),CloudBase=new Color(.86f,.87f,.90f),CloudTop=new Color(1,1,.98f),Grade=new Color(.97f,1,1.04f,1)},
            // Late morning: the sun climbs behind the seat (the old fixed lamp's direction); clear sky, neutral board.
            new Look{Hour=10.5f,Sun=new Color(1,.97f,.92f),Intensity=1.08f,Elevation=46,Azimuth=150,Shadow=.70f,Ambient=new Color(.64f,.70f,.70f),
                Horizon=new Color(.84f,.91f,.95f),Zenith=new Color(.30f,.62f,.95f),Glow=new Color(.05f,.05f,.045f,0),GlowAzimuth=55,GlowElevation=30,GlowSpread=.4f,
                Hills=new Color(1,1,1),CloudBase=new Color(.84f,.88f,.93f),CloudTop=new Color(1,1,1),Grade=new Color(1,1.01f,1.02f,1)},
            // Afternoon: high, behind-left; a touch warmer.
            new Look{Hour=14.5f,Sun=new Color(1,.95f,.86f),Intensity=1.06f,Elevation=44,Azimuth=205,Shadow=.72f,Ambient=new Color(.64f,.69f,.66f),
                Horizon=new Color(.90f,.91f,.86f),Zenith=new Color(.36f,.66f,.92f),Glow=new Color(.07f,.06f,.04f,0),GlowAzimuth=-52,GlowElevation=28,GlowSpread=.45f,
                Hills=new Color(1.02f,1,.95f),CloudBase=new Color(.88f,.86f,.83f),CloudTop=new Color(1,.99f,.95f),Grade=new Color(1.02f,1,.97f,1)},
            // Golden hour: low from the left, amber; the sun shows low over the left hills.
            new Look{Hour=17.5f,Sun=new Color(1,.83f,.60f),Intensity=1.06f,Elevation=24,Azimuth=248,Shadow=.66f,Ambient=new Color(.66f,.62f,.55f),
                Horizon=new Color(1,.85f,.60f),Zenith=new Color(.40f,.60f,.85f),Glow=new Color(.21f,.12f,.03f,.55f),GlowAzimuth=-36,GlowElevation=6,GlowSpread=.85f,
                Hills=new Color(1.06f,.93f,.76f),CloudBase=new Color(.95f,.72f,.52f),CloudTop=new Color(1,.92f,.76f),Grade=new Color(1.05f,.95f,.82f,1)},
            // Sunset: raking light from the left, orange sky, the disc just over the far hills.
            new Look{Hour=18.7f,Sun=new Color(1,.72f,.48f),Intensity=1f,Elevation=13,Azimuth=268,Shadow=.55f,Ambient=new Color(.58f,.50f,.50f),
                Horizon=new Color(1,.62f,.36f),Zenith=new Color(.30f,.40f,.68f),Glow=new Color(.30f,.12f,.02f,1),GlowAzimuth=-30,GlowElevation=-2,GlowSpread=.7f,
                Hills=new Color(.82f,.64f,.56f),CloudBase=new Color(.78f,.44f,.38f),CloudTop=new Color(1,.72f,.50f),Grade=new Color(1.03f,.88f,.74f,1)},
            // Dusk (blue hour): the sun is down; a weak cool sky light from high left, soft shadows, a pink afterglow.
            new Look{Hour=19.4f,Sun=new Color(.68f,.76f,1),Intensity=.95f,Elevation=32,Azimuth=282,Shadow=.22f,Ambient=new Color(.38f,.42f,.56f),
                Horizon=new Color(.50f,.36f,.48f),Zenith=new Color(.10f,.15f,.34f),Glow=new Color(.20f,.07f,.10f,0),GlowAzimuth=-26,GlowElevation=-4,GlowSpread=.55f,
                Hills=new Color(.36f,.36f,.52f),CloudBase=new Color(.26f,.22f,.36f),CloudTop=new Color(.62f,.42f,.52f),Grade=new Color(.80f,.86f,1,1)},
        };

        // The fixed evening lamp before 2026-12-04: the legacy tool flow keeps it, and the finale's night eases the lamp
        // back to it so the approved night look is unchanged at full night.
        public static readonly Color EveningSun=new(1,.91f,.79f);
        public const float EveningIntensity=1.1f,EveningShadow=.72f;
        public static readonly Vector3 EveningEuler=new(48,-35,0);

        public static int StageCount=>EmberdeepLevels.Count;
        // The hour of the campaign's level at a stage. -1 (no level played yet: a fresh camp or menu) is the first level's.
        public static float HourFor(int stage)
        {
            var level=EmberdeepLevels.Count>0?EmberdeepLevels.For(Mathf.Max(0,stage)):null;
            return HourOf(level,Mathf.Max(0,stage));
        }
        // A level's own hour, else the default schedule at that position.
        public static float HourOf(EmberdeepLevel level,int stage)=>level!=null && level.Hour>=0?level.Hour:StageHours[Mathf.Clamp(stage,0,StageHours.Length-1)];
        public static Period PeriodAt(float hour)
        {
            int p=0;while(p<PeriodStarts.Length && hour>=PeriodStarts[p])p++;
            return (Period)p;
        }
        public static Period PeriodFor(int stage)=>PeriodAt(HourFor(stage));
        public static Look ForStage(int stage)=>At(HourFor(stage));
        public static Look At(float hour)
        {
            if(hour<=Keys[0].Hour)return Keys[0];
            for(int i=1;i<Keys.Length;i++)
                if(hour<=Keys[i].Hour)return Lerp(Keys[i-1],Keys[i],Mathf.InverseLerp(Keys[i-1].Hour,Keys[i].Hour,hour));
            return Keys[^1];
        }
        public static Look Lerp(in Look a,in Look b,float t)
        {
            static Color C(Color x,Color y,float k)=>Color.LerpUnclamped(x,y,k);
            static float F(float x,float y,float k)=>Mathf.LerpUnclamped(x,y,k);
            t=Mathf.Clamp01(t);
            return new Look
            {
                Hour=F(a.Hour,b.Hour,t),Sun=C(a.Sun,b.Sun,t),Intensity=F(a.Intensity,b.Intensity,t),Elevation=F(a.Elevation,b.Elevation,t),
                Azimuth=F(a.Azimuth,b.Azimuth,t),Shadow=F(a.Shadow,b.Shadow,t),Ambient=C(a.Ambient,b.Ambient,t),
                Horizon=C(a.Horizon,b.Horizon,t),Zenith=C(a.Zenith,b.Zenith,t),Glow=C(a.Glow,b.Glow,t),
                GlowAzimuth=F(a.GlowAzimuth,b.GlowAzimuth,t),GlowElevation=F(a.GlowElevation,b.GlowElevation,t),GlowSpread=F(a.GlowSpread,b.GlowSpread,t),
                Hills=C(a.Hills,b.Hills,t),CloudBase=C(a.CloudBase,b.CloudBase,t),CloudTop=C(a.CloudTop,b.CloudTop,t),Grade=C(a.Grade,b.Grade,t),
            };
        }
        // Toward the sun in the board's frame, and the directional light's local rotation that shines from there.
        public static Vector3 SunDirection(float elevation,float azimuth)
        {
            float e=elevation*Mathf.Deg2Rad,a=azimuth*Mathf.Deg2Rad;
            return new Vector3(Mathf.Sin(a)*Mathf.Cos(e),Mathf.Sin(e),Mathf.Cos(a)*Mathf.Cos(e));
        }
        public static Quaternion SunRotation(in Look look)=>Quaternion.LookRotation(-SunDirection(look.Elevation,look.Azimuth),Vector3.up);
        // Rough brightness of a sunlit, sky-facing board surface under a look (the V2 surface's hemisphere top + the wrapped
        // key at full facing, graded), relative units: tests keep the day's curve falling toward dusk.
        public static float BoardBrightness(in Look look)
        {
            var sun=look.Sun.linear*look.Intensity;
            var lit=new Vector3(.33f+sun.r*1.04f*.86f,.42f+sun.g*.95f*.86f,.46f+sun.b*.80f*.86f);
            var g=look.Grade;float k=g.a;
            lit=new Vector3(lit.x*Mathf.Lerp(1,g.r,k),lit.y*Mathf.Lerp(1,g.g,k),lit.z*Mathf.Lerp(1,g.b,k));
            return Luminance(lit);
        }
        public static float SkyBrightness(in Look look)=>(Luminance(look.Horizon)+2*Luminance(look.Zenith))/3;
        static float Luminance(Vector3 c)=>c.x*.299f+c.y*.587f+c.z*.114f;
        static float Luminance(Color c)=>c.r*.299f+c.g*.587f+c.b*.114f;

        // The stage the fireground showed last this session (-1: none yet): the camp shows its time.
        public static int LastPlayedStage {get;set;}=-1;

        public static readonly int DayGradeId=Shader.PropertyToID("_EmberdeepDayGrade");
        public static Vector4 GlobalGrade=>Shader.GetGlobalVector(DayGradeId);
        public static void ClearGlobals()=>Shader.SetGlobalVector(DayGradeId,Vector4.zero);
        // A scene or test that ends mid-level never leaves the grade set (scene loads, domain reload, other games).
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetSession(){LastPlayedStage=-1;ClearGlobals();}
    }
}
