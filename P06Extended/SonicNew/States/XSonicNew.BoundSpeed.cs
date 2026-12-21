namespace P06X
{
    using HarmonyLib;
    using UnityEngine;
    using Helpers;

    public partial class XSonicNew
    {
        /// <summary>
        /// "Bound Keeps Speed": Sonic's bound attack (X in the air) keeps the speed he had going in, through the dive,
        /// every bounce and the landing, instead of losing 4 m/s at each bounce. The height of the bounces is the game's own.
        /// Pulling the stick back still slows him down.
        /// </summary>
        public static class BoundSpeed
        {
            public static bool On => XDebug.Instance != null && XDebug.Instance.Moveset_BoundKeepSpeed.Value;

            // The speed the current bound attack keeps; 0 when none
            private static float Kept;

            [HarmonyPatch(typeof(SonicNew), "StateBoundAttackStart")]
            public class Start
            {
                public static void Prefix(SonicNew __instance)
                {
                    Vector3 velocity = __instance._Rigidbody.velocity;
                    Kept = On ? Mathf.Max(new Vector2(velocity.x, velocity.z).magnitude, __instance.Get<float>("CurSpeed")) : 0f;
                }
            }

            [HarmonyPatch(typeof(SonicNew), "StateBoundAttack")]
            public class During
            {
                public static void Postfix(SonicNew __instance)
                {
                    if (Kept <= 0f || !On) return;

                    // Steering against the motion lowers the kept speed
                    Vector3 target = __instance.Get<Vector3>("TargetDirection");
                    float speed = __instance.Get<float>("CurSpeed");
                    if (target.magnitude > 0.1f && Vector3.Dot(target.normalized, __instance.transform.forward) < -0.5f)
                    {
                        Kept = Mathf.Min(Kept, speed);
                        return;
                    }
                    if (speed >= Kept) return;

                    __instance.Set("CurSpeed", Kept);
                    if (__instance.GetState() != "BoundAttack") return;
                    Vector3 flat = __instance.transform.forward * Kept;
                    Vector3 air = __instance.Get<Vector3>("AirMotionVelocity");
                    air = new Vector3(flat.x, air.y, flat.z);
                    __instance.Set("AirMotionVelocity", air);
                    __instance._Rigidbody.velocity = new Vector3(flat.x, __instance._Rigidbody.velocity.y, flat.z);
                }
            }

            // Anything else than the bound attack ends it
            [HarmonyPatch(typeof(SonicNew), "StateBoundAttackEnd")]
            public class End
            {
                public static void Postfix() => Kept = 0f;
            }
        }
    }
}
