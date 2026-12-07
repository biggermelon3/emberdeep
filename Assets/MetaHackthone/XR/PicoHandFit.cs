using System;
using System.Collections.Generic;
using Oculus.Interaction;
using Oculus.Interaction.Input;
using UnityEngine;

namespace PhysicalAssembly.MetaXR
{
    // The Interaction SDK's own hand (HandVisual + Meta's OpenXR hand mesh), fitted to the runtime's skeleton on the
    // portable UnityXR rig (PICO). Docs/PicoHandFit.md.
    //
    // Why: that mesh has no skin weight on the index/middle/ring metacarpals, so its palm hangs rigidly off the wrist
    // joint at the mesh's own size, while every finger follows its tracked knuckle. ISDK's UnityXR source never sets a
    // hand scale, and PICO's wrist-to-knuckle geometry differs from Meta's, so the fingers shear off the palm (most
    // visibly the index, on the thumb side). Quest's OVR skeleton is the mesh's own: no fit there.
    //
    // What: right after HandVisual poses the skeleton from the tracked data (WhenHandVisualUpdated), the wrist joint is
    // moved, turned and uniformly scaled (MinimumScale..MaximumScale) so the mesh's bind knuckles land on the four
    // tracked knuckles; the four finger metacarpals go back to their bind pose (rigid with the palm); the thumb and
    // finger chains keep their tracked world poses. The same fit as Emberdeep's EmberdeepHandPresentation (cs:327, tried
    // on the PICO 4 Ultra: knuckles ~2.4 mm, thumb base ~13 mm), done in place on the SDK's transforms instead of a copy,
    // so whatever restyles or hides HandVisual (materials, ForceOffVisibility, forceRenderingOff) keeps working.
    //
    // HandVisual sets every joint's local position and rotation on each update but never a joint's scale, so the wrist's
    // own scale is put back before each fit. Input never reads these transforms: interactors read IHand data.
    // Subscribers to WhenHandVisualUpdated added after this one (MemorySdkHandLook) see the fitted pose; add the fit first.
    [DisallowMultipleComponent]
    public sealed class PicoHandFit : MonoBehaviour
    {
        public const float MinimumScale=.75f,MaximumScale=1.35f;
        static readonly HandJointId[] Knuckles={HandJointId.HandIndex1,HandJointId.HandMiddle1,HandJointId.HandRing1,HandJointId.HandPinky1};
        static readonly HandJointId[] Metacarpals={HandJointId.HandIndex0,HandJointId.HandMiddle0,HandJointId.HandRing0,HandJointId.HandPinky0};

        HandVisual visual;
        Transform wrist;
        Vector3 wristScale;
        Vector3[] bindKnuckles;Pose[] bindMetacarpals;Vector3 bindThumbBase;
        bool[] keepWorld;Pose[] held;
        readonly Vector3[] tracked=new Vector3[4];
        bool captured,captureFailed,left;
        Vector3 fittedLocalPosition;Quaternion fittedLocalRotation;bool hasFit;
        float nextLog;

        // The uniform scale the last fit put on the wrist (1 before the first fit).
        public float PalmScale{get;private set;}=1;
        // The last update of the hand was fitted (false while its data is invalid, or when the mesh can't be fitted).
        public bool Fitted{get;private set;}
        // The mesh exposes what the fit needs (wrist, metacarpal and knuckle bind poses); known after the first update.
        public bool CanFit=>captured;
        public HandVisual Visual=>visual;

        // Adds the fit to every hand of a portable UnityXR rig (no OVRCameraRig above it); nothing on Quest's OVR rig.
        // Skips the distance-grab reticle hands, which hold made-up poses. Safe to call more than once. Returns how many
        // hands have it.
        public static int Ensure(Transform rig)
        {
            if(!rig || rig.GetComponentInParent<OVRCameraRig>(true) || rig.GetComponentInChildren<OVRCameraRig>(true))return 0;
            int count=0;
            foreach(var visual in rig.GetComponentsInChildren<HandVisual>(true))
            {
                if(!Applies(visual))continue;
                if(!visual.GetComponent<PicoHandFit>())visual.gameObject.AddComponent<PicoHandFit>();
                count++;
            }
            return count;
        }
        public static PicoHandFit For(HandVisual visual)=>visual?visual.GetComponent<PicoHandFit>():null;
        public static bool Applies(HandVisual visual)
        {
            if(!visual || visual.GetComponentInParent<OVRCameraRig>(true))return false;
            for(var t=visual.transform;t;t=t.parent)if(t.name.Contains("Reticle"))return false;
            return true;
        }

