namespace P06X
{
    using HarmonyLib;
    using UnityEngine;
    using Helpers;

    /// <summary>
    /// Drift: hold B while steering at speed to slide around a corner without losing speed.
    /// With the exit burst turned up in the menu, letting go also gives a burst.
    /// The transform always faces the direction of travel, and only the model is turned into the
    /// corner, so the boost and the ground checks work the same as when running.
    /// </summary>
    public partial class XSonicNew
    {
        public class DriftState
        {
            // Entering. A shorter press is still the kick, and holding B straight is still the slide.
            public const float HoldTime = 0.12f;
            public const float MinStartSpeed = 14f;
            public const float MinSpeed = 9f;
            public const float MinStartAngle = 18f;

            // Wide bends at boost speed ask for little steering, and the slide would win there
            public const float FastStartAngle = 6f;
            public const float FastSpeed = 32f;
            public const float MaxStartAngle = 135f;

            // Steering
            public const float FullSteerAngle = 45f;
            public const float WideTurnSpeed = 25f;
            public const float GripSpeed = 35f, GripMax = 2f;
            public const float TurnResponse = 9f;
            public const float SwingThreshold = -0.5f;
            public const float SwingTime = 0.12f;

            // Hard drift (Moveset_HardDrift): the stick held fully into the turn for a moment turns much tighter and sheds
            // speed for it, down to HardKeep of the speed it had when it began at the tightest. A 90 degree corner in a 7 m
            // corridor then takes about 20-25 m/s. Steering less than fully is the normal drift, unchanged.
            public const float HardHold = 0.15f;
            public const float HardRamp = 0.12f;
            public const float HardTurnSpeed = 300f;
            public const float HardResponse = 14f;
            public const float HardKeep = 0.6f;
            public const float HardDecel = 30f;
            public const float HardStick = 0.9f;
            public const float HardAngle = 65f;
            public const float HardKeepAngle = 4f;

            // Steering hard brakes the run, so the drift starts with the speed from before the press
            public const float PressSpeedTime = 0.4f;

            // Charge, by level
            public static readonly float[] LevelTimes = { 0.6f, 1.4f, 2.4f };
            public static readonly float[] BurstSpeeds = { 8f, 15f, 24f };
            public static readonly float[] BurstTimes = { 0.6f, 0.9f, 1.3f };
            public const float MaxBurstSpeed = 80f;

            // Look
            public const string AnimState = "Grind";
            public const string AnimTrigger = "On Grind";
            public const string RunState = "Movement (Blend Tree)";
            public const float BlendInTime = 0.14f;
            public const float BlendOutTime = 0.2f;
            public const float BodyYaw = 40f;
            public const float BodyLean = 14f;

            // A slightly loose spring, so the body swings past the pose a little and settles
            public const float BodySpring = 170f;
            public const float BodyDamping = 15f;
            public const float CameraFollow = 3.5f;
            public const float CameraRoll = 4f;

            public bool Active;
            public bool NeedsRelease;
            public bool FromSlide;
            public float PressTime;
            public float PressSpeed;
            public int Side;
            public float Speed;
            public float TurnRate;
            public float Steer;
            public float SwingTimer;
            public float HardTime;
            public float Hard;
            public float HardRef;
            public float StickSince;
            public int StickSide;
            public float Charge;
            public int Level;

            public bool Bursting;
            public float BurstSpeed;
            public float BurstEnd;

            public string BlendState;
            public float BlendEnd;
            public bool FadeTilt;

            public float Yaw;
            public float YawSpeed;
            public float Lean;
            public float LeanSpeed;
            public float Roll;
            public float FovKick;
        }

        public DriftState Drift = new DriftState();
        private XDriftEffects _driftEffects;

        private XDriftEffects DriftEffects =>
            _driftEffects != null ? _driftEffects : _driftEffects = XDriftEffects.Create(II);

