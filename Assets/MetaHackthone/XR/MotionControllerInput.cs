using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.InputSystem.Utilities;
using UnityEngine.InputSystem.XR;
using UnityEngine.XR;
using UnityEngine.XR.Hands;

namespace PhysicalAssembly.MetaXR
{
    // A physical OpenXR controller, sampled once per side per frame. The grip pose carries objects and
    // the runtime's aim pose points at them. Both are transformed from tracking space by the caller's rig.
    public struct MotionControllerSample
    {
        public Pose GripPose, AimPose;
        public float Grip, Trigger;
        public bool TriggerHeld, TriggerDown, GripHeld, PrimaryDown, SecondaryDown, MenuDown, StickDown;
        public bool StickLeftDown, StickRightDown;
        public Vector2 Stick;
        public Vector3 Tip => AimPose.position + AimPose.forward * .065f;
        public float PinchSpan => TriggerHeld ? .008f : .065f;

        public MotionControllerSample InWorld(Transform space)
        {
            var result = this;
            result.GripPose = GripPose.GetTransformedBy(space);
            result.AimPose = AimPose.GetTransformedBy(space);
            return result;
        }
    }

    public static class MotionControllerInput
    {
        sealed class Side
        {
            public int Frame = -1;
            public XRControllerWithRumble Device;
            public PoseControl GripPose, AimPose;
            public Vector2Control Stick;
            public AxisControl Grip, Trigger;
            public ButtonControl GripButton, TriggerButton, Primary, Secondary, Menu, StickClick;
            public ButtonControl TriggerTouch, StickTouch;
            public float LastUse;
            public void Bind(XRControllerWithRumble pad)
            {
                Device=pad;
                GripPose=pad.TryGetChildControl("devicePose") as PoseControl;
                AimPose=pad.TryGetChildControl("pointer") as PoseControl;
                Stick=pad.TryGetChildControl("thumbstick") as Vector2Control;
                Grip=pad.TryGetChildControl("grip") as AxisControl;
                Trigger=pad.TryGetChildControl("trigger") as AxisControl;
                GripButton=pad.TryGetChildControl("gripPressed") as ButtonControl;
                TriggerButton=pad.TryGetChildControl("triggerPressed") as ButtonControl;
                Primary=pad.TryGetChildControl("primaryButton") as ButtonControl;
                Secondary=pad.TryGetChildControl("secondaryButton") as ButtonControl;
                Menu=pad.TryGetChildControl("menu") as ButtonControl;
                StickClick=pad.TryGetChildControl("thumbstickClicked") as ButtonControl;
                TriggerTouch=pad.TryGetChildControl("triggerTouched") as ButtonControl;
                StickTouch=pad.TryGetChildControl("thumbstickTouched") as ButtonControl;
                LastUse=float.NegativeInfinity;
                Valid=false;
            }
            public bool Valid;
            public float PreviousX;
            public bool TriggerReady, GripReady;
            public MotionControllerSample Sample;
        }

        static readonly Side[] sides = { new(), new() };
        static readonly List<XRHandSubsystem> handSubsystems = new();
        static int handsFrame = -1;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset()
        {
            sides[0] = new Side(); sides[1] = new Side();
            handsFrame = -1; handSubsystems.Clear();
        }

        public static bool TryRead(bool left, Transform space, out MotionControllerSample sample)
        {
            sample = default;
            if (!space || !TryReadLocal(left, out var local)) return false;
            sample = local.InWorld(space);
            return true;
        }

        public static bool TryReadLocal(bool left, out MotionControllerSample sample)
        {
            var side = sides[left ? 0 : 1];
            if (side.Frame != Time.frameCount)
            {
                if (side.Frame != Time.frameCount-1) side.Valid=false;
                side.Frame = Time.frameCount;
                side.Valid = (Application.isEditor || Application.isFocused) && ReadDevice(left, side);
                if (!side.Valid) { side.PreviousX = 0; side.Sample = default; }
            }
            sample = side.Sample;
            return side.Valid;
        }

