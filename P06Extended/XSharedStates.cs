namespace P06X
{
    using HarmonyLib;
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Reflection;
    using UnityEngine;

    /// <summary>
    /// Lets every character use chain jumps, ropes, vines and orcas, and gives waterslides a pose.
    ///
    /// Each character has its own State enum, and the game throws when an object asks for a state
    /// that isn't in it. Harmony can't add enum values, so the character gets a stand-in state
    /// that it does have, and GetState still reports the name the object asked for.
    /// </summary>
    public static class XSharedStates
    {
        // Like the states it replaces, this one blocks the character's moves while LockControls
        // is on, and allows the air moves afterwards.
        private const string StandIn = "WideSpring";

        private static readonly string[] SharedStates = { "ChainJump", "Rope", "Tarzan", "Orca" };

        private static readonly Dictionary<Type, HashSet<string>> OwnStates = new Dictionary<Type, HashSet<string>>();

        private static PlayerBase _player;
        private static string _state;

        private static HashSet<string> GetOwnStates(PlayerBase player)
        {
            Type type = player.GetType();
            if (!OwnStates.TryGetValue(type, out HashSet<string> states))
            {
                Type stateEnum = type.GetNestedType("State", BindingFlags.Public | BindingFlags.NonPublic);
                states = new HashSet<string>(stateEnum != null ? Enum.GetNames(stateEnum) : new string[0]);
                OwnStates[type] = states;
            }
            return states;
        }

        private static IEnumerable<MethodBase> GetOverrides(string methodName)
        {
            return typeof(PlayerBase).Assembly.GetTypes()
                .Where(type => type.IsSubclassOf(typeof(PlayerBase)))
                .Select(type => AccessTools.DeclaredMethod(type, methodName))
                .Where(method => method != null);
        }

        [HarmonyPatch]
        public class Character_SetState
        {
            public static IEnumerable<MethodBase> TargetMethods() => GetOverrides("SetState");

            public static void Prefix(PlayerBase __instance, ref string __0)
            {
                HashSet<string> ownStates = GetOwnStates(__instance);
                if (SharedStates.Contains(__0) && !ownStates.Contains(__0) && ownStates.Contains(StandIn))
                {
                    _player = __instance;
                    _state = __0;
                    __0 = StandIn;
                }
                else if (_player == __instance)
                {
                    _player = null;
                }
            }
        }

        [HarmonyPatch]
        public class Character_GetState
        {
            public static IEnumerable<MethodBase> TargetMethods() => GetOverrides("GetState");

            public static void Postfix(PlayerBase __instance, ref string __result)
            {
                // Characters leave a state by setting the enum directly, so check that it is still the stand-in
                if (__result == StandIn && _player == __instance) __result = _state;
            }
        }

        private struct Pose
        {
            public string Animation;
            public string Trigger;
        }

        private static readonly Pose Crouch = new Pose { Animation = "Crouch", Trigger = "On Crouch" };
        private static readonly Pose Grind = new Pose { Animation = "Grind", Trigger = "On Grind" };
        private static readonly Pose UpReel = new Pose { Animation = "Up Reel", Trigger = "On Up Reel" };
        private static readonly Pose Float = new Pose { Animation = "Float", Trigger = "On Float" };
        private static readonly Pose SpringJump = new Pose { Animation = "Spring Jump", Trigger = "On Spring" };

        // What to play, best match first, when a character has no animation for a trigger
        private static readonly Dictionary<string, Pose[]> StandInPoses = new Dictionary<string, Pose[]>
        {
            { "On Chain Jump Wait", new[] { Crouch, Grind, Float } },
            { "On Chain Jump Wall Wait", new[] { Crouch, Grind, Float } },
            { "On Chain Jump", new[] { SpringJump } },
            { "On Chain Jump Wall", new[] { SpringJump } },
            { "On Crouch", new[] { Grind, Float } },
            { "On Tarzan", new[] { UpReel, Float } },
            { "On Rodeo", new[] { Crouch, Grind, Float } },
            { "On Water Slide", new[] { Crouch, Grind, Float } },
        };

        private static readonly Dictionary<Type, HashSet<string>> Triggers = new Dictionary<Type, HashSet<string>>();

        private static bool HasTrigger(PlayerBase player, string trigger)
        {
            Type type = player.GetType();
            if (!Triggers.TryGetValue(type, out HashSet<string> triggers))
            {
                triggers = new HashSet<string>(player.Animator.parameters.Select(parameter => parameter.name));
                Triggers[type] = triggers;
            }
            return triggers.Contains(trigger);
        }

        [HarmonyPatch(typeof(PlayerBase), nameof(PlayerBase.PlayAnimation))]
        public class PlayerBase_PlayAnimation
        {
            public static void Prefix(PlayerBase __instance, ref string AnimState, ref string TriggerName)
            {
                if (!StandInPoses.TryGetValue(TriggerName, out Pose[] poses) || HasTrigger(__instance, TriggerName)) return;

                foreach (Pose pose in poses)
                {
                    if (!HasTrigger(__instance, pose.Trigger)) continue;
                    AnimState = pose.Animation;
                    TriggerName = pose.Trigger;
                    return;
                }
            }
        }

        // The game lets only some characters onto these. The snowboard stays off them, because it has no stand-in state.
        [HarmonyPatch]
        public class StageObject_OnTriggerEnter
        {
            public static IEnumerable<MethodBase> TargetMethods()
            {
                yield return AccessTools.Method(typeof(Rope), "OnTriggerEnter");
                yield return AccessTools.Method(typeof(Tarzan), "OnTriggerEnter");
                yield return AccessTools.Method(typeof(Orca), "OnTriggerEnter");
            }

            public static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
            {
                return instructions.MethodReplacer(
                    AccessTools.Method(typeof(PlayerBase), nameof(PlayerBase.GetPrefab)),
                    AccessTools.Method(typeof(StageObject_OnTriggerEnter), nameof(CanUse)));
            }

            public static bool CanUse(PlayerBase player, string allowedPrefab)
            {
                if (!XDebug.Instance.Moveset_SharedObjects.Value) return player.GetPrefab(allowedPrefab);
                return !player.GetPrefab("snow_board");
            }
        }
    }
}
