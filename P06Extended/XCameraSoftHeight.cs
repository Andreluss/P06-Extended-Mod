namespace P06X
{
    using System.Collections.Generic;
    using System.Reflection.Emit;
    using HarmonyLib;
    using UnityEngine;

    /// <summary>
    /// The author: the camera is shaky on slopes, it "snaps between two positions". In PlayerCamera.CameraNormalUpdate (every
    /// physics step) the camera's height is hard-clamped to the camera target's height +- Altitude (3-4 m): going down a slope the
    /// camera rides that limit, so it copies every jump and every change of vertical speed of the target at once. The target itself
    /// is moved once per rendered frame, so between frames it stands still and then jumps, and the camera jumps with it.
    /// Camera_SoftHeight (F12 "Camera: Soft Height Follow", off until proven) replaces only that clamp: the band is centred on a
    /// smoothed target height instead of the raw one. The smoothed height moves with the player's own vertical speed (physics,
    /// low-passed 0.08 s, so a steady slope is followed with almost no lag, but it never carries the smoothed height past the raw one,
    /// so there is no overshoot) and is pulled toward the raw height over 0.08 s, which takes out the frame steps and rounds off slope changes. A hard outer limit stays: never more than OuterMargin (1 m) beyond the game's
    /// own band around the raw target. Other camera states and Mach Speed are untouched.
    /// </summary>
    internal static class CameraSoftHeight
    {
        public const float OuterMargin = 1f;
        private const float FollowTime = 0.08f;   // s, pull of the smoothed height toward the raw target height
        private const float SpeedTime = 0.08f;    // s, low-pass of the player's vertical speed

        private static readonly AccessTools.FieldRef<PlayerCamera, Transform> camTarget = AccessTools.FieldRefAccess<PlayerCamera, Transform>("Target");
        private static readonly AccessTools.FieldRef<PlayerCamera, PlayerBase> camPlayer = AccessTools.FieldRefAccess<PlayerCamera, PlayerBase>("PlayerBase");
        private static readonly System.Reflection.FieldInfo camState = AccessTools.Field(typeof(PlayerCamera), "CameraState");
        private static readonly int normalState = System.Convert.ToInt32(System.Enum.Parse(camState.FieldType, "Normal"));

        private static PlayerCamera cur;
        private static PlayerCamera owner;
        private static float ts, vf, lastStep = -1f;

        private static bool On => XDebug.Instance?.Camera_SoftHeight != null && XDebug.Instance.Camera_SoftHeight.Value;

        [HarmonyPatch(typeof(PlayerCamera), "CameraNormalUpdate")]
        private static class Patch
        {
            private static void Prefix(PlayerCamera __instance) => cur = __instance;

            private static void Postfix() => cur = null;

            // the method's only Mathf.Clamp(float, float, float) is the height clamp: vector.y = Mathf.Clamp(vector.y, num6, num5)
            private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
            {
                var clamp = AccessTools.Method(typeof(Mathf), "Clamp", new[] { typeof(float), typeof(float), typeof(float) });
                var soft = AccessTools.Method(typeof(CameraSoftHeight), nameof(Clamp));
                int n = 0;
                foreach (var i in instructions)
                {
                    if (i.opcode == OpCodes.Call && i.operand as System.Reflection.MethodInfo == clamp) { i.operand = soft; n++; }
                    yield return i;
                }
                if (n != 1) MelonLoader.MelonLogger.Warning("Camera soft height: expected one height clamp, found " + n);
            }
        }

        /// <summary>v: the height step the game wants this physics step; lo/hi: the steps that keep the camera within
        /// target height +- Altitude (lo + hi = 2 (target - camera), hi - lo = 2 Altitude).</summary>
        public static float Clamp(float v, float lo, float hi)
        {
            PlayerCamera cam = cur;
            if (!On || !cam || System.Convert.ToInt32(camState.GetValue(cam)) != normalState)
            {
                lastStep = -1f;
                return Mathf.Clamp(v, lo, hi);
            }
            PlayerBase pb = camPlayer(cam); Transform tgt = camTarget(cam);
            if (!pb || !tgt || pb.GetPrefab("sonic_fast")) { lastStep = -1f; return Mathf.Clamp(v, lo, hi); }
            float dt = Time.fixedDeltaTime;
            float c = cam.transform.position.y, t = tgt.position.y, a = (hi - lo) * 0.5f;
            float vy = pb._Rigidbody ? pb._Rigidbody.velocity.y : 0f;
            if (owner != cam || lastStep < 0f || Time.fixedTime - lastStep > 0.25f || Mathf.Abs(t - ts) > 6f)
            {
                owner = cam; ts = t; vf = vy;
            }
            else
            {
                vf += (vy - vf) * (1f - Mathf.Exp(-dt / SpeedTime));
                // the speed term may only close the gap to the raw height, never carry the smoothed height past it: no overshoot
                float step = vf * dt, gap = t - ts;
                if (step * gap <= 0f) step = 0f; else if (Mathf.Abs(step) > Mathf.Abs(gap)) step = gap;
                float pred = ts + step;
                ts = pred + (t - pred) * (1f - Mathf.Exp(-dt / FollowTime));
            }
            lastStep = Time.fixedTime;
            float y = Mathf.Clamp(c + v, ts - a, ts + a);
            y = Mathf.Clamp(y, t - a - OuterMargin, t + a + OuterMargin);
            return y - c;
        }
    }
}