        private XSonicPose _pose;
        private XSonicPose Pose => _pose ?? (_pose = new XSonicPose(II.Animator));

        #region Drift State

        public void StateDriftStart()
        {
            // The game treats the slide as an attack on the ground, which fits the drift too
            II.Set("PlayerState", SonicNew.State.Slide);

            Drift.Active = true;
            Drift.NeedsRelease = true;
            Drift.Side = GetSteerAngle() >= 0f ? 1 : -1;
            Drift.Speed = I.Flt["CurSpeed"];
            // A slide caps the speed, so a drift that takes over from one gets the earlier speed back
            if (Time.time - Drift.PressTime <= DriftState.PressSpeedTime || Drift.FromSlide)
            {
                Drift.Speed = Mathf.Max(Drift.Speed, Drift.PressSpeed);
            }
            Drift.TurnRate = 0f;
            Drift.Steer = 1f;
            Drift.SwingTimer = 0f;
            // The stick pushed into the turn before the drift began counts towards the hard drift's hold
            Drift.HardTime = Drift.StickSide == Drift.Side ? Time.time - Drift.StickSince : 0f;
            Drift.HardRef = Drift.Speed;
            Drift.Hard = 0f;
            Drift.Charge = 0f;
            Drift.Level = 0;
            StopBurst();

            // Keeps the slide from starting if the drift ends while B is still held
            I.Boo["UsedSlide"] = true;

            BlendAnimation(DriftState.AnimState, DriftState.BlendInTime);
            DriftEffects.StartDrift(Drift.Side);
        }

        public void StateDrift()
        {
            II.Set("PlayerState", SonicNew.State.Slide);
            II.PlayAnimation(DriftState.AnimState, DriftState.AnimTrigger);
            I.Flt["GrindTilt"] = Mathf.Lerp(I.Flt["GrindTilt"], Drift.Side * Drift.Steer, Time.fixedDeltaTime * 8f);

            Vector3 normal = I.RcH["RaycastHit"].normal;
            Transform body = II.transform;
            body.rotation = Quaternion.FromToRotation(body.up, normal) * body.rotation;

            SteerDrift();
            UpdateDriftSpeed();
            ChargeDrift();

            I.Flt["CurSpeed"] = Drift.Speed;
            II._Rigidbody.velocity = Vector3.ProjectOnPlane(body.forward, normal).normalized * Drift.Speed;
            II.AttackSphere(body.position, 1f, II._Rigidbody.velocity * 1.2f, 1);

            I.Qua["GeneralMeshRotation"] = Quaternion.LookRotation(I.Vec["ForwardMeshRotation"], I.Vec["UpMeshRotation"]);

            FollowDriftWithCamera();
            DriftEffects.UpdateDrift(Drift.Side, Drift.Speed, Drift.Charge);

            if (!II.IsGrounded() && !XPlayerBase.XI.StayDownOverBump(normal))
            {
                II.StateMachine.ChangeState(II.GetState("StateAir"));
            }
            else if (I.Boo["FrontalCollision"] || Drift.Speed < DriftState.MinSpeed)
            {
                ReturnToRunning();
            }
        }

        public void StateDriftEnd()
        {
            Drift.Active = false;
            Drift.FadeTilt = true;
            DriftEffects.StopDrift();

            // The game starts its trick jump from the slide state itself, and the charge goes into the jump
            if (XInput.Controls.GetButtonDown("Button A")) ReleaseDrift();
        }

        private void ReturnToRunning()
        {
            II.StateMachine.ChangeState(II.GetState("StateGround"));
            BlendAnimation(DriftState.RunState, DriftState.BlendOutTime);
        }

        /// <summary>
        /// The game's own transitions cut straight to the new animation, so blend to it here.
        /// </summary>
        private void BlendAnimation(string state, float time)
        {
            if (!II.Animator.HasState(0, Animator.StringToHash(state))) return;
            II.Animator.CrossFadeInFixedTime(state, time, 0);
            Drift.BlendState = state;
            Drift.BlendEnd = Time.time + time + 0.05f;
        }

