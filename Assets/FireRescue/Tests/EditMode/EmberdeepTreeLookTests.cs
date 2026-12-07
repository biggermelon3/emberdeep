using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace FireRescue.Tests
{
    // Item 4 (owner 2026-12-06): the field trees' looks (EmberdeepTreeLook, laid out by FireRun.TreeLooks) and what follows a
    // tree's height. The fireground's own build is EmberdeepTreeLookPlayTests.
    public sealed class EmberdeepTreeLookTests
    {
        bool off;
        [SetUp] public void LooksOn(){off=EmberdeepTreeLook.Off;EmberdeepTreeLook.Off=false;}
        [TearDown] public void Restore()=>EmberdeepTreeLook.Off=off;
        static FireRun Run(int stage)=>EmberdeepLevelBot.Load(stage,EmberdeepLevels.For(stage));
        static IEnumerable<int> Stages=>Enumerable.Range(0,EmberdeepLevels.Count);
        static bool Neighbours(FireRun.Tree a,FireRun.Tree b)
        {
            float dx=a.Position.x-b.Position.x,dz=a.Position.z-b.Position.z;
            return dx*dx+dz*dz<EmberdeepTreeLook.NeighbourReach*EmberdeepTreeLook.NeighbourReach;
        }

        [Test] public void ALevelAlwaysGrowsTheSameTrees()
        {
            foreach(int stage in Stages)
            {
                var a=Run(stage).TreeLooks;var b=Run(stage).TreeLooks;
                var moved=EmberdeepLevelBot.Load((stage+3)%EmberdeepLevels.Count,EmberdeepLevels.For(stage)).TreeLooks; // the same map in another slot
                Assert.AreEqual(a.Length,b.Length);Assert.AreEqual(a.Length,moved.Length);
                for(int i=0;i<a.Length;i++)
                {
                    Assert.AreEqual(a[i].Variant,b[i].Variant);Assert.AreEqual(a[i].Top,b[i].Top);Assert.AreEqual(a[i].Yaw,b[i].Yaw);Assert.AreEqual(a[i].Tint,b[i].Tint);
                    Assert.AreEqual(a[i].Variant,moved[i].Variant,$"stage {stage} tree {i}: keyed on the level, not its slot");Assert.AreEqual(a[i].Top,moved[i].Top);
                }
            }
        }

        [Test] public void EveryLevelMixesVariantsAndHeights()
        {
            var used=new HashSet<int>();
            foreach(int stage in Stages)
            {
                var run=Run(stage);var looks=run.TreeLooks;Assert.AreEqual(run.Trees.Length,looks.Length);
                int variants=looks.Select(l=>l.Variant).Distinct().Count();used.UnionWith(looks.Select(l=>l.Variant));
                Assert.GreaterOrEqual(variants,Mathf.Min(looks.Length,looks.Length>=8?5:looks.Length>=5?3:2),$"stage {stage} ({run.Level.Id}): {variants} variants on {looks.Length} trees");
                if(looks.Length>=8)
                {
                    float low=looks.Min(l=>l.Top),high=looks.Max(l=>l.Top);
                    Assert.GreaterOrEqual(high/low,1.35f,$"stage {stage}: crown tops {low:0.00}-{high:0.00}");
                }
                for(int i=0;i<looks.Length;i++)Assert.AreEqual(looks[i].Height,run.Trees[i].Height,1e-6f,"the sim's height is the look's");
            }
            Assert.AreEqual(EmberdeepTreeLook.Variants.Length,used.Count,"every variant grows somewhere");
        }

        [Test] public void HeightsStayInRangeAndUnderTheSeatsSightLine()
        {
            float sum=0;int count=0;
            foreach(int stage in Stages)
            {
                var run=Run(stage);
                for(int i=0;i<run.Trees.Length;i++)
                {
                    var look=run.TreeLook(i);var p=run.Trees[i].Position;float lift=p.y-FireRun.TrunkColumn;
                    Assert.GreaterOrEqual(look.Height,EmberdeepTreeLook.MinHeight-1e-4f,$"stage {stage} tree {i}");
                    Assert.LessOrEqual(look.Height,EmberdeepTreeLook.MaxHeight+1e-4f,$"stage {stage} tree {i}");
                    Assert.AreEqual(look.Top,look.Height*EmberdeepTreeLook.TypicalTop,1e-4f);
                    Assert.LessOrEqual(lift+look.Top,Mathf.Max(EmberdeepTreeLook.SightTop(p),lift+EmberdeepTreeLook.MinHeight*EmberdeepTreeLook.TypicalTop)+1e-4f,$"stage {stage} tree {i}: over the strip's sight line");
                    sum+=look.Height;count++;
                }
            }
            Assert.AreEqual(1,sum/count,.1f,"on average about the 2026-12-05 tree");
        }

        // A tree between the seat and a cabin stays under the line to the cabin's health bar (down to the height floor).
        [Test] public void CabinsStayInViewFromTheSeat()
        {
            int guarded=0,cabins=0;
            foreach(int stage in Stages)
            {
                var run=Run(stage);var grounds=run.CabinGrounds();cabins+=grounds.Length;
                for(int i=0;i<run.Trees.Length;i++)
                {
                    var look=run.TreeLook(i);var p=run.Trees[i].Position;float lift=p.y-FireRun.TrunkColumn;
                    float ceiling=EmberdeepTreeLook.CabinCeiling(p,EmberdeepTreeLook.Volume(look).CrownRadius,grounds)-lift;
                    if(float.IsPositiveInfinity(ceiling))continue;guarded++;
                    Assert.LessOrEqual(look.Top,Mathf.Max(ceiling,EmberdeepTreeLook.MinHeight*EmberdeepTreeLook.TypicalTop)+1e-4f,$"stage {stage} tree {i} ({look.Kind.Name}) hides a cabin");
                }
            }
            Assert.Greater(cabins,0);Assert.Greater(guarded,0,"some trees stand in front of a cabin");
        }

        // Hex neighbours never share a variant; most also differ in height by MinStep or more.
        [Test] public void NeighboursDiffer()
        {
            int pairs=0,apart=0;
            foreach(int stage in Stages)
            {
                var run=Run(stage);var looks=run.TreeLooks;
                for(int i=0;i<looks.Length;i++)for(int j=i+1;j<looks.Length;j++)
                {
                    if(!Neighbours(run.Trees[i],run.Trees[j]))continue;pairs++;
                    Assert.AreNotEqual(looks[i].Variant,looks[j].Variant,$"stage {stage}: trees {i} and {j} are neighbours");
                    if(Mathf.Abs(looks[i].Top-looks[j].Top)>=EmberdeepTreeLook.MinStep-1e-4f)apart++;
                }
            }
            Assert.Greater(pairs,50);
            Assert.GreaterOrEqual(apart,pairs*.85f,$"{apart}/{pairs} neighbour pairs differ in height");
        }

        // The look's numbers are the art's: the kit's meshes, and the crown the views measure (EmberdeepPalmAim.Build) and
        // the readout pins stand on (EmberdeepTreeReadout tops) are Volume's and Top.
        [Test] public void KitShapesMatchTheArt()
        {
            var art=EmberdeepArtLibrary.Load();Assert.NotNull(art);
            foreach(var kit in EmberdeepTreeLook.Kits)
            {
                var prefab=art.Find(kit.Id);Assert.NotNull(prefab,kit.Id);
                var crown=prefab.GetComponentsInChildren<MeshFilter>().First(f=>f.name.StartsWith("Canopy")).sharedMesh.bounds;
                var trunk=prefab.GetComponentsInChildren<MeshFilter>().First(f=>f.name.StartsWith("Trunk")).sharedMesh.bounds;
                Assert.AreEqual(0,Vector3.Distance(kit.CrownMin,crown.min),2e-3f,kit.Id+" crown min");
                Assert.AreEqual(0,Vector3.Distance(kit.CrownMax,crown.max),2e-3f,kit.Id+" crown max");
                Assert.AreEqual(0,Vector3.Distance(kit.TrunkMin,trunk.min),2e-3f,kit.Id+" trunk min");
                Assert.AreEqual(0,Vector3.Distance(kit.TrunkMax,trunk.max),2e-3f,kit.Id+" trunk max");
            }
        }
        [Test] public void TheBuiltTreeIsTheLook()
        {
            var art=EmberdeepArtLibrary.Load();var arena=new GameObject("Tree look arena").transform;arena.localScale=Vector3.one*FireMiniature.Scale;
            try
            {
                var looks=new List<EmberdeepTreeLook.Look>();var roots=new List<Transform>();
                foreach(int stage in new[]{4,5,9})looks.AddRange(Run(stage).TreeLooks);
                for(int i=0;i<looks.Count;i++)
                {
                    var root=new GameObject("Tree "+i).transform;root.SetParent(arena,false);root.localPosition=new Vector3(i*3,.2f,4);
                    var model=art.Create(looks[i].Model,root,Vector3.zero);EmberdeepTreeLook.Apply(model,looks[i]);roots.Add(root);
                    Assert.NotNull(EmberdeepTreeLook.Crown(model),"the kit tree has a crown");
                    var below=model.GetComponentsInChildren<MeshFilter>().First(f=>f.name.StartsWith("Trunk"));
                    var trunkTop=root.InverseTransformPoint(below.transform.TransformPoint(new Vector3(0,below.sharedMesh.bounds.max.y,0))).y;
                    Assert.Less(trunkTop,looks[i].Top-.1f,$"look {i} ({looks[i].Kind.Name}): the trunk stays inside its crown");
                }
                var shapes=new EmberdeepPalmAim();shapes.Build(arena,roots);
                var readout=new GameObject("Readout").AddComponent<EmberdeepTreeReadout>(); // edit mode: no Awake, Build only measures
                readout.Build(null,roots.ToArray(),null);
                for(int i=0;i<looks.Count;i++)
                {
                    var v=EmberdeepTreeLook.Volume(looks[i]);
                    Assert.AreEqual(v.Top,shapes[i].Top,2e-3f,$"look {i} crown top");Assert.AreEqual(v.CrownLow,shapes[i].CrownLow,2e-3f,$"look {i} crown low");
                    Assert.AreEqual(v.CrownRadius,shapes[i].CrownRadius,2e-3f,$"look {i} crown radius");
                    Assert.AreEqual(looks[i].Top,v.Top,2e-3f,$"look {i}: Top is the crown's top");
                    Assert.AreEqual(looks[i].Top,readout.TopOf(i),2e-3f,$"look {i}: the pin stands on the actual crown");
                }
                Object.DestroyImmediate(readout.gameObject);
            }
            finally{Object.DestroyImmediate(arena.gameObject);}
        }
        // The crown pigment rides on the tree's block per crown material: the kit's own colours x the look's tint.
        [Test] public void CrownTintKeepsTheKitsTwoTones()
        {
            var art=EmberdeepArtLibrary.Load();var root=new GameObject("Tree").transform;
            try
            {
                var look=Run(5).TreeLooks.First(l=>l.Kind.Tint!=Color.white);
                var model=art.Create(look.Model,root,Vector3.zero);EmberdeepTreeLook.Apply(model,look);
                var crown=EmberdeepTreeLook.Crown(model);var colors=EmberdeepTreeLook.CrownColors(crown,look);
                Assert.AreEqual(crown.sharedMaterials.Length,colors.Length);Assert.GreaterOrEqual(colors.Length,2);
                var block=new MaterialPropertyBlock();block.SetFloat("_Heat",.5f);EmberdeepTreeLook.TintCrown(crown,block,colors);
                for(int m=0;m<colors.Length;m++)
                {
                    var c=crown.sharedMaterials[m].GetColor("_BaseColor");var read=new MaterialPropertyBlock();crown.GetPropertyBlock(read,m);
                    Assert.AreEqual(c.g*look.Tint.g,read.GetColor("_BaseColor").g,1e-3f);Assert.AreEqual(.5f,read.GetFloat("_Heat"),1e-6f,"the state rides along");
                }
                Assert.AreNotEqual(colors[0],colors[1],"two tones kept");
            }
            finally{Object.DestroyImmediate(root.gameObject);}
        }

        // A/B switch for captures and the bot: the 2026-12-05 trees exactly.
        [Test] public void OffGrowsTheOldTrees()
        {
            EmberdeepTreeLook.Off=true;var run=Run(5);
            for(int i=0;i<run.Trees.Length;i++)
            {
                var l=run.TreeLook(i);
                Assert.AreEqual(i%3==1?"Broadleaf":"Cedar",l.Model);Assert.AreEqual(1+(i%4)*.08f,l.Scale,1e-6f);Assert.AreEqual(i*137.5f,l.Yaw,1e-4f);
                Assert.AreEqual(Color.white,l.Tint);Assert.AreEqual(1,run.Trees[i].Height,"the old column and flames");
                Assert.AreEqual(1,l.Kind.CrownWidth);Assert.AreEqual(1,l.Kind.CrownHeight);Assert.AreEqual(0,l.Kind.Raise);
            }
        }

        // Follow-up (coordinator 2026-12-06): the pause token on the plinth's front corner keeps clear of every tree's box, flat
        // and tilted (EmberdeepHeadsetTest2PlayTests.PauseTokenSitsOnThePlinthWithoutClipping meets boxes).
        [Test] public void ThePauseTokenStaysClearOfEveryTree()
        {
            foreach(int stage in Stages)
            {
                var run=Run(stage);
                for(int i=0;i<run.Trees.Length;i++)Assert.True(EmberdeepTreeLook.ClearOfToken(run.Trees[i].Position,run.TreeLook(i)),$"stage {stage} tree {i} ({run.TreeLook(i).Kind.Name}) meets the token");
            }
            // The 12-05 failure: WINDY RIDGE's front-left corner tree as a big old oak turned 45 deg meets the token on the tilted board.
            var oak=new EmberdeepTreeLook.Look{Variant=4,Scale=1.23f,Yaw=45,Tint=Color.white};
            Assert.False(EmberdeepTreeLook.ClearOfToken(new Vector3(-EmberdeepBoardLayout.ColumnSpacing*3.5f,FireRun.TrunkColumn,EmberdeepBoardLayout.FrontRowZ),oak));
        }
        // Par re-measure (2026-12-06): each hand pin still lands on exactly one tree of its level and grows its look there, so a
        // level edit that moves the tile can't silently drop it (the level's par was measured with it).
        [Test] public void EveryPinGrowsItsLookOnItsLevel()
        {
            Assert.IsNotEmpty(EmberdeepTreeLook.Pins);
            foreach(var pin in EmberdeepTreeLook.Pins)
            {
                int stage=Stages.Where(s=>EmberdeepLevels.For(s).Id==pin.Id).DefaultIfEmpty(-1).First();
                Assert.GreaterOrEqual(stage,0,pin.Id+" is in the campaign");
                var run=Run(stage);
                var hits=Enumerable.Range(0,run.Trees.Length).Where(i=>Mathf.Abs(run.Trees[i].Position.x-pin.X)<.1f && Mathf.Abs(run.Trees[i].Position.z-pin.Z)<.1f).ToArray();
                Assert.AreEqual(1,hits.Length,$"{pin.Id} ({pin.X}, {pin.Z}): one tree there");
                Assert.AreEqual(pin.Variant,run.TreeLook(hits[0]).Variant,$"{pin.Id} tree {hits[0]} grows its pinned look");
            }
        }
        // PartBox is a renderer's bounds: the kit tree built in an arena pitched like the default board (and flat).
        [Test] public void TreeBoxesAreTheRenderersBounds([Values(0f,30f)] float tilt)
        {
            var art=EmberdeepArtLibrary.Load();var arena=new GameObject("Tree box arena").transform;
            arena.SetPositionAndRotation(new Vector3(.3f,.8f,.2f),Quaternion.Euler(-tilt,0,0));arena.localScale=Vector3.one*FireMiniature.Scale;
            try
            {
                var looks=Run(9).TreeLooks;
                for(int i=0;i<looks.Length;i++)
                {
                    var at=new Vector3(i*.9f-8,.15f,3+(i%3));var root=new GameObject("Tree "+i).transform;root.SetParent(arena,false);root.localPosition=at;
                    var model=art.Create(looks[i].Model,root,Vector3.zero);EmberdeepTreeLook.Apply(model,looks[i]);
                    foreach(var r in model.GetComponentsInChildren<Renderer>())
                    {
                        bool crown=r==EmberdeepTreeLook.Crown(model);var box=EmberdeepTreeLook.PartBox(at,looks[i],crown,tilt);
                        var want=new Bounds(arena.position+box.center*FireMiniature.Scale,box.size*FireMiniature.Scale);
                        Assert.AreEqual(0,Vector3.Distance(want.min,r.bounds.min),1e-4f,$"tree {i} {(crown?"crown":"trunk")} min");
                        Assert.AreEqual(0,Vector3.Distance(want.max,r.bounds.max),1e-4f,$"tree {i} {(crown?"crown":"trunk")} max");
                    }
                }
            }
            finally{Object.DestroyImmediate(arena.gameObject);}
        }

        // ---- Height consumers --------------------------------------------------------------------------------------------
        // The fire climbs its own tree: the flames' foot (and the bough tongues, smoke and embers over it) x Height.
        [Test] public void TheFlamesFollowTheTree()
        {
            var plain=new FireRun.Tree{Position=new Vector3(1,.9f,4)};var tall=new FireRun.Tree{Position=new Vector3(1,.9f,4),Height=1.3f};
            Assert.AreEqual(plain.Position.y-.4f,FireRescueVfx.FlameFoot(plain).y,1e-5f,"Height 1: as before (.3 over the ground)");
            Assert.AreEqual(.2f+.3f*1.3f,FireRescueVfx.FlameFoot(tall).y,1e-5f);Assert.AreEqual(1.3f,FireRescueVfx.FlameScale(tall),1e-6f);
        }
        // The splash column (LoopSpec §3.2) runs from the ground to the tree's own crown height: today's 1.9 x Height.
        [Test] public void TheSplashColumnFollowsTheTree()
        {
            var plain=new FireRun.Tree{Position=new Vector3(1,.7f,4)};
            Assert.AreEqual(new Vector3(1,.7f+FireRun.CrownColumn,4),FireRun.ColumnPoint(plain,new Vector3(1,9,4)),"Height 1: as before");
            var tall=new FireRun.Tree{Position=new Vector3(1,.7f,4),Height=1.3f};var low=new FireRun.Tree{Position=new Vector3(1,.7f,4),Height=.8f};
            float column=FireRun.TrunkColumn+FireRun.CrownColumn;
            Assert.AreEqual(column*1.3f,FireRun.ColumnPoint(tall,new Vector3(1,9,4)).y,1e-5f);
            Assert.AreEqual(column*.8f,FireRun.ColumnPoint(low,new Vector3(1,9,4)).y,1e-5f);
            var high=new Vector3(1.2f,column*1.3f,4);
            Assert.True(FireRun.WaterReaches(tall,high,.5f,true),"water high in a tall crown counts");
            Assert.False(FireRun.WaterReaches(low,high,.5f,true),"the same water passes over a short one");
            Assert.True(FireRun.WaterReaches(low,new Vector3(1.4f,0,4),.5f,true),"the root still counts");
        }
        // Goddess water flies through the crowns it crosses (WaterJet bodies). From the level bot (no views) the body is the
        // look's crown: water at a tall tree's crown height crosses it and flies over a young one.
        [Test] public void WaterCrossesATallCrownAndClearsAYoungOne()
        {
            var tallLook=new EmberdeepTreeLook.Look();var youngLook=tallLook;
            var looks=Stages.SelectMany(s=>Run(s).TreeLooks).ToArray();
            tallLook=looks.OrderByDescending(l=>l.Top).First();youngLook=looks.OrderBy(l=>l.Top).First();
            Assert.Greater(tallLook.Top-youngLook.Top,1f);
            var tree=new FireRun.Tree{Position=new Vector3(0,.7f,4),State=TreeState.Burning,Heat=50};
            var tall=EmberdeepPalmAim.TreeBody(tree,EmberdeepTreeLook.Volume(tallLook));var young=EmberdeepPalmAim.TreeBody(tree,EmberdeepTreeLook.Volume(youngLook));
            var from=new Vector3(-3,youngLook.Top+EmberdeepPalmAim.FireTop+.15f,4);var d=new Vector3(6,0,0); // a level flight over the young flames, through the tall crown
            Assert.True(WaterJet.Enter(from,d,1,tall,out _),"crosses the tall crown");
            Assert.False(WaterJet.Enter(from,d,1,young,out _),"clears the young tree and its flames");
        }
        // The bot's bodies (EmberdeepPalmAim.Fill with no views) are the looks' crowns, as the fireground measures them.
        [Test] public void TheBotFliesThroughTheLooks()
        {
            var run=Run(9);var bodies=EmberdeepPalmAim.Fill(null,run,null);
            for(int i=0;i<run.Trees.Length;i++)
            {
                var v=EmberdeepTreeLook.Volume(run.TreeLook(i));bool burning=run.Trees[i].State==TreeState.Burning;
                Assert.AreEqual(v.Top+(burning?EmberdeepPalmAim.FireTop:0),bodies[i].ShellTop,1e-5f,"tree "+i);
                Assert.AreEqual(v.CrownRadius,bodies[i].ShellRadius,1e-5f);Assert.AreEqual(v.CrownLow,bodies[i].ShellLow,1e-5f);
            }
        }
    }
}
