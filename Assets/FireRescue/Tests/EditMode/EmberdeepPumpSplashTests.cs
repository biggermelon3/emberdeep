using System;
using NUnit.Framework;
using UnityEngine;

namespace FireRescue.Tests
{
    // Owner 2026-12-06: the water from the pump ran into the pump itself. EmberdeepHammerPumpView.SplashCurve against the
    // textured pump's own mesh (edit mode reads it): the stream leaves through the spout's open tip and never touches the
    // spout, column, leaves, plunger or base again, wherever the gem is round the pump.
    public sealed class EmberdeepPumpSplashTests
    {
        const float Margin=.006f; // the ribbon's half width (.005) and a millimetre
        const float Bin=.005f;
        Vector3 mouth;float tipX;
        readonly float[] roundRadius=new float[80];                              // column, leaves, plunger, base: by height bin
        readonly float[] spoutY0=new float[40],spoutY1=new float[40],spoutZ0=new float[40],spoutZ1=new float[40]; // spout: by x bin

        [OneTimeSetUp] public void ReadThePump()
        {
            var prefab=Resources.Load<GameObject>(EmberdeepHammerPumpView.ModelPath);
            Assert.NotNull(prefab,"the textured pump");
            var mouthNode=prefab.transform.Find("PumpSpout/SpoutMouth");Assert.NotNull(mouthNode);
            mouth=mouthNode.position;
            for(int i=0;i<spoutY0.Length;i++){spoutY0[i]=spoutZ0[i]=9;spoutY1[i]=spoutZ1[i]=-9;}
            foreach(var filter in prefab.GetComponentsInChildren<MeshFilter>(true))
            {
                var matrix=filter.transform.localToWorldMatrix;bool spout=filter.name=="PumpSpout";
                foreach(var vertex in filter.sharedMesh.vertices)
                {
                    var p=matrix.MultiplyPoint3x4(vertex);
                    if(spout)
                    {
                        tipX=Mathf.Max(tipX,p.x);int b=Mathf.FloorToInt(p.x/Bin);
                        if(b>=0 && b<spoutY0.Length){spoutY0[b]=Mathf.Min(spoutY0[b],p.y);spoutY1[b]=Mathf.Max(spoutY1[b],p.y);spoutZ0[b]=Mathf.Min(spoutZ0[b],p.z);spoutZ1[b]=Mathf.Max(spoutZ1[b],p.z);}
                    }
                    else{int b=Mathf.FloorToInt(p.y/Bin);if(b>=0 && b<roundRadius.Length)roundRadius[b]=Mathf.Max(roundRadius[b],new Vector2(p.x,p.z).magnitude);}
                }
            }
            Assert.Greater(tipX,mouth.x,"the mouth sits inside the spout's tip");
        }
        bool InSpout(Vector3 q,float margin)
        {
            int b=Mathf.FloorToInt(q.x/Bin);
            return b>=0 && b<spoutY0.Length && spoutY1[b]>-9 && q.y>spoutY0[b]-margin && q.y<spoutY1[b]+margin && q.z>spoutZ0[b]-margin && q.z<spoutZ1[b]+margin;
        }
        bool InBody(Vector3 q,float margin)
        {
            int b=Mathf.FloorToInt(q.y/Bin);
            for(int d=-1;d<=1;d++){int c=b+d;if(c>=0 && c<roundRadius.Length && roundRadius[c]>0 && new Vector2(q.x,q.z).magnitude<roundRadius[c]+margin)return true;}
            return false;
        }
        // Null when clear, else what it hit: out through the spout's wall (before its open end), back into the spout, the body,
        // under the ground.
        string Clip(Func<float,Vector3> path)
        {
            bool outside=false;
            for(int i=0;i<=400;i++)
            {
                var q=path(i/400f);
                if(!outside){if(!InSpout(q,0)){outside=true;if(q.x<tipX-.008f)return "wall at "+q.ToString("F3");}continue;}
                if(InSpout(q,Margin) && Vector3.Distance(q,mouth)>.025f)return "spout at "+q.ToString("F3");
                if(InBody(q,Margin))return "body at "+q.ToString("F3");
                if(q.y<0)return "under the ground at "+q.ToString("F3");
            }
            return null;
        }
        static Vector3 GemAt(float azimuth,float radius,float height)=>new(Mathf.Cos(azimuth*Mathf.Deg2Rad)*radius,height,Mathf.Sin(azimuth*Mathf.Deg2Rad)*radius);

        [Test] public void TheSplashLeavesThroughTheTipAndNeverTouchesThePump()
        {
            int cases=0;
            for(int azimuth=0;azimuth<360;azimuth+=15)
                foreach(float radius in new[]{.2f,.3f,.45f,.6f})
                    foreach(float height in new[]{.15f,.25f,.35f,.45f,.6f,.75f})
                    {
                        var gem=GemAt(azimuth,radius,height);cases++;
                        EmberdeepHammerPumpView.SplashCurve(mouth,gem,Vector3.zero,Vector3.up,out var leave,out var over);
                        Assert.AreEqual(mouth,EmberdeepHammerPumpView.SplashAt(mouth,leave,over,gem,0));
                        Assert.AreEqual(gem,EmberdeepHammerPumpView.SplashAt(mouth,leave,over,gem,1));
                        var hit=Clip(t=>EmberdeepHammerPumpView.SplashAt(mouth,leave,over,gem,t));
                        Assert.IsNull(hit,$"gem at azimuth {azimuth}, {radius} m out, {height} m up: {hit}");
                    }
            Assert.AreEqual(576,cases);
        }

        // The usual case: the water hand ahead of and above the pump (model azimuth 270-45: inward of the spout, toward the
        // seat). The old straight arc went up through the spout's tip there; the new one keeps about the old height.
        [Test] public void TheUsualArcKeepsItsHeightAndTheOldOneClipped()
        {
            var gem=GemAt(300,.3f,.45f);
            float lift=Mathf.Clamp(Vector3.Distance(mouth,gem)*.35f,.04f,.16f);
            StringAssert.StartsWith("wall",Clip(t=>Vector3.Lerp(mouth,gem,t)+Vector3.up*(lift*4*t*(1-t))),"the old arc left through the spout's top");
            foreach(int azimuth in new[]{270,300,330,0,45})
                foreach(float radius in new[]{.3f,.45f})
                    foreach(float height in new[]{.3f,.45f})
                    {
                        var g=GemAt(azimuth,radius,height);float l=Mathf.Clamp(Vector3.Distance(mouth,g)*.35f,.04f,.16f);
                        EmberdeepHammerPumpView.SplashCurve(mouth,g,Vector3.zero,Vector3.up,out var leave,out var over);
                        float top=float.MinValue,oldTop=float.MinValue;
                        for(int i=0;i<=50;i++)
                        {
                            float t=i/50f;
                            top=Mathf.Max(top,EmberdeepHammerPumpView.SplashAt(mouth,leave,over,g,t).y);
                            oldTop=Mathf.Max(oldTop,(Vector3.Lerp(mouth,g,t)+Vector3.up*(l*4*t*(1-t))).y);
                        }
                        Assert.Less(top,oldTop+.06f,$"azimuth {azimuth}, {radius} m, {height} m: no tall loop in the usual case");
                    }
        }
    }
}
