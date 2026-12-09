using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using LeSoCo.UI;

namespace LeSoCo.EditorScripts
{
    /// <summary>
    /// Automated Editor verification suite for the Apple Dark Pro Studio Stage UI overhaul.
    /// Verifies hierarchy, zero legacy chrome, controller bindings, tab switching/collapse,
    /// non-overlapping bounds & open 3D viewport ratio, Jog Popover & Zen Mode, tutorial spotlight targets,
    /// and CoachUISessionSnapshot persistence/restore.
    /// </summary>
    public static class AppleStudioUITests
    {
        [MenuItem("LeSoCo/Run Apple Studio UI Tests", false, 102)]
        public static void RunAllTests()
        {
            Debug.Log("=========================================================");
            Debug.Log("[TEST RUNNER] Starting Apple Dark Pro Studio UI Test Suite...");
            Debug.Log("=========================================================");

            int passed = 0;
            int failed = 0;

            Test("Apple Studio Build Creates Expected 3-Zone Hierarchy Without Legacy Chrome", TestAppleStudioBuildCreatesExpectedHierarchy, ref passed, ref failed);
            Test("All Runtime Controller References Are Cleanly Bound", TestAllControllerReferencesBound, ref passed, ref failed);
            Test("Segmented Tab Switching And Active-Tab Collapse", TestTabSwitchingAndSideSheetCollapse, ref passed, ref failed);
            Test("Primary Containers Do Not Overlap And Leave >=70% 3D Stage Open", TestNoOverlappingPrimaryContainersAndClearCenterStage, ref passed, ref failed);
            Test("Jog Popover Toggle And Zen Mode Overlay Work Cleanly", TestJogPopoverToggleAndZenMode, ref passed, ref failed);
            Test("Onboarding Tutorial Targets Resolve To Live Apple Studio Objects", TestOnboardingTutorialTargetsResolve, ref passed, ref failed);
            Test("Session Snapshot Captures And Restores Studio Tab, Side Sheet & Jog Popover", TestSessionSnapshotCapturesAndRestoresStudioTab, ref passed, ref failed);

            Debug.Log("=========================================================");
            Debug.Log($"[APPLE UI TEST SUMMARY] Total: {passed + failed} | Passed: {passed} | Failed: {failed}");
            Debug.Log("=========================================================");

            if (failed > 0)
            {
                Debug.LogError($"[APPLE UI TEST SUITE] FAILED with {failed} failures.");
                if (Application.isBatchMode) EditorApplication.Exit(1);
            }
            else
            {
                Debug.Log("<color=green>[APPLE UI TEST SUITE] ALL APPLE STUDIO UI TESTS PASSED!</color>");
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

        private static void Assert(bool condition, string message)
        {
            if (!condition) throw new Exception(message);
        }

        private static Canvas CreateCleanTestSceneAndBuild()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            MasterUIBuilder.RebuildAll();
            Canvas canvas = UnityEngine.Object.FindFirstObjectByType<Canvas>();
            Assert(canvas != null, "Canvas should exist after MasterUIBuilder.RebuildAll().");
            RectTransform cRect = canvas.GetComponent<RectTransform>();
            cRect.sizeDelta = new Vector2(1920f, 1080f);
            Canvas.ForceUpdateCanvases();
            return canvas;
        }

        private static void TestAppleStudioBuildCreatesExpectedHierarchy()
        {
            Canvas canvas = CreateCleanTestSceneAndBuild();

            Assert(canvas.transform.Find("Top_Studio_Bar") != null, "Top_Studio_Bar should exist.");
            Assert(canvas.transform.Find("Side_Sheet") != null, "Side_Sheet should exist.");
            Assert(canvas.transform.Find("Btn_DrawerExpand") != null, "Btn_DrawerExpand should exist.");
            Assert(canvas.transform.Find("Bottom_Playback_Dock") != null, "Bottom_Playback_Dock should exist.");
            Assert(canvas.transform.Find("Jog_Popover") != null, "Jog_Popover should exist.");

            // Legacy desktop clutter must not exist
            Assert(canvas.transform.Find("ParkingLot_2x2") == null, "Legacy ParkingLot_2x2 should not exist.");
            Assert(canvas.transform.Find("Global_Toolbar") == null, "Legacy Global_Toolbar should not exist.");
            Assert(canvas.transform.Find("Workspace_Menu_AutoBuilt") == null, "Legacy Workspace_Menu_AutoBuilt should not exist.");
            Assert(canvas.transform.Find("RecordingDashboard_AutoBuilt") == null, "Legacy RecordingDashboard_AutoBuilt should not exist.");
            Assert(canvas.transform.Find("Analytics_Dashboard_AutoBuilt") == null, "Legacy Analytics_Dashboard_AutoBuilt should not exist.");
            Assert(canvas.transform.Find("Annotation_Toolbox_AutoBuilt") == null, "Legacy Annotation_Toolbox_AutoBuilt should not exist.");
            Assert(canvas.transform.Find("Timeline_Collapsible") == null, "Legacy Timeline_Collapsible should not exist.");
            Assert(canvas.transform.Find("JVC_SubPanel") == null, "Legacy JVC_SubPanel should not exist.");

            // No cryptic Pin_Btn or TearOff_Btn anywhere
            Transform[] all = canvas.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < all.Length; i++)
            {
                Assert(all[i].name != "Pin_Btn", "Legacy Pin_Btn chrome should not exist.");
                Assert(all[i].name != "TearOff_Btn", "Legacy TearOff_Btn chrome should not exist.");
            }
        }