        void Awake()=>visual=GetComponent<HandVisual>();
        void OnEnable(){if(visual)visual.WhenHandVisualUpdated+=OnVisualUpdated;}
        void OnDisable()
        {
            if(visual)visual.WhenHandVisualUpdated-=OnVisualUpdated;
            // Leave the SDK's pose as it would be without the fit; the next update re-poses the rest.
            if(captured && wrist)wrist.localScale=wristScale;
            Fitted=false;hasFit=false;PalmScale=1;
        }

        void OnVisualUpdated()
        {
            Fitted=false;
            if(!visual || visual.Hand==null || !visual.Hand.IsTrackedDataValid)return;
            if(!captured && (captureFailed || !Capture()))return;
            // Should HandVisual ever raise this without posing the joints, the wrist still holds the last fit, bit for bit
            // (the SDK's own pose never does). Fitting a fitted pose would drift, so keep the last fit.
            if(hasFit && wrist.localPosition.Equals(fittedLocalPosition) && wrist.localRotation.Equals(fittedLocalRotation)){Fitted=true;return;}
            Fit();
        }

        // Bind knuckles, metacarpals and thumb base in the wrist bone's space, from the driven renderer's bind poses.
        bool Capture()
        {
            left=visual.Hand.Handedness==Handedness.Left;
            var joints=visual.Joints;
            if(joints==null || joints.Count<Constants.NUM_HAND_JOINTS){captureFailed=true;return false;}
            wrist=joints[(int)HandJointId.HandWristRoot];
            if(!wrist){captureFailed=true;return false;}
            // HandVisual's Awake leaves only the renderer it drives active (Meta's own skeleton or the OpenXR one).
            foreach(var skin in visual.GetComponentsInChildren<SkinnedMeshRenderer>(false))
            {
                if(!skin.sharedMesh)continue;
                var bones=skin.bones;var bindposes=skin.sharedMesh.bindposes;
                if(TryCapture(joints,bones,bindposes))break;
            }
            if(bindKnuckles==null){captureFailed=true;Debug.LogWarning($"PICO_HAND_FIT {name}: the hand mesh has no wrist/metacarpal/knuckle bind poses; drawn unfitted.",this);return false;}
            wristScale=wrist.localScale;
            keepWorld=new bool[joints.Count];held=new Pose[joints.Count];
            for(int i=0;i<joints.Count;i++)
                keepWorld[i]=joints[i] && joints[i]!=wrist && i!=(int)HandJointId.HandPalm && Array.IndexOf(Metacarpals,(HandJointId)i)<0 && joints[i].IsChildOf(wrist);
            captured=true;
            return true;
        }
        bool TryCapture(IList<Transform> joints,Transform[] bones,Matrix4x4[] bindposes)
        {
            int w=Array.IndexOf(bones,wrist),thumb=Array.IndexOf(bones,joints[(int)HandJointId.HandThumb1]);
            if(w<0 || w>=bindposes.Length || thumb<0 || thumb>=bindposes.Length)return false;
            var knuckles=new Vector3[4];var metacarpals=new Pose[4];
            for(int f=0;f<4;f++)
            {
                var metacarpal=joints[(int)Metacarpals[f]];
                int k=Array.IndexOf(bones,joints[(int)Knuckles[f]]),m=Array.IndexOf(bones,metacarpal);
                if(!metacarpal || k<0 || m<0 || k>=bindposes.Length || m>=bindposes.Length || metacarpal.parent!=wrist)return false;
                knuckles[f]=(bindposes[w]*bindposes[k].inverse).GetColumn(3);
                var local=bindposes[w]*bindposes[m].inverse;metacarpals[f]=new Pose(local.GetColumn(3),local.rotation);
            }
            bindThumbBase=(bindposes[w]*bindposes[thumb].inverse).GetColumn(3);
            bindKnuckles=knuckles;bindMetacarpals=metacarpals;
            return true;
        }

