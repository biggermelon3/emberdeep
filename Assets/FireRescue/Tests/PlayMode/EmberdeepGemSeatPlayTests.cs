#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using NUnit.Framework;
using Oculus.Interaction;
using Oculus.Interaction.DistanceReticles;
using Oculus.Interaction.Input;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using Object=UnityEngine.Object;

namespace FireRescue.Tests
{
    // 2026-12-06 owner's image: the cream leather patch under the hand gem sank into the green glove in some poses.
    // The real production hands (MetaHackathonPlayer's SDK HandVisuals, both sides) are posed through a fist, cupped and
    // extended metacarpals, splay, thumb across, knuckles shifted as PICO's palm fit leaves them, at three hand scales and
    // through the PICO palm fit; the hand gem (EmberdeepManaCrystal.SeatOn, the art kit's crystal at GemScale) is seated
    // on the drawn copy and both meshes are cut by rays along the gem's own up axis. Visible clip: the glove's outer
    // surface above the kit's (stone, brass, cream plate) - it must never be. Seated: at rest the plate's underside still
    // meets the glove. Numbers: Logs/EmberdeepGemSeat/seat.txt; captures beside it.
    public sealed class EmberdeepGemSeatPlayTests
    {
        const string Folder="Logs/EmberdeepGemSeat";
        static readonly string[] Poses={"rest","half fist","fist","fist, cupped metacarpals","metacarpals extended","fist, metacarpals extended",
            "splay","thumb across","fingers bent back","knuckles 2.5 mm up","knuckles 3 mm sideways","fist, little finger cupped"};
        static readonly string[] Captured={"rest","fist, cupped metacarpals","fist, metacarpals extended"};

        // The art kit's meshes are not readable in Play mode: their triangles are read before it (edit mode) into a file.
        const string KitFile=Folder+"/kit-meshes.txt";
        public sealed class KitMeshes:IPrebuildSetup
        {
            public void Setup()
            {
                Directory.CreateDirectory(Folder);var art=EmberdeepArtLibrary.Load();if(!art)return;
                var text=new StringBuilder();
                // The crystal, and the glove cuff whose sleeve meets the plate's wrist end.
                foreach(var id in new[]{"Crystal","GloveCuff"})
                {
                    var kit=art.Create(id,null,Vector3.zero);if(!kit)continue;
                    try
                    {
                        foreach(var filter in kit.GetComponentsInChildren<MeshFilter>(true))
                        {
                            var mesh=filter.sharedMesh;if(!mesh)continue;
                            text.Append(mesh.name).Append('\n');
                            text.Append(string.Join(" ",mesh.vertices.Select(v=>v.x.ToString("R",CultureInfo.InvariantCulture)+","+v.y.ToString("R",CultureInfo.InvariantCulture)+","+v.z.ToString("R",CultureInfo.InvariantCulture)))).Append('\n');
                            text.Append(string.Join(" ",mesh.triangles)).Append('\n');
                        }
                    }
                    finally{Object.DestroyImmediate(kit.gameObject);}
                }
                File.WriteAllText(KitFile,text.ToString());
            }
        }
        static Dictionary<string,(Vector3[] vertices,int[] triangles)> kitMeshes;
        static (Vector3[] vertices,int[] triangles) KitMesh(Mesh mesh)
        {
            if(kitMeshes==null)
            {
                kitMeshes=new();var lines=File.ReadAllLines(KitFile);
                for(int i=0;i+2<lines.Length;i+=3)
                    kitMeshes[lines[i]]=(lines[i+1].Split(' ').Select(p=>{var c=p.Split(',');return new Vector3(float.Parse(c[0],CultureInfo.InvariantCulture),float.Parse(c[1],CultureInfo.InvariantCulture),float.Parse(c[2],CultureInfo.InvariantCulture));}).ToArray(),
                        lines[i+2].Split(' ').Select(int.Parse).ToArray());
            }
            Assert.IsTrue(kitMeshes.TryGetValue(mesh.name,out var data),"kit mesh "+mesh.name+" read before Play");
            Assert.AreEqual(mesh.vertexCount,data.vertices.Length,mesh.name);
            return data;
        }

