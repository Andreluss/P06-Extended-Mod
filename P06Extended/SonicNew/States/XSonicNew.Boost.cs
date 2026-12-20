namespace P06X
{
    using HarmonyLib;
    using System.Collections.Generic;
    using UnityEngine;
    using Helpers;

    /// <summary>
    /// The look of Sonic's boost. The boost itself works the same for every character, see XPlayerBase.Boost.
    /// </summary>
    public partial class XSonicNew
    {
        public class BoostLook
        {
            public const float FullBankTurn = 130f;
            public const float MaxBank = 24f;
            public const float DivePitch = 38f;
            public const float MinDivePitch = 15f;
            public const float MaxDivePitch = 48f;

            public const float StartPower = 1.1f;
            public const float StopPower = -0.5f;
            public const float TrailAlpha = 0.16f;   // the streaks of XMoveEffects are the main part

            // Parts of the jump dash aura. The other parts flash too brightly to have them on all the time.
            public const string Bubble = "so_homing01";
            public const string Rings = "so_homing03";
            public const float RingTime = 0.5f;

            public const float PunchTime = 0.3f;
            public const float PunchFov = 16f;
            public const float HoldFov = 8f;

            public bool IsActive;
            public float StartTime;
            public Vector3 LastForward;
            public float Bank;
            public float BankSpeed;
            public float Pitch;
            public float PitchSpeed;

            public float FovKick => Time.time - StartTime < PunchTime ? PunchFov : HoldFov;
        }

        public BoostLook Boosting = new BoostLook();
        private readonly List<AnimatorClipInfo> _clips = new List<AnimatorClipInfo>();

        private static bool IsBoostActive => XPlayerBase.XI != null && XPlayerBase.XI.BoostState.IsBoosting;

        /// <summary>
        /// Banks the model into turns and tips it forward in the air. Runs after the state has set the rotation.
        /// </summary>
        private void UpdateBoostLook()
        {
            if (IsBoostActive != Boosting.IsActive) SwitchBoostLook(IsBoostActive);

            Vector3 forward = II.transform.forward;
            float turn = Vector3.SignedAngle(Boosting.LastForward, forward, II.transform.up) / Time.fixedDeltaTime;
            Boosting.LastForward = forward;

            SonicNew.State state = II.Get<SonicNew.State>("PlayerState");
            bool canPose = state.IsInList(SonicNew.State.Ground, SonicNew.State.Jump, SonicNew.State.Air);
            bool isPosing = canPose && IsBoostPose();
            bool isDiving = isPosing && state != SonicNew.State.Ground;

            float bank = isPosing ? Mathf.Clamp(turn / BoostLook.FullBankTurn, -1f, 1f) * BoostLook.MaxBank : 0f;
            float pitch = isDiving
                ? Mathf.Clamp(BoostLook.DivePitch - II._Rigidbody.velocity.y * 1.5f, BoostLook.MinDivePitch, BoostLook.MaxDivePitch)
                : 0f;
            Spring(ref Boosting.Bank, ref Boosting.BankSpeed, bank);
            Spring(ref Boosting.Pitch, ref Boosting.PitchSpeed, pitch);

            bool isResting = bank == 0f && pitch == 0f && Mathf.Abs(Boosting.Bank) + Mathf.Abs(Boosting.Pitch) < 0.5f &&
                             Mathf.Abs(Boosting.BankSpeed) + Mathf.Abs(Boosting.PitchSpeed) < 5f;

            // Only for states that set the rotation anew on every step
            if (!canPose || isResting)
            {
                Boosting.Bank = Boosting.BankSpeed = Boosting.Pitch = Boosting.PitchSpeed = 0f;
                return;
            }
            I.Qua["GeneralMeshRotation"] *= Quaternion.Euler(Boosting.Pitch, 0f, 0f) * Quaternion.Euler(0f, 0f, -Boosting.Bank);
        }

        private void SwitchBoostLook(bool isActive)
        {
            Boosting.IsActive = isActive;
            if (isActive)
            {
                Boosting.StartTime = Time.time;
                II.SonicEffects.PlayJumpDashStartFX(II.transform.forward);
            }
            if (II.Get<SonicNew.State>("PlayerState") == SonicNew.State.Ground)
            {
                Pose.Launch(isActive ? BoostLook.StartPower : BoostLook.StopPower);
            }
        }

        private void AdjustBoostPose()
        {
            if (!Boosting.IsActive && _pose == null) return;

            bool isPosing = IsBoostPose();
            bool isInAir = isPosing && II.Get<SonicNew.State>("PlayerState") != SonicNew.State.Ground;
            Transform mesh = II.Get<Transform>("Mesh");
            Pose.ApplyBoost(isPosing, isInAir, II.transform.forward, mesh.forward, mesh.up);
        }

        private bool IsBoostPose()
        {
            if (!IsBoostActive || Drift.Active || XPlayerBase.XI.WaterSlideState.active) return false;

            SonicNew.State state = II.Get<SonicNew.State>("PlayerState");
            if (state == SonicNew.State.Ground) return true;
            if (!state.IsInList(SonicNew.State.Jump, SonicNew.State.Air)) return false;

            // Not while he is curled up into a ball
            II.Animator.GetCurrentAnimatorClipInfo(0, _clips);
            return _clips.Exists(clip => clip.clip.name.Contains("jumpup") || clip.clip.name.Contains("fall"));
        }

        /// <summary>
        /// Keeps the bubble and the light trail of the jump dash on for the whole boost.
        /// </summary>
        [HarmonyPatch(typeof(SonicEffects), "Update")]
        public class Boost_SonicEffects
        {
            public static void Postfix(SonicEffects __instance)
            {
                if (XInstance == null || I == null || __instance != II.SonicEffects) return;

                // The drift counts as a slide for the game, but has sparks of its own
                if (XInstance.Drift.Active)
                {
                    foreach (ParticleSystem particles in __instance.SlideParticles)
                    {
                        ParticleSystem.EmissionModule emission = particles.emission;
                        emission.enabled = false;
                    }
                }
                if (!IsBoostActive) return;

                __instance.Set("TrailAlpha", Mathf.Max(__instance.Get<float>("TrailAlpha"), BoostLook.TrailAlpha));

                // The drift shows its charge with colours of its own
                if (XInstance.Drift.Active || II.Get<bool>("IsSuper")) return;

                bool isStarting = Time.time - XInstance.Boosting.StartTime < BoostLook.RingTime;
                foreach (ParticleSystem particles in __instance.jumpDashParticles)
                {
                    if (particles.name != BoostLook.Bubble && !(isStarting && particles.name == BoostLook.Rings)) continue;
                    ParticleSystem.EmissionModule emission = particles.emission;
                    emission.enabled = true;
                }
            }
        }
    }
}
