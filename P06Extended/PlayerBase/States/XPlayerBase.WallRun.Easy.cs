namespace P06X
{
    using HarmonyLib;
    using UnityEngine;
    using Helpers;

    /// <summary>
    /// "Easy Wall Run" (Moveset_WallRunEasy, F12 under Wall Run, default on; off = the wall run exactly as before). The author
    /// and their sister: running on the helix library's book walls should be effortless, with no snapping, stopping or flipping
    /// through surfaces, and boosting along the wall should put you on it. On every wall run:
    ///  1. the wall normal turns toward the hit normal at most EasyTurnRate deg/s instead of copying it (facet and pilaster
    ///     changes no longer snap the direction, the lean or the camera); the camera hold also low-passes its offsets;
    ///  2. something sticking out of the wall up to MaxBulge (0.75 m) is passed: the gap to the wall widens smoothly before it
    ///     and closes after it; only a real wall across the path ends the run ("blocked ahead");
    ///  3. 0.2 s of missed rays before "wall ended" (he keeps going along the wall meanwhile);
    ///  6. never through a surface: the position stays at the lane from the filtered wall plane, under any ceiling and above the
    ///     floor, and a capsule sweep from the old to the new position ends the run in place if it would cross a collider.
    /// On walls named "wallrun_books_..." (the helix book walls) also:
    ///  3b. no same-wall lockout between pieces;
    ///  4. no time limit and no returning gravity: his feet settle 4.3-5.2 m above the floor 2.5 m out from the wall (the helix
    ///     ramp; never above 6.4) and follow the ramp down; things sticking out every few metres keep the wider lane between them; low drag (BooksDrag), so boost speed lasts. Ends on A (jump off), the stick held away from the wall for
    ///     0.25 s (he drops back to the carpet, running along it), too slow, or the wall really ending;
    ///  5. starting from the ground: running at the wall run's Min Speed or more, a book wall within reach at a grazing angle,
    ///     and boosting or the stick leaning toward the wall: he rides up onto it over a short rise. Running up a steep bank (ground
    ///     steeper than ~53 deg) whose top meets a book wall starts it too, with his own upward speed and no hop. Running alongside with no
    ///     boost and the stick neutral or away never starts it.
    /// For the levels DLL (falling books): WallRunActive, WallRunPoint, WallRunNormal, WallRunDir, updated every physics step.
    /// </summary>
    public partial class XPlayerBase : MonoBehaviour
    {
        static bool EasyOn => XDebug.Instance?.Moveset_WallRunEasy != null && XDebug.Instance.Moveset_WallRunEasy.Value;

        public static bool WallRunActive;
        public static Vector3 WallRunPoint, WallRunNormal, WallRunDir;

        public const float EasyTurnRate = 170f;  // deg/s (under 3 deg per physics step)
        public const float EasyGrace = 0.2f;     // s of missed rays
        public const float BooksDrag = 1f;       // m/s lost per second on book walls
        public const float SlopeGain = 12f;      // book walls: m/s^2 gained per unit of the floor's drop rate over speed (down the ramp speeds him up)
        public const float BoostHold = 32f, BoostAccel = 8f, BooksMaxSpeed = 60f; // book walls, boost held: back up to 32 m/s, no drag
        // book walls: his feet settle between BandLow and BandHigh above the floor 2.5 m out from the wall (the helix ramp, not the
        // bank at the wall's foot) and never go above BandTop. Test override: env P06X_WALLRUN_BAND="low,high,top".
        public static float BandLow = 4.3f, BandHigh = 5.2f, BandTop = 6.4f;
        public const float FloorOut = 2.5f;
        public const float BulgeHold = 1f;       // s the wider lane is kept after the last thing sticking out (pilasters every 8 m: no bobbing)
        public const float SteepY = 0.6f;        // ground normal y under this (steeper than ~53 deg) whose top meets a book wall: start from it
        static bool bandRead;
        static void ReadBand()
        {
            if (bandRead) return; bandRead = true;
            var e = System.Environment.GetEnvironmentVariable("P06X_WALLRUN_BAND"); if (string.IsNullOrEmpty(e)) return;
            var p = e.Split(','); float a, b, c;
            if (p.Length == 3 && float.TryParse(p[0], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out a) && float.TryParse(p[1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out b) && float.TryParse(p[2], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out c)) { BandLow = a; BandHigh = b; BandTop = c; }
        }
        public const float AwayTime = 0.25f;     // s of stick away from the wall to drop off
        public const float MaxBulge = 0.75f;     // m, how far out from the wall something may stick and still be passed
        const float WidenRate = 8f, NarrowRate = 3f, LookAheadTime = 0.15f;

        // test only: env P06X_WALLRUN_BOOKS_ANY=1 treats every run wall as a book wall (botWALL on the test stage)
        static readonly bool booksAny = System.Environment.GetEnvironmentVariable("P06X_WALLRUN_BOOKS_ANY") == "1";
        public static bool IsBooksWall(Collider c)
        {
            if (!c) return false;
            if (booksAny) return true;
            return c.name.StartsWith("wallrun_books_", System.StringComparison.OrdinalIgnoreCase) || c.gameObject.name.StartsWith("wallrun_books_", System.StringComparison.OrdinalIgnoreCase);
        }

        // the run wall along a ray, looking through anything in front of it (pilasters and lamps standing through the skin)
        bool FindRunWallThrough(Vector3 pos, Vector3 dir, float reach, out RaycastHit hit)
        {
            hit = default(RaycastHit);
            var hits = Physics.RaycastAll(pos, dir, reach, WallMask, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue; bool found = false;
            foreach (var h in hits)
            {
                if (h.distance >= best || !h.collider) continue;
                if (Mathf.Abs(Vector3.Dot(h.normal, Vector3.up)) > Mathf.Sin(WallRunState.MaxWallTilt * Mathf.Deg2Rad)) continue;
                if (Vector3.Dot(h.normal, dir) > 0f || IsSlippery(h.collider) || !WallAllowed(h) || !IsRunWall(h.collider)) continue;
                best = h.distance; hit = h; found = true;
            }
            return found;
        }

        static Vector3 Flat(Vector3 v) { v.y = 0f; return v.sqrMagnitude > 1e-8f ? v.normalized : Vector3.zero; }

        void PublishWallRun()
        {
            var w = WallRun; WallRunActive = w.Active;
            if (w.Active && I != null && I.I != null) { WallRunPoint = I.I.transform.position; WallRunNormal = w.Normal; WallRunDir = w.Dir; }
        }

        // the stick, turned into the world by the camera (zero when under half way)
        // During the hold the stick is read against the run, not the camera: up is along the run, left/right is off or into the
        // wall, so a player holding forward never drops off because the camera swung out from the wall.
        static Vector3 StickRunRelative(Vector3 dir)
        {
            float x = XInput.Controls.GetAxis("Left Stick X"), y = XInput.Controls.GetAxis("Left Stick Y");
            Vector3 f = Flat(dir); if (f == Vector3.zero) return Vector3.zero; Vector3 r = Vector3.Cross(Vector3.up, f);
            Vector3 s = f * y + r * x; return s.magnitude < 0.5f ? Vector3.zero : s.normalized;
        }

        static Vector3 StickWorld()
        {
            var cam = Camera.main; if (!cam) return Vector3.zero;
            float x = XInput.Controls.GetAxis("Left Stick X"), y = XInput.Controls.GetAxis("Left Stick Y");
            Vector3 f = Flat(cam.transform.forward), r = Flat(cam.transform.right);
            Vector3 s = f * y + r * x; return s.magnitude < 0.5f ? Vector3.zero : s.normalized;
        }

        void InitEasy(RaycastHit hit, Vector3 pos)
        {
            var w = WallRun;
            w.Easy = true; w.Books = IsBooksWall(hit.collider); w.Plane = hit.point;
            w.Lane = Mathf.Max(Vector3.Dot(pos - hit.point, w.Normal), 0.3f); w.Bulge = 0f; w.Miss = 0f; w.Away = 0f;
            w.GroundRate = 0f; w.LastGround = float.NaN; w.FromGround = false; w.HoldUntil = -1f; w.Leaving = false;
        }

        [HarmonyPatch(typeof(SonicNew), "StateGround")]
        public class WallRun_StateGround
        {
            public static void Postfix(SonicNew __instance)
            {
                if (XI == null || I == null || I.I != __instance || !WallRunOn || !EasyOn || XI.WallRun.Active) return;
                XI.TryStartFromGround();
                XI.PublishWallRun();
            }
        }

        void TryStartFromGround()
        {
            var w = WallRun; ReadBand();
            if (Time.time - w.EndTime < 0.5f || I.I.GetState() != "Ground") return;
            var body = I.I._Rigidbody; Vector3 v = body.velocity, flat = new Vector3(v.x, 0, v.z); float speed = flat.magnitude;
            if (speed < WallRunState.MinSpeed) return;
            Vector3 fwd = flat / speed, side = Vector3.Cross(Vector3.up, fwd);
            Vector3 pos = I.I.transform.position + Vector3.up * 0.6f;
            float ahead = Mathf.Max(WallRunState.Reach * 1.5f, speed * Time.fixedDeltaTime * 4f);
            RaycastHit hit = default(RaycastHit); bool found = false, steep = false;
            // running up a steep bank whose top meets a book wall (the helix): the wall is up the slope
            Vector3 gn = I.RcH["RaycastHit"].normal;
            if (gn.y < SteepY && gn.y > 0.1f)
            {
                Vector3 upSlope = -Flat(gn);
                foreach (float hgt in new[] { 0.6f, 1.6f, 2.6f })
                    if (FindRunWall(I.I.transform.position + Vector3.up * hgt, upSlope, 3.5f, out hit) && IsBooksWall(hit.collider)) { found = steep = true; break; }
            }
            if (!found)
                foreach (var s in new[] { 1f, -1f })
                {
                    if ((FindRunWall(pos, side * s, WallRunState.Reach + 0.4f, out hit) || FindRunWall(pos, (fwd * 0.866f + side * s * 0.5f).normalized, ahead, out hit)) && IsBooksWall(hit.collider)) { found = true; break; }
                }
            if (!found) return;
            Vector3 n = Flat(hit.normal); if (n == Vector3.zero) return;
            float into = -Vector3.Dot(fwd, n);
            if (into < -0.2f || into > Mathf.Sin(WallRunState.MaxAngle * Mathf.Deg2Rad)) return;
            bool boosting = BoostState != null && BoostState.IsBoosting;
            bool lean = Vector3.Dot(StickWorld(), -n) > 0.35f;
            if (!boosting && !lean && !steep) return;
            I.I.StateMachine.ChangeState(I.I.GetState("StateAir"));
            w.Active = true; w.Wall = hit.collider; w.Normal = n; w.StartTime = Time.time; w.Runs++;
            w.Dir = Flat(Vector3.ProjectOnPlane(fwd, n)); w.Speed = speed; w.Vy = steep ? Mathf.Clamp(v.y, 0f, 8f) : 3f;
            InitEasy(hit, pos); w.FromGround = !steep; w.Lane = Mathf.Max(w.Lane, Vector3.Dot(body.position - hit.point, n));
            if (!steep) { Vector3 p = body.position + Vector3.up * 0.15f; body.position = p; I.I.transform.position = p; }
            KeepWallRunEasy();
        }

        // Steering off a book wall: still held (no fall state), he moves out from the wall at LeaveOut m/s and down (LeaveDown m/s, so from the
        // band he is on the bank in about a quarter second) onto the surface
        // below (the helix bank), following it while it is too steep to stand on, and lands running on the first ground he can
        // stand on (normal y over 0.5) with his speed along it, so a drift held from the wall starts at once. After 1 s the air
        // state takes over.
        public const float LeaveOut = 9f, LeaveDown = 18f, LeaveMax = 1f;
        void LeaveWall()
        {
            var w = WallRun; var body = I.I._Rigidbody; float dt = Time.fixedDeltaTime, k = Time.time - w.LeaveT;
            if (k > LeaveMax) { EndWallRun("steered off (air)"); return; }
            Vector3 cur = body.position, p = cur + w.Normal * (LeaveOut * dt);
            RaycastHit g; bool ground = Physics.Raycast(p + Vector3.up * 1.2f, Vector3.down, out g, 8f, WallMask, QueryTriggerInteraction.Ignore);
            if (ground && cur.y - g.point.y <= 0.15f + LeaveDown * dt && g.normal.y > 0.5f)
            {
                // land: on the ground, running along it at his speed
                p.y = g.point.y + 0.02f;
                Vector3 along = Vector3.ProjectOnPlane(w.Dir, g.normal).normalized; Vector3 v = along * w.Speed;
                EndWallRun("steered off");
                body.position = p; I.I.transform.position = p; body.velocity = v;
                I.Vec["AirMotionVelocity"] = v; I.Flt["CurSpeed"] = w.Speed;
                I.I.transform.rotation = Quaternion.LookRotation(Flat(v) == Vector3.zero ? w.Dir : Flat(v), Vector3.up);
                I.Vec["UpMeshRotation"] = g.normal; I.Vec["ForwardMeshRotation"] = along; I.Qua["GeneralMeshRotation"] = Quaternion.LookRotation(along, g.normal);
                I.I.StateMachine.ChangeState(I.I.GetState("StateGround"));
                return;
            }
            if (ground) p.y = Mathf.Max(g.point.y + 0.02f, cur.y - LeaveDown * dt); else p.y = cur.y - LeaveDown * dt;
            body.position = p; I.I.transform.position = p;
            Vector3 vel = w.Dir * w.Speed; body.velocity = vel; I.Vec["AirMotionVelocity"] = vel; I.Flt["CurSpeed"] = w.Speed;
            Vector3 lean = Vector3.Slerp(Vector3.up, w.Normal, WallRunState.Tilt / 90f * Mathf.Clamp01(1f - k / 0.25f));
            I.Vec["ForwardMeshRotation"] = w.Dir; I.Vec["UpMeshRotation"] = lean; I.Qua["GeneralMeshRotation"] = Quaternion.LookRotation(w.Dir, lean);
        }

        void KeepWallRunEasy()
        {
            var w = WallRun; var body = I.I._Rigidbody; float dt = Time.fixedDeltaTime, t = Time.time - w.StartTime; ReadBand();
            if (w.Leaving) { LeaveWall(); return; }
            Vector3 cur = body.position, pos = I.I.transform.position + Vector3.up * 0.4f;
            int mask = WallMask;

            // the wall: along the filtered normal, and a little ahead (curved walls)
            RaycastHit hit; bool got = FindRunWallThrough(pos, -w.Normal, w.Lane + 2f, out hit) || FindRunWallThrough(pos + w.Dir * w.Speed * dt, -w.Normal, w.Lane + 2f, out hit);
            // anything nearer than the lane beside him is something sticking out, not the wall
            RaycastHit any; float beside = 0f;
            if (Physics.Raycast(pos, -w.Normal, out any, w.Lane + 0.5f, mask, QueryTriggerInteraction.Ignore) && any.distance < w.Lane - 0.12f) beside = w.Lane - any.distance;
            bool sticking = beside > 0f && hit.distance < w.Lane - 0.12f;
            if (got && !sticking)
            {
                Vector3 rn = Flat(hit.normal);
                if (rn != Vector3.zero)
                {
                    w.Normal = Flat(Vector3.RotateTowards(w.Normal, rn, EasyTurnRate * Mathf.Deg2Rad * dt, 0f));
                    w.Plane = hit.point; w.Wall = hit.collider;
                }
                w.Miss = 0f;
            }
            else if (got && Vector3.Angle(Flat(hit.normal), w.Normal) < 25f)
            {
                // nearer than the lane, but facing the same way: on a curved wall that is the wall itself coming closer because
                // the run went straight. Keep turning the normal with it (not the plane); before, the normal froze here and the run
                // drifted up to 90 degrees off the helix wall until holding along the helix read as "away" (helix v5/v6, deg ~290)
                w.Normal = Flat(Vector3.RotateTowards(w.Normal, Flat(hit.normal), EasyTurnRate * Mathf.Deg2Rad * dt, 0f));
                w.Miss = 0f;
            }
            else if (!got)
            {
                // the first 0.5 s after contact, low over a floor (under 0.6 m) with the wall plane still near: keep the hold instead of
                // counting misses (helix top, deg 200-241: a slab under his feet and the wall lost for a moment right after contact)
                bool settle = t < 0.5f && Vector3.Dot(pos - w.Plane, w.Normal) < w.Lane + 1.2f && Physics.Raycast(cur + Vector3.up * 0.3f, Vector3.down, 0.9f, mask, QueryTriggerInteraction.Ignore);
                if (!settle) w.Miss += dt;
                if (w.Miss > EasyGrace) { RaycastHit gg; float fh = Physics.Raycast(cur + Vector3.up * 0.5f, Vector3.down, out gg, 20f, mask, QueryTriggerInteraction.Ignore) ? cur.y - gg.point.y : -1f; w.LastEndInfo = "lane " + w.Lane.ToString("0.00") + " bulge " + w.Bulge.ToString("0.00") + " over floor " + fh.ToString("0.00") + " vy " + w.Vy.ToString("0.0") + " last wall " + (w.Wall ? w.Wall.name : "-") + " plane dist " + Vector3.Dot(pos - w.Plane, w.Normal).ToString("0.00"); EndWallRun("wall ended"); return; }
            }
            w.Dir = Flat(Vector3.ProjectOnPlane(w.Dir, w.Normal)); if (w.Dir == Vector3.zero) { EndWallRun("wall ended"); return; }

            // what is ahead: rays along the run at the lane and further out; the wall itself curving ahead doesn't count
            float planeD = Vector3.Dot(pos - w.Plane, w.Normal); Vector3 onPlane = pos - w.Normal * planeD;
            // (rays at his inner side, 0.25 m from the wall, at his feet and chest; floors and ceilings don't count)
            float look = Mathf.Max(1.2f, w.Speed * LookAheadTime), need = -1f, nearest = float.MaxValue;
            onPlane.y = cur.y;
            for (float o = 0f; o <= MaxBulge + 0.01f; o += 0.25f)
            {
                bool block = false;
                foreach (float up in new[] { 0.15f, 0.65f })
                {
                    RaycastHit h; Vector3 from = onPlane + w.Normal * (0.25f + o) + Vector3.up * up;
                    if (Physics.Raycast(from, w.Dir, out h, look, mask, QueryTriggerInteraction.Ignore) && Mathf.Abs(h.normal.y) < 0.7f && Vector3.Angle(Flat(h.normal), w.Normal) > 50f)
                    { block = true; if (h.distance < nearest) { nearest = h.distance; w.LastEndInfo = "across: " + h.collider.name + " at " + h.point.ToString("F1") + " normal " + Flat(h.normal).ToString("F2") + " " + Vector3.Angle(Flat(h.normal), w.Normal).ToString("0") + " deg off, out " + o.ToString("0.00") + " up " + up.ToString("0.00"); } }
                }
                if (!block) { need = o > 0f ? o + 0.05f : 0f; break; }
            }
            if (need < 0f)
            {
                if (nearest < 0.6f + w.Speed * dt * 2f) { EndWallRun("blocked ahead"); return; }
                need = w.Bulge; // a wall across, still far: keep the lane, it ends when it is near
            }
            if (beside > 0f) need = Mathf.Max(need, w.Bulge);
            if (need > 0.01f) w.HoldUntil = Time.time + BulgeHold;
            if (need < w.Bulge && Time.time < w.HoldUntil) need = w.Bulge; // several in a row: keep the wider lane between them
            w.Bulge = Mathf.MoveTowards(w.Bulge, Mathf.Min(need, MaxBulge + 0.1f), (need > w.Bulge ? WidenRate : NarrowRate) * dt);
            float lane = WallRunState.Gap + w.Bulge;
            w.Lane = w.Lane > lane ? Mathf.MoveTowards(w.Lane, lane, 6f * dt) : lane;

            // speed and height
            if (w.Books)
            {
                // the ramp: down speeds him up, up slows him; the boost button holds boost speed with no drag
                bool boost = IsHoldingBoost();
                w.Speed += (Mathf.Clamp(-SlopeGain * w.GroundRate / Mathf.Max(w.Speed, 5f), -3f, 3f) - (boost ? 0f : BooksDrag)) * dt;
                if (boost && w.Speed < BoostHold) w.Speed = Mathf.MoveTowards(w.Speed, BoostHold, BoostAccel * dt);
                w.Speed = Mathf.Min(w.Speed, BooksMaxSpeed);
            }
            else w.Speed -= WallRunState.DragAt(w.Speed) * dt;
            if (w.Speed < WallRunState.KeepSpeed) { EndWallRun("slow"); return; }
            if (w.Books)
            {
                RaycastHit g;
                if (Physics.Raycast(cur + w.Normal * FloorOut + Vector3.up * 1f, Vector3.down, out g, 14f, mask, QueryTriggerInteraction.Ignore) || Physics.Raycast(cur + Vector3.up * 0.5f, Vector3.down, out g, 10f, mask, QueryTriggerInteraction.Ignore))
                {
                    if (!float.IsNaN(w.LastGround)) w.GroundRate = Mathf.Lerp(w.GroundRate, (g.point.y - w.LastGround) / dt, 1f - Mathf.Exp(-dt / 0.15f));
                    w.LastGround = g.point.y;
                    float h = cur.y - g.point.y, want = (Mathf.Clamp(h, BandLow, BandHigh) - h) / 0.3f + w.GroundRate;
                    w.Vy = Mathf.MoveTowards(w.Vy, Mathf.Clamp(want, -8f, 7f), 30f * dt);
                    if (h > BandTop - 0.3f && w.Vy > w.GroundRate) w.Vy = w.GroundRate;
                }
                else { w.Vy -= 25f * 0.3f * dt; w.LastGround = float.NaN; }
                if (w.FromGround && t < 0.3f) w.Vy = Mathf.Max(w.Vy, 3f);
                // the stick held away from the wall drops him back to the floor, running along the wall
                w.Away = Vector3.Dot(StickRunRelative(w.Dir), w.Normal) > 0.5f ? w.Away + dt : 0f;
                if (w.Away > AwayTime) { w.Leaving = true; w.LeaveT = Time.time; LeaveWall(); return; }
            }
            else
            {
                float k = Mathf.Clamp01(t / WallRunState.HoldTime);
                w.Vy -= 25f * Mathf.Lerp(0.15f, 0.7f, k) * dt;
                if (t > WallRunState.HoldTime) { EndWallRun("tired"); return; }
                if (I.I.IsGrounded() && I.RcH["RaycastHit"].normal.y > 0.5f) { EndWallRun("landed"); return; }
            }

            // the new position: the lane from the filtered wall plane, under any ceiling, above the floor, and never across a collider
            Vector3 p = cur;
            if (w.Miss <= 0f) { float d = Vector3.Dot(cur - w.Plane, w.Normal); p = cur + w.Normal * (w.Lane - d); p.y = cur.y; }
            RaycastHit c;
            if (Physics.Raycast(p + Vector3.up * 0.5f, Vector3.up, out c, 2f, mask, QueryTriggerInteraction.Ignore)) { p.y = Mathf.Min(p.y, c.point.y - 0.9f); if (w.Vy > 0f) w.Vy = 0f; }
            if (Physics.Raycast(p + Vector3.up * 0.5f, Vector3.down, out c, 0.6f, mask, QueryTriggerInteraction.Ignore)) p.y = Mathf.Max(p.y, c.point.y);
            if (w.Books && !float.IsNaN(w.LastGround)) p.y = Mathf.Min(p.y, w.LastGround + BandTop);
            Vector3 move = p - cur;
            if (move.sqrMagnitude > 1e-6f && Physics.CapsuleCast(cur + Vector3.up * 0.05f, cur + Vector3.up * 0.55f, 0.2f, move.normalized, move.magnitude, mask, QueryTriggerInteraction.Ignore))
            {
                // keep his distance from the wall this step (coming up off the bank, or something the rays missed) and try again
                float dc = Vector3.Dot(cur - w.Plane, w.Normal), dp = Vector3.Dot(p - w.Plane, w.Normal);
                if (dp < dc) { p += w.Normal * (dc - dp); w.Lane = Mathf.Max(w.Lane, dc); }
                move = p - cur;
                if (move.sqrMagnitude > 1e-6f && Physics.CapsuleCast(cur + Vector3.up * 0.05f, cur + Vector3.up * 0.55f, 0.2f, move.normalized, move.magnitude, mask, QueryTriggerInteraction.Ignore))
                { EndWallRun("blocked"); return; }
            }
            body.position = p; I.I.transform.position = p;
            Vector3 vel = w.Dir * w.Speed + Vector3.up * w.Vy;
            body.velocity = vel; I.Vec["AirMotionVelocity"] = vel; I.Flt["CurSpeed"] = w.Speed;
            I.I.transform.rotation = Quaternion.LookRotation(w.Dir, Vector3.up);
            Vector3 leanUp = Vector3.Slerp(Vector3.up, w.Normal, WallRunState.Tilt / 90f);
            I.Vec["ForwardMeshRotation"] = w.Dir; I.Vec["UpMeshRotation"] = leanUp;
            I.Qua["GeneralMeshRotation"] = Quaternion.LookRotation(w.Dir, leanUp);
            I.I.Animator.ResetTrigger("On Air Fall");
            w.Longest = Mathf.Max(w.Longest, t);
        }
    }
}
