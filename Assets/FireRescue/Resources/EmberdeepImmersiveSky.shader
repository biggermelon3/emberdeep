Shader "Emberdeep/Rising Forest Sky"
{
    Properties
    {
        _Reveal("Bottom to top reveal",Range(0,1))=0 _Night("Camp finale night",Range(0,1))=0
        // Time of day (LoopSpec §8.1, EmberdeepImmersiveSky.SetDay). Linear values; the defaults are the fixed evening before
        // 2026-12-04 (its glow was world-relative, now in the window's frame).
        _SkyHorizon("Horizon (linear)",Vector)=(.98,.90,.74,0)
        _SkyZenith("Zenith (linear)",Vector)=(.42,.72,.92,0)
        _SunGlow("Sun glow rgb, a = sun disc",Vector)=(.20,.12,.02,0)
        _SunGlowAt("Glow azimuth, elevation (rad, window frame), spread",Vector)=(-.9,.02,1,0)
        _HillTint("Hills tint",Vector)=(1,1,1,0)
        _CloudBase("Cloud underside (linear)",Vector)=(.93,.82,.72,0)
        _CloudTop("Cloud top (linear)",Vector)=(1,.98,.90,0)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Background" }
        Pass
        {
            Name "ViewRelativeSky"
            Tags { "LightMode"="UniversalForward" }
            Cull Front ZWrite Off ZTest LEqual
            Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
            ColorMask RGBA
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma target 3.0
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
            float _Reveal,_SkyTime,_Night;float4 _MaskForward,_MaskRight,_RevealRange,_MaskAxis,_MaskCos;
            float4 _SkyHorizon,_SkyZenith,_SunGlow,_SunGlowAt,_HillTint,_CloudBase,_CloudTop;
            CBUFFER_END
            float puff(float2 p,float2 c,float2 radius){return length((p-c)/radius)-1;}
            float hash21(float2 p){p=frac(p*float2(123.34,456.21));p+=dot(p,p+45.32);return frac(p.x*p.y);}
            struct A { float4 positionOS:POSITION;UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 positionCS:SV_POSITION;float3 world:TEXCOORD0;UNITY_VERTEX_OUTPUT_STEREO };
            V vert(A a){V o;UNITY_SETUP_INSTANCE_ID(a);UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);o.world=TransformObjectToWorld(a.positionOS.xyz);o.positionCS=TransformWorldToHClip(o.world);return o;}
            half4 frag(V i):SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float3 d=-GetWorldSpaceNormalizeViewDir(i.world);
                float elevation=asin(clamp(d.y,-1,1));
                float coverage=smoothstep(_MaskCos.x,_MaskCos.y,dot(d,_MaskAxis.xyz));
                coverage*=1-smoothstep(1.22,1.36,abs(elevation));
                float edge=lerp(_RevealRange.x-.15,_RevealRange.y+.15,smoothstep(0,1,_Reveal));
                float alpha=coverage*(1-smoothstep(edge-.1,edge+.1,elevation));
                clip(alpha-.001);
                float azimuth=atan2(d.x,d.z);
                // The window's frame: forward = the seat toward the board (horizontal), right. World axes before the first Tick.
                float3 fw=_MaskForward.xyz,rt=_MaskRight.xyz;
                if(dot(fw,fw)<.01){fw=float3(0,0,1);rt=float3(1,0,0);}
                half3 color=lerp((half3)_SkyHorizon.rgb,(half3)_SkyZenith.rgb,smoothstep(-.10,.42,elevation));
                // The sun's glow on the board's sun side (EmberdeepTimeOfDay: morning right, afternoon left, sunset low left).
                float glowAz=atan2(dot(d,rt),dot(d,fw))-_SunGlowAt.x;glowAz=atan2(sin(glowAz),cos(glowAz));
                float glowEl=elevation-_SunGlowAt.y;
                color+=(half3)_SunGlow.rgb*exp(-8*_SunGlowAt.z*(glowAz*glowAz*.35+glowEl*glowEl*3));
                float aa=max(fwidth(elevation)*1.5,.003);
                // A low sun's disc (golden hour, sunset): pale gold, warmer near the hills, brighter than the warm horizon round it;
                // the hills drawn below cover it.
                // Uniform branch: skipped by day.
                if(_SunGlow.a>0)
                {
                    float3 s=(fw*cos(_SunGlowAt.x)+rt*sin(_SunGlowAt.x))*cos(_SunGlowAt.y)+float3(0,sin(_SunGlowAt.y),0);
                    float sd=acos(clamp(dot(d,s),-1,1));
                    half sunDisc=1-smoothstep(.026-aa,.026+aa,sd);
                    color+=half3(.9,.5,.18)*exp(-sd*16)*.18*(half)_SunGlow.a;
                    color=lerp(color,lerp(half3(1,.95,.78),half3(1,.98,.90),saturate(_SunGlowAt.y*8)),sunDisc*(half)_SunGlow.a);
                }
                // Night (LoopSpec §9 finale, EmberdeepImmersiveSky.Night): deep blue over a faint horizon glow, a third of the
                // star cells lit and twinkling, and a moon set off the window's forward, so it is in the window wherever the
                // camp was placed. Uniform branch: the day sky (0) skips it.
                half night=(half)saturate(_Night);
                if(night>0)
                {
                    half3 dark=lerp(half3(.035,.045,.10),half3(.004,.008,.03),smoothstep(-.08,.55,elevation));
                    float2 g=float2(azimuth,elevation)*46;float2 cell=floor(g);
                    float lit=step(.72,hash21(cell));
                    float2 at=float2(hash21(cell+7.1),hash21(cell+3.3))*.7+.15;
                    float px=max(max(fwidth(g.x),fwidth(g.y)),.001);
                    float r=length(g-cell-at),size=.035+.05*hash21(cell+1.9);
                    float star=lit*saturate((size+px-r)/(2*px))*(.55+.45*sin(_SkyTime*(1.3+2.1*hash21(cell+5.7))+hash21(cell)*40));
                    star*=smoothstep(.0,.16,elevation);
                    float3 m=normalize(fw*cos(.52)+rt*sin(.52));m=m*cos(.17)+float3(0,sin(.17),0); // 30 deg right, 10 up: beside the sign, not behind it
                    float md=acos(clamp(dot(d,m),-1,1));
                    float disc=1-smoothstep(.032-aa,.032+aa,md);
                    dark+=half3(.10,.13,.24)*exp(-md*7)*.6;
                    dark=lerp(dark+half3(.85,.88,1)*star*(1-disc),half3(.97,.95,.86)-half3(.10,.10,.08)*smoothstep(.0,.032,md),disc);
                    color=lerp(color,dark,night);
                }
                // Broad painted hills connect the sky palette to the miniature (moonlit silhouettes at night).
                float hills=-.20+.055*sin(azimuth*3+.7)+.026*sin(azimuth*7);
                float farHills=-.11+.045*sin(azimuth*2.3+2.1)+.02*sin(azimuth*5.1);
                half3 hillTint=(half3)_HillTint.rgb;
                color=lerp(color,lerp(half3(.70,.82,.74)*hillTint,half3(.020,.030,.055),night),1-smoothstep(farHills-aa,farHills+aa,elevation));
                color=lerp(color,lerp(half3(.47,.68,.50)*hillTint,half3(.012,.022,.032),night),1-smoothstep(hills-aa,hills+aa,elevation));
                // The nearest ridge carries a soft conifer tree line.
                float nearHills=-.38+.06*sin(azimuth*4-1.5)+.014*abs(sin(azimuth*38))*smoothstep(.2,.8,sin(azimuth*5+1));
                color=lerp(color,lerp(half3(.30,.52,.33)*hillTint,half3(.006,.012,.016),night),1-smoothstep(nearHills-aa,nearHills+aa,elevation));
                // Six world-oriented cloud groups, each a union of rounded lobes.
                // Distance derivatives soften every contour at the headset pixel footprint.
                float cloud=10,cloudY=0;
                [unroll] for(int k=0;k<6;k++)
                {
                    float centre=k*1.0472-2.6+_SkyTime*(.006+.0015*sin(k*2.1));
                    float x=atan2(sin(azimuth-centre),cos(azimuth-centre));
                    float y=elevation-(.25+.13*sin(k*2.4)+.008*sin(_SkyTime*.18+k));
                    float2 p=float2(x,y);
                    float c=puff(p,float2(0,0),float2(.19,.065));
                    c=min(c,puff(p,float2(-.11,.025),float2(.10,.075)));
                    c=min(c,puff(p,float2(-.025,.065),float2(.10,.10)));
                    c=min(c,puff(p,float2(.08,.04),float2(.095,.08)));
                    c=min(c,puff(p,float2(.16,.002),float2(.07,.05)));
                    if(c<cloud){cloud=c;cloudY=y;}
                }
                float cloudAA=max(fwidth(cloud),.015);
                half3 cloudColor=lerp(lerp((half3)_CloudBase.rgb,half3(.03,.04,.075),night),lerp((half3)_CloudTop.rgb,half3(.08,.10,.17),night),smoothstep(-.035,.065,cloudY));
                color=lerp(color,cloudColor,(1-smoothstep(-cloudAA,cloudAA,cloud))*(1-.25*night));
                return half4(color,alpha);
            }
            ENDHLSL
        }
    }
}
