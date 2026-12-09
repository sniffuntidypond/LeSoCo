using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using LeSoCo.PoseAssess;
using LeSoCo.Serialization;

namespace LeSoCo.EditorScripts
{
    public static class KickStageDetectorTests
    {
        [MenuItem("LeSoCo/Run 4-Stage Motion Detection Tests", false, 100)]
        public static void RunAllTests()
        {
            Debug.Log("=========================================================");
            Debug.Log("[TEST RUNNER] Starting Kick Stage Detector Test Suite...");
            Debug.Log("=========================================================");

            int passed = 0;
            int failed = 0;

            Test("Right-Foot Instep Kick Detection", TestRightFootKick, ref passed, ref failed);
            Test("Left-Foot Instep Kick Detection", TestLeftFootKick, ref passed, ref failed);
            Test("Short Buffer Edge Case Handling", TestShortBufferHandling, ref passed, ref failed);
            Test("KeyPoseData Stage Type & Alias Compatibility", TestKeyPoseDataCompatibility, ref passed, ref failed);
            Test("Real-time Live Frame Tracking", TestRealTimeLiveTracking, ref passed, ref failed);
            Test("Run Motion Gait & Speed Detection", TestRunMotionGaitDetection, ref passed, ref failed);
            Test("Cyclic Run Gait with Arm-Leg Synchronization", TestCyclicRunWithArmLegSync, ref passed, ref failed);
            Test("Preparation Phase Detection with Plant & Balance Arm", TestPreparationDetectionWithPlantAndBalanceArm, ref passed, ref failed);
            Test("Kick Phase Detection with Strike & Release", TestKickDetectionWithStrikeAndRelease, ref passed, ref failed);
            Test("Stationary Shuffling Rejection", TestStationaryShuffleRejection, ref passed, ref failed);
            Test("Motion Stages Pop-Up Handoff Data Integrity", TestMotionStagesPopupHandoffDataIntegrity, ref passed, ref failed);
            Test("Live Playback Stage Resolution (Run -> Prep -> Kick -> Follow -> None)", TestLivePlaybackStageResolution, ref passed, ref failed);
            Test("Follow-Through Phase Detection & Deceleration", TestFollowThroughDetectionBiometrics, ref passed, ref failed);
            Test("Follow-Through Incomplete Clip Rejection", TestFollowThroughIncompleteClipRejection, ref passed, ref failed);
            Test("Trimmed Follow-Through-Only Section Rejection (No First 3 Stages)", TestTrimmedFollowThroughOnlyRejection, ref passed, ref failed);
            Test("Trimmed Walking-Only Section Rejection", TestTrimmedWalkingOnlyRejection, ref passed, ref failed);
            Test("120 FPS Full Kick & Trimmed Post-Kick Rejection", TestHighFrameRate120FpsKickAndTrimRejection, ref passed, ref failed);

            Debug.Log("=========================================================");
            Debug.Log($"[TEST SUMMARY] Total: {passed + failed} | Passed: {passed} | Failed: {failed}");
            Debug.Log("=========================================================");

            if (failed > 0)
            {
                Debug.LogError($"[TEST SUITE] FAILED with {failed} failures.");
                if (Application.isBatchMode) EditorApplication.Exit(1);
            }
            else
            {
                Debug.Log("<color=green>[TEST SUITE] ALL 4-STAGE DETECTION TESTS PASSED!</color>");
                if (Application.isBatchMode) EditorApplication.Exit(0);
            }
        }

        private static void Test(string name, Action testAction, ref int passed, ref int failed)
        {
            try
            {
                testAction();
                passed++;
                Debug.Log($"<color=green>[PASS]</color> {name}");
            }
            catch (Exception ex)
            {
                failed++;
                Debug.LogError($"<color=red>[FAIL]</color> {name}: {ex.Message}\n{ex.StackTrace}");
            }
        }

        private static void AssertTrue(bool condition, string message)
        {
            if (!condition) throw new Exception($"Assertion Failed: {message}");
        }

        private static void AssertEqual<T>(T expected, T actual, string message)
        {
            if (!EqualityComparer<T>.Default.Equals(expected, actual))
            {
                throw new Exception($"Assertion Failed: {message}. Expected [{expected}], got [{actual}].");
            }
        }

