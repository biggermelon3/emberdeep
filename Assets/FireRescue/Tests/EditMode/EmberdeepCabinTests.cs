using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace FireRescue.Tests
{
    // Owner item 5 (2026-12-06): cabins at .7 of the kit's size and turnable. A cabin tile's facing is its tile's Yaw, a cabin
    // spot's is CabinSpotYaws; both reach the run (FireRun.Prop.Yaw), the game's model (FireDiorama.CreateCabin) and the
    // gym's preview, and nothing in the sim reads them. The gym's turn edits are in EmberdeepLevelGymTests.
    public sealed class EmberdeepCabinTests
    {
        readonly List<Object> made=new List<Object>();
        [TearDown] public void Clean(){foreach(var o in made)if(o)Object.DestroyImmediate(o);made.Clear();}
        EmberdeepLevelAsset Copy(string id){var a=Object.Instantiate(EmberdeepLevelTools.Order.Levels.First(l=>l.Id==id));made.Add(a);return a;}
        // HAYFIELD has one cabin tile; a spot is added on its border lawn, clear of trunks.
        EmberdeepLevelAsset TwoCabins(out EmberdeepGymEdit.GymCabin tile,out EmberdeepGymEdit.GymCabin spot)
        {
            var a=Copy("hayfield");a.CabinSpots.Add(new Vector2(-3.5f,2.4f));a.Invalidate();
            var cabins=EmberdeepGymEdit.Cabins(a);Assert.AreEqual(2,cabins.Count);
            tile=cabins[0];spot=cabins[1];Assert.False(tile.Spot);Assert.True(spot.Spot);
            return a;
        }

        [Test] public void ShippedCabinsKeepTheKitsFacingAndFacingIsLooksOnly()
        {
            int cabins=0;
            foreach(var a in EmberdeepLevelTools.Order.Levels)
            {
                var level=a.ToLevel();Assert.AreEqual(level.Cabins.Length,level.CabinYaws.Length,a.NameEn);
                foreach(float yaw in level.CabinYaws){Assert.AreEqual(0,yaw,a.NameEn+": today's facing");cabins++;}
                Assert.True(a.CabinSpotYaws.Count<=a.CabinSpots.Count,a.NameEn);
            }
            Assert.AreEqual(6,cabins,"HAYFIELD, WINDY RIDGE, STORM VALE, EMBERDEEP's two and STONE FORD's cabin spot (cs:457)");
            var copy=TwoCabins(out var tile,out var spot);string fingerprint=copy.Fingerprint();
            var before=EmberdeepLevelTools.BuildRun(copy).Props.Select(p=>p.Position).ToArray();
            Assert.True(EmberdeepGymEdit.SetCabinYaw(copy,tile,120));Assert.True(EmberdeepGymEdit.SetCabinYaw(copy,spot,210));
            Assert.AreEqual(fingerprint,copy.Fingerprint(),"the parity fingerprint leaves the facing out");
            CollectionAssert.AreEqual(before,EmberdeepLevelTools.BuildRun(copy).Props.Select(p=>p.Position).ToArray(),"the sim's cabins stand where they stood");
        }

        [Test] public void FacingRoundTripsThroughTheAssetFileTheLevelAndTheRun()
        {
            const string path="Assets/FireRescue/Tests/EditMode/EmberdeepCabinTestTemp.asset";
            var a=TwoCabins(out var tile,out var spot);
            EmberdeepGymEdit.SetCabinYaw(a,tile,120);EmberdeepGymEdit.SetCabinYaw(a,spot,-30);
            Assert.AreEqual(120,EmberdeepGymEdit.YawOf(a,tile));Assert.AreEqual(330,EmberdeepGymEdit.YawOf(a,spot),"kept in 0..360");
            CollectionAssert.AreEqual(new[]{120f,330f},a.ToLevel().CabinYaws);
            var run=EmberdeepLevelTools.BuildRun(a);
            CollectionAssert.AreEqual(new[]{120f,330f},run.Props.Where(p=>p.Kind==FirePropKind.Cabin).Select(p=>p.Yaw).ToArray());
            // Saved and read back from disk.
            var saved=Object.Instantiate(a);
            try
            {
                AssetDatabase.CreateAsset(saved,path);AssetDatabase.SaveAssetIfDirty(saved);
                string yaml=System.IO.File.ReadAllText(path);
                StringAssert.Contains("Yaw: 120",yaml);StringAssert.Contains("CabinSpotYaws:\n  - 330",yaml.Replace("\r\n","\n"));
                Resources.UnloadAsset(saved);
                var back=AssetDatabase.LoadAssetAtPath<EmberdeepLevelAsset>(path);Assert.NotNull(back);
                CollectionAssert.AreEqual(new[]{120f,330f},back.ToLevel().CabinYaws);
            }
            finally{AssetDatabase.DeleteAsset(path);}
        }

        [Test] public void TheGameBuildsTheKitCabinSmallerAndTurned()
        {
            var art=EmberdeepArtLibrary.Load();Assert.NotNull(art);
            var parent=new GameObject("cabin test").transform;made.Add(parent.gameObject);
            var full=art.Create("Cabin",parent,Vector3.zero);
            var cabin=FireDiorama.CreateCabin(art,parent,120);
            Assert.AreEqual(Vector3.one*.7f,cabin.localScale);Assert.AreEqual(.7f,FireDiorama.CabinScale);
            Assert.Less(Quaternion.Angle(Quaternion.Euler(0,120,0),cabin.localRotation),.01f);
            Bounds Of(Transform t){var b=new Bounds(t.position,Vector3.zero);foreach(var r in t.GetComponentsInChildren<Renderer>())b.Encapsulate(r.bounds);return b;}
            var big=Of(full);var small=Of(cabin);
            Assert.AreEqual(big.size.y*.7f,small.size.y,.01f,"30% smaller");
            Assert.Greater(FireDiorama.CabinLabelY,small.max.y,"the PROTECT label clears the smaller roof");
            Assert.That(FireDiorama.CabinBarY,Is.InRange(small.max.y*.75f,small.max.y),"the safety bar sits at the roof, as at full size");
            Assert.That(FireDiorama.CabinBarWidth,Is.InRange(.55f,.8f),"narrower with the roof, still readable");
            Assert.IsNull(FireDiorama.CreateCabin(null,parent,0),"no kit: the legacy primitive cabin");
        }

        [Test] public void TheGymPreviewShowsEachCabinAtItsFacing()
        {
            var a=TwoCabins(out var tile,out var spot);EmberdeepGymEdit.SetCabinYaw(a,tile,60);EmberdeepGymEdit.SetCabinYaw(a,spot,270);
            bool open=EmberdeepGymPreview.SceneOpen;
            var scene=open?default:EditorSceneManager.OpenScene(EmberdeepGymPreview.ScenePath,OpenSceneMode.Additive);
            var preview=new EmberdeepGymPreview();
            try
            {
                Assert.True(preview.Build(a,EmberdeepLevels.IndexOf("hayfield")),preview.Error);
                var root=EmberdeepGymPreview.FindRoot();
                var built=Enumerable.Range(0,root.childCount).Select(root.GetChild).First(t=>t.name.StartsWith("Board preview"));
                var cabins=built.Find("Cabins");Assert.NotNull(cabins);
                Assert.AreEqual(2,cabins.childCount);
                var yaws=new[]{60f,270f};
                for(int i=0;i<2;i++)
                {
                    var model=cabins.GetChild(i).GetChild(0);
                    Assert.AreEqual(Vector3.one*FireDiorama.CabinScale,model.localScale,model.name);
                    Assert.Less(Quaternion.Angle(Quaternion.Euler(0,yaws[i],0),model.localRotation),.01f,model.name);
                }
                // A turn rebuilds the cabins (the preview keys them on the facing).
                EmberdeepGymEdit.SetCabinYaw(a,tile,180);Assert.True(preview.Build(a,EmberdeepLevels.IndexOf("hayfield")));
                Assert.Less(Quaternion.Angle(Quaternion.Euler(0,180,0),cabins.GetChild(0).GetChild(0).localRotation),.01f);
            }
            finally{preview.Dispose();if(!open)EditorSceneManager.CloseScene(scene,true);}
        }
    }
}