        private float GetSteerAngle()
        {
            Vector3 target = I.Vec["TargetDirection"];
            return target == Vector3.zero
                ? 0f
                : Vector3.SignedAngle(II.transform.forward, target, II.transform.up);
        }

        private void SteerDrift()
        {
            float steer = Mathf.Clamp(GetSteerAngle() / DriftState.FullSteerAngle, -1f, 1f) * Drift.Side;

            // Steering hard the other way swings the drift over, so S-bends keep the charge
            Drift.SwingTimer = steer < DriftState.SwingThreshold ? Drift.SwingTimer + Time.fixedDeltaTime : 0f;
            if (Drift.SwingTimer >= DriftState.SwingTime)
            {
                Drift.Side = -Drift.Side;
                Drift.SwingTimer = 0f;
                steer = -steer;
                DriftEffects.Swing(Drift.Side);
            }
            Drift.Steer = Mathf.Clamp01(steer);

            float turnSpeed = steer >= 0f
                ? Mathf.Lerp(DriftState.WideTurnSpeed, XDebug.Instance.Drift_TurnSpeed.Value, steer)
                : DriftState.WideTurnSpeed * Mathf.Clamp01(1f + steer * 2f);

            // Hard drift: the stick pushed all the way, fully into the turn
            float stick = new Vector2(XInput.Controls.GetAxis("Left Stick X"), XInput.Controls.GetAxis("Left Stick Y")).magnitude;
            // Into the turn: the stick points more than HardAngle (65) to the drift's side of the heading, so on a keyboard
            // only the side arrow alone (or side + back) counts, and up + side stays the normal drift. It keeps
            // counting down to HardKeepAngle so the hard drift lasts to the end of the corner
            float side = GetSteerAngle() * Drift.Side;
            bool hard = XDebug.Instance.Moveset_HardDrift.Value && stick >= DriftState.HardStick &&
                        side >= (Drift.HardTime > 0f ? DriftState.HardKeepAngle : DriftState.HardAngle);
            if (hard && Drift.HardTime == 0f) Drift.HardRef = Drift.Speed;
            Drift.HardTime = hard ? Drift.HardTime + Time.fixedDeltaTime : 0f;
            if (!hard) Drift.StickSide = 0;
            Drift.Hard = hard ? Mathf.Clamp01((Drift.HardTime - DriftState.HardHold) / DriftState.HardRamp)
                              : Mathf.MoveTowards(Drift.Hard, 0f, Time.fixedDeltaTime / DriftState.HardRamp);
            // "Drift Grip Holds at Speed": a fixed turn rate makes the arc wider the faster he goes (radius = speed / rate),
            // so above GripSpeed the rate grows with the speed and each stick angle keeps its radius, up to GripMax times
            if (XDebug.Instance.Moveset_DriftGripAtSpeed.Value)
                turnSpeed *= Mathf.Clamp(Drift.Speed / DriftState.GripSpeed, 1f, DriftState.GripMax);
            turnSpeed = Mathf.Lerp(turnSpeed, Mathf.Max(turnSpeed, DriftState.HardTurnSpeed), Drift.Hard);

            Drift.TurnRate = Mathf.Lerp(Drift.TurnRate, turnSpeed * Drift.Side,
                                        Time.fixedDeltaTime * Mathf.Lerp(DriftState.TurnResponse, DriftState.HardResponse, Drift.Hard));
            II.transform.rotation = Quaternion.AngleAxis(Drift.TurnRate * Time.fixedDeltaTime, II.transform.up) *
                                    II.transform.rotation;
        }