        private static void TestAllControllerReferencesBound()
        {
            CreateCleanTestSceneAndBuild();

            var nav = UnityEngine.Object.FindFirstObjectByType<StudioNavigationController>(FindObjectsInactive.Include);
            Assert(nav != null, "StudioNavigationController should exist.");
            Assert(nav.topBarRect != null && nav.sideSheetRect != null && nav.bottomDockRect != null, "Primary layout rects must be bound.");
            Assert(nav.tabButtons != null && nav.tabButtons.Length == 4, "4 mode tab buttons must exist.");
            Assert(nav.tabContainers != null && nav.tabContainers.Length == 4, "4 tab containers must exist.");
            for (int i = 0; i < 4; i++)
            {
                Assert(nav.tabButtons[i] != null, $"tabButtons[{i}] must be bound.");
                Assert(nav.tabContainers[i] != null, $"tabContainers[{i}] must be bound.");
            }
            Assert(nav.splitViewButton != null && nav.videoEditorButton != null && nav.guideButton != null && nav.zenModeButton != null && nav.quitButton != null,
                "All top quick action buttons must be bound.");
            Assert(nav.drawerCollapseButton != null && nav.drawerExpandButton != null, "Drawer collapse and expand buttons must be bound.");
            Assert(nav.jogPopoverRoot != null && nav.jogPopoverToggleButton != null, "Jog popover references must be bound.");

            var rec = UnityEngine.Object.FindFirstObjectByType<RecordingDashboardPanel>(FindObjectsInactive.Include);
            Assert(rec != null, "RecordingDashboardPanel should exist.");
            Assert(rec.traineeModeButton != null && rec.coachModeButton != null, "Role segmented buttons must be bound.");
            Assert(rec.recordButton != null && rec.stopButton != null && rec.playButton != null, "Transport hero buttons must be bound.");
            Assert(rec.polishButton == null && rec.compareButton == null && rec.resetButton != null, "New Session button must be bound and removed Smoothed/Compare buttons must be null.");
            Assert(rec.titleInput != null && rec.athleteInput != null && rec.saveButton != null && rec.loadButton != null && rec.folderButton != null && rec.loadDropdown != null,
                "Clip form and library controls must be bound.");
            Assert(rec.exportPdfButton != null, "Capture tab Export PDF button must be bound.");
            Assert(rec.statusText != null && rec.currentlyLoadedText != null, "Status texts must be bound.");
            Assert(rec.statusText.alignment == TMPro.TextAlignmentOptions.Center, "Status text must be centered.");

            var replay = UnityEngine.Object.FindFirstObjectByType<ReplayControllerPanel>(FindObjectsInactive.Include);
            Assert(replay != null, "ReplayControllerPanel should exist.");
            Assert(replay.timelineSlider != null && replay.frameText != null && replay.playPauseButton != null && replay.playPauseText != null,
                "Bottom playback dock core controls must be bound.");
            Assert(replay.stepBackButton != null && replay.stepForwardButton != null, "Single-frame step buttons must be bound.");
            Assert(replay.prevAnnotationBtn != null && replay.nextAnnotationBtn != null && replay.annotationTitleText != null && replay.tagPoseBtn != null && replay.rawDataToggle != null,
                "Annotation nav, tag pose, and Raw IMU toggle must be bound.");

            var anno = UnityEngine.Object.FindFirstObjectByType<AnnotationToolboxPanel>(FindObjectsInactive.Include);
            Assert(anno != null, "AnnotationToolboxPanel should exist.");
            Assert(anno.snapshotButton != null && anno.titleInput != null && anno.commentInput != null && anno.saveButton != null,
                "Annotation toolbox controls must be bound.");

            var analytics = UnityEngine.Object.FindFirstObjectByType<AnalyticsDashboardPanel>(FindObjectsInactive.Include);
            Assert(analytics != null, "AnalyticsDashboardPanel should exist.");
            Assert(analytics.coachShoulderText != null && analytics.traineeShoulderText != null && analytics.coachArmText != null && analytics.traineeArmText != null && analytics.feedbackText != null,
                "Analytics texts must be bound.");
            Assert(analytics.coachShoulderBarFill != null && analytics.traineeShoulderBarFill != null && analytics.coachArmBarFill != null && analytics.traineeArmBarFill != null,
                "Analytics SDF progress bars must be bound.");
            Assert(analytics.exportPdfButton != null, "Metrics tab Export PDF button must be bound.");

            var ws = UnityEngine.Object.FindFirstObjectByType<WorkspaceMenuController>(FindObjectsInactive.Include);
            Assert(ws != null, "WorkspaceMenuController should exist.");
            Assert(ws.foldAllBtn != null && ws.unfoldAllBtn != null && ws.zenModeBtn != null && ws.tutorialBtn != null && ws.videoEditorBtn != null && ws.splitScreenBtn != null && ws.quitAppBtn != null && ws.rawImuToggle != null,
                "Workspace menu controls including RAW IMU toggle must be bound.");
            Assert(ws.presetDropdown != null && ws.loadBtn != null && ws.newPresetInput != null && ws.saveBtn != null && ws.deleteBtn != null,
                "Workspace preset controls must be bound.");
        }

