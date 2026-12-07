using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace PhysicalAssembly.Tests
{
    public sealed class TwoHandGrabTests
    {
        GameObject root; WorkshopBootstrap workshop; DownhillSettings settings; GravityGarageLevelAsset course;
        DownhillController Level=>workshop.Downhill;
        AssemblyWorld World=>workshop.World;
        [UnitySetUp] public IEnumerator Setup()
        {
            var scene=SceneManager.GetSceneByName("Two hand grab fixture"); if(!scene.IsValid()) scene=SceneManager.CreateScene("Two hand grab fixture"); SceneManager.SetActiveScene(scene);
            settings=ScriptableObject.CreateInstance<DownhillSettings>(); settings.DesignerBuilder=true; settings.UseGravityGarage=true; settings.TransitionDuration=0; settings.CountdownStep=.01f; settings.GoDuration=.01f;
            course=ScriptableObject.CreateInstance<GravityGarageLevelAsset>(); course.parameters=GravityGarage25DParameters.UnityCalibrated(); settings.Level25D=course;
            root=new GameObject("Two hand test"); root.SetActive(false); workshop=root.AddComponent<WorkshopBootstrap>(); workshop.DownhillSettings=settings; root.SetActive(true); yield return null; DesignModeSession.SetEnabled(true);
        }
        [TearDown] public void Cleanup()
        {
            DesignModeSession.SetEnabled(false);
            if(workshop && Level) Level.RestoreBuildImmediately(); if(root) Object.DestroyImmediate(root);
            foreach(var part in Object.FindObjectsByType<AssemblyPart>(FindObjectsSortMode.None)) Object.DestroyImmediate(part.gameObject);
            foreach(var environment in Object.FindObjectsByType<WorkshopEnvironment>(FindObjectsSortMode.None)) Object.DestroyImmediate(environment.gameObject);
            Object.DestroyImmediate(settings); Object.DestroyImmediate(course);
        }

        AssemblyPart LooseBlock() => Level.Kit.First(p=>!DownhillParts.IsWheel(p.Kind) && p!=Level.Core && World.GetConnectedParts(p.InstanceId).Count==1);
        AssemblyPart LooseWheel() => Level.Kit.First(p=>DownhillParts.IsWheel(p.Kind) && World.GetConnectedParts(p.InstanceId).Count==1);
        static Pose Hand(AssemblyPart part,float side) => new(part.MainBody.Rigidbody.position+new Vector3(side,0,0),Quaternion.identity);
        static Pose Moved(Pose pose,Quaternion turn,Vector3 pivot,Vector3 offset) => new(pivot+turn*(pose.position-pivot)+offset,turn*pose.rotation);
        static IEnumerator Settle() { for(int i=0;i<4;i++) yield return new WaitForFixedUpdate(); }
        static void AssertPose(Pose expected,AssemblyPart part,float metres=.002f,float degrees=.5f)
        {
            var body=part.MainBody.Rigidbody;
            Assert.That(Vector3.Distance(expected.position,body.position),Is.LessThan(metres));
            Assert.That(Quaternion.Angle(expected.rotation,body.rotation),Is.LessThan(degrees));
        }

        [UnityTest] public IEnumerator BlockJoinsWithoutJumpAndTurnsAboutTheMidpoint() { yield return JoinAndTurn(LooseBlock()); }
        [UnityTest] public IEnumerator WheelJoinsWithoutJumpAndTurnsAboutTheMidpoint() { yield return JoinAndTurn(LooseWheel()); }
        IEnumerator JoinAndTurn(AssemblyPart part)
        {
            var left=Hand(part,-.15f); var right=Hand(part,.15f);
            Assert.IsTrue(World.TryGrab(0,part,left));
            Assert.IsTrue(World.TryGrab(1,part,right));
            Assert.IsTrue(World.IsTwoHanded(0)); Assert.IsTrue(World.IsAssisting(1));
            Assert.AreEqual(1,World.PairedHand(0)); Assert.AreEqual(0,World.PairedHand(1));
            Assert.AreSame(part,World.HeldPart(1)); CollectionAssert.AreEquivalent(World.HeldParts(0),World.HeldParts(1));
            var body=part.MainBody.Rigidbody; var start=new Pose(body.position,body.rotation);
            World.SetHoldPose(0,left); World.SetHoldPose(1,right); yield return Settle();
            AssertPose(start,part);

            // Lift clear of the kit, then turn both hands 90 degrees about up around their midpoint.
            var lift=Vector3.up*.3f; var mid=(left.position+right.position)*.5f; var turn=Quaternion.AngleAxis(90,Vector3.up);
            World.SetHoldPose(0,Moved(left,Quaternion.identity,mid,lift)); World.SetHoldPose(1,Moved(right,Quaternion.identity,mid,lift)); yield return Settle();
            AssertPose(new Pose(start.position+lift,start.rotation),part);
            World.SetHoldPose(0,Moved(left,turn,mid,lift)); World.SetHoldPose(1,Moved(right,turn,mid,lift)); yield return Settle();
            AssertPose(new Pose(mid+lift+turn*(start.position-mid),turn*start.rotation),part);
            World.ReleaseAll(); Assert.IsFalse(World.HasHolds);
        }
        [UnityTest] public IEnumerator ReleasingEitherHandKeepsTheOtherHoldingWithoutJumpOrSnap([Values(0,1)] int released)
        {
            var part=LooseBlock(); var left=Hand(part,-.15f); var right=Hand(part,.15f); int kept=1-released;
            Assert.IsTrue(World.TryGrab(0,part,left)); Assert.IsTrue(World.TryGrab(1,part,right));
            var lift=Vector3.up*.2f; left.position+=lift; right.position+=lift;
            World.SetHoldPose(0,left); World.SetHoldPose(1,right); yield return Settle();
            var body=part.MainBody.Rigidbody; var held=new Pose(body.position,body.rotation); int edges=World.Connections.Count;
            World.Release(released,true);
            Assert.IsNull(World.HeldPart(released)); Assert.AreSame(part,World.HeldPart(kept));
            Assert.IsFalse(World.IsTwoHanded(kept)); Assert.AreEqual(edges,World.Connections.Count); Assert.IsFalse(World.IsBusy);
            World.SetHoldPose(kept,kept==0?left:right); yield return Settle();
            AssertPose(held,part);
            // The remaining hand still drives the part on its own.
            var moved=kept==0?left:right; moved.position+=Vector3.forward*.1f;
            World.SetHoldPose(kept,moved); yield return Settle();
            AssertPose(new Pose(held.position+Vector3.forward*.1f,held.rotation),part);
            World.Release(kept,false); Assert.IsFalse(World.HasHolds);
        }
        [Test] public void HandOverStillWorksWhenJoiningIsUnavailable()
        {
            var part=LooseBlock();
            Assert.IsTrue(World.TryGrab(0,part,Hand(part,-.15f)));
            Assert.IsTrue(World.TryGrab(1,part,Hand(part,.15f),false));
            Assert.IsNull(World.HeldPart(0)); Assert.AreSame(part,World.HeldPart(1)); Assert.IsFalse(World.IsTwoHanded(1));
            World.ReleaseAll();
            World.TwoHandGrab=false;
            Assert.IsTrue(World.TryGrab(0,part,Hand(part,-.15f)));
            Assert.IsTrue(World.TryGrab(1,part,Hand(part,.15f)));
            Assert.IsNull(World.HeldPart(0)); Assert.IsFalse(World.IsTwoHanded(1));
        }
        [Test] public void AssistingHandCannotGrabAgainAndMouseCannotJoin()
        {
            var part=LooseBlock(); var other=Level.Kit.First(p=>p!=part && p!=Level.Core && World.GetConnectedParts(p.InstanceId).Count==1);
            Assert.IsTrue(World.TryGrab(0,part,Hand(part,-.15f))); Assert.IsTrue(World.TryGrab(1,part,Hand(part,.15f)));
            Assert.IsFalse(World.TryGrab(1,other,Hand(other,0)));
            Assert.IsFalse(World.TryGrab(2,part,Hand(part,0)));
            Assert.IsTrue(World.IsTwoHanded(0));
            World.ReleaseAll(); Assert.IsFalse(World.HasHolds); Assert.IsFalse(World.IsTwoHanded(0)); Assert.IsFalse(World.IsAssisting(1));
        }
        [UnityTest] public IEnumerator TrackingLossOnOneHandFreezesThenResumesWithoutJump()
        {
            var part=LooseBlock(); var drivers=new[]{new HandGrabDriver(World,0),new HandGrabDriver(World,1)};
            var left=Hand(part,-.15f); var right=Hand(part,.15f);
            drivers[0].Sample(true,.04f,false,left,part,true,0); drivers[0].Sample(true,.014f,true,left,part,true,.01f);
            drivers[1].Sample(true,.04f,false,right,part,true,.02f); drivers[1].Sample(true,.014f,true,right,part,true,.03f);
            Assert.IsTrue(World.IsTwoHanded(0));
            var lift=Vector3.up*.2f; left.position+=lift; right.position+=lift;
            drivers[0].Sample(true,.014f,true,left,part,true,.04f); drivers[1].Sample(true,.014f,true,right,part,true,.04f); yield return Settle();
            var body=part.MainBody.Rigidbody; var held=new Pose(body.position,body.rotation);
            // Right hand loses tracking; the left hand keeps moving but the pair holds still.
            drivers[1].Sample(false,0,false,default,null,false,.05f);
            var drifted=left; drifted.position+=Vector3.forward*.05f;
            drivers[0].Sample(true,.014f,true,drifted,part,true,.06f); yield return Settle();
            AssertPose(held,part); Assert.IsTrue(World.IsTwoHanded(0));
            // Tracking returns somewhere else: the pair restarts from the new poses, no jump.
            var returned=right; returned.position+=Vector3.forward*.05f;
            drivers[1].Sample(true,.014f,true,returned,part,true,.1f); drivers[0].Sample(true,.014f,true,drifted,part,true,.1f); yield return Settle();
            AssertPose(held,part);
            // Then both hands move together.
            drifted.position+=Vector3.up*.05f; returned.position+=Vector3.up*.05f;
            drivers[0].Sample(true,.014f,true,drifted,part,true,.12f); drivers[1].Sample(true,.014f,true,returned,part,true,.12f); yield return Settle();
            AssertPose(new Pose(held.position+Vector3.up*.05f,held.rotation),part);
            // Opening both hands releases the hold.
            drivers[0].Sample(true,.04f,false,drifted,part,true,.2f); drivers[1].Sample(true,.04f,false,returned,part,true,.2f);
            drivers[0].Sample(true,.04f,false,drifted,part,true,.3f); drivers[1].Sample(true,.04f,false,returned,part,true,.3f);
            Assert.IsFalse(World.HasHolds);
        }
    }
}
