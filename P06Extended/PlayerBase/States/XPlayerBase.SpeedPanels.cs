namespace P06X
{
    using HarmonyLib;
    using Helpers;
    using UnityEngine;

    public partial class XPlayerBase
    {
        /// <summary>
        /// A speed panel of the game sets a fixed speed, which slows down whoever is already faster.
        /// Here it always adds to the speed the player brings.
        /// </summary>
        private static class SpeedPanels
        {
            private const float ExtraSpeed = 7f;
            private const float MaxSpeed = 62f;   // a panel adds nothing above this, but takes nothing away either

            private static float target;

            [HarmonyPatch(typeof(DashPanel), "OnTriggerEnter")]
            private static class Enter
            {
                private static void Prefix(Collider collider, out float __state)
                {
                    __state = 0f;
                    PlayerBase player = collider.GetComponent<PlayerBase>();
                    bool faster = XDebug.Instance.Moveset_SpeedPanels.Value;
                    if (player == null || !faster && !ObjectSpeed.On || player.GetPrefab("sonic_fast")) return;

                    // "Keep Speed on Objects" alone only keeps the speed; "Faster Speed Panels" adds to it
                    float speed = GetSpeed(player);
                    __state = faster ? Mathf.Max(speed, Mathf.Min(speed + ExtraSpeed, MaxSpeed)) : speed;
                }

                private static void Postfix(Collider collider, float __state)
                {
                    PlayerBase player = collider.GetComponent<PlayerBase>();
                    if (player == null) return;
                    target = __state;

                    // On rails and paths the panel only sets the speed, there is no state of its own
                    string state = player.GetState();
                    if (state == "Grinding") Raise(player, "GrindSpeed");
                    else if (state == "Path") Raise(player, "PathSpeed");
                }
            }

            [HarmonyPatch(typeof(DashPanel), "StateDashPanel")]
            private static class Run
            {
                private static void Postfix(DashPanel __instance)
                {
                    PlayerBase player = __instance.Get<PlayerManager>("PM").GetComponent<PlayerBase>();
                    if (target <= 0f || player.GetState() == "Hurt") return;

                    Raise(player, "CurSpeed");
                    player._Rigidbody.velocity = player._Rigidbody.velocity.normalized * player.Get<float>("CurSpeed");
                }
            }

            private static float GetSpeed(PlayerBase player)
            {
                string state = player.GetState();
                if (state == "Grinding") return player.Get<float>("GrindSpeed");
                if (state == "Path") return player.Get<float>("PathSpeed");
                return ObjectSpeed.Honest(Mathf.Max(player.Get<float>("CurSpeed"), Vector3.ProjectOnPlane(player._Rigidbody.velocity, Vector3.up).magnitude));
            }

            private static void Raise(PlayerBase player, string field)
            {
                float speed = Mathf.Max(player.Get<float>(field), target);
                player.Set(field, speed);

                // The boost sets the speed on every step, so it has to go on from the new one
                if (target > 0f && XI != null && XI.BoostState.IsBoosting && XI.BoostState.CurrentSpeed < speed)
                {
                    XI.BoostState.StartSpeed = speed;
                    XI.BoostState.TargetSpeed = Mathf.Max(speed, XI.BoostState.TargetSpeed);
                }
            }
        }
    }
}
