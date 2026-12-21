namespace P06X
{
    using HarmonyLib;
    using System;
    using System.Collections.Generic;
    using System.Reflection;
    using UnityEngine;
    using Helpers;

    public partial class XPlayerBase : MonoBehaviour
    {
        /// <summary>
        /// "Keep Speed on Objects": springs, jump panels, rainbow rings, rails and the light dash never slow the
        /// player down. They send the player on at the object's own speed or the speed the player brought, whichever
        /// is higher, in the object's direction. A spring that points (almost) straight up keeps the game's launch,
        /// so running speed never turns into height or carries the player past the ledge it aims for.
        /// Launchers with a designed path (rainbow rings, and springs or jump panels aimed at a target point) keep
        /// the game's own flight and landing point; the speed the player brought is given back as ground speed on landing.
        /// Dash panels do the same in XPlayerBase.SpeedPanels.
        /// </summary>
        public static class ObjectSpeed
        {
            private static PlayerBase Player(PlayerManager manager) => manager.Get<PlayerBase>("Base");

            public static bool On => XDebug.Instance != null && XDebug.Instance.Moveset_KeepObjectSpeed.Value;

            // A launch whose sideways part is smaller than this share of it counts as straight up
            private const float Upright = 0.3f;

            // The sideways speed the current launch has to keep; 0 when nothing is kept
            private static float Kept;

            // The speed given back on landing after a launcher with a designed path; 0 when none
            private static float LandSpeed;

            /// <summary>Rainbow rings, and springs or jump panels aimed at a target point, fly a designed path.</summary>
            private static bool Designed(object launcher)
            {
                if (launcher is Common_RainbowRing) return true;
                if (launcher is Spring spring) return spring.TargetPosition != Vector3.zero;
                if (launcher is JumpPanel panel) return panel.TargetPosition != Vector3.zero;
                return false;
            }

            /// <summary>
            /// How fast the player moves along the ground: rails, paths and the light dash move the player
            /// without a velocity, so the game's own speed counts there.
            /// </summary>
            public static float EntrySpeed(PlayerBase player)
            {
                Vector3 velocity = player.Get<Vector3>("WorldVelocity");
                float speed = Honest(new Vector2(velocity.x, velocity.z).magnitude);
                if (player.GetState().IsInList("Grinding", "Path", "LightDash"))
                    speed = Mathf.Max(speed, player.Get<float>("CurSpeed"));
                return speed;
            }

            // ---- right after a homing attack: the speed from before it counts, not the dash's ----
            // The homing attack moves the player along a curve in a fraction of a second, so the game's measured
            // speed then can be several times what the player had; an object touched then gets the earlier speed.
            private static float PreHoming;
            private static bool InHoming;
            private static float HomingEndTime = -100f;
            private const float AfterHomingWindow = 0.3f;

            public static bool RecentHoming => InHoming || Time.time - HomingEndTime < AfterHomingWindow;

            /// <summary>The speed, at most the speed from before the homing attack when one just happened.</summary>
            public static float Honest(float speed) => RecentHoming ? Mathf.Min(speed, PreHoming) : speed;

            private static IEnumerable<MethodBase> Existing(string state)
            {
                foreach (MethodBase m in Both(state)) if (m != null) yield return m;
            }

            [HarmonyPatch]
            public class HomingStart
            {
                public static IEnumerable<MethodBase> TargetMethods() => Existing("StateHomingStart");

                public static void Prefix(PlayerBase __instance)
                {
                    Vector3 velocity = __instance._Rigidbody.velocity;
                    float speed = new Vector2(velocity.x, velocity.z).magnitude;
                    // A chain of homing attacks keeps the speed from before the first one
                    bool chain = __instance.GetState().IsInList("AfterHoming", "Homing") || RecentHoming;
                    PreHoming = chain ? Mathf.Max(PreHoming, speed) : speed;
                    InHoming = true;
                }
            }

            [HarmonyPatch]
            public class HomingEnd
            {
                public static IEnumerable<MethodBase> TargetMethods() => Existing("StateHomingEnd");

                public static void Postfix()
                {
                    InHoming = false;
                    HomingEndTime = Time.time;
                }
            }

            // ---- springs, jump panels and rainbow rings ----
            [HarmonyPatch]
            public class Launch
            {
                public static IEnumerable<MethodBase> TargetMethods()
                {
                    yield return AccessTools.Method(typeof(Spring), "StateSpringStart");
                    yield return AccessTools.Method(typeof(JumpPanel), "StateJumpPanelStart");
                    yield return AccessTools.Method(typeof(Common_RainbowRing), "StateRainbowRingStart");
                }

                public static void Prefix(PlayerManager ___PM, out float __state)
                {
                    __state = On && ___PM != null && Player(___PM) != null ? EntrySpeed(Player(___PM)) : 0f;
                }

                public static void Postfix(object __instance, PlayerManager ___PM, ref Vector3 ___LaunchVelocity, float __state)
                {
                    Kept = 0f;
                    LandSpeed = 0f;
                    if (__state <= 0f) return;

                    // A designed path is flown as the game made it; the speed comes back on landing
                    if (Designed(__instance))
                    {
                        LandSpeed = __state;
                        return;
                    }

                    Vector3 launch = ___LaunchVelocity;
                    Vector3 flat = new Vector3(launch.x, 0f, launch.z);
                    if (flat.magnitude < Upright * launch.magnitude) return;

                    Kept = Mathf.Max(flat.magnitude, __state);
                    if (__state <= flat.magnitude) return;

                    // Only the sideways part grows, the height of the arc stays the object's own
                    flat = flat.normalized * __state;
                    ___LaunchVelocity = new Vector3(flat.x, launch.y, flat.z);
                    AirSpeed.Hold(Player(___PM), __state);
                }
            }

            // The game caps the speed at the normal top speed when some launches end; that cap is skipped
            [HarmonyPatch]
            public class Flight
            {
                public static IEnumerable<MethodBase> TargetMethods()
                {
                    yield return AccessTools.Method(typeof(Spring), "StateSpring");
                    yield return AccessTools.Method(typeof(JumpPanel), "StateJumpPanel");
                    yield return AccessTools.Method(typeof(Common_RainbowRing), "StateRainbowRing");
                }

                public static void Prefix(PlayerManager ___PM, out float __state)
                {
                    __state = Kept > 0f && ___PM != null && Player(___PM) != null ? Player(___PM).Get<float>("CurSpeed") : 0f;
                }

                public static void Postfix(PlayerManager ___PM, float __state)
                {
                    if (LandSpeed > 0f && ___PM != null && Player(___PM) != null)
                    {
                        PlayerBase landed = Player(___PM);
                        string state = landed.GetState();
                        if (state == "Ground" && On && landed.Get<float>("CurSpeed") < LandSpeed)
                            landed.Set("CurSpeed", LandSpeed);
                        if (!state.IsInList("RainbowRing", "Spring", "JumpPanel")) LandSpeed = 0f;
                    }

                    if (__state <= 0f || !On) return;
                    PlayerBase player = Player(___PM);
                    float speed = player.Get<float>("CurSpeed");
                    if (speed < __state && speed < Kept) player.Set("CurSpeed", Mathf.Min(__state, Kept));
                }
            }

            // ---- rails: the speed the player lands with is kept, above the rail's own top speed too ----
            private static float RailMax = -1f;

            [HarmonyPatch(typeof(PlayerBase), "StateGrindingStart")]
            public class GrindStart
            {
                public static void Postfix(PlayerBase __instance, ref float ___GrindSpeed, ref float ___GrindSpeedMax,
                                           Vector3 ___WorldVelocity, RailData ___RailData, float ___GrindDir, float ___GrindSpeedOrg)
                {
                    if (!On || ___RailData == null) return;

                    // Onto a rail by a homing attack: the speed from before the attack, at least the rail's usual speed
                    if (RecentHoming)
                    {
                        float kept = Mathf.Max(PreHoming, ___GrindSpeedOrg);
                        if (RailMax < 0f) RailMax = ___GrindSpeedMax;
                        ___GrindSpeedMax = Mathf.Max(RailMax, kept);
                        ___GrindSpeed = kept;
                        return;
                    }

                    // The game's own formula, without its cap at the rail's top speed; landing at an angle
                    // keeps the speed along the ground too
                    float along = Mathf.Max(Vector3.Dot(___RailData.tangent * ___GrindDir, ___WorldVelocity.normalized), 0f) *
                                  ___WorldVelocity.magnitude;
                    float speed = Honest(Mathf.Max(along, new Vector2(___WorldVelocity.x, ___WorldVelocity.z).magnitude));
                    if (speed <= ___GrindSpeed) return;

                    if (RailMax < 0f) RailMax = ___GrindSpeedMax;
                    ___GrindSpeedMax = Mathf.Max(RailMax, speed);
                    ___GrindSpeed = speed;
                }
            }

            [HarmonyPatch(typeof(PlayerBase), "StateGrindingEnd")]
            public class GrindEnd
            {
                public static void Postfix(ref float ___GrindSpeedMax)
                {
                    if (RailMax < 0f) return;
                    ___GrindSpeedMax = RailMax;
                    RailMax = -1f;
                }
            }

            // ---- leaving a rail or a light dash in the air ----
            // The game's "slow fall" brings the speed down to twice the walking speed within half a second
            private static float SlowKeep;

            [HarmonyPatch(typeof(PlayerBase), "StateSlowFallStart")]
            public class SlowFallStart
            {
                public static void Postfix(PlayerBase __instance, float ___SlowFallSpeed)
                {
                    SlowKeep = On ? ___SlowFallSpeed : 0f;
                    if (SlowKeep > 0f) AirSpeed.Hold(__instance, SlowKeep);
                }
            }

            [HarmonyPatch(typeof(PlayerBase), "StateSlowFall")]
            public class SlowFall
            {
                // The game moves the speed a step toward twice the walking speed; starting from this value, the step lands on the kept speed
                public static void Prefix(ref float ___SlowFallSpeed, float ___WalkSpeed)
                {
                    float floor = ___WalkSpeed * 2f, step = Time.fixedDeltaTime * 10f;
                    if (SlowKeep <= floor || step >= 1f || !On) return;
                    ___SlowFallSpeed = (SlowKeep - floor * step) / (1f - step);
                }
            }

            // ---- the light dash along a ring row ----
            private static float DashEntry;

            private static IEnumerable<MethodBase> Both(string state)
            {
                yield return AccessTools.Method(typeof(SonicNew), state);
                yield return AccessTools.Method(typeof(Shadow), state);
            }

            private static readonly Type SonicLua = AccessTools.TypeByName("STHLua.Sonic_New_Lua");
            private static readonly Type ShadowLua = AccessTools.TypeByName("STHLua.Shadow_Lua");

            private static Type Lua(PlayerBase player) => player is Shadow ? ShadowLua : SonicLua;

            private static float Cap(PlayerBase player) => Lua(player).Get<float>("c_lightdash_speed");

            private static void SetCap(PlayerBase player, float value) => Lua(player).Set("c_lightdash_speed", value);

            [HarmonyPatch]
            public class LightDashStart
            {
                public static IEnumerable<MethodBase> TargetMethods() => Both("StateLightDashStart");

                public static void Prefix(PlayerBase __instance, out float __state)
                {
                    __state = On ? EntrySpeed(__instance) : 0f;
                }

                public static void Postfix(float __state, ref float ___Speed)
                {
                    DashEntry = __state;
                    ___Speed = Mathf.Max(___Speed, DashEntry);
                }
            }

            [HarmonyPatch]
            public class LightDash
            {
                public static IEnumerable<MethodBase> TargetMethods() => Both("StateLightDash");

                // The game holds the dash at its own top speed; for this step that top speed is the entry speed
                public static void Prefix(PlayerBase __instance, out float __state)
                {
                    __state = -1f;
                    if (DashEntry <= 0f || !On) return;
                    float cap = Cap(__instance);
                    if (DashEntry <= cap) return;
                    __state = cap;
                    SetCap(__instance, DashEntry);
                }

                public static void Postfix(PlayerBase __instance, float __state)
                {
                    if (__state >= 0f) SetCap(__instance, __state);

                    // Leaving the row on the ground sets the game's exit speed, which can be lower
                    if (DashEntry > 0f && __instance.GetState() != "LightDash" && __instance.Get<float>("CurSpeed") < DashEntry)
                        __instance.Set("CurSpeed", DashEntry);
                }
            }
        }
    }
}
