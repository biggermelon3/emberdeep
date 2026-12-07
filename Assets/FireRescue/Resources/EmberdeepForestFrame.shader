Shader "Emberdeep/Forest Frame"
{
    // Forest UI skin (owner item 10, 2026-12-03): the round bark branches of a board's frame (EmberdeepForestFrameMesh).
    // UVs come in bark tiles (metres / tile, so no stretch); vertex colour: r = moss, g = occlusion, b = lashing cord.
    // Lit by one fixed key from the upper left front in the frame's own space (board-local metres), so every board is
    // lit the same wherever it hangs, and the branches read round.
    Properties
    {
        [NoScaleOffset]_Bark("Bark (tiling)",2D)="gray"{}
        [NoScaleOffset]_BarkMoss("Mossy bark (tiling)",2D)="gray"{}
        _BarkTint("Bark tint",Color)=(.85,.76,.72,1)
        _MossTint("Moss bark tint",Color)=(.82,.84,.70,1)
        _CordTint("Lashing cord tint",Color)=(.42,.47,.27,1)
        _Light("Key light (frame space), ambient",Vector)=(-.42,.78,-.46,.36)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            Cull Back
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
            half4 _BarkTint,_MossTint,_CordTint;
            float4 _Light;
            CBUFFER_END
            TEXTURE2D(_Bark);SAMPLER(sampler_Bark);
            TEXTURE2D(_BarkMoss);SAMPLER(sampler_BarkMoss);
            struct A {float4 p:POSITION;float3 n:NORMAL;float2 uv:TEXCOORD0;half4 c:COLOR;UNITY_VERTEX_INPUT_INSTANCE_ID};
            struct V {float4 p:SV_POSITION;float3 n:TEXCOORD0;float2 uv:TEXCOORD1;half4 c:COLOR;UNITY_VERTEX_OUTPUT_STEREO};
            V vert(A a)
            {
                V o;UNITY_SETUP_INSTANCE_ID(a);UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.p=TransformObjectToHClip(a.p.xyz);o.n=a.n;o.uv=a.uv;o.c=a.c;return o;
            }
            half4 frag(V i):SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float3 n=normalize(i.n);
                half3 bark=SAMPLE_TEXTURE2D(_Bark,sampler_Bark,i.uv).rgb*_BarkTint.rgb;
                half3 moss=SAMPLE_TEXTURE2D(_BarkMoss,sampler_BarkMoss,i.uv*1.3).rgb*_MossTint.rgb;
                half3 col=lerp(bark,moss,i.c.r);
                // Lashing cord: twisted fibre stripes across the cord, greenish like the reference's bindings.
                half fibre=.75+.25*sin(i.uv.x*40+i.uv.y*14);
                col=lerp(col,_CordTint.rgb*fibre*(.8+.4*dot(bark,half3(.2126,.7152,.0722))),i.c.b);
                float3 l=normalize(_Light.xyz);
                half wrap=saturate((dot(n,l)+.25)/1.25);
                half lit=_Light.w+(1-_Light.w)*wrap*wrap;
                // A cool moonlit rim from below-behind, faint.
                half rim=pow(saturate(1-abs(n.z)),3)*saturate(-n.y+.2)*.12;
                col=col*lit*i.c.g+rim*half3(.35,.45,.6)*i.c.g;
                return half4(col,1);
            }
            ENDHLSL
        }
    }
}
