using System;
using System.Collections.Generic;
using Oculus.Interaction;
using Oculus.Interaction.Input;
using UnityEngine;
using UnityEngine.Rendering;

namespace FireRescue
{
    // One hand of an EmberdeepInteractionDemo: the player's own rig hand (EmberdeepGhostHand) or the code-built capsule
    // hand (EmberdeepInteractionDemo.ModelHand, the fallback with no rig). Root is the palm-centre frame EmberdeepHandPose
    // uses for the player's hand: origin halfway between the wrist and the middle knuckle, +Z toward the fingers, +Y out
    // of the palm. The thumb sits where a real hand's does (a left hand palm down, fingers forward: thumb to the right).
    public interface IEmberdeepDemoHand : IDisposable
    {
        Transform Root {get;}
        void Draw(EmberdeepHandPoseKind kind,float closure,bool pointing=false);
        // The index fingertip's pad, in Root space, for the pose last drawn: where a pressing finger touches.
        Vector3 IndexPad {get;}
    }

    // Round 2 2026-12-05 (item 5): every tutorial hand wears the player's own hand mesh. This clones the rig's ISDK
    // HandVisual that EmberdeepHandVisuals draws for the player (Quest: Meta's OpenXR hand mesh; PICO: the same mesh on the
    // portable rig, fitted there by PicoHandFit), as a render-only copy that is never fed tracking: transforms and one
    // SkinnedMeshRenderer, nothing else. The skeleton starts in the mesh's own bind pose (so PICO's knuckle mismatch never
    // shows), the demo places Root, and Draw bends the fingers with EmberdeepHandPose.JointRotation by pose kind, the
    // same rotations the player's hand gets when it grips. Drawn with EmberdeepGhostHand.shader (depth pre-pass + blended
    // see-through glove), so it reads as a ghost rather than a second real hand.
    public sealed class EmberdeepGhostHand : IEmberdeepDemoHand
    {
        public const string ShaderName="EmberdeepGhostHand";
        public const float BodyAlpha=.4f;
        // Pad of the index fingertip from the tip joint, which Meta's mesh puts mid-phalanx: m along the finger and out of
        // its palmar side (Shape of Memory measured the mesh: tip joint 11.6 mm past the distal joint, 11.1 mm more skin).
        public const float PadReach=.004f,PadDepth=.0055f;
        // Tests: where rig hands come from. Null: the player's hands bound by the latest EmberdeepHandVisuals.
        public static Func<bool,HandVisual> SourceOverride;
        public static HandVisual Source(bool left)
        {
            if(SourceOverride!=null)return SourceOverride(left);
            var visuals=EmberdeepHandVisuals.Latest;
            return visuals?visuals.SourceHand(left):null;
        }
        public static bool RigAvailable=>Source(true) && Source(false);
        public static Material CreateMaterial(string name)
        {
            var shader=Resources.Load<Shader>(ShaderName);
            if(!shader)return null;
            var material=new Material(shader){name=name};material.SetFloat("_Alpha",BodyAlpha);return material;
        }

        public Transform Root {get;}
        public bool IsLeft {get;}
        public SkinnedMeshRenderer Renderer {get;}
        readonly Transform[] joints;
        readonly Quaternion[] neutral;
        EmberdeepGhostHand(Transform root,bool left,SkinnedMeshRenderer renderer,Transform[] joints)
        {
            Root=root;IsLeft=left;Renderer=renderer;this.joints=joints;
            neutral=new Quaternion[joints.Length];
            for(int i=0;i<joints.Length;i++)neutral[i]=joints[i]?joints[i].localRotation:Quaternion.identity;
        }
        public Transform Joint(HandJointId id)=>(int)id>=0 && (int)id<joints.Length?joints[(int)id]:null;

        public static bool TryCreate(Transform parent,string name,bool left,Material material,out EmberdeepGhostHand hand)
        {
            hand=null;var source=Source(left);
            if(!source || !material)return false;
            hand=Create(parent,name,source,left,material);return hand!=null;
        }

