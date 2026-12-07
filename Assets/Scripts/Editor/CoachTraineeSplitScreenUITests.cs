using System;
using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using LeSoCo.UI;
using LeSoCo.SplitScreen;
using LeSoCo.Serialization;
using LeSoCo.PoseAssess;

namespace LeSoCo.EditorScripts
{
    public static class CoachTraineeSplitScreenUITests
    {
        [MenuItem("LeSoCo/Run Split Screen UI Hiding Tests", false, 102)]
        public static void RunAllTests()
        {
            Debug.Log("=========================================================");
            Debug.Log("[TEST RUNNER] Starting Split Screen UI Hiding & Play Transition Tests...");
            Debug.Log("=========================================================");

            int passed = 0;
            int failed = 0;

            Test("Second Unhide UI Button Removed and Cleaned Up", TestSecondUnhideButtonRemoved, ref passed, ref failed);
            Test("Center Cluster Shows Only Play Button in Hidden Mode", TestCenterClusterOnlyPlayButtonInHiddenMode, ref passed, ref failed);
            Test("Unhidden Mode Restores Controls Without Second Unhide Button", TestUnhiddenModeRestoresControls, ref passed, ref failed);
            Test("Play Button Does Not Hide UI By Default", TestPlayDoesNotHideUIByDefault, ref passed, ref failed);
            Test("Explicit AutoHideUIOnPlay Toggles UI On Play and Pause", TestExplicitAutoHideUIOnPlay, ref passed, ref failed);
            Test("ResetSession Clears Clips, Poses, and Handoff State in Split Screen", TestResetSessionClearsClipsAndHandoff, ref passed, ref failed);
            Test("Reset Button Click Successfully Resets Session in Split Screen", TestResetButtonClickedResetsSession, ref passed, ref failed);
            Test("Reset Button Click Clears Auto-Detected Stages and Timeline Highlights", TestResetButtonClearsAutoDetectedStagesAndTimelineHighlights, ref passed, ref failed);
            Test("EnsureResetControls Automatically Creates and Binds Reset Session Button", TestEnsureResetControlsBindsButtons, ref passed, ref failed);
            Test("Returning From Split Screen With Null Clips Resets Dashboard Session", TestReturningFromSplitScreenWithNullClipsResetsDashboardSession, ref passed, ref failed);
            Test("Trainee and Coach Height Initialization & Persistence", TestTraineeAndCoachHeightInitialization, ref passed, ref failed);
            Test("Set Height Updates Avatar Scale Proportionally", TestSetHeightUpdatesAvatarScale, ref passed, ref failed);
            Test("Head Reference Line Calculation, Toggle & Delta Position", TestHeadReferenceLineCalculationAndPosition, ref passed, ref failed);
            Test("Height Input Pop-up Modal Open, Edit, Stepper, Save & Cancel", TestHeightInputPopupOpenSaveCancel, ref passed, ref failed);
            Test("EnsureHeightControls Automatically Creates and Binds Missing UI", TestEnsureHeightControlsSelfHealing, ref passed, ref failed);
            Test("Trainee and Coach Biometrics (Weight, Age, Height) Initialization & Persistence", TestTraineeAndCoachBiometricsInitialization, ref passed, ref failed);
            Test("Biometrics Pop-up Modal Weight, Age, Height Editing, Steppers & BMI Live Calculation", TestBiometricsPopupWeightAndAgeEditingAndSteppers, ref passed, ref failed);
            Test("EnsureBiometricsControls Automatically Creates and Binds All Biometrics UI Elements", TestEnsureBiometricsControlsSelfHealing, ref passed, ref failed);
            Test("Pressing Play Without Motion In Hidden UI Mode Shows Floating Error Banner", TestPressPlayWithoutMotionInHiddenUIModeShowsError, ref passed, ref failed);
            Test("Pressing Play Without Motion In Unhidden Mode Shows Status Error", TestPressPlayWithoutMotionInUnhiddenModeShowsStatusError, ref passed, ref failed);
            Test("SetAvatarVisibility Toggles Root and Enables SkinnedMeshRenderers with UpdateWhenOffscreen", TestSetAvatarVisibilityEnablesRenderersAndOffscreen, ref passed, ref failed);
            Test("EnsureHumanoidAvatar Self-Heals and Assigns Humanoid Rig to Animators", TestEnsureHumanoidAvatarSelfHealing, ref passed, ref failed);
            Test("Split Screen UI Button Icons Attached and No Missing Glyphs", TestSplitScreenButtonIconsAndNoMissingGlyphs, ref passed, ref failed);
            Test("Split Screen Dual Viewports Are Layer-Isolated While Retaining Full Orbit Rotation", TestSplitScreenDualViewportIsolationAndOrbitRotation, ref passed, ref failed);
            Test("Camera Zooms Into Feet At Viewport Bottom And Frames User Height", TestCameraZoomsToFeetAtBottomAndFramesUserHeight, ref passed, ref failed);
            Test("Camera Cannot Turn, Pan, Or Zoom When No Motion Is Imported In Split Screen", TestCameraLockedWhenNoMotionImported, ref passed, ref failed);
            Test("Dedicated Coach And Trainee Timeline Bars Without Trimming Controlled By Shared Play Bar", TestDedicatedDualTimelineBarsWithoutTrimAndSharedPlayControl, ref passed, ref failed);

            Debug.Log("=========================================================");
            Debug.Log($"[TEST SUMMARY] Total: {passed + failed} | Passed: {passed} | Failed: {failed}");
            Debug.Log("=========================================================");

            if (failed > 0)
            {
                Debug.LogError($"[TEST SUITE] FAILED with {failed} failures.");
            }
            else
            {
                Debug.Log("<color=green>[TEST SUITE] ALL SPLIT SCREEN UI HIDING TESTS PASSED!</color>");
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

        private static (GameObject root, CoachTraineeSplitScreenController controller) CreateTestHarness()
        {
            GameObject root = new GameObject("Test_SplitScreen_Root");
            Canvas canvas = root.AddComponent<Canvas>();
            root.AddComponent<CanvasScaler>();
            root.AddComponent<GraphicRaycaster>();

            CoachTraineeSplitScreenController controller = root.AddComponent<CoachTraineeSplitScreenController>();

            // Top Navbar
            GameObject navbar = new GameObject("Top_Navbar", typeof(RectTransform), typeof(Image));
            navbar.transform.SetParent(root.transform, false);
            controller.topNavbar = navbar;

            // HUD Overlays
            GameObject traineeHUD = new GameObject("Trainee_HUD", typeof(RectTransform), typeof(Image));
            traineeHUD.transform.SetParent(root.transform, false);
            controller.traineeHUD = traineeHUD;

            GameObject coachHUD = new GameObject("Coach_HUD", typeof(RectTransform), typeof(Image));
            coachHUD.transform.SetParent(root.transform, false);
            controller.coachHUD = coachHUD;

            // Bottom Timeline Deck
            GameObject deck = new GameObject("Bottom_TimelineDeck", typeof(RectTransform), typeof(Image), typeof(Outline));
            deck.transform.SetParent(root.transform, false);
            controller.bottomTimelineDeck = deck;

            GameObject status = new GameObject("Text_StatusBanner", typeof(RectTransform), typeof(TextMeshProUGUI));
            status.transform.SetParent(deck.transform, false);
            controller.statusBannerText = status.GetComponent<TextMeshProUGUI>();

            GameObject slider = new GameObject("Timeline_Scrubber", typeof(RectTransform), typeof(Slider));
            slider.transform.SetParent(deck.transform, false);
            controller.timelineSlider = slider.GetComponent<Slider>();

            GameObject transportRow = new GameObject("Transport_Row", typeof(RectTransform));
            transportRow.transform.SetParent(deck.transform, false);

            GameObject leftCluster = new GameObject("Left_TimecodeCluster", typeof(RectTransform));
            leftCluster.transform.SetParent(transportRow.transform, false);

            GameObject centerCluster = new GameObject("Center_TransportCluster", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            centerCluster.transform.SetParent(transportRow.transform, false);

            GameObject rightCluster = new GameObject("Right_SyncOffsetCluster", typeof(RectTransform));
            rightCluster.transform.SetParent(transportRow.transform, false);

            // Center cluster buttons
            GameObject stepBack = new GameObject("Btn_StepBack", typeof(RectTransform), typeof(Button));
            stepBack.transform.SetParent(centerCluster.transform, false);
            controller.stepBackButton = stepBack.GetComponent<Button>();

            GameObject playPause = new GameObject("Btn_PlayPause", typeof(RectTransform), typeof(Image), typeof(Button));
            playPause.transform.SetParent(centerCluster.transform, false);
            GameObject playText = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
            playText.transform.SetParent(playPause.transform, false);
            controller.playPauseButton = playPause.GetComponent<Button>();
            controller.playPauseButtonText = playText.GetComponent<TextMeshProUGUI>();

            GameObject stepFwd = new GameObject("Btn_StepForward", typeof(RectTransform), typeof(Button));
            stepFwd.transform.SetParent(centerCluster.transform, false);
            controller.stepForwardButton = stepFwd.GetComponent<Button>();

            GameObject loop = new GameObject("Toggle_Loop", typeof(RectTransform), typeof(Toggle));
            loop.transform.SetParent(centerCluster.transform, false);
            controller.loopToggle = loop.GetComponent<Toggle>();

            // Right offset cluster buttons
            GameObject offsetReset = new GameObject("Btn_OffsetReset", typeof(RectTransform), typeof(Button));
            offsetReset.transform.SetParent(rightCluster.transform, false);
            controller.offsetResetBtn = offsetReset.GetComponent<Button>();
            controller.offsetResetBtn.onClick.AddListener(controller.ResetSession);

            // Right controls in navbar
            GameObject rightControls = new GameObject("Right_Controls", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            rightControls.transform.SetParent(navbar.transform, false);

            GameObject resetSession = new GameObject("Btn_ResetSession", typeof(RectTransform), typeof(Button));
            resetSession.transform.SetParent(rightControls.transform, false);
            controller.resetSessionButton = resetSession.GetComponent<Button>();
            controller.resetSessionButton.onClick.AddListener(controller.ResetSession);
            controller.resetButton = resetSession.GetComponent<Button>();

            // Floating Unhide UI button at top-right
            GameObject floatBtn = new GameObject("Btn_FloatingShowUI", typeof(RectTransform), typeof(Image), typeof(Button));
            floatBtn.transform.SetParent(root.transform, false);
            controller.floatingShowUIButton = floatBtn.GetComponent<Button>();

            // Mock minimal clips and frames so Play() can execute
            controller.currentCoachClip = new LeSoCoClip();
            controller.currentTraineeClip = new LeSoCoClip();
            controller.coachFrames = new List<KinematicRingBuffer.FrameData> { new KinematicRingBuffer.FrameData(), new KinematicRingBuffer.FrameData() };
            controller.traineeFrames = new List<KinematicRingBuffer.FrameData> { new KinematicRingBuffer.FrameData(), new KinematicRingBuffer.FrameData() };
            controller.autoHideUIOnPlay = false;
            controller.EnsureFloatingErrorBanner();

            // Mock Cameras & Avatars
            GameObject tCamGO = new GameObject("Trainee_Camera", typeof(Camera));
            tCamGO.transform.SetParent(root.transform, false);
            controller.traineeCamera = tCamGO.GetComponent<Camera>();

            GameObject cCamGO = new GameObject("Coach_Camera", typeof(Camera));
            cCamGO.transform.SetParent(root.transform, false);
            controller.coachCamera = cCamGO.GetComponent<Camera>();

            GameObject tAvatar = new GameObject("Trainee_Avatar");
            tAvatar.transform.SetParent(root.transform, false);
            controller.traineeAvatarRoot = tAvatar;

            GameObject cAvatar = new GameObject("Coach_Avatar");
            cAvatar.transform.SetParent(root.transform, false);
            controller.coachAvatarRoot = cAvatar;

            return (root, controller);
        }

        private static void TestSecondUnhideButtonRemoved()
        {
            var (root, controller) = CreateTestHarness();
            try
            {
                Transform centerCluster = controller.bottomTimelineDeck.transform.Find("Transport_Row/Center_TransportCluster");

                // Inject a legacy Btn_UnhideUI_Bottom as if it was in an old baked scene
                GameObject legacyBtn = new GameObject("Btn_UnhideUI_Bottom", typeof(RectTransform), typeof(Button));
                legacyBtn.transform.SetParent(centerCluster, false);

                Assert(legacyBtn != null, "Legacy button should exist initially for test");

                // Call EnsureUIHidingControls()
                controller.EnsureUIHidingControls();

                // Assert legacy button was destroyed
                Transform foundChild = centerCluster.Find("Btn_UnhideUI_Bottom");
                Assert(foundChild == null, "Btn_UnhideUI_Bottom must not exist in centerCluster after EnsureUIHidingControls()");
                Assert(controller.unhideUIButton == null, "controller.unhideUIButton must be null");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void TestCenterClusterOnlyPlayButtonInHiddenMode()
        {
            var (root, controller) = CreateTestHarness();
            try
            {
                Transform centerCluster = controller.bottomTimelineDeck.transform.Find("Transport_Row/Center_TransportCluster");

                // Hide the UI
                controller.ApplyUIVisibilityImmediate(false);

                Assert(controller.isUIHidden == true, "isUIHidden should be true");
                Assert(controller.topNavbar.activeSelf == false, "topNavbar should be inactive in hidden mode");
                Assert(controller.traineeHUD.activeSelf == false, "traineeHUD should be inactive in hidden mode");
                Assert(controller.coachHUD.activeSelf == false, "coachHUD should be inactive in hidden mode");
                Assert(controller.floatingShowUIButton.gameObject.activeSelf == true, "floatingShowUIButton should be active in hidden mode");
                Assert(controller.timelineSlider.gameObject.activeSelf == true, "timelineSlider must remain active in hidden mode");

                // Center cluster checks
                Assert(controller.playPauseButton.gameObject.activeSelf == true, "playPauseButton must remain active in hidden mode");
                Assert(controller.stepBackButton.gameObject.activeSelf == false, "stepBackButton must be inactive in hidden mode");
                Assert(controller.stepForwardButton.gameObject.activeSelf == false, "stepForwardButton must be inactive in hidden mode");
                Assert(controller.loopToggle.gameObject.activeSelf == false, "loopToggle must be inactive in hidden mode");

                // Verify absolutely no second unhide button exists
                Assert(centerCluster.Find("Btn_UnhideUI_Bottom") == null, "Btn_UnhideUI_Bottom must not exist in centerCluster");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void TestUnhiddenModeRestoresControls()
        {
            var (root, controller) = CreateTestHarness();
            try
            {
                Transform centerCluster = controller.bottomTimelineDeck.transform.Find("Transport_Row/Center_TransportCluster");

                // Hide then unhide
                controller.ApplyUIVisibilityImmediate(false);
                controller.ApplyUIVisibilityImmediate(true);

                Assert(controller.isUIHidden == false, "isUIHidden should be false");
                Assert(controller.topNavbar.activeSelf == true, "topNavbar should be restored");
                Assert(controller.traineeHUD.activeSelf == true, "traineeHUD should be restored");
                Assert(controller.coachHUD.activeSelf == true, "coachHUD should be restored");
                Assert(controller.floatingShowUIButton.gameObject.activeSelf == false, "floatingShowUIButton should be inactive in unhidden mode");

                // Secondary controls restored
                Assert(controller.playPauseButton.gameObject.activeSelf == true, "playPauseButton should be active");
                Assert(controller.stepBackButton.gameObject.activeSelf == true, "stepBackButton should be active");
                Assert(controller.stepForwardButton.gameObject.activeSelf == true, "stepForwardButton should be active");
                Assert(controller.loopToggle.gameObject.activeSelf == true, "loopToggle should be active");

                // Second unhide button still does not exist
                Assert(centerCluster.Find("Btn_UnhideUI_Bottom") == null, "Btn_UnhideUI_Bottom must never appear in unhidden mode");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void TestPlayDoesNotHideUIByDefault()
        {
            var (root, controller) = CreateTestHarness();
            try
            {
                Assert(controller.autoHideUIOnPlay == false, "autoHideUIOnPlay must default to false so UI is not hidden on play");
                Assert(controller.isUIHidden == false, "UI starts unhidden");

                // Play motion
                controller.Play();

                Assert(controller.isPlaying == true, "Playback should be playing");
                Assert(controller.isUIHidden == false, "Play button must NOT hide UI when playing by default");
                Assert(controller.playPauseButtonText.text.Contains("PAUSE"), "Play button text should now be PAUSE");

                // Pause motion
                controller.Pause();

                Assert(controller.isPlaying == false, "Playback should be paused");
                Assert(controller.isUIHidden == false, "Pause button must keep UI unhidden");
                Assert(controller.playPauseButtonText.text.Contains("PLAY"), "Play button text should now be PLAY");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void TestExplicitAutoHideUIOnPlay()
        {
            var (root, controller) = CreateTestHarness();
            try
            {
                // Explicitly enable auto-hide on play
                controller.autoHideUIOnPlay = true;

                // Play motion to auto-hide
                controller.Play();
                Assert(controller.isPlaying == true, "Playback should be playing");
                Assert(controller.isUIHidden == true, "UI should hide when autoHideUIOnPlay is explicitly enabled");

                // Pause to restore UI
                controller.Pause();
                Assert(controller.isPlaying == false, "Playback should be paused");
                Assert(controller.isUIHidden == false, "Pause button must restore UI when it was hidden by play");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void TestResetSessionClearsClipsAndHandoff()
        {
            var (root, controller) = CreateTestHarness();
            try
            {
                // Setup loaded mock clips and frames
                controller.currentCoachClip = new LeSoCoClip();
                controller.currentTraineeClip = new LeSoCoClip();
                controller.coachFrames = new List<KinematicRingBuffer.FrameData> { new KinematicRingBuffer.FrameData(), new KinematicRingBuffer.FrameData() };
                controller.traineeFrames = new List<KinematicRingBuffer.FrameData> { new KinematicRingBuffer.FrameData(), new KinematicRingBuffer.FrameData() };
                CoachTraineeSplitScreenController.HandoffCoachClip = controller.currentCoachClip;
                CoachTraineeSplitScreenController.HandoffTraineeClip = controller.currentTraineeClip;
                controller.SetCoachOffset(5);
                controller.currentFrame = 1;

                // Execute ResetSession
                controller.ResetSession();

                // Assert everything was reset cleanly
                Assert(controller.currentCoachClip == null, "currentCoachClip must be null after ResetSession");
                Assert(controller.currentTraineeClip == null, "currentTraineeClip must be null after ResetSession");
                Assert(controller.coachFrames.Count == 0, "coachFrames must be empty after ResetSession");
                Assert(controller.traineeFrames.Count == 0, "traineeFrames must be empty after ResetSession");
                Assert(controller.currentFrame == 0, "currentFrame must be 0 after ResetSession");
                Assert(controller.CoachFrameOffset == 0, "CoachFrameOffset must be 0 after ResetSession");
                Assert(controller.isPlaying == false, "isPlaying must be false after ResetSession");
                Assert(CoachTraineeSplitScreenController.HandoffCoachClip == null, "HandoffCoachClip must be cleared after ResetSession");
                Assert(CoachTraineeSplitScreenController.HandoffTraineeClip == null, "HandoffTraineeClip must be cleared after ResetSession");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void TestResetButtonClickedResetsSession()
        {
            var (root, controller) = CreateTestHarness();
            try
            {
                // Setup loaded mock clips
                controller.currentCoachClip = new LeSoCoClip();
                controller.currentTraineeClip = new LeSoCoClip();
                controller.coachFrames = new List<KinematicRingBuffer.FrameData> { new KinematicRingBuffer.FrameData() };
                controller.traineeFrames = new List<KinematicRingBuffer.FrameData> { new KinematicRingBuffer.FrameData() };
                CoachTraineeSplitScreenController.HandoffCoachClip = controller.currentCoachClip;

                // Click offsetResetBtn (the button labeled RESET in bottom cluster)
                Assert(controller.offsetResetBtn != null, "offsetResetBtn must be bound");
                controller.offsetResetBtn.onClick.Invoke();

                // Assert session is reset
                Assert(controller.currentCoachClip == null, "offsetResetBtn click must reset currentCoachClip");
                Assert(controller.currentTraineeClip == null, "offsetResetBtn click must reset currentTraineeClip");
                Assert(controller.coachFrames.Count == 0, "coachFrames must be empty after offsetResetBtn click");
                Assert(controller.traineeFrames.Count == 0, "traineeFrames must be empty after offsetResetBtn click");
                Assert(CoachTraineeSplitScreenController.HandoffCoachClip == null, "HandoffCoachClip must be null after offsetResetBtn click");

                // Now test resetSessionButton
                controller.currentCoachClip = new LeSoCoClip();
                controller.coachFrames = new List<KinematicRingBuffer.FrameData> { new KinematicRingBuffer.FrameData() };
                Assert(controller.resetSessionButton != null, "resetSessionButton must be bound");
                controller.resetSessionButton.onClick.Invoke();

                Assert(controller.currentCoachClip == null, "resetSessionButton click must reset currentCoachClip");
                Assert(controller.coachFrames.Count == 0, "coachFrames must be empty after resetSessionButton click");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void TestResetButtonClearsAutoDetectedStagesAndTimelineHighlights()
        {
            var (root, controller) = CreateTestHarness();
            try
            {
                // Add Background under Timeline_Scrubber so Stage_Highlights_Track can be created
                GameObject bgGO = new GameObject("Background", typeof(RectTransform), typeof(Image));
                bgGO.transform.SetParent(controller.timelineSlider.transform, false);

                // Populate enough frames and a 4-stage auto-detection result
                controller.coachFrames = new List<KinematicRingBuffer.FrameData>();
                for (int i = 0; i < 60; i++)
                {
                    controller.coachFrames.Add(new KinematicRingBuffer.FrameData());
                }

                var detected = new KickStageDetectionResult
                {
                    success = true,
                    totalFrameCount = 60,
                    isRunDetected = true,
                    runStartFrame = 0,
                    runEndFrame = 15,
                    isPreparationDetected = true,
                    prepStartFrame = 16,
                    prepEndFrame = 30,
                    isKickDetected = true,
                    kickStartFrame = 31,
                    kickEndFrame = 42,
                    isFollowThroughDetected = true,
                    followStartFrame = 43,
                    followEndFrame = 59
                };
                controller.coachDetectionResult = detected;
                controller.ActiveDetectionResult = detected;
                CoachTraineeSplitScreenController.HandoffCoachAutoDetected = true;
                CoachTraineeSplitScreenController.HandoffCoachDetectionResult = detected;

                controller.UpdateTimelineStageHighlights();

                Transform track = bgGO.transform.Find("Stage_Highlights_Track");
                Assert(track != null && track.childCount == 4,
                    $"Expected 4 colored stage highlight blocks on timeline before reset, got {track?.childCount ?? 0}");

                // Click RESET button in bottom cluster
                controller.offsetResetBtn.onClick.Invoke();

                Assert(controller.coachDetectionResult == null, "coachDetectionResult must be cleared on Reset");
                Assert(controller.traineeDetectionResult == null, "traineeDetectionResult must be cleared on Reset");
                Assert(controller.ActiveDetectionResult == null, "ActiveDetectionResult must be cleared on Reset");
                Assert(!controller.hasDetectedStages, "hasDetectedStages must be false after Reset");
                Assert(!CoachTraineeSplitScreenController.HandoffCoachAutoDetected, "HandoffCoachAutoDetected must be false after Reset");
                Assert(!CoachTraineeSplitScreenController.HandoffTraineeAutoDetected, "HandoffTraineeAutoDetected must be false after Reset");
                Assert(!MotionStagePlayingPopup.HasUserPressedAutoDetect, "MotionStagePlayingPopup auto-detect state must be cleared on Reset");

                Transform clearedTrack = bgGO.transform.Find("Stage_Highlights_Track");
                Assert(clearedTrack == null || clearedTrack.childCount == 0,
                    $"Stage_Highlights_Track must have 0 blocks after Reset, got {clearedTrack?.childCount ?? 0}");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void TestEnsureResetControlsBindsButtons()
        {
            var (root, controller) = CreateTestHarness();
            try
            {
                // Destroy existing resetSessionButton to simulate older baked scene
                if (controller.resetSessionButton != null)
                {
                    UnityEngine.Object.DestroyImmediate(controller.resetSessionButton.gameObject);
                    controller.resetSessionButton = null;
                }

                // Call EnsureResetControls
                controller.EnsureResetControls();

                // Assert resetSessionButton was dynamically recreated and bound
                Assert(controller.resetSessionButton != null, "resetSessionButton must be dynamically created by EnsureResetControls");
                Assert(controller.resetButton != null, "resetButton must be bound by EnsureResetControls");
                Assert(controller.resetSessionButton.targetGraphic != null, "resetSessionButton must have targetGraphic assigned");
                var btnTxt = controller.resetSessionButton.GetComponentInChildren<TextMeshProUGUI>();
                Assert(btnTxt != null && !btnTxt.raycastTarget, "resetSessionButton text child must have raycastTarget == false");

                // Test clicking the dynamically created button resets session
                controller.currentCoachClip = new LeSoCoClip();
                controller.coachFrames = new List<KinematicRingBuffer.FrameData> { new KinematicRingBuffer.FrameData() };
                controller.resetSessionButton.onClick.Invoke();
                Assert(controller.currentCoachClip == null, "Dynamically created reset button must reset currentCoachClip");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void TestReturningFromSplitScreenWithNullClipsResetsDashboardSession()
        {
            GameObject dashGO = new GameObject("Test_Dashboard");
            try
            {
                var dashPanel = dashGO.AddComponent<RecordingDashboardPanel>();
                var fileMgrGO = new GameObject("Test_FileManager");
                var fileMgr = fileMgrGO.AddComponent<MotionFileManager>();

                try
                {
                    // Set handoff clips to null simulating a reset in split screen
                    CoachTraineeSplitScreenController.HandoffCoachClip = null;
                    CoachTraineeSplitScreenController.HandoffTraineeClip = null;
                    CoachTraineeSplitScreenController.IsReturningFromSplitScreen = true;
                    PlayerPrefs.SetInt(CoachTraineeSplitScreenController.PREF_KEY_RETURNING_FROM_SPLITSCREEN, 1);

                    // Setup active session clip in fileMgr that should be cleared by return reset
                    fileMgr.SetCurrentCoachStandard(new LeSoCoClip());

                    // Execute CheckAndRestoreSessionFromVideoEditor
                    dashPanel.CheckAndRestoreSessionFromVideoEditor();

                    // Assert return flags were cleared and session was reset
                    Assert(CoachTraineeSplitScreenController.IsReturningFromSplitScreen == false, "IsReturningFromSplitScreen must be cleared");
                    Assert(PlayerPrefs.GetInt(CoachTraineeSplitScreenController.PREF_KEY_RETURNING_FROM_SPLITSCREEN, 0) == 0, "PREF_KEY_RETURNING_FROM_SPLITSCREEN must be deleted");
                    Assert(fileMgr.CurrentCoachStandard == null, "fileMgr CurrentCoachStandard must be reset to null");
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(fileMgrGO);
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(dashGO);
                CoachTraineeSplitScreenController.IsReturningFromSplitScreen = false;
                PlayerPrefs.DeleteKey(CoachTraineeSplitScreenController.PREF_KEY_RETURNING_FROM_SPLITSCREEN);
            }
        }

        private static void TestTraineeAndCoachHeightInitialization()
        {
            var (root, controller) = CreateTestHarness();
            try
            {
                controller.InitAthleteHeights();
                Assert(controller.traineeHeightCm > 0f, "traineeHeightCm must be initialized positive");
                Assert(controller.coachHeightCm > 0f, "coachHeightCm must be initialized positive");

                controller.SetTraineeHeight(168f);
                Assert(Mathf.Approximately(controller.traineeHeightCm, 168f), "SetTraineeHeight must set height to 168 cm");
                Assert(Mathf.Approximately(PlayerPrefs.GetFloat(CoachTraineeSplitScreenController.PREF_KEY_TRAINEE_HEIGHT), 168f), "Trainee height must persist in PlayerPrefs");

                controller.SetCoachHeight(192f);
                Assert(Mathf.Approximately(controller.coachHeightCm, 192f), "SetCoachHeight must set height to 192 cm");
                Assert(Mathf.Approximately(PlayerPrefs.GetFloat(CoachTraineeSplitScreenController.PREF_KEY_COACH_HEIGHT), 192f), "Coach height must persist in PlayerPrefs");

                // Test clamping
                controller.SetTraineeHeight(50f);
                Assert(controller.traineeHeightCm >= 100f, "Trainee height must clamp to at least 100 cm");
                controller.SetCoachHeight(300f);
                Assert(controller.coachHeightCm <= 250f, "Coach height must clamp to at most 250 cm");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
                PlayerPrefs.DeleteKey(CoachTraineeSplitScreenController.PREF_KEY_TRAINEE_HEIGHT);
                PlayerPrefs.DeleteKey(CoachTraineeSplitScreenController.PREF_KEY_COACH_HEIGHT);
            }
        }

        private static void TestSetHeightUpdatesAvatarScale()
        {
            var (root, controller) = CreateTestHarness();
            try
            {
                controller.SetTraineeHeight(175f);
                Assert(Mathf.Approximately(controller.traineeAvatarRoot.transform.localScale.y, 1.0f), "175 cm should scale avatar to approx 1.0");

                controller.SetTraineeHeight(192.5f);
                float expectedScale = 192.5f / 175f; // 1.10
                Assert(Mathf.Approximately(controller.traineeAvatarRoot.transform.localScale.y, expectedScale), $"192.5 cm avatar scale should be {expectedScale}");

                controller.SetCoachHeight(157.5f);
                float expectedCoachScale = 157.5f / 175f; // 0.90
                Assert(Mathf.Approximately(controller.coachAvatarRoot.transform.localScale.y, expectedCoachScale), $"157.5 cm coach scale should be {expectedCoachScale}");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
                PlayerPrefs.DeleteKey(CoachTraineeSplitScreenController.PREF_KEY_TRAINEE_HEIGHT);
                PlayerPrefs.DeleteKey(CoachTraineeSplitScreenController.PREF_KEY_COACH_HEIGHT);
            }
        }

        private static void TestHeadReferenceLineCalculationAndPosition()
        {
            var (root, controller) = CreateTestHarness();
            try
            {
                controller.EnsureHeightControls();
                Assert(controller.headReferenceLine != null, "headReferenceLine must be created");
                Assert(controller.coachHeadReferenceLine != null, "coachHeadReferenceLine must be created");
                Assert(controller.traineeHeadReferenceLine != null, "traineeHeadReferenceLine must be created");

                // Initially with no motion loaded, neither headline should be visible
                Assert(!controller.coachHeadReferenceLine.gameObject.activeSelf, "coachHeadReferenceLine must be inactive when no motion loaded");
                Assert(!controller.traineeHeadReferenceLine.gameObject.activeSelf, "traineeHeadReferenceLine must be inactive when no motion loaded");

                // Simulate motion loaded ONLY for Coach screen
                controller.coachFrames.Add(new KinematicRingBuffer.FrameData());
                controller.UpdateHeadReferenceLine();
                Assert(controller.coachHeadReferenceLine.gameObject.activeSelf, "coachHeadReferenceLine must be active when coach motion loaded");
                Assert(!controller.traineeHeadReferenceLine.gameObject.activeSelf, "traineeHeadReferenceLine must remain inactive when trainee has no motion");

                // Simulate motion loaded ONLY for Trainee screen
                controller.coachFrames.Clear();
                controller.traineeFrames.Add(new KinematicRingBuffer.FrameData());
                controller.UpdateHeadReferenceLine();
                Assert(!controller.coachHeadReferenceLine.gameObject.activeSelf, "coachHeadReferenceLine must be inactive when coach has no motion");
                Assert(controller.traineeHeadReferenceLine.gameObject.activeSelf, "traineeHeadReferenceLine must be active when trainee motion loaded");

                // Simulate motion loaded for BOTH screens
                controller.coachFrames.Add(new KinematicRingBuffer.FrameData());
                controller.UpdateHeadReferenceLine();
                Assert(controller.coachHeadReferenceLine.gameObject.activeSelf, "coachHeadReferenceLine must be active when both screens have motion");
                Assert(controller.traineeHeadReferenceLine.gameObject.activeSelf, "traineeHeadReferenceLine must be active when both screens have motion");

                // Test toggle turns off both headlines
                controller.isHeadReferenceLineEnabled = true;
                controller.ToggleHeadReferenceLine();
                Assert(!controller.isHeadReferenceLineEnabled, "ToggleHeadReferenceLine must toggle off");
                Assert(!controller.coachHeadReferenceLine.gameObject.activeSelf, "coachHeadReferenceLine must be inactive when disabled");
                Assert(!controller.traineeHeadReferenceLine.gameObject.activeSelf, "traineeHeadReferenceLine must be inactive when disabled");

                controller.ToggleHeadReferenceLine();
                Assert(controller.isHeadReferenceLineEnabled, "ToggleHeadReferenceLine must toggle back on");
                Assert(controller.coachHeadReferenceLine.gameObject.activeSelf, "coachHeadReferenceLine must be active when toggled back on with motion");
                Assert(controller.traineeHeadReferenceLine.gameObject.activeSelf, "traineeHeadReferenceLine must be active when toggled back on with motion");

                // Position calculation and text verification
                controller.SetCoachHeight(180f);
                controller.SetTraineeHeight(175f);
                controller.UpdateHeadReferenceLine();

                Assert(controller.coachHeadReferenceLineText != null, "coachHeadReferenceLineText must exist");
                Assert(controller.coachHeadReferenceLineText.text.Contains("180"), "Coach reference line text must include coach height");
                Assert(controller.traineeHeadReferenceLineText != null, "traineeHeadReferenceLineText must exist");
                Assert(controller.traineeHeadReferenceLineText.text.Contains("175"), "Trainee reference line text must include trainee height");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
                PlayerPrefs.DeleteKey(CoachTraineeSplitScreenController.PREF_KEY_HEAD_LINE_ENABLED);
            }
        }

        private static void TestHeightInputPopupOpenSaveCancel()
        {
            var (root, controller) = CreateTestHarness();
            try
            {
                controller.EnsureHeightControls();
                Assert(controller.heightInputPopup != null, "heightInputPopup must be created");
                Assert(!controller.heightInputPopup.activeSelf, "heightInputPopup must be initially inactive");

                // Open for Trainee
                controller.OpenHeightPopup(CoachTraineeSplitScreenController.SplitScreenTargetSide.Trainee);
                Assert(controller.heightInputPopup.activeSelf, "heightInputPopup must be active when opened");
                Assert(controller.heightPopupTitleText.text.Contains("TRAINEE"), "Popup title must say TRAINEE");

                // Stepper adjustment
                controller.heightInputField.text = "170";
                controller.AdjustPopupHeight(5f);
                Assert(controller.heightInputField.text == "175", "AdjustPopupHeight(+5) should change text to 175");

                // Save
                controller.SaveHeightFromPopup();
                Assert(!controller.heightInputPopup.activeSelf, "Popup must close after Save");
                Assert(Mathf.Approximately(controller.traineeHeightCm, 175f), "Trainee height must update to 175");

                // Open for Coach
                controller.OpenHeightPopup(CoachTraineeSplitScreenController.SplitScreenTargetSide.Coach);
                Assert(controller.heightPopupTitleText.text.Contains("COACH"), "Popup title must say COACH");

                // Cancel
                controller.heightInputField.text = "210";
                controller.CloseHeightPopup();
                Assert(!controller.heightInputPopup.activeSelf, "Popup must close after Cancel");
                Assert(!Mathf.Approximately(controller.coachHeightCm, 210f), "Coach height must not update if cancelled");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void TestEnsureHeightControlsSelfHealing()
        {
            var (root, controller) = CreateTestHarness();
            try
            {
                // In harness, cards might not exist initially
                GameObject tCard = new GameObject("Trainee_InfoCard", typeof(RectTransform));
                tCard.transform.SetParent(controller.traineeHUD.transform, false);

                GameObject cCard = new GameObject("Coach_InfoCard", typeof(RectTransform));
                cCard.transform.SetParent(controller.coachHUD.transform, false);

                controller.EnsureHeightControls();

                Assert(controller.traineeHeightButton != null, "EnsureHeightControls must create traineeHeightButton");
                Assert(controller.coachHeightButton != null, "EnsureHeightControls must create coachHeightButton");
                Assert(controller.toggleHeadLineButton != null, "EnsureHeightControls must create toggleHeadLineButton in navbar");
                Assert(controller.headReferenceLine != null, "EnsureHeightControls must create headReferenceLine");
                Assert(controller.coachHeadReferenceLine != null, "EnsureHeightControls must create coachHeadReferenceLine");
                Assert(controller.traineeHeadReferenceLine != null, "EnsureHeightControls must create traineeHeadReferenceLine");
                Assert(controller.heightInputPopup != null, "EnsureHeightControls must create heightInputPopup");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void TestTraineeAndCoachBiometricsInitialization()
        {
            var (root, controller) = CreateTestHarness();
            try
            {
                controller.InitAthleteHeights();
                Assert(controller.traineeHeightCm > 0f, "traineeHeightCm must be initialized positive");
                Assert(controller.coachHeightCm > 0f, "coachHeightCm must be initialized positive");
                Assert(controller.traineeWeightKg > 0f, "traineeWeightKg must be initialized positive");
                Assert(controller.coachWeightKg > 0f, "coachWeightKg must be initialized positive");
                Assert(controller.traineeAgeYears > 0, "traineeAgeYears must be initialized positive");
                Assert(controller.coachAgeYears > 0, "coachAgeYears must be initialized positive");

                // Set Trainee Biometrics
                controller.SetTraineeBiometrics(172f, 68f, 23);
                Assert(Mathf.Approximately(controller.traineeHeightCm, 172f), "SetTraineeBiometrics must set height to 172 cm");
                Assert(Mathf.Approximately(controller.traineeWeightKg, 68f), "SetTraineeBiometrics must set weight to 68 kg");
                Assert(controller.traineeAgeYears == 23, "SetTraineeBiometrics must set age to 23 yr");
                Assert(Mathf.Approximately(PlayerPrefs.GetFloat(CoachTraineeSplitScreenController.PREF_KEY_TRAINEE_HEIGHT), 172f), "Trainee height must persist in PlayerPrefs");
                Assert(Mathf.Approximately(PlayerPrefs.GetFloat(CoachTraineeSplitScreenController.PREF_KEY_TRAINEE_WEIGHT), 68f), "Trainee weight must persist in PlayerPrefs");
                Assert(PlayerPrefs.GetInt(CoachTraineeSplitScreenController.PREF_KEY_TRAINEE_AGE) == 23, "Trainee age must persist in PlayerPrefs");

                // Set Coach Biometrics
                controller.SetCoachBiometrics(185f, 82f, 34);
                Assert(Mathf.Approximately(controller.coachHeightCm, 185f), "SetCoachBiometrics must set height to 185 cm");
                Assert(Mathf.Approximately(controller.coachWeightKg, 82f), "SetCoachBiometrics must set weight to 82 kg");
                Assert(controller.coachAgeYears == 34, "SetCoachBiometrics must set age to 34 yr");
                Assert(Mathf.Approximately(PlayerPrefs.GetFloat(CoachTraineeSplitScreenController.PREF_KEY_COACH_HEIGHT), 185f), "Coach height must persist in PlayerPrefs");
                Assert(Mathf.Approximately(PlayerPrefs.GetFloat(CoachTraineeSplitScreenController.PREF_KEY_COACH_WEIGHT), 82f), "Coach weight must persist in PlayerPrefs");
                Assert(PlayerPrefs.GetInt(CoachTraineeSplitScreenController.PREF_KEY_COACH_AGE) == 34, "Coach age must persist in PlayerPrefs");

                // Test individual weight & age setters
                controller.SetTraineeWeight(72f);
                Assert(Mathf.Approximately(controller.traineeWeightKg, 72f), "SetTraineeWeight must update weight to 72 kg");
                controller.SetTraineeAge(26);
                Assert(controller.traineeAgeYears == 26, "SetTraineeAge must update age to 26");

                controller.SetCoachWeight(78f);
                Assert(Mathf.Approximately(controller.coachWeightKg, 78f), "SetCoachWeight must update weight to 78 kg");
                controller.SetCoachAge(36);
                Assert(controller.coachAgeYears == 36, "SetCoachAge must update age to 36");

                // Test boundary clamping
                controller.SetTraineeWeight(15f);
                Assert(controller.traineeWeightKg >= 30f, "Trainee weight must clamp to min 30 kg");
                controller.SetTraineeWeight(350f);
                Assert(controller.traineeWeightKg <= 250f, "Trainee weight must clamp to max 250 kg");

                controller.SetCoachAge(5);
                Assert(controller.coachAgeYears >= 10, "Coach age must clamp to min 10 years");
                controller.SetCoachAge(150);
                Assert(controller.coachAgeYears <= 100, "Coach age must clamp to max 100 years");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
                PlayerPrefs.DeleteKey(CoachTraineeSplitScreenController.PREF_KEY_TRAINEE_HEIGHT);
                PlayerPrefs.DeleteKey(CoachTraineeSplitScreenController.PREF_KEY_COACH_HEIGHT);
                PlayerPrefs.DeleteKey(CoachTraineeSplitScreenController.PREF_KEY_TRAINEE_WEIGHT);
                PlayerPrefs.DeleteKey(CoachTraineeSplitScreenController.PREF_KEY_COACH_WEIGHT);
                PlayerPrefs.DeleteKey(CoachTraineeSplitScreenController.PREF_KEY_TRAINEE_AGE);
                PlayerPrefs.DeleteKey(CoachTraineeSplitScreenController.PREF_KEY_COACH_AGE);
            }
        }

        private static void TestBiometricsPopupWeightAndAgeEditingAndSteppers()
        {
            var (root, controller) = CreateTestHarness();
            try
            {
                // Create HUD cards so buttons are built
                GameObject tCard = new GameObject("Trainee_InfoCard", typeof(RectTransform));
                tCard.transform.SetParent(controller.traineeHUD.transform, false);
                GameObject cCard = new GameObject("Coach_InfoCard", typeof(RectTransform));
                cCard.transform.SetParent(controller.coachHUD.transform, false);

                controller.EnsureHeightControls();
                Assert(controller.heightInputPopup != null, "heightInputPopup must be created");
                Assert(!controller.heightInputPopup.activeSelf, "Popup must be initially closed");

                // Initialize known values
                controller.SetTraineeBiometrics(175f, 70f, 24);

                // Open Biometrics Pop-up for Trainee
                controller.OpenBiometricsPopup(CoachTraineeSplitScreenController.SplitScreenTargetSide.Trainee);
                Assert(controller.heightInputPopup.activeSelf, "Popup must be open after OpenBiometricsPopup");
                Assert(controller.heightPopupTitleText.text.Contains("TRAINEE"), "Popup title must specify TRAINEE");

                // Verify inputs populated
                Assert(controller.heightInputField.text == "175", "Height input should have 175");
                Assert(controller.weightInputField.text == "70", "Weight input should have 70");
                Assert(controller.ageInputField.text == "24", "Age input should have 24");
                Assert(controller.biometricsBmiText != null && controller.biometricsBmiText.text.Contains("22.9"), "BMI text should reflect 22.9 for 175cm / 70kg");
                Assert(controller.biometricsBmiText.text.Contains("Normal / Healthy"), "BMI badge should indicate Normal / Healthy");

                // Test Weight Steppers: +5, -1
                controller.AdjustPopupWeight(5f);
                Assert(controller.weightInputField.text == "75", "AdjustPopupWeight(+5) must update input field to 75");
                controller.AdjustPopupWeight(-1f);
                Assert(controller.weightInputField.text == "74", "AdjustPopupWeight(-1) must update input field to 74");

                // Test Age Steppers: +5, -1
                controller.AdjustPopupAge(5);
                Assert(controller.ageInputField.text == "29", "AdjustPopupAge(+5) must update input field to 29");
                controller.AdjustPopupAge(-1);
                Assert(controller.ageInputField.text == "28", "AdjustPopupAge(-1) must update input field to 28");

                // Test Height Steppers: +1
                controller.AdjustPopupHeight(1f);
                Assert(controller.heightInputField.text == "176", "AdjustPopupHeight(+1) must update input field to 176");

                // Verify dynamic BMI text after adjustments
                // 74 kg / (1.76 m)^2 = 74 / 3.0976 = 23.88 -> 23.9 Normal
                Assert(controller.biometricsBmiText.text.Contains("23.9"), "BMI should dynamically update to 23.9");

                // Test Saving
                controller.SaveBiometricsFromPopup();
                Assert(!controller.heightInputPopup.activeSelf, "Popup must close after Save");
                Assert(Mathf.Approximately(controller.traineeHeightCm, 176f), "Trainee height must update to 176 cm");
                Assert(Mathf.Approximately(controller.traineeWeightKg, 74f), "Trainee weight must update to 74 kg");
                Assert(controller.traineeAgeYears == 28, "Trainee age must update to 28 yr");

                // Test Cancelling without saving
                controller.OpenBiometricsPopup(CoachTraineeSplitScreenController.SplitScreenTargetSide.Coach);
                Assert(controller.heightInputPopup.activeSelf, "Popup must be open for Coach");
                controller.weightInputField.text = "120";
                controller.CloseBiometricsPopup();
                Assert(!controller.heightInputPopup.activeSelf, "Popup must close on Cancel");
                Assert(!Mathf.Approximately(controller.coachWeightKg, 120f), "Coach weight must not change when cancelled");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
                PlayerPrefs.DeleteKey(CoachTraineeSplitScreenController.PREF_KEY_TRAINEE_HEIGHT);
                PlayerPrefs.DeleteKey(CoachTraineeSplitScreenController.PREF_KEY_COACH_HEIGHT);
                PlayerPrefs.DeleteKey(CoachTraineeSplitScreenController.PREF_KEY_TRAINEE_WEIGHT);
                PlayerPrefs.DeleteKey(CoachTraineeSplitScreenController.PREF_KEY_COACH_WEIGHT);
                PlayerPrefs.DeleteKey(CoachTraineeSplitScreenController.PREF_KEY_TRAINEE_AGE);
                PlayerPrefs.DeleteKey(CoachTraineeSplitScreenController.PREF_KEY_COACH_AGE);
            }
        }

        private static void TestEnsureBiometricsControlsSelfHealing()
        {
            var (root, controller) = CreateTestHarness();
            try
            {
                // In harness, cards might not exist initially
                GameObject tCard = new GameObject("Trainee_InfoCard", typeof(RectTransform));
                tCard.transform.SetParent(controller.traineeHUD.transform, false);

                GameObject cCard = new GameObject("Coach_InfoCard", typeof(RectTransform));
                cCard.transform.SetParent(controller.coachHUD.transform, false);

                controller.EnsureHeightControls();

                // Biometrics navbar button
                Assert(controller.biometricsButton != null, "EnsureHeightControls must create biometricsButton in top navbar");
                Assert(controller.biometricsButtonText != null, "biometricsButtonText must exist");
                Assert(controller.biometricsButtonText.text.Contains("BIOMETRICS"), "Navbar button must display BIOMETRICS");

                // HUD Biometrics buttons
                Assert(controller.traineeHeightButton != null, "traineeHeightButton must be created");
                Assert(controller.coachHeightButton != null, "coachHeightButton must be created");
                Assert(controller.traineeHeightButtonText != null && controller.traineeHeightButtonText.text.Contains("kg"),
                    "Trainee HUD button text must include weight in kg");
                Assert(controller.coachHeightButtonText != null && controller.coachHeightButtonText.text.Contains("yr"),
                    "Coach HUD button text must include age in yr");

                // Modal pop-up elements
                Assert(controller.heightInputPopup != null, "heightInputPopup must exist");
                Assert(controller.heightInputField != null, "heightInputField must exist");
                Assert(controller.weightInputField != null, "weightInputField must exist");
                Assert(controller.ageInputField != null, "ageInputField must exist");
                Assert(controller.biometricsBmiText != null, "biometricsBmiText must exist");

                // Modal Steppers
                Assert(controller.weightPopupMinus5Btn != null, "weightPopupMinus5Btn must exist");
                Assert(controller.weightPopupPlus5Btn != null, "weightPopupPlus5Btn must exist");
                Assert(controller.agePopupMinus5Btn != null, "agePopupMinus5Btn must exist");
                Assert(controller.agePopupPlus5Btn != null, "agePopupPlus5Btn must exist");

                // Modal Action Buttons layout & text properties
                Assert(controller.heightPopupSaveBtn != null, "heightPopupSaveBtn must exist");
                Assert(controller.heightPopupCancelBtn != null, "heightPopupCancelBtn must exist");
                var saveTMP = controller.heightPopupSaveBtn.GetComponentInChildren<TextMeshProUGUI>();
                Assert(saveTMP != null && !saveTMP.enableWordWrapping, "Save button text must have enableWordWrapping = false to prevent vertical text stacking");
                var cancelTMP = controller.heightPopupCancelBtn.GetComponentInChildren<TextMeshProUGUI>();
                Assert(cancelTMP != null && !cancelTMP.enableWordWrapping, "Cancel button text must have enableWordWrapping = false to prevent vertical text stacking");

                RectTransform arRect = controller.heightPopupSaveBtn.transform.parent.GetComponent<RectTransform>();
                Assert(arRect != null && arRect.anchorMin.x == 0f && arRect.anchorMax.x == 1f, "Action row must span parent card width with anchorMin.x = 0 and anchorMax.x = 1");

                // Icon Logos in input sections & BMI summary
                Transform popupT = controller.heightInputPopup.transform;
                Assert(popupT.Find("Popup_Card/Height_Section/Label_Row/Icon_Logo") != null, "Height section must have Icon_Logo");
                Assert(popupT.Find("Popup_Card/Weight_Section/Label_Row/Icon_Logo") != null, "Weight section must have Icon_Logo");
                Assert(popupT.Find("Popup_Card/Age_Section/Label_Row/Icon_Logo") != null, "Age section must have Icon_Logo");
                Assert(popupT.Find("Popup_Card/Card_BmiSummary/Icon_Bmi") != null, "BMI summary card must have Icon_Bmi logo");
                var closeTMP = controller.heightPopupCloseBtn.GetComponentInChildren<TextMeshProUGUI>();
                Assert(closeTMP != null && closeTMP.text == "X", "Close button must use standard ASCII X to prevent missing glyph box");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void TestPressPlayWithoutMotionInHiddenUIModeShowsError()
        {
            var (root, controller) = CreateTestHarness();
            try
            {
                // Clear any motion frames
                controller.coachFrames = new List<KinematicRingBuffer.FrameData>();
                controller.traineeFrames = new List<KinematicRingBuffer.FrameData>();
                controller.currentCoachClip = null;
                controller.currentTraineeClip = null;

                // Enter Hide UI mode
                controller.SetUIVisibility(false);
                Assert(controller.isUIHidden == true, "UI must be hidden");

                // Press Play
                controller.Play();

                // Assertions: Should NOT play
                Assert(controller.isPlaying == false, "Playback must not start without motion frames");

                // Assertions: Floating error banner is active and visible
                Assert(controller.floatingErrorBanner != null, "floatingErrorBanner must exist");
                Assert(controller.floatingErrorBanner.gameObject.activeSelf == true, "floatingErrorBanner must be active on error in Hide UI mode");
                Assert(controller.floatingErrorText != null && controller.floatingErrorText.text.Contains("ERROR"), "floatingErrorText must contain ERROR");
                Assert(controller.playPauseButtonText != null && controller.playPauseButtonText.text.Contains("NO CLIP"), "Play button text must display NO CLIP flash warning");

                // Test clicking the floating error banner unhides the UI and dismisses the banner
                var btn = controller.floatingErrorBanner.GetComponent<Button>();
                Assert(btn != null, "floatingErrorBanner must have Button component");
                btn.onClick.Invoke();

                Assert(controller.isUIHidden == false, "Clicking floating error banner must unhide UI controls");
                Assert(controller.floatingErrorBanner.gameObject.activeSelf == false, "Floating error banner must dismiss after clicking");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void TestPressPlayWithoutMotionInUnhiddenModeShowsStatusError()
        {
            var (root, controller) = CreateTestHarness();
            try
            {
                // Clear any motion frames
                controller.coachFrames = new List<KinematicRingBuffer.FrameData>();
                controller.traineeFrames = new List<KinematicRingBuffer.FrameData>();
                controller.currentCoachClip = null;
                controller.currentTraineeClip = null;

                // UI is unhidden
                controller.SetUIVisibility(true);
                Assert(controller.isUIHidden == false, "UI must be unhidden");

                // Press Play
                controller.Play();

                // Assertions: Should NOT play
                Assert(controller.isPlaying == false, "Playback must not start without motion frames");
                Assert(controller.statusBannerText != null && controller.statusBannerText.text.Contains("ERROR"), "statusBannerText must show ERROR status");
                Assert(controller.floatingErrorBanner == null || !controller.floatingErrorBanner.gameObject.activeSelf, "Floating error banner should not be active when UI is already visible");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void TestSetAvatarVisibilityEnablesRenderersAndOffscreen()
        {
            var (root, controller) = CreateTestHarness();
            try
            {
                // Create mock avatar with mesh renderer and skinned mesh renderer
                GameObject mockCoachAvatar = new GameObject("Coach_Avatar", typeof(Animator));
                mockCoachAvatar.transform.SetParent(root.transform, false);
                controller.coachAvatarRoot = mockCoachAvatar;
                controller.coachAnimator = mockCoachAvatar.GetComponent<Animator>();

                GameObject childMesh = GameObject.CreatePrimitive(PrimitiveType.Cube);
                childMesh.transform.SetParent(mockCoachAvatar.transform, false);
                var meshRend = childMesh.GetComponent<MeshRenderer>();

                GameObject childSkinned = new GameObject("Child_Skinned", typeof(SkinnedMeshRenderer));
                childSkinned.transform.SetParent(mockCoachAvatar.transform, false);
                var smr = childSkinned.GetComponent<SkinnedMeshRenderer>();
                smr.updateWhenOffscreen = false;

                // 1. Hide avatar
                controller.SetAvatarVisibility(isCoach: true, visible: false);
                Assert(!mockCoachAvatar.activeSelf, "Avatar root must be inactive when visible = false");
                Assert(!meshRend.enabled, "MeshRenderer must be disabled when visible = false");
                Assert(!smr.enabled, "SkinnedMeshRenderer must be disabled when visible = false");

                // 2. Show avatar
                controller.SetAvatarVisibility(isCoach: true, visible: true);
                Assert(mockCoachAvatar.activeSelf, "Avatar root must be active when visible = true");
                Assert(meshRend.enabled, "MeshRenderer must be enabled when visible = true");
                Assert(smr.enabled, "SkinnedMeshRenderer must be enabled when visible = true");
                Assert(smr.updateWhenOffscreen, "SkinnedMeshRenderer must have updateWhenOffscreen = true to prevent culling");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void TestEnsureHumanoidAvatarSelfHealing()
        {
            var (root, controller) = CreateTestHarness();
            try
            {
                GameObject animGO = new GameObject("Test_Anim", typeof(Animator));
                animGO.transform.SetParent(root.transform, false);
                GameObject boneRoot = new GameObject("CC_Base_BoneRoot");
                boneRoot.transform.SetParent(animGO.transform, false);

                var anim = animGO.GetComponent<Animator>();
                Assert(anim.avatar == null, "Initial avatar must be null");

                controller.EnsureHumanoidAvatar(anim);
                if (controller.humanoidAvatarAsset != null)
                {
                    Assert(anim.avatar != null, "anim.avatar must be auto-healed from controller.humanoidAvatarAsset");
                    Assert(anim.avatar.isHuman, "Assigned avatar must be a humanoid rig");
                    Assert(anim.avatar.name.IndexOf("CC4_Dummy", StringComparison.OrdinalIgnoreCase) < 0,
                        "Soccer_Player hierarchy with CC_Base_BoneRoot must bind HD Neutral M Avatar rather than CC4_Dummy Avatar");
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void TestSplitScreenButtonIconsAndNoMissingGlyphs()
        {
            // 1. Verify CleanGlyphText removes all missing glyphs & emojis
            Assert(CoachTraineeSplitScreenController.CleanGlyphText("👁 HIDE UI  [H]") == "HIDE UI  [H]", "CleanGlyphText must strip eye emoji");
            Assert(CoachTraineeSplitScreenController.CleanGlyphText("🔓 SYNC CAMERAS: OFF") == "SYNC CAMERAS: OFF", "CleanGlyphText must strip unlock emoji");
            Assert(CoachTraineeSplitScreenController.CleanGlyphText("🔗 SYNC CAMERAS: ON") == "SYNC CAMERAS: ON", "CleanGlyphText must strip link emoji");
            Assert(CoachTraineeSplitScreenController.CleanGlyphText("↺ RESET VIEWS") == "RESET VIEWS", "CleanGlyphText must strip circular arrow");
            Assert(CoachTraineeSplitScreenController.CleanGlyphText("↺ RESET SESSION") == "RESET SESSION", "CleanGlyphText must strip circular arrow");
            Assert(CoachTraineeSplitScreenController.CleanGlyphText("📂 LOAD COACH MOTION") == "LOAD COACH MOTION", "CleanGlyphText must strip folder emoji");
            Assert(CoachTraineeSplitScreenController.CleanGlyphText("📂 LOAD TRAINEE MOTION") == "LOAD TRAINEE MOTION", "CleanGlyphText must strip folder emoji");
            Assert(CoachTraineeSplitScreenController.CleanGlyphText("🗎 No .LSC Motion Clip Loaded") == "No .LSC Motion Clip Loaded", "CleanGlyphText must strip document emoji");
            Assert(CoachTraineeSplitScreenController.CleanGlyphText("☐ FRAME") == "FRAME", "CleanGlyphText must strip square tofu");

            // 2. Verify LoadIconSprite loads all required icon sprites
            string[] requiredIcons = new string[]
            {
                "icon_folder", "icon_eye", "icon_eye_closed", "icon_link", "icon_sync",
                "icon_unlink", "icon_unsync", "icon_reset", "icon_frame", "icon_rot_left",
                "icon_rot_right", "icon_close", "icon_doc", "icon_biometric_height",
                "icon_biometric_weight", "icon_biometric_age", "icon_biometric_bmi"
            };
            foreach (var iconName in requiredIcons)
            {
                Sprite sp = CoachTraineeSplitScreenController.LoadIconSprite(iconName);
                Assert(sp != null, $"LoadIconSprite must find and load '{iconName}' sprite");
            }

            // 3. Test AttachOrUpdateButtonIcon on a mock button
            GameObject canvasGO = new GameObject("TestCanvas", typeof(RectTransform), typeof(Canvas));
            try
            {
                GameObject btnGO = new GameObject("Btn_TestLoadMotion", typeof(RectTransform), typeof(Image), typeof(Button));
                btnGO.transform.SetParent(canvasGO.transform, false);

                CoachTraineeSplitScreenController.AttachOrUpdateButtonIcon(
                    btnGO,
                    "icon_folder",
                    Color.white,
                    "📂 LOAD COACH MOTION",
                    Color.white,
                    14f,
                    6f
                );

                Transform rowT = btnGO.transform.Find("Content_Row");
                Assert(rowT != null, "Button must have a Content_Row container");

                Transform iconT = rowT.Find("Icon");
                Assert(iconT != null, "Content_Row must have an Icon child");
                Image img = iconT.GetComponent<Image>();
                Assert(img != null && img.sprite != null, "Icon must have an Image component with assigned sprite");
                Assert(img.sprite.name == "icon_folder", "Icon sprite must be icon_folder");

                TextMeshProUGUI tmp = btnGO.GetComponentInChildren<TextMeshProUGUI>();
                Assert(tmp != null, "Button must have a TextMeshProUGUI component");
                Assert(tmp.text == "LOAD COACH MOTION", "Text must be cleaned of emojis");
                Assert(!tmp.text.Contains("📂") && !tmp.text.Contains("☐"), "Text must not contain missing glyphs or emojis");

                // 4. Test pure icon button (Rotate Left)
                GameObject rotBtnGO = new GameObject("Btn_RotLeft", typeof(RectTransform), typeof(Image), typeof(Button));
                rotBtnGO.transform.SetParent(canvasGO.transform, false);

                CoachTraineeSplitScreenController.AttachOrUpdateButtonIcon(
                    rotBtnGO,
                    "icon_rot_left",
                    Color.white,
                    "",
                    Color.white,
                    14f,
                    0f
                );

                Transform rotIconT = rotBtnGO.transform.Find("Icon");
                Assert(rotIconT != null, "Pure icon button must have a direct centered Icon child");
                Image rotImg = rotIconT.GetComponent<Image>();
                Assert(rotImg != null && rotImg.sprite != null && rotImg.sprite.name == "icon_rot_left",
                    "Rotate left button must have icon_rot_left sprite");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(canvasGO);
            }
        }

        private static void TestSplitScreenDualViewportIsolationAndOrbitRotation()
        {
            var (root, controller) = CreateTestHarness();
            try
            {
                var traineeOrbit = controller.traineeCamera.gameObject.AddComponent<SplitScreenOrbitCamera>();
                var coachOrbit = controller.coachCamera.gameObject.AddComponent<SplitScreenOrbitCamera>();
                controller.traineeOrbitCam = traineeOrbit;
                controller.coachOrbitCam = coachOrbit;

                controller.AutoBindReferencesIfMissing();
                controller.SetAvatarVisibility(isCoach: true, visible: true);
                controller.SetAvatarVisibility(isCoach: false, visible: true);

                // 1. Verify avatars are assigned to distinct isolated layers
                Assert(controller.traineeAvatarRoot.layer == CoachTraineeSplitScreenController.TraineeStudioLayer,
                    "Trainee avatar must be on TraineeStudioLayer");
                Assert(controller.coachAvatarRoot.layer == CoachTraineeSplitScreenController.CoachStudioLayer,
                    "Coach avatar must be on CoachStudioLayer");

                // 2. Verify each camera's culling mask excludes the opposite studio layer and includes its own
                int traineeMask = controller.traineeCamera.cullingMask;
                int coachMask = controller.coachCamera.cullingMask;

                Assert((traineeMask & (1 << CoachTraineeSplitScreenController.TraineeStudioLayer)) != 0,
                    "Trainee camera must render TraineeStudioLayer");
                Assert((traineeMask & (1 << CoachTraineeSplitScreenController.CoachStudioLayer)) == 0,
                    "Trainee camera must NOT render CoachStudioLayer");

                Assert((coachMask & (1 << CoachTraineeSplitScreenController.CoachStudioLayer)) != 0,
                    "Coach camera must render CoachStudioLayer");
                Assert((coachMask & (1 << CoachTraineeSplitScreenController.TraineeStudioLayer)) == 0,
                    "Coach camera must NOT render TraineeStudioLayer");

                // 3. Verify 360-degree camera orbit rotation works intact
                float initialTraineeYaw = traineeOrbit.targetYaw;
                traineeOrbit.OrbitCamera(90f, 15f);
                Assert(Mathf.Approximately(traineeOrbit.targetYaw, initialTraineeYaw + 90f),
                    "Trainee orbit camera must rotate freely around trainee");

                float initialCoachYaw = coachOrbit.targetYaw;
                coachOrbit.OrbitCamera(-90f, 10f);
                Assert(Mathf.Approximately(coachOrbit.targetYaw, initialCoachYaw - 90f),
                    "Coach orbit camera must rotate freely around coach");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void TestCameraZoomsToFeetAtBottomAndFramesUserHeight()
        {
            var (root, controller) = CreateTestHarness();
            try
            {
                controller.traineeCamera.fieldOfView = 60f;
                controller.coachCamera.fieldOfView = 60f;
                controller.traineeAvatarRoot.transform.position = new Vector3(-20f, 0f, 0f);
                controller.coachAvatarRoot.transform.position = new Vector3(20f, 0f, 0f);

                var traineeOrbit = controller.traineeCamera.gameObject.AddComponent<SplitScreenOrbitCamera>();
                var coachOrbit = controller.coachCamera.gameObject.AddComponent<SplitScreenOrbitCamera>();
                traineeOrbit.target = controller.traineeAvatarRoot.transform;
                coachOrbit.target = controller.coachAvatarRoot.transform;
                controller.traineeOrbitCam = traineeOrbit;
                controller.coachOrbitCam = coachOrbit;

                // Set Trainee height to 175 cm and Coach height to 180 cm
                controller.SetTraineeHeight(175f);
                controller.SetCoachHeight(180f);

                // Verify camera distance and focusOffset.y calculation
                // For 1.75m height + 0.25m top margin = 2.00m total span -> focusOffset.y = 1.00m, halfSpan = 1.00m
                Assert(Mathf.Abs(traineeOrbit.focusOffset.y - 1.00f) < 0.01f,
                    $"Trainee focusOffset.y should be ~1.00m, got {traineeOrbit.focusOffset.y}");
                Assert(traineeOrbit.distance < 2.2f,
                    $"Trainee camera must zoom in tightly (<2.2m) to frame user height, got {traineeOrbit.distance}");

                // Position camera at its framed transform and verify viewport projections of feet (y=0) and head (y=height)
                Vector3 traineeFeetWorld = new Vector3(-20f, 0f, 0f);
                Vector3 traineeHeadWorld = new Vector3(-20f, 1.75f, 0f);

                Vector3 pivot = traineeFeetWorld + traineeOrbit.focusOffset;
                Quaternion rot = Quaternion.Euler(traineeOrbit.defaultPitch, 0f, 0f);
                controller.traineeCamera.transform.rotation = rot;
                controller.traineeCamera.transform.position = pivot - (rot * Vector3.forward * traineeOrbit.distance);

                Vector3 feetVp = controller.traineeCamera.WorldToViewportPoint(traineeFeetWorld);
                Vector3 headVp = controller.traineeCamera.WorldToViewportPoint(traineeHeadWorld);

                Assert(Mathf.Abs(feetVp.y) < 0.02f,
                    $"Feet must align with the bottom of the camera view (viewport.y == 0), got {feetVp.y:F3}");
                Assert(headVp.y > 0.82f && headVp.y < 0.98f,
                    $"Head height must fill the top of the camera view (0.82 < viewport.y < 0.98), got {headVp.y:F3}");

                // Verify updating athlete height dynamically adjusts camera zoom framing
                controller.SetTraineeHeight(200f);
                Assert(traineeOrbit.focusOffset.y > 1.10f,
                    "Increasing athlete height to 200 cm must elevate focusOffset.y to keep feet at bottom of view");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
                PlayerPrefs.DeleteKey(CoachTraineeSplitScreenController.PREF_KEY_TRAINEE_HEIGHT);
                PlayerPrefs.DeleteKey(CoachTraineeSplitScreenController.PREF_KEY_COACH_HEIGHT);
            }
        }

        private static void TestCameraLockedWhenNoMotionImported()
        {
            var (root, controller) = CreateTestHarness();
            try
            {
                var traineeOrbit = controller.traineeCamera.gameObject.AddComponent<SplitScreenOrbitCamera>();
                var coachOrbit = controller.coachCamera.gameObject.AddComponent<SplitScreenOrbitCamera>();
                controller.traineeOrbitCam = traineeOrbit;
                controller.coachOrbitCam = coachOrbit;

                // Clear all motion clips and frames
                controller.currentTraineeClip = null;
                controller.currentCoachClip = null;
                controller.traineeFrames.Clear();
                controller.coachFrames.Clear();
                controller.EnsureEmptyPromptsExist();
                controller.UpdatePromptVisibility();

                // 1. Empty state warnings must remain visible
                Assert(controller.traineePrompt != null && controller.traineePrompt.activeSelf,
                    "Trainee empty state warning must remain visible when no motion is imported");
                Assert(controller.coachPrompt != null && controller.coachPrompt.activeSelf,
                    "Coach empty state warning must remain visible when no motion is imported");

                // 2. HasMotionImported() must be false for both cameras
                Assert(!traineeOrbit.HasMotionImported(), "Trainee camera HasMotionImported() must be false when no motion is imported");
                Assert(!coachOrbit.HasMotionImported(), "Coach camera HasMotionImported() must be false when no motion is imported");

                // 3. Attempting to turn, pan, zoom, or change presets when no motion is imported must do nothing
                float startTraineeYaw = traineeOrbit.targetYaw;
                float startTraineePitch = traineeOrbit.targetPitch;
                float startTraineeDist = traineeOrbit.targetDistance;
                Vector3 startTraineePan = traineeOrbit.targetPanOffset;

                traineeOrbit.OrbitCamera(90f, 25f);
                traineeOrbit.PanCamera(1.5f, 1.5f);
                traineeOrbit.ZoomCamera(-1.0f);
                traineeOrbit.CopyAnglesFrom(180f, 30f);

                Assert(Mathf.Approximately(traineeOrbit.targetYaw, startTraineeYaw),
                    "Trainee camera yaw must NOT change when no motion is imported");
                Assert(Mathf.Approximately(traineeOrbit.targetPitch, startTraineePitch),
                    "Trainee camera pitch must NOT change when no motion is imported");
                Assert(Mathf.Approximately(traineeOrbit.targetDistance, startTraineeDist),
                    "Trainee camera distance must NOT change when no motion is imported");
                Assert(traineeOrbit.targetPanOffset == startTraineePan,
                    "Trainee camera pan offset must NOT change when no motion is imported");

                // 4. Import motion ONLY for Coach and verify Coach camera can now turn while Trainee camera remains locked
                controller.currentCoachClip = new LeSoCoClip();
                controller.coachFrames.Add(new KinematicRingBuffer.FrameData());
                controller.UpdatePromptVisibility();

                Assert(coachOrbit.HasMotionImported(), "Coach camera HasMotionImported() must be true after importing coach motion");
                Assert(!traineeOrbit.HasMotionImported(), "Trainee camera HasMotionImported() must remain false");
                Assert(controller.traineePrompt.activeSelf, "Trainee warning prompt must remain visible");

                float startCoachYaw = coachOrbit.targetYaw;
                coachOrbit.OrbitCamera(45f, 10f);
                Assert(Mathf.Approximately(coachOrbit.targetYaw, startCoachYaw + 45f),
                    "Coach camera must turn normally once Coach motion is imported");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void TestDedicatedDualTimelineBarsWithoutTrimAndSharedPlayControl()
        {
            var (root, controller) = CreateTestHarness();
            try
            {
                controller.EnsureDualTimelineBars();

                Assert(controller.traineeTimelineBar != null && controller.coachTimelineBar != null,
                    "Both Trainee and Coach must have dedicated SplitScreenTimelineBar instances.");
                Assert(!controller.traineeTimelineBar.IsCoach && controller.coachTimelineBar.IsCoach,
                    "Trainee timeline bar IsCoach must be false and Coach timeline bar IsCoach must be true.");
                Assert(controller.traineeTimelineBar.FilmstripSlots.Count == SplitScreenTimelineBar.ThumbnailCount &&
                       controller.coachTimelineBar.FilmstripSlots.Count == SplitScreenTimelineBar.ThumbnailCount,
                    "Both timeline bars must contain filmstrip thumbnail slots.");

                var traineeSlotRt = controller.traineeTimelineBar.transform.parent.GetComponent<RectTransform>();
                var coachSlotRt = controller.coachTimelineBar.transform.parent.GetComponent<RectTransform>();
                Assert(traineeSlotRt != null && coachSlotRt != null &&
                       traineeSlotRt.offsetMax.x <= -CoachTraineeSplitScreenController.TimelineCenterHalfGap &&
                       coachSlotRt.offsetMin.x >= CoachTraineeSplitScreenController.TimelineCenterHalfGap,
                    "Trainee and Coach timeline slots must maintain a visible center gap.");

                // Verify NO trimming controls exist on either dedicated bar
                Assert(controller.traineeTimelineBar.transform.Find("Marker_In") == null &&
                       controller.traineeTimelineBar.transform.Find("Marker_Out") == null &&
                       controller.coachTimelineBar.transform.Find("Marker_In") == null &&
                       controller.coachTimelineBar.transform.Find("Marker_Out") == null,
                    "Split Screen timeline bars must NOT expose trim markers.");

                // Populate separate Trainee (60f @ 60fps = 1.0s) and Coach (120f @ 60fps = 2.0s) clips
                var traineeClip = new LeSoCoClip();
                traineeClip.metadata.title = "Trainee_Kick";
                traineeClip.metadata.fps = 60f;
                var coachClip = new LeSoCoClip();
                coachClip.metadata.title = "Coach_Benchmark";
                coachClip.metadata.fps = 60f;

                var tFrames = new List<KinematicRingBuffer.FrameData>();
                for (int i = 0; i < 61; i++) tFrames.Add(new KinematicRingBuffer.FrameData());
                var cFrames = new List<KinematicRingBuffer.FrameData>();
                for (int i = 0; i < 121; i++) cFrames.Add(new KinematicRingBuffer.FrameData());

                controller.currentTraineeClip = traineeClip;
                controller.traineeFrames = tFrames;
                controller.currentCoachClip = coachClip;
                controller.coachFrames = cFrames;

                controller.UpdateAllUI();

                var tEndTick = controller.traineeTimelineBar.transform.Find("Timeline_Ruler/Tick_4")?.GetComponent<TextMeshProUGUI>();
                var cEndTick = controller.coachTimelineBar.transform.Find("Timeline_Ruler/Tick_4")?.GetComponent<TextMeshProUGUI>();
                Assert(tEndTick != null && tEndTick.text == "1.0s",
                    $"Trainee ruler end tick should show 1.0s, got '{tEndTick?.text}'.");
                Assert(cEndTick != null && cEndTick.text == "2.0s",
                    $"Coach ruler end tick should show 2.0s, got '{cEndTick?.text}'.");

                // Shared play control drives both playheads (with Sync Offset applied to Coach)
                controller.ScrubToFrame(30);
                Assert(Mathf.Approximately(controller.traineeTimelineBar.SliderComponent.value, 30f),
                    $"Trainee timeline playhead should be at frame 30, got {controller.traineeTimelineBar.SliderComponent.value}.");
                Assert(Mathf.Approximately(controller.coachTimelineBar.SliderComponent.value, 30f),
                    $"Coach timeline playhead should be at frame 30, got {controller.coachTimelineBar.SliderComponent.value}.");

                controller.SetCoachOffset(15);
                Assert(Mathf.Approximately(controller.traineeTimelineBar.SliderComponent.value, 30f),
                    "Trainee timeline playhead must remain at frame 30 after SetCoachOffset(15).");
                Assert(Mathf.Approximately(controller.coachTimelineBar.SliderComponent.value, 45f),
                    $"Coach timeline playhead must reflect +15f offset (frame 45), got {controller.coachTimelineBar.SliderComponent.value}.");

                // Scrubbing Coach timeline directly moves Coach to frame 60 and Trainee in sync (60 - 15 = 45)
                controller.coachTimelineBar.SliderComponent.value = 60f;
                Assert(controller.currentFrame == 45,
                    $"Scrubbing Coach bar to 60 with +15 offset must move shared currentFrame to 45, got {controller.currentFrame}.");
                Assert(Mathf.Approximately(controller.traineeTimelineBar.SliderComponent.value, 45f),
                    $"Trainee bar must move to 45 when Coach bar is scrubbed to 60, got {controller.traineeTimelineBar.SliderComponent.value}.");

                // Both dedicated timeline bars remain active in hidden UI mode alongside Play button
                controller.ApplyUIVisibilityImmediate(false);
                Assert(controller.traineeTimelineBar.gameObject.activeSelf && controller.coachTimelineBar.gameObject.activeSelf,
                    "Both dedicated timeline bars must remain visible in hidden UI mode.");
                Assert(controller.playPauseButton.gameObject.activeSelf,
                    "Shared play control must remain visible in hidden UI mode.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void Assert(bool condition, string message)
        {
            if (!condition) throw new Exception(message);
        }
    }
}
