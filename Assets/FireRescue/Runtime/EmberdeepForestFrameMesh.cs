using System.Collections.Generic;
using UnityEngine;

namespace FireRescue
{
    // Forest UI skin (owner item 10, 2026-12-03, D7-B): one mesh per framed board, built in the frame's space (board-local
    // metres, origin at the board's centre, the face at z = front, the viewer on -z). Submesh 0: round bark branches
    // (two rails, two posts poking past them, lashed joints) for Emberdeep/Forest Frame. Submesh 1: ivy cards (corner
    // clusters, garlands on the top rail, strands on tall boards, a bunch low down) and the orb socket on big boards, all
    // from one atlas, for Emberdeep/Forest Cutout. The layout comes from a seed, so a board looks the same every time.
    public static class EmberdeepForestFrameMesh
    {
        // EDV2_UiIvyAtlas.png (.agents/local/tools/emberdeep-uiart/process_textures.py): u0, v0, u1, v1.
        static readonly Vector4 GarlandHeavy=new(0f,.80566f,.65625f,1f),GarlandLight=new(0f,.63672f,.65039f,.79395f),
            StrandThick=new(.71387f,.48828f,.88184f,1f),StrandThin=new(.89453f,.51074f,1f,1f),
            CornerBig=new(0f,.26172f,.35352f,.625f),CornerSmall=new(.36523f,.30078f,.6875f,.625f),
            BunchBig=new(.71387f,.30664f,.90332f,.47656f),BunchSmall=new(.71387f,.14746f,.8584f,.29492f),
            OrbSocket=new(.36523f,.00098f,.61914f,.28906f);
        // Bark tile size in metres along and around a branch.
        public const float BarkTile=.075f;
        // Boards at least this wide (metres) carry the orb socket on the top rail.
        public const float OrbBoardWidth=.45f;
        // The socket card's width (metres) and the point of it placed at the orb (fractions from its lower left); its painted
        // water disc in the atlas (u, v, radius in u: Emberdeep/Forest Cutout's ORB_CENTRE and ORB_RADIUS).
        static readonly Vector2 OrbAnchor=new(.5f,.42f);
        const float OrbDiscU=.49109f,OrbDiscV=.14715f,OrbDiscRadius=.08186f;
        static float SizeFactor(float sx,float sy)=>Mathf.Clamp(Mathf.Min(sx,sy)/.36f,.5f,1.1f);
        public static float OrbWidth(float sx,float sy)=>Mathf.Clamp(.085f*SizeFactor(sx,sy),.055f,.095f);
        // Where the socket's painted water disc sits from the orb point (Build's orb), metres in the frame's space, and its
        // radius: a real gem set in the socket centres here (EmberdeepCamp.MenuGem, 2026-12-05).
        public static Vector3 OrbDiscOffset(float sx,float sy,out float radius)
        {
            float w=OrbWidth(sx,sy),uw=OrbSocket.z-OrbSocket.x,vh=OrbSocket.w-OrbSocket.y,h=w*vh/uw;
            radius=OrbDiscRadius/uw*w;
            return new Vector3(((OrbDiscU-OrbSocket.x)/uw-OrbAnchor.x)*w,((OrbDiscV-OrbSocket.y)/vh-OrbAnchor.y)*h,0);
        }

        sealed class Builder
        {
            public readonly List<Vector3> v=new();public readonly List<Vector3> n=new();public readonly List<Vector2> uv=new();
            public readonly List<Color32> c=new();public readonly List<int> bark=new(),cards=new();
        }

        // Smooth 1D noise from three sines, about -1..1.
        static float Noise(float x)=>Mathf.Sin(x)*.5f+Mathf.Sin(x*2.31f+1.7f)*.3f+Mathf.Sin(x*4.13f+.4f)*.2f;
        static Color32 C(float moss,float occlusion,float cord)=>new((byte)(Mathf.Clamp01(moss)*255),(byte)(Mathf.Clamp01(occlusion)*255),(byte)(Mathf.Clamp01(cord)*255),255);

