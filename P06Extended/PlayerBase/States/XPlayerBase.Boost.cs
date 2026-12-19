namespace P06X
{
    using UnityEngine;
    using Helpers;

    public partial class XPlayerBase : MonoBehaviour
    {
        public class Boost
        {
            // After a boost ends, it can be restarted without Left Trigger for this long
            public const float ReboostTime = 1.5f;

            public bool IsBoosting;
            public float StartSpeed;
            public float TargetSpeed;
            public float StartTime;
            public float StopTime = float.NegativeInfinity;

            public float CurrentSpeed => Mathf.Lerp(
                StartSpeed, TargetSpeed,
                Mathf.Sqrt((Time.time - StartTime) / XDebug.Instance.Boost_AccelTime.Value));
        }

        public Boost BoostState = new Boost();

        /// <summary>
        /// Left Trigger arms the boost, so Right Trigger alone keeps its vanilla actions.
        /// </summary>
        public static bool CanStartBoosting()
        {
            return XI != null && XDebug.Instance.Moveset_Boost.Value &&
                   (XInput.Controls.GetButton(XInput.REWIRED_LEFT_TRIGGER) ||
                    Time.time - XI.BoostState.StopTime <= Boost.ReboostTime);
        }

        private static bool IsHoldingBoost()
        {
            if (!XDebug.Instance.Moveset_Boost.Value) return false;

            // Right Trigger uses the gem when Sonic has one selected
            if (I.I is SonicNew && I.I.Get<SonicNew.Gem>("ActiveGem") != SonicNew.Gem.None) return false;

            if (!Input.GetKey(KeyCode.LeftControl) &&
                !XInput.Controls.GetButton(XInput.REWIRED_RIGHT_TRIGGER)) return false;

            return !I.Boo["LockControls"] || I.I.GetPrefab("snow_board") || XI.WaterSlideState.active ||
                   I.I.GetState().IsInList("Grinding", "DashPanel", "Path", "WaterSlide");
        }

        /// <summary>
        /// Has to run after the character's state machine, which sets the velocity for this step.
        /// </summary>
        private void HandleBoost()
        {
            bool isHolding = IsHoldingBoost();

            if (BoostState.IsBoosting)
            {
                if (isHolding) ContinueBoost();
                else StopBoost();
            }
            else if (isHolding && CanStartBoosting())
            {
                StartBoost();
            }
        }

        private void StartBoost()
        {
            XDebug settings = XDebug.Instance;

            BoostState.IsBoosting = true;
            BoostState.StartTime = Time.time;
            BoostState.StartSpeed = GetForwardSpeed();

            // Boosting when already fast moves the target up by whole speed levels
            float baseSpeed = settings.Boost_BaseSpeed.Value;
            float levelSpeed = settings.Boost_NextLevelDeltaSpeed.Value;
            float overBase = BoostState.StartSpeed + settings.Boost_NextLevelThreshold.Value - baseSpeed;
            BoostState.TargetSpeed = levelSpeed <= 0f || overBase <= 0f
                ? baseSpeed
                : baseSpeed + Mathf.Ceil(overBase / levelSpeed) * levelSpeed;

            if (XInput.Controls.GetButton(XInput.REWIRED_LEFT_TRIGGER)) settings.JustUsedLeftTrigger = true;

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
        }

        private void StopBoost()
        {
            BoostState.IsBoosting = false;
            BoostState.StopTime = Time.time;

            // The snowboard moves by its own Speed vector, so hand the boosted velocity over to it
            if (I.I is SnowBoard)
            {
                SetForwardSpeed(BoostState.CurrentSpeed);
                I.Vec["Speed"] = I.I._Rigidbody.velocity;
            }

            XSingleton<XEffects>.Instance.DestroyDodgeFX();
        }

        private float GetForwardSpeed()
        {
            return Vector3.Dot(I.I._Rigidbody.velocity, transform.forward);
        }

        private void SetForwardSpeed(float speed)
        {
            I.I._Rigidbody.velocity += transform.forward * (speed - GetForwardSpeed());
            I.Flt["CurSpeed"] = I.I._Rigidbody.velocity.magnitude;
        }
    }
}
