using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace FireRescue
{
    // The board's hexagon tiles, presentation only. Item 4 (owner 2026-12-03: "visible, like in Civilization ... every
    // tile ... should follow this hexagon tile system and I should clearly see each tile"): EVERY tile of the board
    // (FireRun.Board: the level's field plus the border tiles) is drawn in one mesh, once, with "Emberdeep/Hex Tiles".
    // D2 (owner 2026-12-04; refs: chunky low-poly strategy-game tiles with dark earth sides, and a cosy tile-placement
    // cluster with an irregular outline): every tile is a SOLID HEX COLUMN and the cluster is the island itself (the
    // authored terrain is hidden, EmberdeepBoardFit):
    //   - a flat top in its kind's colour at its kind's height (TopOf: the field at Top as before, rocks RockRise higher,
    //     river water RiverDrop lower, border lawn BorderDrop lower so the play area stands a hair proud), turning softly
    //     toward a light warm brown over its outer band (shader; owner 2026-12-05 replaced the cream line and dark seam:
    //     "too hard and black", ref: soft light-brown boundaries that still show the hexagons);
    //   - a small bevel all round (BevelIn x BevelDrop) in that brown: neighbouring bevels meet on the shared edge in a
    //     shallow V, the seam (the shader darkens each bevel's foot a little). River tiles have none, so a river reads as
    //     one water surface;
    //   - side walls ONLY where a side shows (vertex budget): down to a lower neighbour's bevel foot, and where there is no
    //     neighbour (the island's edge, notches) down to the column's bottom. Edge columns hang EdgeDepthMin..Max deep by
    //     a lattice hash (interior ones InteriorBottom), and a deeper column also shows its side below a shallower
    //     neighbour, so from the seat the near edge reads as hex columns. The shader paints walls as a light warm soil band
    //     under the bevel (a whole step is soil), lighter rock lower down, fading to dark only near the column's bottom;
    //     rock tiles have stone sides (owner 2026-12-05: the dark step walls read hard, as the seams had).
    // Rock tiles carry faceted boulders and sheep lanes get stepping stones across river tiles, in the same mesh. Border
    // tiles are a little duller (the shader's `outside`), so the playable field reads first.
    // Per-tile state (heat, wetness, scorch, forecast ember of what stands on a field tile) goes in UV1 as for the grass
    // (EmberdeepGrassView), on the top and bevel; UV1 is re-uploaded only when a tile's look changes. The mesh and
    // material are reused across levels.
    public sealed partial class EmberdeepHexTileView : MonoBehaviour
    {
        // Forest units (x FireMiniature.Scale = metres). Top: the field's tile tops, just over the ground every tree, sheep
        // and piece stands on (y 0); unchanged since 12-02. RiverDrop .035 -> .07 (owner 2026-12-05: the water a little
        // lower than the other tiles, with the shader's fake depth; its banks now show a soil step). *tune*
        public const float Top=.015f,RockRise=.05f,RiverDrop=.07f,BorderDrop=.018f;
        // Ford stones stay where they stood over the .035 river (the sheep's lane height) and reach down to the lower water.
        const float FordRise=RiverDrop-.035f;
        // The bevel: BevelIn in from the hex edge, BevelDrop down to its foot on the edge, where the neighbour's meets it.
        public const float BevelIn=.024f,BevelDrop=.018f;
        // Column bottoms: edge columns (a missing neighbour) EdgeDepthMin..EdgeDepthMax under y 0, interior ones InteriorBottom
        // (never seen from above; it only closes the solid where an edge column hangs deeper).
        public const float EdgeDepthMin=.50f,EdgeDepthMax=1.0f,InteriorBottom=-.30f;
        // Edge band strength (2026-12-05: the light-brown edge that replaced the cream line and dark seam; border fainter).
        public const float LineField=1f,LineBorder=.6f;
        // Dev only (before/after captures, 2026-12-03): true builds the 2026-12-02 look instead, low plates under the field
        // only and the authored terrain untouched. Read when a level builds (and by EmberdeepBoardFit when the fireground
        // loads).
        public static bool LegacyLook;

        // Top height of a tile kind on flat ground (arena y over the tile's lift); TopOf(tile) adds the tile's lift
        // (EmberdeepHexBoard heights, 2026-12-05): decor and the rim grove stand on it (FireRescueGame.DressBoard).
        public static float TopOf(HexTileKind kind,bool border)=>kind==HexTileKind.Rock?Top+RockRise:kind==HexTileKind.River?Top-RiverDrop:border?Top-BorderDrop:Top;
        public static float TopOf(EmberdeepHexBoard.Tile t)=>TopOf(t.Kind,t.Border)+t.Lift;
        // Where its bevel meets the neighbour's (a river's flat top runs to the edge).
        public static float FootOf(EmberdeepHexBoard.Tile t)=>t.Kind==HexTileKind.River?TopOf(t):TopOf(t)-BevelDrop;
        public static float BottomOf(EmberdeepHexBoard.Tile t)=>t.Edge?-Mathf.Lerp(EdgeDepthMin,EdgeDepthMax,EmberdeepHexBoard.Hash(t.Column*3+7,t.Row*5+2)):InteriorBottom;

        // A grass tile's ground under its turf and tufts (straw). GrassGround starts as the default; the Tile Edges window
        // (MetaHackathon menu) changes it live to preview, and its Save writes the default here. *tune*
        public static readonly Color GrassGroundDefault=new Color(.19f,.32f,.18f);
        public static Color GrassGround=GrassGroundDefault;
        // Field kinds in full colour; the border's are the same colours, a little duller in the shader.
        public static Color PigmentOf(HexTileKind kind)
        {
            switch(kind)
            {
                case HexTileKind.Tree:return new Color(.17f,.31f,.13f);     // deep moss forest floor
                case HexTileKind.Grass:return GrassGround;                  // straw (under the tufts)
                case HexTileKind.Clearing:return new Color(.50f,.36f,.22f); // bare soil
                case HexTileKind.Cabin:return new Color(.58f,.47f,.33f);    // packed earth
                case HexTileKind.Rock:return new Color(.50f,.49f,.46f);     // gravel
                case HexTileKind.River:return new Color(.55f,.50f,.36f);    // bank sand (the shader paints the water)
                default:return new Color(.40f,.57f,.24f);                   // lawn (fresh meadow, lighter than the forest floor)
            }
        }
        static float DetailOf(HexTileKind kind)=>kind==HexTileKind.Tree?1:kind==HexTileKind.Lawn?.8f:kind==HexTileKind.Grass?.6f:kind==HexTileKind.Rock?.3f:.35f;
        static readonly Color StoneColor=new Color(.55f,.54f,.50f),StoneSide=new Color(.42f,.41f,.39f);
        // Vertex part tags (UV0.z), read by the shader: plain (boulders, stones), top, side wall, bevel.
        const float PartPlain=0,PartTop=1,PartWall=2,PartBevel=3;

        Mesh mesh; MeshRenderer meshRenderer; Material material;
        readonly List<Vector3> vertices=new List<Vector3>(16384), normals=new List<Vector3>(16384);
        readonly List<Color> colors=new List<Color>(16384);
        readonly List<Vector4> hex=new List<Vector4>(16384), states=new List<Vector4>(16384), surfaces=new List<Vector4>(16384);
        // UV3.x turf (owner 2026-12-05, ref: a bed of grass under the blades, blended with them): on a grass tile's top a
        // per-tile seed in .2..1, where the shader draws short strands in the blades' green; 0 everywhere else. Set around
        // that top fan only (turfNow).
        readonly List<Vector2> turfs=new List<Vector2>(16384);
        float turfNow;
        readonly List<int> indices=new List<int>(32768);
        int[] first=System.Array.Empty<int>(), counts=System.Array.Empty<int>();
        Vector4[] shown=System.Array.Empty<Vector4>();
        // Field tiles (FireRun.Tiles) with live state; BoardTiles: every tile drawn.
        public int Tiles=>first.Length;
        public int BoardTiles {get;private set;}
        public int Boulders {get;private set;}
        public int FordStones {get;private set;}
        // Side-wall quads built (D2 budget: only sides that show).
        public int Walls {get;private set;}
        public Vector4 StateOf(int tile)=>tile>=0 && tile<shown.Length?shown[tile]:default;
        public Material Material=>material;
        public Mesh Mesh=>mesh;

        void Awake()
        {
            var shader=Resources.Load<Shader>("EmberdeepHexTiles");
            if(!shader)throw new System.InvalidOperationException("EmberdeepHexTiles shader missing.");
            material=new Material(shader){name="Emberdeep hex tiles"};
            mesh=new Mesh{name="Emberdeep hex tiles"};mesh.MarkDynamic();
            gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;meshRenderer=gameObject.AddComponent<MeshRenderer>();
            meshRenderer.sharedMaterial=material;meshRenderer.shadowCastingMode=ShadowCastingMode.Off;
            meshRenderer.lightProbeUsage=LightProbeUsage.Off;meshRenderer.reflectionProbeUsage=ReflectionProbeUsage.Off;meshRenderer.enabled=false;
        }

        // Called once per level build. This object lives in arena space with the ground at y 0.
        public void Build(FireRun run)
        {
            vertices.Clear();normals.Clear();colors.Clear();hex.Clear();states.Clear();surfaces.Clear();turfs.Clear();indices.Clear();
            Boulders=FordStones=BoardTiles=Walls=0;turfNow=0;
            var tiles=run!=null?run.Tiles:System.Array.Empty<FireRun.Tile>();
            first=new int[tiles.Length];counts=new int[tiles.Length];shown=new Vector4[tiles.Length];
            var board=run!=null?run.Board:null;
            if(LegacyLook){BuildLegacy(run,tiles);return;}
            if(board!=null)
            {
                BeginDecor(run,board);
                for(int i=0;i<board.Tiles.Length;i++)
                {
                    var t=board.Tiles[i];int start=vertices.Count;
                    int stateEnd=Column(board,i,t,RiverMask(board,t));BoardTiles++;
                    if(t.Field>=0 && t.Field<tiles.Length){first[t.Field]=start;counts[t.Field]=stateEnd-start;}
                    if(t.Kind==HexTileKind.Rock)RockPile(t);
                }
                // Owner 2026-12-05: stones cross the water. A lane's ford where the river runs along the lane (it would line
                // the bank) gives way to crossings across that stretch (Crossings).
                foreach(var ford in board.Fords)if(!AlongLanes(board,ford.Tile))Ford(ford,board);
                Crossings(board);
                for(int v=states.Count;v<vertices.Count;v++)states.Add(Vector4.zero);
            }
            mesh.Clear(false);
            if(vertices.Count==0){meshRenderer.enabled=false;return;}
            mesh.indexFormat=vertices.Count>65000?IndexFormat.UInt32:IndexFormat.UInt16;
            mesh.SetVertices(vertices);mesh.SetNormals(normals);mesh.SetColors(colors);
            mesh.SetUVs(0,hex);mesh.SetUVs(1,states);mesh.SetUVs(2,surfaces);mesh.SetUVs(3,turfs);
            mesh.subMeshCount=1;mesh.SetTriangles(indices,0,true);
            meshRenderer.sharedMaterial=material;meshRenderer.enabled=true;
            Tick(run,1);
        }

        // ---- One column ------------------------------------------------------------------------------------------
        // Flat-top hexagon: corner k at k x 60 degrees from +x toward +z (EmberdeepBoardLayout.CornerOffset); side k runs from
        // corner k to k+1 and faces 30 + 60k degrees. Returns the end of the vertices that take the tile's state (top and
        // bevel); the walls after it are plain earth.
        static readonly Vector2Int[] probe=new Vector2Int[6];
        // Neighbours() order (back, front, front-left, back-left, front-right, back-right) -> side k, and side k -> probe.
        static readonly int[] sideOfProbe={1,4,3,2,5,0},probeOfSide={5,0,3,2,1,4};
        int Column(EmberdeepHexBoard board,int index,EmberdeepHexBoard.Tile t,int riverMask)
        {
            bool border=t.Border,river=t.Kind==HexTileKind.River,rock=t.Kind==HexTileKind.Rock;
            float shade=1+(EmberdeepHexBoard.Hash(t.Column*7+3,t.Row*5-11)-.5f)*.12f;
            var pigment=PigmentOf(t.Kind)*shade;pigment.a=1;
            // Tile variety (2026-12-05): green tiles drift a little warmer or cooler, tile by tile.
            if(!DecorOff && (t.Kind==HexTileKind.Lawn || t.Kind==HexTileKind.Tree || t.Kind==HexTileKind.Grass))
            {
                float hue=EmberdeepHexBoard.Hash(t.Column*11-5,t.Row*17+3)*2-1;
                var drift=hue>0?new Color(pigment.r*1.14f,pigment.g*1.04f,pigment.b*.82f):new Color(pigment.r*.88f,pigment.g,pigment.b*1.12f);
                pigment=Color.Lerp(pigment,drift,Mathf.Abs(hue)*.6f);pigment.a=1;
            }
            float outside=border?1:0,line=river?0:border?LineBorder:LineField;
            var surface=new Vector4(DetailOf(t.Kind),rock?1:0,river?1+riverMask:0,line);
            float R=EmberdeepBoardLayout.HexRadius,top=TopOf(t),foot=FootOf(t),bottom=BottomOf(t);
            float inner=river?R:R-BevelIn,apothem=inner*.8660254f;
            var c=new Vector3(t.Position.x,0,t.Position.z);
            // Top: a fan; UV0.xy = hex-local position over the top's apothem, so every top edge is at hex distance 1.
            int centre=vertices.Count;
            turfNow=t.Kind==HexTileKind.Grass?.2f+.8f*EmberdeepHexBoard.Hash(t.Column*13+5,t.Row*7-3):0;
            Vertex(c+Vector3.up*top,Vector3.up,pigment,rock?.78f:1,new Vector4(0,0,PartTop,outside),surface);
            for(int k=0;k<6;k++)
            {
                var local=Dir(k)*inner;
                Vertex(c+local+Vector3.up*top,Vector3.up,pigment,1,new Vector4(local.x/apothem,local.z/apothem,PartTop,outside),surface);
            }
            for(int k=0;k<6;k++)Triangle(centre,centre+1+k,centre+1+(k+1)%6,Vector3.up);
            // Bevel: from the top's edge out to the hex edge and down to its foot; UV0.x runs 0 (top edge) -> 1 (foot), where
            // the shader darkens it into the seam.
            if(!river)
            {
                // The top's colour, so the shader's brown edge runs on from the top's band without a step; only a light
                // occlusion at the foot (12-05: .55 there, with the seam darkening, read black). A grass tile's bevel keeps
                // its turf seed (turfNow), so the shader gives it the grass tile's dark green edge (strands grow on the top
                // only).
                var bevelColor=pigment;
                for(int k=0;k<6;k++)
                {
                    Vector3 a=Dir(k),b=Dir((k+1)%6),outward=((a+b)*.5f).normalized;
                    var slope=(outward*(BevelDrop/(BevelIn*.8660254f))+Vector3.up).normalized;
                    int v=vertices.Count;
                    Vertex(c+a*inner+Vector3.up*top,slope,bevelColor,1,new Vector4(0,0,PartBevel,outside),surface);
                    Vertex(c+b*inner+Vector3.up*top,slope,bevelColor,1,new Vector4(0,0,PartBevel,outside),surface);
                    Vertex(c+b*R+Vector3.up*foot,slope,bevelColor,.8f,new Vector4(1,0,PartBevel,outside),surface);
                    Vertex(c+a*R+Vector3.up*foot,slope,bevelColor,.8f,new Vector4(1,0,PartBevel,outside),surface);
                    Triangle(v,v+1,v+2,slope);Triangle(v,v+2,v+3,slope);
                }
            }
            turfNow=0;
            // Tile variety (EmberdeepTileDecor.cs): its props take the tile's state with the top and bevel.
            Decor(board,index,t,top);
            int stateEnd=vertices.Count;
            // Walls: each side's exposed span of [bottom, foot] (what the neighbour's column doesn't cover).
            var side=rock?StoneSide*shade:new Color(shade,shade,shade);side.a=1;
            // z 1 on a river column's walls: the shader draws its exposed side as a cut through the water (owner 2026-12-05).
            var wallSurface=new Vector4(0,rock?1:0,river?1:0,0);
            EmberdeepHexBoard.Neighbours(t.Column,t.Row,probe);
            float depth=Mathf.Max(.05f,foot-bottom);
            for(int k=0;k<6;k++)
            {
                var s=probe[probeOfSide[k]];int n=board.Find(s.x,s.y);
                if(n<0){Wall(c,k,foot,bottom,foot,depth,side,.95f,.9f,outside,wallSurface);continue;}
                var o=board.Tiles[n];float oFoot=FootOf(o),oBottom=BottomOf(o);
                // A step down to a lower neighbour: a light crease at its foot (12-05: .6 there read black with the old soil).
                if(oFoot<foot-1e-4f)Wall(c,k,foot,Mathf.Max(oFoot,bottom),foot,depth,side,.95f,.8f,outside,wallSurface);
                if(oBottom>bottom+1e-4f)Wall(c,k,Mathf.Min(oBottom,foot),bottom,foot,depth,side,.85f,.9f,outside,wallSurface);
            }
            return stateEnd;
        }
        // One side wall on the hex edge (side k) from y0 down to y1. UV0: x depth under the column's foot, y the column's depth
        // (foot to bottom), z the wall tag, w border; the shader turns those into soil band -> rock -> dark.
        void Wall(Vector3 c,int k,float y0,float y1,float foot,float depth,Color color,float aoTop,float aoBottom,float outside,Vector4 surface)
        {
            if(y0-y1<1e-4f)return;
            float R=EmberdeepBoardLayout.HexRadius;
            Vector3 a=c+Dir(k)*R,b=c+Dir((k+1)%6)*R,outward=((Dir(k)+Dir((k+1)%6))*.5f).normalized;
            int v=vertices.Count;
            Vertex(a+Vector3.up*y0,outward,color,aoTop,new Vector4(foot-y0,depth,PartWall,outside),surface);
            Vertex(b+Vector3.up*y0,outward,color,aoTop,new Vector4(foot-y0,depth,PartWall,outside),surface);
            Vertex(b+Vector3.up*y1,outward,color,aoBottom,new Vector4(foot-y1,depth,PartWall,outside),surface);
            Vertex(a+Vector3.up*y1,outward,color,aoBottom,new Vector4(foot-y1,depth,PartWall,outside),surface);
            Triangle(v,v+1,v+2,outward);Triangle(v,v+2,v+3,outward);
            Walls++;
        }

        // Edges (k = 0..5, facing 30 + 60k degrees: back-right, back, back-left, front-left, front, front-right) whose
        // neighbour is river too, or that have no neighbour at all (the island's edge, a notch, a mouth past the edge), as
        // bits: the water runs on through those. Only a side against land gets the shader's white shore and counts as a
        // bank for its fake depth (owner 2026-12-05: "no fresnel where the water touches nothing"; this was a mouth's missing
        // sides only, so the river along the island's edge carried a white rim there).
        static int RiverMask(EmberdeepHexBoard board,EmberdeepHexBoard.Tile t)
        {
            if(t.Kind!=HexTileKind.River)return 0;
            EmberdeepHexBoard.Neighbours(t.Column,t.Row,probe);
            int mask=0;
            for(int i=0;i<6;i++)
            {
                int n=board.Find(probe[i].x,probe[i].y);
                if(n<0 || board.Tiles[n].Kind==HexTileKind.River)mask|=1<<sideOfProbe[i];
            }
            return mask;
        }

        // A rock tile: one boulder near the centre and two smaller stones, faceted (flat normals). Seeded by the tile.
        void RockPile(EmberdeepHexBoard.Tile t)
        {
            float s=t.Border?.85f:1;
            var c=new Vector3(t.Position.x,TopOf(t),t.Position.z);
            float h0=EmberdeepHexBoard.Hash(t.Column,t.Row),h1=EmberdeepHexBoard.Hash(t.Column+17,t.Row-5),h2=EmberdeepHexBoard.Hash(t.Column-9,t.Row+23);
            Boulder(c+new Vector3((h1-.5f)*.08f,0,(h2-.5f)*.08f),.27f*s,.30f*s,h0,t.Border);
            float a=h1*Mathf.PI*2;
            Boulder(c+new Vector3(Mathf.Cos(a),0,Mathf.Sin(a))*.33f*s,.12f*s,.13f*s,h2,t.Border);
            a+=2.3f+h2;
            Boulder(c+new Vector3(Mathf.Cos(a),0,Mathf.Sin(a))*.30f*s,.09f*s,.10f*s,h1,t.Border);
        }
        void Boulder(Vector3 foot,float radius,float height,float seed,bool border)
        {
            const int N=7;var ring0=new Vector3[N];var ring1=new Vector3[N];
            for(int k=0;k<N;k++)
            {
                float a=(k+seed)*Mathf.PI*2/N,j0=.85f+.3f*EmberdeepHexBoard.Hash(k,(int)(seed*997)),j1=.7f+.3f*EmberdeepHexBoard.Hash(k+31,(int)(seed*577));
                ring0[k]=foot+new Vector3(Mathf.Cos(a)*radius*j0,-.01f,Mathf.Sin(a)*radius*j0);
                ring1[k]=foot+new Vector3(Mathf.Cos(a+.3f)*radius*.72f*j1,height*(.5f+.15f*j1),Mathf.Sin(a+.3f)*radius*.72f*j1);
            }
            var apex=foot+new Vector3((seed-.5f)*radius*.3f,height,(.5f-seed)*radius*.3f);
            var stone=StoneColor*(.9f+.2f*seed);stone.a=1;
            var look=new Vector4(0,0,PartPlain,border?1:0);var surface=new Vector4(.2f,1,0,0);
            for(int k=0;k<N;k++)
            {
                int n=(k+1)%N;
                Facet(ring0[k],ring0[n],ring1[n],foot,stone,look,surface);
                Facet(ring0[k],ring1[n],ring1[k],foot,stone,look,surface);
                Facet(ring1[k],ring1[n],apex,foot,stone,look,surface);
            }
            Boulders++;
        }
        // Stepping stones just over the water. Owner 2026-12-05 ("这个石头路有点难看", then "石头要这个方向"): footstep paths
        // ACROSS the river, not dotted lines along it. A lane's ford (EmberdeepHexBoard.Fords) keeps its stones where the
        // river runs across the lane; where it runs along the lanes, Crossings lays paths bank to bank instead. Each stone
        // its own size, oval, turn, outline, shade and a slightly domed top.
        const float FordStep=.3f,FordSway=.06f,CrossingGap=2.0f,BankClear=.1f;
        void Ford(EmberdeepHexBoard.Ford ford,EmberdeepHexBoard board)
        {
            float water=ford.Tile>=0 && ford.Tile<board.Tiles.Length?TopOf(board.Tiles[ford.Tile]):TopOf(HexTileKind.River,false);
            float x=ford.A.x,z0=Mathf.Min(ford.A.y,ford.B.y),z1=Mathf.Max(ford.A.y,ford.B.y);int lane=Mathf.RoundToInt(x*40);
            for(int k=Mathf.FloorToInt(z0/FordStep);k*FordStep<=z1;k++)
            {
                float z=(k+.5f)*FordStep;if(z<z0+.03f || z>z1-.03f)continue;
                float h=EmberdeepHexBoard.Hash(lane,k);
                SteppingStone(new Vector2(x+((k&1)==0?FordSway:-FordSway)+(h-.5f)*.03f,z),water,lane,k);
            }
        }
        // A river tile whose river neighbours lie mostly ahead and behind: the water runs along the sheep lanes there.
        static bool AlongLanes(EmberdeepHexBoard board,int tile)
        {
            if(tile<0 || tile>=board.Tiles.Length || board.Tiles[tile].Kind!=HexTileKind.River)return false;
            var t=board.Tiles[tile];var around=new Vector2Int[6];EmberdeepHexBoard.Neighbours(t.Column,t.Row,around);
            float along=0,across=0;
            foreach(var s in around)
            {
                int i=board.Find(s.x,s.y);if(i<0 || board.Tiles[i].Kind!=HexTileKind.River)continue;
                var d=board.Tiles[i].Position-t.Position;along+=d.z*d.z;across+=d.x*d.x;
            }
            return along>across;
        }
        // Paths across the stretches that run along the lanes: from the front, one every CrossingGap or more, through a river
        // tile's middle, bank to bank (the river's width at that z, the board's own tiles), stones a footstep apart and
        // stepping a little ahead and back in turn.
        void Crossings(EmberdeepHexBoard board)
        {
            var spots=new List<int>();
            for(int i=0;i<board.Tiles.Length;i++){var t=board.Tiles[i];if(!t.OffBoard && !t.Apron && AlongLanes(board,i))spots.Add(i);}
            spots.Sort((a,b)=>board.Tiles[a].Position.z.CompareTo(board.Tiles[b].Position.z));
            var laid=new List<Vector3>(); // x0, x1, z of each crossing
            foreach(int i in spots)
            {
                var p=board.Tiles[i].Position;
                float x0=Bank(board,p.x,p.z,-1),x1=Bank(board,p.x,p.z,1);
                bool near=false;foreach(var c in laid)if(Mathf.Abs(c.z-p.z)<CrossingGap && x0<c.y && x1>c.x)near=true;
                if(near)continue;laid.Add(new Vector3(x0,x1,p.z));
                float from=x0+BankClear,to=x1-BankClear;int n=Mathf.Max(2,Mathf.RoundToInt((to-from)/FordStep)+1);
                float water=TopOf(board.Tiles[i]);int key=Mathf.RoundToInt(p.z*40);
                for(int k=0;k<n;k++)
                {
                    float h=EmberdeepHexBoard.Hash(key,k);
                    SteppingStone(new Vector2(Mathf.Lerp(from,to,n>1?k/(n-1f):.5f),p.z+((k&1)==0?FordSway:-FordSway)+(h-.5f)*.03f),water,key,k);
                }
            }
        }
        // Where the water ends going sideways (dir -1 left, +1 right) from (x, z): the last point still over a river tile.
        static float Bank(EmberdeepHexBoard board,float x,float z,int dir)
        {
            float edge=x;
            for(int step=1;step<80;step++)
            {
                float probe=x+dir*step*.03f;int i=TileAt(board,probe,z);
                if(i<0 || board.Tiles[i].Kind!=HexTileKind.River)break;edge=probe;
            }
            return edge;
        }
        // The board tile whose centre is nearest (x, z) (the hex under the point), or -1.
        static int TileAt(EmberdeepHexBoard board,float x,float z)
        {
            int columns=board.Columns,c0=Mathf.RoundToInt(x/EmberdeepBoardLayout.ColumnSpacing+(columns-1)*.5f),best=-1;float bestD=float.PositiveInfinity;
            for(int c=c0-1;c<=c0+1;c++)
            {
                int r0=Mathf.RoundToInt((z-EmberdeepBoardLayout.FrontRowZ)/EmberdeepBoardLayout.RowSpacing-((c&1)!=0?.5f:0));
                for(int r=r0-1;r<=r0+1;r++)
                {
                    var q=EmberdeepHexBoard.Centre(c,r,columns);float d=(q.x-x)*(q.x-x)+(q.y-z)*(q.y-z);
                    if(d<bestD){bestD=d;best=board.Find(c,r);}
                }
            }
            return best;
        }
        // One stone at board point p (x, z) over water of height `water`; seed and k vary its size, shape and shade.
        void SteppingStone(Vector2 p,float water,int seed,int k)
        {
            const int Rim=8;
            var look=new Vector4(0,0,PartPlain,0);var surface=new Vector4(.2f,1,0,0);
            float h=EmberdeepHexBoard.Hash(seed,k),h2=EmberdeepHexBoard.Hash(k*7+3,seed);
            var at=new Vector3(p.x,water+.012f+FordRise+h2*.006f,p.y+(h2-.5f)*.03f);
            float r=.085f+.035f*h,sx=.85f+.3f*h2,sz=1.15f-.3f*h2,turn=h*6.2831853f;
            var stone=StoneColor*(.86f+.18f*h2);stone.a=1;
            int c=vertices.Count;Vertex(at+Vector3.up*.01f,Vector3.up,stone,1,look,surface);
            var rim=new Vector3[Rim];
            for(int j=0;j<Rim;j++)
            {
                float a=turn+j*6.2831853f/Rim,rr=r*(.85f+.25f*EmberdeepHexBoard.Hash(j*31+k,seed+j));
                float cx=Mathf.Cos(a)*sx*rr,cz=Mathf.Sin(a)*sz*rr;
                rim[j]=at+new Vector3(Mathf.Cos(turn)*cx-Mathf.Sin(turn)*cz,0,Mathf.Sin(turn)*cx+Mathf.Cos(turn)*cz);
                Vertex(rim[j],Vector3.up,stone,.9f,look,surface);
            }
            for(int j=0;j<Rim;j++)Triangle(c,c+1+j,c+1+(j+1)%Rim,Vector3.up);
            for(int j=0;j<Rim;j++)
            {
                var a=rim[j];var b=rim[(j+1)%Rim];var mid=(a+b)*.5f-at;mid.y=0;var outward=mid.normalized;
                Quad(a,b,b-Vector3.up*(.025f+FordRise),a-Vector3.up*(.025f+FordRise),outward,stone*.8f,.6f,.4f,look,surface);
            }
            FordStones++;
        }

        static Vector3 Dir(int k){float a=k*Mathf.PI/3;return new Vector3(Mathf.Cos(a),0,Mathf.Sin(a));}
        void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Vector3 normal,Color color,float aoTop,float aoBottom,Vector4 look,Vector4 surface)
        {
            int v=vertices.Count;
            Vertex(a,normal,color,aoTop,look,surface);Vertex(b,normal,color,aoTop,look,surface);
            Vertex(c,normal,color,aoBottom,look,surface);Vertex(d,normal,color,aoBottom,look,surface);
            Triangle(v,v+1,v+2,normal);Triangle(v,v+2,v+3,normal);
        }
        // One flat-shaded boulder face, wound to face away from the boulder's foot (its normals never point into the rock).
        void Facet(Vector3 a,Vector3 b,Vector3 c,Vector3 foot,Color color,Vector4 look,Vector4 surface)
        {
            var away=(a+b+c)/3-foot;
            if(Vector3.Dot(Vector3.Cross(b-a,c-a),away)<0){var t=b;b=c;c=t;}
            var normal=Vector3.Cross(b-a,c-a).normalized;
            int v=vertices.Count;float crease=foot.y+.02f;
            Vertex(a,normal,color,a.y<crease?.55f:1,look,surface);Vertex(b,normal,color,b.y<crease?.55f:1,look,surface);
            Vertex(c,normal,color,c.y<crease?.55f:1,look,surface);
            indices.Add(v);indices.Add(v+1);indices.Add(v+2);
        }
        // Vertex colour: rgb pigment, alpha baked occlusion. UV0 hex look, UV2 surface; UV1 (state) is filled per tile.
        void Vertex(Vector3 p,Vector3 normal,Color color,float ao,Vector4 look,Vector4 surface)
        {vertices.Add(p);normals.Add(normal);colors.Add(new Color(color.r,color.g,color.b,ao));hex.Add(look);surfaces.Add(surface);turfs.Add(new Vector2(turfNow,0));}
        // Unity front faces wind clockwise as seen from outside: cross(b-a,c-a) points outward.
        void Triangle(int a,int b,int c,Vector3 outward)
        {
            if(Vector3.Dot(Vector3.Cross(vertices[b]-vertices[a],vertices[c]-vertices[a]),outward)<0){int t=b;b=c;c=t;}
            indices.Add(a);indices.Add(b);indices.Add(c);
        }

        // ---- 2026-12-02 look (dev: before/after captures) -----------------------------------------------------------
        // Low plates under the field tiles only, three V2-surface materials (moss, straw, soil), exactly as cs:406 drew them.
        Material[] legacy;
        void BuildLegacy(FireRun run,FireRun.Tile[] tiles)
        {
            const float inset=.05f,bevel=.045f,skirt=.07f;
            var lists=new[]{new List<int>(),new List<int>(),new List<int>()};
            var plain=Vector4.zero;
            for(int t=0;t<tiles.Length;t++)
            {
                first[t]=vertices.Count;var at=tiles[t].Position;var kind=tiles[t].Kind;
                var tris=lists[kind==HexTileKind.Tree?0:kind==HexTileKind.Grass?1:2];
                float outer=EmberdeepBoardLayout.HexRadius-inset,inner=outer-bevel;var centre=new Vector3(at.x,Top,at.z);
                // V2 surface vertex colour: AO in red, height tone in alpha.
                void V(Vector3 p,Vector3 n,float ao){vertices.Add(p);normals.Add(n);colors.Add(new Color(ao,1,1,0));hex.Add(plain);surfaces.Add(plain);}
                void T(List<int> into,int a,int b,int c,Vector3 outward)
                {
                    if(Vector3.Dot(Vector3.Cross(vertices[b]-vertices[a],vertices[c]-vertices[a]),outward)<0){int s=b;b=c;c=s;}
                    into.Add(a);into.Add(b);into.Add(c);
                }
                void Q(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Vector3 n,float ao){int v=vertices.Count;V(a,n,ao);V(b,n,ao);V(c,n,ao);V(d,n,ao);T(tris,v,v+1,v+2,n);T(tris,v,v+2,v+3,n);}
                int top=vertices.Count;V(centre,Vector3.up,1);
                for(int k=0;k<6;k++)V(centre+Dir(k)*inner,Vector3.up,1);
                for(int k=0;k<6;k++)T(tris,top,top+1+k,top+1+(k+1)%6,Vector3.up);
                var low=new Vector3(at.x,Top-bevel*.45f,at.z);var bottom=new Vector3(at.x,-skirt,at.z);
                for(int k=0;k<6;k++)
                {
                    Vector3 a=Dir(k),b=Dir((k+1)%6),outward=((a+b)*.5f).normalized;var slope=(outward*.8f+Vector3.up).normalized;
                    Q(centre+a*inner,centre+b*inner,low+b*outer,low+a*outer,slope,.85f);
                    Q(low+a*outer,low+b*outer,bottom+b*outer,bottom+a*outer,outward,.6f);
                }
                counts[t]=vertices.Count-first[t];
            }
            for(int v=states.Count;v<vertices.Count;v++)states.Add(Vector4.zero);
            mesh.Clear(false);
            if(vertices.Count==0){meshRenderer.enabled=false;return;}
            mesh.indexFormat=vertices.Count>65000?IndexFormat.UInt32:IndexFormat.UInt16;
            mesh.SetVertices(vertices);mesh.SetNormals(normals);mesh.SetColors(colors);mesh.SetUVs(1,states);
            mesh.subMeshCount=3;for(int s=0;s<3;s++)mesh.SetTriangles(lists[s],s,true);
            if(legacy==null)
            {
                var shader=Resources.Load<Shader>("EmberdeepV2Surface");
                Material Make(string name,Color pigment,float detail)
                {
                    var m=new Material(shader){name=name};m.SetColor("_BaseColor",pigment);m.SetFloat("_Roughness",.88f);m.SetFloat("_GroundDetail",detail);
                    m.SetFloat("_Wind",0);m.SetFloat("_VertexState",1);return m;
                }
                legacy=new[]{Make("Emberdeep hex tiles moss",new Color(.19f,.33f,.17f),1),Make("Emberdeep hex tiles straw",new Color(.70f,.62f,.31f),.6f),Make("Emberdeep hex tiles soil",new Color(.47f,.36f,.24f),.35f)};
            }
            meshRenderer.sharedMaterials=legacy;meshRenderer.enabled=true;
            Tick(run,1);
        }

        // Per frame. pulse is the forecast ember's 0-1 pulse, shared with the tree rings.
        public void Tick(FireRun run,float pulse)
        {
            if(run==null || shown.Length==0 || run.Tiles.Length!=shown.Length)return;
            bool dirty=false;
            for(int t=0;t<shown.Length;t++)
            {
                var state=StateFor(run,run.Tiles[t],pulse);
                if((state-shown[t]).sqrMagnitude<1e-4f)continue;
                shown[t]=state;dirty=true;
                for(int v=first[t];v<first[t]+counts[t];v++)states[v]=state;
            }
            if(dirty)mesh.SetUVs(1,states);
        }
        // (heat, wetness, scorch, ember) of what stands on the tile, as the trees and grass show it.
        public static Vector4 StateFor(FireRun run,FireRun.Tile tile,float pulse)
        {
            if(tile.Kind==HexTileKind.Cabin)
            {
                if(tile.Cell<0 || tile.Cell>=run.Props.Length)return Vector4.zero;
                var cabin=run.Props[tile.Cell];
                return new Vector4(0,Mathf.Clamp01(cabin.Wetness/3),(1-cabin.Health01)*.85f,0);
            }
            if(tile.Cell<0 || tile.Cell>=run.CellCount)return Vector4.zero;
            var fuel=run.Cell(tile.Cell);bool burning=fuel.State==TreeState.Burning;
            float ignite=EmberdeepBoardTuning.Of(fuel.Kind).IgniteHeat;
            float heat=burning?Mathf.Lerp(EmberdeepTreeReadout.MinimumHeatTint,1,Mathf.Clamp01(fuel.Heat/ignite)):0;
            float scorch=fuel.State==TreeState.Burnt?1:fuel.State==TreeState.Saved?.15f:fuel.State==TreeState.Cleared?.45f:0;
            return new Vector4(heat,EmberdeepBoardTuning.WetLook(fuel.Wetness),scorch,EmberdeepGrassView.Ember(run,tile.Cell,pulse));
        }

        void OnDestroy(){if(mesh)Destroy(mesh);if(material)Destroy(material);if(legacy!=null)foreach(var m in legacy)if(m)Destroy(m);}
    }
}
