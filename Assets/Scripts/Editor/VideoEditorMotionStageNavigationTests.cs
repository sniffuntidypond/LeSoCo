using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using LeSoCo.UI;
using LeSoCo.SplitScreen;
using LeSoCo.Serialization;
using LeSoCo.PoseAssess;

namespace LeSoCo.EditorScripts
{
    /// <summary>
    /// Automated test suite ensuring the motion 4-stage auto-detection and backward/forward stage navigation
    /// correctly functions on the Split Screen (Coach & Trainee comparison workspace).
    /// </summary>
    public static class VideoEditorMotionStageNavigationTests
    {
        [MenuItem("LeSoCo/Run Motion Stage Navigation Tests", false, 104)]
        public static void RunAllTests()
        {
            Debug.Log("=========================================================");
            Debug.Log("[TEST RUNNER] Starting Split Screen Motion Stage Navigation Tests...");
            Debug.Log("=========================================================");

            int passed = 0;
            int failed = 0;

            Test("Split Screen Stage navigation and Auto Detect buttons exist and are correctly placed", TestStageNavigationButtonsCreationAndPlacement, ref passed, ref failed);
            Test("Split Screen Stage navigation buttons have valid sprites and icons", TestStageSpritesAssigned, ref passed, ref failed);
            Test("Auto-detect 4 stages simultaneously on both Coach and Trainee when clips loaded", TestSimultaneousAutoDetectBothCoachAndTrainee, ref passed, ref failed);
            Test("Auto-detect safely skips when neither Coach nor Trainee has motion loaded", TestAutoDetectSkipsWhenNoMotionLoaded, ref passed, ref failed);
            Test("First stage jump automatically detects 4 motion stages if not already detected", TestAutoDetectStagesOnFirstJump, ref passed, ref failed);
            Test("Forward stage jumping sequences through all stage first frames", TestForwardStageJumpingSequencing, ref passed, ref failed);
            Test("Backward stage jumping sequences backward to each stage first frame", TestBackwardStageJumpingSequencing, ref passed, ref failed);
            Test("Backward jumping from inside a stage jumps to the first frame of that stage", TestBackwardJumpingFromMidStage, ref passed, ref failed);
            Test("Stage jumping automatically halts active motion playback", TestPlaybackPausedWhenJumping, ref passed, ref failed);
            Test("Custom key poses in clip metadata are navigable via stage jump buttons", TestCustomKeyPosesNavigation, ref passed, ref failed);
            Test("EnsureStageControls self-heals missing Auto Detect and Stage navigation buttons", TestEnsureStageControlsSelfHealing, ref passed, ref failed);
            Test("Coach UI stage pop-up never appears if Auto Detect button was never pressed", TestCoachPopupNeverShowsWithoutAutoDetectClick, ref passed, ref failed);
            Test("Coach UI stage pop-up shows active stage after clicking Auto Detect", TestCoachPopupShowsActiveStageAfterAutoDetectClick, ref passed, ref failed);

            Debug.Log("=========================================================");
            Debug.Log($"[TEST SUMMARY] Total: {passed + failed} | Passed: {passed} | Failed: {failed}");
            Debug.Log("=========================================================");

            if (failed > 0)
            {
                Debug.LogError($"[TEST SUITE] FAILED with {failed} failures.");
            }
            else
            {
                Debug.Log("<color=green>[TEST SUITE] ALL MOTION STAGE NAVIGATION TESTS PASSED!</color>");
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

        private static void Assert(bool condition, string message)
        {
            if (!condition) throw new Exception($"Assertion Failed: {message}");
        }

        private static (GameObject root, CoachTraineeSplitScreenController controller) CreateTestHarness()
        {
            GameObject root = new GameObject("Test_SplitScreen_StageRoot");
            Canvas canvas = root.AddComponent<Canvas>();
            root.AddComponent<CanvasScaler>();
            root.AddComponent<GraphicRaycaster>();

            CoachTraineeSplitScreenController controller = root.AddComponent<CoachTraineeSplitScreenController>();

            // Bottom Timeline Deck
            GameObject deck = new GameObject("Bottom_TimelineDeck", typeof(RectTransform), typeof(Image));
            deck.transform.SetParent(root.transform, false);
            controller.bottomTimelineDeck = deck;

            // Status Banner
            GameObject statusGO = new GameObject("Text_StatusBanner", typeof(RectTransform), typeof(TextMeshProUGUI));
            statusGO.transform.SetParent(deck.transform, false);
            controller.statusBannerText = statusGO.GetComponent<TextMeshProUGUI>();

            // Scrubber
            GameObject sldGO = new GameObject("Timeline_Scrubber", typeof(RectTransform), typeof(Slider));
            sldGO.transform.SetParent(deck.transform, false);
            controller.timelineSlider = sldGO.GetComponent<Slider>();
            GameObject bgGO = new GameObject("Background", typeof(RectTransform), typeof(Image));
            bgGO.transform.SetParent(sldGO.transform, false);

            // Transport Row
            GameObject transportRow = new GameObject("Transport_Row", typeof(RectTransform));
            transportRow.transform.SetParent(deck.transform, false);

            GameObject leftCluster = new GameObject("Left_TimecodeCluster", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            leftCluster.transform.SetParent(transportRow.transform, false);
            RectTransform lcRect = leftCluster.GetComponent<RectTransform>();
            lcRect.sizeDelta = new Vector2(490f, 32f);

            GameObject tcGO = new GameObject("Text_Timecode", typeof(RectTransform), typeof(TextMeshProUGUI));
            tcGO.transform.SetParent(leftCluster.transform, false);
            controller.timecodeText = tcGO.GetComponent<TextMeshProUGUI>();

            GameObject frameGO = new GameObject("Text_FrameCounter", typeof(RectTransform), typeof(TextMeshProUGUI));
            frameGO.transform.SetParent(leftCluster.transform, false);
            controller.frameCounterText = frameGO.GetComponent<TextMeshProUGUI>();

            GameObject centerCluster = new GameObject("Center_TransportCluster", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            centerCluster.transform.SetParent(transportRow.transform, false);
            RectTransform ccRect = centerCluster.GetComponent<RectTransform>();
            ccRect.sizeDelta = new Vector2(790f, 32f);

            GameObject stepBackGO = new GameObject("Btn_StepBack", typeof(RectTransform), typeof(Button));
            stepBackGO.transform.SetParent(centerCluster.transform, false);
            controller.stepBackButton = stepBackGO.GetComponent<Button>();

            GameObject playPauseGO = new GameObject("Btn_PlayPause", typeof(RectTransform), typeof(Image), typeof(Button));
            playPauseGO.transform.SetParent(centerCluster.transform, false);
            GameObject playText = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
            playText.transform.SetParent(playPauseGO.transform, false);
            controller.playPauseButton = playPauseGO.GetComponent<Button>();
            controller.playPauseButtonText = playText.GetComponent<TextMeshProUGUI>();

            GameObject stepFwdGO = new GameObject("Btn_StepForward", typeof(RectTransform), typeof(Button));
            stepFwdGO.transform.SetParent(centerCluster.transform, false);
            controller.stepForwardButton = stepFwdGO.GetComponent<Button>();

            controller.EnsureStageControls();

            // Load procedural test motions on both Coach and Trainee
            LoadProceduralMotionOnController(controller, isCoach: true, isTrainee: true);

            return (root, controller);
        }

        private static void LoadProceduralMotionOnController(CoachTraineeSplitScreenController controller, bool isCoach, bool isTrainee)
        {
            int count = 90;
            float fps = 60f;

            if (isCoach)
            {
                var cFrames = new List<KinematicRingBuffer.FrameData>(count);
                for (int i = 0; i < count; i++)
                {
                    float t = (float)i / (count - 1);
                    float swing = Mathf.Sin(t * Mathf.PI * 2f);
                    var f = new KinematicRingBuffer.FrameData
                    {
                        timeStamp = (float)i / fps,
                        hipPosition = new Vector3(0, 0.95f, t * 1.5f),
                        rightKneePos = new Vector3(0.12f, 0.5f, swing * 0.4f),
                        rightFootPos = new Vector3(0.14f, 0.1f, swing * 0.6f)
                    };
                    cFrames.Add(f);
                }
                controller.coachFrames = cFrames;
                controller.currentCoachClip = LeSoCoClip.CreateFromBuffer(cFrames, new ClipMetadata
                {
                    title = "Coach Benchmark Clip",
                    athleteName = "Coach Standard",
                    fps = fps,
                    frameCount = count
                });
            }

            if (isTrainee)
            {
                var tFrames = new List<KinematicRingBuffer.FrameData>(count);
                for (int i = 0; i < count; i++)
                {
                    float t = (float)i / (count - 1);
                    float swing = Mathf.Sin(t * Mathf.PI * 2f) * 0.9f;
                    var f = new KinematicRingBuffer.FrameData
                    {
                        timeStamp = (float)i / fps,
                        hipPosition = new Vector3(0, 0.95f, t * 1.3f),
                        rightKneePos = new Vector3(0.12f, 0.5f, swing * 0.35f),
                        rightFootPos = new Vector3(0.14f, 0.1f, swing * 0.55f)
                    };
                    tFrames.Add(f);
                }
                controller.traineeFrames = tFrames;
                controller.currentTraineeClip = LeSoCoClip.CreateFromBuffer(tFrames, new ClipMetadata
                {
                    title = "Trainee Attempt Clip",
                    athleteName = "Trainee Athlete",
                    fps = fps,
                    frameCount = count
                });
            }
        }

        private static void TestStageNavigationButtonsCreationAndPlacement()
        {
            var (root, controller) = CreateTestHarness();
            try
            {
                Assert(controller.autoDetectStagesButton != null, "autoDetectStagesButton must not be null.");
                Assert(controller.prevStageButton != null, "prevStageButton must not be null.");
                Assert(controller.nextStageButton != null, "nextStageButton must not be null.");
                Assert(controller.jumpPrevStageButton != null, "jumpPrevStageButton alias must not be null.");
                Assert(controller.jumpNextStageButton != null, "jumpNextStageButton alias must not be null.");

                Transform transport = controller.stepBackButton.transform.parent;
                int jumpInIdx = controller.jumpInButton != null ? controller.jumpInButton.transform.GetSiblingIndex() : -1;
                int prevStageIdx = controller.prevStageButton.transform.GetSiblingIndex();
                int stepBackIdx = controller.stepBackButton.transform.GetSiblingIndex();
                int stepForwardIdx = controller.stepForwardButton.transform.GetSiblingIndex();
                int nextStageIdx = controller.nextStageButton.transform.GetSiblingIndex();
                int jumpOutIdx = controller.jumpOutButton != null ? controller.jumpOutButton.transform.GetSiblingIndex() : int.MaxValue;

                if (jumpInIdx >= 0)
                {
                    Assert(prevStageIdx > jumpInIdx, "prevStageButton must be placed after jumpInButton (First Frame).");
                }
                Assert(prevStageIdx < stepBackIdx, "prevStageButton must be placed before stepBackButton (◀ 1f).");
                Assert(nextStageIdx > stepForwardIdx, "nextStageButton must be placed after stepForwardButton (1f ▶).");
                if (controller.jumpOutButton != null)
                {
                    Assert(nextStageIdx < jumpOutIdx, "nextStageButton must be placed before jumpOutButton (Last Frame).");
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void TestStageSpritesAssigned()
        {
            Sprite prevSp = ModernUITheme.GetVectorMotionStagePrevSprite();
            Sprite nextSp = ModernUITheme.GetVectorMotionStageNextSprite();

            Assert(prevSp != null, "ModernUITheme.GetVectorMotionStagePrevSprite() returned null.");
            Assert(nextSp != null, "ModernUITheme.GetVectorMotionStageNextSprite() returned null.");
            Assert(prevSp.name.Contains("MotionStage") || prevSp.name.Contains("icon_stage"), $"Expected stage sprite name, got: {prevSp.name}");
            Assert(nextSp.name.Contains("MotionStage") || nextSp.name.Contains("icon_stage"), $"Expected stage sprite name, got: {nextSp.name}");
        }

        private static void TestSimultaneousAutoDetectBothCoachAndTrainee()
        {
            var (root, controller) = CreateTestHarness();
            try
            {
                controller.coachDetectionResult = null;
                controller.traineeDetectionResult = null;

                controller.AutoDetectFourStages();

                Assert(controller.hasDetectedCoachStages, "Expected Coach motion stages to be detected.");
                Assert(controller.hasDetectedTraineeStages, "Expected Trainee motion stages to be detected.");
                Assert(controller.coachDetectionResult != null, "coachDetectionResult must not be null.");
                Assert(controller.traineeDetectionResult != null, "traineeDetectionResult must not be null.");
                Assert(controller.ActiveDetectionResult != null, "ActiveDetectionResult must not be null.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void TestAutoDetectSkipsWhenNoMotionLoaded()
        {
            var (root, controller) = CreateTestHarness();
            try
            {
                controller.coachFrames.Clear();
                controller.traineeFrames.Clear();
                controller.currentCoachClip = null;
                controller.currentTraineeClip = null;
                controller.coachDetectionResult = null;
                controller.traineeDetectionResult = null;

                controller.AutoDetectFourStages();

                Assert(!controller.hasDetectedStages, "Should not detect stages when no clips are loaded.");
                Assert(controller.coachDetectionResult == null, "coachDetectionResult should remain null.");
                Assert(controller.traineeDetectionResult == null, "traineeDetectionResult should remain null.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void TestAutoDetectStagesOnFirstJump()
        {
            var (root, controller) = CreateTestHarness();
            try
            {
                controller.coachDetectionResult = null;
                controller.traineeDetectionResult = null;

                controller.EnsureStagesDetected();
                var stages = controller.GetDetectedStageBoundaries();

                Assert(stages != null && stages.Count > 0, "Expected at least 1 detected motion stage from clip.");
                Assert(stages[0].startFrame >= 0, $"First stage start frame must be >= 0, got {stages[0].startFrame}");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void TestForwardStageJumpingSequencing()
        {
            var (root, controller) = CreateTestHarness();
            try
            {
                controller.ScrubToFrame(0);
                var stages = controller.GetDetectedStageBoundaries();
                Assert(stages != null && stages.Count >= 2, $"Expected at least 2 stages for navigation test, got {stages?.Count}");

                for (int i = 0; i < stages.Count; i++)
                {
                    if (stages[i].startFrame > 0)
                    {
                        controller.JumpToNextStage();
                        Assert(controller.currentFrame == stages[i].startFrame,
                            $"Step {i}: Expected playhead at {stages[i].stageName} startFrame {stages[i].startFrame}, got {controller.currentFrame}");
                    }
                }

                int finalFrame = controller.currentFrame;
                controller.JumpToNextStage();
                Assert(controller.currentFrame == finalFrame, "Expected playhead to stay at final stage when JumpToNextStage called at end.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void TestBackwardStageJumpingSequencing()
        {
            var (root, controller) = CreateTestHarness();
            try
            {
                var stages = controller.GetDetectedStageBoundaries();
                Assert(stages != null && stages.Count >= 2, "Expected at least 2 stages for navigation test.");

                int lastStageStart = stages[stages.Count - 1].startFrame;
                controller.ScrubToFrame(lastStageStart);

                for (int i = stages.Count - 2; i >= 0; i--)
                {
                    controller.JumpToPrevStage();
                    Assert(controller.currentFrame == stages[i].startFrame,
                        $"Expected playhead at {stages[i].stageName} startFrame {stages[i].startFrame}, got {controller.currentFrame}");
                }

                int firstStageStart = stages[0].startFrame;
                controller.JumpToPrevStage();
                Assert(controller.currentFrame == firstStageStart,
                    $"Expected playhead to stay at first stage {firstStageStart}, got {controller.currentFrame}");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void TestBackwardJumpingFromMidStage()
        {
            var (root, controller) = CreateTestHarness();
            try
            {
                var stages = controller.GetDetectedStageBoundaries();
                Assert(stages != null && stages.Count >= 2, "Expected at least 2 stages for test.");

                var targetStage = stages[1];
                int midFrame = targetStage.startFrame + 5;
                controller.ScrubToFrame(midFrame);

                controller.JumpToPrevStage();
                Assert(controller.currentFrame == targetStage.startFrame,
                    $"Expected jump to current stage start frame {targetStage.startFrame}, got {controller.currentFrame}");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void TestPlaybackPausedWhenJumping()
        {
            var (root, controller) = CreateTestHarness();
            try
            {
                controller.ScrubToFrame(0);
                controller.Play();
                Assert(controller.isPlaying, "Expected clip to be playing.");

                controller.JumpToNextStage();
                Assert(!controller.isPlaying, "Expected JumpToNextStage to automatically pause playback.");

                controller.Play();
                Assert(controller.isPlaying, "Expected clip to be playing.");

                controller.JumpToPrevStage();
                Assert(!controller.isPlaying, "Expected JumpToPrevStage to automatically pause playback.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void TestCustomKeyPosesNavigation()
        {
            var (root, controller) = CreateTestHarness();
            try
            {
                controller.currentCoachClip.keyPoses = new List<KeyPoseData>
                {
                    new KeyPoseData { poseID = 1, name = "Takeoff", frameIndex = 15, stageType = "Custom" },
                    new KeyPoseData { poseID = 2, name = "Apex", frameIndex = 55, stageType = "Custom" },
                    new KeyPoseData { poseID = 3, name = "Landing", frameIndex = 85, stageType = "Custom" }
                };

                controller.coachDetectionResult = null;
                controller.traineeDetectionResult = null;

                var stages = controller.GetDetectedStageBoundaries();
                Assert(stages.Count == 3, $"Expected 3 boundaries from custom keyPoses, got {stages.Count}");
                Assert(stages[0].startFrame == 15, $"Expected stage 0 startFrame 15, got {stages[0].startFrame}");
                Assert(stages[1].startFrame == 55, $"Expected stage 1 startFrame 55, got {stages[1].startFrame}");
                Assert(stages[2].startFrame == 85, $"Expected stage 2 startFrame 85, got {stages[2].startFrame}");

                controller.ScrubToFrame(0);
                controller.JumpToNextStage();
                Assert(controller.currentFrame == 15, $"Expected jump to 15, got {controller.currentFrame}");

                controller.JumpToNextStage();
                Assert(controller.currentFrame == 55, $"Expected jump to 55, got {controller.currentFrame}");

                controller.JumpToPrevStage();
                Assert(controller.currentFrame == 15, $"Expected jump back to 15, got {controller.currentFrame}");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void TestEnsureStageControlsSelfHealing()
        {
            var (root, controller) = CreateTestHarness();
            try
            {
                controller.autoDetectStagesButton = null;
                controller.prevStageButton = null;
                controller.nextStageButton = null;
                controller.jumpInButton = null;
                controller.jumpOutButton = null;

                controller.EnsureStageControls();

                Assert(controller.autoDetectStagesButton != null, "EnsureStageControls must self-heal autoDetectStagesButton.");
                Assert(controller.prevStageButton != null, "EnsureStageControls must self-heal prevStageButton.");
                Assert(controller.nextStageButton != null, "EnsureStageControls must self-heal nextStageButton.");
                Assert(controller.jumpInButton != null, "EnsureStageControls must self-heal jumpInButton.");
                Assert(controller.jumpOutButton != null, "EnsureStageControls must self-heal jumpOutButton.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void TestCoachPopupNeverShowsWithoutAutoDetectClick()
        {
            CoachTraineeSplitScreenController.ClearAllAutoDetectHandoff();
            var (splitRoot, splitController) = CreateTestHarness();
            GameObject coachRoot = new GameObject("Test_CoachUI_Root", typeof(RectTransform), typeof(Canvas));
            try
            {
                // Even if stage jump or EnsureStagesDetected runs without clicking AUTO DETECT, popup must remain unarmed
                splitController.EnsureStagesDetected();
                splitController.JumpToNextStage();
                Assert(!MotionStagePlayingPopup.HasUserPressedAutoDetect,
                    "HasUserPressedAutoDetect must remain false when user never clicked AUTO DETECT.");

                var savedCoachFrames = new List<KinematicRingBuffer.FrameData>(splitController.coachFrames);

                // Simulate Coach UI with loaded clip & active review playback
                UnityEngine.Object.DestroyImmediate(splitRoot);
                splitRoot = null;

                var dash = coachRoot.AddComponent<RecordingDashboardPanel>();
                dash.currentTargetMode = RecordingDashboardPanel.RecordTargetMode.Coach;

                var rm = coachRoot.AddComponent<ReplayManager>();
                rm.SetCoachBuffer(savedCoachFrames);
                rm.isReviewMode = true;
                rm.isPlaying = true;
                rm.currentFrame = 10;

                var popup = MotionStagePlayingPopup.EnsureInstance();
                Assert(popup != null, "MotionStagePlayingPopup instance should be created on Canvas.");
                popup.RefreshImmediate();

                Assert(!popup.IsPopupShowing, "Stage pop-up must NEVER show up if user never pressed AUTO DETECT.");
                Assert(popup.CurrentDisplayedStage == KickStage.None, "CurrentDisplayedStage must remain KickStage.None.");
            }
            finally
            {
                MotionStagesPrompt.Dismiss();
                CoachTraineeSplitScreenController.ClearAllAutoDetectHandoff();
                if (MotionStagePlayingPopup.Instance != null)
                {
                    UnityEngine.Object.DestroyImmediate(MotionStagePlayingPopup.Instance.gameObject);
                }
                if (splitRoot != null) UnityEngine.Object.DestroyImmediate(splitRoot);
                if (coachRoot != null) UnityEngine.Object.DestroyImmediate(coachRoot);
            }
        }

        private static void TestCoachPopupShowsActiveStageAfterAutoDetectClick()
        {
            CoachTraineeSplitScreenController.ClearAllAutoDetectHandoff();
            var (splitRoot, splitController) = CreateTestHarness();
            GameObject coachRoot = new GameObject("Test_CoachUI_Root", typeof(RectTransform), typeof(Canvas));
            try
            {
                // Keep Coach motion frames before Split Screen unloads
                var savedCoachFrames = new List<KinematicRingBuffer.FrameData>(splitController.coachFrames);

                // User explicitly clicks the "AUTO DETECT" button in Split Screen
                Assert(splitController.autoDetectStagesButton != null, "autoDetectStagesButton must exist.");
                splitController.autoDetectStagesButton.onClick.Invoke();

                Assert(MotionStagePlayingPopup.HasUserPressedAutoDetect,
                    "HasUserPressedAutoDetect must be true after clicking AUTO DETECT.");
                Assert(MotionStagePlayingPopup.IsCoachAutoDetected && MotionStagePlayingPopup.CoachDetectionResult != null,
                    "Coach detection result must be armed after clicking AUTO DETECT.");

                var detected = MotionStagePlayingPopup.CoachDetectionResult;
                MotionStagesPrompt.Dismiss();

                // Simulate returning to Coach UI scene (Split Screen root unloaded)
                UnityEngine.Object.DestroyImmediate(splitRoot);
                splitRoot = null;

                var dash = coachRoot.AddComponent<RecordingDashboardPanel>();
                dash.currentTargetMode = RecordingDashboardPanel.RecordTargetMode.Coach;

                var rm = coachRoot.AddComponent<ReplayManager>();
                rm.SetCoachBuffer(savedCoachFrames);
                rm.isReviewMode = true;
                rm.isPlaying = true;

                var popup = MotionStagePlayingPopup.EnsureInstance();
                Assert(popup != null, "MotionStagePlayingPopup instance should exist on Coach UI Canvas.");

                if (detected.isKickDetected)
                {
                    rm.currentFrame = detected.kickImpactFrame;
                    popup.RefreshImmediate();
                    Assert(popup.IsPopupShowing, "Stage pop-up must be visible at Kick impact frame in Coach UI.");
                    Assert(popup.CurrentDisplayedStage == KickStage.BallContact,
                        $"Expected KickStage.BallContact at impact frame {detected.kickImpactFrame}, got {popup.CurrentDisplayedStage}");
                }

                // Clear Coach stages (e.g., loading a new un-detected clip) -> pop-up must hide again
                CoachTraineeSplitScreenController.ClearCoachAutoDetectHandoff();
                popup.RefreshImmediate();
                Assert(!popup.IsPopupShowing, "Stage pop-up must hide when un-detected Coach clip replaces old clip.");
            }
            finally
            {
                MotionStagesPrompt.Dismiss();
                CoachTraineeSplitScreenController.ClearAllAutoDetectHandoff();
                if (MotionStagePlayingPopup.Instance != null)
                {
                    UnityEngine.Object.DestroyImmediate(MotionStagePlayingPopup.Instance.gameObject);
                }
                if (splitRoot != null) UnityEngine.Object.DestroyImmediate(splitRoot);
                if (coachRoot != null) UnityEngine.Object.DestroyImmediate(coachRoot);
            }
        }
    }
}
