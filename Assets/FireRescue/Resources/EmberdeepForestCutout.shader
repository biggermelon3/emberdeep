Shader "Emberdeep/Forest Cutout"
{
    // Forest UI skin (owner item 10, 2026-12-03): every ivy card and the orb socket of a board, one atlas
    // (EDV2_UiIvyAtlas.png), one draw. Alpha to coverage with a sharpened alpha (crisp, anti-aliased under 4x MSAA);
    // without MSAA it falls back to a plain cut. Vertex colour rgb = card brightness, a = orb glow weight; the glow
    // pulses inside the orb's water disc (its place in the atlas below). _OrbRecess 1 (the camp menu board, 2026-12-05):
    // the painted water becomes a dark recess for a real gem set in the socket (EmberdeepCamp.MenuGem), no glow.
    Properties
    {
        [NoScaleOffset]_MainTex("Ivy and orb atlas",2D)="white"{}
        _Tint("Ivy tint",Color)=(.72,.82,.66,1)
        _Cutoff("Alpha cut",Range(0,1))=.5
        _GlowColor("Orb glow",Color)=(.45,.80,1,1)
        _Glow("Orb glow strength, pulse, pulse speed",Vector)=(.55,.35,1.6,0)
        _OrbRecess("Orb water hidden (a gem sits in the socket)",Range(0,1))=0
        _RecessColor("Socket recess",Color)=(.018,.03,.032,1)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="TransparentCutout" "Queue"="AlphaTest" }
        Pass
        {
            Cull Off
            AlphaToMask On
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
            half4 _Tint,_GlowColor,_RecessColor;
            float4 _Glow;
            float _Cutoff,_OrbRecess;
            CBUFFER_END
            TEXTURE2D(_MainTex);SAMPLER(sampler_MainTex);
            // The orb's water disc in the atlas (process_textures.py): centre (u, v) and radius in UV.
            #define ORB_CENTRE float2(.49109,.14715)
            #define ORB_RADIUS .08186
            struct A {float4 p:POSITION;float2 uv:TEXCOORD0;half4 c:COLOR;UNITY_VERTEX_INPUT_INSTANCE_ID};
            struct V {float4 p:SV_POSITION;float2 uv:TEXCOORD0;half4 c:COLOR;UNITY_VERTEX_OUTPUT_STEREO};
            V vert(A a)
            {
                V o;UNITY_SETUP_INSTANCE_ID(a);UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.p=TransformObjectToHClip(a.p.xyz);o.uv=a.uv;o.c=a.c;return o;
            }
            half4 frag(V i):SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                half4 tex=SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,i.uv);
                // Sharpened alpha: a one-pixel ramp around the cut, so coverage gives a clean edge at any distance.
                half alpha=saturate((tex.a-_Cutoff)/max(fwidth(tex.a),1e-4)+.5);
                clip(alpha-.002);
                half orb=i.c.a;
                half3 col=tex.rgb*lerp(_Tint.rgb,half3(1,1,1),orb)*i.c.rgb;
                if(orb>0 && _OrbRecess>.5)
                {
                    // The painted water (and its rim glow) gives way to the socket's hollow, lit from the middle by the gem
                    // set in it (the orb's glow colour, pulsing) and dark under the wooden ring.
                    float d=length(i.uv-ORB_CENTRE)/ORB_RADIUS;
                    half hollow=1-smoothstep(.97,1.07,d);
                    half pulse=_Glow.x+_Glow.y*sin(_Time.y*_Glow.z);
                    half3 bowl=lerp(_GlowColor.rgb*.3*(.8+.4*pulse),_RecessColor.rgb,smoothstep(.15,.98,d));
                    col=lerp(col,bowl,hollow);
                }
                else if(orb>0)
                {
                    float d=length(i.uv-ORB_CENTRE)/ORB_RADIUS;
                    half pulse=_Glow.x+_Glow.y*sin(_Time.y*_Glow.z);
                    half disc=1-smoothstep(.55,1.02,d);
                    half spill=(1-smoothstep(1,1.7,d))*.22;
                    col+=_GlowColor.rgb*(disc+spill)*pulse*orb;
                }
                return half4(col,alpha);
            }
            ENDHLSL
        }
    }
}