        private void UpdateDriftSpeed()
        {
            XPlayerBase.Boost boost = XPlayerBase.XI.BoostState;
            if (boost.IsBoosting)
            {
                Drift.Speed = boost.CurrentSpeed;
            }
            else
            {
                // Same slope pull as running: faster downhill, slower uphill
                Drift.Speed += -0.325f * II.transform.forward.y;
            }

            // A hard drift sheds speed for its tighter turn. Under the boost, the boost is set back to that speed and
            // builds up again from there once the turn eases.
            if (Drift.Hard > 0f && Drift.HardTime > 0f)
            {
                float floor = Mathf.Max(DriftState.MinSpeed + 1f, Drift.HardRef * DriftState.HardKeep);
                float slowed = Mathf.MoveTowards(Drift.Speed, Mathf.Min(Drift.Speed, Mathf.Lerp(Drift.Speed, floor, Drift.Hard)),
                                                 DriftState.HardDecel * Time.fixedDeltaTime);
                if (slowed < Drift.Speed)
                {
                    Drift.Speed = slowed;
                    if (boost.IsBoosting) { boost.StartSpeed = slowed; boost.StartTime = Time.time; }
                }
            }
        }

        private void ChargeDrift()
        {
            // Tight turns charge faster than wide ones
            Drift.Charge += Time.fixedDeltaTime * Mathf.Lerp(0.35f, 1f, Drift.Steer);

            if (Drift.Level < DriftState.LevelTimes.Length && Drift.Charge >= DriftState.LevelTimes[Drift.Level])
            {
                Drift.Level++;
                DriftEffects.LevelUp(Drift.Level);
            }
        }

        private void FollowDriftWithCamera()
        {
            PlayerCamera camera = XPlayerBase.I.Camera;
            if (camera == null || camera.Get<PlayerCamera.State>("CameraState") != PlayerCamera.State.Normal) return;
            if (Mathf.Abs(XInput.Controls.GetAxis("Right Stick X")) > 0.2f) return;

            Vector3 view = Vector3.ProjectOnPlane(camera.transform.forward, Vector3.up);
            Vector3 travel = Vector3.ProjectOnPlane(II.transform.forward, Vector3.up);
            if (view.sqrMagnitude < 0.01f || travel.sqrMagnitude < 0.01f) return;

            float angle = Vector3.SignedAngle(view, travel, Vector3.up);
            camera.transform.RotateAround(II.transform.position, Vector3.up,
                                          angle * Mathf.Min(1f, Time.fixedDeltaTime * DriftState.CameraFollow));
        }

        #endregion

        #region Drift Burst

        /// <summary>
        /// Leaves the drift with the speed it had. Spends the charge on a burst if the menu allows one.
        /// </summary>
        private void ReleaseDrift()
        {
            I.Flt["CurSpeed"] = Drift.Speed;
            if (Drift.Level == 0 || XDebug.Instance.Drift_BurstPower.Value <= 0f) return;

            int index = Drift.Level - 1;
            float bonus = DriftState.BurstSpeeds[index] * XDebug.Instance.Drift_BurstPower.Value;
            Drift.BurstSpeed = Mathf.Max(Drift.Speed, Mathf.Min(Drift.Speed + bonus, DriftState.MaxBurstSpeed));
            I.Flt["CurSpeed"] = Drift.BurstSpeed;

            II.SonicEffects.PlayJumpDashStartFX(II.transform.forward);
            DriftEffects.Burst(Drift.Level);
            Pose.Launch(0.5f + Drift.Level * 0.17f);

            // A boost sets the speed itself, so the burst raises the boost instead
            XPlayerBase.Boost boost = XPlayerBase.XI.BoostState;
            if (boost.IsBoosting)
            {
                boost.TargetSpeed = Mathf.Max(boost.TargetSpeed, Drift.BurstSpeed);
                return;
            }
            Drift.BurstEnd = Time.time + DriftState.BurstTimes[index];
            Drift.Bursting = true;
            XSingleton<XEffects>.Instance.CreateDodgeFX();
        }

