Shader "Emberdeep/Hex Tiles"
{
    // Item 4 (2026-12-03) / D2 (2026-12-04): the whole board's hexagon tiles in ONE mesh and ONE draw
    // (EmberdeepHexTileView); every tile is a solid hex column. Everything that differs per tile rides on the vertices:
    //   COLOR     rgb pigment of the tile's kind (with a small per-tile shade; walls: a shade, or stone grey), a baked
    //             occlusion
    //   TEXCOORD0 z the part: 0 plain (boulders, stepping stones), 1 top, 2 side wall, 3 bevel, 4 decor (tile variety:
    //             x its height above its foot, for the wilt); w 1 on a border tile
    //             (outside the playable field: a little duller).
    //             top:   xy hex-local position in units of the top face's apothem (|edge| = 1)
    //             bevel: x 0 at the top's edge .. 1 at its foot on the hex edge (the seam)
    //             wall:  x depth under the column's bevel foot, y the column's depth (foot to bottom), arena units
    //   TEXCOORD1 (heat, wetness, scorch, ember) of what stands on the tile, as the V2 surface's _VertexState
    //   TEXCOORD2 x ground detail (moss/straw/lawn mottling), y stone, z water (0, or 1 + a 6-bit mask of the edges whose
    //             neighbour is river too or missing: water runs through those, a white shore lines the ones against land),
    //             w edge-band strength
    //   TEXCOORD3 x turf: on a grass tile's top a per-tile seed in .2..1 (the bed of grass its blades grow out of), else 0
    // Tile edges, per pixel (no texture, no extra pass; owner 2026-12-05: the dark seam and cream line read hard and black,
    // ref: soft light-brown boundaries that still show the hexagons): the top turns softly toward a light warm brown over
    // its outer band, the bevel carries that brown down to a gentle warm seam where it meets the neighbour's, and the
    // bevel's light is flattened toward the top's so the V reads as relief, not a black groove. Walls (same day, the step
    // walls between stepped tiles read black too): a light warm soil band under the bevel, deep enough that a whole step
    // is soil, lighter rock below with faint strata, fading to dark only toward the column's bottom; their light is
    // flattened a little toward the top's so a wall facing away from the sun isn't ambient only.
    // Same lighting, wetness, heat, scorch, forecast ember and Plan grade as "Emberdeep/V2 Sculpted Surface", so tiles and
    // trees stay one family; the time-of-day grade (_EmberdeepDayGrade, set by EmberdeepTimeOfDay) applies to the lit
    // colour, before firelight and ember.
    Properties
    {
        _EdgeColor("Edge: light brown", Color)=(.80,.68,.50,1)
        _EdgeTint("Edge: how far the edge turns brown", Range(0,1))=.60
        _EdgeFrom("Edge: band starts (hex distance)", Range(.5,1))=.74
        _GrassEdgeColor("Grass tile edge: green", Color)=(.64,.59,.30,1)
        _GrassEdgeFrom("Grass tile edge: band starts (where its turf thins)", Range(.5,1))=.72
        _GrassEdgeTint("Grass tile edge: how far it turns green", Range(0,1))=.85
        _SeamDark("Edge: seam darkening (bevel foot)", Range(0,1))=.24
        _BevelSoft("Edge: bevel light flattened toward the top's", Range(0,1))=.6
        // River (owner 2026-12-05, picked in the water colour preview; was (.10,.42,.52), (.92,.97,.98), .22, .35): lake blue,
        // a wider shore with almost no light of its own; the water's sky sheen is scaled to .55 in the frag.
        _WaterColor("River", Color)=(.12,.44,.70,1)
        _ShoreColor("River shore: the white rim along a bank", Color)=(.91,.96,1,1)
        _ShoreWidth("River shore: reach into the water (apothem units)", Range(.05,.5))=.37
        _ShoreGlow("River shore: self-light and grazing (fresnel) sheen", Range(0,1))=.04
        // Fake depth (owner 2026-12-05): opaque water has no depth texture (Quest), so each pixel takes its distance to the
        // nearest bank (the shore's edges) as depth: the middle darkens, and the shallows show a sand-and-pebble bed with
        // caustics, drawn in parallax under the surface so it sits below the water as the head moves. _DepthReach stays
        // <= 1 apothem so two linked river tiles agree along their shared edge.
        _DepthReach("River depth: bank to deep water (apothem units)", Range(.2,1))=.8
        _DepthDark("River depth: deep middle darkening", Range(0,.8))=.45
        _BedColor("River bed: sand and pebbles seen in the shallows", Color)=(.66,.60,.45,1)
        _BedShow("River bed: how clearly it shows in the shallows", Range(0,1))=.7
        _BedDepth("River bed: parallax depth (arena units)", Range(0,.4))=.15
        _WaterSide("River side: water shown on an exposed side, down to its bed (arena units)", Range(0,.4))=.15
        _SoilColor("Side: soil band", Color)=(.66,.54,.38,1)
        _RockColor("Side: rock", Color)=(.46,.40,.34,1)
        _DeepColor("Side: column bottom", Color)=(.05,.045,.045,1)
        _SoilDepth("Side: soil band depth (arena units)", Range(0,.5))=.20
        _DeepFrom("Side: dark fade starts (fraction of the column's depth)", Range(0,1))=.30
        _WallSoft("Side: light flattened toward the top's", Range(0,1))=.30
        _TurfColor("Turf: green (the owner's pick in the Tile Edges window)", Color)=(.52,.67,.24,1)
        _TurfReach("Turf: hex distance where it gives way to straw", Range(0,1))=.91
        _OutsideSaturation("Border tiles: saturation kept", Range(0,1))=.9
        _OutsideShade("Border tiles: brightness", Range(0,1.2))=.9
        _Roughness("Roughness", Range(0,1))=.85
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
            #pragma multi_compile_instancing
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            CBUFFER_START(UnityPerMaterial)
            half4 _EdgeColor, _WaterColor, _ShoreColor, _SoilColor, _RockColor, _DeepColor, _TurfColor;
            half _EdgeTint, _EdgeFrom, _SeamDark, _BevelSoft, _SoilDepth, _DeepFrom, _WallSoft, _Roughness, _PlanGradeScale, _OutsideSaturation, _OutsideShade, _TurfReach;
            half _ShoreWidth, _ShoreGlow;
            half4 _BedColor; half _DepthReach, _DepthDark, _BedShow, _BedDepth, _WaterSide;
            half4 _GrassEdgeColor; half _GrassEdgeFrom, _GrassEdgeTint;
            CBUFFER_END
            // Board clock + Plan grade globals, shared with the V2 surface (EmberdeepPlanLook).
            float _EmberdeepClock, _EmberdeepClockOn, _EmberdeepPlanGrade; float4 _EmberdeepPlanFlood;
            // Time of day (D4, EmberdeepTimeOfDay): rgb tint, a strength; unset = 0 = no effect.
            float4 _EmberdeepDayGrade;
            float EmberdeepTime(){return lerp(_Time.y,_EmberdeepClock,_EmberdeepClockOn);}
            half3 EmberdeepGrade(half3 color,float3 world,half strength)
            {
                if(_EmberdeepPlanGrade<=0)return color;
                strength*=_PlanGradeScale;
                float d=distance(world.xz,_EmberdeepPlanFlood.xz);
                half outside=smoothstep(_EmberdeepPlanFlood.w-.05,_EmberdeepPlanFlood.w,d);
                half lum=dot(color,half3(.299,.587,.114));
                // The chalk takes the time of day's tint too (as the V2 surface and creek do), so a dusk Plan isn't
                // neutral-white tiles under blue-tinted trees.
                half3 chalk=(lum*.55+.47)*half3(1,.985,.955)*lerp(half3(1,1,1),(half3)_EmberdeepDayGrade.rgb,(half)_EmberdeepDayGrade.a);
                color=lerp(color,chalk,_EmberdeepPlanGrade*outside*strength);
                half front=saturate(1-abs(d-_EmberdeepPlanFlood.w)/.05)*step(.001,_EmberdeepPlanFlood.w);
                return color+half3(1,.62,.30)*front*_EmberdeepPlanGrade*strength*.35;
            }
            struct Attributes { float4 positionOS:POSITION; float3 normalOS:NORMAL; half4 color:COLOR; float4 hex:TEXCOORD0; float4 state:TEXCOORD1; float4 surface:TEXCOORD2; float2 turf:TEXCOORD3; UNITY_VERTEX_INPUT_INSTANCE_ID };
            // local: xyz mesh (arena) position, w the turf seed.
            struct Varyings
            {
                float4 positionCS:SV_POSITION; float3 world:TEXCOORD0; half3 normal:TEXCOORD1; half4 color:TEXCOORD2;
                float4 hex:TEXCOORD3; half4 state:TEXCOORD4; half4 surface:TEXCOORD5; float4 local:TEXCOORD6; UNITY_VERTEX_OUTPUT_STEREO
            };
            float Hash(float2 p){return frac(sin(dot(p,float2(127.1,311.7)))*43758.5453);}
            float Noise(float2 p){float2 i=floor(p),f=frac(p);f=f*f*(3-2*f);
                return lerp(lerp(Hash(i),Hash(i+float2(1,0)),f.x),lerp(Hash(i+float2(0,1)),Hash(i+float2(1,1)),f.x),f.y);}
            // Turf strands: value noise squeezed `across` per unit one way and `along` the other, turned by `turn`.
            half Strands(float2 p,float turn,float across,float along)
            {
                float s,c;sincos(turn,s,c);
                return Noise(float2((c*p.x-s*p.y)*across,(s*p.x+c*p.y)*along));
            }
            Varyings vert(Attributes v)
            {
                Varyings o; UNITY_SETUP_INSTANCE_ID(v); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                // Tile variety (part 4, EmberdeepTileDecor.cs): a charred prop wilts toward its foot (UV0.x = its height
                // above the foot), so burnt flowers, reeds and mushrooms slump onto the black tile.
                float decor=saturate(1-abs(v.hex.z-4)*4);
                v.positionOS.y-=v.hex.x*decor*saturate(v.state.z)*.8;
                o.world=TransformObjectToWorld(v.positionOS.xyz); o.normal=TransformObjectToWorldNormal(v.normalOS);
                o.positionCS=TransformWorldToHClip(o.world);
                o.color=v.color; o.hex=v.hex; o.state=saturate(v.state); o.surface=v.surface; o.local=float4(v.positionOS.xyz,v.turf.x);
                return o;
            }
            half4 frag(Varyings i):SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                half3 n=normalize(i.normal), v=GetWorldSpaceNormalizeViewDir(i.world);
                Light sun=GetMainLight(TransformWorldToShadowCoord(i.world));
                half heat=i.state.x, wetness=i.state.y, scorch=i.state.z, ember=i.state.w;
                half outside=i.hex.w;
                // Part masks in full float: min-precision comparisons trip FXC (d3d11 with mobile defines).
                float part=i.hex.z;
                float top=saturate(1-abs(part-1)*4), wall=saturate(1-abs(part-2)*4), bevel=saturate(1-abs(part-3)*4);
                // The bevel's slope (~40 deg) lit as is put a dark band on the side facing away from the sun; a wall facing
                // away got ambient only (about a third of a top) and read black between stepped tiles.
                n=normalize(lerp(n,half3(0,1,0),(half)(bevel*_BevelSoft+wall*_WallSoft)));
                half detail=i.surface.x, stone=i.surface.y, water=saturate(i.surface.z), edgeStrength=i.surface.w;
                // Flat-top hexagon distance: 0 at the centre, 1 on every edge of the top face.
                float2 a=abs(i.hex.xy);
                float d=max(a.y,dot(a,float2(.8660254,.5)));
                float aa=fwidth(d)*1.3+1e-4;
                half3 pigment=i.color.rgb;
                // Ground: broad patches and fine flecks (as the V2 meadow), faded before they shimmer.
                float n1=Noise(i.world.xz*9.0),n2=Noise(i.world.xz*23.0+7.3);
                half patch=smoothstep(.30,.72,n1*.65+n2*.35);
                float fleck=Hash(floor(i.world.xz*260.0))-.5;
                fleck*=1-smoothstep(.25,1.1,fwidth(i.world.x*260.0)+fwidth(i.world.z*260.0));
                half3 ground=lerp(pigment*half3(.80,.92,.86),pigment*half3(1.16,1.10,.86),patch)*(1+fleck*.12);
                pigment=lerp(pigment,ground,detail*top);
                // Turf (grass tiles' tops, UV3.x; owner 2026-12-05, ref: a bed of grass the blades grow out of, blended with
                // them): two crossing layers of short strands, combed a little by a slow warp and turned per tile, in a
                // green a shade lighter than the blades (_TurfColor; EmberdeepGrassView keeps its blades deeper so they read
                // as 3D): shaded in the hollows, lit on the strands, now and then a dry straw one. Thinning toward the rim,
                // where the straw and then the brown edge band take over. Tile-local (hex.xy, apothem units: ~40 strands across a tile), so
                // the gym and the scaled arena match; strands fade to their mean before they get thinner than ~1.5 pixels
                // (derivatives taken outside the branch).
                {
                    float seed=i.local.w;
                    half fade=saturate(max(fwidth(i.hex.x),fwidth(i.hex.y))*30-.25);
                    half3 bed=pigment;half cover=0;
                    [branch] if(seed>.01 && top>.5)
                    {
                        float2 p=i.hex.xy+seed*float2(17.3,29.1);
                        p+=(float2(Noise(p*1.6),Noise(p*1.6+4.7))-.5)*.35;
                        float turn=seed*6.2832;
                        half s1=Strands(p,turn,20,4.5), s2=Strands(p+2.3,turn+1.2,24,5.5);
                        half strand=lerp(smoothstep(.52,.70,max(s1,s2*.94)),.36,fade);
                        half dry=smoothstep(.62,.85,Noise(p*3.1+8.0))*.6;
                        half3 hollow=_TurfColor.rgb*half3(.60,.64,.70);
                        half3 lit=lerp(_TurfColor.rgb*half3(1.05,1.04,.92),pigment*1.04,dry);
                        bed=lerp(hollow,lit,strand);
                        // Toward the rim the bed thins out instead of stopping: the hollows give way first over a wide band,
                        // the lit strands reach on into the straw (owner 2026-12-05: the pale ring read as a white edge;
                        // "narrower, blended more naturally").
                        half rag=Noise(p*5.5+3.0);
                        float rim=d+(rag-.5)*.14;
                        half hollows=1-smoothstep(_TurfReach-.20,_TurfReach-.02,rim);
                        half strands=1-smoothstep(_TurfReach-.08,_TurfReach+.06,rim-strand*.10);
                        cover=max(hollows,strands*strand);
                    }
                    pigment=lerp(pigment,bed,cover);
                }
                // Stone: grey gravel, darker cracks where the coarse noise crosses .5.
                half crack=1-smoothstep(0,.06+aa*4,abs(n1-.5));
                pigment=lerp(pigment,pigment*(.86+.28*n2)*(1-.32*crack*top),stone*(1-wall));
                // Side walls: soil band under the bevel (its lower edge wavy), rock below with faint strata, dark at the
                // column's bottom; rock tiles keep their stone grey all the way down. Noise in arena (mesh) units.
                // A river column's side (surface.z 1 on its walls; owner 2026-12-05: "the water's side should be water") is a
                // cut through the river: water from the surface down to _WaterSide, deepening, under a bright waterline that
                // breathes a little, with a thin line of bed sand at its foot; the bank's soil and rock follow below it.
                half wetSide=0;
                {
                    float below=i.hex.x, depth=max(i.hex.y,.05);
                    float along=i.local.x*1.7+i.local.z*1.3;
                    half w1=Noise(float2(along*2.2,i.local.y*3.0)), w2=Noise(float2(along*6.0+3.1,i.local.y*14.0));
                    float cut=_WaterSide*water*wall;
                    half soil=1-smoothstep(_SoilDepth*.75,_SoilDepth*1.25,max(0,below-cut)+(w1-.5)*.07);
                    half strata=smoothstep(.35,.65,w2)*.16;
                    half3 rock=_RockColor.rgb*(.88+.24*w1)*(1-strata);
                    half3 earth=_SoilColor.rgb*(.92+.16*w2);
                    half3 side=lerp(rock,earth,soil)*pigment;
                    half3 stoneSide=pigment*(.86+.24*w1)*(1-strata);
                    side=lerp(side,stoneSide,stone);
                    side=lerp(side,_DeepColor.rgb,smoothstep(_DeepFrom,1,below/depth)*.88);
                    half inWater=water*(1-smoothstep(cut-.01,cut,below));
                    half3 cutColor=_WaterColor.rgb*lerp(1.05,1-_DepthDark,saturate(below/max(cut,.01)));
                    float waterline=below-.004*sin(along*9.0+EmberdeepTime()*1.6);
                    cutColor+=half3(.80,.92,1)*(1-smoothstep(0,.012,waterline))*.45;
                    half sand=smoothstep(cut-.022,cut-.008,below)*(1-smoothstep(cut-.004,cut+.004,below));
                    cutColor=lerp(cutColor,_BedColor.rgb*.8,sand);
                    side=lerp(side,cutColor,inWater);
                    wetSide=inWater*wall;
                    pigment=lerp(pigment,side,wall);
                }
                // River: deep water with drifting ripples and, along every edge whose neighbour is not river, a soft white
                // shore (owner 2026-12-05: "white, like a fresnel; more real", in place of the 12-03 sand bank): brightest
                // at the waterline and falling off fast into the water, its reach breathing with the ripples and its froth
                // patchy, so it reads as the bright shallows and foam of a bank rather than a painted band (edge k faces
                // 30 + 60k degrees; its distance is 1 - p.n in apothem units). The lighting below adds its fresnel sheen.
                float t=EmberdeepTime();
                half ripple=sin(i.world.x*17.0+t*1.7+sin(i.world.z*9.0+t*.8)*1.4)*sin(i.world.z*13.0-t*1.3);
                half shore=0;
                half3 body=_WaterColor.rgb;
                // The bed's fine detail fades before it shimmers (mesh units; derivatives taken outside the branch).
                float bedAA=fwidth(i.local.x)+fwidth(i.local.z);
                if(water>0)
                {
                    float mask=max(0,i.surface.z-1)+.5;
                    float reach=max(_ShoreWidth*(1+.22*sin(t*1.1+i.world.x*19.0+i.world.z*15.0)+.18*ripple),.01);
                    half froth=.70+.30*Noise(i.world.xz*46.0+float2(t*.21,-t*.17));
                    float bank=2;
                    [unroll] for(int k=0;k<6;k++)
                    {
                        float angle=radians(30+60*k);
                        float toEdge=1-dot(i.hex.xy,float2(cos(angle),sin(angle)));
                        half linked=fmod(floor(mask/exp2(k)),2);
                        half fall=pow(saturate(1-toEdge/reach),2.4);
                        half lip=1-smoothstep(0,.035+aa,toEdge);
                        shore=max(shore,(1-linked)*saturate(fall*froth+lip*.6));
                        bank=min(bank,lerp(toEdge,2,linked));
                    }
                    // Fake depth (see _DepthReach): 0 at a bank .. 1 mid-channel. The bed is sampled in mesh units, pushed
                    // away along the view ray by its depth, so it shows under the surface rather than painted on it.
                    half deep=smoothstep(0,_DepthReach,bank),shallow=1-deep;
                    float3 vo=TransformWorldToObjectDir(v);
                    float2 bp=i.local.xz-vo.xz/max(vo.y,.3)*_BedDepth*deep;
                    half bedFine=1-smoothstep(.15,.6,bedAA*31.0);
                    half pb=Noise(bp*13.0),pb2=lerp(.5,Noise(bp*31.0+5.1),bedFine);
                    half3 bed=lerp(_BedColor.rgb*(.85+.2*pb2),_BedColor.rgb*half3(.72,.74,.76)*(.7+.5*pb2),smoothstep(.55,.75,pb));
                    float c1=sin(bp.x*19.0+sin(bp.y*13.0+t*.9)*1.6+t*1.2),c2=sin(bp.y*17.0+sin(bp.x*11.0-t*.7)*1.6-t);
                    half caustic=pow(saturate(.5+.25*(c1+c2)),5)*bedFine;
                    half3 seen=bed*(.45+.9*_WaterColor.rgb)+half3(.9,.95,.85)*caustic*.3*shallow;
                    body=_WaterColor.rgb*lerp(1-_DepthDark,1,shallow);
                    body=lerp(body,seen,_BedShow*shallow);
                }
                half3 river=lerp(body*(1+.10*ripple),_ShoreColor.rgb,shore*.85);
                pigment=lerp(pigment,river,water*top);
                // Edges: the top's outer band turns softly toward light brown, the bevel is that brown all the way down to a
                // slightly darker warm seam. Before the tile's state, so char and soak take the edge too (a burnt tile's
                // edge stays a shade browner than its middle).
                // A grass tile (turf seed in UV3, on its top and bevel) has a dark green edge instead (owner 2026-12-05: "the
                // edge dark green, not the ground"); on its top the band starts where the turf thins into straw and goes
                // further toward the tone, else the straw read as a pale ring outside the green.
                half grassTile=step(.01,i.local.w);
                half3 edgeTone=lerp(pigment,lerp(_EdgeColor.rgb,_GrassEdgeColor.rgb,grassTile),lerp(_EdgeTint,_GrassEdgeTint,grassTile));
                half band=smoothstep(lerp(_EdgeFrom,_GrassEdgeFrom,grassTile*top),1,d)*top*(1-water);
                pigment=lerp(pigment,edgeTone,saturate(band+bevel)*edgeStrength);
                pigment*=1-_SeamDark*smoothstep(.3,1,i.hex.x)*bevel;
                // Heat dries the ground amber, char turns it black, a soak darkens it (as the trees, §4.3/§4.6).
                pigment=lerp(pigment,half3(.40,.21,.06)+pigment*.18,step(.001,heat)*.55);
                pigment=lerp(pigment,half3(.075,.085,.08),scorch*.88);
                pigment=lerp(pigment,pigment*.50+half3(.013,.036,.036),wetness);
                // Outside the field: a little duller and darker (never paler), so the playable field reads first. Water
                // keeps its colour (a river must read as one on the border too).
                half lum=dot(pigment,half3(.299,.587,.114));
                pigment=lerp(pigment,lerp(lum.xxx,pigment,_OutsideSaturation)*_OutsideShade,outside*(1-water*saturate(top+wall)));
                // Baked occlusion: creases and the seams deeper and cooler.
                half baked=saturate(i.color.a);
                pigment*=lerp(half3(.52,.60,.74),half3(1,1,1),baked)*(.55+.45*baked);
                // Lighting: the main directional light (colour, direction, shadow; EmberdeepTimeOfDay moves it per level) and the
                // V2 surface's own sky/ground hemisphere ambient (the time's tone comes from the day grade below).
                half sky=saturate(n.y*.5+.5);
                half wrap=saturate(dot(n,sun.direction)*.56+.44);
                half direct=wrap*wrap*lerp(.42,1,sun.shadowAttenuation);
                half3 ambient=lerp(half3(.25,.21,.16),half3(.33,.42,.46),sky);
                half3 color=pigment*(ambient+sun.color*half3(1.04,.95,.80)*direct*.86);
                half fresnel=pow(1-saturate(dot(n,v)),3);
                color+=pigment*half3(.60,.78,.80)*fresnel*.30*sky*baked;
                // Water: rippled sky glint and a tight sun highlight; soaked ground gets a softer gloss.
                half3 h=normalize(sun.direction+v);
                // The glint rides a finer ripple too (a few wavelengths per tile): with the broad ripple alone a tile 9 cm
                // across caught the whole mirror highlight at once (stage 9 dusk: the key light mirrors into the seat's view
                // of the near-left river mouth) and read as a lit plate instead of sparkle.
                half fine=sin(i.world.x*230.0+t*2.1+sin(i.world.z*170.0+t*1.3)*1.6)*sin(i.world.z*260.0-t*1.7);
                half3 wn=normalize(n+half3(ripple*.10+fine*.14,0,cos(i.world.x*11.0+t*1.2)*.08+cos(i.world.x*190.0+i.world.z*120.0+t*1.9)*.12)*water*top);
                half glint=pow(saturate(dot(wn,h)),120)*water*top*(1-shore)*saturate(sun.direction.y*4);
                // The glint takes the sun's colour and strength and fades with a sun near the horizon (D4 dusk: a flat tile
                // otherwise caught the whole low reflection and went white).
                // The water's sky sheen at .55 (owner 2026-12-05, water colour preview): at full strength it washed the river
                // grey-blue.
                color+=half3(.75,.90,.95)*(glint*1.1*sun.shadowAttenuation*sun.color+(.06+fresnel*.45)*.55*water*top*(1-shore));
                // The water cut on a river column's side keeps a little of that sky light.
                color+=half3(.75,.90,.95)*.05*wetSide;
                // The shore keeps a little light of its own and brightens toward grazing views like a fresnel rim, so it
                // stays white under a canopy's shadow and at dusk (graded with the lit colour below).
                color+=_ShoreColor.rgb*shore*water*top*_ShoreGlow*(.35+fresnel*1.6)*sky;
                half spec=pow(saturate(dot(n,h)),lerp(12,70,1-_Roughness));
                color+=sun.color*spec*(1-_Roughness)*.12*(1-scorch);
                color+=half3(.62,.88,.92)*pow(saturate(dot(n,h)),40)*.45*wetness;
                // Time of day (D4 contract): grade the lit colour; firelight and ember below stay as they are.
                color.rgb=lerp(color.rgb,color.rgb*_EmberdeepDayGrade.rgb,_EmberdeepDayGrade.a);
                // Firelight and the forecast ember (§4.4) from what stands on the tile.
                half flicker=.78+.22*sin(t*6+i.world.z*40+i.world.x*31);
                color+=half3(1,.30,.03)*heat*.20*flicker*(1-wall);
                color+=half3(1,.34,.05)*ember*.16*(.65+.35*flicker)*(1-wall);
                color=EmberdeepGrade(color,i.world,1);
                return half4(color,1);
            }
            ENDHLSL
        }
    }
}
