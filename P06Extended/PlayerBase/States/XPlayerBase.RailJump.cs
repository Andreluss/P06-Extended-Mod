namespace P06X
{
    using HarmonyLib;
    using Helpers;
    using UnityEngine;

    public partial class XPlayerBase
    {
        /// <summary>
        /// Jumping off a rail sometimes did nothing (author, 22 Dec). The rail's own trigger boxes caught Sonic again in the first
        /// tenth of a second of the jump: the game only refuses a rail it is already grinding on, and the P06X rails have tall boxes
        /// every metre or two, so a jump along the rail runs into the next box while still low (bot: 25 of 74 presses, 24 of them so).
        /// Here the rail just left is not taken again while the player still rises, for a short moment; falling back onto it works as before.
        /// Also, an A press in the first 0.05 s on a rail, which the game ignores, is kept and done as soon as the rail lets it.
        /// Other_RailJumpFix, code only, on when missing.
        /// </summary>
        private static class RailJump
        {
            private const float NoRecatch = 0.4f;   // s after leaving a rail
            private const float BufferFor = 0.15f;  // s an early A press is kept
            // A short hop (e.g. A with the stick to the side where no rail is to switch to) peaked 0.2 m up and the same rail took
            // him back 0.2 s after the press, while already falling (bot T34, rail at (103, 216, -1268)). So for this long the rail
            // just left is not taken again at all, while he is in the jump and still within this distance of where he left it, across the rail.
            // Other rails stay open, so a switch or a jump to a rail beside it works as before.
            private const float NoRecatchAtAll = 0.35f, NearRail = 0.6f;

            private static Vector3 leftPos, leftAlong;

            private static RailSystem left;
            private static float leftAt = -9f, pressedAt = -9f;
            // private to PlayerBase, so not found by name on SonicNew: looked up on PlayerBase itself
            private static readonly System.Reflection.FieldInfo fUpdateTime = AccessTools.Field(typeof(PlayerBase), "GrindUpdateTime");
            private static readonly System.Reflection.FieldInfo fRailSwitch = AccessTools.Field(typeof(PlayerBase), "RailSwitch");

            private static bool On => XDebug.Instance == null || XDebug.Instance.Other_RailJumpFix == null || XDebug.Instance.Other_RailJumpFix.Value;

            [HarmonyPatch(typeof(PlayerBase), "StateGrindingEnd")]
            private static class Leave
            {
                private static void Postfix(PlayerBase __instance)
                {
                    left = __instance.GetRailSystem();
                    leftAt = Time.time;
                    leftPos = __instance.transform.position;
                    leftAlong = __instance.transform.forward;
                    pressedAt = -9f;
                }
            }

            [HarmonyPatch(typeof(PlayerBase), "OnRailEnter")]
            private static class Enter
            {
                private static bool Prefix(PlayerBase __instance, RailSystem RailSys)
                {
                    if (!On || RailSys == null || RailSys != left || Time.time - leftAt > NoRecatch) return true;
                    if (__instance.GetState() == "Grinding") return true;
                    if (Time.time - leftAt < NoRecatchAtAll && __instance.GetState() == "Jump" &&
                        Vector3.ProjectOnPlane(__instance.transform.position - leftPos, leftAlong).magnitude < NearRail) return false;
                    return __instance._Rigidbody.velocity.y <= 0.5f; // still going up: not caught again
                }
            }

            [HarmonyPatch(typeof(PlayerBase), "Update")]
            private static class Buffer
            {
                private static void Postfix(PlayerBase __instance)
                {
                    if (!On || __instance.GetState() != "Grinding" || __instance.GetPrefab("snow_board") || __instance.GetPrefab("amy") || __instance.GetPrefab("silver")) return;
                    if (Time.timeScale == 0f || (bool)fRailSwitch.GetValue(__instance)) { pressedAt = -9f; return; }
                    bool early = (float)fUpdateTime.GetValue(__instance) <= 0.05f; // the game's Common_Lua.c_input_cd
                    if (early && XInput.Controls.GetButtonDown(XInput.REWIRED_A) && Mathf.Abs(XInput.Controls.GetAxis("Left Stick X")) < 0.2f)
                    {
                        pressedAt = Time.time;
                        return;
                    }
                    if (!early && Time.time - pressedAt < BufferFor && XInput.Controls.GetButton(XInput.REWIRED_A))
                    {
                        pressedAt = -9f;
                        __instance.SetMachineState("StateJump");
                    }
                }
            }
        }
    }
}