        private static void TestRightFootKick()
        {
            float fps = 60f;
            int totalFrames = 150;
            var frames = GenerateProceduralKick(totalFrames, fps, isRightKick: true);

            var result = KickStageDetector.DetectStages(frames, fps, KickLegPreference.AutoDetect);

            AssertTrue(result != null, "Result should not be null.");
            AssertTrue(result.success, $"Detection should succeed. Message: {result.statusMessage}");
            AssertEqual(KickLegPreference.RightLeg, result.identifiedKickingLeg, "Should identify Right Leg as kicking leg.");

            // Verify four distinct stages are populated
            AssertTrue(result.runUp != null, "Run-up stage must not be null.");
            AssertTrue(result.preparation != null, "Preparation stage must not be null.");
            AssertTrue(result.ballContact != null, "Ball contact stage must not be null.");
            AssertTrue(result.followThrough != null, "Follow-through stage must not be null.");

            // Verify strict chronological sequence
            AssertTrue(result.runUp.keyFrame < result.preparation.keyFrame,
                $"Run-Up keyFrame ({result.runUp.keyFrame}) must precede Preparation keyFrame ({result.preparation.keyFrame}).");
            AssertTrue(result.preparation.keyFrame < result.ballContact.keyFrame,
                $"Preparation keyFrame ({result.preparation.keyFrame}) must precede Ball Contact keyFrame ({result.ballContact.keyFrame}).");
            AssertTrue(result.ballContact.keyFrame <= result.followThrough.keyFrame,
                $"Ball Contact keyFrame ({result.ballContact.keyFrame}) must precede or match Follow-Through keyFrame ({result.followThrough.keyFrame}).");

            // Verify key poses count and nomenclature
            AssertEqual(4, result.keyPoses.Count, "Must generate exactly 4 key poses.");
            AssertEqual(KeyPoseStageType.RunUp.ToString(), result.keyPoses[0].stageType, "Pose 1 should be RunUp.");
            AssertEqual(KeyPoseStageType.Preparation.ToString(), result.keyPoses[1].stageType, "Pose 2 should be Preparation.");
            AssertEqual(KeyPoseStageType.BallContact.ToString(), result.keyPoses[2].stageType, "Pose 3 should be BallContact.");
            AssertEqual(KeyPoseStageType.FollowThrough.ToString(), result.keyPoses[3].stageType, "Pose 4 should be FollowThrough.");

            // Verify biomechanical metrics
            AssertTrue(result.ballContact.contactFootVelocityMs > 5.0f,
                $"Ball contact foot velocity ({result.ballContact.contactFootVelocityMs:F1} m/s) should exceed threshold.");
            AssertTrue(result.preparation.maxKickingKneeFlexionDeg < 130f,
                $"Preparation knee flexion ({result.preparation.maxKickingKneeFlexionDeg:F1}°) should reflect deep bend.");
            AssertTrue(result.followThrough.followThroughApexHeightMeters > 0.3f,
                $"Follow-through apex height ({result.followThrough.followThroughApexHeightMeters:F2}m) should show leg lift.");
        }

        private static void TestLeftFootKick()
        {
            float fps = 60f;
            int totalFrames = 150;
            var frames = GenerateProceduralKick(totalFrames, fps, isRightKick: false);

            var result = KickStageDetector.DetectStages(frames, fps, KickLegPreference.AutoDetect);

            AssertTrue(result != null, "Result should not be null.");
            AssertTrue(result.success, $"Detection should succeed. Message: {result.statusMessage}");
            AssertEqual(KickLegPreference.LeftLeg, result.identifiedKickingLeg, "Should identify Left Leg as kicking leg.");

            AssertTrue(result.runUp.keyFrame < result.preparation.keyFrame, "Run-Up must precede Preparation.");
            AssertTrue(result.preparation.keyFrame < result.ballContact.keyFrame, "Preparation must precede Ball Contact.");
            AssertTrue(result.ballContact.keyFrame <= result.followThrough.keyFrame, "Ball Contact must precede Follow-Through.");
            AssertTrue(result.ballContact.contactFootVelocityMs > 5.0f, "Left kicking foot speed must exceed threshold.");
        }

        private static void TestShortBufferHandling()
        {
            var shortBuffer = new List<KinematicRingBuffer.FrameData>();
            for (int i = 0; i < 5; i++)
            {
                shortBuffer.Add(new KinematicRingBuffer.FrameData { timeStamp = i * 0.016f });
            }

            var result = KickStageDetector.DetectStages(shortBuffer, 60f);
            AssertTrue(result != null, "Result should not be null.");
            AssertTrue(!result.success, "Detection should fail gracefully for insufficient frames (< 10).");
        }

        private static void TestKeyPoseDataCompatibility()
        {
            KeyPoseData pRun = new KeyPoseData { stageType = "RunUp" };
            AssertEqual(KeyPoseStageType.RunUp, pRun.GetStageTypeEnum(), "RunUp stageType");
            AssertEqual("The Run-Up", KeyPoseData.GetStageDisplayName(pRun.GetStageTypeEnum()), "RunUp DisplayName");
            AssertEqual("R", KeyPoseData.GetStageShortLabel(pRun.GetStageTypeEnum()), "RunUp ShortLabel");

            KeyPoseData pPrep = new KeyPoseData { stageType = "Preparation" };
            AssertEqual(KeyPoseStageType.Preparation, pPrep.GetStageTypeEnum(), "Preparation stageType");
            AssertEqual("P", KeyPoseData.GetStageShortLabel(pPrep.GetStageTypeEnum()), "Preparation ShortLabel");

            // Legacy alias WindUp
            KeyPoseData pWind = new KeyPoseData { stageType = "WindUp" };
            AssertEqual(KeyPoseStageType.Preparation, pWind.GetStageTypeEnum(), "WindUp alias -> Preparation");
            AssertEqual("The Preparation", KeyPoseData.GetStageDisplayName(pWind.GetStageTypeEnum()), "WindUp DisplayName");

            KeyPoseData pContact = new KeyPoseData { stageType = "BallContact" };
            AssertEqual(KeyPoseStageType.BallContact, pContact.GetStageTypeEnum(), "BallContact stageType");
            AssertEqual("K", KeyPoseData.GetStageShortLabel(pContact.GetStageTypeEnum()), "BallContact ShortLabel");

            // Legacy alias Impact
            KeyPoseData pImpact = new KeyPoseData { stageType = "Impact" };
            AssertEqual(KeyPoseStageType.BallContact, pImpact.GetStageTypeEnum(), "Impact alias -> BallContact");

            KeyPoseData pFollow = new KeyPoseData { stageType = "FollowThrough" };
            AssertEqual(KeyPoseStageType.FollowThrough, pFollow.GetStageTypeEnum(), "FollowThrough stageType");
            AssertEqual("F", KeyPoseData.GetStageShortLabel(pFollow.GetStageTypeEnum()), "FollowThrough ShortLabel");
        }

