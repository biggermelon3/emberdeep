using NUnit.Framework;
using UnityEngine;

namespace FireRescue.Tests
{
    // Playtest 2026-11-22 "roots count" (workstream AIM): palm water reached only ~.43 from the trunk at ground level (the
    // .7-up point against MagicRadius .82), so goddess water counts along the tree's column. The snap-assist cases that lived
    // here (a saved tree taking the root aim, the arc aimed at the root) went with the assist on 2026-12-03: the palm ray now
    // always lands on the board and the stream waters what it flies through (EmberdeepPalmAimTests).
    public sealed class EmberdeepPalmAimRootTests
    {
        const float Radius=.82f;

        [Test] public void PalmWaterCountsAlongTheTrunkColumnOtherWaterAtThePoint()
        {
            var tree=new FireRun.Tree{Position=new Vector3(1,.7f,4),State=TreeState.Burning,Heat=10};
            var ground=new Vector3(1.6f,0,4); // .6 from the trunk on the board
            Assert.False(FireRun.WaterReaches(tree,ground,Radius),"the .7 point: a ground splash .6 out is .92 away");
            Assert.True(FireRun.WaterReaches(tree,ground,Radius,true),"the trunk column: .6");
            Assert.True(FireRun.WaterReaches(tree,new Vector3(1.8f,0,4),Radius,true));Assert.False(FireRun.WaterReaches(tree,new Vector3(1.83f,0,4),Radius,true));
            // The column runs from the ground up through the crown (CrownColumn over the .7 point) and clamps beyond both ends.
            Assert.AreEqual(new Vector3(1,.7f+FireRun.CrownColumn,4),FireRun.ColumnPoint(tree,new Vector3(1.3f,.7f+FireRun.CrownColumn+.3f,4.2f)));
            Assert.AreEqual(new Vector3(1,0,4),FireRun.ColumnPoint(tree,new Vector3(3,-2,9)));Assert.AreEqual(new Vector3(1,1.1f,4),FireRun.ColumnPoint(tree,new Vector3(0,1.1f,0)));
            // ApplyWater: the default (towers, plane, tools, spells) keeps the point; the goddess column call saves the tree.
            var run=new FireRun(true);run.StartStage();
            var burning=System.Array.Find(run.Trees,t=>t.State==TreeState.Burning);Assert.NotNull(burning,"a burning tree at the start");
            var at=burning.Position+new Vector3(.6f,-.7f,0);
            float heat=burning.Heat;run.ApplyWater(at,1,Radius);Assert.AreEqual(heat,burning.Heat,"point rule: out of reach");
            run.ApplyWater(at,1,Radius,1,true);Assert.Less(burning.Heat,heat,"column rule: the root splash counts");
        }
    }
}
