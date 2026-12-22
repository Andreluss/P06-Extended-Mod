namespace P06X
{
    using HarmonyLib;
    using UnityEngine;
    using Helpers;
    using UnityEngine.Assertions;
    using System;

    public partial class XPlayerBase : MonoBehaviour
    {
        public class WallJumpState
        {
            // Static configuration
            public static readonly float MaxWaitTime = 0.75f;
            public static readonly float MinDotNormal = -0.5f;
            public static readonly float MaxDotNormal = 0.5f;
            public static readonly float UpOffset = -0.25f;
            public static readonly float NormalOffset = 0.5f;
            public static readonly Vector3 MeshRotation = new Vector3(90f, 0f, 0f);
            public static readonly float JumpStrength = 25f;
            public static readonly float MinHeightAboveGround = 1f;

            // A wall moving faster than this tears the player off
            public static readonly float TearSpeed = 25f;

            // Realistic style
            public static readonly float GripTime = 0.25f;      // held still, then sliding down
            public static readonly float SlideSpeed = 3f;       // reached at the end of the hold
            // Height of each wall jump since the last landing, as a share of a normal jump's; after these, no kick up at all
            public static readonly float[] ChainHeight = { 1.15f, 0.8f, 0.5f, 0.25f };
            public static readonly float SlideTiring = 0.35f;   // the slide gets this much faster per wall jump in the chain
            public static readonly float NoSteerTime = 0.2f;    // after the jump the stick can't turn you back to the wall yet
            // Push away from the wall: weaker than the Classic 25 m/s, so you only reach another wall if you steer to it
            // (about 2.8 m before the stick works again; a wall 5 m away is reached only by holding toward it)
            public static readonly float PushStrength = 16f;

            // Instance state
            public bool IsWallJumping = false;
            public float Time;
            public bool IsWaiting;
            public Vector3 Normal;
            public bool OtherCharacter;
            public Vector3 Slipped; // the wall the player slid off without jumping: it isn't grabbed again until they land

            // The wall held on to, so a moving wall carries the player along
            public Transform Wall;
            public Collider WallCollider;
            public Vector3 LocalPosition, LocalNormal, LastPosition, WallVelocity;
            public float Slide;
            public bool HasWall;
            public Quaternion MeshOffset;

            // Realistic: wall jumps since the last landing, and the wall last jumped off
            public int Chain;
            public Collider LastWall;
            public Vector3 LastNormal, LastPoint;
            public float SteerFreeAt;
        }

        public WallJumpState WallJump = new WallJumpState();

        public static bool RealisticWallJump => XDebug.Instance.Moveset_WallJumpStyle == null || XDebug.Instance.Moveset_WallJumpStyle.Value == 0;

        public void StateWallJumpStart()
        {
            I.I.SetState("Path"); // so you can't jump dash
            WallJump.IsWallJumping = true;

            WallJump.Time = Time.time;
            WallJump.IsWaiting = true;
            WallJump.Slipped = Vector3.zero;
            WallJump.Normal = I.RcH["FrontalHit"].normal;
            I.I.transform.up = Vector3.up;
            I.I.transform.forward = I.RcH["FrontalHit"].normal;

            if (I.I.GetPrefab("sonic_new") || I.I.GetPrefab("shadow") || I.I.GetPrefab("sonic_fast") || I.I.GetPrefab("princess"))
            {
                I.I.PlayAnimation("Chain Jump Wall Wait", "On Chain Jump Wall Wait");
                I.Qua["GeneralMeshRotation"] = Quaternion.LookRotation(I.I.transform.forward, I.I.transform.up) * Quaternion.Euler(WallJumpState.MeshRotation);
            }
            else if (I.I.GetPrefab("rouge"))
            {
                I.I.PlayAnimation("Crouch", "On Crouch");
                I.Qua["GeneralMeshRotation"] = Quaternion.LookRotation(I.I.transform.forward, I.I.transform.up) * Quaternion.Euler(-90f, 180f, 0f);
            }
            else if (I.I.GetPrefab("omega"))
            {
                I.I.PlayAnimation("Edge Danger", "On Edge Danger");
                I.Qua["GeneralMeshRotation"] = Quaternion.LookRotation(I.I.transform.forward, I.I.transform.up) * Quaternion.Euler(180f, 180f, 180f);
            }
            else
            {
                I.I.PlayAnimation("Up Reel", "On Up Reel");
                I.Qua["GeneralMeshRotation"] = Quaternion.LookRotation(I.I.transform.forward, I.I.transform.up) * Quaternion.Euler(0f, 180f, 0f);
                WallJump.OtherCharacter = true;
            }

            I.I.transform.position = I.RcH["FrontalHit"].point + I.I.transform.up * WallJumpState.UpOffset + I.RcH["FrontalHit"].normal * ((!WallJump.OtherCharacter) ? WallJumpState.NormalOffset : 0f);
            XSingleton<XDebug>.Instance.DrawVectorFast(base.transform.position, base.transform.position + base.transform.up, Color.blue, 3);

            WallJump.MeshOffset = Quaternion.Inverse(Quaternion.LookRotation(I.I.transform.forward, I.I.transform.up)) * I.Qua["GeneralMeshRotation"];

            // Hold on to the wall itself, wherever it goes
            WallJump.WallCollider = I.RcH["FrontalHit"].collider;
            WallJump.Wall = WallJump.WallCollider != null ? WallJump.WallCollider.transform : null;
            WallJump.HasWall = WallJump.Wall != null;
            WallJump.WallVelocity = Vector3.zero;
            WallJump.Slide = 0f;
            if (WallJump.Wall != null)
            {
                WallJump.LocalPosition = WallJump.Wall.InverseTransformPoint(I.I.transform.position);
                WallJump.LocalNormal = WallJump.Wall.InverseTransformDirection(WallJump.Normal);
                WallJump.LastPosition = I.I.transform.position;
            }

            I.I._Rigidbody.velocity = Vector3.zero;
            I.Boo["LockControls"] = true;
        }

        public void StateWallJump()
        {
            I.Boo["LockControls"] = true;
            if (!FollowWall()) return;
            if (Time.time - WallJump.Time > WallJumpState.MaxWaitTime)
            {
                if (WallJump.OtherCharacter)
                {
                    I.I.transform.position += WallJump.Normal * WallJumpState.NormalOffset;
                }
                WallJump.Slipped = WallJump.Normal;
                LetGoOfWall();
                return;
            }
        }

        /// <summary>
        /// Moves the player with the wall (and, with the Realistic style, slowly down it after a short grip).
        /// False when the wall left, tore the player off or is gone: then the player falls with its speed.
        /// </summary>
        private bool FollowWall()
        {
            if (!WallJump.HasWall) return true; // nothing to follow
            // The wall is gone or switched off, or the player was put somewhere else (a respawn, a teleport): let go
            if (WallJump.Wall == null || WallJump.WallCollider == null || !WallJump.WallCollider.enabled ||
                (I.I.transform.position - WallJump.LastPosition).sqrMagnitude > 1.5f * 1.5f)
            {
                WallJump.HasWall = false;
                WallJump.WallVelocity = Vector3.zero;
                WallJump.Slipped = WallJump.Normal;
                LetGoOfWall();
                return false;
            }

            float dt = Time.fixedDeltaTime;
            Vector3 held = WallJump.Wall.TransformPoint(WallJump.LocalPosition);
            WallJump.WallVelocity = (held - WallJump.LastPosition) / dt;
            WallJump.Normal = WallJump.Wall.TransformDirection(WallJump.LocalNormal).normalized;

            if (RealisticWallJump && Time.time - WallJump.Time > WallJumpState.GripTime)
            {
                float part = Mathf.Clamp01((Time.time - WallJump.Time - WallJumpState.GripTime) / Mathf.Max(0.01f, WallJumpState.MaxWaitTime - WallJumpState.GripTime));
                float tired = 1f + WallJumpState.SlideTiring * WallJump.Chain;
                float drop = WallJumpState.SlideSpeed * tired * part * dt;
                // The slide moves the player by hand, so it must not go through a floor under the feet (a breakable
                // glass floor, a deck): on reaching one the cling ends there and the player lands on it as usual.
                // A sphere of the player's width is swept down, not a single ray, so a floor edge under any part of him counts.
                RaycastHit floor = default(RaycastHit); bool onFloor = false;
                LayerMask ground = I.I.GetPropValue<LayerMask>("Collision_Mask");
                const float r = 0.35f;
                foreach (var h in Physics.SphereCastAll(held + Vector3.up * (0.3f + r), r, Vector3.down, 0.3f + 0.25f + drop + 0.05f, ground, QueryTriggerInteraction.Ignore))
                {
                    if (h.collider == WallJump.WallCollider || h.normal.y <= 0.5f || h.distance <= 0f && h.point == Vector3.zero) continue; // the wall itself, a side, or a start inside something
                    if (!onFloor || h.distance < floor.distance) { floor = h; onFloor = true; }
                }
                if (onFloor)
                {
                    held.y = Mathf.Max(held.y - drop, floor.point.y + 0.25f);
                    I.I.transform.position = held;
                    I.I._Rigidbody.position = held;
                    WallJump.LastPosition = held;
                    WallJump.Slipped = WallJump.Normal;
                    LetGoOfWall();
                    return false;
                }
                held += Vector3.down * drop;
                WallJump.LocalPosition = WallJump.Wall.InverseTransformPoint(held);
            }
            WallJump.LastPosition = held;

            if (WallJump.WallVelocity.magnitude > WallJumpState.TearSpeed)
            {
                WallJump.Slipped = WallJump.Normal;
                LetGoOfWall();
                return false;
            }

            // The wall must still be there, right behind the player
            float reach = (WallJump.OtherCharacter ? 0f : WallJumpState.NormalOffset) + 0.6f;
            RaycastHit hit;
            if (!WallJump.WallCollider.Raycast(new Ray(held + WallJump.Normal * 0.1f, -WallJump.Normal), out hit, reach + 0.1f))
            {
                WallJump.Slipped = WallJump.Normal;
                LetGoOfWall();
                return false;
            }

            I.I.transform.position = held;
            I.I._Rigidbody.position = held;
            I.I._Rigidbody.velocity = Vector3.zero;
            Vector3 face = Vector3.ProjectOnPlane(WallJump.Normal, Vector3.up);
            if (face.sqrMagnitude > 0.01f)
            {
                I.I.transform.rotation = Quaternion.LookRotation(face.normalized, Vector3.up);
                I.Qua["GeneralMeshRotation"] = I.I.transform.rotation * WallJump.MeshOffset;
            }
            return true;
        }

        /// <summary>Falls off the wall, going on with the speed the wall had.</summary>
        private void LetGoOfWall()
        {
            Vector3 carry = WallJump.WallVelocity;
            Vector3 flat = new Vector3(carry.x, 0f, carry.z);
            if (flat.sqrMagnitude > 0.01f) I.I.transform.forward = flat.normalized;
            I.Flt["CurSpeed"] = flat.magnitude;
            I.I._Rigidbody.velocity = carry;
            I.I.StateMachine.ChangeState(I.I.GetState("StateAir"));
        }

        /// <summary>A on the wall: off and away from it, with the wall's own speed on top.</summary>
        public void JumpOffWall()
        {
            Vector3 carry = WallJump.WallVelocity;
            Vector3 normal = WallJump.Normal;
            bool realistic = RealisticWallJump;
            float height = 1f;
            if (realistic)
            {
                height = WallJump.Chain < WallJumpState.ChainHeight.Length ? WallJumpState.ChainHeight[WallJump.Chain] : 0f;
                WallJump.Chain++;
                WallJump.LastWall = WallJump.WallCollider;
                WallJump.LastNormal = normal;
                WallJump.LastPoint = I.I.transform.position;
            }

            Vector3 away = Vector3.ProjectOnPlane(normal, Vector3.up).normalized * (realistic ? WallJumpState.PushStrength : WallJumpState.JumpStrength) +new Vector3(carry.x, 0f, carry.z);
            I.Flt["CurSpeed"] = away.magnitude;
            I.I.transform.forward = away.sqrMagnitude > 0.01f ? away.normalized : normal;
            // og note: weird hack to keep vector for jumping in direction opposite to the wall
            if (I.I._Rigidbody.velocity.y < 3f)
            {
                I.I._Rigidbody.velocity += Vector3.up * (3f - I.I._Rigidbody.velocity.y);
            }
            I.I.StateMachine.ChangeState(I.I.GetState("StateJump"));

            Vector3 air = I.Vec["AirMotionVelocity"];
            if (realistic)
            { // one normal jump's push at most (no extra height for holding A), less in a chain
                air.y = JumpSpeed() * Mathf.Sqrt(height);
                // holding A adds no height: the time for that is already over (not every character has it)
                try { I.I.Set("JumpTime", Time.time - 5f); } catch (Exception) { }
                WallJump.SteerFreeAt = Time.time + WallJumpState.NoSteerTime;
                I.Boo["LockControls"] = true;
            }
            air.y += carry.y;
            I.Vec["AirMotionVelocity"] = air;
            I.I._Rigidbody.velocity = new Vector3(away.x, air.y, away.z);
            LastWallJumpTime = Time.time;
        }

        /// <summary>The A that jumped off the wall is not also a double jump.</summary>
        public static float LastWallJumpTime = -1f;

        private static float JumpSpeed()
        {
            Type lua = AccessTools.TypeByName("STHLua.Sonic_New_Lua");
            object value = lua == null ? null : AccessTools.Field(lua, "c_jump_speed")?.GetValue(null);
            return value is float f ? f : 9f;
        }

        /// <summary>Realistic: the stick steers again a moment after the jump; landing or a spring starts a new chain.</summary>
        public void UpdateWallJumpChain()
        {
            if (WallJump.SteerFreeAt > 0f && Time.time >= WallJump.SteerFreeAt)
            {
                WallJump.SteerFreeAt = 0f;
                if (!WallJump.IsWallJumping) I.Boo["LockControls"] = false;
            }
            if (WallJump.Chain > 0 && !WallJump.IsWallJumping &&
                (I.I.IsGrounded() || I.I.GetState().IsInList("Spring", "WideSpring", "JumpPanel", "RainbowRing", "Grinding", "LightDash", "AfterHoming")))
            {
                WallJump.Chain = 0;
                WallJump.LastWall = null;
            }
        }

        // The floor last stood on, and when: running off its edge doesn't grab its own side
        private static Collider lastGround;
        private static float lastGroundTime = -1f;
        public const float TallWallHeight = 1.5f;
        public const float JustLeftTime = 0.6f;
        // Dropping off an edge slowly, the face just below it can still be grabbed for a moment, to save yourself
        public const float GraceTime = 0.3f;
        public const float GraceSpeed = 12f;

        public static void NoteGround()
        {
            if (!I.I.IsGrounded()) return;
            RaycastHit below = I.RcH["RaycastHit"];
            if (below.collider) { lastGround = below.collider; lastGroundTime = UnityEngine.Time.time; }
        }

        /// <summary>
        /// Any wall can be clung to again, the same one too; the chain only makes each jump weaker. With the Realistic
        /// style and "Only on Tall Walls", the wall must go on at least 1.5 m above the grab (so not a walkway's side
        /// or a ledge just over the head), and it can't be the floor just run off.
        /// </summary>
        public static bool WallAllowed(RaycastHit hit)
        {
            if (!RealisticWallJump || XDebug.Instance.Moveset_WallJumpTallWalls == null || !XDebug.Instance.Moveset_WallJumpTallWalls.Value) return true;
            if (hit.collider == null) return true;
            Transform t = I.I.transform;
            if (hit.collider == lastGround && UnityEngine.Time.time - lastGroundTime < JustLeftTime)
            {
                // Run off at speed: never its lip. Dropped off slowly: its face can be grabbed for a moment.
                float flat = new Vector2(I.I._Rigidbody.velocity.x, I.I._Rigidbody.velocity.z).magnitude;
                return flat < GraceSpeed && UnityEngine.Time.time - lastGroundTime < GraceTime;
            }
            // Straight at the wall, from higher up: the wall has to be there too
            Vector3 into = -hit.normal; into.y = 0f;
            if (into.sqrMagnitude < 0.01f) return false;
            into.Normalize();
            LayerMask mask = I.I.GetPropValue<LayerMask>("FrontalCol_Mask");
            // Just behind the face: a top surface below that point means a ledge, not a wall
            Vector3 behind = hit.point + Vector3.up * TallWallHeight - into * 0.3f;
            if (Physics.Raycast(behind, Vector3.down, TallWallHeight + 0.15f, mask)) return false;
            // In front of the face, 1.5 m up: the wall has to be hit there too
            Vector3 front = hit.point + Vector3.up * TallWallHeight + into * -0.5f;
            return Physics.Raycast(front, into, 1.2f, mask);
        }

        public void StateWallJumpEnd()
        {
            WallJump.IsWaiting = false;
            I.Boo["LockControls"] = false;
            WallJump.IsWallJumping = false;
            WallJump.OtherCharacter = false;
        }
    }
}
