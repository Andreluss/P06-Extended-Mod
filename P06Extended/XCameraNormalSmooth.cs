namespace P06X
{
    using HarmonyLib;
    using UnityEngine;

    /// <summary>
    /// The author: the camera shakes "whenever the terrain's normal changes suddenly". The game's camera looks straight at
    /// PlayerBase.CameraTarget every frame (PlayerCamera.UpdateCameraForward) and its height spring follows it. CameraTarget is
    /// rebuilt every frame in PlayerBase.UpdateCameraTarget as the player's position + the player's UP vector * 0.35 m + 0.5 m world up.
    /// On slopes the player's up snaps to each new facet's normal and his position steps onto it, so the point the camera aims at
    /// jumps at every facet edge. Camera_NormalSmooth (F12 Advanced, "Smooth Slope Changes (Experimental)", off) changes only that point:
    /// - the 0.35 m arm uses an up vector that turns toward the player's at most UpRate degrees a second,
    /// - its height follows a tracking filter that moves with the player's own vertical speed (from the physics body) and is pulled
    ///   toward the raw height over Settle seconds; the speed term may only close the gap, so it never overshoots or moves against
    ///   the raw target: it adds no motion the game's camera doesn't have, it only rounds off steps. Never more than MaxLag behind.
    /// The filter advances once per physics step with the fixed step (the player moves per physics step, with no interpolation).
    /// The first version advanced per rendered frame and estimated the vertical speed from frame differences; under uneven frame
    /// pacing the stair-stepped input made that estimate ring, worst in the air where the vertical speed is high (the author's
    /// "camera shakes when jumping with it on", and the K2 aim jolts). In the air it is now a strict pass-through: the effect fades
    /// out over Blend seconds after take-off and back in over Blend seconds after landing, starting from the raw target, so no pop.
    /// The player's physics, model and the camera's yaw are not touched.
    /// </summary>
    internal static class CameraNormalSmooth
    {
        public const float UpRate = 150f;     // deg/s
        private const float Settle = 0.07f;   // s: how fast the height filter takes a step in
        private const float MaxLag = 0.45f;   // m
        private const float Blend = 0.15f;    // s: fade out after take-off, in after landing

        private static Vector3 up = Vector3.up;
        private static float y, wgt, lastFixed;
        private static bool have;
        private static Vector3 last;
        private static PlayerBase who;

        // internal to the game's assembly
        private static readonly AccessTools.FieldRef<PlayerCamera, Transform> camTarget = AccessTools.FieldRefAccess<PlayerCamera, Transform>("Target");
        private static readonly System.Reflection.FieldInfo camState = AccessTools.Field(typeof(PlayerCamera), "CameraState");
        private static readonly int normalState = System.Convert.ToInt32(System.Enum.Parse(camState.FieldType, "Normal"));

        private static bool On => XDebug.Instance?.Camera_NormalSmooth != null && XDebug.Instance.Camera_NormalSmooth.Value;

        [HarmonyPatch(typeof(PlayerBase), "UpdateCameraTarget")]
        private static class Patch
        {
            private static void Postfix(PlayerBase __instance, PlayerCamera ___Camera)
            {
                var cam = ___Camera; var t = __instance.CameraTarget;
                if (!On || !cam || !t || camTarget(cam) != t || System.Convert.ToInt32(camState.GetValue(cam)) != normalState || __instance.GetPrefab("sonic_fast") || Time.deltaTime <= 0f)
                { have = false; return; }
                Vector3 raw = t.position, pu = __instance.transform.up;
                bool grounded = __instance.IsGrounded();
                float dt = Time.fixedDeltaTime;
                int steps = Mathf.RoundToInt((Time.fixedTime - lastFixed) / dt);
                if (!have || who != __instance || (raw - last).sqrMagnitude > 25f || steps < 0 || steps > 10)
                {
                    have = true; who = __instance; up = pu; y = raw.y; wgt = grounded ? 1f : 0f; last = raw; lastFixed = Time.fixedTime;
                    return;
                }
                last = raw; lastFixed += steps * dt;
                float vy = __instance._Rigidbody ? __instance._Rigidbody.velocity.y : 0f;
                for (int i = 0; i < steps; i++)
                {
                    wgt = Mathf.MoveTowards(wgt, grounded ? 1f : 0f, dt / Blend);
                    if (wgt <= 0f) { up = pu; y = raw.y; continue; } // in the air: the filter just follows the raw target
                    up = Vector3.RotateTowards(up, pu, UpRate * Mathf.Deg2Rad * dt, 0f);
                    float target = raw.y + (up.y - pu.y) * 0.35f;
                    float step = vy * dt, gap = target - y;
                    if (step * gap <= 0f) step = 0f; else if (Mathf.Abs(step) > Mathf.Abs(gap)) step = gap;
                    float pred = y + step;
                    y = pred + (target - pred) * (1f - Mathf.Exp(-dt / Settle));
                    if (y < target - MaxLag) y = target - MaxLag; else if (y > target + MaxLag) y = target + MaxLag;
                }
                if (wgt <= 0f) return; // strict pass-through
                Vector3 p = raw + (up - pu) * (0.35f * wgt);
                p.y = Mathf.Lerp(raw.y, y, wgt);
                t.position = p;
            }
        }
    }
}