        [UnityTest,PrebuildSetup(typeof(KitMeshes))] public IEnumerator PatchNeverSinksIntoTheGloveAndStaysSeatedAtRest()
        {
            Directory.CreateDirectory(Folder);kitMeshes=null;
            var log=new StringBuilder();var failures=new List<string>();
            using(var fixture=new Fixture())
            {
                yield return null;
                var gem=new GameObject("Hand gem under test").AddComponent<EmberdeepManaCrystal>();gem.transform.localScale=Vector3.one*EmberdeepWaterTuning.GemScale;
                gem.SetState(.7f,0,false,0);
                Assert.IsTrue(gem.Authored,"The art kit's crystal (stone, brass setting, cream plate)");
                // The glove cuff over the open wrist, as EmberdeepHandVisuals wears it (sleeve in the glove's suede).
                var cuff=EmberdeepArtLibrary.Load().Create("GloveCuff",null,Vector3.zero);
                foreach(var r in cuff.GetComponentsInChildren<Renderer>(true))
                    if(r.name.StartsWith("Sleeve")){var mats=r.sharedMaterials;for(int i=0;i<mats.Length;i++)mats[i]=fixture.Material;r.sharedMaterials=mats;}
                try
                {
                    float worst=float.MinValue;string worstCase="";
                    // Quest: the SDK hand scale (root) at the mesh's size, a big and a small hand. PICO: a bigger tracked
                    // skeleton fitted by the palm fit (EmberdeepHandPresentation.FitsPalm).
                    var setups=new (string name,float scale,float tracked,bool fit)[]{("Quest x1.00",1,1,false),("Quest x1.12",1.12f,1,false),("Quest x0.88",.88f,1,false),("PICO fit x1.10",1,1.1f,true)};
                    foreach(var setup in setups)for(int h=0;h<2;h++)
                    {
                        bool left=h==0;var visual=fixture.Visuals[h];var hand=fixture.Hands[h];
                        var display=setup.fit?new EmberdeepHandPresentation(visual,fixture.Material,true):fixture.Displays[h];
                        try
                        {
                            foreach(var pose in Poses)
                            {
                                hand.MoveWrist(new Vector3(left?-.2f:.2f,1.1f,.45f),Quaternion.Euler(18,left?14:-14,left?6:-6),fixture.Bind[h][(int)HandJointId.HandIndex1].rotation);
                                var joints=Posed(fixture.Bind[h],pose,left,setup.tracked);
                                for(int j=0;j<joints.Length;j++)hand.SetLocal((HandJointId)j,joints[j]);
                                hand.Publish();
                                // The SDK's hand scale lands on the visual's root (HandVisual cancels any parent scale).
                                visual.Root.localScale=Vector3.one*setup.scale;
                                display.Present(true,EmberdeepHandPoseKind.Free,null,0,.1f);
                                if(setup.fit)Assert.IsTrue(display.FitsPalm);
                                Assert.IsTrue(gem.SeatOn(display,left),"seated on the drawn hand");
                                Assert.IsTrue(display.TryGetWristFrame(out var wristFrame));
                                cuff.SetPositionAndRotation(wristFrame.position,wristFrame.rotation);
                                cuff.localScale=Vector3.one*Mathf.Abs(display.DisplayRoot.lossyScale.x)*display.PalmScale;
                                var m=Measure(gem,display,cuff);
                                string name=setup.name+" "+(left?"L":"R")+" "+pose;
                                log.AppendLine(string.Format(CultureInfo.InvariantCulture,"{0,-46} clip {1,5:F2} mm   plate underside gap min {2,5:F2} mm   cuff over the kit {3,5:F2} / the plate {4,5:F2} mm   rays {5}",
                                    name,m.Clip,m.PlateGap,m.CuffClip,m.CuffOverPlate,m.Rays));
                                if(m.Rays<400)failures.Add(name+": the rays missed the kit ("+m.Rays+")");
                                if(m.Clip>worst){worst=m.Clip;worstCase=name;}
                                if(m.Clip>0)failures.Add(string.Format(CultureInfo.InvariantCulture,"{0}: glove {1:F2} mm above the kit",name,m.Clip));
                                if(pose=="rest" && m.PlateGap>.2f)failures.Add(string.Format(CultureInfo.InvariantCulture,"{0}: plate floats {1:F2} mm off the glove at rest",name,m.PlateGap));
                                if(pose=="rest" && setup.name=="Quest x1.00")
                                {
                                    // The rest look stays the one the owner signed off (the tracked palm frame, .016 m out):
                                    // a 2 mm lift and a few degrees of tilt at most.
                                    Assert.IsTrue(EmberdeepHandVisuals.DisplayPalm(display,left,out var palm));
                                    var was=palm.position+palm.rotation*(Vector3.down*.016f);
                                    float moved=Vector3.Distance(was,gem.transform.position)*1000,turned=Quaternion.Angle(palm.rotation,gem.transform.rotation);
                                    log.AppendLine(string.Format(CultureInfo.InvariantCulture,"    rest seat vs the old palm-frame seat: {0:F2} mm, {1:F2} deg",moved,turned));
                                    if(moved>2.5f || turned>4)failures.Add(name+": the rest seat moved "+moved.ToString("F2")+" mm / "+turned.ToString("F2")+" deg");
                                    // For the record: the same measure on the old seat.
                                    var seated=new Pose(gem.transform.position,gem.transform.rotation);
                                    gem.transform.SetPositionAndRotation(was,palm.rotation);var old=Measure(gem,display,cuff);gem.transform.SetPositionAndRotation(seated.position,seated.rotation);
                                    log.AppendLine(string.Format(CultureInfo.InvariantCulture,"    old seat here: clip {0:F2} mm, plate gap min {1:F2} mm, cuff over the kit {2:F2} / the plate {3:F2} mm",old.Clip,old.PlateGap,old.CuffClip,old.CuffOverPlate));
                                }
                                if(left && Captured.Contains(pose) && (setup.name=="Quest x1.00" || setup.name=="Quest x1.12"))
                                    Capture(gem,display,Folder+"/"+setup.name.Replace(' ','-').Replace(".","")+"-"+pose.Replace(", ","-").Replace(' ','-').Replace(".","")+".png");
                            }
                        }
                        finally
                        {
                            if(setup.fit)display.Dispose();
                            visual.Root.localScale=Vector3.one;
                        }
                    }
                    log.AppendLine("worst clip "+worst.ToString("F2",CultureInfo.InvariantCulture)+" mm: "+worstCase);
                }
                finally{File.WriteAllText(Folder+"/seat.txt",log.ToString());Debug.Log("[EmberdeepGemSeat]\n"+log);Object.Destroy(gem.gameObject);Object.Destroy(cuff.gameObject);}
            }
            yield return null;
            Assert.IsEmpty(failures,string.Join("\n",failures));
        }

