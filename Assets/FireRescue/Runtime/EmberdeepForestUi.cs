using PhysicalAssembly;
using UnityEngine;
using UnityEngine.Rendering;

namespace FireRescue
{
    // Forest signboards (owner item 10, 2026-12-03, D7-B, the owner's textures): boards are a dark ivy canopy in a frame
    // of round bark branches with lashed joints, ivy on the top rail and the water orb socket on big boards
    // (EmberdeepForestFrameMesh: one mesh, two draws); buttons are the owner's wooden plaque, 3-sliced in the shader.
    // Every board and button in the game goes through Apply / Pair. Preserves the existing BoxCollider hit targets.
    [DefaultExecutionOrder(11010)]
    public sealed class EmberdeepForestUi : MonoBehaviour
    {
        // Plaque tone for ordinary buttons: night (darkened wood, the labels' light ink as before) by default; natural
        // (the owner's light wood as painted) needs dark ink on every label, so it is a look call for the owner. Chosen
        // tiles are always the natural wood, lit, with dark ink (Pair).
        public static bool NaturalPlaque;
        Mesh mesh,frameMesh;Material material,socketMaterial;Renderer surface;WorkshopButton button;bool isButton,orbGem;
        Transform frame;Vector4 shownState=new(-1,0,0,0);Color shownGlow;
        public bool Guided;
        // A paired choice (FLAT / TILTED, LEFT / RIGHT; headset test 3, 2026-11-22: colour, not an underline): the current
        // one is the lit natural plaque with a warm rim and dark ink, the other is darkened. None: an ordinary button.
        public enum Choice{None,Chosen,Other}
        public Choice Pick {get;private set;}
        TextMesh label;Color labelColor;
        public static readonly Color ChosenFace=new(.93f,.69f,.27f),ChosenHover=new(1,.79f,.38f),ChosenEdge=new(1,.93f,.74f);
        public static readonly Color OtherFace=new(.075f,.16f,.12f),ChosenInk=new(.12f,.075f,.02f),OtherInk=new(.64f,.70f,.66f);
        static readonly Color ChosenGlow=new(1,.72f,.32f),GuideGlow=new(1,.66f,.28f),HoverGlow=new(.95f,.85f,.6f);
        static readonly Color BoardTint=new(.075f,.17f,.13f),EdgeTint=new(.70f,.54f,.24f);
        // Sets the tile's state and colours its label (the label's own colour comes back with None).
        public void SetChoice(Choice pick,TextMesh text=null)
        {
            if(text && text!=label){if(label)label.color=labelColor;label=text;labelColor=text.color;}
            Pick=pick;
            // TextMesh vertex colours are not converted to linear (material colours are): without .linear the dark ink
            // rendered at .38 grey-brown on the gold (measured), not .12.
            if(label)label.color=pick==Choice.Chosen?InkColor(ChosenInk):pick==Choice.Other?InkColor(OtherInk):labelColor;
        }
        internal static Color InkColor(Color srgb)=>QualitySettings.activeColorSpace==ColorSpace.Linear?srgb.linear:srgb;
        // One call for a pair: a's tile is the current choice when aChosen.
        public static void Pair(WorkshopButton a,TextMesh aLabel,WorkshopButton b,TextMesh bLabel,bool aChosen)
        {
            var x=a?a.GetComponent<EmberdeepForestUi>():null;var y=b?b.GetComponent<EmberdeepForestUi>():null;
            if(x)x.SetChoice(aChosen?Choice.Chosen:Choice.Other,aLabel);
            if(y)y.SetChoice(aChosen?Choice.Other:Choice.Chosen,bLabel);
        }
        public Transform Frame=>frame;
        public bool IsButton=>isButton;

        // ---- Shared materials (Resources/EmberdeepForestSkin): textures live there, each board gets its own copy of the
        // sign material (callers set its colours and render queue), the frame and the ivy share one material each.
        static Material signTemplate,frameShared,cutoutShared;static bool loaded;
        static void Load()
        {
            if(loaded && signTemplate)return;loaded=true;
            signTemplate=Resources.Load<Material>("EmberdeepForestSkin/Sign");
            frameShared=Resources.Load<Material>("EmberdeepForestSkin/Frame");
            cutoutShared=Resources.Load<Material>("EmberdeepForestSkin/Cutout");
        }
        static readonly int BaseColorId=Shader.PropertyToID("_BaseColor"),BaseRefId=Shader.PropertyToID("_BaseRef"),EdgeColorId=Shader.PropertyToID("_EdgeColor"),
            SizeId=Shader.PropertyToID("_Size"),RadiusId=Shader.PropertyToID("_Radius"),ButtonId=Shader.PropertyToID("_Button"),FramedId=Shader.PropertyToID("_Framed"),
            SliceId=Shader.PropertyToID("_Slice"),StateId=Shader.PropertyToID("_State"),GlowColorId=Shader.PropertyToID("_GlowColor"),
            OrbRecessId=Shader.PropertyToID("_OrbRecess");

