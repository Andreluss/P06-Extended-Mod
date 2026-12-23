namespace P06X
{
    using HarmonyLib;
    using UnityEngine;
    using Helpers;

    /// <summary>
    /// EXPERIMENT, "Wall Run" (Moveset_WallRun, code only, default off): an extension of the game's running on angled ground to
    /// near-vertical walls. In the air at high speed (boosting off a ramp, launched, jumping along a wall), when Sonic grazes a
    /// wall at a shallow angle (the wall at his side, his line within 35° of it, moving toward it), he holds on to it and runs
    /// along it instead of bonking or starting the wall jump. The hold is weak: he keeps most of his speed, gravity comes back
    /// over the hold so he sinks, and after 1.6 s, under 18 m/s, or when the wall ends he lets go. A jumps off, away from the wall.
    /// The model leans 45° toward the wall and plays the normal run. Head-on hits keep the old behaviour (bonk or wall jump).
    /// Sonic only for now.
    /// </summary>
    public partial class XPlayerBase : MonoBehaviour
    {
        public class WallRunState
        {
            public const float DefaultMinSpeed = 28f; // to start; F12 "Wall Run Min Speed" (Moveset_WallRunMinSpeed)
            public static float MinSpeed => Mathf.Clamp(XDebug.Instance?.Moveset_WallRunMinSpeed?.Value ?? DefaultMinSpeed, 8f, 60f);
            public static float KeepSpeed => Mathf.Min(18f, MinSpeed * 0.65f); // lets go below this
            // below the old 28 m/s threshold the speed fades slower, so a slow wall run still lasts about a second
            public static float DragAt(float speed) => Drag * Mathf.Clamp(speed / DefaultMinSpeed, 0.5f, 1f);
            public const float MaxAngle = 35f;     // his line to the wall plane
            public const float MaxWallTilt = 20f;  // the wall's tilt from vertical
            public const float Reach = 1.1f;       // side look
            public const float Gap = 0.45f;        // pivot to wall while running
            public const float HoldTime = 1.6f;
            public const float Drag = 4f;          // m/s lost per second
            public const float Tilt = 45f;         // model lean toward the wall
            public const float JumpOut = 13f, JumpUp = 4f; // the jump state adds its own jump speed on top

            public bool Active;
            public Vector3 Normal, Dir;
            public float Speed, Vy, StartTime, EndTime = -1f;
            public Collider Wall, LastWall;
            public int Runs; public float Longest; // for tests
            public string LastEnd = "", LastEndInfo = ""; // LastEndInfo: what the rays saw when it ended (tests)
            // Easy Wall Run (XPlayerBase.WallRun.Easy.cs)
            public bool Easy, Books, FromGround, Leaving;
            public Vector3 Plane;
            public float Lane, Bulge, Miss, Away, GroundRate, LastGround = float.NaN, HoldUntil = -1f, LeaveT;
        }
        public WallRunState WallRun = new WallRunState();

        static bool WallRunOn => XDebug.Instance.Moveset_WallRun != null && XDebug.Instance.Moveset_WallRun.Value;

        // After the game's Air state each physics step: start a wall run, or keep one going.
        [HarmonyPatch(typeof(SonicNew), "StateAir")]
        public class WallRun_StateAir
        {
            // Easy Wall Run on a book wall: the air state's own step (landing check, gravity, fall triggers) is left out
            public static bool Prefix(SonicNew __instance) => !(XI != null && I != null && I.I == __instance && XI.WallRun.Active && XI.WallRun.Easy && XI.WallRun.Books && WallRunOn);
            public static void Postfix(SonicNew __instance) { Step(__instance); }
        }
        // jumping along a wall: the jump becomes the Air state when the hold starts
        [HarmonyPatch(typeof(SonicNew), "StateJump")]
        public class WallRun_StateJump
        {
            public static void Postfix(SonicNew __instance) { if (!(XI != null && XI.WallRun.Active)) Step(__instance); }
        }
        static void Step(SonicNew s)
        {
            if (XI == null || I == null || I.I != s) return;
            if (!WallRunOn) { if (XI.WallRun.Active) XI.EndWallRun("off"); return; }
            string st = s.GetState();
            if (st != "Air" && st != "Jump") { if (XI.WallRun.Active) XI.EndWallRun("state"); return; }
            if (XI.WallRun.Active) { if (XI.WallRun.Easy) XI.KeepWallRunEasy(); else XI.KeepWallRun(); } else XI.TryStartWallRun();
            XI.PublishWallRun();
        }

        // the player's collision layers and the wall-type layers the wall jump clings to (base stages keep their walls only in
        // FrontalCol_Mask, so with Collision_Mask alone no base-stage wall could start a run)
        LayerMask WallMask => (int)I.I.GetPropValue<LayerMask>("Collision_Mask") | (int)I.I.GetPropValue<LayerMask>("FrontalCol_Mask");

        bool FindRunWall(Vector3 pos, Vector3 dir, float reach, out RaycastHit hit)
        {
            if (!Physics.Raycast(pos, dir, out hit, reach, WallMask, QueryTriggerInteraction.Ignore)) return false;
            if (Mathf.Abs(Vector3.Dot(hit.normal, Vector3.up)) > Mathf.Sin(WallRunState.MaxWallTilt * Mathf.Deg2Rad)) return false;
            if (IsSlippery(hit.collider) || !WallAllowed(hit)) return false;
            return IsRunWall(hit.collider);
        }

        // Only walls the level marks: a collider (or its object) named "wallrun_..." or a physics material named "P06X_WallRun...".
        // Moveset_WallRunAnyWall (code only, default off) allows any tall wall, for tests.
        public static bool IsRunWall(Collider c)
        {
            if (!c) return false;
            if (XDebug.Instance.Moveset_WallRunAnyWall != null && XDebug.Instance.Moveset_WallRunAnyWall.Value) return true;
            if (c.name.StartsWith("wallrun_", System.StringComparison.OrdinalIgnoreCase) || c.gameObject.name.StartsWith("wallrun_", System.StringComparison.OrdinalIgnoreCase)) return true;
            return c.sharedMaterial && c.sharedMaterial.name.StartsWith("P06X_WallRun", System.StringComparison.OrdinalIgnoreCase);
        }

        // The run animation for the whole hold: the air state keeps asking for the fall, so every frame (after the game's own
        // animation update, before the animator runs) its triggers are dropped and the run blend tree is held.
        public void WallRunAnimate()
        {
            if (!WallRun.Active) return;
            var anim = I.I.Animator;
            foreach (var t in new[] { "On Air Fall", "On Jump", "On Land", "On Ground" }) anim.ResetTrigger(t);
            anim.SetFloat("Y Vel", 0f); anim.SetFloat("Jump Animation", 0f); anim.SetFloat("Speed", WallRun.Speed); anim.SetFloat("Run Walk Animation", 0f);
            var st = anim.GetCurrentAnimatorStateInfo(0); var next = anim.GetNextAnimatorStateInfo(0);
            if (!st.IsName("Movement (Blend Tree)") && !next.IsName("Movement (Blend Tree)")) anim.CrossFadeInFixedTime("Movement (Blend Tree)", 0.08f, 0);
        }

        // Camera hold: upright, out from the wall and behind him, looking a little ahead along the run. Blends in over 0.25 s
        // and back to the game's camera over 0.4 s after the hold.
        static float camW; static Vector3 camN, camDir, camAnchor; static bool camAnchorOk;
        [HarmonyPatch(typeof(PlayerCamera), "LateUpdate")]
        public class WallRun_Camera
        {
            public static void Postfix(PlayerCamera __instance)
            {
                if (XI == null || I == null || I.I == null) return;
                var w = XI.WallRun;
                // the hold lives in the Air/Jump state: if anything else took over (the air bound attack, light dash, a spring,
                // damage), end it here, since the step that would end it only runs in those states
                if (w.Active) { string st = I.I.GetState(); if (st != "Air" && st != "Jump") XI.EndWallRun("state " + st); }
                bool easy = w.Easy && EasyOn;
                if (w.Active)
                {
                    if (easy && camW > 0f && camDir != Vector3.zero)
                    {
                        // Easy Wall Run: the hold's side and run directions, and his height and distance from the wall, are low-passed
                        float a = 1f - Mathf.Exp(-Time.deltaTime / 0.12f);
                        camN = Vector3.Slerp(camN, w.Normal, a).normalized; camDir = Vector3.Slerp(camDir, w.Dir, a).normalized;
                    }
                    else { camN = w.Normal; camDir = w.Dir; }
                }
                camW = Mathf.MoveTowards(camW, w.Active && !(easy && w.Leaving) ? 1f : 0f, Time.deltaTime / (easy ? 0.6f : w.Active ? 0.25f : 0.4f)); // Easy: 0.6 s each way, so no single frame turns the aim far
                if (camW <= 0f || camDir == Vector3.zero) { camAnchorOk = false; return; }
                Vector3 p = I.I.transform.position;
                if (easy)
                {
                    if (!camAnchorOk || (p - camAnchor).sqrMagnitude > 9f) { camAnchor = p; camAnchorOk = true; }
                    Vector3 d = p - camAnchor; float along = Vector3.Dot(d, camDir);
                    camAnchor += camDir * along + (d - camDir * along) * (1f - Mathf.Exp(-Time.deltaTime / 0.1f));
                    p = camAnchor;
                }
                else camAnchorOk = false;
                Vector3 want = p - camDir * 5.2f + camN * 2.6f + Vector3.up * 0.9f; // near his height, so the lean reads
                Quaternion look = Quaternion.LookRotation((p + camDir * 5f + Vector3.up * 0.7f) - want, Vector3.up);
                var t = __instance.transform;
                float k = Mathf.SmoothStep(0f, 1f, camW);
                t.position = Vector3.Lerp(t.position, want, k);
                t.rotation = Quaternion.Slerp(t.rotation, look, k);
            }
        }

        void TryStartWallRun()
        {
            var w = WallRun;
            if (Time.time - w.EndTime < 0.4f) return;
            var body = I.I._Rigidbody;
            Vector3 v = body.velocity, flat = new Vector3(v.x, 0, v.z);
            float speed = flat.magnitude;
            if (speed < WallRunState.MinSpeed || HasGroundBelow(1f)) return;
            Vector3 fwd = flat / speed, side = Vector3.Cross(Vector3.up, fwd);
            // below boost speed only on purpose: the stick has to point along his way (so a slow jump past a wall doesn't stick to it)
            if (speed < WallRunState.DefaultMinSpeed && !StickAlong(fwd)) return;
            Vector3 pos = I.I.transform.position + Vector3.up * 0.4f;
            float ahead = Mathf.Max(WallRunState.Reach * 1.5f, speed * Time.fixedDeltaTime * 4f); // he meets the wall within two steps
            RaycastHit hit = default(RaycastHit); bool found = false;
            foreach (var s in new[] { 1f, -1f })
            {
                // straight to the side, and slanted 30° forward (he meets the wall a step from now)
                if (FindRunWall(pos, side * s, WallRunState.Reach, out hit) || FindRunWall(pos, (fwd * 0.866f + side * s * 0.5f).normalized, ahead, out hit)) { found = true; break; }
            }
            if (!found) return;
            RaycastHit tall; if (!Physics.Raycast(pos + Vector3.up * 2.5f, -hit.normal, out tall, hit.distance + 1f, WallMask, QueryTriggerInteraction.Ignore)) return;
            Vector3 n = new Vector3(hit.normal.x, 0, hit.normal.z).normalized;
            float into = -Vector3.Dot(fwd, n); // sin of his angle to the wall plane, > 0 when moving toward it
            if (into < -0.05f || into > Mathf.Sin(WallRunState.MaxAngle * Mathf.Deg2Rad)) return; // head-on keeps the old behaviour
            bool easy = EasyOn;
            if (easy && Vector3.Dot(StickWorld(), n) > 0.5f) return; // Easy: never while the stick points away from the wall
            if (hit.collider == w.LastWall && Time.time - w.EndTime < 1f && !(easy && IsBooksWall(hit.collider))) return; // no second hold on the same wall without a jump (book walls: no lockout)
            w.Active = true; w.Wall = hit.collider; w.Normal = n; w.StartTime = Time.time; w.Runs++;
            w.Dir = Vector3.ProjectOnPlane(fwd, n).normalized; w.Speed = speed; w.Vy = Mathf.Clamp(v.y, -2f, 6f);
            w.Easy = easy; if (easy) InitEasy(hit, pos);
            if (I.I.GetState() == "Jump") I.I.StateMachine.ChangeState(I.I.GetState("StateAir"));
            if (easy) KeepWallRunEasy(); else KeepWallRun();
        }

        // the stick, turned into the world by the camera, points (roughly) the way he flies
        static bool StickAlong(Vector3 fwd)
        {
            var cam = Camera.main; if (!cam) return false;
            float x = XInput.Controls.GetAxis("Left Stick X"), y = XInput.Controls.GetAxis("Left Stick Y");
            Vector3 f = Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up).normalized, r = Vector3.ProjectOnPlane(cam.transform.right, Vector3.up).normalized;
            Vector3 s = f * y + r * x; if (s.magnitude < 0.5f) return false;
            return Vector3.Dot(s.normalized, fwd) > 0.5f;
        }

        void KeepWallRun()
        {
            var w = WallRun; var body = I.I._Rigidbody; float dt = Time.fixedDeltaTime, t = Time.time - w.StartTime;
            Vector3 pos = I.I.transform.position + Vector3.up * 0.4f;
            RaycastHit hit;
            // the wall again, along the last normal, and a little ahead (curved walls)
            if (!FindRunWall(pos, -w.Normal, 3f, out hit) && !FindRunWall(pos + w.Dir * w.Speed * dt, -w.Normal, 3f, out hit)) { EndWallRun("wall ended"); return; }
            Vector3 n = new Vector3(hit.normal.x, 0, hit.normal.z).normalized;
            w.Normal = n; w.Wall = hit.collider;
            w.Dir = Vector3.ProjectOnPlane(w.Dir, n).normalized;
            if (Physics.Raycast(pos, w.Dir, 0.6f + w.Speed * dt, WallMask, QueryTriggerInteraction.Ignore)) { EndWallRun("blocked ahead"); return; }
            w.Speed -= WallRunState.DragAt(w.Speed) * dt;
            float k = Mathf.Clamp01(t / WallRunState.HoldTime);
            w.Vy -= 25f * Mathf.Lerp(0.15f, 0.7f, k) * dt; // gravity comes back over the hold
            if (w.Speed < WallRunState.KeepSpeed) { EndWallRun("slow"); return; }
            if (t > WallRunState.HoldTime) { EndWallRun("tired"); return; }
            if (I.I.IsGrounded() && I.RcH["RaycastHit"].normal.y > 0.5f) { EndWallRun("landed"); return; }

            float gap = Mathf.MoveTowards(hit.distance, WallRunState.Gap, 15f * dt); // slides in to the wall when it was seen a step ahead
            Vector3 p = new Vector3(hit.point.x, body.position.y, hit.point.z) + n * gap;
            body.position = p; I.I.transform.position = p;
            Vector3 vel = w.Dir * w.Speed + Vector3.up * w.Vy;
            body.velocity = vel; I.Vec["AirMotionVelocity"] = vel; I.Flt["CurSpeed"] = w.Speed;
            I.I.transform.rotation = Quaternion.LookRotation(w.Dir, Vector3.up);
            Vector3 lean = Vector3.Slerp(Vector3.up, n, WallRunState.Tilt / 90f);
            I.Vec["ForwardMeshRotation"] = w.Dir; I.Vec["UpMeshRotation"] = lean;
            I.Qua["GeneralMeshRotation"] = Quaternion.LookRotation(w.Dir, lean);
            I.I.Animator.ResetTrigger("On Air Fall");
            w.Longest = Mathf.Max(w.Longest, t);
        }

        public void EndWallRun(string why)
        {
            var w = WallRun; if (!w.Active) return;
            w.Active = false; w.EndTime = Time.time; w.LastWall = w.Wall; w.LastEnd = why; WallRunActive = false;
            I.I.Animator.ResetTrigger("On Ground");
        }

        public bool CanJumpOffWallRun() => WallRun.Active && CheckGameState() && XInput.Controls.GetButtonDown("Button A");

        public void JumpOffWallRun()
        {
            var w = WallRun; var body = I.I._Rigidbody;
            Vector3 vel = w.Dir * w.Speed * 0.9f + w.Normal * WallRunState.JumpOut + Vector3.up * WallRunState.JumpUp;
            EndWallRun("jumped"); w.LastWall = null;
            Vector3 flat = new Vector3(vel.x, 0, vel.z);
            I.I.transform.rotation = Quaternion.LookRotation(flat.normalized, Vector3.up);
            I.Flt["CurSpeed"] = flat.magnitude; body.velocity = vel; I.Vec["AirMotionVelocity"] = vel;
            I.I.StateMachine.ChangeState(I.I.GetState("StateJump"));
        }
    }
}
