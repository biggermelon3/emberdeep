Shader "Emberdeep/Soft Toy Animals"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct A {float4 positionOS:POSITION;float3 normalOS:NORMAL;half4 color:COLOR;UNITY_VERTEX_INPUT_INSTANCE_ID};
            struct V {float4 positionCS:SV_POSITION;float3 normal:TEXCOORD0;half4 color:COLOR;UNITY_VERTEX_OUTPUT_STEREO};
            V vert(A a){V o;UNITY_SETUP_INSTANCE_ID(a);UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);o.positionCS=TransformObjectToHClip(a.positionOS.xyz);o.normal=TransformObjectToWorldNormal(a.normalOS);o.color=a.color;return o;}
            // Time of day (LoopSpec §8.1, EmberdeepDaylight): board grade, rgb tint, a strength; unset 0 = none.
            float4 _EmberdeepDayGrade;
            half4 frag(V i):SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);float light=dot(normalize(i.normal),normalize(float3(-.4,.85,-.3)));float shade=lerp(.65,1.08,smoothstep(-.3,.7,light));
                half3 color=i.color.rgb*shade;
                color.rgb=lerp(color.rgb,color.rgb*_EmberdeepDayGrade.rgb,_EmberdeepDayGrade.a);
                return half4(color,1);
            }
            ENDHLSL
        }
    }
}