        private void UpdateBurst()
        {
            if (!Drift.Bursting) return;

            bool keepGoing = Time.time < Drift.BurstEnd &&
                             !XPlayerBase.XI.BoostState.IsBoosting &&
                             II.Get<SonicNew.State>("PlayerState").IsInList(SonicNew.State.Ground, SonicNew.State.TrickJump) &&
                             !I.Boo["FrontalCollision"] &&
                             I.Vec["TargetDirection"] != Vector3.zero &&
                             Mathf.Abs(GetSteerAngle()) < 100f;
            if (!keepGoing)
            {
                StopBurst();
                return;
            }
            I.Flt["CurSpeed"] = Mathf.Max(I.Flt["CurSpeed"], Drift.BurstSpeed);
        }

        private void StopBurst()
        {
            if (!Drift.Bursting) return;
            Drift.Bursting = false;

            // The boost and the dodge use the same effect
            if (!XPlayerBase.XI.BoostState.IsBoosting && !XPlayerBase.XI.VDodge.IsVDodging)
            {
                XSingleton<XEffects>.Instance.DestroyDodgeFX();
            }
        }

        #endregion

        #region Drift Look

        /// <summary>
        /// Turns the model into the corner and leans it. Runs after the state has set the rotation.
        /// </summary>
        private void UpdateDriftPose()
        {
            FadeGrindTilt();

            float strength = Drift.Active ? Mathf.Lerp(0.6f, 1f, Drift.Steer) * Drift.Side : 0f;
            Spring(ref Drift.Yaw, ref Drift.YawSpeed, strength * DriftState.BodyYaw);
            Spring(ref Drift.Lean, ref Drift.LeanSpeed, strength * DriftState.BodyLean);

            // Only for states that set the rotation anew on every step
            if (!Drift.Active && ((Mathf.Abs(Drift.Yaw) < 0.5f && Mathf.Abs(Drift.YawSpeed) < 5f) ||
                !II.Get<SonicNew.State>("PlayerState").IsInList(SonicNew.State.Ground, SonicNew.State.Jump)))
            {
                Drift.Yaw = Drift.Lean = Drift.YawSpeed = Drift.LeanSpeed = 0f;
                return;
            }
            I.Qua["GeneralMeshRotation"] *= Quaternion.Euler(0f, 0f, -Drift.Lean) * Quaternion.Euler(0f, Drift.Yaw, 0f);
        }

        // The tilt is still visible while the drift blends out, so it can't just be reset
        private void FadeGrindTilt()
        {
            if (!Drift.FadeTilt) return;
            Drift.FadeTilt = !Drift.Active && I.Flt["GrindTilt"] != 0f &&
                             II.Get<SonicNew.State>("PlayerState") != SonicNew.State.Grinding;
            if (Drift.FadeTilt) I.Flt["GrindTilt"] = Mathf.MoveTowards(I.Flt["GrindTilt"], 0f, Time.fixedDeltaTime * 3f);
        }

        private static void Spring(ref float value, ref float speed, float target)
        {
            speed += ((target - value) * DriftState.BodySpring - speed * DriftState.BodyDamping) * Time.fixedDeltaTime;
            value += speed * Time.fixedDeltaTime;
        }

        // Before the animator runs (Unity Message)
        public void Update()
        {
            _pose?.Restore();
        }

        private void AdjustDriftPose()
        {
            // Nothing to fade out before the first drift
            if (!Drift.Active && _pose == null) return;

            if (Drift.Active) Pose.SetCharge(Drift.Charge, Drift.Level);

            Vector3 hand;
            if (Pose.Apply(Drift.Active, Drift.Side, II.transform.forward, I.RcH["RaycastHit"], out hand) && Drift.Active)
            {
                DriftEffects.DragHand(hand);
            }
            if (Drift.Active) DriftEffects.FollowFeet(Pose.LeftSole, Pose.RightSole, Drift.Side);
        }