        // A round, gnarled branch from a to b: radius swells and the centre line wanders a little, the bark spirals
        // (twisted), ends taper and are capped. side: a unit axis across the branch in the board plane.
        static void Branch(Builder m,Vector3 a,Vector3 b,Vector3 side,float radius,float mossOnTop,float seed)
        {
            var d=b-a;float len=d.magnitude;if(len<1e-4f)return;var t=d/len;
            var n1=Vector3.Normalize(side-Vector3.Dot(side,t)*t);var n2=Vector3.Cross(t,n1);
            const int Sides=10;int rings=Mathf.Max(4,Mathf.CeilToInt(len/.02f))+1;
            int around=Mathf.Max(1,Mathf.RoundToInt(2*Mathf.PI*radius/BarkTile));
            float twist=.35f+.25f*Mathf.Abs(Noise(seed*3.1f));
            int start=m.v.Count;
            for(int i=0;i<rings;i++)
            {
                float s=i/(float)(rings-1),along=s*len;
                float end=Mathf.Min(along,len-along);float taper=Mathf.Lerp(.72f,1,Mathf.SmoothStep(0,1,end/(radius*2.2f)));
                float swell=1+.13f*Noise(along/.055f+seed)+.05f*Noise(along/.019f+seed*1.7f);
                var centre=a+t*along+n1*(.22f*radius*Noise(along/.11f+seed*2.3f))+n2*(.10f*radius*Noise(along/.13f+seed*.7f));
                for(int j=0;j<=Sides;j++)
                {
                    float angle=j/(float)Sides*2*Mathf.PI;var dir=Mathf.Cos(angle)*n1+Mathf.Sin(angle)*n2;
                    float bump=1+.06f*Noise(angle*3+along/.03f+seed);
                    m.v.Add(centre+dir*radius*swell*taper*bump);m.n.Add(dir);
                    m.uv.Add(new Vector2(j/(float)Sides*around+along/BarkTile*twist*.25f,along/BarkTile));
                    // Moss on the upper side of the top rail, in patches; the side against the board is darker.
                    float moss=mossOnTop*Mathf.SmoothStep(0,1,(dir.y-.1f)/.6f)*Mathf.Clamp01(.55f+.8f*Noise(along/.07f+seed*4.1f));
                    float occlusion=1-.55f*Mathf.Clamp01(dir.z);
                    m.c.Add(C(moss,occlusion,0));
                }
            }
            for(int i=0;i<rings-1;i++)for(int j=0;j<Sides;j++)
            {
                int k=start+i*(Sides+1)+j,k2=k+Sides+1;
                m.bark.Add(k);m.bark.Add(k+1);m.bark.Add(k2);m.bark.Add(k+1);m.bark.Add(k2+1);m.bark.Add(k2);
            }
            Cap(m,start,Sides,-t,false);Cap(m,start+(rings-1)*(Sides+1),Sides,t,true);
        }
        // A cut end: a fan over the last ring, in darker bark.
        static void Cap(Builder m,int ring,int sides,Vector3 normal,bool far)
        {
            var centre=Vector3.zero;for(int j=0;j<sides;j++)centre+=m.v[ring+j];centre/=sides;
            int hub=m.v.Count;m.v.Add(centre);m.n.Add(normal);m.uv.Add(new Vector2(.5f,.5f));m.c.Add(C(0,.55f,0));
            int first=m.v.Count;
            for(int j=0;j<=sides;j++){m.v.Add(m.v[ring+j]);m.n.Add(normal);m.uv.Add(new Vector2(j*.1f,0));m.c.Add(C(0,.6f,0));}
            for(int j=0;j<sides;j++)
            {if(far){m.bark.Add(hub);m.bark.Add(first+j);m.bark.Add(first+j+1);}else{m.bark.Add(hub);m.bark.Add(first+j+1);m.bark.Add(first+j);}}
        }
        // Lashing: a few cord wraps around a branch at `at`, along `axis`.
        static void Lashing(Builder m,Vector3 at,Vector3 axis,Vector3 side,float radius,int wraps)
        {
            var t=axis.normalized;var n1=Vector3.Normalize(side-Vector3.Dot(side,t)*t);var n2=Vector3.Cross(t,n1);
            float cord=radius*.2f,loop=radius*1.13f;const int Around=14,Sides=5;
            for(int w=0;w<wraps;w++)
            {
                var centre=at+t*((w-(wraps-1)*.5f)*cord*2.1f);int start=m.v.Count;
                for(int i=0;i<=Around;i++)
                {
                    float a=i/(float)Around*2*Mathf.PI;var radial=Mathf.Cos(a)*n1+Mathf.Sin(a)*n2;
                    var ring=centre+radial*loop;
                    for(int j=0;j<=Sides;j++)
                    {
                        float b=j/(float)Sides*2*Mathf.PI;var dir=Mathf.Cos(b)*radial+Mathf.Sin(b)*t;
                        m.v.Add(ring+dir*cord);m.n.Add(dir);m.uv.Add(new Vector2(i/(float)Around*3,j/(float)Sides));m.c.Add(C(0,1-.4f*Mathf.Clamp01(radial.z),1));
                    }
                }
                for(int i=0;i<Around;i++)for(int j=0;j<Sides;j++)
                {
                    int k=start+i*(Sides+1)+j,k2=k+Sides+1;
                    m.bark.Add(k);m.bark.Add(k2);m.bark.Add(k+1);m.bark.Add(k+1);m.bark.Add(k2);m.bark.Add(k2+1);
                }
            }
        }
        // An atlas card facing -z. anchor: the point of the card (fractions from its lower left) placed at `at`.
        static void Card(Builder m,Vector4 rect,Vector3 at,float width,Vector2 anchor,bool flip,float degrees,float brightness,float glow=0)
        {
            float aspect=(rect.z-rect.x)/(rect.w-rect.y),height=width/aspect;
            var rotation=Quaternion.Euler(0,0,degrees);int start=m.v.Count;
            var tint=new Color32((byte)(Mathf.Clamp01(brightness)*255),(byte)(Mathf.Clamp01(brightness)*255),(byte)(Mathf.Clamp01(brightness)*255),(byte)(Mathf.Clamp01(glow)*255));
            for(int i=0;i<4;i++)
            {
                float fx=i==1 || i==2?1:0,fy=i>=2?1:0;
                var local=new Vector3((fx-(flip?1-anchor.x:anchor.x))*width,(fy-anchor.y)*height,0);
                m.v.Add(at+rotation*local);m.n.Add(Vector3.back);
                float u=Mathf.Lerp(rect.x,rect.z,flip?1-fx:fx);m.uv.Add(new Vector2(u,Mathf.Lerp(rect.y,rect.w,fy)));m.c.Add(tint);
            }
            m.cards.Add(start);m.cards.Add(start+2);m.cards.Add(start+1);m.cards.Add(start);m.cards.Add(start+3);m.cards.Add(start+2);
        }