        static bool ReadDevice(bool left, Side side)
        {
            var usage = left ? UnityEngine.InputSystem.CommonUsages.LeftHand : UnityEngine.InputSystem.CommonUsages.RightHand;
            var devices=InputSystem.devices;
            // Prefer the last tracked device. Some runtimes enumerate inactive profiles for the same side.
            var previous=side.Device;
            for (int i=-1; i<devices.Count; i++)
            {
                var device=i<0 ? previous : devices[i];
                if (i>=0 && device==previous) continue;
                if (device is not XRControllerWithRumble pad || !pad.added || !pad.enabled || !pad.usages.Contains(usage)) continue;
                if (side.Device != pad) side.Bind(pad);
                // Hand interaction profiles can also be XR controllers. Require a physical stick and squeeze axis.
                if (side.Stick == null || side.Grip == null || side.Trigger == null ||
                    !TrackedPose(side.GripPose, out var grip) || !InHand(left,side)) continue;
                var value = new MotionControllerSample { GripPose = grip, Stick = side.Stick.ReadValue(),
                    Grip = side.Grip.ReadValue(), Trigger = side.Trigger.ReadValue() };
                if (!TrackedPose(side.AimPose, out value.AimPose)) value.AimPose = grip;
                value.TriggerHeld = value.Trigger >= .55f || side.TriggerButton?.isPressed == true;
                value.GripHeld = value.Grip >= .55f || side.GripButton?.isPressed == true;
                if (value.GripHeld && value.Grip == 0) value.Grip = 1;
                if (value.TriggerHeld && value.Trigger == 0) value.Trigger = 1;
                bool continuous = side.Valid;
                if (!continuous) { side.TriggerReady=false; side.GripReady=false; }
                if (!value.TriggerHeld && value.Trigger < .2f) side.TriggerReady=true;
                if (!value.GripHeld && value.Grip < .2f) side.GripReady=true;
                if (!side.TriggerReady) { value.TriggerHeld=false; value.Trigger=0; }
                if (!side.GripReady) { value.GripHeld=false; value.Grip=0; }
                value.TriggerDown = continuous && value.TriggerHeld && !side.Sample.TriggerHeld;
                value.PrimaryDown = continuous && side.Primary?.wasPressedThisFrame == true;
                value.SecondaryDown = continuous && side.Secondary?.wasPressedThisFrame == true;
                value.MenuDown = continuous && side.Menu?.wasPressedThisFrame == true;
                value.StickDown = continuous && side.StickClick?.wasPressedThisFrame == true;
                value.StickLeftDown = continuous && value.Stick.x < -.65f && side.PreviousX >= -.65f;
                value.StickRightDown = continuous && value.Stick.x > .65f && side.PreviousX <= .65f;
                side.Sample = value; side.PreviousX = value.Stick.x;
                return true;
            }
            return false;
        }

        static bool TrackedPose(PoseControl control, out Pose pose)
        {
            pose = default;
            const InputTrackingState required = InputTrackingState.Position | InputTrackingState.Rotation;
            // OpenXR's boolean can be the byte 1: BIT controls spanning eight bits read it as 1/255.
            if (control == null || control.isTracked.ReadValue() <= 0 || ((InputTrackingState)control.trackingState.ReadValue() & required) != required) return false;
            pose = new Pose(control.position.ReadValue(), control.rotation.ReadValue());
            return float.IsFinite(pose.position.sqrMagnitude) && Mathf.Abs(Quaternion.Dot(pose.rotation, pose.rotation) - 1) < .05f;
        }

        static bool InHand(bool left,Side side)
        {
            if (OVRManager.instance)
            {
                var state = OVRInput.GetControllerIsInHandState(left ? OVRInput.Hand.HandLeft : OVRInput.Hand.HandRight);
                if (state == OVRInput.ControllerInHandState.ControllerInHand) return true;
                if (state != OVRInput.ControllerInHandState.NoHand) return false;
            }
            // In simultaneous tracking the controller can coexist with the bare hand for this side.
            // A touched or operated controller gets the release frame too, so a grab can finish cleanly.
            if (side.TriggerTouch?.isPressed==true || side.StickTouch?.isPressed==true ||
                side.Grip.ReadValue()>.15f || side.Trigger.ReadValue()>.15f ||
                side.Primary?.isPressed==true || side.Secondary?.isPressed==true || side.Menu?.isPressed==true)
                side.LastUse=Time.unscaledTime;
            if (Time.unscaledTime-side.LastUse < .4f) return true;
            // An unused controller can stay connected and tracked on the table.
            if (handsFrame != Time.frameCount) { handsFrame = Time.frameCount; SubsystemManager.GetSubsystems(handSubsystems); }
            foreach (var system in handSubsystems)
                if (system.running && (left ? system.leftHand : system.rightHand).isTracked) return false;
            return true;
        }
    }
}