        // Local joint poses for one named pose, from the mesh's bind locals, about the SDK's compiled axes (EmberdeepHandPose).
        // tracked: PICO's skeleton at another hand size (every joint offset from its parent scaled).
        static Pose[] Posed(Pose[] bind,string pose,bool left,float tracked)
        {
            var joints=(Pose[])bind.Clone();
            var distal=left?Constants.LeftDistal:Constants.RightDistal;var palmar=left?Constants.LeftPalmar:Constants.RightPalmar;
            var thumbSide=left?Constants.LeftThumbSide:Constants.RightThumbSide;
            var flex=Vector3.Cross(distal,palmar).normalized;
            float toThumb=Vector3.Dot(Quaternion.AngleAxis(10,palmar)*distal,thumbSide)>0?1:-1;
            void Turn(HandJointId id,float degrees,Vector3 axis){var p=joints[(int)id];p.rotation=p.rotation*Quaternion.AngleAxis(degrees,axis);joints[(int)id]=p;}
            // A knuckle moved in the wrist's frame (its parent, the metacarpal, hangs off the wrist).
            void Shift(HandJointId id,HandJointId parent,Vector3 inWrist){var p=joints[(int)id];p.position+=Quaternion.Inverse(joints[(int)parent].rotation)*inWrist;joints[(int)id]=p;}
            HandJointId[] metacarpals={HandJointId.HandIndex0,HandJointId.HandMiddle0,HandJointId.HandRing0,HandJointId.HandPinky0};
            HandJointId[] knuckles={HandJointId.HandIndex1,HandJointId.HandMiddle1,HandJointId.HandRing1,HandJointId.HandPinky1};
            HandJointId[] middles={HandJointId.HandIndex2,HandJointId.HandMiddle2,HandJointId.HandRing2,HandJointId.HandPinky2};
            HandJointId[] ends={HandJointId.HandIndex3,HandJointId.HandMiddle3,HandJointId.HandRing3,HandJointId.HandPinky3};
            void Curl(float mcp,float pip,float dip){for(int f=0;f<4;f++){Turn(knuckles[f],mcp,flex);Turn(middles[f],pip,flex);Turn(ends[f],dip,flex);}}
            void Thumb(float metacarpal,float roll,float proximal,float distalJoint)
            {Turn(HandJointId.HandThumb1,metacarpal,flex);Turn(HandJointId.HandThumb1,roll*toThumb,Vector3.forward);Turn(HandJointId.HandThumb2,proximal,flex);Turn(HandJointId.HandThumb3,distalJoint,flex);}
            if(pose=="half fist")Curl(45,55,35);
            if(pose.StartsWith("fist")){Curl(88,100,65);Thumb(25,-20,40,40);}
            if(pose.Contains("cupped metacarpals")){Turn(HandJointId.HandIndex0,6,flex);Turn(HandJointId.HandMiddle0,8,flex);Turn(HandJointId.HandRing0,8,flex);Turn(HandJointId.HandPinky0,12,flex);}
            if(pose.Contains("metacarpals extended"))foreach(var id in metacarpals)Turn(id,-6,flex);
            if(pose.Contains("little finger cupped")){Turn(HandJointId.HandPinky0,20,flex);Turn(HandJointId.HandPinky0,8,Vector3.forward);}
            if(pose=="splay")
            {Turn(HandJointId.HandIndex1,14*toThumb,palmar);Turn(HandJointId.HandRing1,-10*toThumb,palmar);Turn(HandJointId.HandPinky1,-22*toThumb,palmar);Turn(HandJointId.HandThumb1,25*toThumb,palmar);}
            if(pose=="thumb across")Thumb(35,-30,45,50);
            if(pose=="fingers bent back")foreach(var id in knuckles)Turn(id,-30,flex);
            if(pose=="knuckles 2.5 mm up")for(int f=0;f<4;f++)Shift(knuckles[f],metacarpals[f],-palmar*.0025f);
            if(pose=="knuckles 3 mm sideways")for(int f=0;f<4;f++)Shift(knuckles[f],metacarpals[f],thumbSide*.003f);
            if(tracked!=1)for(int i=0;i<joints.Length;i++)
                if(i!=(int)HandJointId.HandWristRoot && i!=(int)HandJointId.HandPalm){var p=joints[i];p.position*=tracked;joints[i]=p;}
            return joints;
        }

