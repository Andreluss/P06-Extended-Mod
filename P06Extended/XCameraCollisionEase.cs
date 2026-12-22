namespace P06X
{
    using HarmonyLib;
    using UnityEngine;

    /// <summary>
    /// The camera's wall check pulls it in front of anything between it and the player at once, and its spring throws it back out the
    /// next step. Running past thin detail (the palace's collision sheets, rails, posts) that gave 5-7 m zoom pumps every few frames
    /// (hunter bot, riverbed edge, ways 213-218: up to 11 in 3 s). Camera_CollisionEase (code only, on when missing):
    /// - the pull-in still happens at once, so the camera never stays inside a wall,
    /// - but for a second after a pull-in the distance may grow back only at GrowRate m/s,
    /// - and a pull-in that comes after clear steps is held back for one physics step: if the next step is clear again it never happened.
    /// Rotation is not touched: the camera still looks at the player from wherever it is.
    /// </summary>
    internal static class CameraCollisionEase
    {
        public const float GrowRate = 6f;      // m/s the distance may come back after a pull-in
        private const float HoldFor = 1f;      // s after the last pull-in that the slow growth applies
        private const float Shortened = 0.3f;  // m: less than this is not a pull-in

        private static float allowed = -1f, lastHit = -9f;
        private static int clearSteps;
        private static bool held;
        private static Vector3 lastTarget;

        private static bool On => XDebug.Instance?.Camera_CollisionEase == null || XDebug.Instance.Camera_CollisionEase.Value;

        [HarmonyPatch(typeof(PlayerCamera), "CameraCollision")]
        private static class Patch
        {
            private static void Prefix(PlayerCamera __instance, out Vector3 __state) => __state = __instance.transform.position;

            private static void Postfix(PlayerCamera __instance, Transform ___Target, Vector3 __state)
            {
                if (!On || !___Target) { allowed = -1f; return; }
                Vector3 target = ___Target.position, after = __instance.transform.position;
                float before = Vector3.Distance(__state, target), now = Vector3.Distance(after, target);
                if (allowed < 0f || (target - lastTarget).sqrMagnitude > 25f) { allowed = now; lastTarget = target; clearSteps = 0; held = false; return; }
                lastTarget = target;

                if (now < before - Shortened)
                {
                    // a pull-in: after clear steps, wait one step to see if it lasts
                    if (!held && clearSteps >= 2)
                    {
                        held = true;
                        __instance.transform.position = __state;
                        return;
                    }
                    held = false; clearSteps = 0;
                    allowed = now; lastHit = Time.time;
                    return;
                }
                held = false; clearSteps++;

                if (Time.time - lastHit < HoldFor && now > allowed)
                {
                    float limit = allowed + GrowRate * Time.fixedDeltaTime;
                    if (now > limit)
                    {
                        __instance.transform.position = target + (after - target) / now * limit;
                        now = limit;
                    }
                }
                allowed = now;
            }
        }
    }
}
