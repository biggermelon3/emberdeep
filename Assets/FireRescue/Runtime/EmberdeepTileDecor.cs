using System.Collections.Generic;
using UnityEngine;

namespace FireRescue
{
    // Tile variety (owner 2026-12-05: "for the empty tiles, or even tree/grass/river tiles, add some more varieties, rather
    // than just one plain tile. Something like flowers of different colors, small pebbles"). Small props on every tile's
    // top, built into the tile mesh itself (one draw, like the boulders), a seeded handful by the tile's kind:
    //   lawn     dense flower clumps (white, pale yellow, pink, blue, violet: never red or orange, which read as fire or the
    //            forecast ember) on some tiles, plain lawn on the rest, clover clumps, grass tufts, the odd pebble; the
    //            apron only a sprinkle. Tuned by FlowerLook (MetaHackathon > Emberdeep Tile Flowers);
    //   forest   mushrooms (cream and brown caps), fallen leaves, twigs, moss lumps, clear of the trunk;
    //   straw    seed heads and a few pale flowers (the grass view draws the tufts);
    //   soil     pebbles and sticks; cabin yard a few pebbles by its edge; rock gravel round the boulders;
    //   river    reeds in the water along a land bank, the odd lily pad on a border river.
    // A field tile's props sit in its state range (UV1, with its top and bevel): they char with it and wilt (the shader
    // lowers a Decor vertex by its height x scorch). Props keep inside DecorReach of the centre (clear of the corners, where
    // pieces stand, and of the edge line), and clear of the trunk, sheep homes and refuges, the vane, the rim decor's slot
    // centres and the fords. Seeded by the tile and the level, so every board is fixed. DecorOff (dev: before/after) builds
    // none.
    public sealed partial class EmberdeepHexTileView
    {
        public static bool DecorOff;
        // Props stand within DecorReach of the tile centre (corners are .664 out, the edge line ~.51). *tune*
        public const float DecorReach=.40f,TrunkClear=.24f,SlotClear=.27f,HomeClear=.3f,VaneClear=.4f,FordClear=.14f;
        // The 12-05 scattered lawn flowers (FlowerLook.Old): the chance a lawn prop is a flower clump in bare lawn and in a
        // drift (by the bloom field), the chance of a lone stray flower on a tile. Both looks: the per-tile nudge to the
        // bloom and the bloom field's frequency (.5: drifts about three tiles across).
        public const float FlowerBare=.12f,FlowerDrift=.95f,BloomJitter=.2f,StrayFlower=.3f,BloomScale=.5f;
        const int BloomSalt=211;
        const float PartDecor=4;
        // Props built (all tiles), flower heads among them, and their triangles, for the budget test and the flower window.
        public int Props {get;private set;}
        public int FlowerHeads {get;private set;}
        public int DecorTriangles {get;private set;}

        // Lawn flowers in clumps (owner 2026-12-05: "this flower is ugly ... I think clump by clump might look better", then
        // "too scattered, can you make a previewer"): MetaHackathon > Emberdeep Tile Flowers (EmberdeepFlowerWindow) tunes
        // Flowers live on the board; its Save rewrites FlowerDefault's line below.
        [System.Serializable]
        public struct FlowerLook
        {
            public bool Old;           // the 12-05 scattered look, for before / after
            public float Bare;         // the share of lawn tiles with no clump
            public float Drift;        // 0 any lawn tile may bloom .. 1 flowered tiles gather in drifts (the bloom field)
            public float Clumps;       // clumps on a flowered tile (average, at least one)
            public float FlowersMin,FlowersMax; // flowers in a clump
            public float Radius;       // a clump's radius (arena units; the tile's top is ~.51 to an edge)
            public float Size;         // flower height and head scale
            public float Offset;       // 0 clumps at the tile centre .. 1 out toward a side (corners stay clear)
            public float Mix;          // the chance a flower in a clump takes another colour
            public float Base;         // the dark leaf bed under a clump (0 none)
            public float Greens;       // clover, tufts and pebbles on a tile (average; fewer beside a clump)
            public float Stray;        // the chance of a lone flower on a tile
            public int Seed;           // another arrangement, same look
        }
        public static readonly FlowerLook FlowerDefault=new FlowerLook{Old=false,Bare=.45f,Drift=.6f,Clumps=1.2f,FlowersMin=9,FlowersMax=16,Radius=.14f,Size=1f,Offset=.6f,Mix=.12f,Base=.7f,Greens=1.5f,Stray=.08f,Seed=0};
        public static FlowerLook Flowers=FlowerDefault;

        // Flower colours: petal, centre. No red or orange anywhere.
        static readonly Color[] Petals=
        {
            new Color(.96f,.94f,.88f),new Color(.98f,.82f,.26f),new Color(.95f,.56f,.72f),new Color(.40f,.56f,.96f),new Color(.66f,.45f,.91f),
        };
        static readonly Color[] Hearts={new Color(.92f,.78f,.30f),new Color(.88f,.70f,.22f),new Color(.96f,.90f,.70f),new Color(.95f,.92f,.80f),new Color(.95f,.88f,.62f)};
        static readonly Color Stem=new Color(.24f,.40f,.16f),Clover=new Color(.20f,.36f,.14f),Moss=new Color(.36f,.50f,.16f);
        static readonly Color Leaf=new Color(.42f,.37f,.20f),Twig=new Color(.30f,.21f,.13f),Cream=new Color(.90f,.85f,.72f),BrownCap=new Color(.50f,.36f,.24f);
        static readonly Color Pebble=new Color(.56f,.54f,.50f),Reed=new Color(.30f,.44f,.18f),Cattail=new Color(.36f,.24f,.14f),Pad=new Color(.24f,.44f,.20f);
        static readonly Color Seed=new Color(.88f,.82f,.60f),Tuft=new Color(.30f,.46f,.18f);

