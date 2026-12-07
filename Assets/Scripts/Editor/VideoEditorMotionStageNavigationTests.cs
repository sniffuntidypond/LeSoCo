using System;
using System.Collections.Generic;
using System.IO;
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
            Test("Video Editor Auto Detect only analyzes and highlights the non-trimmed section", TestVideoEditorAutoDetectOnlyUsesNonTrimmedSection, ref passed, ref failed);
            Test("Save Trimmed .LSC trims active clip in memory without writing to computer", TestSaveTrimmedLscTrimsInMemoryWithoutWritingToComputer, ref passed, ref failed);
            Test("Split Screen timeline bars hide stage highlights unless Auto Detect button is clicked", TestSplitScreenTimelineBarsRequireAutoDetectClick, ref passed, ref failed);
            Test("Video Editor timeline hides auto-detected stages unless Auto Detect was clicked in Split Screen", TestVideoEditorTimelineRequiresSplitScreenAutoDetect, ref passed, ref failed);
            Test("Coach UI ReplayControllerPanel timeline hides auto-detected stages unless Auto Detect was clicked in Split Screen", TestReplayPanelTimelineRequiresSplitScreenAutoDetect, ref passed, ref failed);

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

        private static List<KinematicRingBuffer.FrameData> BuildSyntheticKickSegmentFrames(int count, float fps, float timeOffset, float zOffset)
        {
            var frames = new List<KinematicRingBuffer.FrameData>(count);
            float dt = 1f / fps;
            for (int i = 0; i < count; i++)
            {
                float progress = (float)i / Mathf.Max(1, count - 1);
                float fwdVel = progress < 0.45f ? Mathf.Lerp(0.2f, 2.5f, progress / 0.45f) : Mathf.Lerp(2.5f, 0.4f, (progress - 0.45f) / 0.55f);
                Vector3 hipPos = new Vector3(0f, 0.95f, zOffset + progress * 3.0f);

                float strikePhase = Mathf.InverseLerp(0.40f, 0.70f, progress);
                float kickSwing = Mathf.Sin(strikePhase * Mathf.PI);
                float backswingFactor = (progress >= 0.38f && progress <= 0.55f)
                    ? Mathf.Sin(Mathf.InverseLerp(0.38f, 0.55f, progress) * Mathf.PI)
                    : 0f;

                var f = new KinematicRingBuffer.FrameData
                {
                    timeStamp = timeOffset + i * dt,
                    hipPosition = hipPos,
                    hipVelocity = new Vector3(0f, 0f, fwdVel),
                    rightHipPos = hipPos + new Vector3(0.10f, -0.05f, 0f),
                    leftHipPos = hipPos + new Vector3(-0.10f, -0.05f, 0f)
                };

                float rKneeZ = Mathf.Lerp(-0.35f, 0.45f, kickSwing);
                float rFootZ = Mathf.Lerp(-0.45f, 0.85f, kickSwing);
                float rFootY = 0.08f + (kickSwing * 0.95f);

                f.rightKneePos = f.rightHipPos + new Vector3(0.04f, -0.42f, rKneeZ);
                Vector3 rFootOffset = new Vector3(0.02f, -0.42f + (backswingFactor * 0.25f), rFootZ - (backswingFactor * 0.20f));
                f.rightFootPos = f.rightKneePos + rFootOffset;
                f.rightFootPos.y = Mathf.Max(0.05f, rFootY);

                float plantAnchorZ = zOffset + 1.35f;
                f.leftFootPos = new Vector3(-0.15f, 0.05f, (progress > 0.42f) ? plantAnchorZ : (hipPos.z + 0.1f));
                f.leftKneePos = (f.leftHipPos + f.leftFootPos) * 0.5f + new Vector3(0f, 0f, 0.05f);

                frames.Add(f);
            }
            return frames;
        }

        private static List<KinematicRingBuffer.FrameData> BuildStationaryFrames(int count, float fps, float timeOffset, float zPos)
        {
            var frames = new List<KinematicRingBuffer.FrameData>(count);
            float dt = 1f / fps;
            for (int i = 0; i < count; i++)
            {
                Vector3 hipPos = new Vector3(0f, 0.95f, zPos);
                frames.Add(new KinematicRingBuffer.FrameData
                {
                    timeStamp = timeOffset + i * dt,
                    hipPosition = hipPos,
                    hipVelocity = Vector3.zero,
                    rightHipPos = hipPos + new Vector3(0.10f, -0.05f, 0f),
                    leftHipPos = hipPos + new Vector3(-0.10f, -0.05f, 0f),
                    rightKneePos = hipPos + new Vector3(0.10f, -0.47f, 0f),
                    leftKneePos = hipPos + new Vector3(-0.10f, -0.47f, 0f),
                    rightFootPos = new Vector3(0.10f, 0.05f, zPos),
                    leftFootPos = new Vector3(-0.10f, 0.05f, zPos)
                });
            }
            return frames;
        }

        private static void TestVideoEditorAutoDetectOnlyUsesNonTrimmedSection()
        {
            GameObject editorRoot = new GameObject("Test_VideoEditor_TrimAutoDetect_Root");
            try
            {
                var canvas = editorRoot.AddComponent<Canvas>();
                var editor = editorRoot.AddComponent<LeSoCo.VideoEditor.VideoEditorController>();

                float fps = 60f;

                // Part 1: Trimmed-out section [0..119] has a kick; non-trimmed [120..179] is stationary.
                // Auto Detect MUST NOT detect the trimmed-out kick!
                var frames1 = new List<KinematicRingBuffer.FrameData>();
                frames1.AddRange(BuildSyntheticKickSegmentFrames(120, fps, 0f, 0f));
                frames1.AddRange(BuildStationaryFrames(60, fps, 120f / fps, 3.0f));

                var clip1 = LeSoCoClip.CreateFromBuffer(frames1, new ClipMetadata
                {
                    title = "TrimOutKickClip",
                    fps = fps,
                    frameCount = frames1.Count
                });
                editor.InitializeWithClip(clip1);
                editor.SeekToFrame(120);
                editor.SetTrimInToCurrent();
                editor.SeekToFrame(179);
                editor.SetTrimOutToCurrent();

                editor.AutoDetectFourStages();
                Assert(!editor.hasDetectedKickSegment && !editor.hasDetectedRunSegment,
                    "Auto Detect must ignore the trimmed-out kick in [0..119] when non-trimmed range is stationary [120..179].");

                // Part 2: Non-trimmed section [40..159] (120 frames) has a kick, surrounded by stationary trimmed-out head/tail.
                // All detected segments and key poses MUST be mapped strictly within [40..159].
                var frames2 = new List<KinematicRingBuffer.FrameData>();
                frames2.AddRange(BuildStationaryFrames(40, fps, 0f, 0f));
                frames2.AddRange(BuildSyntheticKickSegmentFrames(120, fps, 40f / fps, 0f));
                frames2.AddRange(BuildStationaryFrames(40, fps, 160f / fps, 3.0f));

                var clip2 = LeSoCoClip.CreateFromBuffer(frames2, new ClipMetadata
                {
                    title = "TrimmedActiveKickClip",
                    fps = fps,
                    frameCount = frames2.Count
                });
                editor.InitializeWithClip(clip2);
                editor.SeekToFrame(40);
                editor.SetTrimInToCurrent();
                editor.SeekToFrame(159);
                editor.SetTrimOutToCurrent();

                var result2 = editor.AutoDetectFourStages();
                Assert(result2 != null && result2.success, "Auto Detect should succeed on the non-trimmed kick section [40..159].");
                Assert(result2.totalFrameCount == 120,
                    $"Detection result must evaluate only the 120 non-trimmed frames, got {result2.totalFrameCount}");

                var boundaries = editor.GetDetectedStageBoundaries();
                Assert(boundaries != null && boundaries.Count > 0, "Expected detected stage boundaries within non-trimmed section.");
                foreach (var b in boundaries)
                {
                    Assert(b.startFrame >= 40 && b.endFrame <= 159,
                        $"Detected stage {b.stageName} [{b.startFrame}..{b.endFrame}] leaked outside non-trimmed range [40..159].");
                }
                Assert(editor.CurrentClip != null && editor.CurrentClip.keyPoses != null && editor.CurrentClip.keyPoses.Count > 0,
                    "Expected detected keyPoses on CurrentClip within non-trimmed section.");
                foreach (var kp in editor.CurrentClip.keyPoses)
                {
                    Assert(kp.frameIndex >= 40 && kp.frameIndex <= 159,
                        $"Detected key pose {kp.name} frame {kp.frameIndex} leaked outside non-trimmed range [40..159].");
                }
            }
            finally
            {
                LeSoCo.VideoEditor.VideoEditorController.ShowStagesPopupOnReturn = false;
                LeSoCo.VideoEditor.VideoEditorController.LastAutoDetectResult = null;
                UnityEngine.Object.DestroyImmediate(editorRoot);
            }
        }

        private static void TestSaveTrimmedLscTrimsInMemoryWithoutWritingToComputer()
        {
            GameObject editorRoot = new GameObject("Test_VideoEditor_SaveTrimmedInMemory_Root");
            string defaultDir = MotionSerializer.GetDefaultDirectory();
            HashSet<string> beforeFiles = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (Directory.Exists(defaultDir))
            {
                foreach (string f in Directory.GetFiles(defaultDir, "*.lsc"))
                    beforeFiles.Add(f);
            }
            string explicitExportPath = Path.Combine(Path.GetTempPath(), $"LeSoCo_SaveTrimmedToComputer_Test_{Guid.NewGuid():N}.lsc");

            try
            {
                editorRoot.AddComponent<Canvas>();
                var editor = editorRoot.AddComponent<LeSoCo.VideoEditor.VideoEditorController>();

                float fps = 60f;
                var frames = new List<KinematicRingBuffer.FrameData>();
                frames.AddRange(BuildStationaryFrames(40, fps, 0f, 0f));
                frames.AddRange(BuildSyntheticKickSegmentFrames(120, fps, 40f / fps, 0f));
                frames.AddRange(BuildStationaryFrames(40, fps, 160f / fps, 3.0f));

                var clip = LeSoCoClip.CreateFromBuffer(frames, new ClipMetadata
                {
                    title = "TrimInMemoryClip",
                    athleteName = "Tester",
                    fps = fps,
                    frameCount = frames.Count
                });

                LeSoCo.VideoEditor.VideoEditorController.ActiveSessionClip = clip;
                LeSoCo.VideoEditor.VideoEditorController.ActiveSessionClipPath = Path.Combine(defaultDir, "Original_Untrimmed.lsc");
                LeSoCo.VideoEditor.VideoEditorController.SessionActiveMode = "Trainee";
                editor.ImportFromPreviousScreen();

                editor.SeekToFrame(40);
                editor.SetTrimInToCurrent();
                editor.SeekToFrame(159);
                editor.SetTrimOutToCurrent();
                editor.AutoDetectFourStages();

                editor.QuickSaveTrimmedLsc();

                // 1. Editor clip itself is trimmed to [40..159] (120 frames)
                Assert(editor.TotalFrames == 120,
                    $"Expected trimmed clip in editor to have 120 frames, got {editor.TotalFrames}");
                Assert(editor.CurrentClip != null && editor.CurrentClip.metadata != null && editor.CurrentClip.metadata.frameCount == 120,
                    "Expected CurrentClip metadata.frameCount to be 120 after QuickSaveTrimmedLsc.");
                Assert(editor.hasDetectedKickSegment,
                    "Expected valid auto-detected stage highlight to remain intact after trimming in memory.");

                // 2. Session handoff reflects trimmed clip in memory with no disk file path
                Assert(LeSoCo.VideoEditor.VideoEditorController.ActiveSessionClip == editor.CurrentClip,
                    "Expected ActiveSessionClip to update to the trimmed clip.");
                Assert(string.IsNullOrEmpty(LeSoCo.VideoEditor.VideoEditorController.SessionTraineeClipPath),
                    $"Expected SessionTraineeClipPath to be empty until saved to computer/Coach UI, got '{LeSoCo.VideoEditor.VideoEditorController.SessionTraineeClipPath}'.");

                // 3. NO .lsc file was created in defaultDir
                if (Directory.Exists(defaultDir))
                {
                    foreach (string f in Directory.GetFiles(defaultDir, "*.lsc"))
                    {
                        Assert(beforeFiles.Contains(f),
                            $"QuickSaveTrimmedLsc must NOT write a .lsc file to disk, but created '{f}'.");
                    }
                }

                // 4. Returning to Coach UI keeps trimmed clip and empty file path
                editor.PrepareEditedMotionHandoff();
                Assert(LeSoCo.VideoEditor.VideoEditorController.SessionTraineeClip != null &&
                       LeSoCo.VideoEditor.VideoEditorController.SessionTraineeClip.metadata.frameCount == 120,
                    "Expected Coach UI handoff clip to stay trimmed at 120 frames.");
                Assert(string.IsNullOrEmpty(LeSoCo.VideoEditor.VideoEditorController.SessionTraineeClipPath),
                    "Expected Coach UI handoff path to remain empty (not saved to computer yet).");

                // 5. Explicit export ("SAVE TRIMMED .LSC TO COMPUTER" path) DOES write .lsc file to disk
                bool exported = editor.TrimAndSaveLscClip(explicitExportPath, "TrimInMemoryClip", "Tester", "");
                Assert(exported && File.Exists(explicitExportPath),
                    "Expected explicit TrimAndSaveLscClip (Save to Computer) to write the .lsc file.");
            }
            finally
            {
                if (File.Exists(explicitExportPath)) File.Delete(explicitExportPath);
                LeSoCo.VideoEditor.VideoEditorController.ClearActiveSessionHandoff();
                UnityEngine.Object.DestroyImmediate(editorRoot);
            }
        }

        private static void TestSplitScreenTimelineBarsRequireAutoDetectClick()
        {
            CoachTraineeSplitScreenController.ClearAllAutoDetectHandoff();
            var (root, controller) = CreateTestHarness();
            try
            {
                controller.EnsureDualTimelineBars();
                Assert(controller.traineeTimelineBar != null && controller.coachTimelineBar != null,
                    "Expected both Trainee and Coach timeline bars to exist.");

                // Even if EnsureStagesDetected / JumpToNextStage / UpdateAllUI / SetActiveTargetSide run,
                // timeline bars MUST NOT show stage highlights if Auto Detect button was never clicked.
                controller.EnsureStagesDetected();
                controller.JumpToNextStage();
                controller.SetActiveTargetSide(CoachTraineeSplitScreenController.SplitScreenTargetSide.Coach, showNotification: false);
                controller.UpdateAllUI();

                Transform traineeTrack = controller.traineeTimelineBar.transform.Find("Lanes_Container/Lane_V1/Block_Track_V1/Stage_Highlights_Track");
                Transform coachTrack = controller.coachTimelineBar.transform.Find("Lanes_Container/Lane_V1/Block_Track_V1/Stage_Highlights_Track");
                Assert(traineeTrack != null && traineeTrack.childCount == 0,
                    $"Trainee timeline bar must have 0 stage blocks without Auto Detect click, got {traineeTrack?.childCount ?? -1}.");
                Assert(coachTrack != null && coachTrack.childCount == 0,
                    $"Coach timeline bar must have 0 stage blocks without Auto Detect click, got {coachTrack?.childCount ?? -1}.");

                // Clicking Auto Detect button in Split Screen populates stage highlights on the timeline bars
                controller.autoDetectStagesButton.onClick.Invoke();
                MotionStagesPrompt.Dismiss();

                Assert((traineeTrack.childCount > 0 || coachTrack.childCount > 0),
                    "Expected timeline bar stage highlight blocks after clicking Auto Detect in Split Screen.");
            }
            finally
            {
                MotionStagesPrompt.Dismiss();
                CoachTraineeSplitScreenController.ClearAllAutoDetectHandoff();
                if (MotionStagePlayingPopup.Instance != null)
                {
                    UnityEngine.Object.DestroyImmediate(MotionStagePlayingPopup.Instance.gameObject);
                }
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void TestVideoEditorTimelineRequiresSplitScreenAutoDetect()
        {
            CoachTraineeSplitScreenController.ClearAllAutoDetectHandoff();
            LeSoCo.VideoEditor.VideoEditorController.ClearActiveSessionHandoff();
            GameObject editorRoot = new GameObject("Test_VideoEditor_SplitScreenGating_Root");
            try
            {
                editorRoot.AddComponent<Canvas>();
                var editor = editorRoot.AddComponent<LeSoCo.VideoEditor.VideoEditorController>();

                var blockGO = new GameObject("Block_Track_V1", typeof(RectTransform));
                blockGO.transform.SetParent(editorRoot.transform, false);
                var trimDimGO = new GameObject("TrimDimLeft", typeof(RectTransform));
                trimDimGO.transform.SetParent(blockGO.transform, false);
                editor.trimDimLeft = trimDimGO.GetComponent<RectTransform>();

                var sliderGO = new GameObject("Timeline_Slider", typeof(RectTransform), typeof(Slider));
                sliderGO.transform.SetParent(editorRoot.transform, false);
                editor.timelineSlider = sliderGO.GetComponent<Slider>();

                float fps = 60f;
                var frames = BuildSyntheticKickSegmentFrames(120, fps, 0f, 0f);
                var prePopulatedPoses = new List<KeyPoseData>
                {
                    new KeyPoseData { poseID = 1, name = "Run-Up", stageType = KeyPoseStageType.RunUp.ToString(), frameIndex = 10, autoDetected = true },
                    new KeyPoseData { poseID = 2, name = "Wind-Up", stageType = KeyPoseStageType.WindUp.ToString(), frameIndex = 45, autoDetected = true },
                    new KeyPoseData { poseID = 3, name = "Impact", stageType = KeyPoseStageType.Impact.ToString(), frameIndex = 65, autoDetected = true },
                    new KeyPoseData { poseID = 4, name = "Follow-Through", stageType = KeyPoseStageType.FollowThrough.ToString(), frameIndex = 95, autoDetected = true }
                };

                var clipWithoutAutoDetect = LeSoCoClip.CreateFromBuffer(frames, new ClipMetadata
                {
                    title = "Active_Session_Test",
                    fps = fps,
                    frameCount = frames.Count,
                    isCoachStandard = false
                }, poses: prePopulatedPoses);

                // 1. User NEVER clicked Auto Detect in Split Screen -> Video Editor timeline MUST NOT show stage markers or highlights
                editor.InitializeWithClip(clipWithoutAutoDetect);

                Transform markersContainer = editor.timelineSlider.transform.Find("KeyPoses_Markers");
                int markerCountBefore = markersContainer != null ? markersContainer.childCount : 0;
                Assert(markerCountBefore == 0,
                    $"Expected 0 auto-detected stage markers on Video Editor timeline when Auto Detect was never clicked in Split Screen, got {markerCountBefore}.");
                Assert(!editor.hasUserTriggeredAutoDetect && !editor.hasDetectedRunSegment && !editor.hasDetectedKickSegment,
                    "Expected no active stage highlights when Auto Detect was never clicked in Split Screen.");

                // 2. User clicks Auto Detect in Split Screen -> Video Editor timeline MUST show both stage highlights and markers for that clip
                var (splitRoot, splitController) = CreateTestHarness();
                try
                {
                    splitController.currentTraineeClip = clipWithoutAutoDetect;
                    splitController.traineeFrames = new List<KinematicRingBuffer.FrameData>(frames);
                    splitController.autoDetectStagesButton.onClick.Invoke();
                    MotionStagesPrompt.Dismiss();
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(splitRoot);
                }

                editor.InitializeWithClip(clipWithoutAutoDetect);
                Assert(editor.hasUserTriggeredAutoDetect,
                    "Expected Video Editor to recognize Split Screen Auto Detect handoff for the clip.");
                Assert(editor.hasDetectedKickSegment || editor.hasDetectedRunSegment,
                    "Expected Video Editor stage segments to be populated from Split Screen Auto Detect.");

                int markerCountAfter = markersContainer != null ? markersContainer.childCount : 0;
                Assert(markerCountAfter > 0,
                    "Expected stage markers on Video Editor timeline after clicking Auto Detect in Split Screen.");

                // 3. Loading a DIFFERENT clip without Split Screen Auto Detect MUST clear stage markers and highlights again
                var otherClip = LeSoCoClip.CreateFromBuffer(frames, new ClipMetadata
                {
                    title = "Other_Unanalyzed_Clip",
                    fps = fps,
                    frameCount = frames.Count,
                    isCoachStandard = false
                }, poses: prePopulatedPoses);
                editor.InitializeWithClip(otherClip);

                int markerCountOther = markersContainer != null ? markersContainer.childCount : 0;
                Assert(!editor.hasUserTriggeredAutoDetect && markerCountOther == 0,
                    $"Expected 0 stage markers for unanalyzed clip, got {markerCountOther}.");
            }
            finally
            {
                MotionStagesPrompt.Dismiss();
                CoachTraineeSplitScreenController.ClearAllAutoDetectHandoff();
                LeSoCo.VideoEditor.VideoEditorController.ClearActiveSessionHandoff();
                if (MotionStagePlayingPopup.Instance != null)
                {
                    UnityEngine.Object.DestroyImmediate(MotionStagePlayingPopup.Instance.gameObject);
                }
                UnityEngine.Object.DestroyImmediate(editorRoot);
            }
        }

        private static void TestReplayPanelTimelineRequiresSplitScreenAutoDetect()
        {
            CoachTraineeSplitScreenController.ClearAllAutoDetectHandoff();
            GameObject root = new GameObject("Test_ReplayPanel_SplitScreenGating_Root");
            try
            {
                root.AddComponent<Canvas>();
                var fileMgr = root.AddComponent<MotionFileManager>();
                var replayMgr = root.AddComponent<ReplayManager>();
                fileMgr.replayManager = replayMgr;

                var panel = root.AddComponent<ReplayControllerPanel>();
                panel.replayManager = replayMgr;

                var sliderGO = new GameObject("Timeline_Slider", typeof(RectTransform), typeof(Slider));
                sliderGO.transform.SetParent(root.transform, false);
                var bgGO = new GameObject("Background", typeof(RectTransform), typeof(Image));
                bgGO.transform.SetParent(sliderGO.transform, false);
                panel.timelineSlider = sliderGO.GetComponent<Slider>();

                float fps = 60f;
                var frames = BuildSyntheticKickSegmentFrames(120, fps, 0f, 0f);
                var autoPoses = new List<KeyPoseData>
                {
                    new KeyPoseData { poseID = 1, name = "Run-Up", stageType = KeyPoseStageType.RunUp.ToString(), frameIndex = 10, autoDetected = true },
                    new KeyPoseData { poseID = 2, name = "Impact", stageType = KeyPoseStageType.Impact.ToString(), frameIndex = 65, autoDetected = true }
                };
                var traineeClip = LeSoCoClip.CreateFromBuffer(frames, new ClipMetadata
                {
                    title = "Trainee_Session",
                    fps = fps,
                    frameCount = frames.Count,
                    isCoachStandard = false
                }, poses: autoPoses);

                fileMgr.SetCurrentTraineeAttempt(traineeClip);
                replayMgr.PrepareReviewData(frames, frames, 10, 40, 65, 119);
                replayMgr.StartManualReview();

                // 1. Before clicking Auto Detect in Split Screen -> 0 auto-detected stage markers or highlights
                panel.RebuildTimelineMarkers();
                Transform poseContainer = sliderGO.transform.Find("KeyPoses_Markers");
                Transform highlightTrack = bgGO.transform.Find("Stage_Highlights_Track");
                Assert((poseContainer?.childCount ?? 0) == 0,
                    $"ReplayControllerPanel must show 0 auto-detected markers before Split Screen Auto Detect, got {poseContainer?.childCount ?? -1}.");
                Assert((highlightTrack?.childCount ?? 0) == 0,
                    $"ReplayControllerPanel must show 0 stage highlights before Split Screen Auto Detect, got {highlightTrack?.childCount ?? -1}.");

                // 2. Click Auto Detect in Split Screen -> ReplayControllerPanel now shows stage markers & highlights
                var (splitRoot, splitController) = CreateTestHarness();
                try
                {
                    splitController.currentTraineeClip = traineeClip;
                    splitController.traineeFrames = new List<KinematicRingBuffer.FrameData>(frames);
                    splitController.autoDetectStagesButton.onClick.Invoke();
                    MotionStagesPrompt.Dismiss();
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(splitRoot);
                }

                panel.RebuildTimelineMarkers();
                Assert((poseContainer?.childCount ?? 0) > 0,
                    "ReplayControllerPanel must show stage markers after Split Screen Auto Detect.");
                Assert((highlightTrack?.childCount ?? 0) > 0,
                    "ReplayControllerPanel must show stage highlights after Split Screen Auto Detect.");
            }
            finally
            {
                MotionStagesPrompt.Dismiss();
                CoachTraineeSplitScreenController.ClearAllAutoDetectHandoff();
                if (MotionStagePlayingPopup.Instance != null)
                {
                    UnityEngine.Object.DestroyImmediate(MotionStagePlayingPopup.Instance.gameObject);
                }
                UnityEngine.Object.DestroyImmediate(root);
            }
        }
    }
}
