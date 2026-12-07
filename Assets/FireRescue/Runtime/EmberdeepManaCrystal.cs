using UnityEngine;
using UnityEngine.Rendering;

namespace FireRescue
{
    // A cut gem in a brass leaf setting; fill travels wrist-to-knuckles in the hand's own frame.
    // LoopSpec §3.1: glass with a visible water level that drains while spraying, rises with
    // each pump splash, and turns dull when empty.
    [DefaultExecutionOrder(11000)]
    public sealed class EmberdeepManaCrystal : MonoBehaviour
    {
        Material material;Mesh mesh;Transform kitRoot;
        EmberdeepHandVisuals handVisuals;
        bool followLeft=true;
        public bool FollowsLeft=>followLeft;
        public void FollowLeftHand(EmberdeepHandVisuals source)=>FollowHand(source,true);
        public void FollowHand(EmberdeepHandVisuals source,bool left){handVisuals=source;followLeft=left;}
        void LateUpdate(){if(handVisuals)SeatOn(handVisuals.DisplayHand(followLeft),followLeft);}
        // Puts the gem on a drawn hand, at the hand's drawn size (left where it is without one).
        public bool SeatOn(EmberdeepHandPresentation hand,bool left)
        {
            if(!TrySeat(hand,left,Offset,out var seat,out float size))return false;
            transform.SetPositionAndRotation(seat.position,seat.rotation);
            if(kitRoot && HandSize!=size){HandSize=size;kitRoot.localScale=Vector3.one*size;}
            return true;
        }
        // The drawn hand's size against the hand mesh's own (EmberdeepHandPresentation.TryGetGloveBack); the art kit follows it.
        public float HandSize {get;private set;}=1;
        // Where the gem sits on the hand it follows this frame (its halo draws there before the gem's own LateUpdate).
        public bool TrySeat(out Pose seat)=>TrySeat(handVisuals?handVisuals.DisplayHand(followLeft):null,followLeft,Offset,out seat,out _);
        // Palm frame to gem pivot, out of the back of the hand, at the hand mesh's own size.
        public const float SeatLift=.016f;
        // The main gem (no Offset) sits on the glove's back (2026-12-06, owner's image: the cream plate sank into the glove
        // in some poses). On the tracked palm frame the plate's knuckle end sank up to 9.6 mm when the tracked metacarpals
        // cupped (the frame tipped with the knuckles; the glove's back, skinned to the wrist alone, does not), the fixed
        // offsets sank it into bigger hands (2.4 mm at x1.1; up to 5.3 mm through PICO's palm fit at x1.1), and even at rest
        // it clipped 1.2 mm (left) and 2.8 mm (right). Riding the
        // drawn wrist at the drawn size it no longer moves against the leather; GloveClearance and GloveTilt (knuckle end up)
        // keep the kit at least .2 mm clear over both hands, twelve poses, three hand scales and PICO's palm fit, while the
        // plate still presses into the glove at rest (EmberdeepGemSeatPlayTests). A cuff-strap crystal (Offset) keeps the
        // tracked palm frame, as the cuff does.
        public const float GloveClearance=.0021f,GloveTilt=3.4f;
        public static bool TrySeat(EmberdeepHandPresentation hand,bool left,Vector3 offset,out Pose seat,out float size)
        {
            seat=default;size=1;
            if(hand==null)return false;
            if(!hand.TryGetGloveBack(left,out var back,out size))size=1;
            else if(offset==Vector3.zero)
            {
                seat=new Pose(back.position+back.rotation*(Vector3.down*((SeatLift+GloveClearance)*size)),back.rotation*Quaternion.AngleAxis(GloveTilt,Vector3.right));
                return true;
            }
            if(!EmberdeepHandVisuals.DisplayPalm(hand,left,out var palm))return false;
            seat=new Pose(palm.position+palm.rotation*((offset+Vector3.down*SeatLift)*size),palm.rotation);return true;
        }
        // Palm-frame offset: the small spell crystals sit beside the main one.
        public Vector3 Offset;
        // The gem lies along the hand's own length axis, from the wrist to the middle of the knuckle row (owner's playtest
        // 2026-12-05). The middle knuckle alone sits on the index side of that row, so a gem aimed at it stood ~5 deg
        // straighter than the hand. The four knuckles (MCP joints) ride on the palm, so curling fingers do not swing it.
        // Only that sideways lean is taken: the rise off the back of the hand stays the middle knuckle's, because the
        // row's centre sits deeper toward the palm and would sink the knuckle end of the leather patch into the glove.
        public static Vector3 HandAxis(Vector3 wrist,Vector3 index,Vector3 middle,Vector3 ring,Vector3 little,Vector3 palmar)
        {
            var toMiddle=middle-wrist;var toRow=(index+middle+ring+little)*.25f-wrist;
            if(palmar.sqrMagnitude<1e-12f)return toRow;palmar.Normalize();
            float rise=Vector3.Dot(toMiddle,palmar);
            var across=Vector3.ProjectOnPlane(toRow,palmar);float reach=Vector3.ProjectOnPlane(toMiddle,palmar).magnitude;
            return across.sqrMagnitude>1e-12f?across.normalized*reach+palmar*rise:toMiddle;
        }
        public void SetTint(Color color){Ensure();material.SetColor("_Tint",color);}
        public float Fill {get;private set;}
        public bool Dull {get;private set;}
        public float Flow {get;private set;}
        public float Pulse {get;private set;}
        public bool Authored {get;private set;}
        void Awake()=>Ensure();
        // Built on first use as well as on Awake: a crystal created under an inactive
        // parent (a closed shop page) is tinted and filled before it ever wakes.
        void Ensure()
        {
            if(material)return;
            material=new Material(Resources.Load<Shader>("EmberdeepManaCrystal")){name="Water hand gem"};material.SetColor("_Tint",new Color(.04f,.76f,.88f));
            // Blender kit: faceted stone, brass leaf setting and a cream leather patch.
            var art=EmberdeepArtLibrary.Load();var kit=art?art.Create("Crystal",transform,Vector3.zero):null;
            if(kit)
            {
                kit.name="Crystal in brass leaf setting";kitRoot=kit;
                foreach(var part in kit.GetComponentsInChildren<Renderer>(true))
                {
                    part.shadowCastingMode=ShadowCastingMode.Off;part.receiveShadows=false;
                    if(part.name.StartsWith("Gem"))part.sharedMaterial=material;
                }
                Authored=true;return;
            }
            Vector3[] corners={new(-.018f,0,0),new(0,0,.029f),new(.018f,0,0),new(0,0,-.029f)};
            var vertices=new Vector3[24];var triangles=new int[24];
            for(int i=0;i<4;i++)for(int side=0;side<2;side++)
            {int k=(i*2+side)*3;vertices[k]=new Vector3(0,side==0?-.012f:.006f,0);vertices[k+1]=corners[side==0?i:(i+1)%4];vertices[k+2]=corners[side==0?(i+1)%4:i];for(int j=0;j<3;j++)triangles[k+j]=k+j;}
            mesh=new Mesh{name="Faceted mana crystal"};mesh.vertices=vertices;mesh.triangles=triangles;mesh.RecalculateNormals();mesh.RecalculateBounds();
            gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;var r=gameObject.AddComponent<MeshRenderer>();r.sharedMaterial=material;r.shadowCastingMode=ShadowCastingMode.Off;r.receiveShadows=false;
            EmberdeepCraftDetails.Crystal(transform);
        }
        public void SetFill(float value){Ensure();Fill=Mathf.Clamp01(float.IsFinite(value)?value:0);material.SetFloat("_Fill",Fill);}
        // flow: -1 draining (spraying) .. +1 filling (pump splash or passive refill).
        public void SetState(float fill,float flow,bool dull,float pulse)
        {
            SetFill(fill);
            Flow=float.IsFinite(flow)?Mathf.Clamp(flow,-1,1):0;Dull=dull;Pulse=float.IsFinite(pulse)?Mathf.Clamp01(pulse):0;
            material.SetFloat("_Flow",Flow);material.SetFloat("_Dull",Dull?1:0);material.SetFloat("_Pulse",Pulse);
        }
        void OnDestroy(){if(material)Destroy(material);if(mesh)Destroy(mesh);}
    }
}