        struct Seat {public float Clip,PlateGap,CuffClip,CuffOverPlate;public int Rays;}
        // Rays along the gem's up axis (out of the palm, into the hand) on a 1.5 mm grid over the kit. Per ray: the glove's
        // outermost surface against the kit's outermost surface (visible clip) and the plate's underside (gap); the cuff's
        // sleeve against the kit, apart.
        static Seat Measure(EmberdeepManaCrystal gem,EmberdeepHandPresentation display,Transform cuff)
        {
            var frame=Matrix4x4.TRS(gem.transform.position,gem.transform.rotation,Vector3.one).inverse;
            var kit=new List<Vector3>();var kitTris=new List<int>();var plate=new List<Vector3>();var plateTris=new List<int>();
            foreach(var r in gem.GetComponentsInChildren<MeshRenderer>())
            {
                var filter=r.GetComponent<MeshFilter>();if(!r.enabled || !filter || !filter.sharedMesh)continue;
                var to=frame*r.transform.localToWorldMatrix;var mesh=KitMesh(filter.sharedMesh);
                Append(mesh.vertices,mesh.triangles,to,kit,kitTris);
                if(r.name.StartsWith("Plate"))Append(mesh.vertices,mesh.triangles,to,plate,plateTris);
            }
            var glove=new List<Vector3>();var gloveTris=new List<int>();var wrist=display.DisplayJoint(HandJointId.HandWristRoot);
            var baked=new Mesh();
            try
            {
                foreach(var skin in display.DisplayRoot.GetComponentsInChildren<SkinnedMeshRenderer>())
                {
                    if(!skin.enabled || !skin.bones.Contains(wrist))continue; // only the skin the tracked skeleton drives
                    // useScale: the renderer sits under the scaled hand root; without it the vertices come back world-sized.
                    skin.BakeMesh(baked,true);
                    Append(baked.vertices,baked.triangles,frame*skin.transform.localToWorldMatrix,glove,gloveTris);
                }
            }
            finally{Object.Destroy(baked);}
            Assert.Greater(gloveTris.Count,0,"a drawn glove");
            var sleeve=new List<Vector3>();var sleeveTris=new List<int>();
            foreach(var r in cuff.GetComponentsInChildren<MeshRenderer>())
            {
                var filter=r.GetComponent<MeshFilter>();if(!r.enabled || !filter || !filter.sharedMesh)continue;
                var mesh=KitMesh(filter.sharedMesh);Append(mesh.vertices,mesh.triangles,frame*r.transform.localToWorldMatrix,sleeve,sleeveTris);
            }
            float minX=kit.Min(v=>v.x),maxX=kit.Max(v=>v.x),minZ=kit.Min(v=>v.z),maxZ=kit.Max(v=>v.z);
            var kitGrid=new Grid(kit,kitTris,minX,minZ);var plateGrid=new Grid(plate,plateTris,minX,minZ);var gloveGrid=new Grid(glove,gloveTris,minX,minZ);
            var cuffGrid=new Grid(sleeve,sleeveTris,minX,minZ);
            var seat=new Seat{Clip=float.MinValue,PlateGap=float.MaxValue,CuffClip=float.MinValue,CuffOverPlate=float.MinValue};
            for(float x=minX;x<=maxX;x+=.0015f)for(float z=minZ;z<=maxZ;z+=.0015f)
            {
                // Up is out of the palm: the outer (dorsal) surface is the lowest y.
                if(!kitGrid.Span(x,z,out float kitTop,out _))continue;
                if(cuffGrid.Span(x,z,out float cuffTop,out _))
                {
                    seat.CuffClip=Mathf.Max(seat.CuffClip,(kitTop-cuffTop)*1000);
                    // Where the cream plate is the kit's outer surface.
                    if(plateGrid.Span(x,z,out float plateTop,out _) && plateTop<=kitTop+.0001f)seat.CuffOverPlate=Mathf.Max(seat.CuffOverPlate,(plateTop-cuffTop)*1000);
                }
                if(!gloveGrid.Span(x,z,out float gloveTop,out _))continue;
                seat.Rays++;seat.Clip=Mathf.Max(seat.Clip,(kitTop-gloveTop)*1000);
                if(plateGrid.Span(x,z,out _,out float under))seat.PlateGap=Mathf.Min(seat.PlateGap,(gloveTop-under)*1000);
            }
            return seat;
        }
        static void Append(Vector3[] vertices,int[] triangles,Matrix4x4 to,List<Vector3> into,List<int> tris)
        {
            int n=into.Count;foreach(var v in vertices)into.Add(to.MultiplyPoint3x4(v));
            foreach(var t in triangles)tris.Add(n+t);
        }
        // Triangles binned on a 3 mm xz grid; Span: lowest and highest y where a vertical line at (x,z) meets them.
        sealed class Grid
        {
            const float Cell=.003f;
            readonly List<Vector3> v;readonly Dictionary<long,List<int>> cells=new();readonly float x0,z0;
            public Grid(List<Vector3> vertices,List<int> tris,float minX,float minZ)
            {
                v=vertices;x0=minX-.05f;z0=minZ-.05f;
                for(int t=0;t<tris.Count;t+=3)
                {
                    Vector3 a=v[tris[t]],b=v[tris[t+1]],c=v[tris[t+2]];
                    int i0=Index(Mathf.Min(a.x,Mathf.Min(b.x,c.x)),x0),i1=Index(Mathf.Max(a.x,Mathf.Max(b.x,c.x)),x0);
                    int k0=Index(Mathf.Min(a.z,Mathf.Min(b.z,c.z)),z0),k1=Index(Mathf.Max(a.z,Mathf.Max(b.z,c.z)),z0);
                    if(i1-i0>60 || k1-k0>60)continue;
                    for(int i=i0;i<=i1;i++)for(int k=k0;k<=k1;k++)
                    {
                        long key=((long)i<<32)|(uint)k;
                        if(!cells.TryGetValue(key,out var list))cells.Add(key,list=new List<int>());
                        list.Add(tris[t]);list.Add(tris[t+1]);list.Add(tris[t+2]);
                    }
                }
            }
            static int Index(float value,float origin)=>Mathf.FloorToInt((value-origin)/Cell);
            public bool Span(float x,float z,out float low,out float high)
            {
                low=float.MaxValue;high=float.MinValue;
                if(!cells.TryGetValue(((long)Index(x,x0)<<32)|(uint)Index(z,z0),out var list))return false;
                for(int t=0;t<list.Count;t+=3)
                {
                    Vector3 a=v[list[t]],b=v[list[t+1]],c=v[list[t+2]];
                    float d=(b.x-a.x)*(c.z-a.z)-(c.x-a.x)*(b.z-a.z);if(Mathf.Abs(d)<1e-14f)continue;
                    float u=((x-a.x)*(c.z-a.z)-(c.x-a.x)*(z-a.z))/d,w=((b.x-a.x)*(z-a.z)-(x-a.x)*(b.z-a.z))/d;
                    if(u<0 || w<0 || u+w>1)continue;
                    float y=a.y+u*(b.y-a.y)+w*(c.y-a.y);low=Mathf.Min(low,y);high=Mathf.Max(high,y);
                }
                return low<float.MaxValue;
            }
        }

