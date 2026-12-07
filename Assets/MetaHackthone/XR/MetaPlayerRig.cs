using UnityEngine;
using XRSettings = UnityEngine.XR.XRSettings;

namespace PhysicalAssembly.MetaXR
{
    // Shared player setup; gameplay adapters must not own camera tracking.
    public sealed class MetaPlayerRig : MonoBehaviour
    {
        public static MetaPlayerRig Shared { get; private set; }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetShared() => Shared=null;
        public Transform XRRig;
        public Camera DesktopCamera;
        public bool IsXR => !Application.isEditor && (XRSettings.isDeviceActive || Application.platform == RuntimePlatform.Android);
        public Camera ViewCamera => !IsXR ? DesktopCamera : XRRig.GetComponent<OVRCameraRig>() is OVRCameraRig ovr ? ovr.centerEyeAnchor.GetComponent<Camera>() : XRRig.GetComponentInChildren<Camera>(true);
        public float FloorHeight => XRRig.GetComponent<OVRCameraRig>() is OVRCameraRig ovr ? ovr.trackingSpace.position.y : XRRig.position.y;
        Transform controllerSpace;
        readonly Transform[] controllerTips = new Transform[2];
        readonly int[] controllerFrames = { -1, -1 };
        readonly MotionControllerSample[] controllerSamples = new MotionControllerSample[2];
        readonly bool[] controllerTracked = new bool[2];

        public bool ReadController(bool left, out MotionControllerSample sample)
        {
            sample = default;
            if (!controllerSpace || !XRRig.gameObject.activeInHierarchy) return false;
            int side=left?0:1;
            if (controllerFrames[side]!=Time.frameCount)
            {
                controllerFrames[side]=Time.frameCount;
                controllerTracked[side]=MotionControllerInput.TryRead(left,controllerSpace,out controllerSamples[side]);
            }
            sample=controllerSamples[side];
            return controllerTracked[side];
        }

        void LateUpdate()
        {
            if (!controllerSpace) return;
            for (int i=0; i<controllerTips.Length; i++)
            {
                bool tracked = controllerFrames[i]==Time.frameCount && controllerTracked[i];
                var tip = controllerTips[i];
                if (!tip && tracked)
                {
                    var marker = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    marker.name = i==0 ? "Left controller tip" : "Right controller tip";
                    var collider = marker.GetComponent<Collider>(); collider.enabled=false; Destroy(collider);
                    marker.GetComponent<Renderer>().sharedMaterial=Resources.Load<Material>("AssemblyPreview");
                    tip=controllerTips[i]=marker.transform; tip.SetParent(XRRig,false);
                    tip.localScale=Vector3.one*.012f;
                }
                if (!tip) continue;
                tip.gameObject.SetActive(tracked);
                if (tracked) tip.position=controllerSamples[i].Tip;
            }
        }

        public void Initialize(Transform rig, Camera desktop)
        {
            Shared=this;
            XRRig = rig; DesktopCamera = desktop;
            if (!desktop.GetComponent<AudioListener>()) desktop.gameObject.AddComponent<AudioListener>();
            MetaHandInputAdapter.ConfigureRoomScaleRig(rig);
            var rewardPassthrough=rig.GetComponent<MetaRewardPassthrough>();
            if(!rewardPassthrough) rewardPassthrough=rig.gameObject.AddComponent<MetaRewardPassthrough>();
            rewardPassthrough.Initialize(rig);
            var manager = rig.GetComponent<OVRManager>();
            if(manager)
            {
                manager.usePositionTracking = true; manager.useRotationTracking = true;
                manager.AllowRecenter = false; manager.trackingOriginType = OVRManager.TrackingOrigin.Stage;
            }
            desktop.gameObject.SetActive(!IsXR); rig.gameObject.SetActive(IsXR);
            if (IsXR)
            {
                var ovr=rig.GetComponent<OVRCameraRig>();
                controllerSpace=ovr ? ovr.trackingSpace : ViewCamera.transform.parent;
            }
        }
        void OnDestroy() { if(Shared==this) Shared=null; }
    }
}
