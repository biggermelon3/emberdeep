using System.Collections;
using UnityEngine;
using Unity.XR.OpenXR.Features.PICOSupport;

namespace PhysicalAssembly.MetaXR
{
    // Present only on the Pico build's portable player prefab. Turns video see-through on at start (retrying while the
    // runtime comes up); Show(false) turns it off again (a game that covers the view with its own sky).
    public sealed class PicoPassthrough : MonoBehaviour
    {
        bool wanted=true,ready;
        // A mode that draws an opaque world (HandFleet) turns this off to stop paying for the camera feed it covers,
        // then puts back the value it found. Before the layer is up, the request is applied once it is.
        public bool Wanted
        {
            get=>wanted;
            set
            {
                if(wanted==value) return;
                wanted=value;
                if(ready && PassthroughFeature.EnableSeeThroughManual(value)) Debug.Log("METAHACKTHONE_PICO_PASSTHROUGH "+(value?"on":"off"));
            }
        }

        IEnumerator Start()
        {
            if(Application.isEditor) yield break;
            for(int attempt=0;attempt<50&&wanted;attempt++)
            {
                if(PassthroughFeature.EnableSeeThroughManual(true))
                {
                    ready=true;
                    if(!wanted) PassthroughFeature.EnableSeeThroughManual(false);
                    Debug.Log("METAHACKTHONE_PICO_PASSTHROUGH_READY"+(wanted?"":" (paused)"));
                    yield break;
                }
                yield return new WaitForSeconds(.1f);
            }
            if(wanted) Debug.LogWarning("Pico passthrough unavailable; XR rendering continues.");
        }
        // Whether the runtime took it (always true in the editor, which has none).
        public bool Show(bool on)
        {
            wanted=on;
            return Application.isEditor || PassthroughFeature.EnableSeeThroughManual(on);
        }
    }

    // The device's passthrough, on whichever rig this build has: the Quest rig's OVRPassthroughLayer, PICO's video
    // see-through (PicoPassthrough). Returns what it switched, for the device log.
    public static class XRPassthrough
    {
        public static string Show(bool on)
        {
            string said="";
            foreach(var layer in Object.FindObjectsByType<OVRPassthroughLayer>(FindObjectsInactive.Include,FindObjectsSortMode.None))
            { layer.enabled=on; said+=" ovr-layer"; }
            foreach(var pico in Object.FindObjectsByType<PicoPassthrough>(FindObjectsInactive.Include,FindObjectsSortMode.None))
                said+=" pico="+(pico.Show(on)?"ok":"refused");
            return said.Length==0?" none":said;
        }
    }
}
