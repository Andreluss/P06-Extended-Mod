namespace P06X
{
    using HarmonyLib;
    using Helpers;
    using UnityEngine;
    using System;

    public partial class XPlayerBase
    {
        #region VDodge Helpers

        public Vector3 RealRight()
        {
            Vector3 groundNormal = I.RcH["RaycastHit"].normal;
            if (groundNormal == Vector3.zero)
            {
                return I.I.transform.right;
            }
            return Vector3.ProjectOnPlane(Vector3.Cross(groundNormal, I.I.transform.forward), groundNormal).normalized;
        }

        public static bool CanVDodge(ref int direction, ref string buttonName)
        {
            if (!XDebug.Instance.Moveset_Dodge.Value || !CheckGameState()) return false;
            // The snowboard has no path state or air motion to dodge with
            if (I.I.GetPrefab("snow_board")) return false;
            // The next dodge may begin while the last one runs out
            if (XI.VDodge.IsVDodging ? !XI.VDodge.Stopped : I.Boo["LockControls"]) return false;

            // LB/RB can be set to only turn the camera, and then the dodge needs LT as well
            bool isHoldingTrigger = XInput.Controls.GetButton(XInput.REWIRED_LEFT_TRIGGER);
            if (XDebug.Instance.Other_OgCameraControls.Value && !isHoldingTrigger) return false;

            bool inAir = !I.I.IsGrounded();
            // With Air Dodge Hop, one dodge per time in the air, so it can't be chained into flying
            if (inAir && XDebug.Instance.Moveset_AirDodgeHop.Value && XI.VDodge.UsedInAir) return false;

            // Set the dodge direction info, based on the button pressed & camera direction.
            float dot = Vector3.Dot(I.I.transform.forward, I.Camera.transform.forward);
            if (inAir && XSonicNew.DoubleJump.OnRB && I.I is SonicNew)
            { // RB is Sonic's double jump in the air: LB dodges to where the stick points, left without a direction
                if (!XInput.Controls.GetButtonDown(XInput.REWIRED_LEFT_BUMPER)) return false;
                float stick = XInput.Controls.GetAxis(XInput.REWIRED_LS_X);
                bool right = stick > 0.35f;
                direction = right == (dot >= 0f) ? 1 : -1;
                buttonName = XInput.REWIRED_LEFT_BUMPER;
                if (isHoldingTrigger) XDebug.Instance.JustUsedLeftTrigger = true;
                return true;
            }
            if (XInput.Controls.GetButtonDown(XInput.REWIRED_RIGHT_BUMPER))
            {
                direction = ((dot >= 0f) ? 1 : (-1));
                buttonName = XInput.REWIRED_RIGHT_BUMPER;
                if (isHoldingTrigger) XDebug.Instance.JustUsedLeftTrigger = true;
                return true;
            }
            else if (XInput.Controls.GetButtonDown(XInput.REWIRED_LEFT_BUMPER))
            {
                direction = ((dot >= 0f) ? (-1) : 1);
                buttonName = XInput.REWIRED_LEFT_BUMPER;
                if (isHoldingTrigger) XDebug.Instance.JustUsedLeftTrigger = true;
                return true;
            }
            return false;
        }

        #endregion

        #region VDodge Patch

        [HarmonyPatch(typeof(Rewired.Player), "GetButton", new Type[] { typeof(string) })]
        public class Rewired_Player_GetButton
        {
            public static void Postfix(Rewired.Player __instance, ref bool __result, string actionName)
            {
                // Take away (hide from camera script) the button press if it's being used as a dodge trigger 
                if (XI == null || actionName != XI.VDodge.ButtonName || XI.VDodge.ButtonReleased) return;

                // If the button have been released, stop blocking the button.
                if (!__result)
                {
                    Debug.Log("Dodge Button Released (button name: " + XI.VDodge.ButtonName + ")");
                    XI.VDodge.ButtonReleased = true;
                    return;
                }

                // Otherwise (when the button is still pressed), block it.
                __result = false;
            }
        }

        #endregion
    }
}