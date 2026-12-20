namespace P06X
{
    using HarmonyLib;
    using System;
    using System.Collections.Generic;
    using System.Reflection;
    using UnityEngine;
    using Helpers;

    /// <summary>
    /// Patches behind the mod menu options that change a single game method.
    /// </summary>
    public static class XMenuOptions
    {
        // Cheats > Faster Chain Jump
        [HarmonyPatch(typeof(ChainJump), "Update")]
        public class ChainJump_Update
        {
            private const float InputWindowEnd = 1.15f;

            // The game accepts the jump only between c_input_cd and 1.15s after landing on the pad,
            // so show it a start time in the middle of that window for the length of this call.
            public static void Prefix(ref float ___StartTime, out float __state)
            {
                __state = ___StartTime;
                if (!XDebug.Instance.Cheat_ChainJumpZeroDelay.Value) return;

                float windowStart = ReflectionExtensions.GetLuaStruct("Common_Lua").Get<float>("c_input_cd");
                ___StartTime = Time.time - (windowStart + InputWindowEnd) / 2f;
            }

            public static void Postfix(ref float ___StartTime, float __state)
            {
                ___StartTime = __state;
            }
        }

        // Cheats > Water immunity
        [HarmonyPatch(typeof(DeathMesh), "OnTriggerEnter")]
        public class DeathMesh_OnTriggerEnter
        {
            public static bool Prefix(DeathMesh __instance)
            {
                return !(XDebug.Instance.Cheat_IgnoreWaterDeath.Value &&
                         __instance.DeathType == DeathMesh.Type.Drown);
            }
        }

        // Advanced speed control > After H. Rotation
        [HarmonyPatch(typeof(PlayerBase), "RotatePlayer")]
        [HarmonyPriority(Priority.High)] // before the boost, which leaves existing overrides alone
        public class PlayerBase_RotatePlayer
        {
            public static void Prefix(PlayerBase __instance, ref bool Override, ref float OverrideValue)
            {
                if (XDebug.Instance.SMAfterHomingRotation.Value == 1f) return;
                if (!(__instance is SonicNew || __instance is Shadow)) return;
                if (__instance.GetState() != "AfterHoming") return;

                Override = true;
                OverrideValue = XDebug.CustomSpeedMultiplier.AfterHomingRotationSpeed;
            }
        }

        // Other > FDT Fix: Mach Speed Sonic turns by a fixed angle every physics step,
        // so he turns faster than intended when the physics rate is above 60.
        [HarmonyPatch(typeof(SonicFast), "ControlRotation")]
        public class SonicFast_ControlRotation
        {
            private const float DefaultFixedDeltaTime = 1f / 60f;

            public static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
            {
                return instructions.MethodReplacer(
                    AccessTools.Method(typeof(SonicFast), nameof(SonicFast.HorizontalDir)),
                    AccessTools.Method(typeof(SonicFast_ControlRotation), nameof(ScaledHorizontalDir)));
            }

            public static float ScaledHorizontalDir(SonicFast player)
            {
                float dir = player.HorizontalDir();
                return XDebug.Instance.Other_UltraFPSFix.Value ? dir * Time.fixedDeltaTime / DefaultFixedDeltaTime : dir;
            }
        }

        // Left Trigger is the boost button, so both triggers together reset the camera. Where it can't
        // boost, it still resets the camera alone, on release and only if it wasn't used for a dodge.
        [HarmonyPatch(typeof(PlayerCamera), "UpdateCameraForward")]
        public class PlayerCamera_UpdateCameraForward
        {
            private static readonly MethodInfo GetButtonDown =
                AccessTools.Method(typeof(Rewired.Player), "GetButtonDown", new Type[] { typeof(string) });

            public static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
            {
                return instructions.MethodReplacer(GetButtonDown,
                    AccessTools.Method(typeof(PlayerCamera_UpdateCameraForward), nameof(ShouldResetCamera)));
            }

            public static bool ShouldResetCamera(Rewired.Player controls, string button)
            {
                if (XPlayerBase.IsLeftTriggerBoost())
                {
                    string other = XInput.REWIRED_RIGHT_TRIGGER;
                    return controls.GetButton(button) && controls.GetButton(other) &&
                           (controls.GetButtonDown(button) || controls.GetButtonDown(other));
                }
                // LT only waits for its release when the mod also uses it as a modifier; otherwise reset on press, as in the normal game
                XDebug x = XDebug.Instance;
                bool modifier = x.Other_CharacterSwitch.Value || (x.Moveset_Dodge.Value && x.Other_OgCameraControls.Value);
                if (!modifier) return controls.GetButtonDown(button);
                return controls.GetButtonUp(button) && !x.JustUsedLeftTrigger;
            }
        }
    }
}