        // Close look across the back of the hand from the little-finger side, knuckle end toward the camera.
        static void Capture(EmberdeepManaCrystal gem,EmberdeepHandPresentation display,string path)
        {
            var cameraObject=new GameObject("Gem seat camera");var lightObject=new GameObject("Gem seat light");
            var target=new RenderTexture(640,640,24,RenderTextureFormat.ARGB32){antiAliasing=4};var image=new Texture2D(640,640,TextureFormat.RGBA32,false);
            var active=RenderTexture.active;
            try
            {
                var t=gem.transform;var outward=-t.up;
                var light=lightObject.AddComponent<Light>();light.type=LightType.Directional;light.intensity=1.2f;
                lightObject.transform.rotation=Quaternion.LookRotation(-outward+t.forward*.4f+t.right*.3f);
                var camera=cameraObject.AddComponent<Camera>();camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.55f,.66f,.62f);
                camera.nearClipPlane=.01f;camera.fieldOfView=38;camera.targetTexture=target;
                var focus=t.position+t.forward*.012f;
                cameraObject.transform.position=focus+outward*.075f+t.right*.07f+t.forward*.085f;
                cameraObject.transform.LookAt(focus,outward);
                camera.Render();RenderTexture.active=target;image.ReadPixels(new Rect(0,0,640,640),0,0);image.Apply();
                File.WriteAllBytes(path,image.EncodeToPNG());
            }
            finally{RenderTexture.active=active;target.Release();Object.Destroy(target);Object.Destroy(image);Object.Destroy(cameraObject);Object.Destroy(lightObject);}
        }

