namespace P06X
{
    using HarmonyLib;
    using Helpers;
    using UnityEngine;

    public partial class XSonicNew
    {
        /// <summary>
        /// A second, lower hop with a flip: A in the air with the stick let go, or RB if chosen in the menu. With the stick pushed, or with something to home in on,
        /// A stays the jump dash of the game, also after the second hop.
        /// </summary>
        internal static class DoubleJump
        {
            private const float Height = 1.15f;   // of the first push of a normal jump; holding A adds nothing
            private const float StickLimit = 0.35f;

            private static bool used;

            private static bool IsStickFree =>
                new Vector2(XInput.Controls.GetAxis("Left Stick X"), XInput.Controls.GetAxis("Left Stick Y")).magnitude < StickLimit;

            [HarmonyPatch(typeof(SonicNew), "StateJumpStart")]
            private static class FirstJump
            {
                private static void Postfix() => used = false;
            }

            /// <summary>0: A with the stick let go (the jump dash and homing stay on A with the stick pushed). 1: RB.</summary>
            // The RB choice is off for now (author, 22 Dec): A with the stick let go is the only double jump button, so both bumpers dodge in the air.
            public static bool OnRB => false;

            // Moveset_DoubleJumpAfterHoming: a homing hit gives the double jump back every time (each hit needs a foe);
            // a jump dash or a missed homing gives it back once per air stretch, so dash, hop, dash, hop can't go on forever.
            private static bool afterDash;   // the jump dash gave it back and the player is in the air after it
            private static bool dashSpent;   // a jump dash already gave it back in this air stretch

            private static bool AfterHoming => XDebug.Instance.Moveset_DoubleJumpAfterHoming == null || XDebug.Instance.Moveset_DoubleJumpAfterHoming.Value;

            private static bool CanJump(SonicNew sonic)
            {
                if (used || !XDebug.Instance.Moveset_DoubleJump.Value || Time.time - XPlayerBase.LastWallJumpTime <= 0.15f) return false;
                SonicNew.State state = sonic.Get<SonicNew.State>("PlayerState");
                if (state == SonicNew.State.Jump) return true;
                if (!AfterHoming) return false;
                return state == SonicNew.State.AfterHoming ||
                       afterDash && (state == SonicNew.State.Air || state == SonicNew.State.SlowFall);
            }

            [HarmonyPatch(typeof(SonicNew), "StateAfterHomingStart")]
            private static class HomingHit
            {
                private static void Postfix() { if (AfterHoming) { used = false; afterDash = false; } }
            }

            private static void Dashed()
            {
                if (!AfterHoming || dashSpent) return;
                dashSpent = true; afterDash = true; used = false;
            }

            [HarmonyPatch(typeof(SonicNew), "StateJumpDashStart")]
            private static class JumpDash { private static void Postfix() => Dashed(); }

            [HarmonyPatch(typeof(SonicNew), "StateJumpDashSTHStart")]
            private static class JumpDashSTH { private static void Postfix() => Dashed(); }

            [HarmonyPatch(typeof(SonicNew), "StateHomingStart")]
            private static class HomingDash { private static void Postfix() => Dashed(); } // a homing that misses ends in the air like a dash

            /// <summary>In the air after a dash the game reads A no more, so the hop is read here. Landing, a rail, a spring and the like start over.</summary>
            [HarmonyPatch(typeof(SonicNew), "Update")]
            private static class AirAfterDash
            {
                private static void Postfix(SonicNew __instance)
                {
                    if (!AfterHoming) return;
                    SonicNew.State state = __instance.Get<SonicNew.State>("PlayerState");
                    if (__instance.IsGrounded() || state == SonicNew.State.Grinding || state == SonicNew.State.Spring || state == SonicNew.State.WideSpring ||
                        state == SonicNew.State.JumpPanel || state == SonicNew.State.RainbowRing || state == SonicNew.State.ChainJump || state == SonicNew.State.LightDash)
                    {
                        dashSpent = false; afterDash = false; return;
                    }
                    if (!afterDash || (state != SonicNew.State.Air && state != SonicNew.State.SlowFall)) return;
                    if (Time.timeScale == 0f || !XInput.Controls.GetButtonDown(XInput.REWIRED_A)) return;
                    if (OnRB || !CanJump(__instance) || !IsStickFree || __instance.Get<GameObject>("HomingTarget")) return;
                    Jump(__instance);
                }
            }

            [HarmonyPatch(typeof(SonicNew), "OnJumpDash")]
            private static class SecondJump
            {
                private static bool Prefix(SonicNew __instance, ref bool __result)
                {
                    if (OnRB || !CanJump(__instance) || !IsStickFree || __instance.Get<GameObject>("HomingTarget"))
                    {
                        return true;
                    }
                    Jump(__instance);
                    __result = false;
                    return false;
                }
            }

            /// <summary>RB in the air, with the RB button chosen in the menu. Called before the side dodge looks at RB.</summary>
            public static bool TryRB(PlayerBase player)
            {
                SonicNew sonic = player as SonicNew;
                if (sonic == null || !OnRB || player.IsGrounded() || !CanJump(sonic) ||
                    !XInput.Controls.GetButtonDown(XInput.REWIRED_RIGHT_BUMPER))
                {
                    return false;
                }
                Jump(sonic);
                return true;
            }

            private static void Jump(SonicNew sonic)
            {
                // Without upward speed left over, the normal jump starts with exactly its own push
                Vector3 velocity = sonic._Rigidbody.velocity;
                velocity.y = 0f;
                sonic._Rigidbody.velocity = velocity;
                sonic.StateMachine.ChangeState(sonic.GetState("StateJump"));
                used = true;
                afterDash = false;

                velocity.y = sonic.Get<Vector3>("AirMotionVelocity").y * Height;
                sonic.Set("AirMotionVelocity", velocity);
                sonic.Set("ReleasedKey", true);
                sonic._Rigidbody.velocity = velocity;
                XEffects.Instance.CreateSecondJumpFX(sonic.transform);
                PlayStyle(sonic);
            }

            // F12 "Double Jump Style" (Moveset_DoubleJumpStyle): only the animation; the jump, its height, timing, control and the ball
            // state underneath are the same for every style. A clip Sonic's animator doesn't have falls back to the back flip.
            private static readonly string[] StyleStates = { null, null, "Grind Trick", "Rainbow Trick", "Spring Jump" };
            private static void PlayStyle(SonicNew sonic)
            {
                var sw = XDebug.Instance?.Moveset_DoubleJumpStyle; int style = sw == null ? 0 : sw.Value;
                string env = System.Environment.GetEnvironmentVariable("P06X_DJ_STYLE"); int e;
                if (!string.IsNullOrEmpty(env) && int.TryParse(env, out e)) style = e;
                if (style == 1) { AirTrick.Play(sonic, AirTrick.Twist, 0.8f); return; }
                if (style >= 2 && style < StyleStates.Length && AirTrick.PlayState(sonic, StyleStates[style], 0.05f, 0.8f)) return;
                AirTrick.Play(sonic, AirTrick.Moonsault, 0.8f);
            }
        }
    }
}