        // Per-build context.
        readonly List<Vector2> decorAvoid=new List<Vector2>(64);readonly List<float> decorAvoidR=new List<float>(64);
        readonly List<Vector2> placed=new List<Vector2>(16);
        readonly List<Vector3> clumpAt=new List<Vector3>(4); // this tile's clumps: x, z = centre, y = radius
        readonly HashSet<int> slotTiles=new HashSet<int>();
        int decorSeed;float bloomShift;

        void BeginDecor(FireRun run,EmberdeepHexBoard board)
        {
            Props=FlowerHeads=DecorTriangles=0;decorAvoid.Clear();decorAvoidR.Clear();slotTiles.Clear();
            if(board==null)return;
            decorSeed=EmberdeepHexBoard.SeedOf(run!=null?run.Level:null);
            // The bloom centred on the level's own lawn, so no level comes out bare or overgrown as a whole.
            bloomShift=0;float sum=0;int lawns=0;
            foreach(var t in board.Tiles)if(t.Kind==HexTileKind.Lawn && !t.OffBoard){sum+=Bloom(new Vector2(t.Position.x,t.Position.z),0)-.5f;lawns++;}
            if(lawns>0)bloomShift=-sum/lawns;
            foreach(int s in board.DecorSlots)slotTiles.Add(s);
            if(run!=null)foreach(var a in run.Animals)
            {
                decorAvoid.Add(new Vector2(a.Home.x,a.Home.z));decorAvoidR.Add(HomeClear);
                decorAvoid.Add(new Vector2(a.Refuge.x,a.Refuge.z));decorAvoidR.Add(HomeClear);
            }
            decorAvoid.Add(board.VaneAnchor);decorAvoidR.Add(VaneClear);
        }

        // One tile's props, on its top (arena y top). Called from Column inside the tile's state range.
        void Decor(EmberdeepHexBoard board,int index,EmberdeepHexBoard.Tile t,float top)
        {
            if(DecorOff || LegacyLook || t.OffBoard)return;
            placed.Clear();clumpAt.Clear();
            int tris=indices.Count;
            var c=new Vector2(t.Position.x,t.Position.z);
            float outside=t.Border?1:0;
            int salt=t.Column*92821+t.Row*68917+decorSeed*31;
            float H(int k)=>EmberdeepHexBoard.Hash(salt+k*7919,k*104729-salt);
            bool slot=slotTiles.Contains(index);
            switch(t.Kind)
            {
                case HexTileKind.Lawn:
                    if(Flowers.Old)LawnScattered(t,c,top,outside,slot,H);else LawnClumps(t,c,top,outside,slot,H);
                    break;
                case HexTileKind.Tree:
                {
                    int clusters=2+(H(1)<.6f?1:0);
                    for(int i=0;i<clusters;i++)
                    {
                        if(!Spot(c,H(10+i),H(20+i),TrunkClear,.18f,out var p))continue;
                        float pick=H(30+i);var foot=new Vector3(p.x,top,p.y);
                        if(pick<.35f)Mushrooms(foot,1+(int)(H(40+i)*3),H(45+i),outside);
                        else if(pick<.6f)Leaves(foot,3+(int)(H(50+i)*3),H(55+i),outside);
                        else if(pick<.8f)Dome(foot,.08f+.04f*H(60+i),.03f,Moss,H(65+i),outside,false);
                        else Twigs(foot,1+(int)(H(70+i)*2),H(75+i),outside);
                    }
                    break;
                }
                case HexTileKind.Grass:
                {
                    int clusters=1+(H(1)<.5f?1:0);
                    for(int i=0;i<clusters;i++)
                    {
                        if(!Spot(c,H(10+i),H(20+i),0,.2f,out var p))continue;
                        var foot=new Vector3(p.x,top,p.y);
                        if(H(30+i)<.6f)SeedHeads(foot,3+(int)(H(40+i)*3),H(45+i),outside);
                        else FlowerCluster(foot,H(50+i),outside,4);
                    }
                    break;
                }
                case HexTileKind.Clearing:
                {
                    int clusters=2+(H(1)<.5f?1:0)+(H(2)<.3f?1:0);
                    for(int i=0;i<clusters;i++)
                    {
                        if(!Spot(c,H(10+i),H(20+i),0,.18f,out var p))continue;
                        var foot=new Vector3(p.x,top,p.y);
                        if(H(30+i)<.65f)Pebbles(foot,2+(int)(H(40+i)*3),H(45+i),outside);else Twigs(foot,1+(int)(H(50+i)*2),H(55+i),outside);
                    }
                    break;
                }
                case HexTileKind.Cabin:
                {
                    if(Spot(c,H(10),H(20),.32f,.1f,out var p))Pebbles(new Vector3(p.x,top,p.y),2,H(30),outside);
                    break;
                }
                case HexTileKind.Rock:
                {
                    int clusters=1+(H(1)<.5f?1:0);
                    for(int i=0;i<clusters;i++)
                        if(Spot(c,H(10+i),H(20+i),.3f,.16f,out var p))
                        {
                            var foot=new Vector3(p.x,top,p.y);
                            if(H(30+i)<.7f)Pebbles(foot,3+(int)(H(40+i)*3),H(45+i),outside);else Dome(foot,.07f,.022f,Moss,H(50+i),outside,false);
                        }
                    break;
                }
                case HexTileKind.River:
                    RiverBank(board,t,c,top,outside,H);
                    break;
            }
            DecorTriangles+=(indices.Count-tris)/3;
        }

