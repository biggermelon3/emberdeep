using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace FireRescue
{
    // Decorative, bounded and arena-local. Never changes water or fire simulation.
    public sealed class EmberdeepEnvironmentVfx : MonoBehaviour
    {
        // Triangles: glints 14 + dust 80 + board wind (high 240 + low 128 + leaves 20; the legacy drift 200) + updrafts 64.
        public const int DustCount=40, WindCount=10, BoardStreaks=12, LowStreaks=8, Leaves=10, MaximumTriangles=576;
        public float Clock { get; private set; }
        // LoopSpec §4.2: the wind ribbons blow with the board's wind (EmberdeepWind's easing), only while it blows (round 2:
        // calm levels stay calm; the legacy flow keeps the old gentle drift to +x), gust harder through a shift warning, and
        // turn to a new wind over about a second. Low streaks skim LowHeight over the tiles. *tune*
        public const float WindTurnDegreesPerSecond=110, GustSpeed=2.3f, GustOpacity=1.8f, UpdraftLean=4f, WindOpacity=1.7f, LowHeight=.32f;
        public float WindDegrees => windDegrees;
        public float WindStrength => windStrength;
        public bool Gusting { get; private set; }
        // What the last Tick drew of the board wind (tests).
        public int LastStreaks { get; private set; }
        public int LastLowStreaks { get; private set; }
        public int LastLeaves { get; private set; }
        public EmberdeepWind Wind => wind;
        float windDegrees=90, windPhase, windStrength;
        EmberdeepWind wind;FireRescueGame game;
        public int TriangleCount=>indices.Count/3;
        public Bounds LocalBounds=>mesh?mesh.bounds:default;
        public Mesh EffectMesh=>mesh;
        Transform arena;
        Mesh mesh;
        Material material;
        Renderer[] creek;
        readonly List<Renderer> bakedFoam=new List<Renderer>();
        MaterialPropertyBlock block;
        readonly List<Vector3> vertices=new List<Vector3>(640);
        readonly List<Vector4> uvs=new List<Vector4>(640);
        readonly List<Color> colors=new List<Color>(640);
        readonly List<int> indices=new List<int>(960);
        public void Initialize(Transform owner)
        {
            if(mesh || !owner)return;
            block=new MaterialPropertyBlock();
            arena=owner;transform.SetParent(arena,false);
            material=new Material(Resources.Load<Shader>("EmberdeepEnvironmentFx")){name="Emberdeep bounded atmosphere"};
            mesh=new Mesh{name="Emberdeep creek and atmosphere"};mesh.MarkDynamic();
            gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
            var renderer=gameObject.AddComponent<MeshRenderer>();renderer.sharedMaterial=material;
            renderer.shadowCastingMode=ShadowCastingMode.Off;renderer.receiveShadows=false;
            renderer.lightProbeUsage=LightProbeUsage.Off;renderer.reflectionProbeUsage=ReflectionProbeUsage.Off;
            var water=new List<Renderer>();
            foreach(var r in arena.GetComponentsInChildren<Renderer>())
                if(r.sharedMaterial && r.sharedMaterial.shader.name=="Emberdeep/V2 Shallow Creek")water.Add(r);
            creek=water.ToArray();
            foreach(var r in arena.GetComponentsInChildren<Renderer>())
                if(r.name.Contains("CreekFoam") && r.enabled){bakedFoam.Add(r);r.enabled=false;}
            // The wind look's driver (round 2): on this object, no new children.
            wind=gameObject.AddComponent<EmberdeepWind>();game=GetComponentInParent<FireRescueGame>();
        }
        static float Hash(int i)=>Mathf.Repeat(Mathf.Sin(i*127.1f+19.7f)*43758.5453f,1);
        void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d,int style,Color color,float phase=0,float span=1)
        {
            int n=vertices.Count;vertices.Add(a);vertices.Add(b);vertices.Add(c);vertices.Add(d);
            uvs.Add(new Vector4(0,0,style,phase));uvs.Add(new Vector4(1,0,style,phase));
            uvs.Add(new Vector4(1,span,style,phase));uvs.Add(new Vector4(0,span,style,phase));
            for(int i=0;i<4;i++)colors.Add(color);
            indices.Add(n);indices.Add(n+1);indices.Add(n+2);indices.Add(n);indices.Add(n+2);indices.Add(n+3);
        }
        void Patch(Vector3 center,Vector3 right,Vector3 up,int style,Color color,float phase=0)
            =>Quad(center-right-up,center+right-up,center+right+up,center-right+up,style,color,phase);
        public void Tick(float dt,bool ready,Camera camera,FireRun run=null)
        {
            if(!mesh || !arena || !camera)return;
            if(ready && float.IsFinite(dt) && dt>0)Clock+=Mathf.Min(dt,.1f);
            material.SetFloat("_EffectTime",Clock);
            // Compact board (LoopSpec §5 Reach, EmberdeepBoardLayout): the creek and its glints sit on the squeezed apron,
            // and the wind streaks span the shallower board. The creek shader works in authored board space.
            bool compact=run!=null && run.CompactBoard;
            var creekFrame=compact?EmberdeepBoardLayout.CreekFrame:Matrix4x4.identity;
            foreach(var r in creek)if(r)
            {
                r.GetPropertyBlock(block);block.SetMatrix("_WorldToCreek",creekFrame*arena.worldToLocalMatrix);
                block.SetFloat("_CreekFrameEnabled",1);block.SetFloat("_CreekTime",Clock);r.SetPropertyBlock(block);
            }
            vertices.Clear();uvs.Clear();colors.Clear();indices.Clear();
            // Hex board (2026-12-03): the compact board's creek is hidden (its river is hex tiles, EmberdeepBoardFit), so no glints.
            int glints=compact && !EmberdeepHexTileView.LegacyLook?0:7;
            for(int i=0;i<glints;i++)
            {
                float x=Mathf.Lerp(4.05f,-4.05f,Mathf.Repeat(i/7f+Hash(i+140)*.06f+Clock*.050f,1));
                float z=2.1f+.035f*Mathf.Sin((x+4.2f)/.42f*.8f)+(Hash(i)-.5f)*.66f;
                if(compact)z=EmberdeepBoardLayout.Z(z);
                Patch(new Vector3(x,.035f,z),Vector3.right*(.11f+Hash(i+10)*.12f),Vector3.forward*.035f,5,new Color(.70f,.94f,.90f,.27f),i*.7f);
            }
            Vector3 right=arena.InverseTransformDirection(camera.transform.right).normalized;
            Vector3 up=arena.InverseTransformDirection(camera.transform.up).normalized;
            for(int i=0;i<DustCount;i++)
            {
                float age=Mathf.Repeat(Clock*(.035f+Hash(i+90)*.02f)+Hash(i+2),1);
                Vector3 at=new Vector3(Mathf.Lerp(-4.3f,4.3f,age),3.1f+Hash(i+30)*4.2f+Mathf.Sin(Clock*.5f+i)*.15f,3.5f+Hash(i+60)*4.3f);
                float size=.028f+Hash(i+100)*.032f,fade=Mathf.SmoothStep(0,1,Mathf.Min(age,1-age)*8);
                Patch(at,right*size,up*size,2,new Color(.92f,.84f,.60f,fade*.38f),i);
            }
            // Board wind (owner 2026-12-05 round 2, items 20-21): EmberdeepWind eases the run's wind (and sets the shader's
            // _EmberdeepWind); the streaks follow it and blow only while there is wind. Legacy flow / no run: the original
            // gentle drift to +x, unchanged.
            bool legacy=run==null || !run.BoardRules;
            Gusting=run!=null && run.WindWarning;
            float step=ready && float.IsFinite(dt) && dt>0?Mathf.Min(dt,.1f):0;
            if(wind)wind.Tick(step,run,arena,Calm,ready);
            if(legacy || !wind)
            {
                windDegrees=Mathf.MoveTowardsAngle(windDegrees,90,step*WindTurnDegreesPerSecond);
                windStrength=Mathf.MoveTowards(windStrength,0,step*1.5f);
            }
            else{windDegrees=wind.Degrees;windStrength=wind.Strength;}
            float gust=Gusting?.5f+.5f*Mathf.Sin(Clock*9):0;
            windPhase+=step*.14f*(1+1.6f*windStrength)*(1+(GustSpeed-1)*gust);
            var along=new Vector3(Mathf.Sin(windDegrees*Mathf.Deg2Rad),0,Mathf.Cos(windDegrees*Mathf.Deg2Rad));
            var side=new Vector3(-along.z,0,along.x);
            float opacity=(1+WindOpacity*windStrength)*(1+(GustOpacity-1)*gust);
            float thick=1+.6f*windStrength;
            var tone=Color.Lerp(new Color(.67f,.84f,.81f),new Color(.93f,.98f,.97f),windStrength);
            if(!legacy)BoardWind(run,arena.InverseTransformPoint(camera.transform.position),right,up,along,side,gust,compact);
            for(int i=0;legacy && i<WindCount;i++)
            {
                float age=Mathf.Repeat(windPhase+i*.34f,1),fade=Mathf.Sin(age*Mathf.PI);
                var eye=arena.InverseTransformPoint(camera.transform.position);
                bool near=i<3;
                // With wind the far ribbons skim just over the crowns, where the seat can see them.
                float height=near?Mathf.Max(2,eye.y-3.2f+i*.45f):Mathf.Lerp(1.35f+(i%3)*.65f,2.6f+(i%3)*.4f,Mathf.Clamp01(windStrength*3));
                // Calm (+x) reproduces the original layout exactly: lanes across z, travel along x.
                float centreZ=compact?EmberdeepBoardLayout.WindCenterZ:6.5f,travel=compact?EmberdeepBoardLayout.WindTravel:5.8f,laneStep=compact?EmberdeepBoardLayout.WindLaneStep:1.5f;
                var lane=near?new Vector3(eye.x,height,eye.z+2.2f+i*1.35f):new Vector3(0,height,centreZ)+side*((i-6)*laneStep);
                var center=lane+along*Mathf.Lerp(-travel,travel,age);
                for(int j=0;j<10;j++)
                {
                    float a=j/10f,b=(j+1)/10f;
                    Vector3 Point(float t)=>center+along*((t-.5f)*1.65f)+Vector3.up*(Mathf.Sin(t*5+Clock*.6f+i)*.08f)+side*(Mathf.Sin(t*3+i)*.10f);
                    float wa=Mathf.Sin(a*Mathf.PI)*.027f*thick,wb=Mathf.Sin(b*Mathf.PI)*.027f*thick;
                    Quad(Point(a)-up*wa,Point(a)+up*wa,Point(b)+up*wb,Point(b)-up*wb,3,new Color(tone.r,tone.g,tone.b,Mathf.Min(1,fade*(near?.11f:.19f)*opacity)));
                }
            }
            // Four bounded updrafts beside actual burning trunks. They stop as
            // soon as that tree is saved; no scene-wide fake smoke or wind source.
            if(run!=null)
            {
                int drawn=0;
                for(int i=0;i<run.Trees.Length && drawn<4;i++)
                {
                    var tree=run.Trees[i];if(tree.State!=TreeState.Burning)continue;drawn++;
                    float tall=FireRescueVfx.FlameScale(tree); // item 4 (2026-12-06): up its own tree's height
                    for(int j=0;j<8;j++)
                    {
                        float a=j/8f,b=(j+1)/8f;
                        // Smoke leans downwind with height.
                        Vector3 Point(float t){float angle=t*4+Clock*1.3f+i;return tree.Position+new Vector3(Mathf.Cos(angle)*(.35f+t*.16f),(.4f+t*2.15f)*tall-FireRun.TrunkColumn,Mathf.Sin(angle)*(.35f+t*.16f))+along*(windStrength*UpdraftLean*t*t);}
                        float wa=Mathf.Sin(a*Mathf.PI)*.025f,wb=Mathf.Sin(b*Mathf.PI)*.025f;
                        Quad(Point(a)-right*wa,Point(a)+right*wa,Point(b)+right*wb,Point(b)-right*wb,3,new Color(1,.86f,.61f,.28f));
                    }
                }
            }
            mesh.Clear();mesh.SetVertices(vertices);mesh.SetUVs(0,uvs);mesh.SetColors(colors);mesh.SetTriangles(indices,0);mesh.RecalculateBounds();
        }
        // A windy board (round 2, item 20). Nothing at all while calm. With wind, by strength s (eased, EmberdeepWind):
        // - high streaks: 3 + 9 s of BoardStreaks, 1.2-2.6 long; three in front of the seat, the rest just over the crowns;
        // - low streaks: 1 + 7 s of LowStreaks skimming the tiles between the trunks (LowHeight over the ground);
        // - leaves: Leaves x s small tumbling leaves crossing the board downwind.
        // Fractional counts fade the last one in, so a strength change never pops a streak. Opacity and thickness rise
        // with s; a shift warning (Gusting) speeds and brightens them all.
        void BoardWind(FireRun run,Vector3 eye,Vector3 right,Vector3 up,Vector3 along,Vector3 side,float gust,bool compact)
        {
            float s=windStrength;LastStreaks=LastLowStreaks=LastLeaves=0;
            if(s<=.01f)return;
            float opacity=(.45f+WindOpacity*s)*(1+(GustOpacity-1)*gust),thick=1+.6f*s,length=Mathf.Lerp(1.2f,2.6f,s);
            var tone=Color.Lerp(new Color(.70f,.86f,.83f),new Color(.95f,.99f,.98f),s);
            float centreZ=compact?EmberdeepBoardLayout.WindCenterZ:6.5f,travel=compact?EmberdeepBoardLayout.WindTravel:5.8f;
            float span=3*(compact?EmberdeepBoardLayout.WindLaneStep:1.5f);
            float high=Mathf.Lerp(3,BoardStreaks,s);
            for(int i=0;i<BoardStreaks;i++)
            {
                float shown=Mathf.Clamp01(high-i);if(shown<=0)break;LastStreaks++;
                float age=Mathf.Repeat(windPhase+i*.29f+Hash(i+200)*.5f,1),fade=Mathf.Sin(age*Mathf.PI)*shown;
                // The last three (a strong wind only) blow in front of the seat; the rest just over the crowns.
                int k=i-(BoardStreaks-3);bool near=k>=0;
                float height=near?Mathf.Max(2,eye.y-3.2f+k*.45f):2.6f+(i%3)*.4f;
                var lane=near?new Vector3(eye.x,height,eye.z+2.2f+k*1.35f):new Vector3(0,height,centreZ)+side*((Hash(i+300)*2-1)*span);
                Ribbon(lane+along*Mathf.Lerp(-travel,travel,age),up,along,side,i,length,.027f*thick,.08f,10,tone,fade*(near?.11f:.19f)*opacity);
            }
            float low=Mathf.Lerp(1,LowStreaks,s);
            for(int i=0;i<LowStreaks;i++)
            {
                float shown=Mathf.Clamp01(low-i);if(shown<=0)break;LastLowStreaks++;
                // Low over the board: they run faster than the high ones (closer to the eye, same wind).
                float age=Mathf.Repeat(windPhase*1.35f+i*.37f+Hash(i+400)*.5f,1),fade=Mathf.Sin(age*Mathf.PI)*shown;
                var center=new Vector3(0,0,centreZ)+side*((Hash(i+500)*2-1)*span*.85f)+along*Mathf.Lerp(-travel*.8f,travel*.8f,age);
                center.y=run.GroundAt(center.x,center.z)+EmberdeepHexTileView.Top+LowHeight+Hash(i+600)*.22f;
                Ribbon(center,up,along,side,i+20,length*.7f,.020f*thick,.03f,8,tone,fade*.17f*opacity);
            }
            int leaves=Mathf.CeilToInt(Leaves*s);
            for(int i=0;i<leaves;i++)
            {
                float shown=Mathf.Clamp01(Leaves*s-i);LastLeaves++;
                float age=Mathf.Repeat(windPhase*1.6f+Hash(i+700),1),fade=Mathf.Min(1,Mathf.Sin(age*Mathf.PI)*3)*shown;
                var at=new Vector3(0,0,centreZ)+side*((Hash(i+800)*2-1)*span)+along*Mathf.Lerp(-travel,travel,age);
                // Tumbling: a bob over the ground and a spin about the wind.
                float spin=Clock*(5+Hash(i+900)*4)+i;
                at.y=run.GroundAt(at.x,at.z)+.35f+.45f*Mathf.Abs(Mathf.Sin(Clock*1.7f+i*1.3f))+Hash(i+950)*.4f;
                var a=(along*Mathf.Cos(spin)+Vector3.up*Mathf.Sin(spin))*.055f;var b=side*.024f+right*.006f;
                var color=i%3==0?new Color(.50f,.66f,.30f):new Color(.80f,.60f,.24f);color.a=.9f*fade;
                Patch(at,a,b,0,color,i);
            }
        }
        // A soft ribbon along the wind: segments quads facing the view (up), its middle widest.
        void Ribbon(Vector3 center,Vector3 up,Vector3 along,Vector3 side,int seed,float length,float width,float wave,int segments,Color tone,float alpha)
        {
            var color=new Color(tone.r,tone.g,tone.b,Mathf.Min(1,alpha));
            Vector3 Point(float t)=>center+along*((t-.5f)*length)+Vector3.up*(Mathf.Sin(t*5+Clock*.6f+seed)*wave)+side*(Mathf.Sin(t*3+seed)*.10f);
            for(int j=0;j<segments;j++)
            {
                float a=j/(float)segments,b=(j+1)/(float)segments;
                float wa=Mathf.Sin(a*Mathf.PI)*width,wb=Mathf.Sin(b*Mathf.PI)*width;
                Quad(Point(a)-up*wa,Point(a)+up*wa,Point(b)+up*wb,Point(b)-up*wb,3,color);
            }
        }
        // The level select and the shop cover the board: the wind drops (EmberdeepWind).
        bool Calm=>game && (game.LevelSelectOpen || game.ShopOpen);
        void OnDestroy(){foreach(var r in bakedFoam)if(r)r.enabled=true;if(mesh)Destroy(mesh);if(material)Destroy(material);}
    }
}
