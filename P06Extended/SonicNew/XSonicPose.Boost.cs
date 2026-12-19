namespace P06X
{
    using UnityEngine;

    /// <summary>
    /// The boost: arms swept back and the face to the front, and a dive in the air.
    /// </summary>
    public partial class XSonicPose
    {
        private const float BoostBlendTime = 0.18f;
        private const float DiveBlendTime = 0.22f;
        private const float DiveDrop = 0.2f;
        private const float HeadBoneTilt = -14f;
        private const float FaceDown = 4f;
        private const float MaxFaceLift = 65f;

        private float _boost;
        private float _dive;
        private float _faceLift;
        private Vector3 _boostTravel;

        /// <summary>
        /// Has to run after the animator. Forward and up are those of the model, travel is where he is headed.
        /// </summary>
        public void ApplyBoost(bool isBoosting, bool isInAir, Vector3 travel, Vector3 forward, Vector3 up)
        {
            _boostTravel = travel;
            _boost = Mathf.MoveTowards(_boost, isBoosting ? 1f : 0f, Time.deltaTime / BoostBlendTime);
            _dive = Mathf.MoveTowards(_dive, isInAir ? 1f : 0f, Time.deltaTime / DiveBlendTime);
            if (_boost <= 0f || _bones.Count == 0) return;

            float weight = Mathf.SmoothStep(0f, 1f, _boost);
            float dive = Mathf.SmoothStep(0f, 1f, _dive) * weight;

            Turn("Spine1", new Vector3(Noise(12f, 21f), 4f + 1.5f * Noise(12f, 22f), 0f) * weight);
            FlutterQuills(4f, 8f, 0f, weight);

            Vector3 right = Vector3.Cross(up, forward).normalized;
            SweepArm("Left", -right, forward, up, weight);
            SweepArm("Right", right, forward, up, weight);
            FaceForward(right, weight);

            if (dive <= 0f) return;

            // Tipping him over lifts the body, so bring it back to the middle
            if (!_hipsPosition.HasValue) _hipsPosition = _hips.localPosition;
            _hips.position -= up * (DiveDrop * dive);

            // One leg stretched out behind, the other one tucked
            Vector3 trail = up * (0.05f * Noise(7f, 25f));
            AimLimb("LeftUpLeg", "LeftLeg", "LeftFoot", -forward - up * 0.45f + trail, -forward - up * 0.15f + trail, dive);
            AimLimb("RightUpLeg", "RightLeg", "RightFoot", forward * 0.25f - up, -forward - up * 0.35f - trail, dive);
        }

        /// <summary>
        /// Lifts or lowers the face until it points to the front, whatever the animation does with the body.
        /// </summary>
        private void FaceForward(Vector3 right, float weight)
        {
            Transform neck = Bone("Neck"), head = Bone("Head");
            if (neck == null || head == null) return;

            // The X axis of the head bone points down the neck, a bit off from straight
            Vector3 face = Quaternion.AngleAxis(-HeadBoneTilt, right) * Vector3.Cross(head.right, right);
            Vector3 goal = Quaternion.AngleAxis(FaceDown, right) * Vector3.ProjectOnPlane(_boostTravel, right);
            float lift = Mathf.Clamp(Vector3.SignedAngle(face, goal, right), -MaxFaceLift, MaxFaceLift);

            // Jumping and landing change the pose at once, so follow smoothly
            _faceLift = Mathf.Lerp(_faceLift, lift, Time.deltaTime * 14f);
            neck.rotation = Quaternion.AngleAxis(_faceLift * 0.4f * weight, right) * neck.rotation;
            head.rotation = Quaternion.AngleAxis(_faceLift * 0.6f * weight, right) * head.rotation;
            Turn("Head", new Vector3(Noise(10f, 23f), Noise(10f, 24f), 0f) * weight);
        }

        private void SweepArm(string side, Vector3 outside, Vector3 forward, Vector3 up, float weight)
        {
            Vector3 flutter = up * (0.07f * Noise(11f, side.Length * 3f)) + outside * (0.05f * Noise(9f, side.Length * 5f));
            AimLimb(side + "Arm", side + "ForeArm", side + "Hand",
                    -forward * 0.75f + outside * 0.5f + up * 0.1f + flutter,
                    -forward + outside * 0.25f + up * 0.25f + flutter * 2f, weight * 0.9f);
        }

        private void AimLimb(string upperName, string lowerName, string endName, Vector3 upperAim, Vector3 lowerAim, float weight)
        {
            Transform upper = Bone(upperName), lower = Bone(lowerName), end = Bone(endName);
            if (upper == null || lower == null || end == null) return;

            AimBone(upper, lower, upperAim, weight);
            AimBone(lower, end, lowerAim, weight);
            CopyToTwin(lowerName);
        }

        private static void AimBone(Transform bone, Transform next, Vector3 aim, float weight)
        {
            Quaternion turn = Quaternion.FromToRotation(next.position - bone.position, aim);
            bone.rotation = Quaternion.Slerp(Quaternion.identity, turn, weight) * bone.rotation;
        }
    }
}
