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
        /// The game leaves After Homing (the hop after a homing hit) only on landing. If something holds the player
        /// in the air in that state (a target that vanished, a zero velocity), they would hang there for good.
        /// Moveset_AfterHomingUnstick (on): after 1.5 s in After Homing, if the player has moved less than 0.3 m
        /// in the last 0.5 s, they drop into the normal fall. A long After Homing fall that moves is left alone.
        /// </summary>
        public static class AfterHomingUnstick
        {
            private const float MinTime = 1.5f, Window = 0.5f, MinMove = 0.3f;

            private static float checkTime;
            private static Vector3 checkPos;

            private static bool On => XDebug.Instance?.Moveset_AfterHomingUnstick == null || XDebug.Instance.Moveset_AfterHomingUnstick.Value;

            [HarmonyPatch]
            public class Watch
            {
                public static IEnumerable<MethodBase> TargetMethods()
                {
                    yield return AccessTools.Method(typeof(SonicNew), "StateAfterHoming");
                    yield return AccessTools.Method(typeof(Shadow), "StateAfterHoming");
                }

                public static void Postfix(PlayerBase __instance)
                {
                    if (!On || __instance.GetState() != "AfterHoming") return;
                    float since = Time.time - __instance.Get<float>("AHEnterTime");
                    Vector3 pos = __instance.transform.position;
                    if (since < MinTime - Window)
                    {
                        // a fresh hop (or a new hit): start the movement check over
                        checkTime = Time.time + Window; checkPos = pos;
                        return;
                    }
                    if (Time.time < checkTime) return;
                    bool still = (pos - checkPos).magnitude < MinMove;
                    checkTime = Time.time + Window; checkPos = pos;
                    if (!still || since < MinTime || __instance.IsGrounded()) return;
                    Debug.Log("P06X: After Homing held " + since.ToString("0.0") + " s at " + pos.ToString("0.0") + " without moving, dropping to the fall");
                    __instance.SetMachineState("StateAir");
                }
            }
        }
    }
}
