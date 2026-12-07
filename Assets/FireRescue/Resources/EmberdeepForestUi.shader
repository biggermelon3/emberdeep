Shader "Emberdeep/Forest Sign"
{
    // Forest UI skin (owner item 10, 2026-12-03, D7-B). Boards: the owner's dark ivy canopy, UVs in metres so the leaves
    // are one size on every board, shaded under the branch frame; unframed plates get a thin bark edge. Buttons: the
    // owner's wooden plaque as a 3-slice in metres (ivy cap, mirrored-repeat middle, rim cap), night or natural tone,
    // with hover / dim / glow states. Unlit, like the UI it replaces.
    Properties
    {
        _BaseColor("Board tint",Color)=(.075,.17,.13,1)
        _BaseRef("Board tint reference (no tint)",Color)=(.075,.17,.13,1)
        _EdgeColor("Edge line",Color)=(.70,.54,.24,1)
        _Size("Size in metres",Vector)=(1,1,.02,0)
        _Radius("Corner radius",Float)=.02
        _Button("Button styling",Float)=0
        _Framed("Framed board",Float)=0
        [NoScaleOffset]_Canopy("Canopy fill (tiling)",2D)="black"{}
        [NoScaleOffset]_Bark("Bark (tiling)",2D)="gray"{}
        [NoScaleOffset]_Plaque("Plaque",2D)="white"{}
        _CanopyMetres("Canopy tile, metres",Float)=.42
        _CanopyGain("Canopy gain",Float)=1
        _Slice("Plaque slice: left cap, right cap (metres), repeats, mode (+1 portrait, +2 rim caps only)",Vector)=(.05,.03,1,0)
        _State("Tone (0 night, 1 natural), lift, dim, glow",Vector)=(0,0,0,0)
        _GlowColor("Glow",Color)=(1,.78,.4,1)
        _Night("Night plaque: wood, ivy",Vector)=(.17,.55,0,0)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor,_BaseRef,_EdgeColor,_GlowColor;
            float4 _Size,_Slice,_State,_Night;
            float _Radius,_Button,_Framed,_CanopyMetres,_CanopyGain;
            CBUFFER_END
            TEXTURE2D(_Canopy);SAMPLER(sampler_Canopy);
            TEXTURE2D(_Bark);SAMPLER(sampler_Bark);
            TEXTURE2D(_Plaque);SAMPLER(sampler_Plaque);
            // EDV2_UiPlaque.png (process_textures.py): the ivy cap ends at u .1907, the rim cap starts at u .8877.
            #define PLAQUE_L .1907
            #define PLAQUE_R .8877
            #define PLAQUE_ASPECT 4.4913
            struct A {float4 p:POSITION;UNITY_VERTEX_INPUT_INSTANCE_ID};
            struct V {float4 p:SV_POSITION;float3 local:TEXCOORD0;UNITY_VERTEX_OUTPUT_STEREO};
            V vert(A a){V o;UNITY_SETUP_INSTANCE_ID(a);UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);o.p=TransformObjectToHClip(a.p.xyz);o.local=a.p.xyz;return o;}
            half Luma(half3 c){return dot(c,half3(.2126,.7152,.0722));}
            half4 frag(V i):SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                // Distance to the rounded outline in metres.
                float2 p=i.local.xy*_Size.xy;
                float2 q=abs(p)-(_Size.xy*.5-_Radius);
                float inside=-(length(max(q,0))+min(max(q.x,q.y),0)-_Radius);
                float aa=max(fwidth(inside),.00015);
                // Screen derivatives up front, in uniform control flow.
                float2 px=ddx(p),py=ddy(p);
                float up=i.local.y+.5;
                bool face=i.local.z<-.499;
                // Walls and the back: dark bark, so a plate seen edge-on reads as a slab of wood.
                if(!face)return half4(SAMPLE_TEXTURE2D(_Bark,sampler_Bark,float2(p.x+p.y,i.local.z*_Size.z)/.07).rgb*.16,1);
                half3 col;
                if(_Button>.5)
                {
                    // Plaque 3-slice along the long side, from the ivy end; portrait plates stand it up. Short plates
                    // (no room for the ivy beside their label) and upright tiles use the rim cap at both ends instead.
                    float mode=_Slice.w;bool rimOnly=mode>1.5;bool portrait=fmod(mode,2)>.5;
                    float len=portrait?_Size.y:_Size.x;
                    float along=portrait?(_Size.y*.5-p.y):(p.x+_Size.x*.5);
                    float across=portrait?(p.x/_Size.x+.5):(p.y/_Size.y+.5);
                    float capL=_Slice.x,capR=_Slice.y,n=_Slice.z,mid=max(len-capL-capR,1e-4);
                    float u,scale;
                    float thick=portrait?_Size.x:_Size.y;
                    if(along>len-capR){scale=(1-PLAQUE_R)/capR;u=PLAQUE_R+(along-(len-capR))*scale;}
                    else if(rimOnly)
                    {
                        if(along<capL){scale=(1-PLAQUE_R)/capL;u=1-along*scale;}
                        else
                        {
                            // Native-density passes over the wood next to the rim cap, down and back (an even count, so
                            // both joints meet the caps at the same column).
                            scale=1/(PLAQUE_ASPECT*thick);float t=(along-capL)/mid*n;float k=floor(t);float f=t-k;
                            float span=mid/n*scale;u=PLAQUE_R-span*(fmod(k,2)<.5?f:1-f);
                        }
                    }
                    else if(along<capL){scale=PLAQUE_L/capL;u=along*scale;}
                    else
                    {
                        // Mirrored repeats (an odd count, so the last one runs into the rim cap the right way round).
                        scale=(PLAQUE_R-PLAQUE_L)*n/mid;float t=(along-capL)/mid*n;float k=floor(t);float f=t-k;
                        f=fmod(k,2)<.5?f:1-f;u=PLAQUE_L+f*(PLAQUE_R-PLAQUE_L);
                    }
                    // Gradients of the continuous mapping: no mip seams at the slice joints or the mirror folds.
                    float2 gx=portrait?float2(-px.y*scale,px.x/_Size.x):float2(px.x*scale,px.y/_Size.y);
                    float2 gy=portrait?float2(-py.y*scale,py.x/_Size.x):float2(py.x*scale,py.y/_Size.y);
                    half4 tex=SAMPLE_TEXTURE2D_GRAD(_Plaque,sampler_Plaque,float2(u,across),gx,gy);
                    half3 wood=tex.rgb;
                    // The ivy is yellow-green (g ~ r), the wood and its bark rim red-brown (g ~ .45 r, linear).
                    half leafy=smoothstep(.62,.85,wood.g/max(wood.r,.002));
                    half3 night=wood*lerp(_Night.x,_Night.y,leafy)*half3(.97,1,1.04);
                    col=lerp(night,wood*.92,saturate(_State.x));
                    // Outside the plaque's silhouette but inside the pill: its dark bark edge.
                    col=lerp(half3(.012,.007,.004),col,smoothstep(.3,.7,tex.a));
                    col*=.9+.16*up;
                    col*=1+_State.y;
                    col=lerp(col,Luma(col).xxx*.5,saturate(_State.z));
                    float rim=1-smoothstep(0,clamp(thick*.14,.003,.012),inside);
                    col+=_GlowColor.rgb*_State.w*(rim*.85+.06);
                }
                else
                {
                    // Canopy fill, a fixed per-board offset so neighbouring boards do not repeat leaf for leaf.
                    float2 uv=p/_CanopyMetres+frac(_Size.xy*float2(3.17,5.71));
                    half3 leaf=SAMPLE_TEXTURE2D(_Canopy,sampler_Canopy,uv).rgb;
                    half3 tint=clamp(_BaseColor.rgb/max(_BaseRef.rgb,1e-4),0,8);
                    col=leaf*tint*_CanopyGain*(.92+.14*up);
                    if(_Framed>.5)
                    {
                        // Soft shade under the branch frame and a faint inset line in the edge colour (outcome uses it).
                        col*=lerp(.32,1,smoothstep(.004,.055,inside));
                        float hair=smoothstep(.024-aa,.024+aa,inside)*(1-smoothstep(.0255-aa,.0255+aa,inside));
                        col=lerp(col,_EdgeColor.rgb*.75,hair*.18);
                    }
                    else
                    {
                        // A thin round bark edge with a groove inside it.
                        float b=clamp(min(_Size.x,_Size.y)*.09,.0025,.0065);
                        float band=1-smoothstep(b-aa,b+aa,inside);
                        half3 bark=SAMPLE_TEXTURE2D_GRAD(_Bark,sampler_Bark,p/.07,px/.07,py/.07).rgb;
                        half3 edge=bark*.42*(.45+.75*sin(saturate(inside/b)*3.14159)*(.75+.35*up));
                        col*=lerp(.45,1,smoothstep(b,b+.008,inside));
                        float hair=smoothstep(b+.0016-aa,b+.0016+aa,inside)*(1-smoothstep(b+.0028-aa,b+.0028+aa,inside));
                        col=lerp(col,_EdgeColor.rgb*.75,hair*.35);
                        col=lerp(col,edge,band);
                    }
                }
                return half4(col,1);
            }
            ENDHLSL
        }
    }
}
