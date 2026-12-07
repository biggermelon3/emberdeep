using System.Collections;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace FireRescue.Tests
{
    // Owner item 5 (2026-12-06): the fireground builds each cabin from the kit at FireDiorama.CabinScale, turned to its level's
    // facing (FireRun.Prop.Yaw), while the safety bar and the PROTECT label stay square to the player. Plays a copy of HAYFIELD
    // whose cabin tile is turned 120° (the gym's Play this level path, FireRun.StartPlaytest) and writes a close look at it
    // to Logs/EmberdeepCabins/game-hayfield-cabin-120.png.
    public sealed class EmberdeepCabinPlayTests
    {
        [UnityTest] public IEnumerator TheFiregroundBuildsTheTurnedSmallerCabin()
        {
            var source=EmberdeepLevelOrder.Default.Levels.First(l=>l.Id=="hayfield");
            var copy=Object.Instantiate(source);
            try
            {
                int i=copy.Tiles.FindIndex(t=>t.Kind==HexTileKind.Cabin);var tile=copy.Tiles[i];tile.Yaw=120;copy.Tiles[i]=tile;
                EmberdeepSession.NewExpedition();var run=EmberdeepSession.Run;
                Assert.True(run.StartPlaytest(copy.ToLevel(),EmberdeepLevels.IndexOf("hayfield")));
                yield return SceneManager.LoadSceneAsync(EmberdeepSession.FireScene);yield return null;yield return null;
                var game=Object.FindFirstObjectByType<FireRescueGame>();Assert.NotNull(game);Assert.AreSame(run,game.Run);
                Assert.AreEqual(1,run.CabinsTotal);Assert.AreEqual(120,run.Props[0].Yaw);
                var root=game.Arena.GetComponentsInChildren<Transform>(true).First(t=>t.name=="Cabin 0");
                var model=root.GetComponentsInChildren<Transform>(true).First(t=>t.parent==root && t.name.StartsWith("EDV2_Cabin"));
                Assert.AreEqual(Vector3.one*FireDiorama.CabinScale,model.localScale);
                Assert.Less(Quaternion.Angle(Quaternion.Euler(0,120,0),model.localRotation),.01f,"the model turns");
                Assert.Less(Quaternion.Angle(Quaternion.identity,root.localRotation),.01f,"its root does not");
                var bar=root.Find("Cabin safety");Assert.NotNull(bar);
                Assert.AreEqual(FireDiorama.CabinBarY,bar.localPosition.y,1e-4f);Assert.Less(Quaternion.Angle(Quaternion.identity,bar.localRotation),.01f,"the bar faces the player");
                Assert.AreEqual(FireDiorama.CabinBarWidth,bar.localScale.x,1e-4f,"full health: the whole bar");
                var label=root.Find("Landmark label");if(label)Assert.AreEqual(FireDiorama.CabinLabelY,label.localPosition.y,1e-4f);
                // A close look at the cabin from above, on the seat's side.
                var camera=game.Player.ViewCamera;var at=model.position+Vector3.up*.05f;
                var rotation=camera.transform.rotation;var position=camera.transform.position;float fov=camera.fieldOfView;var prior=camera.targetTexture;var active=RenderTexture.active;
                var target=new RenderTexture(1000,800,24,RenderTextureFormat.ARGB32){antiAliasing=4};var texture=new Texture2D(1000,800,TextureFormat.RGBA32,false);
                try
                {
                    var eye=at+game.Arena.TransformDirection(new Vector3(0,.9f,-.3f)).normalized*.4f; // from above: tree crowns stand in front of it from the seat
                    camera.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(at-eye,Vector3.up));camera.fieldOfView=40;
                    camera.targetTexture=target;camera.Render();RenderTexture.active=target;texture.ReadPixels(new Rect(0,0,1000,800),0,0);texture.Apply();
                    Directory.CreateDirectory("Logs/EmberdeepCabins");File.WriteAllBytes("Logs/EmberdeepCabins/game-hayfield-cabin-120.png",texture.EncodeToPNG());
                }
                finally
                {
                    camera.transform.SetPositionAndRotation(position,rotation);camera.fieldOfView=fov;camera.targetTexture=prior;RenderTexture.active=active;
                    target.Release();Object.Destroy(target);Object.Destroy(texture);
                }
            }
            finally{Object.Destroy(copy);EmberdeepSession.NewExpedition();}
        }
    }
}