        // Both production hands, isolated with test-driven joints (as EmberdeepHandPresentationPlayTests does).
        sealed class Fixture:IDisposable
        {
            readonly GameObject inactive;
            public readonly Material Material;
            public readonly GameObject Isolated;
            public readonly HandVisual[] Visuals;
            public readonly EmberdeepPresentationHandFixture[] Hands=new EmberdeepPresentationHandFixture[2];
            public readonly EmberdeepHandPresentation[] Displays=new EmberdeepHandPresentation[2];
            public readonly Pose[][] Bind=new Pose[2][];
            public Fixture()
            {
                inactive=new GameObject("Inactive production source");inactive.SetActive(false);
                var clone=Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/CloudGarden/Prefabs/MetaHackathonPlayer.prefab"),inactive.transform);
                Visuals=clone.GetComponentsInChildren<HandVisual>(true).Where(h=>!h.GetComponentInParent<ReticleGhostDrawer>(true))
                    .OrderBy(h=>h.name.IndexOf("Left",StringComparison.OrdinalIgnoreCase)>=0?0:1).ToArray();
                Assert.AreEqual(2,Visuals.Length);
                Isolated=new GameObject("Isolated production hands");Isolated.SetActive(false);
                Material=new Material(Resources.Load<Shader>("EmberdeepTrackedHand"));
                for(int h=0;h<2;h++)
                {
                    var visual=Visuals[h];visual.transform.SetParent(Isolated.transform,false);
                    foreach(var component in visual.GetComponentsInChildren<MonoBehaviour>(true))if(component!=visual)component.enabled=false;
                    Hands[h]=Isolated.AddComponent<EmberdeepPresentationHandFixture>();Hands[h].Initialize(visual,h==0?Handedness.Left:Handedness.Right);
                    visual.InjectHand(Hands[h]);
                    Bind[h]=new Pose[Constants.NUM_HAND_JOINTS];for(int j=0;j<Bind[h].Length;j++)Bind[h][j]=Hands[h].Local((HandJointId)j);
                }
                Isolated.SetActive(true);
                for(int h=0;h<2;h++)Displays[h]=new EmberdeepHandPresentation(Visuals[h],Material);
            }
            public void Dispose()
            {
                foreach(var display in Displays)display?.Dispose();
                Object.Destroy(Isolated);Object.Destroy(inactive);Object.Destroy(Material);
            }
        }
    }
}
#endif
