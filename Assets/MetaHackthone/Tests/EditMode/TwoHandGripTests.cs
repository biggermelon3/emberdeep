using NUnit.Framework;
using UnityEngine;

namespace PhysicalAssembly.Tests
{
    public sealed class TwoHandGripTests
    {
        static readonly Pose Left=new(new Vector3(-.2f,1,.4f),Quaternion.Euler(10,20,30));
        static readonly Pose Right=new(new Vector3(.2f,1,.4f),Quaternion.Euler(-15,5,-40));
        static Vector3 Mid => (Left.position+Right.position)*.5f;
        static Pose Turn(Pose pose,Quaternion turn,Vector3 pivot) => new(pivot+turn*(pose.position-pivot),turn*pose.rotation);
        static Quaternion Delta(TwoHandGrip grip,Pose start,Pose a,Pose b) => grip.Evaluate(a,b).rotation*Quaternion.Inverse(start.rotation);

        [Test] public void BeginMatchesEvaluateSoJoiningDoesNotJump()
        {
            var grip=new TwoHandGrip(); var start=grip.Begin(Left,Right); var now=grip.Evaluate(Left,Right);
            Assert.That(Vector3.Distance(start.position,now.position),Is.LessThan(1e-5f));
            Assert.That(Quaternion.Angle(start.rotation,now.rotation),Is.LessThan(.01f));
            Assert.That(Vector3.Distance(Mid,start.position),Is.LessThan(1e-5f));
        }
        [Test] public void TranslatingBothHandsMovesOnlyTheMidpoint()
        {
            var grip=new TwoHandGrip(); var start=grip.Begin(Left,Right); var offset=new Vector3(.3f,-.1f,.25f);
            var now=grip.Evaluate(new Pose(Left.position+offset,Left.rotation),new Pose(Right.position+offset,Right.rotation));
            Assert.That(Vector3.Distance(start.position+offset,now.position),Is.LessThan(1e-5f));
            Assert.That(Quaternion.Angle(start.rotation,now.rotation),Is.LessThan(.01f));
        }
        [TestCase(90f)] [TestCase(-60f)] [TestCase(170f)]
        public void OrbitingHandsAboutUpYawsByTheSameAngle(float degrees)
        {
            var grip=new TwoHandGrip(); var start=grip.Begin(Left,Right); var turn=Quaternion.AngleAxis(degrees,Vector3.up);
            var delta=Delta(grip,start,Turn(Left,turn,Mid),Turn(Right,turn,Mid));
            Assert.That(Quaternion.Angle(turn,delta),Is.LessThan(.05f));
        }
        [Test] public void OrbitingOnlyHandPositionsStillYaws()
        {
            var grip=new TwoHandGrip(); var start=grip.Begin(Left,Right); var turn=Quaternion.AngleAxis(90,Vector3.up);
            var delta=Delta(grip,start,new Pose(Mid+turn*(Left.position-Mid),Left.rotation),new Pose(Mid+turn*(Right.position-Mid),Right.rotation));
            Assert.That(Quaternion.Angle(turn,delta),Is.LessThan(.05f));
        }
        [Test] public void RollingBothWristsAboutTheBarTwists()
        {
            var grip=new TwoHandGrip(); var start=grip.Begin(Left,Right); var roll=Quaternion.AngleAxis(30,Vector3.right);
            var delta=Delta(grip,start,new Pose(Left.position,roll*Left.rotation),new Pose(Right.position,roll*Right.rotation));
            Assert.That(Quaternion.Angle(roll,delta),Is.LessThan(.05f));
        }
        [Test] public void OppositeWristRollsCancel()
        {
            var grip=new TwoHandGrip(); var start=grip.Begin(Left,Right);
            var delta=Delta(grip,start,new Pose(Left.position,Quaternion.AngleAxis(25,Vector3.right)*Left.rotation),new Pose(Right.position,Quaternion.AngleAxis(-25,Vector3.right)*Right.rotation));
            Assert.That(Quaternion.Angle(Quaternion.identity,delta),Is.LessThan(.05f));
        }
        [Test] public void CloseHandsFollowTheAveragedWristsWithoutFlipping()
        {
            var a=new Pose(Vector3.zero,Quaternion.identity); var b=new Pose(new Vector3(.001f,0,0),Quaternion.identity);
            var grip=new TwoHandGrip(); var start=grip.Begin(a,b); var roll=Quaternion.AngleAxis(40,Vector3.forward);
            // The hands cross over each other: the bar axis flips, the wrists do not.
            var now=grip.Evaluate(new Pose(new Vector3(.001f,0,0),roll),new Pose(Vector3.zero,roll));
            Assert.IsFalse(float.IsNaN(now.rotation.w));
            Assert.That(Quaternion.Angle(roll,now.rotation*Quaternion.Inverse(start.rotation)),Is.LessThan(.05f));
        }
        [Test] public void TwistDecompositionIsSigned()
        {
            Assert.That(TwoHandGrip.TwistDegrees(Quaternion.AngleAxis(35,Vector3.right),Vector3.right),Is.EqualTo(35).Within(.01f));
            Assert.That(TwoHandGrip.TwistDegrees(Quaternion.AngleAxis(-120,Vector3.right),Vector3.right),Is.EqualTo(-120).Within(.01f));
            Assert.That(TwoHandGrip.TwistDegrees(Quaternion.AngleAxis(50,Vector3.up),Vector3.right),Is.EqualTo(0).Within(.01f));
        }
    }
}