        // Runs after the animator, and after the camera has set its own direction (Unity Message)
        public void LateUpdate()
        {
            if (XInstance != this || XPlayerBase.I == null || XPlayerBase.I.Camera == null) return;
            AdjustBoostPose();
            AdjustDriftPose();

            PlayerCamera camera = XPlayerBase.I.Camera;
            bool isNormal = camera.Get<PlayerCamera.State>("CameraState") == PlayerCamera.State.Normal;
            bool wasKicking = Drift.FovKick != 0f;

            float fovKick = !isNormal ? 0f : Drift.Active ? 2f + Drift.Level * 2f : Drift.Bursting ? 14f : Boosting.IsActive ? Boosting.FovKick : 0f;
            Drift.FovKick = Mathf.Lerp(Drift.FovKick, fovKick, Time.deltaTime * (Drift.Bursting || fovKick == BoostLook.PunchFov ? 10f : 4f));
            if (!isNormal || (fovKick == 0f && Drift.FovKick < 0.05f)) Drift.FovKick = 0f;
            if (wasKicking || Drift.FovKick != 0f) SetCameraFov(camera, Drift.FovKick);

            float roll = isNormal && Drift.Active ? -Drift.Side * DriftState.CameraRoll : 0f;
            Drift.Roll = Mathf.Lerp(Drift.Roll, roll, Time.deltaTime * 5f);
            if (isNormal && Mathf.Abs(Drift.Roll) > 0.02f && Time.timeScale > 0f)
            {
                Vector3 angles = camera.transform.eulerAngles;
                camera.transform.eulerAngles = new Vector3(angles.x, angles.y, Drift.Roll);
            }
        }

        private static Camera effectsCam;
        private static void SetCameraFov(PlayerCamera camera, float kick)
        {
            float fov = camera.InvokeFunc<float>("FovY") + kick;
            foreach (string field in new[] { "Camera", "SkyboxCamera", "OutlineCamera" })
            {
                Camera target = camera.Get<Camera>(field);
                if (target != null) target.fieldOfView = fov;
            }
            // the effects camera draws the shoes' glowing sole outline (and the game's effects); without the same kick the outline
            // was projected a little outward from the screen centre while drifting or boosting, which read as the outline trailing
            // behind the shoe (author, 23 Dec: "the sole outline seems to trail AFTER the shoe")
            if (effectsCam == null)
            {
                effectsCam = null;
                foreach (var c in camera.GetComponentsInChildren<Camera>(true)) if (c.name == "EffectsCamera") { effectsCam = c; break; }
            }
            if (effectsCam != null) effectsCam.fieldOfView = fov;
        }

        private void ResetDriftCamera()
        {
            if (Drift.FovKick != 0f && XPlayerBase.I != null && XPlayerBase.I.Camera != null)
            {
                // at quit the game's Settings are already gone and FovY throws: nothing to reset then
                try { SetCameraFov(XPlayerBase.I.Camera, 0f); } catch (System.Exception) { }
            }
        }

        #endregion

        #region Drift Input

        private bool CanDrift()
        {
            if (!XDebug.Instance.Moveset_Drift.Value || Drift.Active || Drift.NeedsRelease) return false;
            if (Time.time - Drift.PressTime < DriftState.HoldTime) return false;
            if (!II.Get<SonicNew.State>("PlayerState").IsInList(SonicNew.State.Ground, SonicNew.State.Slide)) return false;
            if (XPlayerBase.XI.WaterSlideState.active || XPlayerBase.XI.VDodge.IsVDodging) return false;
            if (I.Boo["LockControls"] || I.Boo["IsSinking"] || I.Boo["UsingBlueGem"]) return false;
            if (!II.IsGrounded() || I.Flt["CurSpeed"] < DriftState.MinStartSpeed) return false;

            float angle = Mathf.Abs(GetSteerAngle());
            float minAngle = Mathf.Lerp(DriftState.MinStartAngle, DriftState.FastStartAngle,
                                        Mathf.InverseLerp(DriftState.MinStartSpeed, DriftState.FastSpeed, I.Flt["CurSpeed"]));
            return angle >= minAngle && angle <= DriftState.MaxStartAngle;
        }

