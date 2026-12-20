namespace P06X
{
    using HarmonyLib;
    using System.Collections.Generic;
    using System.Reflection;
    using UnityEngine;
    using Helpers;

    public partial class XPlayerBase : MonoBehaviour
    {
        private static bool IsBoosting(PlayerBase player)
        {
            return XI != null && I != null && I.I == player && XI.BoostState.IsBoosting;
        }

        [HarmonyPatch]
        public class Boost_FixedUpdate
        {
            public static IEnumerable<MethodBase> TargetMethods()
            {
                yield return AccessTools.Method(typeof(SonicNew), "FixedUpdate");
                yield return AccessTools.Method(typeof(Shadow), "FixedUpdate");
                yield return AccessTools.Method(typeof(SnowBoard), "FixedUpdate");
            }

            public static void Postfix(PlayerBase __instance)
            {
                if (XI == null || I == null || I.I != __instance) return;
                XI.HandleBoost();
            }
        }

        [HarmonyPatch]
        public class Boost_AttackLevel
        {
            public static IEnumerable<MethodBase> TargetMethods()
            {
                yield return AccessTools.Method(typeof(SonicNew), "AttackLevel");
                yield return AccessTools.Method(typeof(Shadow), "AttackLevel");
                yield return AccessTools.Method(typeof(SnowBoard), "AttackLevel");
            }

            public static void Postfix(PlayerBase __instance, ref int __result)
            {
                if (IsBoosting(__instance)) __result = Mathf.Max(__result, 1);
            }
        }

        [HarmonyPatch(typeof(PlayerBase), "RotatePlayer")]
        public class Boost_RotatePlayer
        {
            public static void Prefix(PlayerBase __instance, ref bool Override, ref float OverrideValue)
            {
                if (Override || !IsBoosting(__instance)) return;
                Override = true;
                OverrideValue = XDebug.Instance.Boost_RotSpeed.Value;
            }
        }

        /// <summary>
        /// Both triggers together reset the camera, so keep Shadow's Right Trigger moves out of it.
        /// </summary>
        [HarmonyPatch(typeof(Shadow), "Update")]
        public class Boost_ShadowTriggerActions
        {
            private static readonly MethodInfo GetButtonDown =
                AccessTools.Method(typeof(Rewired.Player), "GetButtonDown", new[] { typeof(string) });

            public static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
            {
                return instructions.MethodReplacer(GetButtonDown,
                    AccessTools.Method(typeof(Boost_ShadowTriggerActions), nameof(GetButtonDownUnlessBoosting)));
            }

            public static bool GetButtonDownUnlessBoosting(Rewired.Player controls, string button)
            {
                if (button == XInput.REWIRED_RIGHT_TRIGGER && IsLeftTriggerBoost() &&
                    controls.GetButton(XInput.REWIRED_LEFT_TRIGGER)) return false;
                return controls.GetButtonDown(button);
            }
        }
    }
}