        // Lawn in clumps (FlowerLook): a flowered tile is picked by a mix of a per-tile roll and the bloom field (Drift), so
        // about Bare of the lawn stays plain; it gets one or two dense clumps (ClumpSpot, Clump) set off the centre toward a
        // side. Clover, tufts and pebbles (Greens, fewer beside a clump) and the odd lone flower (Stray) round it out. The
        // apron (sheep bank, tray) blooms less and smaller.
        void LawnClumps(EmberdeepHexBoard.Tile t,Vector2 c,float top,float outside,bool slot,System.Func<int,float> H)
        {
            var f=Flowers;float inner=slot?SlotClear:0;
            float L(int k)=>H(k+1+f.Seed*977);
            float bloom=Bloom(c,(L(3)-.5f)*BloomJitter);
            float score=Mathf.Lerp(L(1),Mathf.SmoothStep(0,1,Mathf.InverseLerp(.25f,.75f,bloom)),f.Drift);
            float bare=t.Apron?1-(1-f.Bare)*.4f:f.Bare;
            int clumps=score<bare?0:Mathf.Max(1,(int)(f.Clumps+L(2)));
            if(t.Apron)clumps=Mathf.Min(clumps,1);
            for(int i=0;i<clumps;i++)
            {
                float want=Mathf.Max(.03f,f.Radius*(.8f+.4f*L(20+i))*(t.Apron?.7f:1)),scale=t.Apron?.6f:1;
                // A slot tile's rim decor holds the centre (about half the lawn: the border): the clump bends into an arc
                // round it (a round one there shrank to a few flowers).
                if(inner>0)
                {
                    if(ArcSpot(c,L(10+i),inner,want,out float angle))ArcClump(c,top,angle,inner,want,L(30+i),outside,scale);
                    continue;
                }
                float radius=want;
                if(!ClumpSpot(c,L(10+i),L(15+i),ref radius,out var p))continue;
                Clump(new Vector3(p.x,top,p.y),c,radius,L(30+i),outside,scale*Mathf.Clamp(radius*radius/(want*want),.3f,1));
            }
            int greens=(int)(f.Greens*(clumps>0?.6f:1)*(t.Apron?.6f:1)+L(4))+(t.Border && !t.Apron?1:0);
            for(int i=0;i<greens;i++)
            {
                if(!Spot(c,L(40+i),L(50+i),inner,.2f,out var p))continue;
                var foot=new Vector3(p.x,top,p.y);float pick=L(60+i);
                if(pick<.4f)Dome(foot,.09f+.04f*L(70+i),.026f,Clover,L(80+i),outside,false);
                else if(pick<.85f)Tufts(foot,4+(int)(L(90+i)*3),.09f,Tuft,L(100+i),outside);
                else Pebbles(foot,1+(int)(L(110+i)*2),L(120+i),outside);
            }
            if(!t.Apron && L(6)<f.Stray && Spot(c,L(7),L(8),inner,.12f,out var stray))
                FlowerCluster(new Vector3(stray.x,top,stray.y),L(9),outside,1);
        }

        // A clump's centre: Offset of the way out from the tile centre (a little either side), far enough in that the whole
        // clump stays inside DecorReach, the whole clump clear of the avoid list (half in, the cut read as a strip) and of
        // this tile's other clumps. Three tries, then three more at a smaller radius.
        bool ClumpSpot(Vector2 c,float u,float v,ref float radius,out Vector2 p)
        {
            for(int attempt=0;attempt<6;attempt++)
            {
                if(attempt==3)radius*=.7f;
                float far=Mathf.Max(0,DecorReach-radius);
                float a=(u+attempt*.37f)*Mathf.PI*2,r=far*Mathf.Clamp01(Flowers.Offset*(.75f+.5f*((v+attempt*.53f)%1f)));
                p=c+new Vector2(Mathf.Cos(a),Mathf.Sin(a))*r;
                if(ClumpClear(p,radius)){clumpAt.Add(new Vector3(p.x,radius,p.y));return true;}
            }
            p=default;return false;
        }
        bool ClumpClear(Vector2 p,float radius)
        {
            for(int i=0;i<decorAvoid.Count;i++)
            {
                float d=decorAvoidR[i]+radius;
                if((decorAvoid[i]-p).sqrMagnitude<d*d)return false;
            }
            foreach(var q in clumpAt)
            {
                float d=(q.y+radius)*.85f;
                if((new Vector2(q.x,q.z)-p).sqrMagnitude<d*d)return false;
            }
            return true;
        }

