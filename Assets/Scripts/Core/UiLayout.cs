using UnityEngine;

namespace MobileFPS
{
    /// <summary>
    /// All IMGUI drawing uses a virtual canvas that is 720 units tall.
    /// Width depends on the device aspect ratio.
    /// </summary>
    public static class UiLayout
    {
        public const float RefHeight = 720f;

        public static float Scale => Mathf.Max(0.01f, Screen.height / RefHeight);
        public static float Width => Screen.width / Scale;
        public static float Height => RefHeight;

        // Safe area (notches, rounded corners) in virtual units
        public static float SafeLeft => Screen.safeArea.xMin / Scale;
        public static float SafeRight => Screen.safeArea.xMax / Scale;
        public static float SafeTop => (Screen.height - Screen.safeArea.yMax) / Scale;

        /// <summary>Screen pixel position (origin bottom-left) to virtual GUI position (origin top-left).</summary>
        public static Vector2 ScreenToVirtual(Vector2 p)
        {
            float s = Scale;
            return new Vector2(p.x / s, (Screen.height - p.y) / s);
        }

        public static void ApplyMatrix()
        {
            float s = Scale;
            GUI.matrix = Matrix4x4.Scale(new Vector3(s, s, 1f));
        }
    }
}
