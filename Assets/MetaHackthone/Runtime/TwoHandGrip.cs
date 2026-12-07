using UnityEngine;

namespace PhysicalAssembly
{
    // Combines two grab poses into one hold pose, like holding a bar with both hands:
    // position follows the midpoint, swing follows the hand-to-hand axis and twist is the
    // averaged wrist roll about that axis. Close hands fall back to the averaged wrist delta.
    public sealed class TwoHandGrip
    {
        readonly float minSpan;
        Pose a0, b0; Vector3 axis0; float span0;
        public TwoHandGrip(float minSpan=.10f) { this.minSpan=Mathf.Max(.01f,minSpan); }
        public Pose Begin(Pose a,Pose b)
        {
            a0=a; b0=b; axis0=b.position-a.position; span0=axis0.magnitude;
            axis0=span0>1e-5f?axis0/span0:Vector3.right;
            return new Pose((a.position+b.position)*.5f,Quaternion.identity);
        }
        public Pose Evaluate(Pose a,Pose b)
        {
            var mid=(a.position+b.position)*.5f;
            var dqA=a.rotation*Quaternion.Inverse(a0.rotation);
            var dqB=b.rotation*Quaternion.Inverse(b0.rotation);
            var wrists=Quaternion.Slerp(dqA,dqB,.5f);
            var axis1=b.position-a.position; float span1=axis1.magnitude;
            float weight=BarWeight(Mathf.Min(span0,span1));
            if(weight<=0) return new Pose(mid,Normalize(wrists));
            axis1/=span1;
            var swing=Quaternion.FromToRotation(axis0,axis1);
            float twistA=TwistDegrees(Quaternion.Inverse(swing)*dqA,axis0);
            float twistB=TwistDegrees(Quaternion.Inverse(swing)*dqB,axis0);
            float twist=twistA+Mathf.DeltaAngle(twistA,twistB)*.5f;
            var bar=swing*Quaternion.AngleAxis(twist,axis0);
            return new Pose(mid,Normalize(weight>=1?bar:Quaternion.Slerp(wrists,bar,weight)));
        }
        float BarWeight(float span)
        {
            float lo=minSpan*.4f;
            if(span<=lo) return 0;
            if(span>=minSpan) return 1;
            return Mathf.SmoothStep(0,1,(span-lo)/(minSpan-lo));
        }
        // Signed rotation of q about axis (swing-twist decomposition).
        public static float TwistDegrees(Quaternion q,Vector3 axis)
        {
            float projection=q.x*axis.x+q.y*axis.y+q.z*axis.z;
            if(Mathf.Abs(projection)<1e-7f && Mathf.Abs(q.w)<1e-7f) return 0;
            return Mathf.DeltaAngle(0,2*Mathf.Atan2(projection,q.w)*Mathf.Rad2Deg);
        }
        static Quaternion Normalize(Quaternion q)
        {
            float m=Mathf.Sqrt(q.x*q.x+q.y*q.y+q.z*q.z+q.w*q.w);
            return m<1e-6f?Quaternion.identity:new Quaternion(q.x/m,q.y/m,q.z/m,q.w/m);
        }
    }
}
