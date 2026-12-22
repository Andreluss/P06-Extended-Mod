using UnityEngine;

namespace P06X
{
    using Helpers;

    public partial class XPlayerBase : MonoBehaviour
    {
        /// <summary>
        /// "Boost Hugs Curved Ground" (Moveset_BoostCurveStick): while boosting on ground that curves up into the player
        /// (a loop, a half-pipe, a banked turn, the inside of a shaft), the boost holds him on it as a banked wall would.
        /// One rule: the curvature κ is how much the ground normal turns per metre travelled, measured over the last few
        /// metres (so single mesh facets don't count), signed: concave when the normal tilts back against the motion.
        /// Where κ &gt; 0 the boost takes out the part of the velocity leaving the surface (in proportion to κ, all of it from
        /// R 30 m down) and pulls into the surface with v²κ (at most 40 m/s²). Flat or straight ground: κ = 0, nothing changes.
        /// A crest or ramp top is convex: κ &lt; 0, nothing changes, he launches as before. A crease (the normal jumping more
        /// than 25° in one step, like a floor meeting a wall) is not a curve: it starts the measurement again.
        /// If he lifts off a concave surface without jumping, the surface is looked for within 2 m along the last normal and
        /// the hold goes on while it is there. Never while jumping (0.3 s), after a spring, dash panel or launcher (0.5 s), on a
        /// rail, clinging, hurt or stomping.
        /// The drift counts as being on the ground. Over a gentle crest or kink (the ground ahead within 1.5 m below
        /// and turned less than 12° away) the boost follows the ground instead of flying off it; a ramp top, a real crest
        /// or an edge (more than 12°, or nothing below) launches as before.
        /// </summary>
        public class BoostCurve
        {
            public const float MaxPull = 40f, FullHoldKappa = 1f / 30f, Window = 3f, Crease = 25f, Reach = 2f, GlueAngle = 15f, GlueDepth = 1.5f;
            public int Glued; // for tests
            public Vector3 Normal;
            public Vector3[] Ns = new Vector3[16], Ps = new Vector3[16]; public int Count; // the last ground samples, newest last
            public float Kappa, JumpTime = -9f, LaunchTime = -9f;
            public bool LeftByJump;
            public float GroundTime = -9f;
            public float MaxCorrection, Total; public int Steps; // for tests: the biggest velocity change made, and how many steps acted
        }
        public BoostCurve CurveState = new BoostCurve();

        // "Boost Trace Log" (Debug_BoostTrace): while boosting, one line per state change and per hold correction over 1 m/s,
        // written to <mod files>/boost_trace.log, to find what lifts the player in a level.
        string traceState = ""; float traceSecond; int traceLines; Vector3 traceVel;
        private void Trace(string what, Vector3 before, Vector3 after)
        {
            if (!XDebug.Instance.Debug_BoostTrace.Value) return;
            if ((int)Time.time != (int)traceSecond) { traceSecond = Time.time; traceLines = 0; }
            if (++traceLines > 25) return;
            try
            {
                var p = I.I.transform.position; RaycastHit h = I.RcH["RaycastHit"];
                var input = Singleton<RInput>.Instance.Get<Rewired.Player>("P");
                string line = string.Format(System.Globalization.CultureInfo.InvariantCulture,
                    "{0:0.00} {1} pos ({2:0.0},{3:0.0},{4:0.0}) speed {5:0.0} vy {6:0.0}->{7:0.0} ground tilt {8:0} deg kappa {9:0.000} drift {10} B {11} stick ({12:0.00},{13:0.00}) {14}",
                    Time.time, Levels(), p.x, p.y, p.z, after.magnitude, before.y, after.y, h.normal == Vector3.zero ? -1f : Vector3.Angle(h.normal, Vector3.up),
                    CurveState.Kappa, XSonicNew.XInstance != null && XSonicNew.XInstance.Drift.Active ? "on" : "off", input.GetButton(XInput.REWIRED_B) ? "held" : "-",
                    input.GetAxis("Left Stick X"), input.GetAxis("Left Stick Y"), what);
                System.IO.File.AppendAllText(XCommon.ModFilesPath + "boost_trace.log", line + "\n");
            }
            catch { }
        }
        private static string Levels() { return UnityEngine.SceneManagement.SceneManager.GetActiveScene().name; }

