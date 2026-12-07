using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace FireRescue.Tests
{
    // Item 4 (owner 2026-12-06): the fireground grows each tree as its look (EmberdeepTreeLook, FireRun.TreeLooks), and what
    // stands on a tree's height measures the tree that was built: the readout's pins (EmberdeepTreeReadout tops), goddess
    // water's bodies (EmberdeepPalmAim), the crown's pigment block, and the tower pins over the crowns. The rules themselves are
    // EmberdeepTreeLookTests (EditMode).
    public sealed class EmberdeepTreeLookPlayTests
    {
        bool off;
        [SetUp] public void LooksOn(){off=EmberdeepTreeLook.Off;EmberdeepTreeLook.Off=false;}
        [TearDown] public void Restore()=>EmberdeepTreeLook.Off=off;

        [UnityTest] public IEnumerator TheFiregroundGrowsEachTreesLook([Values(3,9)] int stage)
        {
            EmberdeepSession.NewExpedition();var run=EmberdeepSession.Run;
            typeof(FireRun).GetProperty("Stage").SetValue(run,stage);Assert.IsTrue(run.StartStage(true));
            yield return SceneManager.LoadSceneAsync(EmberdeepSession.FireScene);yield return null;yield return null;
            var game=Object.FindFirstObjectByType<FireRescueGame>();Assert.NotNull(game);Assert.AreSame(run,game.Run);
            game.SendMessage("OnApplicationFocus",true);
            for(int f=0;f<10;f++)yield return null;
            var forest=game.Arena.Find("Incident forest");Assert.NotNull(forest);
            var readout=game.TreeReadout;Assert.AreEqual(run.Trees.Length,readout.Count);
            var shapes=game.PalmAim;Assert.AreEqual(run.Trees.Length,shapes.Count);
            var block=new MaterialPropertyBlock();
            for(int i=0;i<run.Trees.Length;i++)
            {
                var look=run.TreeLook(i);var root=forest.Find("Tree "+i);Assert.NotNull(root,"tree "+i);
                Assert.AreEqual(look.Top,readout.TopOf(i),.01f,$"tree {i} ({look.Kind.Name}): its pin stands on its own crown");
                var v=EmberdeepTreeLook.Volume(look);
                Assert.True(shapes[i].Measured);Assert.AreEqual(v.Top,shapes[i].Top,.01f,$"tree {i}: water crosses its own crown");
                Assert.AreEqual(v.CrownRadius,shapes[i].CrownRadius,.01f);Assert.AreEqual(v.CrownLow,shapes[i].CrownLow,.01f);
                var crown=EmberdeepTreeLook.Crown(root);Assert.NotNull(crown,"tree "+i+" has the kit's crown");
                Assert.That(crown.GetComponent<MeshFilter>().sharedMesh.name,Does.StartWith("Canopy"));
                for(int m=0;m<crown.sharedMaterials.Length;m++)
                {
                    crown.GetPropertyBlock(block,m);var kit=crown.sharedMaterials[m].GetColor(EmberdeepTreeLook.BaseColorId);
                    Assert.AreEqual(kit.g*look.Tint.g,block.GetColor(EmberdeepTreeLook.BaseColorId).g,.002f,$"tree {i} crown slot {m}: the look's pigment");
                }
            }
            // A tower's pin stands over the crowns round its tile.
            for(int s=0;s<run.Spots.Length;s++)
            {
                var spot=run.Spots[s];float y=readout.TowerPinY(game.Arena,spot);
                Assert.GreaterOrEqual(y,spot.y+EmberdeepTreeReadout.TowerPinHeight-1e-4f);
                for(int i=0;i<run.Trees.Length;i++)
                {
                    var p=run.Trees[i].Position;float dx=p.x-spot.x,dz=p.z-spot.z;
                    if(dx*dx+dz*dz<EmberdeepTreeReadout.NearCrowns*EmberdeepTreeReadout.NearCrowns)
                        Assert.GreaterOrEqual(y,p.y-FireRun.TrunkColumn+run.TreeLook(i).Top+EmberdeepTreeReadout.TowerPinOver-.01f,$"spot {s} over tree {i}");
                }
            }
            game.ReturnToMenu();float until=Time.realtimeSinceStartup+.3f;while(Time.realtimeSinceStartup<until)yield return null;
        }
    }
}
