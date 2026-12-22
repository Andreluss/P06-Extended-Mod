namespace P06X
{
    using UnityEngine;
    using Helpers;

    public partial class XPlayerBase : MonoBehaviour
    {
        public class Boost
        {
            public bool IsBoosting;
            public float StartSpeed;
            public float TargetSpeed;
            public float StartTime;

            // Pressing both triggers resets the camera. Nobody presses them at exactly the same time, so the boost
            // waits for a moment, and the second trigger still takes back a boost that has only just begun.
            public const float PressDelay = 0.05f;
            public const float TakeBackTime = 0.25f;
            public float PressTime = -1f;
            public bool Blocked;

            public float CurrentSpeed => Mathf.Lerp(
                StartSpeed, TargetSpeed,
                Mathf.Sqrt((Time.time - StartTime) / XDebug.Instance.Boost_AccelTime.Value));
        }

        public Boost BoostState = new Boost();

        /// <summary>
        /// Whether Left Trigger is the boost button now. Otherwise it resets the camera, as in vanilla.
        /// </summary>
        public static bool IsLeftTriggerBoost()
        {
            if (XI == null || I == null || !XDebug.Instance.Moveset_Boost.Value) return false;
            if (I.I is SonicNew) return I.I.Get<SonicNew.Gem>("ActiveGem") == SonicNew.Gem.None;
            return I.I is Shadow || I.I is SnowBoard;
        }

        private static bool IsHoldingBoost()
        {
            if (!IsLeftTriggerBoost() || !XInput.Controls.GetButton(XInput.REWIRED_LEFT_TRIGGER)) return false;
            if (XI.BoostState.Blocked || Time.time - XI.BoostState.PressTime < Boost.PressDelay) return false;

            return !I.Boo["LockControls"] || I.I.GetPrefab("snow_board") || XI.WaterSlideState.active ||
                   I.I.GetState().IsInList("Grinding", "DashPanel", "Path", "WaterSlide");
        }

        /// <summary>
        /// Has to run after the character's state machine, which sets the velocity for this step.
        /// </summary>
        private void HandleBoost()
        {
            CheckCameraReset();
            bool isHolding = IsHoldingBoost();

            if (BoostState.IsBoosting)
            {
                if (isHolding) ContinueBoost();
                else StopBoost();
            }
            else if (isHolding)
            {
                StartBoost();
            }
        }

        private void CheckCameraReset()
        {
            if (!XInput.Controls.GetButton(XInput.REWIRED_LEFT_TRIGGER))
            {
                BoostState.PressTime = -1f;
                BoostState.Blocked = false;
                return;
            }
            if (BoostState.PressTime < 0f) BoostState.PressTime = Time.time;
            if (!XInput.Controls.GetButton(XInput.REWIRED_RIGHT_TRIGGER) || BoostState.Blocked) return;

            if (!BoostState.IsBoosting)
            {
                BoostState.Blocked = true;
            }
            else if (Time.time - BoostState.StartTime < Boost.TakeBackTime)
            {
                BoostState.Blocked = true;
                BoostState.TargetSpeed = BoostState.StartSpeed;
                ContinueBoost();
                StopBoost();
            }
        }

        private void StartBoost()
        {
            XDebug settings = XDebug.Instance;

            BoostState.IsBoosting = true;
            ResetBoostCurve(); traceState = "";
            BoostState.StartTime = Time.time;
            BoostState.StartSpeed = GetForwardSpeed();

            // Boosting when already fast moves the target up by whole speed levels
            float baseSpeed = settings.Boost_BaseSpeed.Value;
            float levelSpeed = settings.Boost_NextLevelDeltaSpeed.Value;
            float overBase = BoostState.StartSpeed + settings.Boost_NextLevelThreshold.Value - baseSpeed;
            BoostState.TargetSpeed = levelSpeed <= 0f || overBase <= 0f
                ? baseSpeed
                : baseSpeed + Mathf.Ceil(overBase / levelSpeed) * levelSpeed;

            // Pressing again and again stops at the limit. Speed from a slope or a dash panel is kept, but a boost adds nothing to it.
            float limit = settings.Boost_MaxSpeed.Value;
            if (limit > 0f) BoostState.TargetSpeed = Mathf.Max(BoostState.StartSpeed, Mathf.Min(BoostState.TargetSpeed, limit));

            settings.JustUsedLeftTrigger = true;

            XSingleton<XEffects>.Instance.CreateDodgeFX();
        }

        private void ContinueBoost()
        {
            float speed = BoostState.CurrentSpeed;
            string state = I.I.GetState();

            // The water slide reports the "Ground" state, so it has to be checked first
            if (WaterSlideState.active)
            {
                WaterSlideState.WSpeed = speed;
            }
            else if (I.I.GetPrefab("snow_board") || !I.Boo["LockControls"] || state == "DashPanel")
            {
                SetForwardSpeed(speed);
            }
            else if (state == "Path")
            {
                I.Flt["PathSpeed"] = speed;
            }
            else if (state == "Grinding")
            {
                I.Flt["GrindSpeed"] = speed;
            }
            else if (state == "WaterSlide" && I.I is SonicNew)
            {
                I.Flt["WSpeed"] = speed;
            }

            I.I.AttackSphere(transform.position + transform.up * 0.25f, 1f,
                             transform.forward * I.I._Rigidbody.velocity.magnitude, 1);
            HugCurvedGround();
        }

        private void StopBoost()
        {
            BoostState.IsBoosting = false;

            // The snowboard moves by its own Speed vector, so hand the boosted velocity over to it
            if (I.I is SnowBoard)
            {
                SetForwardSpeed(BoostState.CurrentSpeed);
                I.Vec["Speed"] = I.I._Rigidbody.velocity;
            }

            if (!VDodge.IsVDodging) XSingleton<XEffects>.Instance.DestroyDodgeFX();
        }

        private float GetForwardSpeed()
        {
            return Vector3.Dot(I.I._Rigidbody.velocity, transform.forward);
        }

        private void SetForwardSpeed(float speed)
        {
            I.I._Rigidbody.velocity += transform.forward * (speed - GetForwardSpeed());

            // CurSpeed is the running speed. The speed of a fall doesn't belong in it, or falling would make the player faster.
            I.Flt["CurSpeed"] = I.I is SnowBoard ? I.I._Rigidbody.velocity.magnitude : speed;
        }
    }
}