        private void ResetBoostCurve() { var c = CurveState; c.Count = 0; c.Kappa = 0f; }

        private static void AddSample(BoostCurve c, Vector3 n, Vector3 p)
        {
            if (c.Count > 0)
            {
                float step = (p - c.Ps[c.Count - 1]).magnitude;
                if (step < 0.05f) return;
                if (Vector3.Angle(c.Ns[c.Count - 1], n) > BoostCurve.Crease) c.Count = 0; // a crease, not a curve
            }
            if (c.Count == c.Ns.Length) { System.Array.Copy(c.Ns, 1, c.Ns, 0, c.Count - 1); System.Array.Copy(c.Ps, 1, c.Ps, 0, c.Count - 1); c.Count--; }
            c.Ns[c.Count] = n; c.Ps[c.Count] = p; c.Count++;
            // the oldest sample within the window behind
            float path = 0f; int j = c.Count - 1;
            while (j > 0 && path < BoostCurve.Window) { path += (c.Ps[j] - c.Ps[j - 1]).magnitude; j--; }
            if (path < 1f) { c.Kappa = 0f; return; }
            Vector3 n0 = c.Ns[j], n1 = c.Ns[c.Count - 1];
            float k = Vector3.Angle(n0, n1) * Mathf.Deg2Rad / path;
            if (k < 1e-4f) { c.Kappa = 0f; return; }   // R over 10 km: flat
            Vector3 along = (c.Ps[c.Count - 1] - c.Ps[j]).normalized;
            c.Kappa = Vector3.Dot(n1 - n0, along) < 0f ? k : -k;
        }

        /// <summary>Over a gentle convex kink the boost would carry him straight on into the air: turn the velocity onto the ground ahead instead.</summary>
        private void FollowGentleCrest(BoostCurve c, Rigidbody body, RaycastHit hit)
        {
            Vector3 v = body.velocity; float speed = v.magnitude;
            if (speed < 1f) return;
            Vector3 n = hit.normal;
            Vector3 ahead = transform.position + v * Time.fixedDeltaTime;
            LayerMask mask = I.I.GetPropValue<LayerMask>("Collision_Mask");
            RaycastHit next;
            if (!Physics.Raycast(ahead + n * 0.5f, -n, out next, 0.5f + 0.25f + BoostCurve.GlueDepth, mask, QueryTriggerInteraction.Ignore)) return; // an edge: off he goes
            float turn = Vector3.Angle(n, next.normal);
            if (turn < 0.5f || turn > BoostCurve.GlueAngle) return;                // flat, or a real crest or ramp top
            if (Vector3.Dot(next.normal - n, v) <= 0f) return;                       // concave: the hold above handles it
            Vector3 along = Vector3.ProjectOnPlane(v, next.normal);
            if (along.sqrMagnitude < 0.01f) return;
            Vector3 nv = along.normalized * speed;
            float change = (nv - v).magnitude;
            body.velocity = nv; c.Glued++;
            if (change > 1f) Trace("crest follow " + change.ToString("0.0") + " m/s (turn " + turn.ToString("0") + " deg)", v, nv);
            c.MaxCorrection = Mathf.Max(c.MaxCorrection, change); c.Total += change; c.Steps++;
        }

