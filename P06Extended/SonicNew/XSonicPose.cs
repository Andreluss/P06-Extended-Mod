namespace P06X
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.IO;
    using UnityEngine;

    /// <summary>
    /// Adjusts Sonic's bones on top of the drift animation: the feet stand on the ground, the inside hand
    /// drags on it, the head looks into the corner and the body moves with the charge. Extra rotations can be tuned by hand in drift_pose.txt, which
    /// is read again whenever it changes.
    /// </summary>
    public partial class XSonicPose
    {
        private const float BlendTime = 0.16f;
        private const float FingerHeight = 0.052f;
        private const float HandReach = 0.12f;
        private const float ArmStretch = 0.985f;
        private const float MaxReachLean = 32f;
        private const float LeanSpeed = 10f;
        private const float LookAhead = 25f;
        private const float MaxLookTurn = 60f;
        private const float FileCheckTime = 0.5f;

        // The shoes, measured from the ankle in meters. The X axis of the foot bones points up.
        private const float SoleDepth = 0.142f;
        private const float HeelLength = 0.08f;
        private const float ToeLength = 0.16f;
        private const float HalfShoeWidth = 0.06f;
        private const float FootEdge = 9f;
        private static readonly Quaternion FlatToe = Quaternion.Euler(0f, 270f, 0f);

        // Movement while charging
        private const float FullCharge = 2.4f;
        private const float ChargeCrouch = 0.045f;
        private const float FreeArmRaise = 14f;
        private const float LaunchTime = 0.45f;
        private static readonly string[] Quills =
        {
            "TopHair", "MiddleHair", "HighRightHair", "HighLeftHair", "LowRightHair", "LowLeftHair"
        };

        private const string Template =
            "# Drift pose: extra rotation for each bone, in degrees.\n" +
            "# Save the file while drifting in the game to see the change right away.\n" +
            "# Values are for a drift to the right. For the left, the sides are swapped.\n" +
            "# Each line is: bone x y z. Remove the # in front of a line to use it.\n" +
            "# The lines without # are the built-in pose. Delete this file to go back to it.\n" +
            "#\n" +
            "Spine 0 22 0\n# Spine1 0 0 0\n# Neck 0 0 0\nHead 0 12 0\n" +
            "# RightArm 0 0 0\n# RightForeArm 0 0 0\n# RightHand 0 0 0\n" +
            "# LeftArm 0 0 0\n# LeftForeArm 0 0 0\n# LeftHand 0 0 0\n" +
            "# RightUpLeg 0 0 0\n# RightLeg 0 0 0\n# RightFoot 0 0 0\n" +
            "# LeftUpLeg 0 0 0\n# LeftLeg 0 0 0\n# LeftFoot 0 0 0\n";

        public static string FilePath => XCommon.ModFilesPath + "drift_pose.txt";

        /// <summary>
        /// Where the shoes touch the ground in a drift.
        /// </summary>
        public Vector3 LeftSole { get; private set; }
        public Vector3 RightSole { get; private set; }

        private readonly Dictionary<string, Transform> _bones = new Dictionary<string, Transform>();
        private readonly Dictionary<Transform, Quaternion> _animated = new Dictionary<Transform, Quaternion>();
        private readonly Dictionary<string, Vector3> _offsets = new Dictionary<string, Vector3>();
        private DateTime? _fileTime;
        private float _nextFileCheck;
        private float _weight;
        private float _side;
        private float _lean;
        private float _charge;
        private int _level;
        private float _pulse;
        private float _pulseSpeed;
        private float _launchStart = float.NegativeInfinity;
        private float _launchPower;
        private Transform _hips;
        private Vector3? _hipsPosition;

        public XSonicPose(Animator animator)
        {
            Transform hips = animator.transform.Find("Root/Reference/Hips");
            if (hips == null)
            {
                Debug.LogWarning("[XSonicPose] Sonic's skeleton not found, the drift and the boost keep the plain animations.");
                return;
            }
            _hips = hips;
            foreach (Transform bone in hips.GetComponentsInChildren<Transform>(true))
            {
                if (!_bones.ContainsKey(bone.name)) _bones.Add(bone.name, bone);
            }
        }

        public static void CreateFile()
        {
            if (!File.Exists(FilePath)) File.WriteAllText(FilePath, Template.Replace("\n", Environment.NewLine));
        }

        /// <summary>
        /// Puts back what the animation had set, so nothing adds up on bones an animation leaves alone.
        /// </summary>
        public void Restore()
        {
            foreach (KeyValuePair<Transform, Quaternion> bone in _animated)
            {
                if (bone.Key != null) bone.Key.localRotation = bone.Value;
            }
            _animated.Clear();
            if (_hipsPosition.HasValue && _hips != null) _hips.localPosition = _hipsPosition.Value;
            _hipsPosition = null;
        }

        public void SetCharge(float charge, int level)
        {
            _charge = Mathf.Clamp01(charge / FullCharge);
            if (level > _level) _pulseSpeed += 14f;
            _level = level;
        }

        /// <summary>
        /// Throws the body forward for a moment, or back if the power is negative.
        /// </summary>
        public void Launch(float power)
        {
            _launchStart = Time.time;
            _launchPower = power;
        }

        /// <summary>
        /// Has to run after the animator. Returns true while the inside hand is on the ground.
        /// </summary>
        public bool Apply(bool isDrifting, int side, Vector3 travel, RaycastHit ground, out Vector3 contact)
        {
            contact = Vector3.zero;
            _weight = Mathf.MoveTowards(_weight, isDrifting ? 1f : 0f, Time.deltaTime / BlendTime);
            if (_bones.Count == 0) return false;
            LeanIntoLaunch();
            if (_weight <= 0f)
            {
                _side = _lean = 0f;
                return false;
            }

            // Passing through zero on a swing lifts one hand before the other goes down
            _side = _side == 0f ? side : isDrifting ? Mathf.MoveTowards(_side, side, Time.deltaTime * 2f / BlendTime) : _side;
            float weight = Mathf.SmoothStep(0f, 1f, _weight) * Mathf.Abs(_side);
            bool isRight = _side >= 0f;

            ReadFile();
            foreach (KeyValuePair<string, Vector3> offset in _offsets) ApplyOffset(offset.Key, offset.Value, isRight, weight);

            string arm = isRight ? "Right" : "Left";
            int inside = isRight ? 1 : -1;
            MoveWithCharge(isRight ? "Left" : "Right", inside, travel, ground.normal, weight);
            float footWeight = Mathf.SmoothStep(0f, 1f, _weight);
            PlantFoot("Left", inside, travel, ground, footWeight);
            PlantFoot("Right", inside, travel, ground, footWeight);
            LeanToReach(arm, inside, travel, ground, weight);
            LookIntoCorner(inside, travel, ground.normal, weight);
            return DragHand(arm, inside, travel, ground, weight, out contact) && weight > 0.9f;
        }

        private Transform Bone(string name)
        {
            Transform bone;
            if (!_bones.TryGetValue(name, out bone) || bone == null) return null;
            if (!_animated.ContainsKey(bone)) _animated.Add(bone, bone.localRotation);
            return bone;
        }

        private void ApplyOffset(string name, Vector3 angles, bool isRight, float weight)
        {
            if (!isRight)
            {
                // The bones of the left and right side mirror each other around their Y axis
                if (name.StartsWith("Left")) name = "Right" + name.Substring(4);
                else if (name.StartsWith("Right")) name = "Left" + name.Substring(5);
                angles = new Vector3(-angles.x, angles.y, -angles.z);
            }
            Transform bone = Bone(name);
            if (bone == null) return;
            bone.localRotation *= Quaternion.Slerp(Quaternion.identity, Quaternion.Euler(angles), weight);
            CopyToTwin(name);
        }

        private void Turn(string name, Vector3 angles)
        {
            Transform bone = Bone(name);
            if (bone != null) bone.localRotation *= Quaternion.Euler(angles);
        }

        // Smooth noise from -1 to 1, different for every seed
        private static float Noise(float speed, float seed)
        {
            return Mathf.PerlinNoise(Time.time * speed, seed) * 2f - 1f;
        }

        private void MoveWithCharge(string freeArm, int side, Vector3 travel, Vector3 up, float weight)
        {
            // Every new level kicks a loose spring
            _pulseSpeed += (-_pulse * 260f - _pulseSpeed * 14f) * Mathf.Min(Time.deltaTime, 0.03f);
            _pulse += _pulseSpeed * Mathf.Min(Time.deltaTime, 0.03f);

            float shake = (0.4f + _level * 0.55f) * weight;
            float bounce = Mathf.Sin(Time.time * 11f);

            float height = -ChargeCrouch * _charge + 0.006f * bounce + 0.06f * _pulse;
            if (!_hipsPosition.HasValue) _hipsPosition = _hips.localPosition;
            _hips.position += up * height * weight;

            Turn("Spine1", new Vector3(Noise(13f, 1f) * shake, (-7f * _charge + 2f * bounce + 16f * _pulse) * weight, Noise(13f, 2f) * shake));
            Turn("Head", new Vector3(Noise(11f, 3f) * shake, (5f * _charge - 1.5f * bounce) * weight, Noise(11f, 4f) * shake));

            FlutterQuills(3f, 6f, 14f * _pulse, weight);

            Transform arm = Bone(freeArm + "Arm");
            if (arm != null)
            {
                float raise = FreeArmRaise + 7f * Noise(1.6f, 5f) + 2f * shake * Noise(12f, 6f) + 30f * _pulse;
                arm.rotation = Quaternion.AngleAxis(-side * raise * weight, travel) * arm.rotation;
            }
        }

        private void FlutterQuills(float sideways, float upwards, float lift, float weight)
        {
            foreach (string quill in Quills)
            {
                float seed = 10f + quill.Length + quill[0];
                Turn(quill, new Vector3(Noise(6f, seed) * sideways, Noise(9f, seed + 7f) * upwards + lift, 0f) * weight);
            }
        }

        private void LeanIntoLaunch()
        {
            float time = (Time.time - _launchStart) / LaunchTime;
            if (time >= 1f) return;

            // Quickly forward, then slowly back up
            float lean = (time < 0.25f ? Mathf.SmoothStep(0f, 1f, time / 0.25f) : Mathf.SmoothStep(1f, 0f, (time - 0.25f) / 0.75f)) * _launchPower;
            Turn("Spine", new Vector3(0f, -13f * lean, 0f));
            Turn("Spine1", new Vector3(0f, -11f * lean, 0f));
            Turn("Head", new Vector3(0f, 20f * lean, 0f));
        }

        /// <summary>
        /// The animation is made for a thin rail, so on the ground the shoes would go through the floor.
        /// </summary>
        private void PlantFoot(string leg, int side, Vector3 travel, RaycastHit ground, float weight)
        {
            Transform upper = Bone(leg + "UpLeg"), lower = Bone(leg + "Leg"), foot = Bone(leg + "Foot"), toe = Bone(leg + "ToeBase");
            if (upper == null || lower == null || foot == null || toe == null) return;

            Vector3 up = ground.normal;
            Quaternion flat = Quaternion.FromToRotation(foot.right, up) * foot.rotation;
            Vector3 toToe = foot.InverseTransformDirection(toe.position - foot.position);
            float toeDistance = new Vector2(toToe.y, toToe.z).magnitude;
            Vector3 front = new Vector3(0f, toToe.y, toToe.z).normalized, across = Vector3.Cross(Vector3.right, front);

            // Tip the shoe only over its side, so a foot that points across the drift keeps its toes down
            Vector3 footFront = flat * front;
            flat = Quaternion.AngleAxis(-side * FootEdge * Vector3.Dot(footFront, travel), footFront) * flat;

            // Height of the ankle that puts the lowest corner of the sole on the ground
            float lowest = 0f;
            foreach (float length in new[] { -HeelLength, toeDistance + ToeLength })
            {
                foreach (float width in new[] { -HalfShoeWidth, HalfShoeWidth })
                {
                    Vector3 corner = flat * (front * length + across * width - Vector3.right * SoleDepth);
                    lowest = Mathf.Min(lowest, Vector3.Dot(corner, up));
                }
            }
            Vector3 target = foot.position - up * (Vector3.Dot(foot.position - ground.point, up) + lowest);

            Quaternion upperBefore = upper.localRotation, lowerBefore = lower.localRotation, footBefore = foot.rotation;
            SolveLimb(upper, lower, foot, target);
            upper.localRotation = Quaternion.Slerp(upperBefore, upper.localRotation, weight);
            lower.localRotation = Quaternion.Slerp(lowerBefore, lower.localRotation, weight);
            CopyToTwin(leg + "Leg");
            foot.rotation = Quaternion.Slerp(footBefore, flat, weight);
            toe.localRotation = Quaternion.Slerp(toe.localRotation, FlatToe, weight);

            Vector3 sole = foot.position - up * Vector3.Dot(foot.position - ground.point, up);
            if (leg == "Left") LeftSole = sole;
            else RightSole = sole;
        }

        private void LookIntoCorner(int side, Vector3 travel, Vector3 up, float weight)
        {
            // The eye bones sit too close together to tell the direction of the face
            Transform neck = Bone("Neck"), head = Bone("Head"), right = Bone("Right_Ear"), left = Bone("Left_Ear");
            if (neck == null || head == null || right == null || left == null) return;

            Vector3 face = Vector3.Cross((right.position - left.position).normalized, up);
            Vector3 goal = Quaternion.AngleAxis(side * LookAhead, up) * Vector3.ProjectOnPlane(travel, up);
            float turn = Mathf.Clamp(Vector3.SignedAngle(face, goal, up), -MaxLookTurn, MaxLookTurn) * weight;

            neck.rotation = Quaternion.AngleAxis(turn * 0.4f, up) * neck.rotation;
            head.rotation = Quaternion.AngleAxis(turn * 0.6f, up) * head.rotation;
        }

        private Transform LowestFinger(string arm, Transform hand, Vector3 up)
        {
            Transform lowest = hand;
            foreach (string finger in new[] { "Index2", "Middle2", "Ring2", "Pinky2" })
            {
                Transform bone = Bone(arm + "Hand" + finger);
                if (bone != null && Vector3.Dot(bone.position - lowest.position, up) < 0f) lowest = bone;
            }
            return lowest;
        }

        /// <summary>
        /// Tips the upper body to the inside just far enough for the arm to reach the ground.
        /// </summary>
        private void LeanToReach(string arm, int side, Vector3 travel, RaycastHit ground, float weight)
        {
            Transform spine = Bone("Spine"), upper = Bone(arm + "Arm"), lower = Bone(arm + "ForeArm"), hand = Bone(arm + "Hand");
            if (spine == null || upper == null || lower == null || hand == null) return;

            Vector3 up = ground.normal;
            Vector3 inside = Vector3.Cross(up, travel).normalized * side;
            float length = Vector3.Distance(upper.position, lower.position) + Vector3.Distance(lower.position, hand.position);
            Quaternion before = spine.localRotation;
            float lean = 0f;
            for (int i = 0; i < 4; i++)
            {
                float fingers = Vector3.Dot(hand.position - LowestFinger(arm, hand, up).position, up);
                float shoulder = Vector3.Dot(upper.position - ground.point, up);
                float missing = shoulder - fingers - FingerHeight - length * 0.94f;
                if (missing <= 0f) break;

                float lever = Mathf.Max(0.06f, Vector3.Dot(upper.position - spine.position, inside));
                float step = Mathf.Min(missing / lever * Mathf.Rad2Deg, MaxReachLean - lean);
                lean += step;
                spine.rotation = Quaternion.AngleAxis(-side * step, travel) * spine.rotation;
            }

            // The lean that is needed can change a lot from frame to frame, so follow it smoothly
            _lean = Mathf.Lerp(_lean, lean, Time.deltaTime * LeanSpeed);
            spine.localRotation = before;
            spine.rotation = Quaternion.AngleAxis(-side * _lean * weight, travel) * spine.rotation;
        }

        private bool DragHand(string arm, int side, Vector3 travel, RaycastHit ground, float weight, out Vector3 contact)
        {
            contact = Vector3.zero;
            Transform upper = Bone(arm + "Arm"), lower = Bone(arm + "ForeArm"), hand = Bone(arm + "Hand");
            if (upper == null || lower == null || hand == null) return false;

            Vector3 up = ground.normal;
            Transform lowest = LowestFinger(arm, hand, up);
            Vector3 inside = Vector3.Cross(up, travel).normalized * side;
            float height = Vector3.Dot(lowest.position - ground.point, up) - FingerHeight;
            Vector3 target = hand.position - up * height + inside * HandReach;

            // Touching the ground matters more than reaching far, so pull the target in when it's too far
            float length = (Vector3.Distance(upper.position, lower.position) + Vector3.Distance(lower.position, hand.position)) * ArmStretch;
            Vector3 across = Vector3.ProjectOnPlane(target - upper.position, up);
            float drop = Vector3.Dot(upper.position - target, up);
            float maxAcross = Mathf.Sqrt(Mathf.Max(0f, length * length - drop * drop));
            if (across.magnitude > maxAcross) target += across.normalized * (maxAcross - across.magnitude);

            Quaternion upperBefore = upper.localRotation, lowerBefore = lower.localRotation, handBefore = hand.rotation;
            SolveLimb(upper, lower, hand, target);
            upper.localRotation = Quaternion.Slerp(upperBefore, upper.localRotation, weight);
            lower.localRotation = Quaternion.Slerp(lowerBefore, lower.localRotation, weight);
            hand.rotation = handBefore;
            CopyToTwin(arm + "ForeArm");

            contact = lowest.position;
            return Vector3.Dot(contact - ground.point, up) < FingerHeight * 3f;
        }

        private static void SolveLimb(Transform upper, Transform lower, Transform hand, Vector3 target)
        {
            Vector3 toElbow = upper.position - lower.position, toHand = hand.position - lower.position;
            float a = toElbow.magnitude, b = toHand.magnitude;
            float reach = Mathf.Clamp(Vector3.Distance(upper.position, target), Mathf.Abs(a - b) * 1.05f, (a + b) * ArmStretch);

            Vector3 axis = Vector3.Cross(toElbow, toHand);
            if (axis.sqrMagnitude < 1e-8f) return;
            float bend = Mathf.Acos(Mathf.Clamp((a * a + b * b - reach * reach) / (2f * a * b), -1f, 1f)) * Mathf.Rad2Deg;
            lower.rotation = Quaternion.AngleAxis(bend - Vector3.Angle(toElbow, toHand), axis) * lower.rotation;
            upper.rotation = Quaternion.FromToRotation(hand.position - upper.position, target - upper.position) * upper.rotation;
        }

        // The elbows and knees have a second bone that always turns together with the limb
        private void CopyToTwin(string name)
        {
            string twin = name.EndsWith("ForeArm") ? name.Replace("ForeArm", "Elbow")
                        : name == "LeftLeg" || name == "RightLeg" ? name.Replace("Leg", "Knee") : null;
            if (twin == null) return;
            Transform bone = Bone(twin);
            if (bone != null) bone.localRotation = _bones[name].localRotation;
        }

        private void ReadFile()
        {
            if (Time.unscaledTime < _nextFileCheck) return;
            _nextFileCheck = Time.unscaledTime + FileCheckTime;
            try
            {
                DateTime time = File.Exists(FilePath) ? File.GetLastWriteTimeUtc(FilePath) : default(DateTime);
                if (time == _fileTime) return;

                string[] lines = time == default(DateTime) ? Template.Split('\n') : File.ReadAllLines(FilePath);
                _fileTime = time;
                _offsets.Clear();
                foreach (string line in lines)
                {
                    string[] parts = line.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
                    if (parts.Length == 0 || parts[0].StartsWith("#")) continue;

                    Vector3 angles = Vector3.zero;
                    bool isValid = parts.Length == 4 && _bones.ContainsKey(parts[0]);
                    for (int i = 0; isValid && i < 3; i++)
                    {
                        float angle;
                        isValid = float.TryParse(parts[i + 1], NumberStyles.Float, CultureInfo.InvariantCulture, out angle);
                        angles[i] = angle;
                    }
                    if (isValid) _offsets[parts[0]] = angles;
                    else XDebug.Instance.Log("drift_pose.txt: can't use \"" + line.Trim() + "\"", 4f, 14f);
                }
            }
            catch (IOException)
            {
                // The editor is still saving, so try again at the next check
            }
        }
    }
}
