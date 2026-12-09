using System;
using System.Collections.Generic;
using UnityEngine;
using LeSoCo.Serialization;

namespace LeSoCo.PoseAssess
{
    /// <summary>
    /// Identifies the four fundamental biomechanical stages of a soccer kick motion:
    /// 1. Run-Up (Approach)
    /// 2. Preparation (Plant Foot Ground Contact & Backswing / Wind-Up)
    /// 3. Ball Contact / Kick (Impact / Strike)
    /// 4. Follow-Through (Deceleration & Apex Extension)
    /// </summary>
    public enum KickStage
    {
        None = 0,
        RunUp = 1,
        Preparation = 2,
        BallContact = 3,
        FollowThrough = 4,
        Completed = 5
    }

    /// <summary>
    /// Kicking leg selection preference.
    /// AutoDetect selects whichever leg produces the dominant swing velocity and knee flexion excursion.
    /// </summary>
    public enum KickLegPreference
    {
        AutoDetect = 0,
        RightLeg = 1,
        LeftLeg = 2
    }

    /// <summary>
    /// Detailed biomechanical parameters for a single kick motion stage.
    /// </summary>
    [System.Serializable]
    public class StageMetrics
    {
        public KickStage stage = KickStage.None;
        public string stageName = "";
        public string stageTypeString = "";
        public int startFrame = 0;
        public int keyFrame = 0;
        public int endFrame = 0;
        public float startTime = 0f;
        public float keyTime = 0f;
        public float endTime = 0f;
        public float durationSeconds = 0f;
        public string description = "";

        // Kinematic metrics
        public float approachSpeedMs = 0f;
        public float approachSpeedKmh = 0f;
        public float peakRunningSpeedMs = 0f;
        public float peakRunningSpeedKmh = 0f;
        public float runningCadenceSpm = 0f;
        public float runningDistanceMeters = 0f;
        public int runningStepCount = 0;
        public bool hasRunningGait = false;
        public float maxKickingKneeFlexionDeg = 0f;
        public float kickingHipExtensionDeg = 0f;
        public float plantFootStabilityScore = 0f; // 0..100% (100 = completely anchored)
        public float balanceArmAbductionDeg = 0f; // Non-kicking arm abduction / counter-balance opening angle
        public float trunkCounterRotationDeg = 0f; // Upper torso counter-rotation relative to pelvis during wind-up
        public float contactFootVelocityMs = 0f;
        public float contactFootVelocityKmh = 0f;
        public float contactKneeAngleDeg = 0f;
        public float kneeAngularVelocityDegPerSec = 0f;
        public float followThroughApexHeightMeters = 0f;
        public float pelvicRotationDeg = 0f;

        public KeyPoseData ToKeyPoseData(int poseID)
        {
            return new KeyPoseData
            {
                poseID = poseID,
                name = stageName,
                description = description,
                stageType = stageTypeString,
                frameIndex = keyFrame,
                timeStamp = keyTime,
                autoDetected = true,
                confirmedByCoach = false,
                coachReferenceFrame = keyFrame
            };
        }
    }

    /// <summary>
    /// Complete result returned by KickStageDetector containing all 4 identified stages and metrics.
    /// </summary>
    [System.Serializable]
    public class KickStageDetectionResult
    {
        public bool success = false;
        public string statusMessage = "";
        public KickLegPreference identifiedKickingLeg = KickLegPreference.RightLeg;
        public float overallConfidence = 0f; // 0..1
        public int totalFrameCount = 0;
        public float totalDurationSeconds = 0f;

        public StageMetrics runUp = new StageMetrics();
        public StageMetrics preparation = new StageMetrics();
        public StageMetrics ballContact = new StageMetrics();
        public StageMetrics followThrough = new StageMetrics();

        // Run gait metrics (3-part biomechanical criteria: Leg/Knee Cycles, Arm-Leg Sync, Forward Hip Speed)
        public bool isRunDetected = false;
        public int runStartFrame = 0;
        public int runPeakFrame = 0;
        public int runEndFrame = 0;
        public float runPeakSpeedMs = 0f;
        public float runAvgSpeedMs = 0f;
        public float runDistanceMeters = 0f;
        public float runCadenceSpm = 0f;
        public int runStepCount = 0;
        public float runArmLegSyncScore = 0f; // 0..100% contra-lateral arm-leg synchronization
        public float runKneeCycleFlexionDeg = 0f; // Peak knee flexion during run stride cycle

        // Preparation (Wind-Up) metrics (3-part biomechanical criteria: Kicking Leg Backswing & Knee Flexion, Plant Foot Anchoring, Counter-Balance Arm & Trunk Rotation)
        public bool isPreparationDetected = false;
        public int prepStartFrame = 0;
        public int prepPeakFrame = 0;
        public int prepEndFrame = 0;
        public float prepMaxKneeFlexionBendDeg = 0f; // Flexion bend (180 - interior knee angle) at peak wind-up
        public float prepMinInteriorKneeAngleDeg = 180f; // Interior knee angle at peak wind-up
        public float prepHipExtensionDeg = 0f; // Posterior hip extension angle at peak wind-up
        public float prepPlantStabilityScore = 0f; // 0..100% support foot ground anchoring stability
        public float prepBalanceArmAbductionDeg = 0f; // Counter-balance arm opening angle (deg)
        public float prepTrunkCounterRotationDeg = 0f; // Upper torso counter-rotation relative to pelvis (deg)

        // Kick (Ball Contact / Strike) metrics (3-part biomechanical criteria: Forward Foot Acceleration & Knee Extension Snap, Strike Plane Crossing, Peak Linear Foot Speed & Impact Release)
        public bool isKickDetected = false;
        public int kickStartFrame = 0;
        public int kickImpactFrame = 0;
        public int kickEndFrame = 0;
        public float kickContactSpeedMs = 0f;
        public float kickKneeSnapAngVelDegPerSec = 0f;
        public float kickKneeAngleDeg = 0f;

        // Follow-Through metrics (3-part biomechanical criteria: Post-Impact Foot Arc & Apex Rise, Controlled Deceleration, Pelvic & Torso Rotation)
        public bool isFollowThroughDetected = false;
        public int followStartFrame = 0;
        public int followApexFrame = 0;
        public int followEndFrame = 0;
        public float followApexHeightMeters = 0f;
        public float followPelvicRotationDeg = 0f;
        public float followDecelerationScore = 0f; // 0..100% controlled speed dissipation
        public float followKneeAngleDeg = 0f;

        public List<KeyPoseData> keyPoses = new List<KeyPoseData>();

        public StageMetrics GetStageMetrics(KickStage stage)
        {
            switch (stage)
            {
                case KickStage.RunUp: return runUp;
                case KickStage.Preparation: return preparation;
                case KickStage.BallContact: return ballContact;
                case KickStage.FollowThrough: return followThrough;
                default: return null;
            }
        }
    }

    /// <summary>
    /// Pure C# state machine for live streaming frame-by-frame tracking of the 4 kick stages.
    /// Independent of GameObject lifecycle so it can be tested and used anywhere.
    /// </summary>
    public class LiveKickTracker
    {
        public KickStage currentStage = KickStage.None;
        public float contactVelocityThreshold = 4.5f;
        public bool isTracking = false;

        public float liveApproachVelocity = 0f;
        public float liveKickingKneeAngle = 180f;
        public float liveKickingFootSpeed = 0f;

        private int liveStartIndex = -1;
        private int livePrepIndex = -1;
        private int liveContactIndex = -1;

        public event Action<KickStage, int> OnStageChanged;

        public void Reset()
        {
            currentStage = KickStage.None;
            isTracking = false;
            liveStartIndex = -1;
            livePrepIndex = -1;
            liveContactIndex = -1;
            liveApproachVelocity = 0f;
            liveKickingKneeAngle = 180f;
            liveKickingFootSpeed = 0f;
        }

        public void Arm()
        {
            Reset();
            isTracking = true;
            currentStage = KickStage.RunUp;
        }

        public bool ProcessFrame(
            KinematicRingBuffer.FrameData currentFrame,
            KinematicRingBuffer.FrameData prevFrame,
            int bufferIndex,
            out KickStage stageChange)
        {
            stageChange = KickStage.None;
            if (!isTracking || currentFrame == null) return false;

            float dt = (prevFrame != null && currentFrame.timeStamp > prevFrame.timeStamp)
                ? (currentFrame.timeStamp - prevFrame.timeStamp)
                : (1f / 60f);
            if (dt <= 0.0001f) dt = 1f / 60f;

            float rSpeed = (prevFrame != null) ? (KickMath.Dist(currentFrame.rightFootPos, prevFrame.rightFootPos) / dt) : 0f;
            float lSpeed = (prevFrame != null) ? (KickMath.Dist(currentFrame.leftFootPos, prevFrame.leftFootPos) / dt) : 0f;

            float hipFwdSpeed = 0f;
            if (prevFrame != null)
            {
                Vector3 hipDisp = currentFrame.hipPosition - prevFrame.hipPosition;
                hipFwdSpeed = KickMath.Mag(hipDisp) / dt;
            }
            liveApproachVelocity = hipFwdSpeed;

            Vector3 rHip = currentFrame.rightHipPos != Vector3.zero ? currentFrame.rightHipPos : currentFrame.hipPosition;
            Vector3 lHip = currentFrame.leftHipPos != Vector3.zero ? currentFrame.leftHipPos : currentFrame.hipPosition;

            float rKneeAngle = KickMath.ComputeKneeAngle(rHip, currentFrame.rightKneePos, currentFrame.rightFootPos);
            float lKneeAngle = KickMath.ComputeKneeAngle(lHip, currentFrame.leftKneePos, currentFrame.leftFootPos);

            bool isRightKickCandidate = rSpeed >= lSpeed;
            float kickSpeed = isRightKickCandidate ? rSpeed : lSpeed;
            float kickKneeAngle = isRightKickCandidate ? rKneeAngle : lKneeAngle;
            liveKickingFootSpeed = kickSpeed;
            liveKickingKneeAngle = kickKneeAngle;

            switch (currentStage)
            {
                case KickStage.RunUp:
                    if (liveStartIndex < 0 && hipFwdSpeed > 0.45f)
                    {
                        liveStartIndex = bufferIndex;
                    }
                    if (kickKneeAngle < 125f)
                    {
                        currentStage = KickStage.Preparation;
                        livePrepIndex = bufferIndex;
                        stageChange = KickStage.Preparation;
                        OnStageChanged?.Invoke(currentStage, bufferIndex);
                    }
                    break;

                case KickStage.Preparation:
                    if (kickKneeAngle < liveKickingKneeAngle)
                    {
                        livePrepIndex = bufferIndex;
                    }
                    if (kickSpeed >= contactVelocityThreshold)
                    {
                        currentStage = KickStage.BallContact;
                        liveContactIndex = bufferIndex;
                        stageChange = KickStage.BallContact;
                        OnStageChanged?.Invoke(currentStage, bufferIndex);
                        return true;
                    }
                    break;

                case KickStage.BallContact:
                    currentStage = KickStage.FollowThrough;
                    stageChange = KickStage.FollowThrough;
                    OnStageChanged?.Invoke(currentStage, bufferIndex);
                    break;

                case KickStage.FollowThrough:
                    if (kickSpeed < 1.0f || (prevFrame != null && currentFrame.rightFootPos.y <= prevFrame.rightFootPos.y && kickSpeed < 1.5f))
                    {
                        currentStage = KickStage.None;
                        stageChange = KickStage.None;
                        isTracking = false;
                        OnStageChanged?.Invoke(currentStage, bufferIndex);
                    }
                    break;
            }

            return false;
        }
    }