        // sx, sy, sz: the board's size in metres. orb: where the orb socket's water sits (frame space), if the board has one.
        public static Mesh Build(float sx,float sy,float sz,int seed,out Vector3 orb,out bool hasOrb)
        {
            var rng=new System.Random(seed);float R(float lo,float hi)=>lo+(float)rng.NextDouble()*(hi-lo);
            var m=new Builder();
            float w=sx*.5f,h=sy*.5f,front=-sz*.5f,k=SizeFactor(sx,sy);
            float r=.0135f*k,top=r*1.15f;
            float railZ=front-r*.18f,postZ=front+r*.22f;
            // Posts first (behind), poking out past the rails; then the rails, overshooting the posts.
            Branch(m,new Vector3(-w,-h-r*1.3f,postZ),new Vector3(-w,h+r*2.4f,postZ),Vector3.right,r*1.04f,0,R(0,50));
            Branch(m,new Vector3(w,-h-r*1.3f,postZ),new Vector3(w,h+r*2.4f,postZ),Vector3.right,r*1.04f,0,R(0,50));
            Branch(m,new Vector3(-w-r*1.9f,h,railZ),new Vector3(w+r*1.9f,h,railZ),Vector3.up,top,.85f,R(0,50));
            Branch(m,new Vector3(-w-r*1.6f,-h,railZ),new Vector3(w+r*1.6f,-h,railZ),Vector3.up,r,.25f,R(0,50));
            // Lashed joints: wraps on each post just inside the crossing.
            foreach(var x in new[]{-w,w})
            {
                Lashing(m,new Vector3(x,h-top*1.9f,postZ),Vector3.up,Vector3.right,r*1.04f,3);
                Lashing(m,new Vector3(x,-h+r*1.8f,postZ),Vector3.up,Vector3.right,r*1.04f,2);
            }
            // ---- Ivy --------------------------------------------------------------------------------------------
            float ivyZ=railZ-top-.0025f,layer=0;float Z(){layer+=.0006f;return ivyZ-layer;}
            // Corner clusters: the vine runs along the top rail and hangs down the post.
            bool bigLeft=rng.NextDouble()<.5;float cornerW=Mathf.Clamp(sx*.22f,.07f,.2f)*Mathf.Lerp(.9f,1.05f,k-.5f);
            Card(m,bigLeft?CornerBig:CornerSmall,new Vector3(-w-r*.6f,h+top*.9f,Z()),cornerW*R(.95f,1.05f),new Vector2(.09f,.9f),false,R(-3,2),R(.9f,1));
            Card(m,bigLeft?CornerSmall:CornerBig,new Vector3(w+r*.6f,h+top*.9f,Z()),cornerW*R(.95f,1.05f),new Vector2(.09f,.9f),true,R(-2,3),R(.9f,1));
            // The orb socket on big boards, centred on the top rail; the garlands leave it room.
            hasOrb=sx>=OrbBoardWidth;float orbW=OrbWidth(sx,sy);orb=new Vector3(0,h+top*.9f,ivyZ-.004f);
            if(hasOrb)Card(m,OrbSocket,orb,orbW,OrbAnchor,false,0,1,1);
            // Garlands along the top rail between the corner clusters (and around the orb).
            float garlandW=Mathf.Clamp(.25f*k,.12f,.3f);
            void Run(float from,float to)
            {
                float x=from;int guard=0;
                while(x<to-garlandW*.25f && guard++<20)
                {
                    float width=Mathf.Min(garlandW*R(.85f,1.1f),Mathf.Max(to-x,garlandW*.5f)+garlandW*.15f);
                    bool heavy=rng.NextDouble()<(sx>.6f?.6f:.35f);
                    Card(m,heavy?GarlandHeavy:GarlandLight,new Vector3(x+width*.5f,h+top*R(.2f,.6f),Z()),width,new Vector2(.5f,heavy?.66f:.7f),rng.NextDouble()<.5,R(-3,3),R(.8f,.95f));
                    x+=width*R(.72f,.85f);
                }
            }
            float inner=cornerW*.62f;
            if(hasOrb){Run(-w+inner,-orbW*.5f);Run(orbW*.5f,w-inner);}else Run(-w+inner,w-inner);
            // Strands hanging down the posts on tall boards.
            if(sy>=.32f)
            {
                bool thickLeft=rng.NextDouble()<.5;float length=Mathf.Clamp(sy*.32f,.1f,.3f);
                foreach(var side in new[]{-1,1})
                {
                    bool thick=(side<0)==thickLeft;var rect=thick?StrandThick:StrandThin;
                    float aspect=(rect.z-rect.x)/(rect.w-rect.y);
                    Card(m,rect,new Vector3(side*(w+r*R(-.2f,.5f)),h-top*.5f,Z()),length*aspect*R(.9f,1.05f),new Vector2(.5f,.97f),rng.NextDouble()<.5,R(-2,2),R(.75f,.88f));
                }
            }
            // One small bunch on a bottom lashing: the bottom rail stays mostly bare.
            if(sx>=.25f)
            {
                float side=rng.NextDouble()<.5?-1:1;
                Card(m,rng.NextDouble()<.5?BunchSmall:BunchBig,new Vector3(side*(w-r*.3f),-h+r*1.2f,Z()),Mathf.Clamp(.06f*k,.035f,.07f),new Vector2(.5f,.45f),side>0,R(-10,10),R(.72f,.85f));
            }
            var mesh=new Mesh{name="Forest frame"};
            if(m.v.Count>65000)mesh.indexFormat=UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(m.v);mesh.SetNormals(m.n);mesh.SetUVs(0,m.uv);mesh.SetColors(m.c);
            mesh.subMeshCount=2;mesh.SetTriangles(m.bark,0);mesh.SetTriangles(m.cards,1);mesh.RecalculateBounds();
            return mesh;
        }
    }
}