        /// <summary>
        /// "Boost and Drift Stay Down Over Bumps" (Moveset_StayDownOverBumps): the game's ground check reaches 0.5 m and
        /// does not grow with speed, so at boost speed a seam, a slab step or a gentle crest lifts him off for a few frames
        /// (Ground/Air flicker, and a drift ends there). When the ground is still under him, within 0.6 m plus how far a
        /// 20° drop falls away in one step at his speed, and he moves along it (under GlueAngle, 15°, off its surface,
        /// its tilt within 25° of the last ground), he is put back on it at the same speed. Ramps, real crests and edges
        /// with nothing below still launch.
        /// </summary>
        public bool StayDownOverBump(Vector3 up)
        {
            if (!XDebug.Instance.Moveset_StayDownOverBumps.Value || up == Vector3.zero) return false;
            var body = I.I._Rigidbody;
            Vector3 v = body.velocity;
            float speed = v.magnitude;
            if (speed < 1f) return false;
            float reach = 0.6f + speed * Time.fixedDeltaTime * 0.364f; // tan 20°
            LayerMask mask = I.I.GetPropValue<LayerMask>("Collision_Mask");
            RaycastHit hit;
            if (!Physics.Raycast(body.position + up * 0.3f, -up, out hit, reach + 0.3f, mask, QueryTriggerInteraction.Ignore)) return false;
            if (Vector3.Angle(hit.normal, up) > 25f || Vector3.Angle(hit.normal, Vector3.up) > 75f) return false;
            if (Mathf.Abs(Vector3.Dot(v / speed, hit.normal)) > Mathf.Sin(BoostCurve.GlueAngle * Mathf.Deg2Rad)) return false;
            Vector3 p = hit.point + hit.normal * 0.25f;
            I.I.transform.position = p; body.position = p;
            body.velocity = Vector3.ProjectOnPlane(v, hit.normal).normalized * speed;
            I.RcH["RaycastHit"] = hit;
            return true;
        }

        /// <summary>
        /// The game's ground check is one 0.5 m ray straight down from the pivot. While boosting or drifting on the ground,
        /// when it misses (a crack between floor slabs, a small step down, a gentle crest at speed), look again with the
        /// speed-scaled reach of StayDownOverBump; if the ground is there, he counts as grounded and the running or drift
        /// state puts him on it, so he does not flip to the air for a frame.
        /// </summary>
        [HarmonyLib.HarmonyPatch(typeof(PlayerBase), "IsGrounded")]
        public class StayDown_IsGrounded
        {
            public static void Postfix(PlayerBase __instance, ref bool __result)
            {
                if (__result || XI == null || I == null || I.I != __instance || !XDebug.Instance.Moveset_StayDownOverBumps.Value) return;
                bool drifting = XSonicNew.XInstance != null && XSonicNew.XInstance.Drift.Active;
                if (!drifting && !XI.BoostState.IsBoosting) return;
                string state = __instance.GetState();
                if (state != "Ground" && !(drifting && state == "Slide")) return;
                RaycastHit hit;
                if (!XI.FindGroundBelow(__instance.transform.up, out hit)) return;
                I.RcH["RaycastHit"] = hit;
                __result = true;
            }
        }

        public bool FindGroundBelow(Vector3 up, out RaycastHit hit)
        {
            hit = default(RaycastHit);
            var body = I.I._Rigidbody;
            Vector3 v = body.velocity;
            float speed = v.magnitude;
            if (speed < 1f) return false;
            float reach = 0.6f + speed * Time.fixedDeltaTime * 0.364f; // tan 20°
            LayerMask mask = I.I.GetPropValue<LayerMask>("Collision_Mask");
            Vector3 from = I.I.transform.position + up * 0.3f;
            if (!Physics.Raycast(from, -up, out hit, reach + 0.3f, mask, QueryTriggerInteraction.Ignore)
                && !Physics.SphereCast(from, 0.2f, -up, out hit, reach + 0.1f, mask, QueryTriggerInteraction.Ignore)) return false;
            if (Vector3.Angle(hit.normal, up) > 25f || Vector3.Angle(hit.normal, Vector3.up) > 75f) return false;
            return Mathf.Abs(Vector3.Dot(v / speed, hit.normal)) <= Mathf.Sin(BoostCurve.GlueAngle * Mathf.Deg2Rad);
        }

