namespace P06X
{
    using HarmonyLib;
    using Helpers;
    using UnityEngine;

    public partial class XSonicNew
    {
        /// <summary>
        /// A second, lower hop: A in the air with the stick let go. With the stick pushed, or with something to home in on,
        /// A stays the jump dash of the game, also after the second hop.
        /// </summary>
        private static class DoubleJump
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

            [HarmonyPatch(typeof(SonicNew), "OnJumpDash")]
            private static class SecondJump
            {
                private static bool Prefix(SonicNew __instance, ref bool __result)
                {
                    if (used || !XDebug.Instance.Moveset_DoubleJump.Value || !IsStickFree ||
                        __instance.Get<SonicNew.State>("PlayerState") != SonicNew.State.Jump ||
                        __instance.Get<GameObject>("HomingTarget"))
                    {
                        return true;
                    }

                    // Without upward speed left over, the normal jump starts with exactly its own push
                    Vector3 velocity = __instance._Rigidbody.velocity;
                    velocity.y = 0f;
                    __instance._Rigidbody.velocity = velocity;
                    __instance.StateMachine.ChangeState(__instance.GetState("StateJump"));
                    used = true;

                    velocity.y = __instance.Get<Vector3>("AirMotionVelocity").y * Height;
                    __instance.Set("AirMotionVelocity", velocity);
                    __instance.Set("ReleasedKey", true);
                    __instance._Rigidbody.velocity = velocity;
                    XEffects.Instance.CreateSecondJumpFX(__instance.transform);

                    __result = false;
                    return false;
                }
            }
        }
    }
}
