using UnityEngine;
using UnityEngine.InputSystem;
#if UNITY_STANDALONE_OSX && !UNITY_EDITOR
using System.Runtime.InteropServices;
#endif

namespace Sam11.View
{
    /// <summary>휠과 두 손가락으로 확대한 양. Mac 앱에서는 macOS에서 바로 받는다 (DC-36, unity/Native/zoom.m).</summary>
    internal static class ZoomInput
    {
#if UNITY_STANDALONE_OSX && !UNITY_EDITOR
        [DllImport("Sam11Zoom")] private static extern void Sam11ZoomStart();
        [DllImport("Sam11Zoom")] private static extern double Sam11ZoomTake();

        public static void Start() => Sam11ZoomStart();
        public static float Take(Mouse mouse) => (float)Sam11ZoomTake();
#else
        public static void Start() { }
        public static float Take(Mouse mouse) => Mathf.Clamp(mouse.scroll.ReadValue().y, -3, 3) * .16f;
#endif
    }
}
