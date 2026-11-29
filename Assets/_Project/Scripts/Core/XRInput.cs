using UnityEngine;
using UnityEngine.XR;

namespace TennisArcade
{
    /// <summary>Thin wrapper over UnityEngine.XR.InputDevices; works with OpenXR on Quest and PC VR without extra action assets.</summary>
    public static class XRInput
    {
        public static void Haptic(XRNode node, float amplitude, float duration)
        {
            InputDevice device = InputDevices.GetDeviceAtXRNode(node);
            if (device.isValid && device.TryGetHapticCapabilities(out HapticCapabilities caps) && caps.supportsImpulse)
                device.SendHapticImpulse(0, Mathf.Clamp01(amplitude), duration);
        }

        public static bool IsPressed(XRNode node, InputFeatureUsage<bool> usage)
        {
            InputDevice device = InputDevices.GetDeviceAtXRNode(node);
            return device.isValid && device.TryGetFeatureValue(usage, out bool pressed) && pressed;
        }

        /// <summary>An analog control such as grip or trigger, 0 when the device is missing.</summary>
        public static float Axis(XRNode node, InputFeatureUsage<float> usage)
        {
            InputDevice device = InputDevices.GetDeviceAtXRNode(node);
            return device.isValid && device.TryGetFeatureValue(usage, out float value) ? value : 0f;
        }

        /// <summary>The thumbstick, zero when the device is missing.</summary>
        public static Vector2 Stick(XRNode node)
        {
            InputDevice device = InputDevices.GetDeviceAtXRNode(node);
            return device.isValid && device.TryGetFeatureValue(CommonUsages.primary2DAxis, out Vector2 value) ? value : Vector2.zero;
        }

        /// <summary>B or Y on either controller.</summary>
        public static bool AnySecondaryButton() =>
            IsPressed(XRNode.LeftHand, CommonUsages.secondaryButton) || IsPressed(XRNode.RightHand, CommonUsages.secondaryButton);
    }
}
