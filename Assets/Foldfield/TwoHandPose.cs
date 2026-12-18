using UnityEngine;

namespace Foldfield
{
    /// <summary>
    /// Two-hand scale and rotation for the structure root.
    /// Scale follows the distance between the controllers. Rotation follows the line between them.
    /// </summary>
    public static class TwoHandPose
    {
        public const float MinimumHandSeparation = 0.05f;

        public static float Scale(float baselineScale, float baselineDistance, float distance, float minimumScale, float maximumScale)
        {
            if (baselineDistance <= 0f)
                return Mathf.Clamp(baselineScale, minimumScale, maximumScale);

            var scale = baselineScale * (distance / baselineDistance);
            return Mathf.Clamp(scale, minimumScale, maximumScale);
        }

        public static bool TryFrame(Vector3 leftUp, Vector3 rightUp, Vector3 between, out Quaternion frame)
        {
            frame = Quaternion.identity;
            if (between.sqrMagnitude < MinimumHandSeparation * MinimumHandSeparation)
                return false;

            var axis = between.normalized;
            var up = Vector3.Slerp(leftUp, rightUp, 0.5f);
            up = Vector3.ProjectOnPlane(up, axis);
            if (up.sqrMagnitude < 0.0001f)
                return false;

            frame = Quaternion.LookRotation(axis, up.normalized);
            return true;
        }

        public static Quaternion Rotate(Quaternion baselineFrame, Quaternion currentFrame, Quaternion baselineRotation)
        {
            var delta = currentFrame * Quaternion.Inverse(baselineFrame);
            return delta * baselineRotation;
        }
    }
}
