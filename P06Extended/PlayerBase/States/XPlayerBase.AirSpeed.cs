namespace P06X
{
    using HarmonyLib;
    using System.Collections.Generic;
    using System.Reflection;
    using UnityEngine;
    using Helpers;

    public partial class XPlayerBase : MonoBehaviour
    {
        /// <summary>
        /// "Keep Speed in the Air": a jump dash never slows down someone who comes in faster than it, and the
        /// speed above the normal maximum fades slowly in the air. After a homing hit the player gets back the
        /// speed they had when they pressed the button: walking stays walking, running stays running.
        /// </summary>
        public static class AirSpeed
        {
            public const float Fade = 5f; // m/s lost per second, the same as running downhill; the game takes 35

            // The speed the player really had when the dash began
            private static float EntrySpeed;

            private static bool Applies(PlayerBase player)
            {
                return XI != null && I != null && I.I == player && XDebug.Instance.Moveset_KeepAirSpeed.Value &&
                       (player is SonicNew || player is Shadow);
            }

            private static IEnumerable<MethodBase> Both(string state)
            {
                yield return AccessTools.Method(typeof(SonicNew), state);
                yield return AccessTools.Method(typeof(Shadow), state);
            }

            [HarmonyPatch]
            public class DashStart
            {
                public static IEnumerable<MethodBase> TargetMethods()
                {
                    foreach (MethodBase m in Both("StateJumpDashStart")) yield return m;
                    foreach (MethodBase m in Both("StateJumpDashSTHStart")) yield return m;
                }

                public static void Prefix(PlayerBase __instance)
                {
                    Vector3 velocity = __instance._Rigidbody.velocity;
                    EntrySpeed = Applies(__instance) ? new Vector2(velocity.x, velocity.z).magnitude : 0f;
                }
            }

            // ---- after a hit the player goes on at the speed they had when they pressed the button ----
            private const float Regain = 50f; // m/s per second
            private const float Walk = 5f; // someone who stood still can still steer the hop

            // The player's own speed before the homing attack; a chain of attacks remembers the speed from before the first one
            private static float OwnSpeed;
            private static bool JustHit;

            [HarmonyPatch]
            public class AttackStart
            {
                public static IEnumerable<MethodBase> TargetMethods()
                {
                    foreach (MethodBase m in Both("StateJumpDashStart")) yield return m;
                    foreach (MethodBase m in Both("StateJumpDashSTHStart")) yield return m;
                    foreach (MethodBase m in Both("StateHomingStart")) yield return m;
                }

                public static void Prefix(PlayerBase __instance)
                {
                    if (!Applies(__instance)) return;
                    string from = __instance.GetState();
                    if (from.IsInList("JumpDash", "JumpDashSTH", "Homing")) return;

                    Vector3 velocity = __instance._Rigidbody.velocity;
                    float speed = new Vector2(velocity.x, velocity.z).magnitude;
                    OwnSpeed = from == "AfterHoming" ? Mathf.Max(OwnSpeed, speed) : speed;
                }
            }

            [HarmonyPatch]
            public class HitStart
            {
                public static IEnumerable<MethodBase> TargetMethods() => Both("StateAfterHomingStart");

                public static void Postfix() => JustHit = true;
            }

            /// <summary>
            /// The running speed for this step of "After Homing Movement".
            /// </summary>
            /// <param name="speed">The speed before the game set it to zero.</param>
            /// <param name="cap">The "AHM Max Speed" from the menu.</param>
            public static float AfterHoming(PlayerBase player, float speed, float cap)
            {
                if (!Applies(player)) return Mathf.Min(speed, cap);

                // The dash is faster than the player was, and none of that may be left after the hit
                if (JustHit) speed = Mathf.Min(speed, OwnSpeed);
                JustHit = false;

                float time = Time.time - player.Get<float>("AHEnterTime");
                bool hop = time <= 0.25f || time <= 0.5f && player.Get<bool>("HAPressed");
                if (hop) return Mathf.Min(speed, Mathf.Min(cap, Mathf.Max(OwnSpeed, Walk)));

                if (I.Vec["TargetDirection"].magnitude < 0.1f)
                {
                    OwnSpeed = Mathf.MoveTowards(OwnSpeed, 0f, Regain * Time.fixedDeltaTime);
                }
                else if (speed < OwnSpeed && !I.Boo["FrontalCollision"] &&
                         Vector3.Dot(I.Vec["TargetDirection"], player.transform.forward) > 0.5f)
                {
                    speed = Mathf.MoveTowards(speed, OwnSpeed, Regain * Time.fixedDeltaTime);
                }
                return Mathf.Min(speed, Mathf.Max(cap, OwnSpeed));
            }

            [HarmonyPatch]
            public class Dash
            {
                public static IEnumerable<MethodBase> TargetMethods() => Both("StateJumpDash");

                public static void Prefix(PlayerBase __instance, ref float ___JumpDashSpeed)
                {
                    if (Applies(__instance)) ___JumpDashSpeed = Mathf.Max(___JumpDashSpeed, EntrySpeed);
                }
            }

            // The other dash type from the game's settings
            [HarmonyPatch]
            public class DashSTH
            {
                public static IEnumerable<MethodBase> TargetMethods() => Both("StateJumpDashSTH");

                public static void Prefix(PlayerBase __instance)
                {
                    if (Applies(__instance)) I.Flt["CurSpeed"] = Mathf.Max(I.Flt["CurSpeed"], EntrySpeed);
                }

                public static void Postfix(PlayerBase __instance)
                {
                    if (Applies(__instance) && !I.Boo["FrontalCollision"])
                        I.Flt["CurSpeed"] = Mathf.Max(I.Flt["CurSpeed"], EntrySpeed);
                }
            }

            [HarmonyPatch(typeof(PlayerBase), "AccelerationSystem")]
            public class Acceleration
            {
                public static void Prefix(PlayerBase __instance, out float __state)
                {
                    __state = Applies(__instance) ? I.Flt["CurSpeed"] : 0f;
                }

                public static void Postfix(PlayerBase __instance, float __state)
                {
                    float max = __state > 0f ? I.Flt["MaximumSpeed"] : 0f;
                    if (__state <= max || I.Boo["FrontalCollision"] || __instance.IsGrounded()) return;

                    // Letting go of the stick or steering away still brakes as before
                    Vector3 target = I.Vec["TargetDirection"];
                    if (Vector3.Dot(target, __instance.transform.forward) < 0.5f) return;

                    I.Flt["CurSpeed"] = Mathf.MoveTowards(__state, max, Fade * Time.fixedDeltaTime);
                }
            }
        }
    }
}
