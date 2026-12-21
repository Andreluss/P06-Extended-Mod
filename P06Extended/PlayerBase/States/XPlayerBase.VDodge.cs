namespace P06X
{
    using HarmonyLib;
    using Helpers;
    using UnityEngine;
    using System;

    public partial class XPlayerBase
    {
        #region VDodge State

        public class VDodgeState
        {
            public const float LeanAngle = 26f;
            public const float TurnAngle = 9f;      // the body looks a little to where it goes
            public const float Speed = 21f;         // sideways, at its fastest
            public const float InTime = 0.07f;      // until that speed is reached
            public const float OutTime = 0.15f;     // until it is gone again
            public const float MinTime = 0.06f;     // a tap: this long at full speed
            public const float MaxTime = 0.24f;     // the button held down
            public const float Stiffness = 900f;    // of the spring that leans the body, it swings back a little too far
            public const float Damping = 34f;
            public const float AirGravity = 10f;

            public const float HopSpeed = 4f;       // Air Dodge Hop: about a third as high as the double jump

            public bool IsVDodging;
            /// <summary> Air Dodge Hop: a dodge was used since the last landing, homing hit or spring. </summary>
            public bool UsedInAir;
            public int Dir;
            public string ButtonName;
            public bool ButtonReleased;
            public float Time;
            public float EndTime;
            /// <summary> On the way out: a jump or the next dodge may already take over. </summary>
            public bool Stopped;
            public float PreDodgeCurSpeed;
            public float Lean, LeanSpeed;
            public Vector3 LastPosition;
        }

        public VDodgeState VDodge = new VDodgeState();

        #endregion

        #region VDodge State Methods

        public void StateVDodgeStart()
        {
            I.I.SetState("Path");
            VDodge.IsVDodging = true;
            VDodge.ButtonReleased = false;
            VDodge.Stopped = false;
            VDodge.Time = Time.time;
            VDodge.EndTime = float.PositiveInfinity;
            VDodge.LastPosition = I.I.transform.position;
            VDodge.PreDodgeCurSpeed = BoostState.IsBoosting ? Mathf.Max(I.Flt["CurSpeed"], BoostState.CurrentSpeed) : I.Flt["CurSpeed"];
            I.Vec["AirMotionVelocity"] = I.I._Rigidbody.velocity;

            // Air Dodge Hop: a slight hop and a trick, once in the air
            if (!I.I.IsGrounded() && XDebug.Instance.Moveset_AirDodgeHop.Value)
            {
                VDodge.UsedInAir = true;
                Vector3 air = I.Vec["AirMotionVelocity"];
                air.y = Mathf.Max(air.y, VDodgeState.HopSpeed);
                I.Vec["AirMotionVelocity"] = air;
                AirTrick.Play(I.I, AirTrick.Twist, 0.7f);
            }

            // Crisis City E: keeps Mach Speed Sonic on the road
            if (I.StageManager._Stage == StageManager.Stage.csc && I.StageManager.StageSection == StageManager.Section.E && I.I.GetPrefab("sonic_fast"))
            {
                I.I.transform.forward = Vector3.ProjectOnPlane(new Vector3(-1f, 0f, 0f), I.RcH["RaycastHit"].normal).normalized;
            }
            XSingleton<XEffects>.Instance.CreateDodgeFX();
        }

        public void StateVDodge()
        {
            float elapsed = Time.time - VDodge.Time;

            // VDodge.ButtonReleased is set by the Rewired_Player_GetButton patch
            if (!VDodge.Stopped &&
                elapsed >= VDodgeState.InTime + (VDodge.ButtonReleased ? VDodgeState.MinTime : VDodgeState.MaxTime))
            {
                VDodge.Stopped = true;
                VDodge.EndTime = Time.time + VDodgeState.OutTime;
            }

            // Sideways: starts and ends softly
            float part = VDodge.Stopped ? (VDodge.EndTime - Time.time) / VDodgeState.OutTime : elapsed / VDodgeState.InTime;
            part = Mathf.SmoothStep(0f, 1f, part);
            Vector3 side = RealRight() * (VDodge.Dir * VDodgeState.Speed * part);

            // Forward: the speed from before, all the way
            bool grounded = I.I.IsGrounded();
            Vector3 normal = grounded && I.RcH["RaycastHit"].normal != Vector3.zero ? I.RcH["RaycastHit"].normal : Vector3.up;
            if (BoostState.IsBoosting) VDodge.PreDodgeCurSpeed = Mathf.Max(VDodge.PreDodgeCurSpeed, BoostState.CurrentSpeed);
            I.I.transform.rotation = Quaternion.FromToRotation(I.I.transform.up, normal) * I.I.transform.rotation;
            float fall = I.Vec["AirMotionVelocity"].y - VDodgeState.AirGravity * Time.fixedDeltaTime;
            Vector3 velocity = Vector3.ProjectOnPlane(I.I.transform.forward, normal).normalized * VDodge.PreDodgeCurSpeed;
            if (!grounded) velocity.y = fall;
            I.Vec["AirMotionVelocity"] = velocity;
            I.Flt["CurSpeed"] = VDodge.PreDodgeCurSpeed;
            I.I._Rigidbody.velocity = velocity + side;
            MoveCameraAlong(side);

            // The body leans like on a spring
            float target = VDodge.Dir * part;
            VDodge.LeanSpeed += ((target - VDodge.Lean) * VDodgeState.Stiffness - VDodge.LeanSpeed * VDodgeState.Damping) * Time.fixedDeltaTime;
            VDodge.Lean += VDodge.LeanSpeed * Time.fixedDeltaTime;
            I.Qua["GeneralMeshRotation"] = DodgeLean(Quaternion.LookRotation(I.Vec["ForwardMeshRotation"], I.Vec["UpMeshRotation"]));

            if (Time.time >= VDodge.EndTime)
            {
                I.I.StateMachine.ChangeState(I.I.GetState(grounded ? "StateGround" : "StateAir"));
            }
        }

        public void StateVDodgeEnd()
        {
            VDodge.IsVDodging = false;
            VDodge.EndTime = Time.time;
            I.Boo["LockControls"] = false;
            I.Flt["CurSpeed"] = VDodge.PreDodgeCurSpeed;
            I.I._Rigidbody.velocity = I.Vec["AirMotionVelocity"];
            if (!BoostState.IsBoosting) XSingleton<XEffects>.Instance.DestroyDodgeFX();
        }

        /// <summary>
        /// The camera goes as far to the side as the character really did (a wall may have stopped the dodge), and never into a wall itself.
        /// </summary>
        private void MoveCameraAlong(Vector3 side)
        {
            Vector3 position = I.I.transform.position;
            Vector3 moved = Vector3.Project(position - VDodge.LastPosition, RealRight());
            VDodge.LastPosition = position;
            float length = Mathf.Min(moved.magnitude, side.magnitude * Time.fixedDeltaTime * 1.5f);
            if (length < 0.001f || Vector3.Dot(moved, side) <= 0f) return;

            Transform camera = I.Camera.transform;
            if (!Physics.SphereCast(camera.position, 0.3f, moved, out _, length + 0.3f, LayerMask.GetMask("Default", "PlayerCollision", "Vehicle"), QueryTriggerInteraction.Ignore))
            {
                camera.position += moved.normalized * length;
            }
        }

        private Quaternion DodgeLean(Quaternion rotation)
        {
            return rotation * Quaternion.Euler(0f, VDodge.Lean * VDodgeState.TurnAngle, -VDodge.Lean * VDodgeState.LeanAngle);
        }

        /// <summary>
        /// After the dodge the lean swings out while the character already runs on.
        /// </summary>
        private void SwingOutDodge()
        {
            if (VDodge.IsVDodging || VDodge.Lean == 0f) return;

            float step = Mathf.Min(Time.deltaTime, 0.02f);
            VDodge.LeanSpeed += (-VDodge.Lean * VDodgeState.Stiffness - VDodge.LeanSpeed * VDodgeState.Damping) * step;
            VDodge.Lean += VDodge.LeanSpeed * step;
            if (Mathf.Abs(VDodge.Lean) < 0.01f && Mathf.Abs(VDodge.LeanSpeed) < 0.2f) VDodge.Lean = VDodge.LeanSpeed = 0f;

            if (I.I.GetState().IsInList("Ground", "Air", "Jump")) I.I.Mesh.rotation = DodgeLean(I.I.Mesh.rotation);
        }

        #endregion
    }
}