namespace P06X
{
    using HarmonyLib;
    using UnityEngine;

    /// <summary>
    /// The author: the camera shakes "whenever the terrain's normal changes suddenly". The game's camera looks straight at
    /// PlayerBase.CameraTarget every frame (PlayerCamera.UpdateCameraForward) and its height spring follows it. CameraTarget is
    /// rebuilt every frame in PlayerBase.UpdateCameraTarget as the player's position + the player's UP vector * 0.35 m + 0.5 m world up.
    /// On the palace slopes the player's up snaps to each new facet's normal and his position steps onto it, so the point the
    /// camera aims at jumps at every facet edge. Camera_NormalSmooth (code only, on when missing) changes only that point:
    /// - the 0.35 m arm uses an up vector that turns toward the player's at most UpRate degrees a second,
    /// - its height follows through a tracking filter (position and vertical speed), so a steady slope is followed with no lag,
    ///   and only the sudden steps are rounded off, never more than MaxLag metres behind.
    /// The player's physics, model and the camera's yaw are not touched; horizontal position is never filtered.
    /// </summary>
    internal static class CameraNormalSmooth
    {
        public const float UpRate = 150f;     // deg/s
        private const float Settle = 0.07f;   // s: how fast the height filter takes a step in
        private const float MaxLag = 0.45f;   // m

        private static Vector3 up = Vector3.up;
        private static float y, vy;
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
                if (!have || who != __instance || (raw - last).sqrMagnitude > 25f)
                {
                    have = true; who = __instance; up = pu; y = raw.y; vy = 0f; last = raw;
                    return;
                }
                last = raw;
                float dt = Time.deltaTime;
                up = Vector3.RotateTowards(up, pu, UpRate * Mathf.Deg2Rad * dt, 0f);
                Vector3 p = raw + (up - pu) * 0.35f;

                // alpha-beta tracking of the height: a ramp is followed exactly, a step is spread over about Settle seconds
                float a = 1f - Mathf.Exp(-dt / Settle), b = a * a * 0.5f;
                float pred = y + vy * dt, r = p.y - pred;
                y = pred + a * r; vy += b * r / dt;
                if (y < p.y - MaxLag) y = p.y - MaxLag; else if (y > p.y + MaxLag) y = p.y + MaxLag;
                p.y = y;
                t.position = p;
            }
        }
    }
}