    /// <summary>
    /// High-performance pure C# 3D vector and biomechanical kinematic math utilities.
    /// Eliminates external Unity C++ internal call (ECall) dependencies, ensuring zero-overhead
    /// calculation in both standalone and editor environments.
    /// </summary>
    public static class KickMath
    {
        public const float Rad2Deg = 57.2957795f;
        public const float Deg2Rad = 0.0174532925f;

        public static float Dot(Vector3 a, Vector3 b) => a.x * b.x + a.y * b.y + a.z * b.z;

        public static float MagSq(Vector3 a) => a.x * a.x + a.y * a.y + a.z * a.z;

        public static float Mag(Vector3 a) => Mathf.Sqrt(a.x * a.x + a.y * a.y + a.z * a.z);

        public static float Dist(Vector3 a, Vector3 b)
        {
            float dx = a.x - b.x;
            float dy = a.y - b.y;
            float dz = a.z - b.z;
            return Mathf.Sqrt(dx * dx + dy * dy + dz * dz);
        }

        public static Vector3 Norm(Vector3 a)
        {
            float m = Mag(a);
            return m > 0.000001f ? new Vector3(a.x / m, a.y / m, a.z / m) : Vector3.zero;
        }

        public static float Angle(Vector3 from, Vector3 to)
        {
            float magProd = Mathf.Sqrt(MagSq(from) * MagSq(to));
            if (magProd < 0.000001f) return 0f;
            float cos = Mathf.Clamp(Dot(from, to) / magProd, -1f, 1f);
            return Mathf.Acos(cos) * Rad2Deg;
        }

        public static float SignedAngle(Vector3 from, Vector3 to, Vector3 axis)
        {
            float angle = Angle(from, to);
            Vector3 cross = new Vector3(
                from.y * to.z - from.z * to.y,
                from.z * to.x - from.x * to.z,
                from.x * to.y - from.y * to.x
            );
            return Dot(cross, axis) < 0f ? -angle : angle;
        }

        public static Quaternion Euler(float xDeg, float yDeg, float zDeg)
        {
            float halfX = xDeg * Deg2Rad * 0.5f;
            float halfY = yDeg * Deg2Rad * 0.5f;
            float halfZ = zDeg * Deg2Rad * 0.5f;

            float cx = Mathf.Cos(halfX);
            float sx = Mathf.Sin(halfX);
            float cy = Mathf.Cos(halfY);
            float sy = Mathf.Sin(halfY);
            float cz = Mathf.Cos(halfZ);
            float sz = Mathf.Sin(halfZ);

            return new Quaternion(
                cy * sx * cz + sy * cx * sz,
                sy * cx * cz - cy * sx * sz,
                cy * cx * sz - sy * sx * cz,
                cy * cx * cz + sy * sx * sz
            );
        }

        public static Vector3 Rotate(Quaternion q, Vector3 v)
        {
            float x2 = q.x * 2f;
            float y2 = q.y * 2f;
            float z2 = q.z * 2f;
            float xx2 = q.x * x2;
            float yy2 = q.y * y2;
            float zz2 = q.z * z2;
            float xy2 = q.x * y2;
            float xz2 = q.x * z2;
            float yz2 = q.y * z2;
            float wx2 = q.w * x2;
            float wy2 = q.w * y2;
            float wz2 = q.w * z2;

            return new Vector3(
                (1f - (yy2 + zz2)) * v.x + (xy2 - wz2) * v.y + (xz2 + wy2) * v.z,
                (xy2 + wz2) * v.x + (1f - (xx2 + zz2)) * v.y + (yz2 - wx2) * v.z,
                (xz2 - wy2) * v.x + (yz2 + wx2) * v.y + (1f - (xx2 + yy2)) * v.z
            );
        }

        public static float ComputeKneeAngle(Vector3 hip, Vector3 knee, Vector3 foot)
        {
            Vector3 toHip = new Vector3(hip.x - knee.x, hip.y - knee.y, hip.z - knee.z);
            Vector3 toFoot = new Vector3(foot.x - knee.x, foot.y - knee.y, foot.z - knee.z);
            float mag1 = MagSq(toHip);
            float mag2 = MagSq(toFoot);
            if (mag1 < 0.000001f || mag2 < 0.000001f) return 180f;
            float dot = Dot(toHip, toFoot);
            float cos = Mathf.Clamp(dot / Mathf.Sqrt(mag1 * mag2), -1f, 1f);
            return Mathf.Acos(cos) * Rad2Deg;
        }
    }

    /// <summary>
    /// Automated detection system for soccer kick biomechanics.
    /// Detects the 4 stages: Run-Up, Preparation, Ball Contact/Kick, and Follow-Through.
    /// Supports both post-hoc buffer/clip analysis and real-time live streaming tracking.
    /// </summary>
    public class KickStageDetector : MonoBehaviour
    {
        public static KickStageDetector Instance { get; private set; }

        [Header("Detection Parameters")]
        [Tooltip("Minimum kick foot velocity spike required to qualify as Ball Contact / Kick (m/s). Default: 4.5 m/s.")]
        public float contactVelocityThreshold = 4.5f;

        [Tooltip("Kicking leg preference: AutoDetect (default), RightLeg, or LeftLeg.")]
        public KickLegPreference legPreference = KickLegPreference.AutoDetect;

        [Tooltip("Filter window for smoothing kinematic sensor jitter (frames).")]
        [Range(1, 7)]
        public int smoothingWindow = 3;

        private LiveKickTracker liveTracker = new LiveKickTracker();

        public KickStage currentLiveStage => liveTracker.currentStage;
        public float liveApproachVelocity => liveTracker.liveApproachVelocity;
        public float liveKickingKneeAngle => liveTracker.liveKickingKneeAngle;
        public float liveKickingFootSpeed => liveTracker.liveKickingFootSpeed;

        public event Action<KickStage, int> OnLiveStageChanged
        {
            add => liveTracker.OnStageChanged += value;
            remove => liveTracker.OnStageChanged -= value;
        }

        private void Awake()
        {
            if (Instance == null) Instance = this;
            liveTracker.contactVelocityThreshold = contactVelocityThreshold;
        }

        public void ResetLiveDetection() => liveTracker.Reset();

        public void ArmLiveDetector()
        {
            liveTracker.contactVelocityThreshold = contactVelocityThreshold;
            liveTracker.Arm();
        }

        public bool ProcessLiveFrame(
            KinematicRingBuffer.FrameData currentFrame,
            KinematicRingBuffer.FrameData prevFrame,
            int currentBufferIndex,
            out KickStage detectedStageChange)
        {
            return liveTracker.ProcessFrame(currentFrame, prevFrame, currentBufferIndex, out detectedStageChange);
        }

        #region Static Full-Buffer & Clip Analysis

