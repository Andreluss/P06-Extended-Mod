namespace P06X
{
    using HarmonyLib;
    using UnityEngine;

    /// <summary>
    /// Physics Rate Corrections (Other_UltraFPSFix): the Spin Dash roll. SonicNew.StateSpinDash, rolling (SpinDashState != 0),
    /// changes the speed by a fixed amount per physics step, (slope pull - 0.05) * 2, not scaled by the step:
    ///     CurSpeed += (Vector3.Dot(new Vector3(0, -0.4, 0), forward) - 0.05) * 2;
    /// At 60 Hz that is -6 m/s² on flat ground; at 144 Hz (Ultra Smooth FPS) -14.4 m/s², so the roll stops 2.4 times sooner.
    /// After the game's step this redoes that one line scaled by fixedDeltaTime * 60 (only when the game's own result is exactly
    /// what that line gives, so anything else that changed the speed in the step is left alone) and sets the roll velocity again
    /// the way the game does. At 60 Hz nothing changes.
    /// </summary>
    [HarmonyPatch(typeof(SonicNew), "StateSpinDash")]
    internal static class FdtSpinDash
    {
        private static readonly AccessTools.FieldRef<SonicNew, int> spinState = AccessTools.FieldRefAccess<SonicNew, int>("SpinDashState");
        private static readonly AccessTools.FieldRef<PlayerBase, float> curSpeed = AccessTools.FieldRefAccess<PlayerBase, float>("CurSpeed");
        private static readonly AccessTools.FieldRef<PlayerBase, float> topSpeed = AccessTools.FieldRefAccess<PlayerBase, float>("TopSpeed");
        private static readonly AccessTools.FieldRef<PlayerBase, RaycastHit> groundHit = AccessTools.FieldRefAccess<PlayerBase, RaycastHit>("RaycastHit");

        private static bool rolling;
        private static float before;

        private static bool On => XDebug.Instance?.Other_UltraFPSFix != null && XDebug.Instance.Other_UltraFPSFix.Value && Mathf.Abs(Time.fixedDeltaTime * 60f - 1f) > 0.001f;

        private static void Prefix(SonicNew __instance)
        {
            rolling = On && spinState(__instance) != 0;
            before = curSpeed(__instance);
        }

        private static void Postfix(SonicNew __instance)
        {
            if (!rolling) return;
            rolling = false;
            if (spinState(__instance) == 0 || !__instance._Rigidbody) return;
            Vector3 fwd = __instance.transform.forward;
            float delta = (Vector3.Dot(new Vector3(0f, -0.4f, 0f), fwd) - 0.05f) * 2f, cap = topSpeed(__instance) * 2f;
            float game = Mathf.Clamp(before + delta, 0f, cap);
            if (Mathf.Abs(curSpeed(__instance) - game) > 0.0001f) return;
            float v = Mathf.Clamp(before + delta * Time.fixedDeltaTime * 60f, 0f, cap);
            curSpeed(__instance) = v;
            __instance._Rigidbody.velocity = Vector3.ProjectOnPlane(fwd, groundHit(__instance).normal) * v;
        }
    }
}
