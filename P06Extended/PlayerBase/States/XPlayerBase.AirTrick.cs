namespace P06X
{
    using System.Linq;
    using HarmonyLib;
    using UnityEngine;

    /// <summary>
    /// A trick animation in the air (the jump panel tricks of the game). While it plays, the jump and fall states
    /// don't ask for their own animation every frame; any other animation (homing, landing, a spring) cuts it short.
    /// </summary>
    public static class AirTrick
    {
        public const int Moonsault = 1;   // a back flip that rolls out into the fall
        public const int Twist = 0;       // a turn around the body

        private static PlayerBase who;
        private static float until;

        public static bool Playing(PlayerBase player) => player == who && Time.time < until;

        public static void Play(PlayerBase player, int trick, float time)
        {
            Animator animator = player.Animator;
            if (animator == null || !animator.parameters.Any(p => p.name == "On Trick Jump")) return;
            animator.SetInteger("Jump Type", trick);
            animator.ResetTrigger("On Jump");
            animator.ResetTrigger("On Air Fall");
            animator.SetTrigger("On Trick Jump");
            who = player;
            until = Time.time + time;
        }

        /// <summary>Another clip of the character's own animator, by its state name (layer 0), held the same way. False when the
        /// animator has no such state.</summary>
        public static bool PlayState(PlayerBase player, string state, float fade, float time)
        {
            Animator animator = player.Animator;
            if (animator == null || !animator.HasState(0, Animator.StringToHash(state))) return false;
            animator.ResetTrigger("On Jump");
            animator.ResetTrigger("On Air Fall");
            animator.CrossFadeInFixedTime(state, fade, 0);
            who = player;
            until = Time.time + time;
            return true;
        }

        [HarmonyPatch(typeof(PlayerBase), nameof(PlayerBase.PlayAnimation))]
        private static class Hold
        {
            private static bool Prefix(PlayerBase __instance, string TriggerName)
            {
                if (!Playing(__instance)) return true;
                string state = __instance.GetState();
                if (state != "Jump" && state != "Air" && state != "Path") { until = 0f; return true; }
                if (TriggerName == "On Jump" || TriggerName == "On Air Fall") return false;
                until = 0f;
                return true;
            }
        }
    }
}
