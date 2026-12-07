using System.Collections;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace FireRescue.Tests
{
    // Owner 2026-12-06: the water from the pump ran into the pump. The drawn splash (ribbon, head, droplets) of a strike in
    // flight, the gem where the water hand usually is (ahead of the pump, in toward the board, above the cap), from the
    // fireground seat: every drawn vertex stays off the pump's column and cap. The geometry over every gem position is
    // EmberdeepPumpSplashTests (edit mode, the model's own mesh). Captures: Logs/EmberdeepPumpSplash/*.png.
    public sealed class EmberdeepPumpSplashPlayTests
    {
        const string Folder="Logs/EmberdeepPumpSplash";

        [UnityTest] public IEnumerator AStrikesSplashFliesFromTheSpoutIntoTheGemClearOfThePump()
        {
            Directory.CreateDirectory(Folder);
            var root=new GameObject("Pump splash test");var eye=new GameObject("Seated eye").AddComponent<Camera>();eye.nearClipPlane=.02f;
            var lightObject=new GameObject("Pump splash test light");var light=lightObject.AddComponent<Light>();light.type=LightType.Directional;
            lightObject.transform.rotation=Quaternion.Euler(50,-30,0);
            var material=new Material(Shader.Find("Universal Render Pipeline/Lit"));
            var gemMarker=GameObject.CreatePrimitive(PrimitiveType.Sphere);Object.Destroy(gemMarker.GetComponent<Collider>());
            gemMarker.transform.localScale=Vector3.one*.025f;gemMarker.GetComponent<Renderer>().sharedMaterial=material;
            try
            {
                var pump=new GameObject("Hammer pump").AddComponent<EmberdeepHammerPumpView>();pump.transform.SetParent(root.transform,false);
                pump.Build(material,material,material,EmberdeepArtLibrary.Load());
                Assert.IsTrue(pump.Authored,"the textured pump");
                var fx=root.transform.Find("Pump glow, beat ring and splash").GetComponent<MeshFilter>();
                var arena=Quaternion.Euler(0,23,0);var ahead=arena*Vector3.forward;var right=arena*Vector3.right;
                pump.SetSide(true,arena);
                yield return null;
                var cap=pump.CapTop;
                var gem=cap+Vector3.up*.18f+right*.30f+ahead*.05f; // the water hand: in toward the board, a little ahead, above the cap
                gemMarker.transform.position=gem;
                eye.transform.position=cap+pump.Up*.30f-ahead*.25f+right*.38f;eye.transform.LookAt(Vector3.Lerp(cap,gem,.5f)-pump.Up*.05f,Vector3.up);
                eye.fieldOfView=40;eye.clearFlags=CameraClearFlags.SolidColor;eye.backgroundColor=new Color(.55f,.68f,.62f);
                pump.Strike(1,true);
                Assert.AreEqual(1,pump.SplashCount);
                float step=EmberdeepWaterTuning.SplashFlightSeconds/8;int shot=0;
                for(int frame=1;frame<8;frame++)
                {
                    pump.Render(step,eye,gem,false,false,false,0,false);
                    foreach(var v in fx.sharedMesh.vertices)
                    {
                        var d=v-pump.transform.position;float h=Vector3.Dot(d,pump.Up);float r=Vector3.ProjectOnPlane(d,pump.Up).magnitude;
                        Assert.False(h<pump.CapTop.y-pump.transform.position.y && r<.075f,$"frame {frame}: a splash vertex {h:F3} m up, {r:F3} m from the rod is inside the pump");
                    }
                    if(frame%2==1)Capture(eye,$"{Folder}/seat-{shot++}.png");
                }
            }
            finally
            {
                Object.Destroy(root);Object.Destroy(eye.gameObject);Object.Destroy(lightObject);Object.Destroy(gemMarker);Object.Destroy(material);
            }
            yield return null;
        }
        static void Capture(Camera eye,string path)
        {
            var target=new RenderTexture(800,640,24,RenderTextureFormat.ARGB32){antiAliasing=4};var image=new Texture2D(800,640,TextureFormat.RGBA32,false);
            var active=RenderTexture.active;
            try
            {
                eye.targetTexture=target;eye.Render();RenderTexture.active=target;image.ReadPixels(new Rect(0,0,800,640),0,0);image.Apply();
                File.WriteAllBytes(path,image.EncodeToPNG());
            }
            finally{eye.targetTexture=null;RenderTexture.active=active;target.Release();Object.Destroy(target);Object.Destroy(image);}
        }
    }
}
