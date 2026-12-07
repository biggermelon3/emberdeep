using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace FireRescue.Tests
{
    // 2026-12-06 owner's image: the pump's "gem empty" call-out glow showed as a dark half-disc on the cap. It was a
    // camera-facing disc 1 cm over the cap and 2 cm toward the eye, so its plane cut through the plunger disc and the
    // cap hid half of it. The glow must lie wholly above the pump's highest point (the plunger disc's top, nothing of the
    // pump rises above it) from every seated eye, both sides, through its pulse - and still light the cap and spill past
    // its rim. Captures: Logs/EmberdeepPumpGlow/*.png.
    public sealed class EmberdeepPumpGlowPlayTests
    {
        const string Folder="Logs/EmberdeepPumpGlow";

        [UnityTest] public IEnumerator EmptyGemGlowNeverCutsThePumpFromAnySeat()
        {
            Directory.CreateDirectory(Folder);var log=new StringBuilder();var failures=new List<string>();
            var root=new GameObject("Pump glow test");var eye=new GameObject("Seated eye").AddComponent<Camera>();eye.nearClipPlane=.02f;
            var lightObject=new GameObject("Pump glow test light");var light=lightObject.AddComponent<Light>();light.type=LightType.Directional;
            lightObject.transform.rotation=Quaternion.Euler(50,-30,0);
            var material=new Material(Shader.Find("Universal Render Pipeline/Lit"));
            try
            {
                var pump=new GameObject("Hammer pump").AddComponent<EmberdeepHammerPumpView>();pump.transform.SetParent(root.transform,false);
                pump.Build(material,material,material,EmberdeepArtLibrary.Load());
                Assert.IsTrue(pump.Authored,"the textured pump");
                var fx=root.transform.Find("Pump glow, beat ring and splash").GetComponent<MeshFilter>();
                yield return null;
                var arena=Quaternion.Euler(0,23,0);var ahead=arena*Vector3.forward;var right=arena*Vector3.right;
                foreach(bool left in new[]{true,false})
                {
                    pump.SetSide(left,arena);
                    float top=Top(pump,out float rim);
                    log.AppendLine(string.Format(CultureInfo.InvariantCulture,"{0} pump: top {1:F4} m over its foot, plunger disc radius {2:F4} m",left?"left":"right",top,rim));
                    float lowest=float.MaxValue,reach=0;
                    // Seated eyes over the cap: 6-42 cm above it (fireground 16-41 with the height option, the camp's lower
                    // seat, a grazing look), 10-45 cm toward the seat, 15-55 cm in toward the board.
                    foreach(float above in new[]{.06f,.16f,.30f,.42f})foreach(float back in new[]{.10f,.25f,.45f})foreach(float inward in new[]{.15f,.38f,.55f})
                    {
                        var cap=pump.CapTop;
                        eye.transform.position=cap+pump.Up*above-ahead*back+(left?right:-right)*inward;eye.transform.LookAt(cap,Vector3.up);
                        for(int frame=0;frame<6;frame++)
                        {
                            pump.Render(.05f,eye,cap+Vector3.up*.2f,true,false,false,0,false);
                            var vertices=fx.sharedMesh.vertices;
                            if(vertices.Length==0){failures.Add("no glow drawn");continue;}
                            Vector3 centre=Vector3.zero;bool centred=false;
                            for(int i=0;i<vertices.Length;i++)
                            {
                                var d=vertices[i]-pump.transform.position;float height=Vector3.Dot(d,pump.Up);
                                lowest=Mathf.Min(lowest,height-top);reach=Mathf.Max(reach,Vector3.ProjectOnPlane(d,pump.Up).magnitude);
                                centre+=vertices[i];
                                if(i%4==3){if(Vector3.ProjectOnPlane(centre*.25f-pump.CapTop,pump.Up).magnitude<.004f)centred=true;centre=Vector3.zero;}
                            }
                            if(!centred)failures.Add("no glow centred on the cap");
                        }
                    }
                    log.AppendLine(string.Format(CultureInfo.InvariantCulture,"  glow: lowest point {0:F4} m against the pump's top (negative = inside the pump), reach {1:F4} m from the rod",lowest,reach));
                    if(lowest<-.0001f)failures.Add(string.Format(CultureInfo.InvariantCulture,"{0} pump: the glow dips {1:F1} mm under the cap's top and cuts the pump",left?"left":"right",-lowest*1000));
                    if(reach<rim*1.25f)failures.Add(string.Format(CultureInfo.InvariantCulture,"{0} pump: the glow reaches {1:F3} m, not past the {2:F3} m rim",left?"left":"right",reach,rim));
                    // Seated looks for the eye: the fireground seat, the camp's nearer and lower one, a grazing one.
                    if(left)
                    {
                        Capture(pump,eye,.30f,.25f,.38f,ahead,right,Folder+"/fireground-seat.png");
                        Capture(pump,eye,.20f,.32f,.28f,ahead,right,Folder+"/camp-seat.png");
                        Capture(pump,eye,.08f,.40f,.30f,ahead,right,Folder+"/grazing.png");
                    }
                }
            }
            finally
            {
                File.WriteAllText(Folder+"/glow.txt",log.ToString());Debug.Log("[EmberdeepPumpGlow]\n"+log);
                Object.Destroy(root);Object.Destroy(eye.gameObject);Object.Destroy(lightObject);Object.Destroy(material);
            }
            yield return null;
            Assert.IsEmpty(failures,string.Join("\n",failures));
        }

        // The pump's highest point over its foot (every drawn part, the plunger at rest), and the plunger disc's radius. The
        // pump stands upright and only turns about its rod, so the renderers' world bounds are exact in height (the art's
        // meshes are not readable in Play mode).
        static float Top(EmberdeepHammerPumpView pump,out float rim)
        {
            Assert.Less(Vector3.Angle(pump.Up,Vector3.up),.01f,"upright");
            float top=float.MinValue;rim=0;
            foreach(var r in pump.GetComponentsInChildren<MeshRenderer>())
            {
                if(!r.enabled)continue;
                top=Mathf.Max(top,r.bounds.max.y-pump.transform.position.y);
                if(r.name=="Hammer disc")rim=Mathf.Max(r.bounds.extents.x,r.bounds.extents.z);
            }
            Assert.Greater(rim,.03f,"the textured plunger disc");
            return top;
        }
        static void Capture(EmberdeepHammerPumpView pump,Camera eye,float above,float back,float inward,Vector3 ahead,Vector3 right,string path)
        {
            var target=new RenderTexture(800,640,24,RenderTextureFormat.ARGB32){antiAliasing=4};var image=new Texture2D(800,640,TextureFormat.RGBA32,false);
            var active=RenderTexture.active;
            try
            {
                var cap=pump.CapTop;eye.transform.position=cap+pump.Up*above-ahead*back+right*inward;eye.transform.LookAt(cap-pump.Up*.06f,Vector3.up);
                eye.fieldOfView=34;eye.clearFlags=CameraClearFlags.SolidColor;eye.backgroundColor=new Color(.55f,.68f,.62f);
                pump.Render(.05f,eye,cap+Vector3.up*.2f,true,false,false,0,false);
                eye.targetTexture=target;eye.Render();RenderTexture.active=target;image.ReadPixels(new Rect(0,0,800,640),0,0);image.Apply();
                File.WriteAllBytes(path,image.EncodeToPNG());
            }
            finally{eye.targetTexture=null;RenderTexture.active=active;target.Release();Object.Destroy(target);Object.Destroy(image);}
        }
    }
}