        private static void TestTabSwitchingAndSideSheetCollapse()
        {
            CreateCleanTestSceneAndBuild();
            var nav = UnityEngine.Object.FindFirstObjectByType<StudioNavigationController>(FindObjectsInactive.Include);

            // Initial state: Capture open
            Assert(nav.IsSideSheetOpen && nav.ActiveTab == StudioTab.Capture, "Capture tab should start open.");
            Assert(!nav.drawerExpandButton.gameObject.activeSelf, "Expand arrow should be hidden when side sheet is open.");
            AssertOnlyTabActive(nav, 0);

            // Switch to Annotate
            nav.OnTabButtonClicked(StudioTab.Annotate);
            Assert(nav.IsSideSheetOpen && nav.ActiveTab == StudioTab.Annotate, "Annotate tab should become active.");
            AssertOnlyTabActive(nav, 1);

            // Switch to Metrics
            nav.OnTabButtonClicked(StudioTab.Metrics);
            Assert(nav.IsSideSheetOpen && nav.ActiveTab == StudioTab.Metrics, "Metrics tab should become active.");
            AssertOnlyTabActive(nav, 2);

            // Switch to More
            nav.OnTabButtonClicked(StudioTab.More);
            Assert(nav.IsSideSheetOpen && nav.ActiveTab == StudioTab.More, "More tab should become active.");
            AssertOnlyTabActive(nav, 3);

            // Re-clicking active tab collapses Side Sheet and shows expand arrow
            nav.OnTabButtonClicked(StudioTab.More);
            Assert(!nav.IsSideSheetOpen, "Clicking active tab again should collapse the side sheet.");
            Assert(!nav.sideSheetCanvasGroup.blocksRaycasts, "Collapsed side sheet must not block 3D viewport raycasts.");
            Assert(nav.drawerExpandButton.gameObject.activeSelf, "Expand arrow should pop up when side sheet is collapsed.");

            // Clicking expand arrow re-opens Side Sheet on the active tab (More)
            nav.drawerExpandButton.onClick.Invoke();
            Assert(nav.IsSideSheetOpen && nav.ActiveTab == StudioTab.More, "Expand arrow should re-open side sheet on active tab.");
            Assert(!nav.drawerExpandButton.gameObject.activeSelf, "Expand arrow should hide after re-opening side sheet.");

            // Clicking collapse arrow closes Side Sheet and shows expand arrow
            nav.drawerCollapseButton.onClick.Invoke();
            Assert(!nav.IsSideSheetOpen, "Collapse arrow should close the side sheet.");
            Assert(nav.drawerExpandButton.gameObject.activeSelf, "Expand arrow should pop up after clicking collapse arrow.");

            // Clicking Capture re-opens on Capture tab and hides expand arrow
            nav.OnTabButtonClicked(StudioTab.Capture);
            Assert(nav.IsSideSheetOpen && nav.ActiveTab == StudioTab.Capture, "Clicking Capture should re-open side sheet on Capture.");
            Assert(!nav.drawerExpandButton.gameObject.activeSelf, "Expand arrow should hide when Capture tab re-opens side sheet.");
            AssertOnlyTabActive(nav, 0);
        }

