namespace P06X
{
    using System;
    using System.Collections.Generic;
    using System.Reflection;
    using HarmonyLib;
    using UnityEngine;
    using Helpers;

    /// <summary>
    /// "Edge Teeter": the game only checks for a ledge in front of the player when a brake or a kick ends, so
    /// stopping at an edge, or walking slowly into one, never shows the balancing animation. This runs the game's own
    /// check every frame on the ground while the player is slow, and switches to the game's own edge state.
    /// Running at speed goes over the edge as before. Holding the stick toward the edge after the teeter walks off.
    /// </summary>
    public static class EdgeTeeter
    {
        public static bool On => XDebug.Instance != null && XDebug.Instance.Moveset_EdgeTeeter.Value;

        // At or below this speed the player counts as stopping or walking
        public const float SlowSpeed = 6f;

        // After a teeter the player doesn't teeter again until he has moved this far from the spot, so he can walk off
        private const float RestDistance = 1f;

        private static readonly Type[] Characters =
            { typeof(SonicNew), typeof(Shadow), typeof(Blaze), typeof(MetalSonic), typeof(Omega), typeof(Princess) };

        private static readonly Dictionary<Type, MethodInfo[]> Methods = new Dictionary<Type, MethodInfo[]>();

        private static PlayerBase LastPlayer;
        private static Vector3 LastSpot;
        private static bool Resting;

        private static MethodInfo[] Of(Type type)
        {
            if (!Methods.TryGetValue(type, out MethodInfo[] found))
            {
                MethodInfo state = AccessTools.DeclaredMethod(type, "StateEdgeDanger");
                found = state != null ? new[] { state } : null;
                Methods[type] = found;
            }
            return found;
        }

        /// <summary>
        /// The ledge probe. The game's own looks only 0.3 m ahead and 0.5 m down, which a walking player passes over
        /// between two frames, any lip or bevel at the edge counts as floor, and so does water below. This one looks farther ahead the faster
        /// the player walks, and deeper; a wall or a raised rim in front is not a ledge.
        /// </summary>
        // The game's collision layers, without water: a slow player sinks in it, so water below is a drop too
        private static int Mask => LayerMask.GetMask("Default", "Ignore Raycast", "UI", "PlayerCollision", "PlayerCollisionObject",
                                                     "BreakableObj", "Object/PlayerOnlyCol", "Vehicle");

        // False positives are much worse than misses: teetering in the middle of a floor freezes the player.
        // So every check below must agree before it counts as an edge, and anything unclear means "no edge".
        public static bool AtEdge(PlayerBase player, float speed)
        {
            if (!player.IsGrounded() || player.InvokeFunc<bool>("ShouldAlignOrFall", true)) return false;

            Transform t = player.transform;
            // Only on near-level ground: tubes, loops, walls and slopes never teeter
            if (Vector3.Angle(t.up, Vector3.up) > 20f) return false;

            Vector3 from = t.position + t.up * 0.5f;
            // The floor under the player must be one this probe can see; if not, it can't judge an edge either
            if (!Physics.Raycast(from, -t.up, 1.5f, Mask, QueryTriggerInteraction.Ignore)) return false;

            Vector3 dir = Vector3.ProjectOnPlane(player._Rigidbody.velocity, t.up);
            dir = dir.magnitude > 0.5f ? dir.normalized : t.forward;
            float ahead = 0.45f + speed * 0.1f;
            if (Physics.Linecast(from, from + dir * (ahead + 0.3f), Mask, QueryTriggerInteraction.Ignore)) return false;

            // A real drop: nothing within 3 m below, straight ahead and a little to both sides
            Vector3 side = Vector3.Cross(t.up, dir).normalized * 0.35f;
            foreach (Vector3 offset in new[] { Vector3.zero, side, -side })
                if (Physics.Raycast(from + dir * ahead + offset, -t.up, 3f, Mask, QueryTriggerInteraction.Ignore)) return false;
            return true;
        }

        // The edge must be seen this many physics frames in a row
        private const int ConfirmFrames = 4;
        private static int Seen;

        [HarmonyPatch]
        public class Check
        {
            public static IEnumerable<MethodBase> TargetMethods()
            {
                foreach (Type type in Characters)
                {
                    MethodInfo update = AccessTools.DeclaredMethod(type, "FixedUpdate");
                    if (update != null && Of(type) != null) yield return update;
                }
            }

            public static void Postfix(PlayerBase __instance)
            {
                if (!On || __instance == null) return;
                string state = __instance.GetState();

                // Remember where the last teeter was, so holding the stick there walks off
                if (state == "EdgeDanger")
                {
                    LastPlayer = __instance;
                    LastSpot = __instance.transform.position;
                    Resting = true;
                    return;
                }
                if (Resting && (LastPlayer != __instance || (__instance.transform.position - LastSpot).magnitude > RestDistance))
                    Resting = false;
                if (state != "Ground" || Resting) { Seen = 0; return; }

                float speed = __instance.Get<float>("CurSpeed");
                if (speed > SlowSpeed) { Seen = 0; return; }

                MethodInfo[] methods = Of(__instance.GetType());
                if (methods == null || !AtEdge(__instance, speed)) { Seen = 0; return; }
                if (++Seen < ConfirmFrames) return;
                Seen = 0;

                var edge = (StateMachine.PlayerState)Delegate.CreateDelegate(typeof(StateMachine.PlayerState), __instance, methods[0]);
                __instance.StateMachine.ChangeState(edge);
            }
        }
    }
}