        // One clump: flowers packed on a sunflower spiral in a slightly oval patch, tallest in the middle and short at the
        // rim, on a bed of dark leaves (Base). A flower jittered past DecorReach comes back onto it; one in the avoid list
        // is left out. `scale` shrinks the count (the apron, a clump shrunk to fit).
        void Clump(Vector3 foot,Vector2 c,float radius,float seed,float outside,float scale)
        {
            int s=(int)(seed*65521);
            float h(int k)=>EmberdeepHexBoard.Hash(s+k*131,k*59-s);
            int count=ClumpCount(scale,h(0)),colour=(int)(h(1)*Petals.Length)%Petals.Length;
            float yaw=h(2)*Mathf.PI*2,squash=.8f+.2f*h(3),spin=h(4)*Mathf.PI*2;
            var ax=new Vector2(Mathf.Cos(yaw),Mathf.Sin(yaw));var ay=new Vector2(-ax.y,ax.x);
            var centre=new Vector2(foot.x,foot.z);int made=0;
            for(int i=0;i<count;i++)
            {
                float j0=h(10+i*3),j1=h(11+i*3),j2=h(12+i*3);
                float a=spin+i*2.39996f,u=Mathf.Sqrt((i+.5f)/count);
                var local=new Vector2(Mathf.Cos(a),Mathf.Sin(a))*u*radius+new Vector2(j0-.5f,j1-.5f)*radius*.25f;
                var q=centre+ax*local.x+ay*(local.y*squash);
                float fromCentre=(q-c).magnitude;
                if(fromCentre>DecorReach)q=c+(q-c)*(DecorReach/fromCentre);
                if(Avoided(q))continue;
                ClumpFlower(q,foot.y,Mathf.Clamp01(local.magnitude/radius),colour,j0,j1,j2,outside);made++;
            }
            if(made>0 && Flowers.Base>0)Leaves(foot,Mathf.Max(1,Mathf.RoundToInt(Flowers.Base*(2+made*.4f))),seed*.7f+.1f,outside,Stem,radius*.9f);
            if(made>0)Props++;
        }

        // A slot tile's clump: an arc round the rim decor at the centre, in ArcBand, about as long as a round clump of
        // `radius` is wide, tallest mid-arc, the band narrowing to its ends. Its angle clear of the avoid list (the arc's
        // middle and ends) and of this tile's other arcs. Six tries.
        bool ArcSpot(Vector2 c,float u,float inner,float radius,out float angle)
        {
            ArcBand(inner,radius,out float lo,out float hi,out float half);float mid=(lo+hi)*.5f,band=(hi-lo)*.5f;
            for(int attempt=0;attempt<6;attempt++)
            {
                angle=(u+attempt*.37f)*Mathf.PI*2;bool clear=true;
                for(int e=-1;e<=1 && clear;e++)
                {
                    float a=angle+e*half*.8f;var p=c+new Vector2(Mathf.Cos(a),Mathf.Sin(a))*mid;
                    for(int i=0;i<decorAvoid.Count && clear;i++)
                    {
                        float d=decorAvoidR[i]+band;
                        if((decorAvoid[i]-p).sqrMagnitude<d*d)clear=false;
                    }
                    foreach(var q in clumpAt)if((new Vector2(q.x,q.z)-p).sqrMagnitude<(q.y+band)*(q.y+band))clear=false;
                }
                if(!clear)continue;
                // Recorded as three discs along the arc, so the greens and a second arc keep off all of it.
                for(int e=-1;e<=1;e++)
                {
                    float a=angle+e*half*.7f;var p=c+new Vector2(Mathf.Cos(a),Mathf.Sin(a))*mid;
                    clumpAt.Add(new Vector3(p.x,band*1.1f,p.y));
                }
                return true;
            }
            angle=0;return false;
        }
        void ArcClump(Vector2 c,float top,float angle,float inner,float radius,float seed,float outside,float scale)
        {
            int s=(int)(seed*65521);
            float h(int k)=>EmberdeepHexBoard.Hash(s+k*131,k*59-s);
            ArcBand(inner,radius,out float lo,out float hi,out float half);float mid=(lo+hi)*.5f,band=hi-lo;
            // As many flowers as a round clump of this radius would hold over the arc's area.
            float area=band*2*half*mid/(Mathf.PI*radius*radius);
            int count=ClumpCount(scale*Mathf.Clamp(area,.4f,1),h(0)),colour=(int)(h(1)*Petals.Length)%Petals.Length;
            float o0=h(2),o1=h(3);int made=0;
            for(int i=0;i<count;i++)
            {
                float j0=h(10+i*3),j1=h(11+i*3),j2=h(12+i*3);
                // An even spread (R2 sequence) over the arc, jittered a little.
                float along=(o0+i*.7548777f+(j0-.5f)*.08f)%1f,across=(o1+i*.5698403f+(j1-.5f)*.08f)%1f;
                if(along<0)along+=1;if(across<0)across+=1;
                float ea=Mathf.Abs(along-.5f)*2,eb=Mathf.Abs(across-.5f)*2;
                float rho=mid+(across-.5f)*band*(1-.45f*ea*ea),th=angle+(along-.5f)*2*half;
                var q=c+new Vector2(Mathf.Cos(th),Mathf.Sin(th))*rho;
                if(Avoided(q))continue;
                ClumpFlower(q,top,Mathf.Clamp01(Mathf.Sqrt(ea*ea+.4f*eb*eb)),colour,j0,j1,j2,outside);made++;
            }
            if(made>0 && Flowers.Base>0)
            {
                var foot=c+new Vector2(Mathf.Cos(angle),Mathf.Sin(angle))*mid;
                Leaves(new Vector3(foot.x,top,foot.y),Mathf.Max(1,Mathf.RoundToInt(Flowers.Base*(2+made*.4f))),seed*.7f+.1f,outside,Stem,band*.6f);
            }
            if(made>0)Props++;
        }

