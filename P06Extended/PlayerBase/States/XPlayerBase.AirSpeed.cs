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
        /// speed above the normal maximum fades slowly in the air. A homing attack flies at least as fast as the
        /// player came in, and after the hit they go on at the speed they had when they pressed the button:
        /// walking stays walking, running stays running. The speed from a dash or a hit lasts until landing.
        /// </summary>
        public static class AirSpeed
        {
            public const float Fade = 5f; // m/s lost per second, the same as running downhill; the game takes 35

            // The speed the player really had when the dash began
            private static float EntrySpeed;

            // The speed a dash or a homing hit keeps in the air; it does not fade below it until the player lands
            private static float Held;

            /// <summary>
            /// Keeps a launch speed (e.g. from a spring) from fading in the air until the player lands.
            /// </summary>
            public static void Hold(PlayerBase player, float speed)
            {
                if (Applies(player)) Held = Mathf.Max(Held, speed);
            }

            /// <summary>A kept speed no higher than this (the end of a light dash row, XPlayerBase.ObjectSpeed).</summary>
            public static void Limit(float speed)
            {
                if (Held > speed) Held = speed;
            }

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
                    if (EntrySpeed > 0f) Held = EntrySpeed;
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

                public static void Postfix(PlayerBase __instance)
                {
                    JustHit = true;
                    if (!Applies(__instance) || !XDebug.Instance.Moveset_AHMovement.Value) return;

                    // The homing attack moved the player without a velocity, so the hop would start from a standstill
                    Vector3 forward = __instance.transform.forward * OwnSpeed;
                    Vector3 velocity = new Vector3(forward.x, 0f, forward.z);
                    __instance.Set("AirMotionVelocity", velocity);
                    __instance._Rigidbody.velocity = velocity;
                    Held = OwnSpeed;
                }
            }

            // ---- the homing attack itself flies at least as fast as the player came in ----
            private static float HomingStartTime, HomingEntry;

            [HarmonyPatch]
            public class HomingStart
            {
                public static IEnumerable<MethodBase> TargetMethods() => Both("StateHomingStart");

                public static void Postfix(PlayerBase __instance, float ___HAStartTime)
                {
                    HomingStartTime = ___HAStartTime;
                    HomingEntry = Applies(__instance) ? OwnSpeed : 0f;
                }
            }

            [HarmonyPatch]
            public class Homing
            {
                public static IEnumerable<MethodBase> TargetMethods() => Both("StateHoming");

                // The game moves the player from the start to the target along (time / HomingTime)^2, which starts
                // from a standstill. Moving the start time back puts the player where the entry speed would have got them.
                public static void Prefix(PlayerBase __instance, ref float ___HAStartTime, float ___HomingTime,
                                          Vector3 ___HAStartPos, GameObject ___HomingTarget)
                {
                    if (HomingEntry <= 0f || !___HomingTarget || ___HomingTime <= 0f || !Applies(__instance)) return;

                    float distance = Vector3.Distance(___HAStartPos, ___HomingTarget.transform.position);
                    if (distance < 0.01f) return;

                    float time = Time.time - HomingStartTime;
                    float done = Mathf.Clamp01(Mathf.Max(time / ___HomingTime * (time / ___HomingTime),
                                                         HomingEntry * (time + Time.fixedDeltaTime) / distance));
                    // Never later than the real start, so the game's time limit for a missed target still works
                    ___HAStartTime = Mathf.Min(HomingStartTime, Time.time - ___HomingTime * Mathf.Sqrt(done));
                }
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
                // Someone who came in faster than the menu's cap goes on at their own speed
                if (hop) return Mathf.Max(Mathf.Min(speed, Mathf.Min(cap, Mathf.Max(OwnSpeed, Walk))), OwnSpeed);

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

                // The game brakes the dash after the prefix, which left it a little below the entry speed
                public static void Postfix(PlayerBase __instance, ref float ___JumpDashSpeed)
                {
                    if (!Applies(__instance) || ___JumpDashSpeed >= EntrySpeed || I.Boo["FrontalCollision"]) return;

                    ___JumpDashSpeed = EntrySpeed;
                    I.Flt["CurSpeed"] = EntrySpeed;
                    Vector3 velocity = __instance._Rigidbody.velocity;
                    Vector3 forward = __instance.transform.forward * EntrySpeed;
                    velocity = new Vector3(forward.x, velocity.y, forward.z);
                    __instance._Rigidbody.velocity = velocity;
                    __instance.Set("AirMotionVelocity", velocity);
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
                    if (__instance.IsGrounded()) Held = 0f;
                    float max = __state > 0f ? I.Flt["MaximumSpeed"] : 0f;
                    if (__state <= max || I.Boo["FrontalCollision"] || __instance.IsGrounded()) return;

                    // Letting go of the stick or steering away still brakes as before
                    Vector3 target = I.Vec["TargetDirection"];
                    if (Vector3.Dot(target, __instance.transform.forward) < 0.5f) return;

                    // The speed from a dash or a homing hit does not fade at all until the player lands
                    float floor = Mathf.Max(max, Held);
                    I.Flt["CurSpeed"] = __state > floor ? Mathf.MoveTowards(__state, floor, Fade * Time.fixedDeltaTime) : __state;
                }
            }
        }
    }
}