        // EDV2_UiPlaque.png (process_textures.py): the plaque's length / height, where the ivy cap ends and the rim cap
        // starts (u). The shader keeps the same two numbers.
        const float PlaqueAspect=4.4913f,PlaqueLeft=.1907f,PlaqueRight=.8877f;
        // The ivy cap only where it stays clear of the label: plaques at least this long for their height.
        public const float IvyPlaqueAspect=5;
        // Left cap, right cap (metres), middle repeats, mode (+1 portrait, +2 rim caps only). With the ivy: mirrored repeats
        // of the whole middle (odd, so the last runs into the rim cap). Rim caps only (short plates, slider tracks, upright
        // tiles): the rim cap mirrored at the ivy end, and passes over the wood beside it at the texture's own density (even).
        // Tall plates stand the plaque up; caps squeeze when a plate is too short for them.
        public static Vector4 PlaqueSlice(float width,float height,bool ivy)
        {
            bool portrait=height>width*1.15f;float length=portrait?height:width,thick=portrait?width:height;
            ivy&=!portrait && length>=thick*IvyPlaqueAspect;
            float capR=(1-PlaqueRight)*PlaqueAspect*thick,capL=ivy?PlaqueLeft*PlaqueAspect*thick:capR,room=length*.8f;
            if(capL+capR>room){float f=room/(capL+capR);capL*=f;capR*=f;}
            float middle=length-capL-capR,native=(PlaqueRight-PlaqueLeft)*PlaqueAspect*thick;
            int repeats=ivy?Mathf.Max(1,2*Mathf.RoundToInt((middle/native-1)*.5f)+1):Mathf.Max(2,2*Mathf.CeilToInt(middle/native*.5f));
            return new Vector4(capL,capR,repeats,(portrait?1:0)+(ivy?0:2));
        }

