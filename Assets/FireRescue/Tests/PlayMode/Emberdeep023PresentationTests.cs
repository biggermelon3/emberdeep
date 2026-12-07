#if UNITY_EDITOR
using System.Collections;
using System.IO;
using System.Linq;
using NUnit.Framework;
using Oculus.Interaction;
using Oculus.Interaction.DistanceReticles;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.TestTools;
using Object=UnityEngine.Object;

namespace FireRescue.Tests
{
    public sealed class Emberdeep023PresentationTests
    {
        // Round 2 2026-12-05 (item 4): the gem hand points forward, palm down, the crystal on its back; the other hand comes in
        // from the gem hand's thumb side and above, crosses it at ~90 deg pitched ~30 deg down, and its index pad presses the
        // crystal like tapping a wristwatch; the water runs from the gem hand's palm into the target circle. Capsule fallback
        // here (no rig); RigGhostHandsWearThePlayersMeshAndTapTheSameWay runs the same checks on the player's mesh.
        [UnityTest] public IEnumerator GemTouchDemoTapsTheCrystalFromTheThumbSideLikeAWatch()
        {
            EmberdeepGhostHand.SourceOverride=_=>null;var root=new GameObject("Gem touch test");
            try
            {
                var demo=root.AddComponent<EmberdeepInteractionDemo>();demo.Show(EmberdeepInteractionDemo.Action.Goddess);
                Assert.False(demo.RigHands,"no rig: the capsule pair");
                CheckGemTouch(root,demo);
                AssertThumbSides(demo);
            }
            finally{EmberdeepGhostHand.SourceOverride=null;Object.Destroy(root);}
            yield return null;
        }
        // Item 5: with a rig hand every demo hand is the player's own mesh, a see-through ghost glove posed by the demo (never
        // tracked), real anatomy, and the gem touch lands the same way. Captures go to Logs/EmberdeepGhostHand/.
        [UnityTest] public IEnumerator RigGhostHandsWearThePlayersMeshAndTapTheSameWay()
        {
            var inactive=new GameObject("Inactive production rig");inactive.SetActive(false);
            var player=Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/CloudGarden/Prefabs/MetaHackathonPlayer.prefab"),inactive.transform);
            var visuals=player.GetComponentsInChildren<HandVisual>(true).Where(h=>!h.GetComponentInParent<ReticleGhostDrawer>(true)).ToArray();
            Assert.AreEqual(2,visuals.Length);
            EmberdeepGhostHand.SourceOverride=left=>visuals.Single(v=>v.name.Contains(left?"Left":"Right"));
            var root=new GameObject("Rig gem touch test"){layer=30};var cameraObject=new GameObject("Ghost camera");
            try
            {
                var demo=root.AddComponent<EmberdeepInteractionDemo>();demo.Ghost=true;demo.Show(EmberdeepInteractionDemo.Action.Goddess);
                Assert.True(demo.RigHands,"the player's mesh");
                var skins=root.GetComponentsInChildren<SkinnedMeshRenderer>(true);
                Assert.AreEqual(2,skins.Length,"one skin per hand, no legacy mesh");
                foreach(var skin in skins)
                {
                    Assert.AreEqual("Emberdeep/Ghost Hand",skin.sharedMaterial.shader.name);
                    Assert.GreaterOrEqual(skin.sharedMaterial.renderQueue,3000,"drawn see-through, after the scene");
                    Assert.AreEqual(EmberdeepGhostHand.BodyAlpha,skin.sharedMaterial.GetFloat("_Alpha"),.001f);
                    Assert.AreEqual(1360,skin.sharedMesh.vertexCount);Assert.AreEqual(ShadowCastingMode.Off,skin.shadowCastingMode);
                }
                Assert.Zero(root.GetComponentsInChildren<Collider>(true).Length);
                Assert.Zero(root.GetComponentsInChildren<HandVisual>(true).Length,"a render-only copy: no SDK hand, provider or input");
                CheckGemTouch(root,demo);
                AssertThumbSides(demo);
                // Fingers follow the pose kind: a fist curls the index well past the open hand.
                var ghost=(EmberdeepGhostHand)demo.RightHand;var index=ghost.Joint(Oculus.Interaction.Input.HandJointId.HandIndex2);
                ghost.Draw(EmberdeepHandPoseKind.Free,0);var open=index.localRotation;
                ghost.Draw(EmberdeepHandPoseKind.LeverGrip,1);Assert.Greater(Quaternion.Angle(open,index.localRotation),45);
                // Every demo plays on the same two hands (no rebuild per action), with a mirrored copy for a right water hand.
                var camera=cameraObject.AddComponent<Camera>();camera.cullingMask=1<<30;camera.clearFlags=CameraClearFlags.SolidColor;
                camera.backgroundColor=new Color(.09f,.12f,.10f);camera.fieldOfView=40;
                camera.transform.position=new Vector3(0,.05f,-.42f);camera.transform.LookAt(new Vector3(0,-.01f,0));
                var firstLeft=demo.LeftHand;
                foreach(EmberdeepInteractionDemo.Action mode in System.Enum.GetValues(typeof(EmberdeepInteractionDemo.Action)))
                {
                    demo.Show(mode);Assert.AreSame(firstLeft,demo.LeftHand,mode+" reuses the hands");
                    foreach(var t in root.GetComponentsInChildren<Transform>(true))t.gameObject.layer=30;
                    Play(demo,mode==EmberdeepInteractionDemo.Action.Hammer?.7f:mode==EmberdeepInteractionDemo.Action.Slap?.2f:3);
                    yield return null;Capture(camera,"Ghost-"+mode);
                }
                demo.Show(EmberdeepInteractionDemo.Action.Goddess);Play(demo,3);foreach(var t in root.GetComponentsInChildren<Transform>(true))t.gameObject.layer=30;
                root.transform.localScale=new Vector3(-1,1,1);yield return null;Capture(camera,"Ghost-Goddess-mirrored");
                // The camp's daylight: the ghost must still read on a bright, warm background.
                camera.backgroundColor=new Color(.66f,.74f,.55f);yield return null;Capture(camera,"Ghost-Goddess-mirrored-daylight");
                root.transform.localScale=Vector3.one;
            }
            finally{EmberdeepGhostHand.SourceOverride=null;Object.Destroy(root);Object.Destroy(cameraObject);Object.Destroy(inactive);}
            yield return null;
        }
        // Where players meet the ghost outside the camp: the shop's magic and Rain Fan previews (EmberdeepShopPreview) and the
        // first-time Rain Fan hint (EmberdeepFirstHints), all on the player's mesh. Captures go to Logs/EmberdeepGhostHand/.
        [UnityTest] public IEnumerator ShopPreviewsAndTheFanHintPlayOnTheGhost()
        {
            var inactive=new GameObject("Inactive production rig");inactive.SetActive(false);
            var player=Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/CloudGarden/Prefabs/MetaHackathonPlayer.prefab"),inactive.transform);
            var visuals=player.GetComponentsInChildren<HandVisual>(true).Where(h=>!h.GetComponentInParent<ReticleGhostDrawer>(true)).ToArray();
            EmberdeepGhostHand.SourceOverride=left=>visuals.Single(v=>v.name.Contains(left?"Left":"Right"));
            string fanKey=EmberdeepFirstHints.Key(EmberdeepFirstHints.Move.Fan);int? fanCount=PlayerPrefs.HasKey(fanKey)?PlayerPrefs.GetInt(fanKey):null;
            var root=new GameObject("Ghost places"){layer=30};var cameraObject=new GameObject("Ghost camera");
            try
            {
                var camera=cameraObject.AddComponent<Camera>();camera.cullingMask=1<<30;camera.clearFlags=CameraClearFlags.SolidColor;
                camera.backgroundColor=new Color(.06f,.10f,.08f);camera.fieldOfView=40;
                void Layer(){foreach(var t in root.GetComponentsInChildren<Transform>(true))t.gameObject.layer=30;}
                var preview=new GameObject("Shop preview").AddComponent<EmberdeepShopPreview>();preview.transform.SetParent(root.transform,false);
                camera.transform.position=new Vector3(0,.06f,-1.05f);camera.transform.LookAt(new Vector3(0,-.02f,0));
                preview.ShowMagic("Palm water");var demo=preview.GetComponentInChildren<EmberdeepInteractionDemo>();
                Assert.True(demo.RigHands,"the magic preview wears the player's mesh");
                Play(demo,3);Layer();yield return null;Capture(camera,"Shop-magic-preview");
                preview.ShowSpell("Rain fan",FireEquipmentId.RainFan,EmberdeepSpellText.Tint(FireEquipmentId.RainFan));
                demo=preview.GetComponentInChildren<EmberdeepInteractionDemo>();Assert.True(demo.RigHands);
                Play(demo,3);Layer();yield return null;Capture(camera,"Shop-fan-preview");
                preview.gameObject.SetActive(false);
                PlayerPrefs.DeleteKey(fanKey);
                var hints=root.AddComponent<EmberdeepFirstHints>();camera.transform.position=new Vector3(0,.08f,-.5f);camera.transform.LookAt(Vector3.zero);
                hints.Present(EmberdeepFirstHints.Move.Fan,new Pose(Vector3.zero,Quaternion.identity),1,false,camera);
                Assert.True(hints.Demo.RigHands,"the fan hint wears the player's mesh");
                Play(hints.Demo,3);Layer();yield return null;Capture(camera,"Hint-fan");
            }
            finally
            {
                EmberdeepGhostHand.SourceOverride=null;if(fanCount.HasValue)PlayerPrefs.SetInt(fanKey,fanCount.Value);else PlayerPrefs.DeleteKey(fanKey);
                Object.Destroy(root);Object.Destroy(cameraObject);Object.Destroy(inactive);
            }
            yield return null;
        }
        // Animate takes at most .1 s a step.
        static void Play(EmberdeepInteractionDemo demo,float seconds){for(float t=0;t<seconds-.001f;t+=.1f)demo.Animate(Mathf.Min(.1f,seconds-t));}
        static void CheckGemTouch(GameObject root,EmberdeepInteractionDemo demo)
        {
            var model=root.transform.Find("Animated instruction model");
            var left=demo.LeftHand.Root;var right=demo.RightHand.Root;
            Assert.AreEqual(EmberdeepInteractionDemo.LeftHandName,left.name);Assert.AreEqual(EmberdeepInteractionDemo.RightHandName,right.name);
            Vector3 At(Vector3 world)=>model.InverseTransformPoint(world);Vector3 Along(Vector3 world)=>model.InverseTransformDirection(world);
            Assert.Greater(Along(left.forward).z,.95f,"gem hand points forward");Assert.Less(Along(left.up).y,-.95f,"gem hand palm down");
            Assert.Greater(At(demo.Gem.transform.position).y,At(left.position).y+.01f,"crystal on the back of the gem hand");
            var startLeft=left.localPosition;var touch=EmberdeepInteractionDemo.GemTouchPoint;var waiting=At(demo.PressingPad);
            Assert.Greater(waiting.x,touch.x+.08f,"waits on the gem hand's thumb side");Assert.Greater(waiting.y,touch.y+.05f,"and above");
            for(int i=0;i<30;i++)demo.Animate(.1f); // 3 s: pressing, water running
            var pointing=Along(right.forward);
            Assert.Less(Mathf.Abs(Vector3.Dot(pointing,Along(left.forward))),.1f,"crosses the gem hand at ~90 deg");
            Assert.AreEqual(-30,Mathf.Asin(pointing.y)*Mathf.Rad2Deg,4,"fingers pitched ~30 deg down");
            Assert.Less(Along(right.up).y,-.8f,"palm down, like tapping a watch");
            Assert.Less(Vector3.Distance(At(demo.PressingPad),touch),.004f,"index pad on the crystal");
            Assert.Greater(At(right.position).y,At(left.position).y+.03f,"the pressing palm stays above the gem hand");
            var water=root.GetComponentsInChildren<LineRenderer>().Single(l=>l.name=="Demonstrated water");Assert.True(water.enabled);
            var circle=root.GetComponentsInChildren<LineRenderer>().Single(l=>l.name=="Palm target circle");
            Assert.Less(Vector3.Distance(water.GetPosition(7),circle.transform.localPosition),.001f,"the water lands in the palm target");
            Assert.Less(Vector3.Distance(water.GetPosition(0),EmberdeepInteractionDemo.GemHandAt),.03f,"from the gem hand's palm");
            Assert.AreEqual(startLeft,left.localPosition,"only the pressing hand moves");
            for(int i=0;i<20;i++)demo.Animate(.1f); // 5 s: lifted
            Assert.Greater(At(demo.PressingPad).y,touch.y+.02f,"lifted off the crystal");
        }
        // Real anatomy in Root space (palm +Y, fingers +Z): a left thumb on -X, a right one on +X, the index beside it.
        static void AssertThumbSides(EmberdeepInteractionDemo demo)
        {
            demo.LeftHand.Draw(EmberdeepHandPoseKind.Free,0);demo.RightHand.Draw(EmberdeepHandPoseKind.Free,0);
            Assert.Less(demo.LeftHand.IndexPad.x,0);Assert.Greater(demo.RightHand.IndexPad.x,0);
            if(demo.LeftHand is EmberdeepGhostHand l && demo.RightHand is EmberdeepGhostHand r)
            {
                var thumb=Oculus.Interaction.Input.HandJointId.HandThumbTip;
                Assert.Less(l.Root.InverseTransformPoint(l.Joint(thumb).position).x,-.02f);Assert.Greater(r.Root.InverseTransformPoint(r.Joint(thumb).position).x,.02f);
            }
            else
            {
                Assert.Less(demo.LeftHand.Root.GetComponent<MeshFilter>().sharedMesh.bounds.center.x,-.01f);
                Assert.Greater(demo.RightHand.Root.GetComponent<MeshFilter>().sharedMesh.bounds.center.x,.01f);
            }
        }
        static void Capture(Camera camera,string name)
        {
            const string output="Logs/EmberdeepGhostHand";Directory.CreateDirectory(output);var active=RenderTexture.active;
            var target=new RenderTexture(900,700,24,RenderTextureFormat.ARGB32){antiAliasing=4};var texture=new Texture2D(900,700,TextureFormat.RGBA32,false);
            try{camera.targetTexture=target;camera.Render();RenderTexture.active=target;texture.ReadPixels(new Rect(0,0,900,700),0,0);texture.Apply();File.WriteAllBytes(output+"/"+name+".png",texture.EncodeToPNG());}
            finally{camera.targetTexture=null;RenderTexture.active=active;target.Release();Object.Destroy(target);Object.Destroy(texture);}
        }
        [Test] public void WindCoversPlayerForegroundAndForestWithoutIncreasingRibbonSize()
        {
            var root=new GameObject("Wind coverage test");var view=new GameObject("View");var camera=view.AddComponent<Camera>();camera.transform.position=new Vector3(0,8,-4);
            try
            {
                var fx=new GameObject("FX").AddComponent<EmberdeepEnvironmentVfx>();fx.Initialize(root.transform);fx.Tick(.1f,true,camera);
                Assert.Less(fx.LocalBounds.min.z,-1.5f);Assert.Greater(fx.LocalBounds.max.z,10);
                Assert.LessOrEqual(fx.TriangleCount,EmberdeepEnvironmentVfx.MaximumTriangles);
                var vertices=fx.EffectMesh.vertices;int windStart=7*4+EmberdeepEnvironmentVfx.DustCount*4;
                Assert.AreEqual(.054f,Vector3.Distance(vertices[windStart+5*4],vertices[windStart+5*4+1]),.0001f);
            }
            finally{Object.DestroyImmediate(root);Object.DestroyImmediate(view);}
        }
        [Test] public void PalmAimMotesAreBoundedVisualOnlyAndCanHideImmediately()
        {
            var root=new GameObject("Aim feedback");var view=new GameObject("View");var camera=view.AddComponent<Camera>();
            try
            {
                var fx=root.AddComponent<EmberdeepPalmAimVfx>();fx.Show(true,new Vector3(0,.4f,0),Vector3.forward,camera,true,.02f);
                Assert.True(root.GetComponent<Renderer>().enabled);Assert.AreEqual(72,root.GetComponent<MeshFilter>().sharedMesh.vertexCount);
                Assert.Zero(root.GetComponentsInChildren<Collider>().Length);fx.Hide();Assert.False(root.GetComponent<Renderer>().enabled);
            }
            finally{Object.DestroyImmediate(root);Object.DestroyImmediate(view);}
        }
    }
}
#endif
