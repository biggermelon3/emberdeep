// The rescued animals (Art/Animals, owner 2026-12-05): a palette texture (16x4 swatches, point sampled) lit like
// Emberdeep/V2 Surface, so they take the board's time of day, the Plan chalk and the camp night with everything else.
// Skinned meshes: no instancing (the SRP Batcher batches them), no shadow casting (the flock never cast shadows).
Shader "Emberdeep/V2 Critter"
{
    Properties
    {
        _BaseMap("Palette", 2D)="white"{}
        _BaseColor("Tint", Color)=(1,1,1,1)
        _Roughness("Roughness", Range(0,1))=.75
        _PlanGradeScale("Plan grade amount", Range(0,1))=1
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST; half4 _BaseColor; half _Roughness, _PlanGradeScale;
            CBUFFER_END
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            // The same globals as Emberdeep/V2 Surface (see there): Plan grade, camp night glows, time of day.
            float _EmberdeepPlanGrade; float4 _EmberdeepPlanFlood;
            float _EmberdeepNight; float4 _EmberdeepGlowA,_EmberdeepGlowB,_EmberdeepGlowC; half4 _EmberdeepGlowColorA,_EmberdeepGlowColorB,_EmberdeepGlowColorC;
            float4 _EmberdeepDayGrade;
            half3 EmberdeepGlow(float4 glow,half4 tint,float3 world,half3 n)
            {
                float3 d=glow.xyz-world;float d2=dot(d,d);
                half fall=saturate(1-d2*glow.w);fall*=fall;
                half facing=saturate(dot(n,(half3)(d*rsqrt(max(d2,1e-6))))*.65+.35);
                return tint.rgb*fall*facing;
            }
            half3 EmberdeepNightLight(half3 color,half3 pigment,float3 world,half3 n)
            {
                if(_EmberdeepNight<=0)return color;
                half3 glow=EmberdeepGlow(_EmberdeepGlowA,_EmberdeepGlowColorA,world,n)+EmberdeepGlow(_EmberdeepGlowB,_EmberdeepGlowColorB,world,n)
                    +EmberdeepGlow(_EmberdeepGlowC,_EmberdeepGlowColorC,world,n);
                return lerp(color,color*half3(.11,.14,.30),_EmberdeepNight)+pigment*glow*_EmberdeepNight;
            }
            half3 EmberdeepGrade(half3 color,float3 world)
            {
                if(_EmberdeepPlanGrade<=0)return color;
                half strength=_PlanGradeScale;
                float d=distance(world.xz,_EmberdeepPlanFlood.xz);
                half outside=smoothstep(_EmberdeepPlanFlood.w-.05,_EmberdeepPlanFlood.w,d);
                half lum=dot(color,half3(.299,.587,.114));
                half3 chalk=(lum*.55+.47)*half3(1,.985,.955)*lerp(half3(1,1,1),(half3)_EmberdeepDayGrade.rgb,(half)_EmberdeepDayGrade.a);
                color=lerp(color,chalk,_EmberdeepPlanGrade*outside*strength);
                half front=saturate(1-abs(d-_EmberdeepPlanFlood.w)/.05)*step(.001,_EmberdeepPlanFlood.w);
                return color+half3(1,.62,.30)*front*_EmberdeepPlanGrade*strength*.35;
            }
            struct Attributes { float4 positionOS:POSITION; float3 normalOS:NORMAL; float2 uv:TEXCOORD0; };
            struct Varyings { float4 positionCS:SV_POSITION; float3 world:TEXCOORD0; half3 normal:TEXCOORD1; float2 uv:TEXCOORD2; UNITY_VERTEX_OUTPUT_STEREO };
            Varyings vert(Attributes v)
            {
                Varyings o; UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.world=TransformObjectToWorld(v.positionOS.xyz); o.normal=TransformObjectToWorldNormal(v.normalOS);
                o.uv=TRANSFORM_TEX(v.uv,_BaseMap); o.positionCS=TransformWorldToHClip(o.world); return o;
            }
            half4 frag(Varyings i):SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                half3 n=normalize(i.normal), v=GetWorldSpaceNormalizeViewDir(i.world);
                Light sun=GetMainLight(TransformWorldToShadowCoord(i.world));
                half sky=saturate(n.y*.5+.5);
                half3 pigment=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv).rgb*_BaseColor.rgb;
                // Emberdeep/V2 Surface's soft toy light: wrapped warm key over a cool sky / warm ground ambient, a sky rim.
                half wrap=saturate(dot(n,sun.direction)*.56+.44);
                half direct=wrap*wrap*lerp(.42,1,sun.shadowAttenuation);
                half3 ambient=lerp(half3(.25,.21,.16),half3(.33,.42,.46),sky);
                half3 color=pigment*(ambient+sun.color*half3(1.04,.95,.80)*direct*.86);
                half fresnel=pow(1-saturate(dot(n,v)),3);
                color+=pigment*half3(.60,.78,.80)*fresnel*.34*sky;
                half3 h=normalize(sun.direction+v);
                half spec=pow(saturate(dot(n,h)),lerp(12,70,1-_Roughness));
                color+=sun.color*spec*(1-_Roughness)*.16;
                color=lerp(color,color*_EmberdeepDayGrade.rgb,_EmberdeepDayGrade.a);
                color=EmberdeepNightLight(color,pigment,i.world,n);
                color=EmberdeepGrade(color,i.world);
                return half4(color,1);
            }
            ENDHLSL
        }
    }
}
