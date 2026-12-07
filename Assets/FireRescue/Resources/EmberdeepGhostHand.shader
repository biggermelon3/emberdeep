// Tutorial ghost glove (EmberdeepGhostHand, round 2 2026-12-05 item 5): the player's own hand mesh drawn see-through.
// Pass 1 writes depth only, so pass 2 blends just the nearest surface: one clean shell, no inner fingers or far side
// showing through. Both passes draw both faces, so a mirrored demo (negative scale, water hand on the right) stays solid.
// Same baked glove panels as EmberdeepTrackedHand (vertex colour: R palm leather, G fingertip caps, B back panel, alpha 0
// marks a baked mesh), but as faint tone changes in one pale ice colour; a brighter rim keeps the outline readable.
// UV2 = (m along the hand from the wrist joint, 1 when baked): the wrist fades out over _WristFade, hiding the mesh's
// flat stub cap. Fixed soft key, not the scene's sun: the ghost reads the same at dusk, night and noon.
Shader "Emberdeep/Ghost Hand"
{
    Properties
    {
        _Tint("Ghost tint",Color)=(.58,.85,1,1)
        _RimTint("Rim tint",Color)=(.86,.98,1,1)
        _Alpha("Body alpha",Range(0,1))=.4
        _RimAlpha("Rim alpha",Range(0,1))=.92
        _Glow("Added glow",Range(0,1))=.16
        _WristFade("Wrist fade from, to (m along the hand)",Vector)=(-.008,.022,0,0)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent+10" "IgnoreProjector"="True" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
        half4 _Tint,_RimTint;
        half _Alpha,_RimAlpha,_Glow;
        float4 _WristFade;
        CBUFFER_END
        half WristFade(float2 along){return along.y>.5?smoothstep(_WristFade.x,_WristFade.y,along.x):1;}
        ENDHLSL
        Pass
        {
            Name "GhostDepth"
            Tags { "LightMode"="SRPDefaultUnlit" }
            Cull Off ZWrite On ZTest LEqual ColorMask 0
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            struct A { float4 positionOS:POSITION;UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 positionCS:SV_POSITION;UNITY_VERTEX_OUTPUT_STEREO };
            V vert(A input){V output;UNITY_SETUP_INSTANCE_ID(input);UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);output.positionCS=TransformObjectToHClip(input.positionOS.xyz);return output;}
            // The whole shell, faded wrist included: the hollow inside never shows through the fade.
            half4 frag(V input):SV_Target{UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);return 0;}
            ENDHLSL
        }
        Pass
        {
            Name "GhostGlove"
            Tags { "LightMode"="UniversalForward" }
            // Premultiplied, plus a little added light: on a bright daylight board a plain see-through tint washes out, so
            // the ghost also glows faintly (strongest at the rim), like a spirit rather than a second real hand.
            Cull Off ZWrite Off ZTest LEqual Blend One OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            struct A { float4 positionOS:POSITION;float3 normalOS:NORMAL;half4 color:COLOR;float2 along:TEXCOORD1;UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 positionCS:SV_POSITION;float3 world:TEXCOORD0;half3 normal:TEXCOORD1;half3 mask:TEXCOORD2;float2 along:TEXCOORD3;UNITY_VERTEX_OUTPUT_STEREO };
            V vert(A input)
            {
                V output;UNITY_SETUP_INSTANCE_ID(input);UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.world=TransformObjectToWorld(input.positionOS.xyz);
                output.normal=TransformObjectToWorldNormal(input.normalOS);
                // A mesh without baked panels reads white (alpha 1): no panels, plain ghost.
                output.mask=input.color.rgb*(1-input.color.a);
                output.along=input.along;
                output.positionCS=TransformWorldToHClip(output.world);return output;
            }
            half4 frag(V input):SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                half3 view=GetWorldSpaceNormalizeViewDir(input.world);
                half3 n=normalize(input.normal);
                // Only the nearest surface survives the depth pass. Shade it as if it faced the eye (the winding flips when
                // the demo is mirrored); one clearly facing away can only be a sliver of the inside: keep it faint.
                half facing=dot(n,view);
                half inside=1-smoothstep(-.35,-.1,facing);
                n=facing<0?-n:n;
                half palm=smoothstep(.40,.60,input.mask.r);
                half cap=smoothstep(.40,.60,input.mask.g);
                half panel=smoothstep(.38,.58,input.mask.b)*(1-palm);
                // Leather palm a little deeper, back panel and fingertip caps a little paler: the glove reads, faintly.
                half3 pigment=_Tint.rgb*lerp(half3(1,1,1),half3(.78,.86,.96),palm);
                pigment=lerp(pigment,half3(.93,.97,1),panel*.38+cap*.35);
                half seam=1-smoothstep(.5,1.6,abs(input.mask.r-.5)/max(fwidth(input.mask.r)*2.2,.0001));
                seam=max(seam,(1-smoothstep(.5,1.6,abs(input.mask.b-.48)/max(fwidth(input.mask.b)*2.2,.0001)))*(1-palm));
                pigment*=1-.22*seam;
                half key=saturate(dot(n,normalize(half3(-.35,.8,-.5)))*.5+.5);
                half3 color=pigment*(.72+.36*key*key);
                half rim=pow(1-saturate(dot(n,view)),2.4);
                color=lerp(color,_RimTint.rgb*1.15,rim*.7);
                half fade=WristFade(input.along)*lerp(1,.25,inside);
                half alpha=saturate(lerp(_Alpha,_RimAlpha,rim*(1-inside))*(1+.15*seam)*fade);
                half3 glow=_RimTint.rgb*_Glow*(.45+.55*rim)*fade;
                return half4(color*alpha+glow,alpha);
            }
            ENDHLSL
        }
    }
}
