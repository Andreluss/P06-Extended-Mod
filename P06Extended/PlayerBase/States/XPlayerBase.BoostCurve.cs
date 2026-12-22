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
            public const float MaxPull = 40f, FullHoldKappa = 1f / 30f, Window = 3f, Crease = 25f, Reach = 2f, GlueAngle = 12f, GlueDepth = 1.5f;
            public int Glued; // for tests
            public Vector3 Normal;
            public Vector3[] Ns = new Vector3[16], Ps = new Vector3[16]; public int Count; // the last ground samples, newest last
            public float Kappa, JumpTime = -9f, LaunchTime = -9f;
            public bool LeftByJump;
            public float MaxCorrection, Total; public int Steps; // for tests: the biggest velocity change made, and how many steps acted
        }
        public BoostCurve CurveState = new BoostCurve();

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
            c.MaxCorrection = Mathf.Max(c.MaxCorrection, change); c.Total += change; c.Steps++;
        }

        private void HugCurvedGround()
        {
            var c = CurveState;
            string state = I.I.GetState();
            if (state.Contains("Jump")) { c.JumpTime = Time.time; c.LeftByJump = true; }
            if (state.IsInList("Spring", "WideSpring", "JumpPanel", "DashPanel", "RainbowRing", "DashRing", "Cannon", "Tarzan")) c.LaunchTime = Time.time;
            if (!XDebug.Instance.Moveset_BoostCurveStick.Value || I.I is SnowBoard) return;
            var body = I.I._Rigidbody;

            bool drifting = XSonicNew.XInstance != null && XSonicNew.XInstance.Drift.Active;
            bool airborne = false;
            if ((state == "Ground" || drifting) && I.I.IsGrounded())
            {
                c.LeftByJump = false;
                RaycastHit hit = I.RcH["RaycastHit"];
                if (hit.normal == Vector3.zero) return;
                c.Normal = hit.normal;
                AddSample(c, hit.normal, hit.point);
                if (c.Kappa <= 0f && Time.time - c.JumpTime > 0.3f && Time.time - c.LaunchTime > 0.5f) FollowGentleCrest(c, body, hit); // not inside a curve: a facet edge there is not a crest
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
            c.MaxCorrection = Mathf.Max(c.MaxCorrection, change); c.Total += change; c.Steps++;
        }
    }
}
