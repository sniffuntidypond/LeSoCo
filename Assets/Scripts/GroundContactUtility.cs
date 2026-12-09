using UnityEngine;

namespace LeSoCo
{
    /// <summary>
    /// Shared real-time and replay ground-contact solver that prevents humanoid character models
    /// from clipping beneath the ground plane across any pose, scale, or IMU frame.
    /// </summary>
    public static class GroundContactUtility
    {
        // Calibrated humanoid bone clearances (in meters at 1.0 character scale)
        private const float FootSoleOffset = 0.085f;
        private const float ToeSoleOffset = 0.03f;
        private const float ToeTipExtrapolation = 0.35f;
        private const float KneeRadius = 0.06f;
        private const float HandRadius = 0.04f;
        private const float TorsoRadius = 0.10f;
        private const float HeadRadius = 0.12f;

        /// <summary>
        /// Elevates the character's Hips in world space if any lower-body or full-body bone
        /// penetrates below the ground plane. Returns the vertical lift applied (0 if none).
        /// </summary>
        public static float EnforceGroundContact(
            Animator anim,
            Transform hips = null,
            float groundClearance = 0.005f,
            float? groundLevelOverride = null)
        {
            if (anim == null) return 0f;
            if (hips == null) hips = anim.GetBoneTransform(HumanBodyBones.Hips);
            if (hips == null) return 0f;

            float scaleY = Mathf.Max(0.1f, anim.transform.lossyScale.y);
            float groundY = (groundLevelOverride ?? anim.transform.position.y) + groundClearance;

            float lowestContact = ComputeLowestContactY(anim, hips, scaleY);
            if (lowestContact < groundY && lowestContact > groundY - 10f * scaleY)
            {
                float penetration = groundY - lowestContact;
                hips.position += Vector3.up * penetration;
                return penetration;
            }

            return 0f;
        }

        /// <summary>
        /// Computes the lowest world-space Y coordinate among feet, toes, extrapolated toe tips,
        /// knees, hands, torso, and head.
        /// </summary>
        public static float ComputeLowestContactY(Animator anim, Transform hips = null, float scaleY = 1f)
        {
            if (anim == null) return float.MaxValue;
            if (hips == null) hips = anim.GetBoneTransform(HumanBodyBones.Hips);

            float lowest = float.MaxValue;

            Transform lFoot = anim.GetBoneTransform(HumanBodyBones.LeftFoot);
            Transform rFoot = anim.GetBoneTransform(HumanBodyBones.RightFoot);
            Transform lToes = anim.GetBoneTransform(HumanBodyBones.LeftToes);
            Transform rToes = anim.GetBoneTransform(HumanBodyBones.RightToes);

            float footOffset = FootSoleOffset * scaleY;
            float toeOffset = ToeSoleOffset * scaleY;

            if (lFoot != null) lowest = Mathf.Min(lowest, lFoot.position.y - footOffset);
            if (rFoot != null) lowest = Mathf.Min(lowest, rFoot.position.y - footOffset);
            if (lToes != null) lowest = Mathf.Min(lowest, lToes.position.y - toeOffset);
            if (rToes != null) lowest = Mathf.Min(lowest, rToes.position.y - toeOffset);

            // Extrapolate toe tips to catch plantarflexed feet (e.g., kicking follow-through / tiptoe)
            if (lFoot != null && lToes != null)
            {
                Vector3 lTip = lToes.position + (lToes.position - lFoot.position) * ToeTipExtrapolation;
                lowest = Mathf.Min(lowest, lTip.y - toeOffset);
            }
            if (rFoot != null && rToes != null)
            {
                Vector3 rTip = rToes.position + (rToes.position - rFoot.position) * ToeTipExtrapolation;
                lowest = Mathf.Min(lowest, rTip.y - toeOffset);
            }

            // Knees, hands, torso, and head so crouching, kneeling, or extreme IMU drift never clip
            float kneeOffset = KneeRadius * scaleY;
            float handOffset = HandRadius * scaleY;
            float torsoOffset = TorsoRadius * scaleY;
            float headOffset = HeadRadius * scaleY;

            Transform lKnee = anim.GetBoneTransform(HumanBodyBones.LeftLowerLeg);
            Transform rKnee = anim.GetBoneTransform(HumanBodyBones.RightLowerLeg);
            if (lKnee != null) lowest = Mathf.Min(lowest, lKnee.position.y - kneeOffset);
            if (rKnee != null) lowest = Mathf.Min(lowest, rKnee.position.y - kneeOffset);

            Transform lHand = anim.GetBoneTransform(HumanBodyBones.LeftHand);
            Transform rHand = anim.GetBoneTransform(HumanBodyBones.RightHand);
            if (lHand != null) lowest = Mathf.Min(lowest, lHand.position.y - handOffset);
            if (rHand != null) lowest = Mathf.Min(lowest, rHand.position.y - handOffset);

            if (hips != null) lowest = Mathf.Min(lowest, hips.position.y - torsoOffset);

            Transform spine = anim.GetBoneTransform(HumanBodyBones.Spine);
            Transform chest = anim.GetBoneTransform(HumanBodyBones.Chest);
            Transform head = anim.GetBoneTransform(HumanBodyBones.Head);
            if (spine != null) lowest = Mathf.Min(lowest, spine.position.y - torsoOffset);
            if (chest != null) lowest = Mathf.Min(lowest, chest.position.y - torsoOffset);
            if (head != null) lowest = Mathf.Min(lowest, head.position.y - headOffset);

            return lowest;
        }
    }
}