        void Fit()
        {
            var joints=visual.Joints;
            // The SDK just posed every joint but kept our scale on the wrist: undo it before reading tracked positions.
            wrist.localScale=wristScale;
            Vector3 centroidTracked=Vector3.zero,centroidBind=Vector3.zero;
            for(int f=0;f<4;f++)
            {
                var knuckle=joints[(int)Knuckles[f]];if(!knuckle)return;
                tracked[f]=knuckle.position;centroidTracked+=tracked[f]*.25f;centroidBind+=bindKnuckles[f]*.25f;
            }
            var palmarLocal=left?Constants.LeftPalmar:Constants.RightPalmar;
            var acrossTracked=tracked[3]-tracked[0];var acrossBind=bindKnuckles[3]-bindKnuckles[0];
            if(!PalmFrame(acrossTracked,wrist.rotation*palmarLocal,out var frameTracked) || !PalmFrame(acrossBind,palmarLocal,out var frameBind))return;
            // World metres per wrist-local unit as tracked (root scale x the mesh's own units).
            float unit=Mathf.Abs(wrist.lossyScale.x),spanBind=acrossBind.magnitude*unit;
            if(spanBind<1e-4f || !float.IsFinite(unit))return;
            float scale=Mathf.Clamp(acrossTracked.magnitude/spanBind,MinimumScale,MaximumScale);
            var rotation=frameTracked*Quaternion.Inverse(frameBind);
            var position=centroidTracked-rotation*(centroidBind*(unit*scale));
            if(!Finite(position) || !Finite(rotation))return;
            Vector3 trackedWrist=wrist.position;Quaternion trackedWristRotation=wrist.rotation;
            var thumb=joints[(int)HandJointId.HandThumb1];Vector3 trackedThumb=thumb?thumb.position:position;
            for(int i=0;i<joints.Count;i++)if(keepWorld[i])held[i]=new Pose(joints[i].position,joints[i].rotation);
            wrist.SetPositionAndRotation(position,rotation);wrist.localScale=wristScale*scale;
            for(int f=0;f<4;f++)
            {
                var metacarpal=joints[(int)Metacarpals[f]];
                metacarpal.SetLocalPositionAndRotation(bindMetacarpals[f].position,bindMetacarpals[f].rotation);
            }
            // Parents precede children in the SDK joint table.
            for(int i=0;i<joints.Count;i++)if(keepWorld[i])joints[i].SetPositionAndRotation(held[i].position,held[i].rotation);
            fittedLocalPosition=wrist.localPosition;fittedLocalRotation=wrist.localRotation;hasFit=true;
            PalmScale=scale;Fitted=true;
            // Development builds only: how far the tracked skeleton is from the mesh's.
            if(Debug.isDebugBuild && !Application.isEditor && Time.unscaledTime>=nextLog)
            {
                nextLog=Time.unscaledTime+2;
                var residual=new System.Text.StringBuilder();
                for(int f=0;f<4;f++)residual.Append(' ').Append("IMRP"[f]).Append('=').Append((Vector3.Distance(tracked[f],wrist.TransformPoint(bindKnuckles[f]))*1000).ToString("F1"));
                Debug.Log("PICO_HAND_FIT hand="+(left?"L":"R")+" scale="+scale.ToString("F3")+" span_mm="+(acrossTracked.magnitude*1000).ToString("F1")
                    +" wristShift_mm="+(Vector3.Distance(trackedWrist,position)*1000).ToString("F1")+" wristTurn_deg="+Quaternion.Angle(trackedWristRotation,rotation).ToString("F1")
                    +" knuckleResidual_mm"+residual+" thumbBase_mm="+(Vector3.Distance(trackedThumb,wrist.TransformPoint(bindThumbBase))*1000).ToString("F1"));
            }
        }

        // across: index knuckle -> little knuckle; palmar: out of the palm. Same construction in both spaces.
        static bool PalmFrame(Vector3 across,Vector3 palmar,out Quaternion frame)
        {
            frame=Quaternion.identity;
            if(across.sqrMagnitude<1e-10f)return false;across.Normalize();
            palmar-=across*Vector3.Dot(palmar,across);if(palmar.sqrMagnitude<1e-8f)return false;palmar.Normalize();
            frame=Quaternion.LookRotation(Vector3.Cross(across,palmar),palmar);return true;
        }
        static bool Finite(Vector3 v)=>float.IsFinite(v.x)&&float.IsFinite(v.y)&&float.IsFinite(v.z);
        static bool Finite(Quaternion q)=>float.IsFinite(q.x)&&float.IsFinite(q.y)&&float.IsFinite(q.z)&&float.IsFinite(q.w);
    }
}