        private void HandleDriftInput()
        {
            if (!XPlayerBase.CheckGameState()) return;

            bool isHolding = XInput.Controls.GetButton(XInput.REWIRED_B);
            TrackHardStick();

            if (Drift.Active && !isHolding)
            {
                ReleaseDrift();
                ReturnToRunning();
            }

            if (!isHolding)
            {
                Drift.NeedsRelease = false;
                Drift.PressTime = Time.time;
                Drift.PressSpeed = I.Flt["CurSpeed"];
            }
            else if (CanDrift())
            {
                Drift.FromSlide = II.Get<SonicNew.State>("PlayerState") == SonicNew.State.Slide;
                II.StateMachine.ChangeState(StateDrift);
            }
        }

        /// <summary>
        /// When the stick was pushed all the way to one side of the heading, so a hard drift can count the time
        /// from then on rather than from the start of the drift.
        /// </summary>
        private void TrackHardStick()
        {
            if (Drift.Active) return;
            float stick = new Vector2(XInput.Controls.GetAxis("Left Stick X"), XInput.Controls.GetAxis("Left Stick Y")).magnitude;
            float angle = GetSteerAngle();
            int side = stick >= DriftState.HardStick && Mathf.Abs(angle) >= DriftState.HardAngle ? (angle > 0f ? 1 : -1) : 0;
            if (side != Drift.StickSide) Drift.StickSince = Time.time;
            Drift.StickSide = side;
        }

        #endregion

        #region Drift Patches

        /// <summary>
        /// Asking for an animation that is still being blended in would cut the blend short.
        /// </summary>
        [HarmonyPatch(typeof(PlayerBase), nameof(PlayerBase.PlayAnimation))]
        public class Drift_PlayAnimation
        {
            public static bool Prefix(PlayerBase __instance, string AnimState)
            {
                if (XInstance == null || I == null || __instance != II) return true;
                return Time.time >= XInstance.Drift.BlendEnd || AnimState != XInstance.Drift.BlendState;
            }
        }

        /// <summary>
        /// The slide's blue glow suits the first level, but would hide the colours of the higher ones.
        /// </summary>
        [HarmonyPatch(typeof(SonicEffects), "Update")]
        public class Drift_SonicEffects
        {
            public static void Postfix(SonicEffects __instance)
            {
                if (XInstance == null || I == null || __instance != II.SonicEffects) return;
                if (!XInstance.Drift.Active || XInstance.Drift.Level < 2) return;

                foreach (ParticleSystem[] group in new[] { __instance.SlideParticles, __instance.kickAttackParticles })
                {
                    foreach (ParticleSystem particles in group)
                    {
                        ParticleSystem.EmissionModule emission = particles.emission;
                        emission.enabled = false;
                    }
                }
            }
        }

        [HarmonyPatch(typeof(SonicNew), "FixedUpdate")]
        public class Drift_FixedUpdate
        {
            public static void Postfix(SonicNew __instance)
            {
                if (XInstance == null || I == null || __instance != II || XPlayerBase.XI == null) return;
                XInstance.UpdateBurst();
                XInstance.UpdateDriftPose();
                XInstance.UpdateBoostLook();
            }
        }

        /// <summary>
        /// The drift does its own steering, so the normal turning only updates the stick direction.
        /// </summary>
        [HarmonyPatch(typeof(PlayerBase), "RotatePlayer")]
        public class Drift_RotatePlayer
        {
            [HarmonyPriority(Priority.First)]
            public static void Prefix(PlayerBase __instance, ref bool Override, ref float OverrideValue)
            {
                if (XInstance == null || I == null || __instance != II || !XInstance.Drift.Active) return;
                Override = true;
                OverrideValue = 0f;
            }
        }

        #endregion
    }
}
