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

            private static bool CanJump(SonicNew sonic) =>
                !used && XDebug.Instance.Moveset_DoubleJump.Value && Time.time - XPlayerBase.LastWallJumpTime > 0.15f &&
                sonic.Get<SonicNew.State>("PlayerState") == SonicNew.State.Jump;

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

                velocity.y = sonic.Get<Vector3>("AirMotionVelocity").y * Height;
                sonic.Set("AirMotionVelocity", velocity);
                sonic.Set("ReleasedKey", true);
                sonic._Rigidbody.velocity = velocity;
                XEffects.Instance.CreateSecondJumpFX(sonic.transform);
                AirTrick.Play(sonic, AirTrick.Moonsault, 0.8f);
            }
        }
    }
}