        private static void AssertOnlyTabActive(StudioNavigationController nav, int activeIdx)
        {
            for (int i = 0; i < nav.tabContainers.Length; i++)
            {
                bool expected = (i == activeIdx);
                Assert(nav.tabContainers[i].activeSelf == expected,
                    $"Tab container {i} ({nav.tabContainers[i].name}) expected active={expected}, got {nav.tabContainers[i].activeSelf}.");
            }
        }

        private static void TestNoOverlappingPrimaryContainersAndClearCenterStage()
        {
            Canvas canvas = CreateCleanTestSceneAndBuild();
            RectTransform canvasRect = canvas.GetComponent<RectTransform>();
            var nav = UnityEngine.Object.FindFirstObjectByType<StudioNavigationController>(FindObjectsInactive.Include);

            Rect topR = GetRectInCanvasSpace(nav.topBarRect, canvasRect);
            Rect sheetR = GetRectInCanvasSpace(nav.sideSheetRect, canvasRect);
            Rect dockR = GetRectInCanvasSpace(nav.bottomDockRect, canvasRect);

            Assert(!topR.Overlaps(sheetR), $"Top_Studio_Bar ({topR}) must not overlap Side_Sheet ({sheetR}).");
            Assert(!topR.Overlaps(dockR), $"Top_Studio_Bar ({topR}) must not overlap Bottom_Playback_Dock ({dockR}).");
            Assert(!sheetR.Overlaps(dockR), $"Side_Sheet ({sheetR}) must not overlap Bottom_Playback_Dock ({dockR}).");

            float totalArea = canvasRect.rect.width * canvasRect.rect.height;
            float uiArea = (topR.width * topR.height) + (sheetR.width * sheetR.height) + (dockR.width * dockR.height);
            float openRatio = 1f - (uiArea / totalArea);
            Assert(openRatio >= 0.70f, $"Open 3D viewport ratio should be >= 70%, got {openRatio * 100f:F1}% (UI area={uiArea:F0}, total={totalArea:F0}).");
        }

        private static Rect GetRectInCanvasSpace(RectTransform rt, RectTransform canvasRect)
        {
            Vector3[] corners = new Vector3[4];
            rt.GetWorldCorners(corners);
            Vector2 min = new Vector2(float.MaxValue, float.MaxValue);
            Vector2 max = new Vector2(float.MinValue, float.MinValue);
            for (int i = 0; i < 4; i++)
            {
                Vector3 local = canvasRect.InverseTransformPoint(corners[i]);
                min.x = Mathf.Min(min.x, local.x);
                min.y = Mathf.Min(min.y, local.y);
                max.x = Mathf.Max(max.x, local.x);
                max.y = Mathf.Max(max.y, local.y);
            }
            return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
        }