        // orbGem (the camp menu board only, owner's playtest 2026-12-05): the orb socket's painted water is hidden (a dark
        // recess, Emberdeep/Forest Cutout _OrbRecess) for a real gem set in it (EmberdeepCamp.MenuGem); the anchor stays.
        public static void Apply(GameObject go,bool isButton=false,bool orbGem=false)
        {var skin=go.AddComponent<EmberdeepForestUi>();skin.orbGem=orbGem && !isButton;skin.Build(isButton);}
        public bool OrbGem=>orbGem;
        float frameWidth,frameHeight;
        // The socket's painted water disc from the "Forest orb" anchor (frame space, metres) and its radius.
        public Vector3 OrbDiscOffset(out float radius)=>EmberdeepForestFrameMesh.OrbDiscOffset(frameWidth,frameHeight,out radius);
        void Build(bool asButton)
        {
            isButton=asButton;surface=GetComponent<Renderer>();Load();
            material=signTemplate?new Material(signTemplate):new Material(Resources.Load<Shader>("EmberdeepForestUi"));
            material.name=asButton?"Forest plaque":"Forest board";surface.sharedMaterial=material;
            var baseColor=asButton?new Color(.13f,.29f,.22f):BoardTint;
            material.SetColor(BaseColorId,baseColor);material.SetColor(BaseRefId,baseColor);
            material.SetColor(EdgeColorId,asButton?new Color(.78f,.60f,.26f):EdgeTint);
            var scale=transform.localScale;var world=transform.lossyScale;
            float sx=Mathf.Abs(world.x),sy=Mathf.Abs(world.y),sz=Mathf.Abs(world.z);
            bool framed=!asButton && name!="Preview recess" && Mathf.Min(sx,sy)>=.12f;
            // Buttons are pills (the plaque's round ends); framed boards keep nearly square corners under the branches.
            float radius=Mathf.Min(scale.x,scale.y)*(asButton?.46f:framed?.035f:.12f);
            float metres=Mathf.Abs(scale.x)>1e-6f?Mathf.Abs(world.x/scale.x):1;
            material.SetVector(SizeId,new Vector4(sx,sy,sz,0));
            material.SetFloat(RadiusId,radius*metres);material.SetFloat(ButtonId,asButton?1:0);material.SetFloat(FramedId,framed?1:0);
            if(asButton){material.SetVector(SliceId,PlaqueSlice(sx,sy,!name.EndsWith(" track")));ApplyState();}
            mesh=RoundedSlab(scale,radius);GetComponent<MeshFilter>().sharedMesh=mesh;
            if(framed)BuildFrame(sx,sy,sz);
        }
        // The board's own mesh: a rounded slab in its unit cube (front at z -.5).
        static Mesh RoundedSlab(Vector3 scale,float radius)
        {
            const int PerCorner=7;var v=new Vector3[2+8*PerCorner];var indices=new int[4*PerCorner*12];
            v[0]=new Vector3(0,0,-.5f);v[1]=new Vector3(0,0,.5f);int count=0;
            for(int c=0;c<4;c++)for(int i=0;i<PerCorner;i++)
            {
                float a=(c*90+i*90/6f)*Mathf.Deg2Rad;float x=(c==0 || c==3?1:-1)*(.5f-radius/scale.x);float y=(c<2?1:-1)*(.5f-radius/scale.y);
                var p=new Vector3(x+Mathf.Cos(a)*radius/scale.x,y+Mathf.Sin(a)*radius/scale.y,-.5f);
                v[2+count*2]=p;v[3+count*2]=new Vector3(p.x,p.y,.5f);count++;
            }
            int n=0,ring=4*PerCorner;
            for(int i=0;i<ring;i++)
            {
                int a=2+i*2,b=2+(i+1)%ring*2;
                foreach(var k in new[]{0,b,a,1,a+1,b+1,a,b,b+1,a,b+1,a+1})indices[n++]=k;
            }
            var mesh=new Mesh{name="Rounded forest sign"};mesh.vertices=v;mesh.triangles=indices;mesh.RecalculateNormals();mesh.RecalculateBounds();
            return mesh;
        }
        // The frame root cancels the board's stretch, so the frame mesh is built in metres.
        void BuildFrame(float sx,float sy,float sz)
        {
            if(sx<1e-5f || sy<1e-5f || sz<1e-5f || !frameShared || !cutoutShared)return;
            frame=new GameObject("Carved forest frame").transform;frame.SetParent(transform,false);frameWidth=sx;frameHeight=sy;
            frame.localScale=new Vector3(1/sx,1/sy,1/sz);frame.gameObject.layer=gameObject.layer;
            frameMesh=EmberdeepForestFrameMesh.Build(sx,sy,sz,Seed(sx,sy),out var orb,out bool hasOrb);
            frame.gameObject.AddComponent<MeshFilter>().sharedMesh=frameMesh;
            var r=frame.gameObject.AddComponent<MeshRenderer>();
            if(orbGem && hasOrb){socketMaterial=new Material(cutoutShared){name="Forest cutout, gem socket"};socketMaterial.SetFloat(OrbRecessId,1);}
            r.sharedMaterials=new[]{frameShared,socketMaterial?socketMaterial:cutoutShared};
            r.shadowCastingMode=ShadowCastingMode.Off;r.receiveShadows=false;r.lightProbeUsage=LightProbeUsage.Off;r.reflectionProbeUsage=ReflectionProbeUsage.Off;
            // Where the orb's water sits, for whoever wants to light it (the night finale's glow).
            if(hasOrb){var o=new GameObject("Forest orb").transform;o.SetParent(frame,false);o.localPosition=orb;}
        }
        // Same board, same ivy: the seed comes from the board's and its parent's names and its size.
        int Seed(float sx,float sy)
        {
            unchecked
            {
                int h=17;foreach(char ch in name)h=h*31+ch;
                if(transform.parent)foreach(char ch in transform.parent.name)h=h*31+ch;
                return h*31+Mathf.RoundToInt(sx*1000)*7+Mathf.RoundToInt(sy*1000);
            }
        }
        void LateUpdate()
        {
            if(!surface || !isButton)return;
            // WorkshopButton tints through a property block; the skin draws its own states from the material (which also
            // keeps the plaques SRP-batched).
            if(surface.HasPropertyBlock())surface.SetPropertyBlock(null);
            ApplyState();
        }
        void ApplyState()
        {
            if(!button)button=GetComponent<WorkshopButton>();
            bool live=!button || button.Interactable,hovered=button && button.IsHovered;
            float tone=NaturalPlaque?1:0,lift=0,dim=0,glow=0;Color glowColor=HoverGlow;
            if(!live)dim=.7f;
            else if(hovered){lift=.32f;tone=Mathf.Max(tone,.35f);glow=.12f;}
            if(Guided && live){float pulse=.5f+.5f*Mathf.Sin(Time.unscaledTime*3);glow=Mathf.Max(glow,.18f+.3f*pulse);lift=Mathf.Max(lift,.1f*pulse);glowColor=GuideGlow;}
            if(Pick==Choice.Chosen){tone=1;lift=hovered?.18f:.06f;dim=0;glow=.55f;glowColor=ChosenGlow;}
            else if(Pick==Choice.Other && !hovered && live){tone=0;dim=.35f;}
            var state=new Vector4(tone,lift,dim,glow);
            if(state==shownState && glowColor==shownGlow)return;
            shownState=state;shownGlow=glowColor;
            material.SetVector(StateId,state);material.SetColor(GlowColorId,glowColor);
        }
        void OnDestroy(){if(mesh)Destroy(mesh);if(frameMesh)Destroy(frameMesh);if(material)Destroy(material);if(socketMaterial)Destroy(socketMaterial);}
    }
}