        /// <summary>
        /// Analyzes a recorded motion sequence (or loaded .lsc clip) and accurately extracts
        /// the 4 stages: Run-Up, Preparation, Ball Contact / Kick, and Follow-Through.
        /// </summary>
        public static KickStageDetectionResult DetectStages(
            IReadOnlyList<KinematicRingBuffer.FrameData> frames,
            float fps = 60f,
            KickLegPreference preference = KickLegPreference.AutoDetect)
        {
            KickStageDetectionResult result = new KickStageDetectionResult();
            if (fps <= 0f) fps = 60f;

            if (frames == null || frames.Count < 10)
            {
                result.success = false;
                result.statusMessage = "Frame buffer is too short to analyze stages (minimum 10 frames required).";
                return result;
            }

            int count = frames.Count;
            result.totalFrameCount = count;
            result.totalDurationSeconds = (float)count / fps;

            // Step 1: Pre-process kinematic vectors & fill in missing limb positions if needed
            Vector3[] hipPos = new Vector3[count];
            Vector3[] hipFwd = new Vector3[count];
            Vector3[] rFoot = new Vector3[count];
            Vector3[] lFoot = new Vector3[count];
            Vector3[] rKnee = new Vector3[count];
            Vector3[] lKnee = new Vector3[count];
            Vector3[] rHip = new Vector3[count];
            Vector3[] lHip = new Vector3[count];

            float[] rKneeAngle = new float[count];
            float[] lKneeAngle = new float[count];
            float[] rFootSpeed = new float[count];
            float[] lFootSpeed = new float[count];
            float[] rFootFwdVel = new float[count];
            float[] lFootFwdVel = new float[count];
            float[] rFootVertVel = new float[count];
            float[] lFootVertVel = new float[count];
            float[] hipFwdSpeed = new float[count];
            float[] hipHorizSpeed = new float[count];
            float[] rThighFwd = new float[count];
            float[] lThighFwd = new float[count];
            float[] rArmFwd = new float[count];
            float[] lArmFwd = new float[count];
            float[] rArmAbductionDeg = new float[count];
            float[] lArmAbductionDeg = new float[count];
            float[] trunkTwistDeg = new float[count];
            float[] pelvisTiltUp = new float[count];
            bool hasArmAnimation = false;
            float firstLArmFwd = 0f, firstRArmFwd = 0f;

            // Find calmest standing reference frame (usually near start or end of clip) to calibrate bind-pose bone offsets
            int restFrame = 0;
            float minRestMotion = float.MaxValue;
            int restScanCount = Mathf.Min(count - 1, 25);
            for (int i = 1; i < restScanCount; i++)
            {
                float d = KickMath.Dist(frames[i].rightFootPos, frames[i - 1].rightFootPos);
                if (d < minRestMotion)
                {
                    minRestMotion = d;
                    restFrame = i;
                }
            }

            Quaternion restHipsRot = Quaternion.identity;
            Quaternion restRUpperLeg = Quaternion.identity, restRLowerLeg = Quaternion.identity;
            Quaternion restLUpperLeg = Quaternion.identity, restLLowerLeg = Quaternion.identity;
            Quaternion restRUpperArm = Quaternion.identity, restLUpperArm = Quaternion.identity;
            Quaternion restUpperChest = Quaternion.identity;
            if (frames[restFrame].boneRotations != null)
            {
                var br = frames[restFrame].boneRotations;
                if (br.TryGetValue(HumanBodyBones.Hips, out var qh)) restHipsRot = qh;
                if (br.TryGetValue(HumanBodyBones.RightUpperLeg, out var qrul)) restRUpperLeg = qrul;
                if (br.TryGetValue(HumanBodyBones.RightLowerLeg, out var qrll)) restRLowerLeg = qrll;
                if (br.TryGetValue(HumanBodyBones.LeftUpperLeg, out var qlul)) restLUpperLeg = qlul;
                if (br.TryGetValue(HumanBodyBones.LeftLowerLeg, out var qlll)) restLLowerLeg = qlll;
                if (br.TryGetValue(HumanBodyBones.RightUpperArm, out var qrua)) restRUpperArm = qrua;
                if (br.TryGetValue(HumanBodyBones.LeftUpperArm, out var qlua)) restLUpperArm = qlua;
                if (br.TryGetValue(HumanBodyBones.UpperChest, out var quc)) restUpperChest = quc;
                else if (br.TryGetValue(HumanBodyBones.Chest, out var qc)) restUpperChest = qc;
                else if (br.TryGetValue(HumanBodyBones.Spine, out var qs)) restUpperChest = qs;
            }
            Quaternion invRestHips = Quaternion.Inverse(restHipsRot);
            Quaternion invRestRUpperLeg = Quaternion.Inverse(restRUpperLeg);
            Quaternion invRestRLowerLeg = Quaternion.Inverse(restRLowerLeg);
            Quaternion invRestLUpperLeg = Quaternion.Inverse(restLUpperLeg);
            Quaternion invRestLLowerLeg = Quaternion.Inverse(restLLowerLeg);
            Quaternion invRestRUpperArm = Quaternion.Inverse(restRUpperArm);
            Quaternion invRestLUpperArm = Quaternion.Inverse(restLUpperArm);
            Quaternion invRestUpperChest = Quaternion.Inverse(restUpperChest);

            for (int i = 0; i < count; i++)
            {
                var f = frames[i];
                // Use world-space rightHipPos if available when leftFootPos is unpopulated (.lsc track),
                // so pelvis and right-leg coordinates share the exact same world space.
                bool isLscWorldRightTrack = (f.rightFootPos != Vector3.zero) && (f.leftFootPos == Vector3.zero) && (f.rightHipPos != Vector3.zero);
                hipPos[i] = isLscWorldRightTrack ? f.rightHipPos : f.hipPosition;

                // Determine hip orientation relative to standing rest pose (eliminates FBX bind-pose axis flips)
                Quaternion rawHipRot = Quaternion.identity;
                if (f.boneRotations != null && f.boneRotations.TryGetValue(HumanBodyBones.Hips, out var hr))
                {
                    rawHipRot = hr;
                }
                Quaternion hipRot = invRestHips * rawHipRot;
                hipFwd[i] = KickMath.Norm(KickMath.Rotate(hipRot, Vector3.forward));
                if (KickMath.MagSq(hipFwd[i]) < 0.001f) hipFwd[i] = Vector3.forward;

                Vector3 hipUp = KickMath.Norm(KickMath.Rotate(hipRot, Vector3.up));
                pelvisTiltUp[i] = hipUp.y;

                // Calibrated hierarchical bone rotations (relative to upright standing pose)
                Quaternion rThighDelta = Quaternion.identity;
                Quaternion lThighDelta = Quaternion.identity;
                Quaternion rShankDelta = Quaternion.identity;
                Quaternion lShankDelta = Quaternion.identity;
                if (f.boneRotations != null)
                {
                    if (f.boneRotations.TryGetValue(HumanBodyBones.RightUpperLeg, out var rul)) rThighDelta = invRestRUpperLeg * rul;
                    if (f.boneRotations.TryGetValue(HumanBodyBones.LeftUpperLeg, out var lul)) lThighDelta = invRestLUpperLeg * lul;
                    if (f.boneRotations.TryGetValue(HumanBodyBones.RightLowerLeg, out var rll)) rShankDelta = invRestRLowerLeg * rll;
                    if (f.boneRotations.TryGetValue(HumanBodyBones.LeftLowerLeg, out var lll)) lShankDelta = invRestLLowerLeg * lll;
                }

                Quaternion rThighRot = hipRot * rThighDelta;
                Quaternion lThighRot = hipRot * lThighDelta;
                Quaternion rShankRot = rThighRot * rShankDelta;
                Quaternion lShankRot = lThighRot * lShankDelta;

                rHip[i] = f.rightHipPos != Vector3.zero ? f.rightHipPos : (hipPos[i] + KickMath.Rotate(hipRot, new Vector3(0.09f, -0.05f, 0f)));
                lHip[i] = f.leftHipPos != Vector3.zero ? f.leftHipPos : (hipPos[i] + KickMath.Rotate(hipRot, new Vector3(-0.09f, -0.05f, 0f)));

                rKnee[i] = f.rightKneePos != Vector3.zero ? f.rightKneePos : (rHip[i] + KickMath.Rotate(rThighRot, Vector3.down) * 0.42f);
                lKnee[i] = f.leftKneePos != Vector3.zero ? f.leftKneePos : (lHip[i] + KickMath.Rotate(lThighRot, Vector3.down) * 0.42f);

                rFoot[i] = f.rightFootPos != Vector3.zero ? f.rightFootPos : (rKnee[i] + KickMath.Rotate(rShankRot, Vector3.down) * 0.42f);
                lFoot[i] = f.leftFootPos != Vector3.zero ? f.leftFootPos : (lKnee[i] + KickMath.Rotate(lShankRot, Vector3.down) * 0.42f);

                rKneeAngle[i] = KickMath.ComputeKneeAngle(rHip[i], rKnee[i], rFoot[i]);
                lKneeAngle[i] = KickMath.ComputeKneeAngle(lHip[i], lKnee[i], lFoot[i]);

                // Criterion 2 & Preparation helper: Upper arm swing, balance arm abduction, and trunk rotation
                Quaternion rArmDelta = Quaternion.identity;
                Quaternion lArmDelta = Quaternion.identity;
                Quaternion chestDelta = Quaternion.identity;
                if (f.boneRotations != null)
                {
                    if (f.boneRotations.TryGetValue(HumanBodyBones.RightUpperArm, out var rar)) rArmDelta = invRestRUpperArm * rar;
                    if (f.boneRotations.TryGetValue(HumanBodyBones.LeftUpperArm, out var lar)) lArmDelta = invRestLUpperArm * lar;
                    if (f.boneRotations.TryGetValue(HumanBodyBones.UpperChest, out var ucr)) chestDelta = invRestUpperChest * ucr;
                    else if (f.boneRotations.TryGetValue(HumanBodyBones.Chest, out var cr)) chestDelta = invRestUpperChest * cr;
                    else if (f.boneRotations.TryGetValue(HumanBodyBones.Spine, out var sr)) chestDelta = invRestUpperChest * sr;
                }
                Vector3 rArmDir = KickMath.Norm(KickMath.Rotate(hipRot * rArmDelta, Vector3.down));
                Vector3 lArmDir = KickMath.Norm(KickMath.Rotate(hipRot * lArmDelta, Vector3.down));
                rArmFwd[i] = KickMath.Dot(rArmDir, hipFwd[i]);
                lArmFwd[i] = KickMath.Dot(lArmDir, hipFwd[i]);

                // Arm abduction angle away from the torso downward axis (counter-balance opening angle during Preparation)
                Vector3 torsoDown = new Vector3(-hipUp.x, -hipUp.y, -hipUp.z);
                rArmAbductionDeg[i] = KickMath.Angle(rArmDir, torsoDown);
                lArmAbductionDeg[i] = KickMath.Angle(lArmDir, torsoDown);

                // Upper trunk rotation relative to pelvis forward direction
                Vector3 chestFwd = KickMath.Norm(KickMath.Rotate(hipRot * chestDelta, Vector3.forward));
                trunkTwistDeg[i] = Mathf.Abs(KickMath.SignedAngle(hipFwd[i], chestFwd, Vector3.up));

                if (i == 0)
                {
                    firstLArmFwd = lArmFwd[0];
                    firstRArmFwd = rArmFwd[0];
                }
                else if (Mathf.Abs(lArmFwd[i] - firstLArmFwd) > 0.04f || Mathf.Abs(rArmFwd[i] - firstRArmFwd) > 0.04f)
                {
                    hasArmAnimation = true;
                }
            }

            // Ensure hipFwd aligns with the actual world direction of movement / kick swing
            // (handles scenes where the character root transform is rotated 180 deg around Y)
            Vector3 netHipDisp = Vector3.zero;
            float maxFootLiftY = -1000f;
            Vector3 apexFootHorizVec = Vector3.zero;
            float minGroundY = float.MaxValue;
            for (int i = 0; i < count; i++)
            {
                if (rFoot[i].y < minGroundY) minGroundY = rFoot[i].y;
                if (lFoot[i].y < minGroundY) minGroundY = lFoot[i].y;
            }
            for (int i = 0; i < count; i++)
            {
                float liftR = rFoot[i].y - minGroundY;
                if (liftR > maxFootLiftY)
                {
                    maxFootLiftY = liftR;
                    Vector3 v = rFoot[i] - rHip[i];
                    apexFootHorizVec = new Vector3(v.x, 0f, v.z);
                }
            }
            netHipDisp = hipPos[Mathf.Min(count - 1, count / 2)] - hipPos[0];
            netHipDisp.y = 0f;
            Vector3 refForwardDir = KickMath.MagSq(netHipDisp) > 0.08f ? KickMath.Norm(netHipDisp) :
                                    (KickMath.MagSq(apexFootHorizVec) > 0.04f ? KickMath.Norm(apexFootHorizVec) : Vector3.zero);
            if (KickMath.MagSq(refForwardDir) > 0.01f && KickMath.Dot(hipFwd[0], refForwardDir) < -0.15f)
            {
                for (int i = 0; i < count; i++)
                {
                    hipFwd[i] = new Vector3(-hipFwd[i].x, -hipFwd[i].y, -hipFwd[i].z);
                    rArmFwd[i] = -rArmFwd[i];
                    lArmFwd[i] = -lArmFwd[i];
                }
            }

            for (int i = 0; i < count; i++)
            {
                Vector3 rThighDir = KickMath.Norm(rKnee[i] - rHip[i]);
                Vector3 lThighDir = KickMath.Norm(lKnee[i] - lHip[i]);
                rThighFwd[i] = KickMath.Dot(rThighDir, hipFwd[i]);
                lThighFwd[i] = KickMath.Dot(lThighDir, hipFwd[i]);
            }

            // Center arm forward swing around clip mean so contra-lateral arm-leg sync is invariant to restFrame arm phase
            float meanRArmFwd = 0f, meanLArmFwd = 0f;
            for (int i = 0; i < count; i++)
            {
                meanRArmFwd += rArmFwd[i];
                meanLArmFwd += lArmFwd[i];
            }
            meanRArmFwd /= count;
            meanLArmFwd /= count;
            for (int i = 0; i < count; i++)
            {
                rArmFwd[i] -= meanRArmFwd;
                lArmFwd[i] -= meanLArmFwd;
            }

            // Calculate velocities with central difference
            for (int i = 1; i < count - 1; i++)
            {
                float dt = frames[i + 1].timeStamp - frames[i - 1].timeStamp;
                if (dt <= 0.0001f) dt = 2f / fps;

                Vector3 rFootDisp = rFoot[i + 1] - rFoot[i - 1];
                Vector3 lFootDisp = lFoot[i + 1] - lFoot[i - 1];
                rFootSpeed[i] = KickMath.Mag(rFootDisp) / dt;
                lFootSpeed[i] = KickMath.Mag(lFootDisp) / dt;
                rFootFwdVel[i] = KickMath.Dot(rFootDisp, hipFwd[i]) / dt;
                lFootFwdVel[i] = KickMath.Dot(lFootDisp, hipFwd[i]) / dt;
                rFootVertVel[i] = rFootDisp.y / dt;
                lFootVertVel[i] = lFootDisp.y / dt;

                Vector3 hipDisp1 = (hipPos[i + 1] - hipPos[i - 1]);
                Vector3 hipDisp2 = (frames[i + 1].hipPosition - frames[i - 1].hipPosition);
                Vector3 hipDisp = KickMath.MagSq(hipDisp1) >= KickMath.MagSq(hipDisp2) ? hipDisp1 : hipDisp2;

                hipFwdSpeed[i] = KickMath.Dot(hipDisp, hipFwd[i]) / dt;
                Vector3 hipHoriz = new Vector3(hipDisp.x, 0f, hipDisp.z);
                hipHorizSpeed[i] = KickMath.Mag(hipHoriz) / dt;
                if (hipFwdSpeed[i] < 0f && hipHorizSpeed[i] > 0.5f && KickMath.MagSq(hipDisp2) > 0.0001f)
                {
                    hipFwdSpeed[i] = Mathf.Max(hipFwdSpeed[i], Mathf.Abs(KickMath.Dot(hipDisp2, hipFwd[i])) / dt);
                }
            }
            // Boundary clamping
            rFootSpeed[0] = rFootSpeed[1];
            lFootSpeed[0] = lFootSpeed[1];
            rFootFwdVel[0] = rFootFwdVel[1];
            lFootFwdVel[0] = lFootFwdVel[1];
            rFootVertVel[0] = rFootVertVel[1];
            lFootVertVel[0] = lFootVertVel[1];
            hipFwdSpeed[0] = hipFwdSpeed[1];
            hipHorizSpeed[0] = hipHorizSpeed[1];
            rFootSpeed[count - 1] = rFootSpeed[count - 2];
            lFootSpeed[count - 1] = lFootSpeed[count - 2];
            rFootFwdVel[count - 1] = rFootFwdVel[count - 2];
            lFootFwdVel[count - 1] = lFootFwdVel[count - 2];
            rFootVertVel[count - 1] = rFootVertVel[count - 2];
            lFootVertVel[count - 1] = lFootVertVel[count - 2];
            hipFwdSpeed[count - 1] = hipFwdSpeed[count - 2];
            hipHorizSpeed[count - 1] = hipHorizSpeed[count - 2];

            // Step 2: Determine Kicking Leg vs Support (Plant) Leg
            float maxRVel = 0f;
            float maxLVel = 0f;
            float minRKnee = 180f;
            float minLKnee = 180f;

            for (int i = 0; i < count; i++)
            {
                if (rFootSpeed[i] > maxRVel) maxRVel = rFootSpeed[i];
                if (lFootSpeed[i] > maxLVel) maxLVel = lFootSpeed[i];
                if (rKneeAngle[i] < minRKnee) minRKnee = rKneeAngle[i];
                if (lKneeAngle[i] < minLKnee) minLKnee = lKneeAngle[i];
            }

            bool isRightKick;
            if (preference == KickLegPreference.RightLeg)
            {
                isRightKick = true;
            }
            else if (preference == KickLegPreference.LeftLeg)
            {
                isRightKick = false;
            }
            else
            {
                // AutoDetect: Compare peak velocity and knee bend excursion
                float rScore = maxRVel * 1.5f + (180f - minRKnee) * 0.05f;
                float lScore = maxLVel * 1.5f + (180f - minLKnee) * 0.05f;
                isRightKick = rScore >= lScore;
            }

            result.identifiedKickingLeg = isRightKick ? KickLegPreference.RightLeg : KickLegPreference.LeftLeg;

            Vector3[] kickFootPos = isRightKick ? rFoot : lFoot;
            Vector3[] plantFootPos = isRightKick ? lFoot : rFoot;
            Vector3[] kickKneePos = isRightKick ? rKnee : lKnee;
            Vector3[] kickHipPos = isRightKick ? rHip : lHip;
            float[] kickSpeed = isRightKick ? rFootSpeed : lFootSpeed;
            float[] plantSpeed = isRightKick ? lFootSpeed : rFootSpeed;
            float[] kickFootFwdVel = isRightKick ? rFootFwdVel : lFootFwdVel;
            float[] kickFootVertVel = isRightKick ? rFootVertVel : lFootVertVel;
            float[] kickKneeAngle = isRightKick ? rKneeAngle : lKneeAngle;
            float[] kickThighFwd = isRightKick ? rThighFwd : lThighFwd;
            float[] plantThighFwd = isRightKick ? lThighFwd : rThighFwd;
            float[] balanceArmAbduction = isRightKick ? lArmAbductionDeg : rArmAbductionDeg; // Non-kicking side balance arm

            // Step 3: Find Ball Contact / Kick Frame (Impact / Strike)
            int contactFrame = -1;
            float highestKickScore = -1000f;

            int searchStart = Mathf.Clamp(count / 10, 2, count - 3);
            int searchEnd = Mathf.Clamp(count - 2, searchStart + 1, count - 1);

            for (int i = searchStart; i < searchEnd; i++)
            {
                float v = kickSpeed[i];
                float fwdV = kickFootFwdVel[i];
                Vector3 toKickFoot = kickFootPos[i] - kickHipPos[i];
                Vector3 toPlantFoot = plantFootPos[i] - (isRightKick ? lHip[i] : rHip[i]);
                float kickZ = KickMath.Dot(toKickFoot, hipFwd[i]);
                float plantZ = KickMath.Dot(toPlantFoot, hipFwd[i]);

                // Strike plane condition: kicking foot is level with or crossing in front of plant foot
                float planeBonus = (kickZ >= plantZ - 0.15f) ? 3.0f : -5.0f;
                // Forward velocity condition: striking foot must drive forward toward the ball, not backward or dropping straight down
                float fwdVelBonus = fwdV >= 0.8f
                    ? Mathf.Clamp(fwdV * 0.45f, 0f, 3.0f)
                    : (fwdV < 0f ? -6.0f : -2.0f);
                // Knee extension derivative: interior knee angle should be increasing (straightening) towards strike
                float kneeExtSpeed = (i < count - 1) ? (kickKneeAngle[i + 1] - kickKneeAngle[i]) : 0f;
                float extBonus = Mathf.Clamp(kneeExtSpeed * 0.35f, -3f, 4.5f);
                // Forward thigh swing derivative: leg must be swinging forward into the strike, not dropping down after follow-through
                float thighSwingRate = (i > 0 && i < count - 1) ? (kickThighFwd[i + 1] - kickThighFwd[i - 1]) : 0f;
                float swingDirBonus = thighSwingRate >= -0.01f ? Mathf.Clamp(thighSwingRate * 12f, 0f, 3.0f) : -6.0f;
                // Strike height condition: ball contact occurs near ground/ball level before the foot rises to follow-through apex
                float footLiftAboveGround = kickFootPos[i].y - minGroundY;
                float strikeHeightBonus = footLiftAboveGround <= 0.34f ? 1.5f : Mathf.Clamp((0.34f - footLiftAboveGround) * 12f, -6.0f, 0f);

                float score = v + planeBonus + fwdVelBonus + extBonus + swingDirBonus + strikeHeightBonus;
                if (score > highestKickScore)
                {
                    highestKickScore = score;
                    contactFrame = i;
                }
            }

            if (contactFrame < 0)
            {
                contactFrame = Mathf.Clamp(count / 2, 2, count - 2);
            }

            // Step 4: Find The Preparation Stage (3-Criteria Wind-Up Model)
            // Evaluates Preparation using 3 combined biomechanical criteria:
            //   1. Kicking Leg Backswing & Deep Knee Flexion (thigh extends behind hips + knee bends deeply to cock the foot)
            //   2. Plant Foot Anchoring / Ground Contact (support foot steps down and stabilizes beside the ball)
            //   3. Counter-Balance Arm Extension & Trunk Rotation (non-kicking side arm opens out for balance)
            int prepWindowFrames = Mathf.RoundToInt(fps * 1.0f);
            int prepSearchLimit = Mathf.Max(0, contactFrame - prepWindowFrames);

            int prepKeyFrame = contactFrame;
            float bestPrepScore = -1000f;

            for (int i = contactFrame; i >= prepSearchLimit; i--)
            {
                float kAngle = kickKneeAngle[i];
                Vector3 toFoot = kickFootPos[i] - kickHipPos[i];
                float footZ = KickMath.Dot(toFoot, hipFwd[i]);

                // Criterion 1: Kicking leg backswing & deep knee flexion (180 - interior knee angle, posterior footZ < 0, posterior thigh)
                float angleFlex = (180f - kAngle);
                float backswingScore = angleFlex * 1.15f - (footZ * 65f) - (kickThighFwd[i] * 35f);

                // Criterion 2: Plant foot anchoring & ground contact (low plant foot speed + close to ground)
                float plantLift = Mathf.Max(0f, plantFootPos[i].y - minGroundY);
                float plantAnchorBonus = Mathf.Clamp01(1f - (plantSpeed[i] / 1.8f)) * 12f
                                       + Mathf.Clamp01(1f - (plantLift / 0.16f)) * 8f;

                // Criterion 3: Counter-balance arm extension (non-kicking arm abduction) & trunk counter-rotation
                float armBalanceBonus = Mathf.Clamp(balanceArmAbduction[i] * 0.20f, 0f, 12f)
                                      + Mathf.Clamp(trunkTwistDeg[i] * 0.25f, 0f, 8f);

                float totalPrepScore = backswingScore + plantAnchorBonus + armBalanceBonus;

                if (totalPrepScore > bestPrepScore)
                {
                    bestPrepScore = totalPrepScore;
                    prepKeyFrame = i;
                }
            }

            if (prepKeyFrame >= contactFrame)
            {
                prepKeyFrame = Mathf.Max(0, contactFrame - 6);
            }

            // Identify prepStartFrame: the transition where the Run ends and the Kick Preparation (plant + wind-up) begins.
            // Scan backward from prepKeyFrame to find where the kicking leg began cocking backward into wind-up
            // and the support (plant) foot began planting on the ground.
            int plantLeadFrames = Mathf.RoundToInt(fps * 0.55f);
            int plantSearchLimit = Mathf.Max(0, prepKeyFrame - plantLeadFrames);
            int minPrepLead = Mathf.RoundToInt(fps * 0.22f);
            int minContactLead = Mathf.RoundToInt(fps * 0.45f);
            int prepStartFrame = Mathf.Max(0, Mathf.Min(prepKeyFrame - minPrepLead, contactFrame - minContactLead));

            for (int i = prepKeyFrame; i > plantSearchLimit; i--)
            {
                float curFlex = 180f - kickKneeAngle[i];
                float prevFlex = 180f - kickKneeAngle[i - 1];
                // Detect where the kicking thigh crossed behind the plant thigh or started its wind-up knee bend
                bool thighCrossedBack = kickThighFwd[i] <= plantThighFwd[i] && kickThighFwd[i - 1] > plantThighFwd[i - 1];
                bool windupFlexStarted = (curFlex < 28f && curFlex <= prevFlex) && (i <= prepKeyFrame - 8);
                if (thighCrossedBack || windupFlexStarted)
                {
                    int candidate = Mathf.Max(0, i - Mathf.RoundToInt(fps * 0.12f));
                    prepStartFrame = Mathf.Min(prepStartFrame, candidate);
                    break;
                }
            }

            // Also walk backward if the plant foot was already decelerating/anchoring or unilateral kick motion had started
            while (prepStartFrame > plantSearchLimit &&
                   ((plantSpeed[prepStartFrame] < 0.85f && kickSpeed[prepStartFrame] > plantSpeed[prepStartFrame] * 1.35f) ||
                    (kickThighFwd[prepStartFrame] < plantThighFwd[prepStartFrame] - 0.08f)))
            {
                prepStartFrame--;
            }

            // Preparation ends right before Ball Contact strike (contiguous transition into impact)
            int prepEndFrame = Mathf.Max(prepKeyFrame, contactFrame - 1);

            // Step 5: Detect Running Gait & Find The Run Stage (Strictly Excluding the Kick)
            // Evaluates what is considered a Run using 3 combined biomechanical criteria:
            //   1. Leg Swing & Knee Flexion Cycles (alternating bilateral left/right thigh swing & active knee bend)
            //   2. Arm Swing + Leg Drive Synchronization (contra-lateral coupling: Left Arm + Right Leg, Right Arm + Left Leg)
            //   3. Forward Hip / Pelvis Translation Speed (exceeding threshold >= 1.15 m/s)
            // And strictly stops the Run as soon as the Kick preparation (plant + wind-up + strike + follow-through) begins.
            const float RUN_SPEED_THRESHOLD = 1.15f; // m/s (> 4.1 km/h distinguishes running/jogging from walking)
            float[] rawRunScore = new float[count];
            float[] smoothRunScore = new float[count];
            float[] frameContraSync = new float[count];
            float[] frameKneeFlexBend = new float[count];

            // Determine whether the clip contains a genuine kick (wind-up + unilateral strike / high forward follow-through),
            // as opposed to pure symmetric cyclic running where both legs alternate at similar peak speeds and only lift behind the hip.
            float maxFollowFootRelY = -10f;
            float maxFootHeightDiff = 0f;
            int followCheckEnd = Mathf.Min(count - 1, contactFrame + Mathf.RoundToInt(fps * 1.2f));
            for (int i = contactFrame; i <= followCheckEnd; i++)
            {
                // Follow-through lift must occur with the kicking thigh swung forward in front of the hip (not rear heel recovery)
                if (kickThighFwd[i] > 0.18f)
                {
                    float relY = kickFootPos[i].y - kickHipPos[i].y;
                    if (relY > maxFollowFootRelY) maxFollowFootRelY = relY;
                    float hDiff = kickFootPos[i].y - plantFootPos[i].y;
                    if (hDiff > maxFootHeightDiff) maxFootHeightDiff = hDiff;
                }
            }
            int halfStrideWindow = Mathf.Clamp(Mathf.RoundToInt(fps * 0.22f), 6, 16);
            float maxPlantSpeedNearStrike = 0f;
            int strikeWin0 = Mathf.Max(0, contactFrame - halfStrideWindow);
            int strikeWin1 = Mathf.Min(count - 1, contactFrame + halfStrideWindow);
            for (int i = strikeWin0; i <= strikeWin1; i++)
            {
                if (plantSpeed[i] > maxPlantSpeedNearStrike) maxPlantSpeedNearStrike = plantSpeed[i];
            }
            bool isUnilateralStrike = (kickSpeed[contactFrame] > maxPlantSpeedNearStrike * 1.25f) || (maxFootHeightDiff >= 0.14f);
            float prepWindupBend = 180f - kickKneeAngle[prepKeyFrame];

            // Pre-contact strike mechanics: verify acceleration into impact, forward spatial sweep,
            // positive forward velocity, and ground/ball-level strike height so post-kick follow-through
            // or slow walking steps are not mistaken for a kick strike.
            float minPreContactSpeed = kickSpeed[contactFrame];
            int preScanEnd = Mathf.Max(prepSearchLimit, contactFrame - 2);
            for (int i = prepSearchLimit; i <= preScanEnd; i++)
            {
                if (kickSpeed[i] < minPreContactSpeed) minPreContactSpeed = kickSpeed[i];
            }
            float kickZContact = KickMath.Dot(kickFootPos[contactFrame] - kickHipPos[contactFrame], hipFwd[contactFrame]);
            float kickZPrep = KickMath.Dot(kickFootPos[prepKeyFrame] - kickHipPos[prepKeyFrame], hipFwd[prepKeyFrame]);
            float footForwardSweep = kickZContact - kickZPrep;
            float thighForwardSweep = kickThighFwd[contactFrame] - kickThighFwd[prepKeyFrame];
            float contactFwdVel = kickFootFwdVel[contactFrame];
            float contactFootHeightPre = kickFootPos[contactFrame].y - minGroundY;

            bool hasPreContactWindow = (contactFrame - prepKeyFrame) >= Mathf.Max(2, Mathf.RoundToInt(fps * 0.03f));
            bool hasStrikeAcceleration = hasPreContactWindow &&
                (kickSpeed[contactFrame] >= minPreContactSpeed * 1.35f) &&
                ((kickSpeed[contactFrame] - minPreContactSpeed) >= 0.85f);
            bool hasForwardStrikeSweep = (footForwardSweep >= 0.12f) || (thighForwardSweep >= 0.12f);
            bool hasForwardStrikeVelocity = (contactFwdVel >= 1.2f) && (contactFwdVel >= kickSpeed[contactFrame] * 0.40f);
            bool hasReasonableStrikeHeight = (contactFootHeightPre <= 0.65f) || (kickSpeed[contactFrame] >= 4.0f);

            bool hasValidKickMechanics = isUnilateralStrike && hasStrikeAcceleration && hasForwardStrikeSweep && hasForwardStrikeVelocity && hasReasonableStrikeHeight;

            bool hasDistinctBallisticKick = hasValidKickMechanics && (
                (kickSpeed[contactFrame] >= 3.0f && kickSpeed[contactFrame] > plantSpeed[contactFrame] * 1.25f) ||
                (kickSpeed[contactFrame] >= 2.2f && (maxFootHeightDiff >= 0.18f || maxFollowFootRelY > -0.62f) && prepWindupBend >= 28f) ||
                (kickSpeed[contactFrame] >= 2.5f && prepWindupBend >= 32f && kickSpeed[contactFrame] > plantSpeed[contactFrame] * 1.40f));

            // Hard cutoff: when a kick is present, the Run cannot extend into or past prepStartFrame
            int runSearchEnd = hasDistinctBallisticKick ? Mathf.Max(0, prepStartFrame - 2) : (count - 1);

            for (int i = 0; i <= runSearchEnd; i++)
            {
                // Kick / Follow-Through Posture Rejection Gate:
                // Reject frames where the forward-swinging leg's foot is kicked high into the air,
                // or the pelvis/torso is tilted back for a high kick (while allowing normal rear-leg heel lift during running)
                float rFootRelHipY = rFoot[i].y - rHip[i].y;
                float lFootRelHipY = lFoot[i].y - lHip[i].y;
                float rMinusLFootY = rFoot[i].y - lFoot[i].y;
                bool isHighKickPosture =
                    (rFootRelHipY > -0.52f && rThighFwd[i] > 0.30f) ||
                    (lFootRelHipY > -0.52f && lThighFwd[i] > 0.30f) ||
                    (rMinusLFootY > 0.20f && rThighFwd[i] > 0.32f) ||
                    (-rMinusLFootY > 0.20f && lThighFwd[i] > 0.32f) ||
                    (Mathf.Max(rThighFwd[i], lThighFwd[i]) > 0.62f) ||
                    (pelvisTiltUp[i] < 0.87f);

                if (isHighKickPosture)
                {
                    rawRunScore[i] = 0f;
                    continue;
                }

                // Criterion 1: Bilateral Leg Swing & Knee Flexion Cycles
                float maxFootSpd = Mathf.Max(rFootSpeed[i], lFootSpeed[i]);
                float rBend = Mathf.Clamp(180f - rKneeAngle[i], 0f, 130f);
                float lBend = Mathf.Clamp(180f - lKneeAngle[i], 0f, 130f);
                float activeKneeBend = Mathf.Max(rBend, lBend);
                frameKneeFlexBend[i] = activeKneeBend;

                float legPhaseDiff = rThighFwd[i] - lThighFwd[i];
                float footFwdSep = KickMath.Dot(rFoot[i] - lFoot[i], hipFwd[i]);
                float legSeparation = Mathf.Max(Mathf.Abs(legPhaseDiff), Mathf.Abs(footFwdSep));

                // Verify bilateral alternation AND bilateral speed balance within the local stride window:
                // Both Left and Right legs must take turns leading and moving, preventing a unilateral plant+kick
                // from being mistaken for a run.
                int w0 = Mathf.Max(0, i - halfStrideWindow);
                int w1 = Mathf.Min(runSearchEnd, i + halfStrideWindow);
                bool sawRightLead = false;
                bool sawLeftLead = false;
                float maxRSpdInWin = 0f;
                float maxLSpdInWin = 0f;
                for (int w = w0; w <= w1; w++)
                {
                    float diffW = rThighFwd[w] - lThighFwd[w];
                    float spdDiffW = rFootSpeed[w] - lFootSpeed[w];
                    if (diffW > 0.05f || spdDiffW > 0.25f) sawRightLead = true;
                    if (diffW < -0.05f || spdDiffW < -0.25f) sawLeftLead = true;
                    if (rFootSpeed[w] > maxRSpdInWin) maxRSpdInWin = rFootSpeed[w];
                    if (lFootSpeed[w] > maxLSpdInWin) maxLSpdInWin = lFootSpeed[w];
                }
                float bilateralBalance = (maxRSpdInWin > 0.1f && maxLSpdInWin > 0.1f)
                    ? (Mathf.Min(maxRSpdInWin, maxLSpdInWin) / Mathf.Max(maxRSpdInWin, maxLSpdInWin))
                    : 0f;
                bool hasBilateralAlternation = sawRightLead && sawLeftLead && (bilateralBalance >= 0.35f);

                float legSwingScore = 0f;
                if (hasBilateralAlternation)
                {
                    float bilateralFootSpd = Mathf.Sqrt(maxRSpdInWin * maxLSpdInWin);
                    if (bilateralFootSpd >= 0.9f) legSwingScore += Mathf.Clamp01((bilateralFootSpd - 0.65f) / 2.0f) * 0.50f;
                    if (activeKneeBend >= 16f) legSwingScore += Mathf.Clamp01((activeKneeBend - 12f) / 45f) * 0.35f;
                    if (legSeparation >= 0.08f) legSwingScore += Mathf.Clamp01(legSeparation / 0.35f) * 0.15f;
                }

                // Criterion 2: Contra-Lateral Arm Swing + Leg Drive Synchronization
                // Positive when Right Leg forward (legPhaseDiff > 0) matches Left Arm forward (armPhaseDiff > 0) and vice versa
                float armPhaseDiff = lArmFwd[i] - rArmFwd[i];
                float contraSync = 0f;
                if (hasArmAnimation)
                {
                    float phaseProduct = legPhaseDiff * armPhaseDiff;
                    if (phaseProduct > 0.001f)
                    {
                        contraSync = Mathf.Clamp01(Mathf.Sqrt(phaseProduct) / 0.22f);
                    }
                    else if (Mathf.Abs(armPhaseDiff) > 0.05f && phaseProduct < -0.002f)
                    {
                        contraSync = -0.25f; // Ipsilateral (non-running) arm-leg movement penalty
                    }
                }
                frameContraSync[i] = Mathf.Clamp01(contraSync);

                // Criterion 3: Forward Hip / Pelvis Translation Speed
                float fwdSpd = Mathf.Max(hipFwdSpeed[i], hipHorizSpeed[i] * 0.9f);
                float hipSpeedScore = fwdSpd >= RUN_SPEED_THRESHOLD
                    ? Mathf.Clamp01(0.65f + (fwdSpd - RUN_SPEED_THRESHOLD) * 0.35f)
                    : Mathf.Clamp01((fwdSpd - 0.45f) / (RUN_SPEED_THRESHOLD - 0.45f)) * 0.45f;

                // Combined multi-modal run activity score for frame i
                float combined = (hipSpeedScore * 0.55f) + (legSwingScore * 0.45f) + (Mathf.Max(0f, contraSync) * 0.25f);
                if (fwdSpd >= RUN_SPEED_THRESHOLD)
                {
                    combined = Mathf.Max(combined, 0.65f);
                }
                else if (hasBilateralAlternation && legSwingScore >= 0.58f && (contraSync >= 0.18f || !hasArmAnimation))
                {
                    // Supports running in place / constrained capture volume with active bilateral leg+knee cycles & arm sync
                    combined = Mathf.Max(combined, 0.60f);
                }
                rawRunScore[i] = combined;
            }

            // Smooth run score across a short stride window (+/- 3 frames) without bleeding past runSearchEnd
            int smoothRadius = Mathf.Clamp(Mathf.RoundToInt(fps * 0.05f), 2, 4);
            for (int i = 0; i <= runSearchEnd; i++)
            {
                float sum = 0f;
                int c = 0;
                int s0 = Mathf.Max(0, i - smoothRadius);
                int s1 = Mathf.Min(runSearchEnd, i + smoothRadius);
                for (int j = s0; j <= s1; j++)
                {
                    sum += rawRunScore[j];
                    c++;
                }
                smoothRunScore[i] = c > 0 ? (sum / c) : rawRunScore[i];
            }

            // Identify primary contiguous Run segment [runWindowStart .. runWindowEnd] strictly before the kick
            const float ACTIVE_RUN_SCORE_THRESHOLD = 0.52f;
            int runWindowStart = -1;
            int runWindowEnd = -1;
            int bestSegStart = -1;
            int bestSegEnd = -1;
            int curSegStart = -1;

            for (int i = 0; i <= runSearchEnd; i++)
            {
                if (smoothRunScore[i] >= ACTIVE_RUN_SCORE_THRESHOLD || hipFwdSpeed[i] >= RUN_SPEED_THRESHOLD)
                {
                    if (curSegStart < 0) curSegStart = i;
                    int segLen = i - curSegStart + 1;
                    int bestLen = bestSegStart >= 0 ? (bestSegEnd - bestSegStart + 1) : 0;
                    if (segLen > bestLen)
                    {
                        bestSegStart = curSegStart;
                        bestSegEnd = i;
                    }
                }
                else
                {
                    curSegStart = -1;
                }
            }

            runWindowStart = bestSegStart;
            runWindowEnd = bestSegEnd;

            // Trim the end of the run window so it stops strictly at the last genuine running frame before kick preparation
            if (runWindowEnd >= 0)
            {
                while (runWindowEnd > runWindowStart && rawRunScore[runWindowEnd] < ACTIVE_RUN_SCORE_THRESHOLD && hipFwdSpeed[runWindowEnd] < RUN_SPEED_THRESHOLD)
                {
                    runWindowEnd--;
                }
            }

            float peakFwdSpd = 0f;
            int peakFwdSpdFrame = -1;
            int speedScanStart = runWindowStart >= 0 ? runWindowStart : 0;
            int speedScanEnd = runWindowEnd >= 0 ? runWindowEnd : runSearchEnd;
            for (int i = speedScanStart; i <= speedScanEnd; i++)
            {
                float effectiveSpd = Mathf.Max(hipFwdSpeed[i], hipHorizSpeed[i] * 0.9f);
                if (effectiveSpd < RUN_SPEED_THRESHOLD && smoothRunScore[i] >= ACTIVE_RUN_SCORE_THRESHOLD)
                {
                    // Estimate equivalent stride speed from bilateral foot swing velocity when running in place
                    float bilateralSpd = Mathf.Sqrt(Mathf.Max(0.1f, rFootSpeed[i]) * Mathf.Max(0.1f, lFootSpeed[i])) * 0.85f;
                    effectiveSpd = Mathf.Max(effectiveSpd, bilateralSpd);
                }
                if (effectiveSpd > peakFwdSpd)
                {
                    peakFwdSpd = effectiveSpd;
                    peakFwdSpdFrame = i;
                }
            }

            // Determine final Run start and end frames (never extending into prepStartFrame)
            int runUpStart = runWindowStart >= 0 ? Mathf.Max(0, runWindowStart - 2) : 0;
            int runUpEnd = runWindowEnd >= 0 ? Mathf.Min(runSearchEnd, runWindowEnd) : runSearchEnd;
            if (runWindowStart < 0)
            {
                for (int i = runSearchEnd; i >= 0; i--)
                {
                    if (hipFwdSpeed[i] < 0.35f)
                    {
                        runUpStart = i;
                        break;
                    }
                }
                runUpEnd = runSearchEnd;
            }

            int runUpKeyFrame = peakFwdSpdFrame >= 0 ? Mathf.Clamp(peakFwdSpdFrame, runUpStart, Mathf.Max(runUpStart, runUpEnd)) : runUpStart;

            // Calculate run cadence, alternating step cycles, knee flexion & contra-lateral arm-leg sync during the run window
            int stepCount = 0;
            float runDistance = 0f;
            float totalRunSpeed = 0f;
            float totalContraSync = 0f;
            float maxRunKneeFlexBend = 0f;
            int runFrameCount = 0;
            int stepDetectStart = runUpStart;
            int stepDetectEnd = Mathf.Max(runUpStart, runUpEnd);

            bool rLegWasLeading = false;
            int lastStepSwitchFrame = -100;
            int minStepIntervalFrames = Mathf.Max(3, Mathf.RoundToInt(fps * 0.12f));

            for (int i = stepDetectStart; i <= stepDetectEnd; i++)
            {
                float frameSpd = Mathf.Max(0f, hipFwdSpeed[i]);
                if (frameSpd < 0.5f && smoothRunScore[i] >= ACTIVE_RUN_SCORE_THRESHOLD)
                {
                    frameSpd = Mathf.Max(rFootSpeed[i], lFootSpeed[i]) * 0.60f;
                }
                totalRunSpeed += frameSpd;
                totalContraSync += frameContraSync[i];
                if (frameKneeFlexBend[i] > maxRunKneeFlexBend) maxRunKneeFlexBend = frameKneeFlexBend[i];
                runFrameCount++;

                if (i > stepDetectStart)
                {
                    runDistance += KickMath.Dist(hipPos[i], hipPos[i - 1]);
                }

                // Count alternating left/right leg step cycles (via foot speed dominance or thigh swing cross-over)
                bool rLeadingNow = (rFootSpeed[i] - lFootSpeed[i]) > 0.15f
                    ? true
                    : ((lFootSpeed[i] - rFootSpeed[i]) > 0.15f ? false : (rThighFwd[i] >= lThighFwd[i]));

                if (i > stepDetectStart && rLeadingNow != rLegWasLeading &&
                    (i - lastStepSwitchFrame) >= minStepIntervalFrames &&
                    (Mathf.Max(rFootSpeed[i], lFootSpeed[i]) > 1.05f || Mathf.Abs(rThighFwd[i] - lThighFwd[i]) > 0.12f))
                {
                    stepCount++;
                    lastStepSwitchFrame = i;
                    rLegWasLeading = rLeadingNow;
                }
                else if (i == stepDetectStart)
                {
                    rLegWasLeading = rLeadingNow;
                }
            }

            float avgRunSpeed = runFrameCount > 0 ? (totalRunSpeed / runFrameCount) : 0f;
            float avgContraSyncPct = runFrameCount > 0 ? Mathf.Clamp01(totalContraSync / runFrameCount) * 100f : 0f;
            float runDurationSec = (float)Mathf.Max(1, stepDetectEnd - stepDetectStart) / fps;
            float cadenceSpm = runDurationSec > 0.1f ? ((float)stepCount / runDurationSec) * 60f : 0f;

            // A motion segment is considered a genuine Run if:
            // (a) Forward pelvis speed reaches run threshold (>= 1.15 m/s) over a valid window with meaningful displacement, OR
            // (b) Sustained leg swing & knee flexion cycles (stepCount >= 2, active knee bend >= 18 deg) with arm-leg sync or forward drive
            int minRunDurationFrames = Mathf.Max(5, Mathf.RoundToInt(fps * 0.22f));
            bool hasTranslationalRun = (runWindowStart >= 0) &&
                (peakFwdSpd >= RUN_SPEED_THRESHOLD) &&
                ((stepDetectEnd - stepDetectStart) >= minRunDurationFrames) &&
                (runDistance >= 0.30f || stepCount >= 1) &&
                (hasDistinctBallisticKick || peakFwdSpd >= 1.55f || (stepCount >= 2 && maxRunKneeFlexBend >= 18f));
            bool hasCyclicGaitRun = (runWindowStart >= 0) &&
                (stepCount >= 2) &&
                ((stepDetectEnd - stepDetectStart) >= minRunDurationFrames) &&
                (maxRunKneeFlexBend >= 18f) &&
                (avgContraSyncPct >= 15f || !hasArmAnimation || avgRunSpeed >= 1.05f);
            bool isGenuineRun = hasTranslationalRun || hasCyclicGaitRun;

            // Step 6: Find The Follow-Through Stage
            int followStart = Mathf.Min(count - 1, contactFrame + 1);
            int followWindow = Mathf.RoundToInt(fps * 2.0f);
            int followSearchEnd = Mathf.Min(count - 1, contactFrame + followWindow);

            int followKeyFrame = followStart;
            float maxFollowScore = -1000f;
            float apexHeight = 0f;

            for (int i = followStart; i <= followSearchEnd; i++)
            {
                float footHeight = kickFootPos[i].y - minGroundY;
                Vector3 toFoot = kickFootPos[i] - hipPos[i];
                float fwdExt = KickMath.Dot(toFoot, hipFwd[i]);

                float followScore = (footHeight * 2.0f) + fwdExt;
                if (followScore > maxFollowScore)
                {
                    maxFollowScore = followScore;
                    followKeyFrame = i;
                    apexHeight = footHeight;
                }
            }

            int followEndFrame = followKeyFrame;
            for (int i = followKeyFrame; i < count; i++)
            {
                if (kickSpeed[i] < 1.0f || i == count - 1)
                {
                    followEndFrame = i;
                    break;
                }
            }

            // Monotonic ordering clamp for the 4 kick stages
            int rawRunPeakFrame = Mathf.Clamp(runUpKeyFrame, runUpStart, Mathf.Max(runUpStart, stepDetectEnd));
            if (runUpKeyFrame >= prepKeyFrame) runUpKeyFrame = Mathf.Max(0, prepKeyFrame - 10);
            if (prepKeyFrame >= contactFrame) prepKeyFrame = Mathf.Max(runUpKeyFrame + 1, contactFrame - 5);
            if (followKeyFrame <= contactFrame + 8) followKeyFrame = Mathf.Min(count - 1, contactFrame + Mathf.Max(12, Mathf.RoundToInt(fps * 0.35f)));
            if (followEndFrame < followKeyFrame) followEndFrame = Mathf.Min(count - 1, followKeyFrame + Mathf.Max(15, Mathf.RoundToInt(fps * 0.35f)));

            int finalRunEndFrame = hasDistinctBallisticKick ? Mathf.Min(stepDetectEnd, prepStartFrame) : stepDetectEnd;
            if (finalRunEndFrame < runUpStart) finalRunEndFrame = stepDetectEnd;
            int finalRunPeakFrame = Mathf.Clamp(hasDistinctBallisticKick ? runUpKeyFrame : rawRunPeakFrame, runUpStart, Mathf.Max(runUpStart, finalRunEndFrame));

            // Contiguous transition: when both a Run and a Kick Preparation are present,
            // Preparation begins right as the Run ends (plant step) and ends right before Ball Contact strike
            if (isGenuineRun && hasDistinctBallisticKick)
            {
                prepStartFrame = finalRunEndFrame;
            }
            prepStartFrame = Mathf.Clamp(prepStartFrame, 0, Mathf.Max(0, prepKeyFrame));
            prepEndFrame = Mathf.Clamp(Mathf.Max(prepKeyFrame, contactFrame - 1), prepStartFrame, Mathf.Max(prepStartFrame, count - 1));

            // Step 3b: Determine Kick Phase Boundaries (Strike through impact and forward extension)
            // Biomechanically, after contactFrame, the striking foot drives forward through the ball,
            // completing knee extension and forward reach before ascending into the vertical follow-through arc.
            int minKickLeadOut = Mathf.Max(6, Mathf.RoundToInt(fps * 0.16f)); // At least ~160ms (approx 10 frames @ 60fps)
            int maxKickLeadOut = Mathf.Max(minKickLeadOut + 2, Mathf.RoundToInt(fps * 0.35f)); // Up to ~350ms (approx 21 frames @ 60fps)

            int kickEndScanLimit = Mathf.Min(count - 1, contactFrame + maxKickLeadOut);
            if (followKeyFrame > contactFrame + minKickLeadOut)
            {
                kickEndScanLimit = Mathf.Min(kickEndScanLimit, followKeyFrame);
            }

            int kickEndCandidate = Mathf.Min(count - 1, contactFrame + minKickLeadOut);
            float maxForwardReach = -1000f;
            float contactFootHeight = kickFootPos[contactFrame].y - minGroundY;

            for (int i = contactFrame; i <= kickEndScanLimit; i++)
            {
                Vector3 toFoot = kickFootPos[i] - hipPos[i];
                float fwd = KickMath.Dot(toFoot, hipFwd[i]);
                float lift = kickFootPos[i].y - minGroundY;

                if (fwd > maxForwardReach)
                {
                    maxForwardReach = fwd;
                    kickEndCandidate = i;
                }

                // If foot has finished driving forward through the ball and is now rising
                // rapidly into the high follow-through arc (> 0.28m above contact level),
                // the forward kick strike phase has concluded.
                if (i >= contactFrame + minKickLeadOut && (fwd < maxForwardReach - 0.04f || lift > contactFootHeight + 0.28f))
                {
                    break;
                }
            }

            int finalKickEndFrame = Mathf.Clamp(
                kickEndCandidate,
                Mathf.Min(count - 1, contactFrame + minKickLeadOut),
                Mathf.Max(contactFrame + minKickLeadOut, kickEndScanLimit)
            );

            if (followKeyFrame < finalKickEndFrame) followKeyFrame = Mathf.Min(count - 1, finalKickEndFrame + 4);

            // Step 6b: Determine Follow-Through Boundaries and Ground Landing Recovery
            int followStartFrame = finalKickEndFrame;
            int minFollowLeadOut = Mathf.Max(6, Mathf.RoundToInt(fps * 0.15f));
            int maxFollowScan = Mathf.Min(count - 1, followKeyFrame + Mathf.RoundToInt(fps * 0.70f));
            int followEndCandidate = followKeyFrame;

            for (int i = followKeyFrame; i <= maxFollowScan; i++)
            {
                float lift = kickFootPos[i].y - minGroundY;
                float spd = kickSpeed[i];
                followEndCandidate = i;

                if (i >= followKeyFrame + minFollowLeadOut)
                {
                    if (lift <= Mathf.Max(0.18f, contactFootHeight + 0.08f) || spd < 0.85f || i == maxFollowScan)
                    {
                        break;
                    }
                }
            }

            followEndFrame = Mathf.Clamp(
                Mathf.Max(followEndCandidate, followKeyFrame + minFollowLeadOut),
                followKeyFrame,
                count - 1
            );

            // Step 7: Calculate Biomechanical Metrics
            float avgApproach = 0f;
            int runSamples = 0;
            for (int i = runUpStart; i <= finalRunEndFrame; i++)
            {
                avgApproach += Mathf.Max(0f, hipFwdSpeed[i]);
                runSamples++;
            }
            float approachSpeed = runSamples > 0 ? (avgApproach / runSamples) : 0f;

            float prepKneeFlex = kickKneeAngle[prepKeyFrame];
            float prepFlexionBend = Mathf.Clamp(180f - prepKneeFlex, 0f, 150f);
            Vector3 prepHip = kickHipPos[prepKeyFrame];
            Vector3 prepKnee = kickKneePos[prepKeyFrame];
            Vector3 thighDir = KickMath.Norm(new Vector3(prepKnee.x - prepHip.x, prepKnee.y - prepHip.y, prepKnee.z - prepHip.z));
            float prepHipExt = KickMath.Angle(hipFwd[prepKeyFrame], new Vector3(-thighDir.x, -thighDir.y, -thighDir.z));

            float plantMotion = 0f;
            int plantSamples = 0;
            float maxBalanceArmAbd = 0f;
            float maxTrunkCounterRot = 0f;
            for (int i = prepStartFrame; i <= prepEndFrame; i++)
            {
                if (i >= prepKeyFrame)
                {
                    plantMotion += plantSpeed[i];
                    plantSamples++;
                }
                if (balanceArmAbduction[i] > maxBalanceArmAbd) maxBalanceArmAbd = balanceArmAbduction[i];
                if (trunkTwistDeg[i] > maxTrunkCounterRot) maxTrunkCounterRot = trunkTwistDeg[i];
            }
            if (plantSamples == 0)
            {
                plantMotion = plantSpeed[prepKeyFrame];
                plantSamples = 1;
            }
            float avgPlantSpd = plantMotion / plantSamples;
            float plantStability = Mathf.Clamp01(1f - (avgPlantSpd / 2.0f)) * 100f;

            float contactSpeed = kickSpeed[contactFrame];
            float contactKnee = kickKneeAngle[contactFrame];
            float kneeAngVel = 0f;
            if (contactFrame > 0 && contactFrame < count - 1)
            {
                float dAngle = (kickKneeAngle[contactFrame + 1] - kickKneeAngle[contactFrame - 1]);
                float dTime = 2f / fps;
                kneeAngVel = Mathf.Abs(dAngle / dTime);
            }

            // Determine whether a genuine Kick (Ball Contact / Strike) phase is present in the clip:
            // 1. Valid pre-contact acceleration, forward sweep, and forward strike velocity
            // 2. Unilateral strike dominance over plant leg
            // 3. High foot speed reaching strike impact or explosive knee snap angular velocity
            bool isKickDetected = hasDistinctBallisticKick ||
                (hasValidKickMechanics && contactSpeed >= 2.2f &&
                 (contactSpeed > plantSpeed[contactFrame] * 1.40f || kneeAngVel >= 180f) &&
                 (prepFlexionBend >= 25f || maxFootHeightDiff >= 0.18f));

            // Determine whether a genuine Preparation (Wind-Up) phase is present in the clip:
            // Requires a genuine kick strike, a pre-contact wind-up window, knee flexion, plant stability, and backswing sweep
            bool isPrepDetected = isKickDetected &&
                hasPreContactWindow &&
                (prepFlexionBend >= 22f) &&
                (plantStability >= 40f) &&
                (footForwardSweep >= 0.10f || thighForwardSweep >= 0.08f || prepFlexionBend >= 30f);

            float torsoRot = 0f;
            if (followKeyFrame < count && contactFrame < count)
            {
                torsoRot = KickMath.SignedAngle(hipFwd[contactFrame], hipFwd[followKeyFrame], Vector3.up);
            }

            // Populate Stage 1: The Run-Up / The Run
            string syncNote = hasArmAnimation ? $", {avgContraSyncPct:F0}% arm-leg sync" : "";
            string runDesc = isGenuineRun
                ? $"Run detected: {peakFwdSpd:F1} m/s ({peakFwdSpd * 3.6f:F1} km/h) peak, {cadenceSpm:F0} spm ({stepCount} steps), {maxRunKneeFlexBend:F0}° knee flex{syncNote}"
                : $"Approach phase: {approachSpeed:F1} m/s ({approachSpeed * 3.6f:F1} km/h) forward pelvic drive";

            result.runUp = new StageMetrics
            {
                stage = KickStage.RunUp,
                stageName = isGenuineRun ? "Run" : "The Run-Up",
                stageTypeString = KeyPoseStageType.RunUp.ToString(),
                startFrame = runUpStart,
                keyFrame = runUpKeyFrame,
                endFrame = finalRunEndFrame,
                startTime = (float)runUpStart / fps,
                keyTime = (float)runUpKeyFrame / fps,
                endTime = (float)finalRunEndFrame / fps,
                durationSeconds = (float)Mathf.Max(0, finalRunEndFrame - runUpStart) / fps,
                approachSpeedMs = approachSpeed,
                approachSpeedKmh = approachSpeed * 3.6f,
                peakRunningSpeedMs = peakFwdSpd,
                peakRunningSpeedKmh = peakFwdSpd * 3.6f,
                runningCadenceSpm = cadenceSpm,
                runningDistanceMeters = runDistance,
                runningStepCount = stepCount,
                hasRunningGait = isGenuineRun,
                description = runDesc
            };

            // Set run gait summary in result
            result.isRunDetected = isGenuineRun;
            result.runStartFrame = runUpStart;
            result.runPeakFrame = finalRunPeakFrame;
            result.runEndFrame = finalRunEndFrame;
            result.runPeakSpeedMs = peakFwdSpd;
            result.runAvgSpeedMs = avgRunSpeed;
            result.runDistanceMeters = runDistance;
            result.runCadenceSpm = cadenceSpm;
            result.runStepCount = stepCount;
            result.runArmLegSyncScore = avgContraSyncPct;
            result.runKneeCycleFlexionDeg = maxRunKneeFlexBend;

            // Populate Stage 2: The Preparation (Wind-Up)
            string armBalanceNote = maxBalanceArmAbd > 5f ? $", {maxBalanceArmAbd:F0}° balance arm" : "";
            string prepDesc = $"Preparation: {prepFlexionBend:F0}° knee flex ({prepKneeFlex:F0}° angle), {prepHipExt:F0}° hip ext, {plantStability:F0}% plant anchor{armBalanceNote}";

            result.preparation = new StageMetrics
            {
                stage = KickStage.Preparation,
                stageName = "The Preparation",
                stageTypeString = KeyPoseStageType.WindUp.ToString(),
                startFrame = prepStartFrame,
                keyFrame = prepKeyFrame,
                endFrame = prepEndFrame,
                startTime = (float)prepStartFrame / fps,
                keyTime = (float)prepKeyFrame / fps,
                endTime = (float)prepEndFrame / fps,
                durationSeconds = (float)Mathf.Max(0, prepEndFrame - prepStartFrame) / fps,
                maxKickingKneeFlexionDeg = prepKneeFlex,
                kickingHipExtensionDeg = prepHipExt,
                plantFootStabilityScore = plantStability,
                balanceArmAbductionDeg = maxBalanceArmAbd,
                trunkCounterRotationDeg = maxTrunkCounterRot,
                description = prepDesc
            };

            // Set preparation summary in result
            result.isPreparationDetected = isPrepDetected;
            result.prepStartFrame = prepStartFrame;
            result.prepPeakFrame = prepKeyFrame;
            result.prepEndFrame = prepEndFrame;
            result.prepMaxKneeFlexionBendDeg = prepFlexionBend;
            result.prepMinInteriorKneeAngleDeg = prepKneeFlex;
            result.prepHipExtensionDeg = prepHipExt;
            result.prepPlantStabilityScore = plantStability;
            result.prepBalanceArmAbductionDeg = maxBalanceArmAbd;
            result.prepTrunkCounterRotationDeg = maxTrunkCounterRot;

            // Populate Stage 3: Ball Contact / Kick
            int kickStartFrame = prepEndFrame;
            int kickImpactFrame = contactFrame;
            int kickEndFrame = finalKickEndFrame;

            result.ballContact = new StageMetrics
            {
                stage = KickStage.BallContact,
                stageName = "Ball Contact / Kick",
                stageTypeString = KeyPoseStageType.Impact.ToString(),
                startFrame = kickStartFrame,
                keyFrame = kickImpactFrame,
                endFrame = kickEndFrame,
                startTime = (float)kickStartFrame / fps,
                keyTime = (float)kickImpactFrame / fps,
                endTime = (float)kickEndFrame / fps,
                durationSeconds = (float)(kickEndFrame - kickStartFrame) / fps,
                contactFootVelocityMs = contactSpeed,
                contactFootVelocityKmh = contactSpeed * 3.6f,
                contactKneeAngleDeg = contactKnee,
                kneeAngularVelocityDegPerSec = kneeAngVel,
                description = $"Kick strike: {contactSpeed:F1} m/s ({contactSpeed * 3.6f:F1} km/h), knee angle {contactKnee:F0}°, {kneeAngVel:F0}°/s snap"
            };

            // Set kick summary in result
            result.isKickDetected = isKickDetected;
            result.kickStartFrame = kickStartFrame;
            result.kickImpactFrame = kickImpactFrame;
            result.kickEndFrame = kickEndFrame;
            result.kickContactSpeedMs = contactSpeed;
            result.kickKneeSnapAngVelDegPerSec = kneeAngVel;
            result.kickKneeAngleDeg = contactKnee;

            // Calculate Follow-Through Biomechanical Metrics
            float followEndSpeed = (followEndFrame < count) ? kickSpeed[followEndFrame] : 0f;
            float followDecelScore = contactSpeed > 0.5f ? Mathf.Clamp01((contactSpeed - followEndSpeed) / contactSpeed) * 100f : 0f;
            float followKneeAngle = (followKeyFrame < count) ? kickKneeAngle[followKeyFrame] : 180f;

            // Determine whether a genuine Follow-Through phase is present in the clip:
            // 1. Kick strike was launched (isKickDetected)
            // 2. Kicking foot ascends into a high ballistic arc (apexHeight >= 0.20m or lift > contactFootHeight + 0.08m)
            // 3. Follow-through has measurable contiguous duration
            int minFollowDurationFrames = Mathf.Max(3, Mathf.RoundToInt(fps * 0.05f));
            bool isFollowThroughDetected = isKickDetected &&
                (apexHeight >= 0.20f || apexHeight > contactFootHeight + 0.08f) &&
                (followEndFrame > followStartFrame + minFollowDurationFrames);

            // Populate Stage 4: The Follow-Through
            result.followThrough = new StageMetrics
            {
                stage = KickStage.FollowThrough,
                stageName = "The Follow-Through",
                stageTypeString = KeyPoseStageType.FollowThrough.ToString(),
                startFrame = followStartFrame,
                keyFrame = followKeyFrame,
                endFrame = followEndFrame,
                startTime = (float)followStartFrame / fps,
                keyTime = (float)followKeyFrame / fps,
                endTime = (float)followEndFrame / fps,
                durationSeconds = (float)Mathf.Max(0, followEndFrame - followStartFrame) / fps,
                followThroughApexHeightMeters = apexHeight,
                pelvicRotationDeg = torsoRot,
                description = $"Follow-through: apex height {apexHeight:F2}m, pelvic rotation {Mathf.Abs(torsoRot):F0}°, {followDecelScore:F0}% deceleration"
            };

            // Set follow-through summary in result
            result.isFollowThroughDetected = isFollowThroughDetected;
            result.followStartFrame = followStartFrame;
            result.followApexFrame = followKeyFrame;
            result.followEndFrame = followEndFrame;
            result.followApexHeightMeters = apexHeight;
            result.followPelvicRotationDeg = torsoRot;
            result.followDecelerationScore = followDecelScore;
            result.followKneeAngleDeg = followKneeAngle;

            // Generate KeyPoses list only for genuinely detected stages
            result.keyPoses.Clear();
            if (isGenuineRun) result.keyPoses.Add(result.runUp.ToKeyPoseData(result.keyPoses.Count + 1));
            if (isPrepDetected) result.keyPoses.Add(result.preparation.ToKeyPoseData(result.keyPoses.Count + 1));
            if (isKickDetected) result.keyPoses.Add(result.ballContact.ToKeyPoseData(result.keyPoses.Count + 1));
            if (isFollowThroughDetected) result.keyPoses.Add(result.followThrough.ToKeyPoseData(result.keyPoses.Count + 1));

            bool anyStageDetected = isGenuineRun || isPrepDetected || isKickDetected || isFollowThroughDetected;
            result.success = anyStageDetected;
            result.overallConfidence = anyStageDetected
                ? Mathf.Clamp01((contactSpeed / 6.0f) * 0.5f + (plantStability / 100f) * 0.3f + 0.2f)
                : 0f;

            if (!anyStageDetected)
            {
                result.statusMessage = "No kick motion stages (Run-Up, Preparation, Kick, or Follow-Through) detected in the analyzed clip.";
            }
            else
            {
                string runInfoPrefix = isGenuineRun
                    ? $"Run Detected [{runUpStart}..{finalRunEndFrame}] (Peak {peakFwdSpd:F1} m/s / {peakFwdSpd * 3.6f:F1} km/h, {cadenceSpm:F0} spm) | "
                    : "";
                string prepInfo = isPrepDetected ? $"Preparation F{prepKeyFrame} [{prepStartFrame}..{prepEndFrame}], " : "";
                string kickInfo = isKickDetected ? $"Kick F{contactFrame} [{kickStartFrame}..{kickEndFrame}] ({contactSpeed:F1} m/s), " : "";
                string followInfo = isFollowThroughDetected ? $"Follow-Through F{followKeyFrame} [{followStartFrame}..{followEndFrame}] ({apexHeight:F2}m apex)" : "";
                result.statusMessage = $"{runInfoPrefix}Detected {result.keyPoses.Count}/4 motion stages ({result.identifiedKickingLeg}): " +
                                      $"{prepInfo}{kickInfo}{followInfo}".TrimEnd(' ', ',');
            }

            try
            {
                Debug.Log($"[KickStageDetector] {result.statusMessage}");
            }
            catch
            {
                Console.WriteLine($"[KickStageDetector] {result.statusMessage}");
            }
            return result;
        }

        #endregion

        #region Kinematic Utilities

        public static float ComputeKneeAngle(Vector3 hip, Vector3 knee, Vector3 foot)
        {
            return KickMath.ComputeKneeAngle(hip, knee, foot);
        }

        private static Vector3 ApproximateJointPos(
            Vector3 parentPos,
            Quaternion baseRot,
            HumanBodyBones bone,
            Dictionary<HumanBodyBones, Quaternion> boneRotations,
            float length,
            Vector3 defaultDirection)
        {
            Quaternion rot = baseRot;
            if (boneRotations != null && boneRotations.TryGetValue(bone, out var localRot))
            {
                rot = baseRot * localRot;
            }
            Vector3 rotatedDir = KickMath.Rotate(rot, KickMath.Norm(defaultDirection));
            return new Vector3(
                parentPos.x + rotatedDir.x * length,
                parentPos.y + rotatedDir.y * length,
                parentPos.z + rotatedDir.z * length
            );
        }

        #endregion
    }
}