        private void HugCurvedGround()
        {
            var c = CurveState;
            string state = I.I.GetState();
            if (state != traceState)
            {
                Trace(traceState + " -> " + state + (traceState == "" ? " (boost on)" : ""), traceVel, I.I._Rigidbody.velocity);
                traceState = state;
            }
            traceVel = I.I._Rigidbody.velocity;
            if (state.Contains("Jump")) { c.JumpTime = Time.time; c.LeftByJump = true; }
            if (state.IsInList("Spring", "WideSpring", "JumpPanel", "DashPanel", "RainbowRing", "DashRing", "Cannon", "Tarzan")) c.LaunchTime = Time.time;
            if (!XDebug.Instance.Moveset_BoostCurveStick.Value || I.I is SnowBoard) return;
            var body = I.I._Rigidbody;

            bool drifting = XSonicNew.XInstance != null && XSonicNew.XInstance.Drift.Active;
            bool airborne = false;
            if ((state == "Ground" || drifting) && I.I.IsGrounded())
            {
                c.LeftByJump = false; c.GroundTime = Time.time;
                RaycastHit hit = I.RcH["RaycastHit"];
                if (hit.normal == Vector3.zero) return;
                c.Normal = hit.normal;
                AddSample(c, hit.normal, hit.point);
                if (c.Kappa <= 0f && Time.time - c.JumpTime > 0.3f && Time.time - c.LaunchTime > 0.5f) FollowGentleCrest(c, body, hit); // not inside a curve: a facet edge there is not a crest
            }
            else if (state == "Air" && !c.LeftByJump && Time.time - c.GroundTime < 0.25f && Time.time - c.JumpTime > 0.3f
                     && Time.time - c.LaunchTime > 0.5f && StayDownOverBump(c.Normal))
            {
                Trace("stayed down over a bump", traceVel, body.velocity);
                return; // the game lands him on the next step
            }
            else if (state == "Air" && !c.LeftByJump && c.Kappa > 0f && Time.time - c.JumpTime > 0.3f)
            {
                // lifted off a concave surface without a jump: is it still right there?
                RaycastHit hit;
                LayerMask mask = I.I.GetPropValue<LayerMask>("Collision_Mask");
                if (!Physics.Raycast(transform.position, -c.Normal, out hit, BoostCurve.Reach + 0.5f, mask, QueryTriggerInteraction.Ignore)
                    || Vector3.Angle(hit.normal, c.Normal) > BoostCurve.Crease) { ResetBoostCurve(); return; }
                c.Normal = hit.normal;
                AddSample(c, hit.normal, hit.point);
                airborne = true;
            }
            else { ResetBoostCurve(); return; }

            if (c.Kappa <= 0f) return; // flat or convex
            if (Time.time - c.JumpTime < 0.3f || Time.time - c.LaunchTime < 0.5f) return;
            Vector3 v = body.velocity;
            float speed = v.magnitude;

            Vector3 up = c.Normal;
            Vector3 before = v;
            float off = Vector3.Dot(v, up);
            if (off > 0f) v -= up * (off * Mathf.Clamp01(c.Kappa / BoostCurve.FullHoldKappa)); // the part leaving the surface: more of it taken out, the tighter the curve
            // On the ground the game itself keeps him on the surface each step; a pull there only drives him into it and the
            // contact bounces him off. So the pull acts only once he has lifted off a concave surface.
            if (airborne)
            {
                float pull = Mathf.Min(speed * speed * c.Kappa, BoostCurve.MaxPull);
                v -= up * (pull * Time.fixedDeltaTime);  // into it, harder when faster
            }
            body.velocity = v;
            float change = (v - before).magnitude;
            if (change > 1f) Trace("hold " + change.ToString("0.0") + " m/s (" + (airborne ? "lifted off, pulled back" : "leaving part removed") + ")", before, v);
            c.MaxCorrection = Mathf.Max(c.MaxCorrection, change); c.Total += change; c.Steps++;
        }
    }
}
