using UnityEngine;

namespace Foldfield
{
    /// <summary>
    /// Reads Meta controller state when the native plugin is present.
    /// The Linux editor has no OVRPlugin library, and a missing library must not stop input.
    /// </summary>
    static class OvrInput
    {
        static bool s_missing;

        public static bool Get(OVRInput.Button button, OVRInput.Controller controller)
        {
            if (s_missing)
                return false;

            try
            {
                return OVRInput.Get(button, controller);
            }
            catch (System.DllNotFoundException)
            {
                s_missing = true;
                return false;
            }
        }

        public static Vector2 Get(OVRInput.Axis2D axis, OVRInput.Controller controller)
        {
            if (s_missing)
                return Vector2.zero;

            try
            {
                return OVRInput.Get(axis, controller);
            }
            catch (System.DllNotFoundException)
            {
                s_missing = true;
                return Vector2.zero;
            }
        }
    }
}