        private static void TestJogPopoverToggleAndZenMode()
        {
            CreateCleanTestSceneAndBuild();
            var nav = UnityEngine.Object.FindFirstObjectByType<StudioNavigationController>(FindObjectsInactive.Include);
            var wm = UnityEngine.Object.FindFirstObjectByType<WorkspaceManager>(FindObjectsInactive.Include);

            Assert(!nav.IsJogPopoverOpen && !nav.jogPopoverRoot.activeSelf, "Jog_Popover should start closed.");
            Assert(nav.jogPopoverToggleText != null && nav.jogPopoverToggleText.text == "Speed", "Speed toggle button should display 'Speed'.");
            Assert(nav.jogPopoverChevronRect != null && Mathf.Abs(nav.jogPopoverChevronRect.localEulerAngles.z) < 1f, "Speed chevron should point down when closed.");
            var speedCtrl = nav.jogPopoverRoot.GetComponent<JvcSpeedDropdownController>();
            Assert(speedCtrl != null && speedCtrl.optionButtons.Count == JvcSpeedDropdownController.DefaultEntries.Length, "JvcSpeedDropdownController should be attached with all speed options.");

            nav.ToggleJogPopover();
            Assert(nav.IsJogPopoverOpen && nav.jogPopoverRoot.activeSelf, "Jog_Popover should open when toggled.");
            Assert(Mathf.Abs(Mathf.DeltaAngle(nav.jogPopoverChevronRect.localEulerAngles.z, 180f)) < 1f, "Speed chevron should flip up when open.");
            nav.ToggleJogPopover();
            Assert(!nav.IsJogPopoverOpen && !nav.jogPopoverRoot.activeSelf, "Jog_Popover should close when toggled again.");

            // Zen mode toggle
            wm.ToggleZenMode(true);
            Assert(wm.IsZenMode && wm.zenModeOverlay != null && wm.zenModeOverlay.activeSelf, "Zen Mode overlay should activate.");
            wm.ToggleZenMode(false);
            Assert(!wm.IsZenMode && !wm.zenModeOverlay.activeSelf, "Zen Mode overlay should deactivate.");
        }

        private static void TestOnboardingTutorialTargetsResolve()
        {
            CreateCleanTestSceneAndBuild();
            var tut = UnityEngine.Object.FindFirstObjectByType<OnboardingTutorialController>(FindObjectsInactive.Include);
            Assert(tut != null, "OnboardingTutorialController should exist.");
            tut.PopulateDefaultSteps();
            Assert(tut.steps != null && tut.steps.Count >= 9, $"Expected >=9 Apple Studio tutorial steps, got {tut.steps?.Count}.");

            foreach (var step in tut.steps)
            {
                if (!string.IsNullOrEmpty(step.targetObjectName))
                {
                    GameObject found = tut.FindTargetObject(step.targetObjectName);
                    Assert(found != null, $"Tutorial step '{step.stepID}' target '{step.targetObjectName}' must resolve to a live GameObject.");
                }
            }
        }

        private static void TestSessionSnapshotCapturesAndRestoresStudioTab()
        {
            CreateCleanTestSceneAndBuild();
            var nav = UnityEngine.Object.FindFirstObjectByType<StudioNavigationController>(FindObjectsInactive.Include);
            var wm = UnityEngine.Object.FindFirstObjectByType<WorkspaceManager>(FindObjectsInactive.Include);

            nav.SelectTab(StudioTab.Metrics, openSheet: false, immediate: true);
            nav.SetJogPopoverOpen(true);

            CoachUISessionSnapshot snap = WorkspaceManager.CaptureCoachUISnapshot(markPendingRestore: false);
            Assert(snap != null && snap.hasStudioNavState, "Snapshot should capture Apple Studio navigation state.");
            Assert(snap.activeStudioTabIndex == (int)StudioTab.Metrics, "Snapshot should record Metrics tab.");
            Assert(!snap.isSideSheetOpen, "Snapshot should record collapsed Side Sheet.");
            Assert(snap.isJogPopoverOpen, "Snapshot should record open Jog Popover.");

            // Mutate state, then restore
            nav.SelectTab(StudioTab.Capture, openSheet: true, immediate: true);
            nav.SetJogPopoverOpen(false);
            WorkspaceManager.ApplyCapturedCoachUISnapshot(snap, applyCameraState: false);

            Assert(nav.ActiveTab == StudioTab.Metrics, "Restored active tab should be Metrics.");
            Assert(!nav.IsSideSheetOpen, "Restored side sheet should remain collapsed.");
            Assert(nav.IsJogPopoverOpen, "Restored jog popover should remain open.");
            Assert(wm != null, "WorkspaceManager should remain valid after restore.");
        }
    }
}