        // The copy is built at the world origin, fitted so its palm frame is Root, then parented: a mirrored parent (the
        // demo's negative scale for a right water hand) never enters the fit.
        public static EmberdeepGhostHand Create(Transform parent,string name,HandVisual source,bool left,Material material)
        {
            if(!source || source.Joints==null || !material)return null;
            var wristSource=SourceJoint(source,HandJointId.HandWristRoot);var middleSource=SourceJoint(source,HandJointId.HandMiddle1);
            if(!wristSource || !middleSource)return null;
            // The skin bound to the HandVisual's own joints (the OVR prefab also carries the legacy OculusHand mesh).
            SkinnedMeshRenderer skinSource=null;
            foreach(var r in source.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                if(r.sharedMesh && Array.IndexOf(r.bones,wristSource)>=0){skinSource=r;break;}
            if(!skinSource)return null;
            var sourceBones=skinSource.bones;var bind=skinSource.sharedMesh.bindposes;
            // Copy only what the skin needs: its bones, the joints and the renderer, with their ancestors under the HandVisual.
            var keep=new HashSet<Transform>();
            void Keep(Transform t)
            {
                if(!t || !t.IsChildOf(source.transform))return;
                for(;t;t=t.parent){if(!keep.Add(t) || t==source.transform)return;}
            }
            foreach(var bone in sourceBones)Keep(bone);
            Keep(skinSource.transform);
            for(int i=0;i<source.Joints.Count;i++)Keep(source.Joints[i]);
            int layer=parent?parent.gameObject.layer:0;
            var root=new GameObject(name).transform;root.gameObject.layer=layer;
            var map=new Dictionary<Transform,Transform>();
            foreach(var original in source.GetComponentsInChildren<Transform>(true)) // parents before children
            {
                if(!keep.Contains(original))continue;
                var copy=new GameObject(original.name).transform;copy.gameObject.layer=layer;
                if(original==source.transform)copy.SetParent(root,false);
                else
                {
                    copy.SetParent(map[original.parent],false);
                    copy.localPosition=original.localPosition;copy.localRotation=original.localRotation;copy.localScale=original.localScale;
                }
                map.Add(original,copy);
            }
            var display=map[source.transform];
            var bones=new Transform[sourceBones.Length];
            for(int i=0;i<bones.Length;i++)bones[i]=sourceBones[i] && map.TryGetValue(sourceBones[i],out var copy)?copy:null;
            // The mesh's own bind pose, never the live (tracked, maybe PICO-fitted) skeleton.
            for(int i=0;i<bones.Length && i<bind.Length;i++)
            {
                if(!bones[i])continue;
                int p=Array.IndexOf(sourceBones,sourceBones[i].parent);
                if(p<0 || p>=bind.Length){bones[i].localScale=Vector3.one;continue;} // the root bone: placed by the fit below
                var local=bind[p]*bind[i].inverse;
                bones[i].localPosition=local.GetColumn(3);bones[i].localRotation=local.rotation;bones[i].localScale=Vector3.one;
            }
            var joints=new Transform[source.Joints.Count];
            for(int i=0;i<joints.Length;i++)joints[i]=source.Joints[i] && map.TryGetValue(source.Joints[i],out var copy)?copy:null;
            var skin=map[skinSource.transform].gameObject.AddComponent<SkinnedMeshRenderer>();
            skin.sharedMesh=GloveMesh(skinSource,wristSource,middleSource,left);skin.bones=bones;
            if(skinSource.rootBone && map.TryGetValue(skinSource.rootBone,out var rootBone))skin.rootBone=rootBone;
            skin.localBounds=skinSource.localBounds;skin.quality=skinSource.quality;skin.updateWhenOffscreen=true;
            skin.shadowCastingMode=ShadowCastingMode.Off;skin.receiveShadows=false;
            skin.lightProbeUsage=LightProbeUsage.Off;skin.reflectionProbeUsage=ReflectionProbeUsage.Off;
            var materials=new Material[Mathf.Max(1,skinSource.sharedMaterials.Length)];
            for(int i=0;i<materials.Length;i++)materials[i]=material;
            skin.sharedMaterials=materials;
            // Fit: the mesh at its own size under Root, its palm frame on Root's axes.
            var wrist=map[wristSource];var middle=map[middleSource];
            float unit=Mathf.Abs(wrist.lossyScale.x);
            if(float.IsFinite(unit) && unit>1e-5f)display.localScale/=unit;
            var palmar=wrist.TransformDirection(left?Constants.LeftPalmar:Constants.RightPalmar);
            var distal=middle.position-wrist.position;
            if(distal.sqrMagnitude<1e-8f || Vector3.Cross(distal,palmar).sqrMagnitude<1e-8f){Release(root.gameObject);return null;}
            var frame=Quaternion.LookRotation(distal,palmar);var centre=(wrist.position+middle.position)*.5f;
            var undo=Quaternion.Inverse(frame);
            display.SetPositionAndRotation(undo*(display.position-centre),undo*display.rotation);
            root.SetParent(parent,false);
            return new EmberdeepGhostHand(root,left,skin,joints);
        }
        static Transform SourceJoint(HandVisual source,HandJointId id)=>(int)id>=0 && (int)id<source.Joints.Count?source.Joints[(int)id]:null;

        // Glove panels (the tracked hand's leather palm, caps and back panel), baked once per source mesh and shared, plus
        // UV2 = (m along the hand from the wrist joint, 1): the shader fades the wrist out over WristFade, so the mesh's
        // flat stub cap (Meta's: -21.9 to -9.8 mm) never shows and the ghost dissolves at the wrist.
        static readonly Dictionary<Mesh,Mesh> gloves=new();
        static Mesh GloveMesh(SkinnedMeshRenderer source,Transform wrist,Transform middle,bool left)
        {
            var mesh=source.sharedMesh;
            if(gloves.TryGetValue(mesh,out var baked) && baked)return baked;
            var bones=source.bones;int w=Array.IndexOf(bones,wrist),m=Array.IndexOf(bones,middle);
            baked=EmberdeepHandPresentation.BakeGlovePanels(mesh,bones,w,m,left);
            var bind=mesh.bindposes;
            if(mesh.isReadable && w>=0 && m>=0 && w<bind.Length && m<bind.Length)
            {
                if(baked==mesh)baked=UnityEngine.Object.Instantiate(mesh);
                Vector3 origin=bind[w].inverse.GetColumn(3),knuckle=bind[m].inverse.GetColumn(3);
                var distal=(knuckle-origin).normalized;var vertices=mesh.vertices;var along=new List<Vector2>(vertices.Length);
                foreach(var v in vertices)along.Add(new Vector2(Vector3.Dot(v-origin,distal),1));
                baked.SetUVs(1,along);
            }
            if(baked && baked!=mesh)baked.name=mesh.name+" (Emberdeep ghost glove)";
            gloves[mesh]=baked;return baked;
        }

        public void Draw(EmberdeepHandPoseKind kind,float closure,bool pointing=false)
        {
            closure=float.IsFinite(closure)?Mathf.Clamp01(closure):0;
            for(int i=0;i<joints.Length;i++)
            {
                var id=(HandJointId)i;
                if(!joints[i] || !EmberdeepHandPose.IsArticulated(id))continue;
                Quaternion rotation;
                // Pointing: the index stays straight, the rest close as a fist does.
                if(pointing)rotation=HandJointUtils.JointToFingerList[i]==HandFinger.Index?neutral[i]
                    :EmberdeepHandPose.JointRotation(EmberdeepHandPoseKind.LeverGrip,id,neutral[i],0,IsLeft);
                else rotation=Quaternion.SlerpUnclamped(neutral[i],EmberdeepHandPose.JointRotation(kind,id,neutral[i],0,IsLeft),closure);
                joints[i].localRotation=rotation;
            }
        }
        public Vector3 IndexPad
        {
            get
            {
                var tip=Joint(HandJointId.HandIndexTip);var distal=Joint(HandJointId.HandIndex3);
                if(!tip || !distal || !Root)return Vector3.zero;
                // In the distal bone's own space (bone units = mesh metres), then into Root: right under a mirrored parent.
                var along=tip.localPosition.sqrMagnitude>1e-10f?tip.localPosition.normalized:Vector3.forward;
                var pad=tip.localPosition+along*PadReach+(IsLeft?Constants.LeftPalmar:Constants.RightPalmar)*PadDepth;
                return (Root.worldToLocalMatrix*distal.localToWorldMatrix).MultiplyPoint3x4(pad);
            }
        }
        public void Dispose()
        {
            if(!Root)return;
            Root.gameObject.SetActive(false);Release(Root.gameObject);
        }
        static void Release(GameObject go){if(Application.isPlaying)UnityEngine.Object.Destroy(go);else UnityEngine.Object.DestroyImmediate(go);}
    }
}
