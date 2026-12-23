using System;

namespace ControllerDirection
{
    /// <summary>Pure maths without Unity types, so it can be tested outside the game. Angles in degrees.</summary>
    public static class HeadingMath
    {
        // |forward.y| where the "up" axis starts to take over (about 60 degrees of tilt) and fully has (about 76).
        private const float BlendStart = 0.87f;
        private const float BlendEnd = 0.97f;

        /// <summary>
        /// Horizontal heading of a controller from its forward and up axes (0 = +Z, 90 = +X, like Unity's yaw).
        /// Forward has no usable horizontal part when it points straight up or down, so near vertical the
        /// controller's up axis is used instead: it leans backwards when pointing up and forwards when pointing down.
        /// </summary>
        public static bool TryGetYaw(float fx, float fy, float fz, float ux, float uz, out float yaw)
        {
            float t = Clamp01((Math.Abs(fy) - BlendStart) / (BlendEnd - BlendStart));
            float w = t * t * (3f - 2f * t);
            float s = fy > 0f ? -1f : 1f;
            float x = (1f - w) * fx + w * s * ux;
            float z = (1f - w) * fz + w * s * uz;
            yaw = 0f;
            float lengthSquared = x * x + z * z;
            if (!(lengthSquared > 1e-4f) || float.IsInfinity(lengthSquared)) return false; // also catches NaN
            yaw = (float)(Math.Atan2(x, z) * 180.0 / Math.PI);
            return true;
        }

        /// <summary>Wraps an angle to -180..180.</summary>
        public static float Wrap(float angle)
        {
            angle %= 360f;
            if (angle > 180f) angle -= 360f;
            if (angle < -180f) angle += 360f;
            return angle;
        }

        /// <summary>Turns from one angle towards another the short way round, by at most maxStep.</summary>
        public static float MoveTowards(float from, float to, float maxStep)
        {
            float delta = Wrap(to - from);
            if (Math.Abs(delta) <= maxStep) return Wrap(to);
            return Wrap(from + (delta > 0f ? maxStep : -maxStep));
        }

        private static float Clamp01(float v) => v < 0f ? 0f : v > 1f ? 1f : v;
    }
}
