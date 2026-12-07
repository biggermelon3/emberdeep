using UnityEngine;
using UnityEngine.Rendering;

namespace FireRescue
{
    // Presentation only for the gesture spells: the spinning water orb, the
    // charge bead on the pointing finger and the landing previews (the bolt and orb circle, the Rain Fan's footprint
    // strip). None of these objects has a collider or any authority over water or fire.
    public sealed class EmberdeepSpellVfx : MonoBehaviour
    {
        Material orbMaterial,beadMaterial,stripMaterial;
        Transform orb,bead;
        readonly Transform[] droplets=new Transform[3];
        LineRenderer circle,beam,strip;
        public const int CapPoints=14;
        float clock;
        public bool OrbVisible=>orb && orb.gameObject.activeSelf;
        public bool BeadVisible=>bead && bead.gameObject.activeSelf;
        public bool CircleVisible=>circle && circle.enabled;
        public bool BeamVisible=>beam && beam.enabled;
        public bool StripVisible=>strip && strip.enabled;
        // The strip's last centres and radius (tests, captures).
        public int StripCount {get;private set;}
        public float StripRadius {get;private set;}
        public float OrbRadius {get;private set;}
        public void Initialize(Material line)
        {
            var shader=Resources.Load<Shader>("EmberdeepWaterOrb");
            orbMaterial=shader?new Material(shader){name="Spinning water orb"}:new Material(line);
            beadMaterial=new Material(orbMaterial){name="Bolt charge bead"};
            orb=Sphere("Water orb",orbMaterial);bead=Sphere("Bolt charge bead",beadMaterial);
            for(int i=0;i<droplets.Length;i++)droplets[i]=Sphere("Orb droplet "+i,orbMaterial);
            circle=Line("Spell landing circle",line,48,true,.004f);
            beam=Line("Bolt aim line",line,2,false,.0025f);
            // The fan footprint reads its colour from the material (EmberdeepMenuUnlit, URP Unlit): the shared line material
            // ignores line colours, and a dark outline was lost on the meadow (first capture 2026-12-03).
            var unlit=Resources.Load<Material>("EmberdeepMenuUnlit");
            stripMaterial=new Material(unlit?unlit:line){name="Rain fan footprint"};
            strip=Line("Rain fan footprint",stripMaterial,2,true,.0055f);
            Hide();
        }
        Transform Sphere(string name,Material material)
        {
            var go=GameObject.CreatePrimitive(PrimitiveType.Sphere);go.name=name;go.transform.SetParent(transform,false);
            var c=go.GetComponent<Collider>();c.enabled=false;Destroy(c);
            var r=go.GetComponent<Renderer>();r.sharedMaterial=material;r.shadowCastingMode=ShadowCastingMode.Off;r.receiveShadows=false;
            return go.transform;
        }
        LineRenderer Line(string name,Material material,int points,bool loop,float width)
        {
            var line=new GameObject(name).AddComponent<LineRenderer>();line.transform.SetParent(transform,false);
            line.sharedMaterial=material;line.useWorldSpace=true;line.positionCount=points;line.loop=loop;
            line.startWidth=line.endWidth=width;line.numCornerVertices=2;
            line.shadowCastingMode=ShadowCastingMode.Off;line.receiveShadows=false;line.enabled=false;return line;
        }
        public void ShowOrb(bool visible,Vector3 center,float radius,float charge01,float dt)
        {
            if(!orb)return;
            visible=visible && float.IsFinite(center.sqrMagnitude) && float.IsFinite(radius) && radius>0;
            orb.gameObject.SetActive(visible);foreach(var d in droplets)d.gameObject.SetActive(visible);
            OrbRadius=visible?radius:0;
            if(!visible)return;
            if(float.IsFinite(dt))clock+=Mathf.Clamp(dt,0,.1f);
            orb.position=center;orb.localScale=Vector3.one*radius*2;orb.localRotation=Quaternion.Euler(0,clock*140,0);
            orbMaterial.SetFloat("_Charge",Mathf.Clamp01(charge01));
            // Three droplets circle the orb on tilted rings so it never looks static.
            for(int i=0;i<droplets.Length;i++)
            {
                var axis=Quaternion.Euler(i*55,i*120,0)*Vector3.up;
                var arm=Vector3.Cross(axis,Vector3.forward);if(arm.sqrMagnitude<.01f)arm=Vector3.Cross(axis,Vector3.right);
                droplets[i].position=center+Quaternion.AngleAxis(clock*(200+i*45)+i*120,axis)*arm.normalized*radius*1.35f;
                droplets[i].localScale=Vector3.one*radius*(.26f+.08f*Mathf.Sin(clock*5+i));
            }
        }
        public void ShowBead(bool visible,Vector3 tip,float charge01)
        {
            if(!bead)return;
            visible=visible && float.IsFinite(tip.sqrMagnitude);
            bead.gameObject.SetActive(visible);if(!visible)return;
            charge01=Mathf.Clamp01(charge01);
            bead.position=tip;bead.localScale=Vector3.one*Mathf.Lerp(.012f,.034f,charge01);
            beadMaterial.SetFloat("_Charge",charge01);
        }
        public void ShowCircle(bool visible,Vector3 center,Vector3 normal,float radius,Color color)
        {
            if(!circle)return;
            visible=visible && float.IsFinite(center.sqrMagnitude) && float.IsFinite(radius) && radius>0;
            circle.enabled=visible;if(!visible)return;
            normal=normal.sqrMagnitude>.01f?normal.normalized:Vector3.up;
            var right=Vector3.Cross(normal,Vector3.forward);if(right.sqrMagnitude<.01f)right=Vector3.Cross(normal,Vector3.right);
            right.Normalize();var forward=Vector3.Cross(right,normal);
            for(int i=0;i<circle.positionCount;i++)
            {
                float a=i*Mathf.PI*2/circle.positionCount;
                circle.SetPosition(i,center+normal*.003f+(right*Mathf.Cos(a)+forward*Mathf.Sin(a))*radius);
            }
            circle.startColor=circle.endColor=color;
        }
        // Rain Fan footprint: the outline round a row of splash centres (the lanes' landing points, left to right), each
        // radius wide: a stadium bent along the row. One centre draws a circle.
        public void ShowStrip(bool visible,Vector3[] centers,int count,Vector3 normal,float radius,Color color)
        {
            if(!strip)return;
            visible=visible && centers!=null && count>0 && count<=centers.Length && float.IsFinite(radius) && radius>0;
            if(visible)for(int i=0;i<count;i++)visible&=float.IsFinite(centers[i].sqrMagnitude);
            strip.enabled=visible;StripCount=visible?count:0;StripRadius=visible?radius:0;
            if(!visible)return;
            normal=normal.sqrMagnitude>.01f?normal.normalized:Vector3.up;
            int total=2*(CapPoints+1)+2*Mathf.Max(0,count-2);
            if(strip.positionCount!=total)strip.positionCount=total;
            int k=0;var lift=normal*.003f;
            Vector3 Tangent(int i)
            {
                var a=centers[Mathf.Max(0,i-1)];var b=centers[Mathf.Min(count-1,i+1)];
                var t=Vector3.ProjectOnPlane(b-a,normal);
                if(t.sqrMagnitude<1e-10f){t=Vector3.ProjectOnPlane(Vector3.right,normal);if(t.sqrMagnitude<1e-6f)t=Vector3.ProjectOnPlane(Vector3.forward,normal);}
                return t.normalized;
            }
            Vector3 Side(int i)=>Vector3.Cross(normal,Tangent(i)).normalized;
            // Far end cap (+side round the last centre to -side), the -side back, the near end cap, the +side forward.
            var tEnd=Tangent(count-1);var sEnd=Side(count-1);
            for(int j=0;j<=CapPoints;j++){float a=Mathf.PI*j/CapPoints;strip.SetPosition(k++,centers[count-1]+lift+(sEnd*Mathf.Cos(a)+tEnd*Mathf.Sin(a))*radius);}
            for(int i=count-2;i>=1;i--)strip.SetPosition(k++,centers[i]+lift-Side(i)*radius);
            var tStart=Tangent(0);var sStart=Side(0);
            for(int j=0;j<=CapPoints;j++){float a=Mathf.PI*j/CapPoints;strip.SetPosition(k++,centers[0]+lift-(sStart*Mathf.Cos(a)+tStart*Mathf.Sin(a))*radius);}
            for(int i=1;i<=count-2;i++)strip.SetPosition(k++,centers[i]+lift+Side(i)*radius);
            strip.startColor=strip.endColor=color;
            if(stripMaterial && StripColor!=color){StripColor=color;stripMaterial.SetColor("_BaseColor",color);}
        }
        public Color StripColor {get;private set;}
        public void ShowBeam(bool visible,Vector3 from,Vector3 to,Color color)
        {
            if(!beam)return;
            visible=visible && float.IsFinite(from.sqrMagnitude) && float.IsFinite(to.sqrMagnitude);
            beam.enabled=visible;if(!visible)return;
            beam.SetPosition(0,from);beam.SetPosition(1,to);beam.startColor=color;beam.endColor=new Color(color.r,color.g,color.b,.25f);
        }
        public void Hide()
        {
            if(orb)orb.gameObject.SetActive(false);if(bead)bead.gameObject.SetActive(false);
            foreach(var d in droplets)if(d)d.gameObject.SetActive(false);
            if(circle)circle.enabled=false;if(beam)beam.enabled=false;if(strip)strip.enabled=false;OrbRadius=0;StripCount=0;StripRadius=0;
        }
        void OnDestroy(){if(orbMaterial)Destroy(orbMaterial);if(beadMaterial)Destroy(beadMaterial);if(stripMaterial)Destroy(stripMaterial);}
    }
}