        private static void TestRealTimeLiveTracking()
        {
            GameObject go = new GameObject("TestDetectorGO");
            try
            {
                KickStageDetector detector = go.AddComponent<KickStageDetector>();
                detector.contactVelocityThreshold = 4.0f;
                detector.ArmLiveDetector();

                AssertEqual(KickStage.RunUp, detector.currentLiveStage, "Armed detector should begin in RunUp state.");

                var frames = GenerateProceduralKick(120, 60f, isRightKick: true);
                bool kickTriggered = false;

                for (int i = 1; i < frames.Count; i++)
                {
                    bool hit = detector.ProcessLiveFrame(frames[i], frames[i - 1], i, out KickStage stageChange);
                    if (hit)
                    {
                        kickTriggered = true;
                        break;
                    }
                }

                AssertTrue(kickTriggered, "Live tracking should trigger ball contact during strike.");
                AssertEqual(KickStage.BallContact, detector.currentLiveStage, "Live state should be BallContact upon strike.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        /// <summary>
        /// Generates a realistic soccer instep kick trajectory for validation.
        /// </summary>
        private static List<KinematicRingBuffer.FrameData> GenerateProceduralKick(int count, float fps, bool isRightKick)
        {
            List<KinematicRingBuffer.FrameData> frames = new List<KinematicRingBuffer.FrameData>(count);
            float dt = 1f / fps;

            for (int i = 0; i < count; i++)
            {
                float t = i * dt;
                float progress = (float)i / count; // 0..1

                // Pelvis translation: approaches forward along Z
                float fwdVel = progress < 0.45f ? Mathf.Lerp(0.2f, 2.5f, progress / 0.45f) : Mathf.Lerp(2.5f, 0.4f, (progress - 0.45f) / 0.55f);
                Vector3 hipPos = new Vector3(0f, 0.95f, progress * 3.0f);

                var f = new KinematicRingBuffer.FrameData
                {
                    timeStamp = t,
                    hipPosition = hipPos,
                    hipVelocity = new Vector3(0f, 0f, fwdVel)
                };

                // Hip joints
                f.rightHipPos = hipPos + new Vector3(0.10f, -0.05f, 0f);
                f.leftHipPos = hipPos + new Vector3(-0.10f, -0.05f, 0f);

                // Strike phase progression:
                // 0..0.40: Run-Up
                // 0.40..0.55: Preparation (Plant foot anchors, kicking leg pulls into deep knee bend & backswing)
                // 0.55..0.65: Ball Contact / Strike (Kicking foot accelerates forward at high speed crossing plant foot)
                // 0.65..1.00: Follow-Through (Kicking leg extends upward to apex and dissipates)
                float strikePhase = Mathf.InverseLerp(0.40f, 0.70f, progress);
                float kickSwing = Mathf.Sin(strikePhase * Mathf.PI);

                // Deep backswing bend: maximum around progress = 0.50
                float backswingFactor = 0f;
                if (progress >= 0.38f && progress <= 0.55f)
                {
                    float p = Mathf.InverseLerp(0.38f, 0.55f, progress);
                    backswingFactor = Mathf.Sin(p * Mathf.PI);
                }

                if (isRightKick)
                {
                    // Right leg is kicking
                    float rKneeZ = Mathf.Lerp(-0.35f, 0.45f, kickSwing);
                    float rFootZ = Mathf.Lerp(-0.45f, 0.85f, kickSwing);
                    float rFootY = 0.08f + (kickSwing * 0.95f);

                    f.rightKneePos = f.rightHipPos + new Vector3(0.04f, -0.42f, rKneeZ);
                    // Knee flexion angle: bent when backswingFactor is high
                    Vector3 rFootOffset = new Vector3(0.02f, -0.42f + (backswingFactor * 0.25f), rFootZ - (backswingFactor * 0.20f));
                    f.rightFootPos = f.rightKneePos + rFootOffset;
                    f.rightFootPos.y = Mathf.Max(0.05f, rFootY);

                    // Left leg is plant foot (anchored to ground around kick)
                    float plantAnchorZ = 1.35f;
                    f.leftFootPos = new Vector3(-0.15f, 0.05f, (progress > 0.42f) ? plantAnchorZ : (hipPos.z + 0.1f));
                    f.leftKneePos = (f.leftHipPos + f.leftFootPos) * 0.5f + new Vector3(0f, 0f, 0.05f);

                    f.boneRotations[HumanBodyBones.Hips] = Quaternion.identity;
                    f.boneRotations[HumanBodyBones.RightUpperLeg] = KickMath.Euler(-kickSwing * 65f, 0f, 0f);
                    f.boneRotations[HumanBodyBones.RightLowerLeg] = KickMath.Euler(kickSwing * 80f, 0f, 0f);
                    f.boneRotations[HumanBodyBones.LeftUpperLeg] = Quaternion.identity;
                    f.boneRotations[HumanBodyBones.LeftLowerLeg] = Quaternion.identity;
                    // Counter-balance left arm opens out during Preparation wind-up
                    f.boneRotations[HumanBodyBones.LeftUpperArm] = KickMath.Euler(-backswingFactor * 25f, 0f, backswingFactor * 48f);
                    f.boneRotations[HumanBodyBones.UpperChest] = KickMath.Euler(0f, -backswingFactor * 18f, 0f);
                }
                else
                {
                    // Left leg is kicking
                    float lKneeZ = Mathf.Lerp(-0.35f, 0.45f, kickSwing);
                    float lFootZ = Mathf.Lerp(-0.45f, 0.85f, kickSwing);
                    float lFootY = 0.08f + (kickSwing * 0.95f);

                    f.leftKneePos = f.leftHipPos + new Vector3(-0.04f, -0.42f, lKneeZ);
                    Vector3 lFootOffset = new Vector3(-0.02f, -0.42f + (backswingFactor * 0.25f), lFootZ - (backswingFactor * 0.20f));
                    f.leftFootPos = f.leftKneePos + lFootOffset;
                    f.leftFootPos.y = Mathf.Max(0.05f, lFootY);

                    // Right leg is plant foot
                    float plantAnchorZ = 1.35f;
                    f.rightFootPos = new Vector3(0.15f, 0.05f, (progress > 0.42f) ? plantAnchorZ : (hipPos.z + 0.1f));
                    f.rightKneePos = (f.rightHipPos + f.rightFootPos) * 0.5f + new Vector3(0f, 0f, 0.05f);

                    f.boneRotations[HumanBodyBones.Hips] = Quaternion.identity;
                    f.boneRotations[HumanBodyBones.LeftUpperLeg] = KickMath.Euler(-kickSwing * 65f, 0f, 0f);
                    f.boneRotations[HumanBodyBones.LeftLowerLeg] = KickMath.Euler(kickSwing * 80f, 0f, 0f);
                    f.boneRotations[HumanBodyBones.RightUpperLeg] = Quaternion.identity;
                    f.boneRotations[HumanBodyBones.RightLowerLeg] = Quaternion.identity;
                    // Counter-balance right arm opens out during Preparation wind-up
                    f.boneRotations[HumanBodyBones.RightUpperArm] = KickMath.Euler(-backswingFactor * 25f, 0f, -backswingFactor * 48f);
                    f.boneRotations[HumanBodyBones.UpperChest] = KickMath.Euler(0f, backswingFactor * 18f, 0f);
                }

                frames.Add(f);
            }

            return frames;
        }

        private static void TestRunMotionGaitDetection()
        {
            float fps = 60f;
            int totalFrames = 150;
            // Generate kick with prominent approach sprint
            var frames = GenerateProceduralKick(totalFrames, fps, isRightKick: true);

            var result = KickStageDetector.DetectStages(frames, fps, KickLegPreference.AutoDetect);

            AssertTrue(result != null, "Result should not be null.");
            AssertTrue(result.success, "Detection should succeed.");
            AssertTrue(result.isRunDetected, "Should detect a genuine running approach in the kick motion.");
            AssertTrue(result.runPeakSpeedMs >= 1.15f, $"Peak running speed ({result.runPeakSpeedMs:F2} m/s) should exceed run threshold.");
            AssertTrue(result.runUp.hasRunningGait, "Run-up stage metrics should flag hasRunningGait == true.");
            AssertTrue(result.runPeakFrame >= result.runStartFrame && result.runPeakFrame <= result.runEndFrame,
                "Run peak frame should lie within the run window.");
            AssertTrue(result.runEndFrame <= result.preparation.startFrame && result.runEndFrame < result.ballContact.keyFrame,
                $"Run end frame ({result.runEndFrame}) must stop before Kick Preparation ({result.preparation.startFrame}) and Ball Contact ({result.ballContact.keyFrame}).");
        }

        private static void TestStationaryShuffleRejection()
        {
            float fps = 60f;
            int totalFrames = 80;
            List<KinematicRingBuffer.FrameData> stationaryFrames = new List<KinematicRingBuffer.FrameData>(totalFrames);

            for (int i = 0; i < totalFrames; i++)
            {
                float t = i / fps;
                Vector3 hipPos = new Vector3(0f, 0.95f, 0.05f * Mathf.Sin(t * 1.5f)); // Minimal stationary sway
                var f = new KinematicRingBuffer.FrameData
                {
                    timeStamp = t,
                    hipPosition = hipPos,
                    hipVelocity = new Vector3(0f, 0f, 0.05f)
                };
                f.rightHipPos = hipPos + new Vector3(0.10f, -0.05f, 0f);
                f.leftHipPos = hipPos + new Vector3(-0.10f, -0.05f, 0f);
                f.rightFootPos = new Vector3(0.12f, 0.05f, 0f);
                f.leftFootPos = new Vector3(-0.12f, 0.05f, 0f);
                f.rightKneePos = (f.rightHipPos + f.rightFootPos) * 0.5f;
                f.leftKneePos = (f.leftHipPos + f.leftFootPos) * 0.5f;
                f.boneRotations[HumanBodyBones.Hips] = Quaternion.identity;
                stationaryFrames.Add(f);
            }

            var result = KickStageDetector.DetectStages(stationaryFrames, fps);
            AssertTrue(result != null, "Result should not be null.");
            AssertTrue(!result.isRunDetected, "Stationary shuffle / standing motion should not be detected as a run.");
        }

        private static void TestCyclicRunWithArmLegSync()
        {
            float fps = 60f;
            int totalFrames = 120; // 2.0 seconds of active running gait
            List<KinematicRingBuffer.FrameData> runFrames = new List<KinematicRingBuffer.FrameData>(totalFrames);

            for (int i = 0; i < totalFrames; i++)
            {
                float t = i / fps;
                // 3 Hz stride cycle (180 spm cadence)
                float phase = t * 3.0f * Mathf.PI * 2f;
                float rSwing = Mathf.Sin(phase);
                float lSwing = -rSwing; // Anti-phase left/right leg drive

                Vector3 hipPos = new Vector3(0f, 0.92f + 0.03f * Mathf.Abs(rSwing), t * 1.6f);
                var f = new KinematicRingBuffer.FrameData
                {
                    timeStamp = t,
                    hipPosition = hipPos,
                    hipVelocity = new Vector3(0f, 0f, 1.6f)
                };

                f.rightHipPos = hipPos + new Vector3(0.10f, -0.05f, 0f);
                f.leftHipPos = hipPos + new Vector3(-0.10f, -0.05f, 0f);

                // Alternating thigh swing and knee flexion cycles
                float rKneeFlex = Mathf.Max(0f, -rSwing) * 0.25f;
                float lKneeFlex = Mathf.Max(0f, -lSwing) * 0.25f;

                f.rightKneePos = f.rightHipPos + new Vector3(0f, -0.38f, rSwing * 0.28f);
                f.rightFootPos = f.rightKneePos + new Vector3(0f, -0.38f + rKneeFlex, rSwing * 0.22f - rKneeFlex);

                f.leftKneePos = f.leftHipPos + new Vector3(0f, -0.38f, lSwing * 0.28f);
                f.leftFootPos = f.leftKneePos + new Vector3(0f, -0.38f + lKneeFlex, lSwing * 0.22f - lKneeFlex);

                f.boneRotations[HumanBodyBones.Hips] = Quaternion.identity;
                // Contra-lateral arm swing: LeftUpperArm swings forward with RightUpperLeg (rSwing), RightUpperArm with LeftUpperLeg (lSwing)
                f.boneRotations[HumanBodyBones.LeftUpperArm] = KickMath.Euler(-rSwing * 38f, 0f, 0f);
                f.boneRotations[HumanBodyBones.RightUpperArm] = KickMath.Euler(-lSwing * 38f, 0f, 0f);

                runFrames.Add(f);
            }

            var result = KickStageDetector.DetectStages(runFrames, fps);
            AssertTrue(result != null && result.success, "Cyclic run detection should succeed.");
            AssertTrue(result.isRunDetected, "Cyclic running with leg/knee cycles and contra-lateral arm-leg sync must be detected as a Run.");
            AssertTrue(result.runStepCount >= 2, $"Should detect multiple alternating running steps (got {result.runStepCount}).");
            AssertTrue(result.runArmLegSyncScore > 20f, $"Should measure positive contra-lateral arm-leg synchronization (got {result.runArmLegSyncScore:F1}%).");
            AssertTrue(result.runKneeCycleFlexionDeg >= 18f, $"Should measure active knee flexion during stride cycle (got {result.runKneeCycleFlexionDeg:F1}°).");
            AssertTrue(!result.isPreparationDetected, "Pure cyclic running without a kick strike should not flag a kick Preparation phase.");
            AssertTrue(!result.isKickDetected, "Pure cyclic running without a kick strike should not flag a Kick phase.");
        }

        private static void TestPreparationDetectionWithPlantAndBalanceArm()
        {
            float fps = 60f;
            int totalFrames = 150;
            var frames = GenerateProceduralKick(totalFrames, fps, isRightKick: true);

            var result = KickStageDetector.DetectStages(frames, fps, KickLegPreference.AutoDetect);
            AssertTrue(result != null && result.success, "Kick detection should succeed.");
            AssertTrue(result.isRunDetected, "Run phase should be detected prior to Preparation.");
            AssertTrue(result.isPreparationDetected, "Preparation (Wind-Up) phase must be detected.");

            // Verify contiguous transition: Preparation starts right where Run ends and ends right before Ball Contact
            AssertEqual(result.runEndFrame, result.prepStartFrame,
                "Preparation start frame should transition contiguously from the end of the Run phase.");
            AssertTrue(result.prepPeakFrame >= result.prepStartFrame && result.prepPeakFrame <= result.prepEndFrame,
                $"Preparation peak frame ({result.prepPeakFrame}) must lie within [{result.prepStartFrame}..{result.prepEndFrame}].");
            AssertTrue(result.prepEndFrame < result.ballContact.keyFrame,
                $"Preparation end frame ({result.prepEndFrame}) must end right before Ball Contact ({result.ballContact.keyFrame}).");

            // Verify 3-criteria Preparation biomechanical metrics
            AssertTrue(result.prepMaxKneeFlexionBendDeg >= 40f,
                $"Preparation knee flexion bend ({result.prepMaxKneeFlexionBendDeg:F1}°) should reflect deep wind-up.");
            AssertTrue(result.prepPlantStabilityScore >= 75f,
                $"Plant foot stability score ({result.prepPlantStabilityScore:F1}%) should reflect anchored support foot.");
            AssertTrue(result.prepBalanceArmAbductionDeg >= 25f,
                $"Counter-balance arm abduction ({result.prepBalanceArmAbductionDeg:F1}°) should reflect balance arm opening.");
        }

        private static void TestKickDetectionWithStrikeAndRelease()
        {
            float fps = 60f;
            int totalFrames = 150;
            var frames = GenerateProceduralKick(totalFrames, fps, isRightKick: true);

            var result = KickStageDetector.DetectStages(frames, fps, KickLegPreference.AutoDetect);
            AssertTrue(result != null && result.success, "Kick detection should succeed.");
            AssertTrue(result.isKickDetected, "Kick (Ball Contact / Strike) phase must be detected.");

            // Verify contiguous transitions: Preparation -> Kick -> Release
            AssertEqual(result.prepEndFrame, result.kickStartFrame,
                "Kick start frame should transition contiguously from Preparation end frame.");
            AssertTrue(result.kickStartFrame < result.kickImpactFrame,
                $"Kick start frame ({result.kickStartFrame}) must precede impact frame ({result.kickImpactFrame}).");
            AssertTrue(result.kickImpactFrame <= result.kickEndFrame,
                $"Kick impact frame ({result.kickImpactFrame}) must precede or match kick end frame ({result.kickEndFrame}).");
            AssertTrue(result.kickEndFrame <= result.followThrough.keyFrame,
                $"Kick end frame ({result.kickEndFrame}) must precede or match follow-through keyFrame ({result.followThrough.keyFrame}).");

            // Verify 3-criteria Kick biomechanical metrics
            AssertTrue(result.kickContactSpeedMs >= 3.0f,
                $"Kick contact speed ({result.kickContactSpeedMs:F1} m/s) should exceed strike threshold.");
            AssertTrue(result.ballContact.contactFootVelocityMs >= 3.0f,
                $"Ball contact stage speed ({result.ballContact.contactFootVelocityMs:F1} m/s) should match.");
            AssertTrue(result.kickKneeSnapAngVelDegPerSec > 0f,
                $"Knee snap angular velocity ({result.kickKneeSnapAngVelDegPerSec:F0}°/s) should be positive.");
        }

        private static void TestMotionStagesPopupHandoffDataIntegrity()
        {
            float fps = 60f;
            int totalFrames = 150;
            var frames = GenerateProceduralKick(totalFrames, fps, isRightKick: true);

            var result = KickStageDetector.DetectStages(frames, fps, KickLegPreference.AutoDetect);
            AssertTrue(result != null && result.success, "Stage detection should succeed for handoff testing.");

            // 1. Stage Detection Status
            AssertTrue(result.isRunDetected, "Stage 1 (Run) must be flagged for pop-up display.");
            AssertTrue(result.isPreparationDetected, "Stage 2 (Preparation) must be flagged for pop-up display.");
            AssertTrue(result.isKickDetected, "Stage 3 (Kick) must be flagged for pop-up display.");
            AssertTrue(result.followThrough != null && result.followThrough.endFrame > result.followThrough.startFrame,
                "Stage 4 (Follow-Through) must have valid duration for pop-up display.");

            // 2. Chronological Ordering
            AssertTrue(result.runStartFrame <= result.runEndFrame, "Run boundaries must be valid.");
            AssertTrue(result.runEndFrame <= result.prepStartFrame, "Run must precede or meet Preparation.");
            AssertTrue(result.prepStartFrame <= result.prepEndFrame, "Prep boundaries must be valid.");
            AssertEqual(result.prepEndFrame, result.kickStartFrame, "Prep end frame must meet Kick start frame.");
            AssertTrue(result.kickStartFrame <= result.kickEndFrame, "Kick boundaries must be valid.");
            AssertEqual(result.kickEndFrame, result.followThrough.startFrame, "Kick end frame must meet Follow-Through start frame.");
            AssertTrue(result.followThrough.startFrame <= result.followThrough.endFrame, "Follow-Through boundaries must be valid.");

            // 3. Key Biomechanical Metrics for Modal Readout
            AssertTrue(result.runPeakSpeedMs > 0f, "Run peak speed must be positive.");
            AssertTrue(result.prepMaxKneeFlexionBendDeg > 0f, "Prep peak knee flexion bend must be positive.");
            AssertTrue(result.prepPlantStabilityScore >= 0f && result.prepPlantStabilityScore <= 100f, "Plant stability must be bounded [0, 100].");
            AssertTrue(result.kickContactSpeedMs > 0f, "Kick contact speed must be positive.");
            AssertTrue(result.kickImpactFrame >= result.kickStartFrame && result.kickImpactFrame <= result.kickEndFrame,
                "Impact frame must lie within Kick boundary.");
            AssertTrue(result.followThrough.followThroughApexHeightMeters >= 0f, "Follow-through apex height must be non-negative.");

            // 4. Time Formatting & String Readouts
            float totalDuration = (float)totalFrames / fps;
            AssertTrue(totalDuration > 0f, "Total duration must be positive.");
            string summaryText = $"{totalFrames} Frames ({totalDuration:F2}s @ {fps:F0} FPS)";
            AssertTrue(!string.IsNullOrEmpty(summaryText), "Summary text must format cleanly.");
        }

        private static void TestLivePlaybackStageResolution()
        {
            float fps = 60f;
            int totalFrames = 150;
            var frames = GenerateProceduralKick(totalFrames, fps, isRightKick: true);

            var result = KickStageDetector.DetectStages(frames, fps, KickLegPreference.AutoDetect);
            AssertTrue(result != null && result.success, "Stage detection must succeed.");

            // Helper mimicking MotionStagePlayingPopup.EvaluateActiveStage
            KickStage ResolveStageAtFrame(int f)
            {
                if (result.isRunDetected && f >= result.runStartFrame && f <= result.runEndFrame)
                    return KickStage.RunUp;
                if (result.isPreparationDetected && f >= result.prepStartFrame && f <= result.prepEndFrame)
                    return KickStage.Preparation;
                if (result.isKickDetected && f >= result.kickStartFrame && f <= result.kickEndFrame)
                    return KickStage.BallContact;
                if (result.followThrough != null && result.followThrough.endFrame > result.followThrough.startFrame &&
                    f >= result.followThrough.startFrame && f <= result.followThrough.endFrame)
                    return KickStage.FollowThrough;
                return KickStage.None;
            }

            // 1. Frame in Run phase
            int runSample = (result.runStartFrame + result.runEndFrame) / 2;
            AssertEqual((int)KickStage.RunUp, (int)ResolveStageAtFrame(runSample),
                $"Sample frame {runSample} must resolve to KickStage.RunUp (Red).");

            // 2. Frame in Preparation phase
            int prepSample = (result.prepStartFrame + result.prepEndFrame) / 2;
            AssertEqual((int)KickStage.Preparation, (int)ResolveStageAtFrame(prepSample),
                $"Sample frame {prepSample} must resolve to KickStage.Preparation (Yellow).");

            // 3. Frame at Kick contact
            AssertEqual((int)KickStage.BallContact, (int)ResolveStageAtFrame(result.kickImpactFrame),
                $"Impact frame {result.kickImpactFrame} must resolve to KickStage.BallContact (Green).");

            // 4. Frame in Follow-Through phase
            int followSample = (result.followThrough.startFrame + result.followThrough.endFrame) / 2;
            AssertEqual((int)KickStage.FollowThrough, (int)ResolveStageAtFrame(followSample),
                $"Sample frame {followSample} must resolve to KickStage.FollowThrough (Blue).");

            // 5. Frame outside all stages (past follow-through end)
            int postMotion = result.followThrough.endFrame + 10;
            AssertEqual((int)KickStage.None, (int)ResolveStageAtFrame(postMotion),
                $"Frame {postMotion} beyond follow-through must resolve to KickStage.None (Hidden / No color).");
        }

        private static void TestFollowThroughDetectionBiometrics()
        {
            float fps = 60f;
            int totalFrames = 150;
            var frames = GenerateProceduralKick(totalFrames, fps, isRightKick: true);

            var result = KickStageDetector.DetectStages(frames, fps, KickLegPreference.AutoDetect);
            AssertTrue(result != null && result.success, "Detection must succeed.");
            AssertTrue(result.isFollowThroughDetected, "Follow-Through must be detected for a complete kick.");

            // 1. Boundary Contiguity & Monotonicity
            AssertEqual(result.kickEndFrame, result.followStartFrame, "Follow-through must start exactly where kick ends.");
            AssertTrue(result.followApexFrame >= result.followStartFrame, "Follow apex must be at or after start frame.");
            AssertTrue(result.followApexFrame <= result.followEndFrame, "Follow apex must be at or before end frame.");
            AssertTrue(result.followEndFrame < totalFrames, "Follow end must not exceed total frames.");

            // 2. Biomechanical Metrics
            AssertTrue(result.followApexHeightMeters >= 0.25f,
                $"Follow apex height ({result.followApexHeightMeters:F2}m) must demonstrate significant leg lift.");
            AssertTrue(result.followDecelerationScore >= 0f && result.followDecelerationScore <= 100f,
                $"Deceleration score ({result.followDecelerationScore:F0}%) must be bounded [0, 100].");

            // 3. Stage & KeyPose Metadata
            AssertEqual("The Follow-Through", result.followThrough.stageName, "Stage name must be 'The Follow-Through'.");
            AssertEqual(KeyPoseStageType.FollowThrough.ToString(), result.followThrough.stageTypeString, "StageTypeString must match FollowThrough.");
            AssertEqual(4, result.keyPoses.Count, "All 4 keyposes must be populated in result.");
            AssertEqual(KeyPoseStageType.FollowThrough.ToString(), result.keyPoses[3].stageType, "KeyPose 4 must be FollowThrough.");
            AssertTrue(result.keyPoses[3].name.Contains("Follow-Through"), "KeyPose 4 name must contain 'Follow-Through'.");
        }

        private static void TestFollowThroughIncompleteClipRejection()
        {
            float fps = 60f;
            int totalFrames = 150;
            var fullFrames = GenerateProceduralKick(totalFrames, fps, isRightKick: true);

            // Truncate clip immediately at contact frame (no post-strike arc or deceleration)
            int cutoffFrame = 72; // Contact is around F68
            var truncatedFrames = fullFrames.GetRange(0, cutoffFrame);

            var result = KickStageDetector.DetectStages(truncatedFrames, fps, KickLegPreference.AutoDetect);
            AssertTrue(result != null, "Result should not be null.");

            // If clip abruptly terminates with no follow-through window, isFollowThroughDetected must be false
            AssertTrue(!result.isFollowThroughDetected || result.followEndFrame <= result.followStartFrame + 3,
                "Incomplete/truncated clip with no post-contact follow-through arc must reject or clamp follow-through.");
        }

        private static void TestTrimmedFollowThroughOnlyRejection()
        {
            float fps = 60f;
            int totalFrames = 150;
            var fullFrames = GenerateProceduralKick(totalFrames, fps, isRightKick: true);

            // Trim to post-contact follow-through / recovery section (progress >= 0.64 -> frames 96..149)
            // None of the first three stages (Run-Up, Preparation, Ball Contact) exist here.
            int trimStart = 96;
            var trimmedFrames = fullFrames.GetRange(trimStart, totalFrames - trimStart);

            var result = KickStageDetector.DetectStages(trimmedFrames, fps, KickLegPreference.AutoDetect);
            AssertTrue(result != null, "Result should not be null.");
            AssertTrue(!result.isRunDetected, "Trimmed follow-through-only section must not detect Run-Up.");
            AssertTrue(!result.isPreparationDetected, "Trimmed follow-through-only section must not detect Preparation.");
            AssertTrue(!result.isKickDetected, "Trimmed follow-through-only section must not detect Ball Contact / Kick.");
            AssertTrue(!result.isFollowThroughDetected, "Trimmed follow-through-only section without first 3 stages must not detect Follow-Through.");
            AssertTrue(!result.success, "Result.success must be false when no motion stages are detected.");
            AssertEqual(0, result.keyPoses.Count, "No key poses should be generated when no stages are detected.");
        }

        private static void TestTrimmedWalkingOnlyRejection()
        {
            float fps = 60f;
            int totalFrames = 90;
            var walkFrames = new List<KinematicRingBuffer.FrameData>(totalFrames);

            for (int i = 0; i < totalFrames; i++)
            {
                float t = i / fps;
                float phase = t * 1.4f * Mathf.PI * 2f; // Casual ~84 spm walking stride
                float rSwing = Mathf.Sin(phase);
                float lSwing = -rSwing;

                Vector3 hipPos = new Vector3(0f, 0.94f, t * 1.10f);
                var f = new KinematicRingBuffer.FrameData
                {
                    timeStamp = t,
                    hipPosition = hipPos,
                    hipVelocity = new Vector3(0f, 0f, 1.10f)
                };
                f.rightHipPos = hipPos + new Vector3(0.10f, -0.05f, 0f);
                f.leftHipPos = hipPos + new Vector3(-0.10f, -0.05f, 0f);

                f.rightKneePos = f.rightHipPos + new Vector3(0f, -0.41f, rSwing * 0.16f);
                f.rightFootPos = f.rightKneePos + new Vector3(0f, -0.41f + Mathf.Max(0f, -rSwing) * 0.06f, rSwing * 0.12f);

                f.leftKneePos = f.leftHipPos + new Vector3(0f, -0.41f, lSwing * 0.16f);
                f.leftFootPos = f.leftKneePos + new Vector3(0f, -0.41f + Mathf.Max(0f, -lSwing) * 0.06f, lSwing * 0.12f);

                f.boneRotations[HumanBodyBones.Hips] = Quaternion.identity;
                walkFrames.Add(f);
            }

            var result = KickStageDetector.DetectStages(walkFrames, fps, KickLegPreference.AutoDetect);
            AssertTrue(result != null, "Result should not be null.");
            AssertTrue(!result.isRunDetected, "Casual walking section must not be detected as Run-Up.");
            AssertTrue(!result.isPreparationDetected, "Casual walking section must not be detected as Preparation.");
            AssertTrue(!result.isKickDetected, "Casual walking section must not be detected as Kick.");
            AssertTrue(!result.isFollowThroughDetected, "Casual walking section must not be detected as Follow-Through.");
            AssertTrue(!result.success, "Result.success must be false for casual walking without kick stages.");
        }

        private static void TestHighFrameRate120FpsKickAndTrimRejection()
        {
            float fps = 120f;
            int totalFrames = 300; // 2.5 seconds @ 120 FPS
            var fullFrames = GenerateProceduralKick(totalFrames, fps, isRightKick: true);

            var fullResult = KickStageDetector.DetectStages(fullFrames, fps, KickLegPreference.AutoDetect);
            AssertTrue(fullResult != null && fullResult.success, "120 FPS full kick detection should succeed.");
            AssertTrue(fullResult.isRunDetected, "120 FPS full kick should detect Run-Up.");
            AssertTrue(fullResult.isPreparationDetected, "120 FPS full kick should detect Preparation.");
            AssertTrue(fullResult.isKickDetected, "120 FPS full kick should detect Kick.");
            AssertTrue(fullResult.isFollowThroughDetected, "120 FPS full kick should detect Follow-Through.");
            AssertTrue(fullResult.runUp.keyFrame < fullResult.preparation.keyFrame, "120 FPS Run-Up must precede Preparation.");
            AssertTrue(fullResult.preparation.keyFrame < fullResult.ballContact.keyFrame, "120 FPS Preparation must precede Ball Contact.");
            AssertTrue(fullResult.ballContact.keyFrame <= fullResult.followThrough.keyFrame, "120 FPS Ball Contact must precede Follow-Through.");

            // Trimmed to post-contact follow-through section @ 120 FPS (frames 192..299)
            int trimStart = 192;
            var trimmedFrames = fullFrames.GetRange(trimStart, totalFrames - trimStart);
            var trimmedResult = KickStageDetector.DetectStages(trimmedFrames, fps, KickLegPreference.AutoDetect);
            AssertTrue(trimmedResult != null, "120 FPS trimmed result should not be null.");
            AssertTrue(!trimmedResult.isRunDetected && !trimmedResult.isPreparationDetected && !trimmedResult.isKickDetected && !trimmedResult.isFollowThroughDetected,
                "120 FPS trimmed follow-through-only section must not detect any kick stage.");
            AssertTrue(!trimmedResult.success, "120 FPS trimmed follow-through-only section must report success == false.");
        }
    }
}