        // The arc's band (radii from the tile centre: from just inside SlotClear, the decor's foot, to a touch past
        // DecorReach) and its half angle (a round clump's width along it: longer read as a thin string of flowers).
        static void ArcBand(float inner,float radius,out float lo,out float hi,out float half)
        {
            lo=inner*.95f;hi=DecorReach+.015f;half=radius*.95f/((lo+hi)*.5f);
        }
        // FlowersMin..FlowersMax (count skewed by `roll`), scaled.
        int ClumpCount(float scale,float roll)
        {
            var f=Flowers;
            int lo=Mathf.Max(1,Mathf.RoundToInt(Mathf.Min(f.FlowersMin,f.FlowersMax)*scale)),hi=Mathf.Max(lo,Mathf.RoundToInt(f.FlowersMax*scale));
            return lo+(int)(roll*(hi-lo+.999f));
        }
        // One flower of a clump: `rim` 0 in the middle (tallest) .. 1 at the edge; the clump's colour, or by Mix another.
        void ClumpFlower(Vector2 q,float y,float rim,int colour,float j0,float j1,float j2,float outside)
        {
            var f=Flowers;
            float height=f.Size*(.045f+.075f*(1-rim*rim))*(.85f+.3f*j0);
            int k=j2<f.Mix?(colour+1+(int)(j0*3))%Petals.Length:colour;
            Flower(new Vector3(q.x,y,q.y),height,Petals[k],Hearts[k],j1,outside,f.Size*(.75f+.2f*j2));
        }
        bool Avoided(Vector2 p)
        {
            for(int i=0;i<decorAvoid.Count;i++)if((decorAvoid[i]-p).sqrMagnitude<decorAvoidR[i]*decorAvoidR[i])return true;
            return false;
        }

        // The 12-05 lawn, kept for before / after (FlowerLook.Old). Sparse and patchy (owner 2026-12-05: "the flowers are
        // too even, make them sparser and more random"): a slow bloom field over the board (Noise at each prop's spot,
        // about three tiles across) makes drifts of flowers with bare lawn between, a per-tile roll on top so neighbours
        // differ. 1..4 props a tile (border 2..5, one more in a drift), clumps from a pair to a patch, and the odd lone
        // flower anywhere so a drift has no hard edge. About 40% of the 12-05 flowers; one lawn tile in five has none.
        void LawnScattered(EmberdeepHexBoard.Tile t,Vector2 c,float top,float outside,bool slot,System.Func<int,float> H)
        {
            float nudge=(H(3)-.5f)*BloomJitter;
            int clusters=t.Apron?1+(H(1)<.3f?1:0):(t.Border?2:1)+(int)(H(1)*3.99f)+(Bloom(c,nudge)>.65f?1:0);
            for(int i=0;i<clusters;i++)
            {
                if(!Spot(c,H(10+i),H(20+i),slot?SlotClear:0,.2f,out var p))continue;
                var foot=new Vector3(p.x,top,p.y);
                float bloom=Bloom(p,nudge);
                float chance=Mathf.Lerp(FlowerBare,FlowerDrift,Mathf.SmoothStep(0,1,Mathf.InverseLerp(.3f,.7f,bloom)));
                if(H(30+i)<chance){FlowerCluster(foot,H(40+i),outside,bloom>.6f?8:5);continue;}
                float pick=H(130+i);
                if(pick<.4f)Dome(foot,.09f+.04f*H(50+i),.026f,Clover,H(60+i),outside,false);
                else if(pick<.85f)Tufts(foot,4+(int)(H(70+i)*3),.09f,Tuft,H(80+i),outside);
                else Pebbles(foot,1+(int)(H(90+i)*2),H(95+i),outside);
            }
            if(!t.Apron && H(5)<StrayFlower && Spot(c,H(6),H(7),slot?SlotClear:0,.12f,out var stray))
                FlowerCluster(new Vector3(stray.x,top,stray.y),H(8),outside,1);
        }

        // The lawn's bloom at a board spot, 0 (bare) .. 1 (a drift of flowers): slow value noise, centred on the level.
        float Bloom(Vector2 p,float nudge)=>Mathf.Clamp01(.5f+.5f*EmberdeepHexBoard.Noise(p.x*BloomScale,p.y*BloomScale,decorSeed*7+BloomSalt+(Flowers.Old?0:Flowers.Seed*13))+bloomShift+nudge);

        // A free spot for a prop: within DecorReach of the centre, at least `inner` from it, clear of the avoid list and of
        // this tile's other props by `spacing`. Three tries.
        bool Spot(Vector2 c,float u,float v,float inner,float spacing,out Vector2 p)
        {
            for(int attempt=0;attempt<3;attempt++)
            {
                float a=(u+attempt*.37f)*Mathf.PI*2,r=Mathf.Lerp(inner,DecorReach,Mathf.Sqrt((v+attempt*.53f)%1f));
                p=c+new Vector2(Mathf.Cos(a),Mathf.Sin(a))*r;
                if(Clear(p,spacing)){placed.Add(p);return true;}
            }
            p=default;return false;
        }
        bool Clear(Vector2 p,float spacing)
        {
            if(Avoided(p))return false;
            foreach(var q in placed)if((q-p).sqrMagnitude<spacing*spacing)return false;
            // Off this tile's clumps: other props keep outside a clump's rim.
            foreach(var q in clumpAt)
            {
                float d=q.y+spacing*.3f;
                if((new Vector2(q.x,q.z)-p).sqrMagnitude<d*d)return false;
            }
            return true;
        }

