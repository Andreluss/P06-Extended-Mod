namespace P06X
{
    using HarmonyLib;
    using UnityEngine;

    /// <summary>
    /// The author: the camera shakes "whenever the terrain's normal changes suddenly", and on uneven ground (stairs, kerbs, small
    /// ramps, bank joints) the game's camera snaps. The game's camera looks straight at PlayerBase.CameraTarget every frame
    /// (PlayerCamera.UpdateCameraForward) and its height spring follows it. CameraTarget is rebuilt every frame in
    /// PlayerBase.UpdateCameraTarget as the player's position + the player's UP vector * 0.35 m + 0.5 m world up. On slopes the
    /// player's up snaps to each new facet's normal and his position steps onto it, so the point the camera aims at jumps at every
    /// facet edge and every stair. Camera_NormalSmooth (F12 Camera Smoothing, "Smooth Camera on Slopes and Steps", off until it
    /// passes) changes only that point, and so that the aim's RATE never steps (a step in the rate is what reads as a jolt):
    /// - the 0.35 m arm uses an up vector that follows the player's with a critically damped spring (UpTime), not a fixed turn rate;
    /// - the height is predicted with the player's vertical speed low-passed over VTime (the raw speed jumps at every facet edge;
    ///   the version K3 tested fed it in raw, which copied those jumps into the aim on route A), and the rest of the gap is closed by
    ///   a critically damped spring (YTime), whose velocity is continuous, instead of an exponential pull, whose rate jumps.
    ///   A stair period at walking speed is shorter than YTime, so a staircase reads as a slope. Never more than MaxLag behind.
    /// The filter advances once per physics step with the fixed step (the player moves per physics step, with no interpolation).
    /// In the air it is a strict pass-through: the effect fades out over Blend seconds after take-off and back in after landing
    /// (eased), starting from the raw target, so no pop. The player's physics, model and the camera's yaw are not touched.
    /// Gated (23 Dec, after botCAMS_L): on smooth curved ground the game's own aim is already smooth and the filter only added lag
    /// and overshoot (route A got worse while the stepped route B got better). So the filter acts only around a JUMP in the ground:
    /// the player's up turning faster than NormalRate deg/s or his vertical speed changing faster than VyRate m/s² in one physics
    /// step. It then holds for ActHold s and fades out over ActFade s; the rest of the time the aim is the game's own, and the filter
    /// state rides along with it, so the next jump starts from where the camera already aims (no pop either way).
    /// </summary>
    internal static class CameraNormalSmooth
    {
        private const float UpTime = 0.10f;   // s: spring time of the arm's up vector
        private const float VTime = 0.10f;    // s: low-pass of the player's vertical speed
        private const float YTime = 0.08f;    // s: spring time of the height
        private const float MaxLag = 0.6f;    // m
        private const float Blend = 0.15f;    // s: fade out after take-off, in after landing
        private const float NormalRate = 150f; // deg/s: the up turning faster than this in one step is a facet edge, not a curve
        private const float VyRate = 80f;      // m/s²: the vertical speed changing faster than this is a step, not a slope
        private const float ActHold = 0.25f, ActFade = 0.2f; // s
        private static Vector3 lastPu = Vector3.up; private static float lastVy, sinceJump = 99f;

        private static Vector3 up = Vector3.up, upV;
        private static float y, yv, vf, wgt, lastFixed;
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
                    have = true; who = __instance; up = pu; upV = Vector3.zero; y = raw.y; yv = 0f; wgt = grounded ? 1f : 0f; last = raw; lastFixed = Time.fixedTime;
                    vf = __instance._Rigidbody ? __instance._Rigidbody.velocity.y : 0f;
                    lastPu = pu; lastVy = vf; sinceJump = 99f;
                    return;
                }
                last = raw; lastFixed += steps * dt;
                float vy = __instance._Rigidbody ? __instance._Rigidbody.velocity.y : 0f;
                if (steps > 0)
                {
                    float span = steps * dt;
                    if (grounded && (Vector3.Angle(pu, lastPu) / span > NormalRate || Mathf.Abs(vy - lastVy) / span > VyRate)) sinceJump = 0f;
                    else sinceJump += span;
                    lastPu = pu; lastVy = vy;
                }
                float act = sinceJump < ActHold ? 1f : Mathf.Clamp01(1f - (sinceJump - ActHold) / ActFade);
                for (int i = 0; i < steps; i++)
                {
                    wgt = Mathf.MoveTowards(wgt, grounded ? 1f : 0f, dt / Blend);
                    if (wgt <= 0f) { up = pu; upV = Vector3.zero; y = raw.y; yv = 0f; vf = vy; continue; } // in the air: the filter just follows the raw target
                    up = Vector3.SmoothDamp(up, pu, ref upV, UpTime, Mathf.Infinity, dt).normalized;
                    vf += (vy - vf) * (1f - Mathf.Exp(-dt / VTime));
                    float target = raw.y + (up.y - pu.y) * 0.35f;
                    y += vf * dt;
                    y = Mathf.SmoothDamp(y, target, ref yv, YTime, Mathf.Infinity, dt);
                    if (y < target - MaxLag) { y = target - MaxLag; yv = Mathf.Max(yv, 0f); } else if (y > target + MaxLag) { y = target + MaxLag; yv = Mathf.Min(yv, 0f); }
                }
                if (wgt <= 0f) return; // strict pass-through
                if (act <= 0f) { up = pu; upV = Vector3.zero; y = raw.y; yv = vf; return; } // smooth ground: the game's own aim, the filter rides along
                float w = Mathf.SmoothStep(0f, 1f, wgt) * Mathf.SmoothStep(0f, 1f, act);
                Vector3 p = raw + (up - pu) * (0.35f * w);
                p.y = Mathf.Lerp(raw.y, y, w);
                t.position = p;
            }
        }
    }
}
