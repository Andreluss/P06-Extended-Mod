namespace P06X
{
    using System.Collections.Generic;
    using System.Reflection;
    using System.Reflection.Emit;
    using HarmonyLib;
    using UnityEngine;

    /// <summary>
    /// Physics Rate Corrections (Other_UltraFPSFix): the slope pull while sliding, grinding and running a path. Each of these adds
    /// Vector3.Dot(gravity-ish, direction) to the speed once per physics step, not scaled by the step:
    ///     SonicNew.StateSlide:      SlideSpeed += Dot((0, -0.5, 0), forward)
    ///     PlayerBase.StateGrinding: GrindSpeed += Dot((0, -0.3, 0), rail tangent)
    ///     PlayerBase.StatePath:     PathSpeed  += Dot((0, -0.5, 0), path tangent)
    /// so at 144 Hz a downhill pulls 2.4 times harder than at 60 Hz. Each method has exactly that one Dot call; the transpiler
    /// scales its result by fixedDeltaTime * 60 when the correction is on (nothing changes at 60 Hz or with the row off).
    /// </summary>
    internal static class FdtSlopes
    {
        public static float Scale(float pull)
        {
            var x = XDebug.Instance?.Other_UltraFPSFix;
            return x != null && x.Value ? pull * Time.fixedDeltaTime * 60f : pull;
        }

        private static IEnumerable<CodeInstruction> ScaleDot(IEnumerable<CodeInstruction> code, MethodBase original)
        {
            var dot = AccessTools.Method(typeof(Vector3), nameof(Vector3.Dot), new[] { typeof(Vector3), typeof(Vector3) });
            var scale = AccessTools.Method(typeof(FdtSlopes), nameof(Scale));
            int n = 0;
            foreach (var ci in code)
            {
                yield return ci;
                if (ci.Calls(dot)) { n++; yield return new CodeInstruction(OpCodes.Call, scale); }
            }
            if (n != 1) MelonLoader.MelonLogger.Warning("Physics Rate Corrections: " + original.Name + " has " + n + " slope lines (expected 1)");
        }

        [HarmonyPatch(typeof(SonicNew), "StateSlide")]
        private static class Slide { private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> c, MethodBase m) => ScaleDot(c, m); }

        [HarmonyPatch(typeof(PlayerBase), "StateGrinding")]
        private static class Grind { private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> c, MethodBase m) => ScaleDot(c, m); }

        [HarmonyPatch(typeof(PlayerBase), "StatePath")]
        private static class Path { private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> c, MethodBase m) => ScaleDot(c, m); }
    }
}