        // ---- Props ----------------------------------------------------------------------------------------------------
        // A Decor vertex: UV0 x = height above the prop's foot (the shader wilts it by scorch), z the part tag.
        void D(Vector3 p,Vector3 normal,Color color,float ao,float foot,float outside,float stone=0)
        {
            Vertex(p,normal,color,ao,new Vector4(Mathf.Max(0,p.y-foot),0,PartDecor,outside),new Vector4(0,stone,0,0));
        }
        void Tri(int a,int b,int c,Vector3 outward){Triangle(a,b,c,outward);}
        void TwoSided(int a,int b,int c,Vector3 n){Triangle(a,b,c,n);Triangle(a,b,c,-n);}

        // At most `max` flowers: mostly a pair or three, now and then a patch (count skewed low); tight or loose by the clump.
        void FlowerCluster(Vector3 foot,float seed,float outside,int max)
        {
            float n=EmberdeepHexBoard.Hash((int)(seed*7331),59),loose=EmberdeepHexBoard.Hash((int)(seed*4513),83);
            int count=Mathf.Min(max,2+(int)(n*n*6.99f));
            int colour=(int)(EmberdeepHexBoard.Hash((int)(seed*9973),17)*Petals.Length)%Petals.Length;
            float spread=.03f+.07f*loose;
            for(int i=0;i<count;i++)
            {
                float h0=EmberdeepHexBoard.Hash((int)(seed*7919)+i*13,i*31),h1=EmberdeepHexBoard.Hash(i*53,(int)(seed*6007)-i*7);
                float a=(h0+i*.618f)*Mathf.PI*2,r=count==1?0:.015f+spread*Mathf.Sqrt(h1);
                var at=foot+new Vector3(Mathf.Cos(a)*r,0,Mathf.Sin(a)*r);
                // Mostly one colour per clump, the odd stray.
                int k=h1<.82f?colour:(colour+1+(int)(h0*3))%Petals.Length;
                Flower(at,.06f+.07f*h0,Petals[k],Hearts[k],h1,outside);
            }
            // A few leaves at the clump's foot.
            Leaves(foot,Mathf.Min(3,1+count/2),seed*.7f+.1f,outside,Stem,.03f+spread*.5f);
            Props++;
        }
        // Stem (a thin three-sided spike) and a five-petal star head facing up; headScale sizes the head (clumps).
        void Flower(Vector3 at,float height,Color petal,Color heart,float seed,float outside,float headScale=1)
        {
            float foot=at.y;var head=at+new Vector3((seed-.5f)*.018f,height,(.5f-seed)*.014f);
            Spike(at,head,.007f,Stem,foot,outside);
            int centre=vertices.Count;D(head+Vector3.up*.004f,Vector3.up,heart,1,foot,outside);
            float spin=seed*Mathf.PI*2,R=height<.02f?.02f:(.05f+.016f*seed)*headScale;
            FlowerHeads++;
            for(int k=0;k<10;k++)
            {
                float a=spin+k*Mathf.PI/5,r=(k&1)==0?R:R*.42f;
                D(head+new Vector3(Mathf.Cos(a)*r,(k&1)==0?-.006f:0,Mathf.Sin(a)*r),Vector3.up,petal,(k&1)==0?.95f:.85f,foot,outside);
            }
            for(int k=0;k<10;k++)Tri(centre,centre+1+k,centre+1+(k+1)%10,Vector3.up);
        }
        void Spike(Vector3 from,Vector3 to,float radius,Color color,float foot,float outside)
        {
            int v=vertices.Count;
            for(int k=0;k<3;k++)
            {
                float a=k*Mathf.PI*2/3;var o=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a));
                D(from+o*radius,o,color,.6f,foot,outside);
            }
            D(to,Vector3.up,color,1,foot,outside);
            for(int k=0;k<3;k++)
            {
                var o=(vertices[v+k]+vertices[v+(k+1)%3])*.5f-from;o.y=0;
                Tri(v+k,v+(k+1)%3,v+3,o.normalized);
            }
        }
        // A low lumpy dome (clover, moss): a jittered ring on the top and a raised centre.
        void Dome(Vector3 foot,float radius,float height,Color color,float seed,float outside,bool stone)
        {
            const int N=7;int v=vertices.Count;
            D(foot+Vector3.up*height,Vector3.up,color*1.05f,1,foot.y,outside,stone?1:0);
            for(int k=0;k<N;k++)
            {
                float a=(k+seed)*Mathf.PI*2/N,j=.75f+.5f*EmberdeepHexBoard.Hash(k*13,(int)(seed*5003));
                var o=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a));
                D(foot+o*radius*j+Vector3.up*.002f,(o*.6f+Vector3.up).normalized,color*.85f,.7f,foot.y,outside,stone?1:0);
            }
            for(int k=0;k<N;k++)Tri(v,v+1+k,v+1+(k+1)%N,Vector3.up);
            Props++;
        }
        void Tufts(Vector3 foot,int blades,float height,Color color,float seed,float outside)
        {
            for(int i=0;i<blades;i++)
            {
                float h0=EmberdeepHexBoard.Hash(i*17,(int)(seed*7001)),a=(seed+i/(float)blades)*Mathf.PI*2;
                var o=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a));var side=new Vector3(-o.z,0,o.x);
                var b=foot+o*.014f;int v=vertices.Count;
                D(b-side*.011f,o,color*.8f,.6f,foot.y,outside);D(b+side*.011f,o,color*.8f,.6f,foot.y,outside);
                D(b+o*(.03f+.035f*h0)+Vector3.up*height*(.7f+.6f*h0),o,color*1.15f,1,foot.y,outside);
                TwoSided(v,v+1,v+2,o);
            }
            Props++;
        }
        void Pebbles(Vector3 foot,int count,float seed,float outside)
        {
            for(int i=0;i<count;i++)
            {
                float h0=EmberdeepHexBoard.Hash(i*29+(int)(seed*3001),i*7),h1=EmberdeepHexBoard.Hash(i*41,(int)(seed*4093)+i);
                float a=(seed+i*.37f)*Mathf.PI*2,r=i==0?0:.05f+.06f*h0;
                var at=foot+new Vector3(Mathf.Cos(a)*r,0,Mathf.Sin(a)*r);float size=.03f+.03f*h1;
                var tone=Pebble*(.8f+.35f*h0);tone.a=1;
                if(h1>.7f)tone=Color.Lerp(tone,new Color(.55f,.47f,.38f),.5f); // a warmer brown one now and then
                const int N=5;int v=vertices.Count;
                D(at+Vector3.up*size*.7f,Vector3.up,tone,1,foot.y,outside,1);
                for(int k=0;k<N;k++)
                {
                    float b=(k+h0)*Mathf.PI*2/N;var o=new Vector3(Mathf.Cos(b)*(1+.3f*h1),0,Mathf.Sin(b));
                    D(at+o*size-Vector3.up*.002f,(o+Vector3.up*.8f).normalized,tone*.85f,.55f,foot.y,outside,1);
                }
                for(int k=0;k<N;k++)Tri(v,v+1+k,v+1+(k+1)%N,Vector3.up);
            }
            Props++;
        }
        // Flat leaves lying on the ground (a diamond each), slightly tilted.
        void Leaves(Vector3 foot,int count,float seed,float outside,Color? tint=null,float spread=.07f)
        {
            for(int i=0;i<count;i++)
            {
                float h0=EmberdeepHexBoard.Hash(i*37+(int)(seed*2003),i*11),h1=EmberdeepHexBoard.Hash(i*19,(int)(seed*3019)+i);
                float a=(seed+i*.41f)*Mathf.PI*2,r=spread*h0;
                var at=foot+new Vector3(Mathf.Cos(a)*r,.002f+.002f*i,Mathf.Sin(a)*r);
                float yaw=h1*Mathf.PI*2;var o=new Vector3(Mathf.Cos(yaw),0,Mathf.Sin(yaw));var side=new Vector3(-o.z,0,o.x);
                float len=.035f+.02f*h1,wid=len*.42f;
                var tone=(tint??Color.Lerp(Leaf,Moss,h0*.6f))*(.85f+.3f*h1);tone.a=1;
                var n=(Vector3.up+o*.15f).normalized;int v=vertices.Count;
                D(at-o*len,n,tone,.8f,foot.y,outside);D(at+side*wid,n,tone,.9f,foot.y,outside);
                D(at+o*len+Vector3.up*.007f,n,tone,1,foot.y,outside);D(at-side*wid,n,tone,.9f,foot.y,outside);
                Tri(v,v+1,v+2,Vector3.up);Tri(v,v+2,v+3,Vector3.up);
            }
            if(tint==null)Props++;
        }
        void Twigs(Vector3 foot,int count,float seed,float outside)
        {
            for(int i=0;i<count;i++)
            {
                float h0=EmberdeepHexBoard.Hash(i*23+(int)(seed*1999),i*5),yaw=(seed+i*.29f)*Mathf.PI*2;
                var o=new Vector3(Mathf.Cos(yaw),0,Mathf.Sin(yaw));float len=.08f+.08f*h0;
                var a=foot+new Vector3(-o.z,0,o.x)*(.035f*i)+Vector3.up*.007f;
                Log(a-o*len*.5f,a+o*len*.5f,.008f,Twig,foot.y,outside);
            }
            Props++;
        }
        // A thin three-sided bar lying on the ground.
        void Log(Vector3 a,Vector3 b,float radius,Color color,float foot,float outside)
        {
            var axis=(b-a).normalized;var side=Vector3.Cross(Vector3.up,axis).normalized;
            int v=vertices.Count;
            for(int k=0;k<3;k++)
            {
                float ang=k*Mathf.PI*2/3;var o=(Vector3.up*Mathf.Cos(ang)+side*Mathf.Sin(ang))*radius;
                D(a+o,o.normalized,color,.7f,foot,outside);D(b+o,o.normalized,color,.8f,foot,outside);
            }
            for(int k=0;k<3;k++)
            {
                int k1=(k+1)%3;var o=(vertices[v+2*k]+vertices[v+2*k1])*.5f-a;o-=axis*Vector3.Dot(o,axis);
                Tri(v+2*k,v+2*k1,v+2*k1+1,o.normalized);Tri(v+2*k,v+2*k1+1,v+2*k+1,o.normalized);
            }
        }
        void Mushrooms(Vector3 foot,int count,float seed,float outside)
        {
            var cap=seed<.5f?Cream:BrownCap;
            for(int i=0;i<count;i++)
            {
                float h0=EmberdeepHexBoard.Hash(i*31+(int)(seed*2711),i*3),a=(seed+i*.33f)*Mathf.PI*2,r=i==0?0:.04f+.035f*h0;
                var at=foot+new Vector3(Mathf.Cos(a)*r,0,Mathf.Sin(a)*r);float h=.045f+.04f*h0*(i==0?1:.7f),R=.025f+.02f*h0*(i==0?1:.7f);
                Spike(at,at+Vector3.up*h,.008f,new Color(.88f,.84f,.74f),foot.y,outside);
                const int N=6;int v=vertices.Count;var tone=cap*(.9f+.2f*h0);tone.a=1;
                D(at+Vector3.up*(h+R*.6f),Vector3.up,tone*1.08f,1,foot.y,outside);
                for(int k=0;k<N;k++)
                {
                    float b=k*Mathf.PI*2/N;var o=new Vector3(Mathf.Cos(b),0,Mathf.Sin(b));
                    D(at+o*R+Vector3.up*(h-R*.1f),(o+Vector3.up).normalized,tone*.85f,.85f,foot.y,outside);
                }
                for(int k=0;k<N;k++)Tri(v,v+1+k,v+1+(k+1)%N,Vector3.up);
                int u=vertices.Count;D(at+Vector3.up*(h-R*.25f),Vector3.down,tone*.55f,.5f,foot.y,outside);
                for(int k=0;k<N;k++){var q=vertices[v+1+k];D(q,Vector3.down,tone*.55f,.5f,foot.y,outside);}
                for(int k=0;k<N;k++)Tri(u,u+1+k,u+1+(k+1)%N,Vector3.down);
            }
            Props++;
        }
        void SeedHeads(Vector3 foot,int count,float seed,float outside)
        {
            for(int i=0;i<count;i++)
            {
                float h0=EmberdeepHexBoard.Hash(i*43+(int)(seed*3307),i*9),a=(seed+i*.27f)*Mathf.PI*2,r=.05f*h0;
                var at=foot+new Vector3(Mathf.Cos(a)*r,0,Mathf.Sin(a)*r);var top=at+new Vector3((h0-.5f)*.035f,.1f+.05f*h0,(.5f-h0)*.025f);
                Spike(at,top,.005f,Tuft,foot.y,outside);
                Spike(top-Vector3.up*.028f,top+Vector3.up*.01f,.011f,Seed,foot.y,outside);
            }
            Props++;
        }
        // Reeds in the water along each edge whose neighbour is land (not river, not off the board), clear of the fords; a
        // lily pad on some border river tiles.
        static readonly Vector2Int[] decorProbe=new Vector2Int[6];
        void RiverBank(EmberdeepHexBoard board,EmberdeepHexBoard.Tile t,Vector2 c,float top,float outside,System.Func<int,float> H)
        {
            EmberdeepHexBoard.Neighbours(t.Column,t.Row,decorProbe);
            int made=0;
            for(int i=0;i<6 && made<3;i++)
            {
                int n=board.Find(decorProbe[i].x,decorProbe[i].y);
                if(n<0 || board.Tiles[n].Kind==HexTileKind.River || H(100+i)>.55f)continue;
                var toward=new Vector2(board.Tiles[n].Position.x-c.x,board.Tiles[n].Position.z-c.y).normalized;
                var side=new Vector2(-toward.y,toward.x);
                var p=c+toward*.38f+side*(H(110+i)-.5f)*.3f;
                bool nearFord=false;foreach(var f in board.Fords)if(Mathf.Abs(f.A.x-p.x)<FordClear && p.y>Mathf.Min(f.A.y,f.B.y)-.1f && p.y<Mathf.Max(f.A.y,f.B.y)+.1f)nearFord=true;
                if(nearFord || !Clear(p,.1f))continue;
                placed.Add(p);Reeds(new Vector3(p.x,top,p.y),3+(int)(H(120+i)*3),H(130+i),outside);made++;
            }
            if(t.Border && H(140)<.35f && Spot(c,H(141),H(142),0,.12f,out var pad))LilyPad(new Vector3(pad.x,top+.003f,pad.y),H(143),outside);
        }
        void Reeds(Vector3 foot,int count,float seed,float outside)
        {
            for(int i=0;i<count;i++)
            {
                float h0=EmberdeepHexBoard.Hash(i*47+(int)(seed*4111),i*13),a=(seed+i*.31f)*Mathf.PI*2,r=.045f*h0;
                var at=foot+new Vector3(Mathf.Cos(a)*r,0,Mathf.Sin(a)*r);
                var o=new Vector3(Mathf.Cos(a+1.3f),0,Mathf.Sin(a+1.3f));var side=new Vector3(-o.z,0,o.x);
                float h=.15f+.1f*h0;int v=vertices.Count;
                D(at-side*.007f,o,Reed*.8f,.6f,foot.y,outside);D(at+side*.007f,o,Reed*.8f,.6f,foot.y,outside);
                D(at+o*.025f*h0+Vector3.up*h,o,Reed*1.15f,1,foot.y,outside);
                TwoSided(v,v+1,v+2,o);
                if(h0>.55f)Spike(at+Vector3.up*h*.62f,at+Vector3.up*h*.82f,.01f,Cattail,foot.y,outside);
            }
            Props++;
        }
        void LilyPad(Vector3 at,float seed,float outside)
        {
            const int N=8;int v=vertices.Count;float R=.06f+.025f*seed,notch=seed*Mathf.PI*2;
            D(at,Vector3.up,Pad*1.05f,1,at.y,outside);
            for(int k=0;k<=N;k++)
            {
                float a=notch+.35f+k*(Mathf.PI*2-.7f)/N;
                D(at+new Vector3(Mathf.Cos(a)*R,0,Mathf.Sin(a)*R),Vector3.up,Pad*.9f,.9f,at.y,outside);
            }
            for(int k=0;k<N;k++)Tri(v,v+1+k,v+2+k,Vector3.up);
            if(seed>.6f)Flower(at+new Vector3(Mathf.Cos(notch+3)*R*.3f,0,Mathf.Sin(notch+3)*R*.3f),.006f,Petals[0],Hearts[0],seed,outside);
            Props++;
        }
    }
}
