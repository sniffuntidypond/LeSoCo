using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using LeSoCo.UI;

namespace LeSoCo.EditorScripts
{
    public static class DockingSystemTests
    {
        [MenuItem("LeSoCo/Run Docking & Snapping Tests", false, 101)]
        public static void RunAllTests()
        {
            Debug.Log("=========================================================");
            Debug.Log("[TEST RUNNER] Starting Docking & Snapping Test Suite...");
            Debug.Log("=========================================================");

            int passed = 0;
            int failed = 0;

            Test("Right Snap Alignment", TestSnapRightAlignment, ref passed, ref failed);
            Test("Left Snap Alignment", TestSnapLeftAlignment, ref passed, ref failed);
            Test("Bottom Snap with Disparate Width (Wide Panel)", TestSnapBottomDisparateWidth, ref passed, ref failed);
            Test("Top Snap Alignment", TestSnapTopAlignment, ref passed, ref failed);
            Test("Disparate Heights (No Compromise)", TestDisparateHeightsNoCompromise, ref passed, ref failed);
            Test("Folded Target Snapping", TestFoldedTargetSnapping, ref passed, ref failed);
            Test("Timeline Floating & Draggable State", TestTimelineFloatingState, ref passed, ref failed);
            Test("Timeline Cannot Snap Or Attach", TestTimelineCannotSnapOrAttach, ref passed, ref failed);
            Test("Child Drag Does Not Snap Off", TestChildDragDoesNotSnapOff, ref passed, ref failed);
            Test("Tear-Off Button Detaches", TestTearOffButtonDetaches, ref passed, ref failed);
            Test("Parent Move with Children", TestParentMoveWithChildren, ref passed, ref failed);
            Test("Fold Parent Drags Bottom Child", TestFoldParentDragsBottomChild, ref passed, ref failed);
            Test("Fold Top Child Drags Bottom Parent", TestFoldTopChildDragsBottomParent, ref passed, ref failed);
            Test("Fold With Chained Children", TestFoldWithChainedChildren, ref passed, ref failed);
            Test("Fold Bottom Does Not Move Top", TestFoldBottomDoesNotMoveTop, ref passed, ref failed);
            Test("Snap Right With JVC Gap", TestSnapRightWithJVCGap, ref passed, ref failed);
            Test("JVC Unfold Pushes Right Attached Panel", TestJVCUnfoldPushesRightAttachedPanel, ref passed, ref failed);
            Test("JVC Shrink Button Folds Panel Instead Of Closing", TestJVCShrinkFoldsInsteadOfClosing, ref passed, ref failed);
            Test("Recording Dashboard Layout Fits Within Panel", TestRecordingDashboardLayoutFitsWithinPanel, ref passed, ref failed);
            Test("Recording Dashboard Displays Glow When Session Is Being Recorded", TestRecordingDashboardDisplaysGlowWhileRecording, ref passed, ref failed);
            Test("Character Foot And Toe Hitboxes Allow Annotation Placement", TestCharacterFootAnnotationRaycastHitsBothFeetAndToes, ref passed, ref failed);
            Test("More Than Three Annotations Allowed On Character Model", TestMoreThanThreeAnnotationsAllowedOnCharacterModel, ref passed, ref failed);
            Test("Coach UI Layout Preserved On Return From Split View And Motion Editor", TestCoachUILayoutPreservedOnReturnFromSplitViewAndMotionEditor, ref passed, ref failed);
            Test("Null Clip Return From Split View Preserves Pre-Existing Coach UI", TestNullClipReturnFromSplitViewPreservesPreExistingUI, ref passed, ref failed);
            Test("Legacy Motion Import Realigns Annotation Numbering And Attaches Pins To Body Parts", TestLegacyMotionImportRealignsAndAttachesAnnotationsToBodyParts, ref passed, ref failed);
            Test("Annotation Marker Numbering Does Not Shift Or Drift When Camera Turns", TestAnnotationMarkerDoesNotShiftOrDriftWhenCameraTurns, ref passed, ref failed);
            Test("Annotation Marker Numbering Remains Unclipped And Layered At Close Camera Distance", TestAnnotationMarkerNumberingVisibleWhenCameraIsClose, ref passed, ref failed);
            Test("Occluded Or Back-Facing Annotation Marker Turns Transparent And Yields Priority", TestOccludedAnnotationMarkerTurnsTransparentAndYieldsPriority, ref passed, ref failed);
            Test("MotionSaveInfoDialog Includes Tutorial '?' Button Next To Close Button", TestMotionSaveInfoDialogTutorialButton, ref passed, ref failed);
            Test("Fixed UI Layout Persists Across Restarts Strictly In Standalone .exe Mode", TestStandaloneExeOnlyUILayoutPersistence, ref passed, ref failed);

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
                Debug.Log("<color=green>[TEST SUITE] ALL DOCKING & SNAPPING TESTS PASSED!</color>");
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

        private static (GameObject canvasGO, DockingManager dm, DockablePanel pA, DockablePanel pB) CreateTestHarness(
            Vector2 sizeA, Vector2 posA, Vector2 sizeB, Vector2 posB)
        {
            GameObject canvasGO = new GameObject("TestCanvas", typeof(RectTransform), typeof(Canvas));
            Canvas canvas = canvasGO.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            RectTransform cRect = canvasGO.GetComponent<RectTransform>();
            cRect.sizeDelta = new Vector2(1920f, 1080f);

            GameObject dmGO = new GameObject("DockingManager", typeof(DockingManager));
            dmGO.transform.SetParent(canvasGO.transform, false);
            DockingManager dm = dmGO.GetComponent<DockingManager>();

            GameObject panelAGO = new GameObject("PanelA", typeof(RectTransform), typeof(DockablePanel));
            panelAGO.transform.SetParent(canvasGO.transform, false);
            RectTransform rectA = panelAGO.GetComponent<RectTransform>();
            rectA.anchorMin = new Vector2(0, 1);
            rectA.anchorMax = new Vector2(0, 1);
            rectA.pivot = new Vector2(0, 1);
            rectA.sizeDelta = sizeA;
            rectA.anchoredPosition = posA;
            DockablePanel pA = panelAGO.GetComponent<DockablePanel>();
            pA.panelRect = rectA;
            pA.expandedWidth = sizeA.x;
            pA.expandedHeight = sizeA.y;

            GameObject panelBGO = new GameObject("PanelB", typeof(RectTransform), typeof(DockablePanel));
            panelBGO.transform.SetParent(canvasGO.transform, false);
            RectTransform rectB = panelBGO.GetComponent<RectTransform>();
            rectB.anchorMin = new Vector2(0, 1);
            rectB.anchorMax = new Vector2(0, 1);
            rectB.pivot = new Vector2(0, 1);
            rectB.sizeDelta = sizeB;
            rectB.anchoredPosition = posB;
            DockablePanel pB = panelBGO.GetComponent<DockablePanel>();
            pB.panelRect = rectB;
            pB.expandedWidth = sizeB.x;
            pB.expandedHeight = sizeB.y;

            dm.RegisterPanel(pA);
            dm.RegisterPanel(pB);

            return (canvasGO, dm, pA, pB);
        }

        private static void TestSnapRightAlignment()
        {
            // Panel A: 400x480 at (100, -100). Canvas top is 0, so pos is (100, -100).
            // Panel B: 300x390 dragged near Panel A's right edge (100 + 400 = 500, placed at 520, -100)
            var harness = CreateTestHarness(new Vector2(400, 480), new Vector2(100, -100), new Vector2(300, 390), new Vector2(520, -100));
            try
            {
                DockablePanel target = harness.dm.FindSnapTarget(harness.pB, out SnapSide side, out Vector2 desiredTopLeft);
                Assert(target == harness.pA, "Expected Panel A to be snap target.");
                Assert(side == SnapSide.Right, $"Expected SnapSide.Right, got {side}.");

                harness.pB.SnapTo(target, side, desiredTopLeft);
                Assert(harness.pB.parentPanel == harness.pA, "Panel B should have parent Panel A.");
                Assert(harness.pA.childPanels.Contains(harness.pB), "Panel A should have child Panel B.");

                // In canvas coords, Panel B's left edge should be Panel A's right edge + 10 = 510
                Rect rA = DockablePanel.GetCanvasLocalRect(harness.pA.panelRect, harness.canvasGO.GetComponent<RectTransform>());
                Rect rB = DockablePanel.GetCanvasLocalRect(harness.pB.panelRect, harness.canvasGO.GetComponent<RectTransform>());

                Assert(Mathf.Abs(rB.xMin - (rA.xMax + 10f)) < 1f, $"Panel B xMin ({rB.xMin}) should be target xMax + 10 ({rA.xMax + 10f})");
                Assert(Mathf.Abs(rB.yMax - rA.yMax) < 1f, $"Panel B yMax ({rB.yMax}) should align with target yMax ({rA.yMax})");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(harness.canvasGO);
            }
        }

        private static void TestSnapLeftAlignment()
        {
            // Panel A: 400x480 at (500, -100).
            // Panel B: 300x390 dragged near Panel A's left edge (500 - 300 = 200, placed at 180, -100)
            var harness = CreateTestHarness(new Vector2(400, 480), new Vector2(500, -100), new Vector2(300, 390), new Vector2(180, -100));
            try
            {
                DockablePanel target = harness.dm.FindSnapTarget(harness.pB, out SnapSide side, out Vector2 desiredTopLeft);
                Assert(target == harness.pA, "Expected Panel A to be snap target.");
                Assert(side == SnapSide.Left, $"Expected SnapSide.Left, got {side}.");

                harness.pB.SnapTo(target, side, desiredTopLeft);

                Rect rA = DockablePanel.GetCanvasLocalRect(harness.pA.panelRect, harness.canvasGO.GetComponent<RectTransform>());
                Rect rB = DockablePanel.GetCanvasLocalRect(harness.pB.panelRect, harness.canvasGO.GetComponent<RectTransform>());

                Assert(Mathf.Abs(rB.xMax - (rA.xMin - 10f)) < 1f, $"Panel B xMax ({rB.xMax}) should be target xMin - 10 ({rA.xMin - 10f})");
                Assert(Mathf.Abs(rB.yMax - rA.yMax) < 1f, $"Panel B yMax ({rB.yMax}) should align with target yMax ({rA.yMax})");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(harness.canvasGO);
            }
        }

        private static void TestSnapBottomDisparateWidth()
        {
            // Panel A: 400x480 at (100, -100). Bottom edge is at -580.
            // Panel B: 1000x250 (Timeline!) placed near Panel A's bottom edge (100, -600).
            // In the old system, 1000px wide panel could NEVER snap below a 400px panel!
            var harness = CreateTestHarness(new Vector2(400, 480), new Vector2(100, -100), new Vector2(1000, 250), new Vector2(100, -600));
            try
            {
                DockablePanel target = harness.dm.FindSnapTarget(harness.pB, out SnapSide side, out Vector2 desiredTopLeft);
                Assert(target == harness.pA, "Expected Panel A to be snap target for 1000px wide Timeline.");
                Assert(side == SnapSide.Bottom, $"Expected SnapSide.Bottom, got {side}.");

                harness.pB.SnapTo(target, side, desiredTopLeft);

                Rect rA = DockablePanel.GetCanvasLocalRect(harness.pA.panelRect, harness.canvasGO.GetComponent<RectTransform>());
                Rect rB = DockablePanel.GetCanvasLocalRect(harness.pB.panelRect, harness.canvasGO.GetComponent<RectTransform>());

                Assert(Mathf.Abs(rB.yMax - (rA.yMin - 10f)) < 1f, $"Panel B yMax ({rB.yMax}) should be target yMin - 10 ({rA.yMin - 10f})");
                Assert(Mathf.Abs(rB.xMin - rA.xMin) < 1f, $"Panel B xMin ({rB.xMin}) should align with target xMin ({rA.xMin})");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(harness.canvasGO);
            }
        }

        private static void TestSnapTopAlignment()
        {
            // Panel A: 400x480 at (100, -500). Top edge is at -500.
            // Panel B: 300x390 dragged above Panel A. Top of Panel A is -500, bottom of Panel B at -480 (pos y = -90).
            var harness = CreateTestHarness(new Vector2(400, 480), new Vector2(100, -500), new Vector2(300, 390), new Vector2(100, -90));
            try
            {
                DockablePanel target = harness.dm.FindSnapTarget(harness.pB, out SnapSide side, out Vector2 desiredTopLeft);
                Assert(target == harness.pA, "Expected Panel A to be snap target.");
                Assert(side == SnapSide.Top, $"Expected SnapSide.Top, got {side}.");

                harness.pB.SnapTo(target, side, desiredTopLeft);

                Rect rA = DockablePanel.GetCanvasLocalRect(harness.pA.panelRect, harness.canvasGO.GetComponent<RectTransform>());
                Rect rB = DockablePanel.GetCanvasLocalRect(harness.pB.panelRect, harness.canvasGO.GetComponent<RectTransform>());

                Assert(Mathf.Abs(rB.yMin - (rA.yMax + 10f)) < 1f, $"Panel B yMin ({rB.yMin}) should be target yMax + 10 ({rA.yMax + 10f})");
                Assert(Mathf.Abs(rB.xMin - rA.xMin) < 1f, $"Panel B xMin ({rB.xMin}) should align with target xMin ({rA.xMin})");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(harness.canvasGO);
            }
        }

        private static void TestDisparateHeightsNoCompromise()
        {
            // Panel A: Short panel 400x360 (Annotation Toolbox) at (100, -100).
            // Panel B: Tall panel 400x530 (UI Settings) dragged to right of Panel A at (520, -100).
            // Old code rejected this because 530 > 360 + 80!
            var harness = CreateTestHarness(new Vector2(400, 360), new Vector2(100, -100), new Vector2(400, 530), new Vector2(520, -100));
            try
            {
                DockablePanel target = harness.dm.FindSnapTarget(harness.pB, out SnapSide side, out Vector2 desiredTopLeft);
                Assert(target == harness.pA, "Expected tall panel to successfully find short panel as snap target.");
                Assert(side == SnapSide.Right, $"Expected SnapSide.Right, got {side}.");

                harness.pB.SnapTo(target, side, desiredTopLeft);

                Rect rA = DockablePanel.GetCanvasLocalRect(harness.pA.panelRect, harness.canvasGO.GetComponent<RectTransform>());
                Rect rB = DockablePanel.GetCanvasLocalRect(harness.pB.panelRect, harness.canvasGO.GetComponent<RectTransform>());

                Assert(Mathf.Abs(rB.xMin - (rA.xMax + 10f)) < 1f, "Tall panel should snap 10px to right of short panel.");
                Assert(Mathf.Abs(rB.yMax - rA.yMax) < 1f, "Tall panel top should align with short panel top.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(harness.canvasGO);
            }
        }

        private static void TestFoldedTargetSnapping()
        {
            // Panel A: Folded panel 400x45 at (100, -100).
            // Panel B: Expanded panel 400x480 at (520, -100).
            // Old code rejected snapping to folded panels because 480 > 45 + 80!
            var harness = CreateTestHarness(new Vector2(400, 45), new Vector2(100, -100), new Vector2(400, 480), new Vector2(520, -100));
            try
            {
                DockablePanel target = harness.dm.FindSnapTarget(harness.pB, out SnapSide side, out Vector2 desiredTopLeft);
                Assert(target == harness.pA, "Expected panel to snap next to folded panel.");
                Assert(side == SnapSide.Right, $"Expected SnapSide.Right, got {side}.");

                harness.pB.SnapTo(target, side, desiredTopLeft);
                Assert(harness.pB.parentPanel == harness.pA, "Panel B should have parent Panel A.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(harness.canvasGO);
            }
        }

        private static void TestTimelineFloatingState()
        {
            GameObject go = new GameObject("Timeline_Test", typeof(RectTransform), typeof(DockablePanel));
            try
            {
                DockablePanel p = go.GetComponent<DockablePanel>();
                p.panelID = "Timeline_01";
                Assert(p.CurrentState == DockState.Floating, $"Timeline should default to Floating, but was {p.CurrentState}");
                Assert(!p.CanSnapOrAttach, "Timeline should have CanSnapOrAttach == false.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        private static void TestTimelineCannotSnapOrAttach()
        {
            var harness = CreateTestHarness(new Vector2(400, 480), new Vector2(100, -100), new Vector2(1000, 250), new Vector2(100, -600));
            try
            {
                // Configure Panel B as Timeline
                harness.pB.panelID = "Timeline_01";
                harness.pB.panelTitle = "TIMELINE";
                harness.pB.gameObject.name = "Timeline_Collapsible";

                Assert(!harness.pB.CanSnapOrAttach, "Timeline CanSnapOrAttach should be false.");

                // 1. Timeline dragged near Panel A: FindSnapTarget must return null
                DockablePanel targetForTimeline = harness.dm.FindSnapTarget(harness.pB, out SnapSide sideA, out Vector2 desiredTopLeftA);
                Assert(targetForTimeline == null, "Timeline should never snap to another panel.");

                // 2. Direct SnapTo call on Timeline must be a no-op
                harness.pB.SnapTo(harness.pA, SnapSide.Bottom, new Vector2(100, -590));
                Assert(harness.pB.parentPanel == null, "Timeline should not become child of another panel.");
                Assert(!harness.pA.childPanels.Contains(harness.pB), "Panel A should not have Timeline in childPanels.");

                // 3. Panel A dragged near Timeline: FindSnapTarget must not return Timeline
                harness.pA.panelRect.anchoredPosition = new Vector2(100, -360);
                DockablePanel targetForPanelA = harness.dm.FindSnapTarget(harness.pA, out SnapSide sideB, out Vector2 desiredTopLeftB);
                Assert(targetForPanelA == null, "Other panels should never snap to Timeline.");

                // 4. Direct SnapTo call on Panel A targeting Timeline must be a no-op
                harness.pA.SnapTo(harness.pB, SnapSide.Top, new Vector2(100, -360));
                Assert(harness.pA.parentPanel == null, "Panel A should not become child of Timeline.");
                Assert(!harness.pB.childPanels.Contains(harness.pA), "Timeline should not have child panels.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(harness.canvasGO);
            }
        }

        private static void TestChildDragDoesNotSnapOff()
        {
            var harness = CreateTestHarness(new Vector2(400, 480), new Vector2(100, -100), new Vector2(400, 390), new Vector2(510, -100));
            try
            {
                // Snap B to A
                harness.pB.SnapTo(harness.pA, SnapSide.Right, new Vector2(510, -100));
                Assert(harness.pB.parentPanel == harness.pA, "Setup: B should be child of A.");

                Vector2 initialAPos = harness.pA.panelRect.anchoredPosition;
                Vector2 initialBPos = harness.pB.panelRect.anchoredPosition;

                // When user begins dragging B: it must NOT snap off / detach!
                harness.pB.OnBeginDrag(new UnityEngine.EventSystems.PointerEventData(UnityEngine.EventSystems.EventSystem.current));

                Assert(harness.pB.parentPanel == harness.pA, "B should remain attached to A during drag.");
                Assert(harness.pA.childPanels.Contains(harness.pB), "A should retain B in childPanels.");

                // When dragging B, both A and B move together as a docked unit
                var dragData = new UnityEngine.EventSystems.PointerEventData(UnityEngine.EventSystems.EventSystem.current)
                {
                    delta = new Vector2(30, -20)
                };
                harness.pB.OnDrag(dragData);

                Vector2 deltaA = harness.pA.panelRect.anchoredPosition - initialAPos;
                Vector2 deltaB = harness.pB.panelRect.anchoredPosition - initialBPos;
                Assert(Mathf.Abs(deltaA.x - 30f) < 1f && Mathf.Abs(deltaA.y - (-20f)) < 1f,
                    $"Parent A should have moved alongside B by (30, -20), got ({deltaA.x}, {deltaA.y})");
                Assert(Mathf.Abs(deltaB.x - 30f) < 1f && Mathf.Abs(deltaB.y - (-20f)) < 1f,
                    $"Child B should have moved by (30, -20), got ({deltaB.x}, {deltaB.y})");

                harness.pB.OnEndDrag(new UnityEngine.EventSystems.PointerEventData(UnityEngine.EventSystems.EventSystem.current));
                Assert(harness.pB.parentPanel == harness.pA, "B should remain attached after end drag.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(harness.canvasGO);
            }
        }

        private static void TestTearOffButtonDetaches()
        {
            var harness = CreateTestHarness(new Vector2(400, 480), new Vector2(100, -100), new Vector2(400, 390), new Vector2(510, -100));
            try
            {
                // Snap B to A
                harness.pB.SnapTo(harness.pA, SnapSide.Right, new Vector2(510, -100));
                Assert(harness.pB.parentPanel == harness.pA, "Setup: B should be child of A.");

                // Clicking TearOff button explicitly detaches the panel
                harness.pB.DetachFromParent(true);
                harness.pB.ChangeState(DockState.Floating);

                Assert(harness.pB.parentPanel == null, "B should have detached from A upon clicking TearOff.");
                Assert(!harness.pA.childPanels.Contains(harness.pB), "A should no longer have B in childPanels.");
                Assert(harness.pB.CurrentState == DockState.Floating, "B should now be Floating.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(harness.canvasGO);
            }
        }

        private static void TestParentMoveWithChildren()
        {
            var harness = CreateTestHarness(new Vector2(400, 480), new Vector2(100, -100), new Vector2(400, 390), new Vector2(510, -100));
            try
            {
                harness.pB.SnapTo(harness.pA, SnapSide.Right, new Vector2(510, -100));

                Vector2 initialBPos = harness.pB.panelRect.anchoredPosition;

                // Move parent A by (50, -30)
                harness.pA.MoveWithChildren(new Vector2(50, -30));

                Vector2 deltaB = harness.pB.panelRect.anchoredPosition - initialBPos;
                Assert(Mathf.Abs(deltaB.x - 50f) < 1f && Mathf.Abs(deltaB.y - (-30f)) < 1f,
                    $"Child B should have moved by (50, -30), actual delta was ({deltaB.x}, {deltaB.y})");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(harness.canvasGO);
            }
        }

        private static void TestFoldParentDragsBottomChild()
        {
            // Panel A: 400x480 at (100, -100). Bottom edge at -580.
            // Panel B: 400x360 at (100, -600).
            var harness = CreateTestHarness(new Vector2(400, 480), new Vector2(100, -100), new Vector2(400, 360), new Vector2(100, -600));
            try
            {
                DockablePanel target = harness.dm.FindSnapTarget(harness.pB, out SnapSide side, out Vector2 desiredTopLeft);
                Assert(target == harness.pA, "Expected Panel A to be snap target.");
                Assert(side == SnapSide.Bottom, $"Expected SnapSide.Bottom, got {side}.");

                harness.pB.SnapTo(target, side, desiredTopLeft);

                RectTransform canvasRect = harness.canvasGO.GetComponent<RectTransform>();
                Rect rA = DockablePanel.GetCanvasLocalRect(harness.pA.panelRect, canvasRect);
                Rect rB = DockablePanel.GetCanvasLocalRect(harness.pB.panelRect, canvasRect);
                Assert(Mathf.Abs(rA.yMin - rB.yMax - 10f) < 1f, $"Initial gap should be 10px, got {rA.yMin - rB.yMax}");

                // Fold Panel A
                harness.pA.ToggleFold();
                Assert(harness.pA.IsFolded, "Panel A should be folded.");
                Assert(Mathf.Abs(harness.pA.panelRect.sizeDelta.y - 45f) < 1f, "Panel A height should be 45.");

                rA = DockablePanel.GetCanvasLocalRect(harness.pA.panelRect, canvasRect);
                rB = DockablePanel.GetCanvasLocalRect(harness.pB.panelRect, canvasRect);
                Assert(Mathf.Abs(rA.yMin - rB.yMax - 10f) < 1f, $"After fold, gap should still be 10px, got {rA.yMin - rB.yMax}");

                // Unfold Panel A
                harness.pA.ToggleFold();
                Assert(!harness.pA.IsFolded, "Panel A should be unfolded.");
                Assert(Mathf.Abs(harness.pA.panelRect.sizeDelta.y - 480f) < 1f, "Panel A height should be 480.");

                rA = DockablePanel.GetCanvasLocalRect(harness.pA.panelRect, canvasRect);
                rB = DockablePanel.GetCanvasLocalRect(harness.pB.panelRect, canvasRect);
                Assert(Mathf.Abs(rA.yMin - rB.yMax - 10f) < 1f, $"After unfold, gap should be restored to 10px, got {rA.yMin - rB.yMax}");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(harness.canvasGO);
            }
        }

        private static void TestFoldTopChildDragsBottomParent()
        {
            // Panel A: 400x480 at (100, -500). Top edge at -500.
            // Panel B: 400x360 dragged above Panel A. Top edge of A is -500. Bottom edge of B at -480 (pos y = -120).
            var harness = CreateTestHarness(new Vector2(400, 480), new Vector2(100, -500), new Vector2(400, 360), new Vector2(100, -120));
            try
            {
                // Panel B snaps to the TOP of Panel A
                DockablePanel target = harness.dm.FindSnapTarget(harness.pB, out SnapSide side, out Vector2 desiredTopLeft);
                Assert(target == harness.pA, "Expected Panel A to be snap target.");
                Assert(side == SnapSide.Top, $"Expected SnapSide.Top, got {side}.");

                harness.pB.SnapTo(target, side, desiredTopLeft);
                Assert(harness.pB.parentPanel == harness.pA, "Panel B should have parent Panel A.");
                Assert(harness.pB.SnappedSide == SnapSide.Top, "Panel B should be snapped to Top of Panel A.");

                RectTransform canvasRect = harness.canvasGO.GetComponent<RectTransform>();
                Rect rTop = DockablePanel.GetCanvasLocalRect(harness.pB.panelRect, canvasRect);
                Rect rBottom = DockablePanel.GetCanvasLocalRect(harness.pA.panelRect, canvasRect);
                Assert(Mathf.Abs(rTop.yMin - rBottom.yMax - 10f) < 1f, $"Initial gap should be 10px, got {rTop.yMin - rBottom.yMax}");

                // Fold Top panel (Panel B)
                harness.pB.ToggleFold();
                Assert(harness.pB.IsFolded, "Panel B should be folded.");

                rTop = DockablePanel.GetCanvasLocalRect(harness.pB.panelRect, canvasRect);
                rBottom = DockablePanel.GetCanvasLocalRect(harness.pA.panelRect, canvasRect);
                Assert(Mathf.Abs(rTop.yMin - rBottom.yMax - 10f) < 1f, $"After fold, bottom parent Panel A should be dragged up, maintaining 10px gap, got {rTop.yMin - rBottom.yMax}");

                // Unfold Top panel (Panel B)
                harness.pB.ToggleFold();
                Assert(!harness.pB.IsFolded, "Panel B should be unfolded.");

                rTop = DockablePanel.GetCanvasLocalRect(harness.pB.panelRect, canvasRect);
                rBottom = DockablePanel.GetCanvasLocalRect(harness.pA.panelRect, canvasRect);
                Assert(Mathf.Abs(rTop.yMin - rBottom.yMax - 10f) < 1f, $"After unfold, bottom parent Panel A should be restored, maintaining 10px gap, got {rTop.yMin - rBottom.yMax}");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(harness.canvasGO);
            }
        }

        private static void TestFoldWithChainedChildren()
        {
            var harness = CreateTestHarness(new Vector2(400, 480), new Vector2(100, -100), new Vector2(400, 360), new Vector2(100, -600));
            try
            {
                // Create third panel C
                GameObject panelCGO = new GameObject("PanelC", typeof(RectTransform), typeof(DockablePanel));
                panelCGO.transform.SetParent(harness.canvasGO.transform, false);
                RectTransform rectC = panelCGO.GetComponent<RectTransform>();
                rectC.anchorMin = new Vector2(0, 1);
                rectC.anchorMax = new Vector2(0, 1);
                rectC.pivot = new Vector2(0, 1);
                rectC.sizeDelta = new Vector2(400, 200);
                rectC.anchoredPosition = new Vector2(100, -980);
                DockablePanel pC = panelCGO.GetComponent<DockablePanel>();
                pC.panelRect = rectC;
                pC.expandedWidth = 400;
                pC.expandedHeight = 200;
                pC.foldedHeight = 45f;
                harness.dm.RegisterPanel(pC);

                // Snap B below A
                harness.pB.SnapTo(harness.pA, SnapSide.Bottom, new Vector2(100, -590));
                // Snap C below B
                pC.SnapTo(harness.pB, SnapSide.Bottom, new Vector2(100, -960));

                RectTransform canvasRect = harness.canvasGO.GetComponent<RectTransform>();
                Rect rA = DockablePanel.GetCanvasLocalRect(harness.pA.panelRect, canvasRect);
                Rect rB = DockablePanel.GetCanvasLocalRect(harness.pB.panelRect, canvasRect);
                Rect rC = DockablePanel.GetCanvasLocalRect(pC.panelRect, canvasRect);
                Assert(Mathf.Abs(rA.yMin - rB.yMax - 10f) < 1f, "A to B gap should be 10px");
                Assert(Mathf.Abs(rB.yMin - rC.yMax - 10f) < 1f, "B to C gap should be 10px");

                // Fold top panel A
                harness.pA.ToggleFold();
                rA = DockablePanel.GetCanvasLocalRect(harness.pA.panelRect, canvasRect);
                rB = DockablePanel.GetCanvasLocalRect(harness.pB.panelRect, canvasRect);
                rC = DockablePanel.GetCanvasLocalRect(pC.panelRect, canvasRect);
                Assert(Mathf.Abs(rA.yMin - rB.yMax - 10f) < 1f, $"After folding A, A->B gap should be 10px, got {rA.yMin - rB.yMax}");
                Assert(Mathf.Abs(rB.yMin - rC.yMax - 10f) < 1f, $"After folding A, B->C gap should be 10px, got {rB.yMin - rC.yMax}");

                // Unfold top panel A
                harness.pA.ToggleFold();
                rA = DockablePanel.GetCanvasLocalRect(harness.pA.panelRect, canvasRect);
                rB = DockablePanel.GetCanvasLocalRect(harness.pB.panelRect, canvasRect);
                rC = DockablePanel.GetCanvasLocalRect(pC.panelRect, canvasRect);
                Assert(Mathf.Abs(rA.yMin - rB.yMax - 10f) < 1f, $"After unfolding A, A->B gap should be 10px, got {rA.yMin - rB.yMax}");
                Assert(Mathf.Abs(rB.yMin - rC.yMax - 10f) < 1f, $"After unfolding A, B->C gap should be 10px, got {rB.yMin - rC.yMax}");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(harness.canvasGO);
            }
        }

        private static void TestFoldBottomDoesNotMoveTop()
        {
            var harness = CreateTestHarness(new Vector2(400, 480), new Vector2(100, -100), new Vector2(400, 360), new Vector2(100, -600));
            try
            {
                harness.pB.SnapTo(harness.pA, SnapSide.Bottom, new Vector2(100, -590));

                Vector2 posABefore = harness.pA.panelRect.anchoredPosition;

                // Fold bottom panel B
                harness.pB.ToggleFold();
                Assert(harness.pB.IsFolded, "Panel B should be folded.");

                Vector2 posAAfter = harness.pA.panelRect.anchoredPosition;
                Assert(Vector2.Distance(posABefore, posAAfter) < 0.1f, "Top panel A should NOT move when bottom panel B folds.");

                // Unfold bottom panel B
                harness.pB.ToggleFold();
                Vector2 posAAfterUnfold = harness.pA.panelRect.anchoredPosition;
                Assert(Vector2.Distance(posABefore, posAAfterUnfold) < 0.1f, "Top panel A should NOT move when bottom panel B unfolds.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(harness.canvasGO);
            }
        }

        private static void TestSnapRightWithJVCGap()
        {
            // Panel A: 400x480 at (100, -100).
            // Add JVC_Slideout_Tag to Panel A: size 60x30, anchor (1,1), pivot (0, 0.5f), pos (0, -135)
            // Panel B: 400x390 dragged near Panel A's right edge.
            var harness = CreateTestHarness(new Vector2(400, 480), new Vector2(100, -100), new Vector2(400, 390), new Vector2(580, -100));
            try
            {
                GameObject jvcTagGO = new GameObject("JVC_Slideout_Tag", typeof(RectTransform));
                jvcTagGO.transform.SetParent(harness.pA.transform, false);
                RectTransform jvcTagRect = jvcTagGO.GetComponent<RectTransform>();
                jvcTagRect.anchorMin = new Vector2(1, 1);
                jvcTagRect.anchorMax = new Vector2(1, 1);
                jvcTagRect.pivot = new Vector2(0, 0.5f);
                jvcTagRect.anchoredPosition = new Vector2(0, -135);
                jvcTagRect.sizeDelta = new Vector2(60, 30);

                DockablePanel target = harness.dm.FindSnapTarget(harness.pB, out SnapSide side, out Vector2 desiredTopLeft);
                Assert(target == harness.pA, "Expected Panel A to be snap target.");
                Assert(side == SnapSide.Right, $"Expected SnapSide.Right, got {side}.");

                harness.pB.SnapTo(target, side, desiredTopLeft);

                RectTransform canvasRect = harness.canvasGO.GetComponent<RectTransform>();
                Rect rTag = DockablePanel.GetCanvasLocalRect(jvcTagRect, canvasRect);
                Rect rB = DockablePanel.GetCanvasLocalRect(harness.pB.panelRect, canvasRect);

                // In canvas coords, Panel B's left edge should be JVC tag right edge + 10 = 10px gap
                Assert(Mathf.Abs(rB.xMin - (rTag.xMax + 10f)) < 1f,
                    $"Panel B xMin ({rB.xMin}) should be JVC tag xMax + 10 ({rTag.xMax + 10f}) to prevent overlap with JVC icon");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(harness.canvasGO);
            }
        }

        private static void TestJVCUnfoldPushesRightAttachedPanel()
        {
            var harness = CreateTestHarness(new Vector2(400, 480), new Vector2(100, -100), new Vector2(400, 390), new Vector2(580, -100));
            try
            {
                // JVC Tag (60x30)
                GameObject jvcTagGO = new GameObject("JVC_Slideout_Tag", typeof(RectTransform));
                jvcTagGO.transform.SetParent(harness.pA.transform, false);
                RectTransform jvcTagRect = jvcTagGO.GetComponent<RectTransform>();
                jvcTagRect.anchorMin = new Vector2(1, 1);
                jvcTagRect.anchorMax = new Vector2(1, 1);
                jvcTagRect.pivot = new Vector2(0, 0.5f);
                jvcTagRect.anchoredPosition = new Vector2(0, -135);
                jvcTagRect.sizeDelta = new Vector2(60, 30);

                // JVC SubPanel (600x480) with SubPanelSlider (collapsed initially)
                GameObject jvcSubPanelGO = new GameObject("JVC_SubPanel", typeof(RectTransform), typeof(CanvasGroup), typeof(SubPanelSlider));
                jvcSubPanelGO.transform.SetParent(harness.pA.transform, false);
                RectTransform jvcSubRect = jvcSubPanelGO.GetComponent<RectTransform>();
                jvcSubRect.anchorMin = new Vector2(1, 1);
                jvcSubRect.anchorMax = new Vector2(1, 1);
                jvcSubRect.pivot = new Vector2(0, 1);
                jvcSubRect.anchoredPosition = new Vector2(0, 0);
                jvcSubRect.sizeDelta = new Vector2(600, 480);

                SubPanelSlider slider = jvcSubPanelGO.GetComponent<SubPanelSlider>();
                slider.panelRect = jvcSubRect;
                slider.canvasGroup = jvcSubPanelGO.GetComponent<CanvasGroup>();
                slider.hiddenX = -100f;
                slider.visibleX = 0f;
                slider.IsVisible = false; // Collapsed initially

                // Snap B to right of A
                DockablePanel target = harness.dm.FindSnapTarget(harness.pB, out SnapSide side, out Vector2 desiredTopLeft);
                Assert(target == harness.pA, "Expected Panel A to be target.");
                harness.pB.SnapTo(target, side, desiredTopLeft);

                RectTransform canvasRect = harness.canvasGO.GetComponent<RectTransform>();
                Rect rBBefore = DockablePanel.GetCanvasLocalRect(harness.pB.panelRect, canvasRect);

                // 1. Unfold JVC
                slider.Expand();
                Assert(slider.IsVisible, "JVC should now be expanded/unfolded.");

                Rect rBAfterExpand = DockablePanel.GetCanvasLocalRect(harness.pB.panelRect, canvasRect);
                Rect rJVC = DockablePanel.GetCanvasLocalRect(jvcSubRect, canvasRect);

                float pushDelta = rBAfterExpand.xMin - rBBefore.xMin;
                Assert(Mathf.Abs(pushDelta - 540f) < 1f, $"Panel B should have been pushed right by 540px, got {pushDelta}");
                Assert(Mathf.Abs(rBAfterExpand.xMin - (rJVC.xMax + 10f)) < 1f,
                    $"Panel B should maintain 10px gap from unfolded JVC ({rJVC.xMax + 10f}), got {rBAfterExpand.xMin}");

                // 2. Collapse JVC
                slider.Collapse();
                Assert(!slider.IsVisible, "JVC should now be collapsed.");

                Rect rBAfterCollapse = DockablePanel.GetCanvasLocalRect(harness.pB.panelRect, canvasRect);
                Rect rTag = DockablePanel.GetCanvasLocalRect(jvcTagRect, canvasRect);

                Assert(Mathf.Abs(rBAfterCollapse.xMin - rBBefore.xMin) < 1f,
                    $"Panel B should have returned to original x position ({rBBefore.xMin}), got {rBAfterCollapse.xMin}");
                Assert(Mathf.Abs(rBAfterCollapse.xMin - (rTag.xMax + 10f)) < 1f,
                    $"Panel B should maintain 10px gap from JVC tag ({rTag.xMax + 10f}), got {rBAfterCollapse.xMin}");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(harness.canvasGO);
            }
        }

        private static void TestJVCShrinkFoldsInsteadOfClosing()
        {
            GameObject canvasGO = new GameObject("TestCanvas", typeof(RectTransform), typeof(Canvas));
            Canvas canvas = canvasGO.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            try
            {
                GameObject jvcGO = ReplayUIBuilder.BuildJVCPanel(canvas);
                Assert(jvcGO != null, "JVC_SubPanel should be created.");

                SubPanelSlider slider = jvcGO.GetComponent<SubPanelSlider>();
                Assert(slider != null, "SubPanelSlider should exist on JVC_SubPanel.");
                slider.SetupHeaderControls();

                Transform headerT = jvcGO.transform.Find("Top_Header_Bar");
                Transform contentT = jvcGO.transform.Find("Content_Container");
                Transform arrowBtnT = headerT != null ? headerT.Find("Collapse_Arrow_Btn") : null;
                UnityEngine.UI.Button arrowBtn = arrowBtnT != null ? arrowBtnT.GetComponent<UnityEngine.UI.Button>() : null;

                Assert(headerT != null && contentT != null && arrowBtn != null,
                    "JVC_SubPanel should have Top_Header_Bar, Content_Container, and Collapse_Arrow_Btn.");

                float initialHeight = slider.panelRect.sizeDelta.y;
                float expectedFoldedHeight = headerT.GetComponent<RectTransform>().sizeDelta.y;

                // 1. Click shrink arrow: should fold JVC to header height without closing/hiding it
                arrowBtn.onClick.Invoke();
                Assert(slider.IsVisible, "Shrinking JVC panel must keep IsVisible true instead of closing it.");
                Assert(slider.IsFolded, "JVC panel should be marked IsFolded after clicking shrink button.");
                Assert(headerT.gameObject.activeSelf, "Top_Header_Bar must remain active when JVC is folded.");
                Assert(!contentT.gameObject.activeSelf, "Content_Container should be hidden when JVC is folded.");
                Assert(Mathf.Abs(slider.panelRect.sizeDelta.y - expectedFoldedHeight) < 0.5f,
                    $"Folded JVC height should match header height ({expectedFoldedHeight}), got {slider.panelRect.sizeDelta.y}");

                // 2. Click shrink arrow again: should expand JVC back to full height
                arrowBtn.onClick.Invoke();
                Assert(slider.IsVisible, "Unfolding JVC panel must keep IsVisible true.");
                Assert(!slider.IsFolded, "JVC panel should no longer be folded after second click.");
                Assert(contentT.gameObject.activeSelf, "Content_Container should be active again after unfolding.");
                Assert(Mathf.Abs(slider.panelRect.sizeDelta.y - initialHeight) < 0.5f,
                    $"Unfolded JVC height should restore to {initialHeight}, got {slider.panelRect.sizeDelta.y}");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(canvasGO);
            }
        }

        private static void TestRecordingDashboardLayoutFitsWithinPanel()
        {
            GameObject canvasGO = new GameObject("TestCanvas", typeof(RectTransform), typeof(Canvas));
            Canvas canvas = canvasGO.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            try
            {
                RecordingDashboardBuilder.BuildDashboard();
                GameObject panelGO = GameObject.Find("RecordingDashboard_AutoBuilt");
                Assert(panelGO != null, "RecordingDashboard_AutoBuilt should exist.");

                DockablePanel dockable = panelGO.GetComponent<DockablePanel>();
                Assert(dockable != null, "DockablePanel component should exist.");

                Transform content = panelGO.transform.Find("Content_Container");
                Assert(content != null, "Content_Container should exist.");

                var vlg = content.GetComponent<UnityEngine.UI.VerticalLayoutGroup>();
                Assert(vlg != null, "VerticalLayoutGroup should exist on Content_Container.");
                Assert(vlg.padding.top <= 12, $"Top padding should be <= 12, got {vlg.padding.top}");
                Assert(vlg.padding.bottom <= 12, $"Bottom padding should be <= 12, got {vlg.padding.bottom}");
                Assert(vlg.spacing <= 10, $"Spacing should be <= 10, got {vlg.spacing}");

                float totalHeight = vlg.padding.top + vlg.padding.bottom;
                int childCount = content.childCount;
                int visibleChildren = 0;
                for (int i = 0; i < childCount; i++)
                {
                    Transform child = content.GetChild(i);
                    var le = child.GetComponent<UnityEngine.UI.LayoutElement>();
                    float h = le != null && le.minHeight > 0 ? le.minHeight : 0f;
                    totalHeight += h;
                    if (h > 0f || child.gameObject.activeSelf) visibleChildren++;
                }
                if (visibleChildren > 1)
                {
                    totalHeight += (visibleChildren - 1) * vlg.spacing;
                }

                float availableHeight = dockable.expandedHeight - 45f;
                Assert(totalHeight <= availableHeight,
                    $"RecordingDashboard content total height ({totalHeight}px) should fit within available height ({availableHeight}px)");
            }
            finally
            {
                GameObject panelGO = GameObject.Find("RecordingDashboard_AutoBuilt");
                if (panelGO != null) UnityEngine.Object.DestroyImmediate(panelGO);
                GameObject wmGO = GameObject.Find("WorkspaceManager");
                if (wmGO != null) UnityEngine.Object.DestroyImmediate(wmGO);
                if (canvasGO != null) UnityEngine.Object.DestroyImmediate(canvasGO);
            }
        }

        private static void TestRecordingDashboardDisplaysGlowWhileRecording()
        {
            GameObject canvasGO = new GameObject("TestCanvas", typeof(RectTransform), typeof(Canvas));
            Canvas canvas = canvasGO.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            GameObject simRootGO = new GameObject("TestSimRoot");
            try
            {
                RecordingDashboardBuilder.BuildDashboard();
                GameObject panelGO = GameObject.Find("RecordingDashboard_AutoBuilt");
                Assert(panelGO != null, "RecordingDashboard_AutoBuilt should exist.");

                GameObject wmGO = GameObject.Find("WorkspaceManager");
                Assert(wmGO != null, "WorkspaceManager should exist.");
                RecordingDashboardPanel dashboard = wmGO.GetComponent<RecordingDashboardPanel>();
                Assert(dashboard != null, "RecordingDashboardPanel component should exist.");

                var ringBuffer = simRootGO.AddComponent<KinematicRingBuffer>();
                var replayMgr = simRootGO.AddComponent<ReplayManager>();
                var fileMgr = simRootGO.AddComponent<LeSoCo.Serialization.MotionFileManager>();
                ringBuffer.replayManager = replayMgr;
                fileMgr.ringBuffer = ringBuffer;
                fileMgr.replayManager = replayMgr;

                // 1. Initially idle: glow must be inactive and attached only to the top-left IconFrame picture
                dashboard.UpdateRecordingGlowVisuals();
                Transform iconFrameT = panelGO.transform.Find("Top_Header_Bar/IconFrame");
                Assert(iconFrameT != null, "Top_Header_Bar/IconFrame should exist.");
                Assert(!dashboard.IsSessionRecording(), "Session should not be recording initially.");
                Assert(!dashboard.IsRecordingGlowActive, "Recording glow should be inactive before recording starts.");
                Assert(dashboard.recordingGlowFrame != null && !dashboard.recordingGlowFrame.activeSelf, "Recording_Glow_Frame should exist and be inactive initially.");
                Assert(dashboard.recordingGlowFrame.transform.parent == iconFrameT, "Recording_Glow_Frame must be attached exclusively to the IconFrame picture.");
                Assert(panelGO.transform.Find("Recording_Glow_Frame") == null, "Main dashboard panel must not have a full-panel glow frame.");

                // 2. Start recording: only the icon picture glow must activate
                dashboard.OnRecordClicked();
                Assert(ringBuffer.isManualRecording, "RingBuffer.isManualRecording should be true after clicking Record.");
                Assert(dashboard.IsSessionRecording(), "IsSessionRecording() should return true while recording.");
                Assert(dashboard.IsRecordingGlowActive, "Recording icon picture glow must be active while session is being recorded.");
                Assert(dashboard.recordingGlowFrame.activeSelf, "Recording_Glow_Frame on IconFrame must be active during recording.");

                var iconOutline = iconFrameT.GetComponent<UnityEngine.UI.Outline>();
                Assert(iconOutline != null && iconOutline.enabled && iconOutline.effectColor.r > 0.85f, "IconFrame outline should glow crimson red during recording.");

                // 3. Stop recording: icon picture glow must immediately deactivate
                dashboard.OnStopClicked();
                Assert(!ringBuffer.isManualRecording, "RingBuffer.isManualRecording should be false after clicking Stop.");
                Assert(!dashboard.IsSessionRecording(), "IsSessionRecording() should return false after stopping.");
                Assert(!dashboard.IsRecordingGlowActive, "Recording icon picture glow must turn off when recording stops.");
                Assert(!dashboard.recordingGlowFrame.activeSelf, "Recording_Glow_Frame must be inactive after stopping.");

                // 4. Reset session and start recording again, then reset while recording
                dashboard.OnResetSessionClicked();
                Assert(!dashboard.IsRecordingGlowActive, "Recording glow must remain off after session reset.");
                dashboard.OnRecordClicked();
                Assert(dashboard.IsRecordingGlowActive, "Recording glow must reactivate on new session recording.");
                dashboard.OnResetSessionClicked();
                Assert(!dashboard.IsRecordingGlowActive, "Recording glow must turn off when session is reset mid-recording.");
            }
            finally
            {
                LeSoCo.UI.SaveReminderPrompt.Dismiss();
                if (simRootGO != null) UnityEngine.Object.DestroyImmediate(simRootGO);
                GameObject panelGO = GameObject.Find("RecordingDashboard_AutoBuilt");
                if (panelGO != null) UnityEngine.Object.DestroyImmediate(panelGO);
                GameObject wmGO = GameObject.Find("WorkspaceManager");
                if (wmGO != null) UnityEngine.Object.DestroyImmediate(wmGO);
                if (canvasGO != null) UnityEngine.Object.DestroyImmediate(canvasGO);
            }
        }

        private static void TestCharacterFootAnnotationRaycastHitsBothFeetAndToes()
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Resources/Soccer_Player.prefab");
            if (prefab == null) return;

            GameObject instance = UnityEngine.Object.Instantiate(prefab, Vector3.zero, Quaternion.identity);
            try
            {
                Animator anim = instance.GetComponentInChildren<Animator>(true);
                Assert(anim != null && anim.isHuman, "Soccer_Player prefab should contain a Humanoid Animator.");

                CharacterHitboxHelper.EnsureCharacterColliders();

                Transform leftFoot = anim.GetBoneTransform(HumanBodyBones.LeftFoot);
                Transform rightFoot = anim.GetBoneTransform(HumanBodyBones.RightFoot);
                Transform leftToes = anim.GetBoneTransform(HumanBodyBones.LeftToes);
                Transform rightToes = anim.GetBoneTransform(HumanBodyBones.RightToes);

                Assert(leftFoot != null && rightFoot != null, "Humanoid foot bones must exist.");
                Assert(leftFoot.Find("FootHitbox") != null && rightFoot.Find("FootHitbox") != null,
                    "FootHitbox child colliders must be created on both LeftFoot and RightFoot.");

                Vector3 leftMidfoot = leftToes != null ? Vector3.Lerp(leftFoot.position, leftToes.position, 0.7f) : leftFoot.position;
                Vector3 rightMidfoot = rightToes != null ? Vector3.Lerp(rightFoot.position, rightToes.position, 0.7f) : rightFoot.position;

                Ray rayLeft = new Ray(leftMidfoot + new Vector3(0f, 0.25f, 1.5f), (leftMidfoot - (leftMidfoot + new Vector3(0f, 0.25f, 1.5f))).normalized);
                Assert(CharacterHitboxHelper.RaycastCharacter(rayLeft, out RaycastHit hitLeft),
                    "Raycast toward Left Foot midfoot/instep must hit character surface.");
                var leftSurface = hitLeft.collider.GetComponentInParent<CharacterModelSurface>();
                Assert(leftSurface != null && leftSurface.bodyPartName == "Left Foot",
                    $"Expected Left Foot surface hit, got {leftSurface?.bodyPartName}");

                Ray rayRight = new Ray(rightMidfoot + new Vector3(0f, 0.25f, 1.5f), (rightMidfoot - (rightMidfoot + new Vector3(0f, 0.25f, 1.5f))).normalized);
                Assert(CharacterHitboxHelper.RaycastCharacter(rayRight, out RaycastHit hitRight),
                    "Raycast toward Right Foot midfoot/instep must hit character surface.");
                var rightSurface = hitRight.collider.GetComponentInParent<CharacterModelSurface>();
                Assert(rightSurface != null && rightSurface.bodyPartName == "Right Foot",
                    $"Expected Right Foot surface hit, got {rightSurface?.bodyPartName}");
            }
            finally
            {
                if (instance != null) UnityEngine.Object.DestroyImmediate(instance);
            }
        }

        private static void TestMoreThanThreeAnnotationsAllowedOnCharacterModel()
        {
            GameObject root = new GameObject("Test_MultiAnno_Root");
            try
            {
                var fileMgr = root.AddComponent<LeSoCo.Serialization.MotionFileManager>();
                var annoMgr = root.AddComponent<AnnotationManager>();

                var clip = fileMgr.EnsureSessionAttempt();
                clip.keyPoses.Clear();
                clip.annotations.Clear();
                clip.keyPoses.Add(new LeSoCo.Serialization.KeyPoseData
                {
                    poseID = 1,
                    name = "Impact",
                    frameIndex = 24
                });

                // Add 6 annotations on the exact same Key Pose and verify none are blocked at 3
                for (int i = 1; i <= 6; i++)
                {
                    bool canAdd = annoMgr.CanAddAnnotation(24, out string reason, out var matchedPose);
                    Assert(canAdd, $"Expected CanAddAnnotation to succeed for annotation #{i}, but got false: {reason}");
                    Assert(matchedPose != null && matchedPose.poseID == 1, "Expected matching Key Pose #1.");

                    clip.annotations.Add(new LeSoCo.Serialization.SpatialAnnotation
                    {
                        tagID = i,
                        keyPoseID = 1,
                        frameIndex = 24,
                        title = $"Note_{i}",
                        commentText = $"Coaching note {i}"
                    });
                }

                Assert(clip.GetAnnotationCountForPose(1) == 6,
                    $"Expected all 6 annotations stored on Key Pose #1, got {clip.GetAnnotationCountForPose(1)}");
            }
            finally
            {
                if (root != null) UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static GameObject BuildMockCoachUIHierarchy(
            out WorkspaceManager wm,
            out DockingManager dm,
            out DockablePanel recPanel,
            out DockablePanel anaPanel,
            out DockablePanel annoPanel,
            out DockablePanel wsPanel,
            out DockablePanel timelinePanel,
            out SubPanelSlider jvcSlider,
            out JVCTabToggle jvcToggle,
            out CoachOrbitCamera orbitCam)
        {
            GameObject root = new GameObject("MockCoachUISceneRoot");

            GameObject canvasGO = new GameObject("MainCanvas", typeof(RectTransform), typeof(Canvas));
            canvasGO.transform.SetParent(root.transform, false);
            Canvas canvas = canvasGO.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvasGO.GetComponent<RectTransform>().sizeDelta = new Vector2(3840f, 2160f);

            GameObject dmGO = new GameObject("DockingManager", typeof(DockingManager));
            dmGO.transform.SetParent(canvasGO.transform, false);
            dm = dmGO.GetComponent<DockingManager>();

            GameObject wmGO = new GameObject("WorkspaceManager", typeof(WorkspaceManager));
            wmGO.transform.SetParent(canvasGO.transform, false);
            wm = wmGO.GetComponent<WorkspaceManager>();
            wm.EnsureParkingLotExists();

            DockablePanel MakePanel(string name, string id, Vector2 defaultPos, Vector2 defaultSize)
            {
                GameObject pGO = new GameObject(name, typeof(RectTransform), typeof(UnityEngine.UI.Image), typeof(DockablePanel));
                pGO.transform.SetParent(canvasGO.transform, false);
                RectTransform rt = pGO.GetComponent<RectTransform>();
                rt.anchorMin = new Vector2(0f, 1f);
                rt.anchorMax = new Vector2(0f, 1f);
                rt.pivot = new Vector2(0f, 1f);
                rt.anchoredPosition = defaultPos;
                rt.sizeDelta = defaultSize;

                GameObject header = new GameObject("Top_Header_Bar", typeof(RectTransform), typeof(UnityEngine.UI.Image));
                header.transform.SetParent(pGO.transform, false);
                header.GetComponent<RectTransform>().sizeDelta = new Vector2(defaultSize.x, 45f);

                GameObject iconFrame = new GameObject("IconFrame", typeof(RectTransform), typeof(UnityEngine.UI.Image));
                iconFrame.transform.SetParent(header.transform, false);
                iconFrame.GetComponent<RectTransform>().sizeDelta = new Vector2(36f, 36f);

                GameObject colBtn = new GameObject("Collapse_Arrow_Btn", typeof(RectTransform), typeof(UnityEngine.UI.Image), typeof(UnityEngine.UI.Button));
                colBtn.transform.SetParent(header.transform, false);
                GameObject colTxt = new GameObject("Text", typeof(RectTransform), typeof(TMPro.TextMeshProUGUI));
                colTxt.transform.SetParent(colBtn.transform, false);
                colTxt.GetComponent<TMPro.TextMeshProUGUI>().text = "\u25BC";

                GameObject content = new GameObject("Content_Container", typeof(RectTransform), typeof(UnityEngine.UI.Image));
                content.transform.SetParent(pGO.transform, false);

                DockablePanel dp = pGO.GetComponent<DockablePanel>();
                dp.panelID = id;
                dp.panelRect = rt;
                dp.headerContainer = header;
                dp.contentContainer = content;
                dp.expandedWidth = defaultSize.x;
                dp.expandedHeight = defaultSize.y;
                dp.foldedHeight = 45f;
                dp.EnsureInitialized();
                return dp;
            }

            recPanel = MakePanel("RecordingDashboard_AutoBuilt", "RecordingDashboard", new Vector2(40f, -40f), new Vector2(420f, 520f));
            anaPanel = MakePanel("AnalyticsDashboard_AutoBuilt", "AnalyticsDashboard", new Vector2(40f, -600f), new Vector2(400f, 390f));
            annoPanel = MakePanel("AnnotationToolbox_AutoBuilt", "AnnotationToolbox", new Vector2(3380f, -40f), new Vector2(400f, 360f));
            wsPanel = MakePanel("WorkspaceMenu_AutoBuilt", "WorkspaceMenu", new Vector2(3380f, -440f), new Vector2(400f, 480f));
            timelinePanel = MakePanel("Timeline_Collapsible", "Timeline_01", new Vector2(920f, -1820f), new Vector2(1000f, 240f));

            // JVC slideout tag & subpanel under RecordingDashboard
            GameObject jvcTagGO = new GameObject("JVC_Slideout_Tag", typeof(RectTransform), typeof(UnityEngine.UI.Image), typeof(UnityEngine.UI.Button), typeof(JVCTabToggle));
            jvcTagGO.transform.SetParent(recPanel.transform, false);
            jvcTagGO.GetComponent<RectTransform>().sizeDelta = new Vector2(60f, 36f);
            jvcToggle = jvcTagGO.GetComponent<JVCTabToggle>();

            GameObject jvcGO = new GameObject("JVC_SubPanel", typeof(RectTransform), typeof(UnityEngine.UI.Image), typeof(CanvasGroup), typeof(SubPanelSlider));
            jvcGO.transform.SetParent(recPanel.transform, false);
            RectTransform jvcRect = jvcGO.GetComponent<RectTransform>();
            jvcRect.anchoredPosition = new Vector2(0f, 0f);
            jvcRect.sizeDelta = new Vector2(600f, 480f);

            GameObject jvcHeader = new GameObject("Top_Header_Bar", typeof(RectTransform), typeof(UnityEngine.UI.Image));
            jvcHeader.transform.SetParent(jvcGO.transform, false);
            jvcHeader.GetComponent<RectTransform>().sizeDelta = new Vector2(600f, 40f);

            GameObject jvcContent = new GameObject("Content_Container", typeof(RectTransform));
            jvcContent.transform.SetParent(jvcGO.transform, false);

            jvcSlider = jvcGO.GetComponent<SubPanelSlider>();
            jvcSlider.panelRect = jvcRect;
            jvcSlider.canvasGroup = jvcGO.GetComponent<CanvasGroup>();
            jvcSlider.expandedHeight = 480f;
            jvcSlider.foldedHeight = 40f;
            jvcSlider.SetupHeaderControls();

            jvcToggle.slider = jvcSlider;
            jvcToggle.FindSlider();
            jvcToggle.UpdateVisual();

            GameObject camGO = new GameObject("CoachMainCamera", typeof(Camera), typeof(CoachOrbitCamera));
            camGO.transform.SetParent(root.transform, false);
            camGO.transform.position = new Vector3(0f, 1.2f, -2.4f);
            orbitCam = camGO.GetComponent<CoachOrbitCamera>();

            return root;
        }

        private static void TestCoachUILayoutPreservedOnReturnFromSplitViewAndMotionEditor()
        {
            WorkspaceManager.ClearCapturedCoachUISnapshot();
            GameObject scene1 = null;
            GameObject scene2 = null;
            try
            {
                // 1. User sets custom UI layout in Coach UI before navigating to Split View / Motion Editor
                scene1 = BuildMockCoachUIHierarchy(
                    out var wm1, out _, out var rec1, out var ana1, out var anno1, out var ws1,
                    out var timeline1, out var jvc1, out var jvcToggle1, out var cam1);

                // Move & pin RecordingDashboard
                rec1.panelRect.anchoredPosition = new Vector2(210f, -165f);
                rec1.ChangeState(DockState.Pinned);

                // Close JVC panel first, then snap AnalyticsDashboard to Right of RecordingDashboard and fold AnalyticsDashboard
                jvc1.Collapse();
                jvcToggle1.UpdateVisual();
                ana1.SnapTo(rec1, SnapSide.Right, new Vector2(700f, -165f));
                Vector2 expectedAnaPos = ana1.panelRect.anchoredPosition;
                ana1.ToggleFold();

                // Minimize AnnotationToolbox to Parking Lot
                anno1.panelRect.anchoredPosition = new Vector2(1850f, -220f);
                anno1.MinimizeToCornerTab();
                wm1.UpdateParkingSlotVisual("AnnotationToolbox", true);

                // Move WorkspaceMenu and bring to front
                ws1.panelRect.anchoredPosition = new Vector2(2460f, -310f);
                ws1.BringChainToFront();

                // Resize Timeline horizontally and fold it
                timeline1.panelRect.anchoredPosition = new Vector2(640f, -1650f);
                timeline1.panelRect.sizeDelta = new Vector2(1480f, 240f);
                timeline1.ToggleFold();

                // Orbit, zoom, and pan camera
                cam1.RestoreCameraState(48f, 22f, 1.65f, new Vector3(0.12f, 0.18f, -0.05f));

                // 2. Leaving Coach UI for Split View / Motion Editor captures snapshot
                var captured = WorkspaceManager.CaptureCoachUISnapshot(markPendingRestore: true);
                Assert(captured != null, "Expected Coach UI snapshot to be captured.");
                Assert(WorkspaceManager.HasPendingCoachUIRestore, "Expected HasPendingCoachUIRestore to be armed.");

                // Unload Coach UI scene completely
                UnityEngine.Object.DestroyImmediate(scene1);
                scene1 = null;

                // 3. Reload fresh Coach UI scene with default positions/states (simulating return from Split View / Motion Editor)
                scene2 = BuildMockCoachUIHierarchy(
                    out var wm2, out _, out var rec2, out var ana2, out var anno2, out var ws2,
                    out var timeline2, out var jvc2, out var jvcToggle2, out var cam2);

                bool restored = WorkspaceManager.ApplyCapturedCoachUISnapshotIfPending(consumePendingFlag: true, applyCameraState: true);
                Assert(restored, "Expected Coach UI snapshot to be restored upon return.");
                Assert(!WorkspaceManager.HasPendingCoachUIRestore, "Expected pending restore flag to be consumed.");

                // 4. Verify every customized UI element was preserved instead of reset
                Assert(Vector2.Distance(rec2.panelRect.anchoredPosition, new Vector2(210f, -165f)) < 0.5f,
                    $"RecordingDashboard position should be (210, -165), got {rec2.panelRect.anchoredPosition}");
                Assert(rec2.CurrentState == DockState.Pinned,
                    $"RecordingDashboard should remain Pinned, got {rec2.CurrentState}");

                Assert(ana2.parentPanel == rec2 && rec2.childPanels.Contains(ana2),
                    "AnalyticsDashboard should remain snapped as child of RecordingDashboard.");
                Assert(ana2.SnappedSide == SnapSide.Right,
                    $"AnalyticsDashboard SnappedSide should remain Right, got {ana2.SnappedSide}");
                Assert(Vector2.Distance(ana2.panelRect.anchoredPosition, expectedAnaPos) < 0.5f,
                    $"AnalyticsDashboard position should remain {expectedAnaPos}, got {ana2.panelRect.anchoredPosition}");
                Assert(ana2.IsFolded && Mathf.Abs(ana2.panelRect.sizeDelta.y - 45f) < 0.5f,
                    $"AnalyticsDashboard should remain folded at height 45, got IsFolded={ana2.IsFolded}, h={ana2.panelRect.sizeDelta.y}");

                Assert(anno2.CurrentState == DockState.Minimized && !anno2.gameObject.activeSelf,
                    "AnnotationToolbox should remain Minimized in the Parking Lot.");

                Assert(Vector2.Distance(ws2.panelRect.anchoredPosition, new Vector2(2460f, -310f)) < 0.5f,
                    $"WorkspaceMenu position should remain (2460, -310), got {ws2.panelRect.anchoredPosition}");
                Assert(ws2.transform.GetSiblingIndex() > rec2.transform.GetSiblingIndex(),
                    "WorkspaceMenu Z-order (brought to front) should remain above RecordingDashboard.");

                Assert(Vector2.Distance(timeline2.panelRect.anchoredPosition, new Vector2(640f, -1650f)) < 0.5f,
                    $"Timeline position should remain (640, -1650), got {timeline2.panelRect.anchoredPosition}");
                Assert(Mathf.Abs(timeline2.panelRect.sizeDelta.x - 1480f) < 0.5f,
                    $"Timeline custom width 1480 should be preserved, got {timeline2.panelRect.sizeDelta.x}");
                Assert(timeline2.IsFolded && Mathf.Abs(timeline2.panelRect.sizeDelta.y - 45f) < 0.5f,
                    "Timeline should remain folded.");

                // Unfolding Timeline after return should restore its 240px expandedHeight
                timeline2.ToggleFold();
                Assert(!timeline2.IsFolded && Mathf.Abs(timeline2.panelRect.sizeDelta.y - 240f) < 0.5f,
                    $"Unfolding Timeline after return should restore 240px height, got {timeline2.panelRect.sizeDelta.y}");

                Assert(!jvc2.IsVisible && Mathf.Abs(jvc2.canvasGroup.alpha) < 0.01f,
                    "JVC_SubPanel should remain closed (IsVisible == false, alpha == 0).");
                Assert(jvcToggle2.outline != null && !jvcToggle2.outline.enabled,
                    "JVC_Slideout_Tag yellow outline should match closed JVC state.");

                Assert(Mathf.Abs(cam2.CurrentYaw - 48f) < 0.5f &&
                       Mathf.Abs(cam2.CurrentPitch - 22f) < 0.5f &&
                       Mathf.Abs(cam2.CurrentDistance - 1.65f) < 0.05f,
                    $"CoachOrbitCamera pose should be preserved (yaw={cam2.CurrentYaw}, pitch={cam2.CurrentPitch}, dist={cam2.CurrentDistance}).");

                // Verify Factory Default reset still knows original scene positions
                rec2.ChangeState(DockState.Floating);
                wm2.ResetToDefault();
                Assert(anno2.CurrentState != DockState.Minimized && anno2.gameObject.activeSelf,
                    "ResetToDefault should restore minimized AnnotationToolbox to Factory Default.");
            }
            finally
            {
                if (scene1 != null) UnityEngine.Object.DestroyImmediate(scene1);
                if (scene2 != null) UnityEngine.Object.DestroyImmediate(scene2);
                WorkspaceManager.ClearCapturedCoachUISnapshot();
            }
        }

        private static void TestNullClipReturnFromSplitViewPreservesPreExistingUI()
        {
            WorkspaceManager.ClearCapturedCoachUISnapshot();
            GameObject scene1 = null;
            GameObject scene2 = null;
            try
            {
                // 1. User customizes Coach UI without importing any motion clip (switches to Trainee tab, shrinks JVC, moves panel)
                scene1 = BuildMockCoachUIHierarchy(
                    out _, out _, out var rec1, out _, out _, out _, out _, out var jvc1, out _, out _);

                var dash1 = rec1.gameObject.AddComponent<RecordingDashboardPanel>();
                dash1.currentTargetMode = RecordingDashboardPanel.RecordTargetMode.Trainee;
                GameObject titleGO1 = new GameObject("Title_Input", typeof(RectTransform), typeof(TMPro.TMP_InputField));
                titleGO1.transform.SetParent(rec1.contentContainer.transform, false);
                dash1.titleInput = titleGO1.GetComponent<TMPro.TMP_InputField>();
                dash1.titleInput.text = "Custom_Drill_Draft";

                rec1.panelRect.anchoredPosition = new Vector2(315f, -190f);
                jvc1.SetFolded(true); // User shrunk JVC to header bar while keeping it visible

                WorkspaceManager.CaptureCoachUISnapshot(markPendingRestore: true);
                LeSoCo.SplitScreen.CoachTraineeSplitScreenController.HandoffActiveMode = "Trainee";

                UnityEngine.Object.DestroyImmediate(scene1);
                scene1 = null;

                // 2. Return from Split View with NO motion clips
                scene2 = BuildMockCoachUIHierarchy(
                    out _, out _, out var rec2, out _, out _, out _, out _, out var jvc2, out _, out _);

                var fileMgr = scene2.AddComponent<LeSoCo.Serialization.MotionFileManager>();
                var dash2 = rec2.gameObject.AddComponent<RecordingDashboardPanel>();
                GameObject titleGO2 = new GameObject("Title_Input", typeof(RectTransform), typeof(TMPro.TMP_InputField));
                titleGO2.transform.SetParent(rec2.contentContainer.transform, false);
                dash2.titleInput = titleGO2.GetComponent<TMPro.TMP_InputField>();

                LeSoCo.SplitScreen.CoachTraineeSplitScreenController.HandoffCoachClip = null;
                LeSoCo.SplitScreen.CoachTraineeSplitScreenController.HandoffTraineeClip = null;
                LeSoCo.VideoEditor.VideoEditorController.ActiveSessionClip = null;
                LeSoCo.SplitScreen.CoachTraineeSplitScreenController.IsReturningFromSplitScreen = true;

                dash2.CheckAndRestoreSessionFromVideoEditor();

                Assert(Vector2.Distance(rec2.panelRect.anchoredPosition, new Vector2(315f, -190f)) < 0.5f,
                    $"RecordingDashboard custom position should survive null-clip return, got {rec2.panelRect.anchoredPosition}");
                Assert(jvc2.IsVisible && jvc2.IsFolded && Mathf.Abs(jvc2.panelRect.sizeDelta.y - 40f) < 0.5f,
                    $"JVC shrunk/folded state should survive return, got IsVisible={jvc2.IsVisible}, IsFolded={jvc2.IsFolded}, h={jvc2.panelRect.sizeDelta.y}");
                Assert(dash2.currentTargetMode == RecordingDashboardPanel.RecordTargetMode.Trainee,
                    $"Target mode should remain Trainee on return, got {dash2.currentTargetMode}");
                Assert(dash2.titleInput.text == "Custom_Drill_Draft",
                    $"Draft title input should be preserved on empty return, got '{dash2.titleInput.text}'");
                Assert(fileMgr.CurrentCoachStandard == null && fileMgr.CurrentTraineeAttempt == null,
                    "Motion buffers should remain clean when no clips were loaded.");
            }
            finally
            {
                if (scene1 != null) UnityEngine.Object.DestroyImmediate(scene1);
                if (scene2 != null) UnityEngine.Object.DestroyImmediate(scene2);
                LeSoCo.SplitScreen.CoachTraineeSplitScreenController.IsReturningFromSplitScreen = false;
                PlayerPrefs.DeleteKey(LeSoCo.SplitScreen.CoachTraineeSplitScreenController.PREF_KEY_RETURNING_FROM_SPLITSCREEN);
                WorkspaceManager.ClearCapturedCoachUISnapshot();
            }
        }

        private static void TestLegacyMotionImportRealignsAndAttachesAnnotationsToBodyParts()
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Resources/Soccer_Player.prefab");
            if (prefab == null) return;

            GameObject legacyAvatar = null;
            GameObject testRoot = null;

            try
            {
                // 1. Author a legacy .lsc clip under the old pre-v1.3.8 identity root where the player runs 2.4m forward across frames 0..59
                legacyAvatar = UnityEngine.Object.Instantiate(prefab, Vector3.zero, Quaternion.identity);
                Animator legacyAnim = legacyAvatar.GetComponentInChildren<Animator>(true);
                Assert(legacyAnim != null && legacyAnim.isHuman, "Expected Humanoid Animator on Soccer_Player prefab.");

                Transform legacyHips = legacyAnim.GetBoneTransform(HumanBodyBones.Hips);
                Vector3 baseHipLocal = legacyHips.localPosition;

                var buffer = new List<KinematicRingBuffer.FrameData>();
                for (int f = 0; f < 60; f++)
                {
                    var fd = new KinematicRingBuffer.FrameData
                    {
                        timeStamp = f / 60f,
                        hipPosition = baseHipLocal + new Vector3(0f, 0f, f * 0.04f) // Moves 2.4m forward by frame 59
                    };
                    foreach (HumanBodyBones b in Enum.GetValues(typeof(HumanBodyBones)))
                    {
                        if (b == HumanBodyBones.LastBone) continue;
                        Transform bt = legacyAnim.GetBoneTransform(b);
                        if (bt != null) fd.boneRotations[b] = bt.localRotation;
                    }
                    buffer.Add(fd);
                }

                // Pose at frame 15 to sample Chest world position under old identity root
                legacyHips.localPosition = buffer[15].hipPosition;
                Vector3 oldChestWorldAt15 = legacyAnim.GetBoneTransform(HumanBodyBones.Chest).position + new Vector3(0f, 0f, 0.14f);

                // Pose at frame 45 to sample LeftHand world position under old identity root
                legacyHips.localPosition = buffer[45].hipPosition;
                Vector3 oldHandWorldAt45 = legacyAnim.GetBoneTransform(HumanBodyBones.LeftHand).position + new Vector3(-0.04f, 0f, 0f);

                // Pose at frame 55 to sample RightFoot world position under old identity root
                legacyHips.localPosition = buffer[55].hipPosition;
                Vector3 oldFootWorldAt55 = legacyAnim.GetBoneTransform(HumanBodyBones.RightFoot).position + new Vector3(0f, 0.02f, 0.10f);

                // Legacy annotations: no hasBoneAttachment, out-of-sequence tagIDs (0, 5, 9), only legacy world-space cameraFocusPoint
                var legacyAnnotations = new List<LeSoCo.Serialization.SpatialAnnotation>
                {
                    new LeSoCo.Serialization.SpatialAnnotation
                    {
                        tagID = 0,
                        frameIndex = 15,
                        cameraFocusPoint = oldChestWorldAt15,
                        title = "Legacy Chest Note",
                        commentText = "Keep torso upright"
                    },
                    new LeSoCo.Serialization.SpatialAnnotation
                    {
                        tagID = 5,
                        frameIndex = 45,
                        cameraFocusPoint = oldHandWorldAt45,
                        title = "Legacy Arm Note",
                        commentText = "Balance arm out"
                    },
                    new LeSoCo.Serialization.SpatialAnnotation
                    {
                        tagID = 9,
                        frameIndex = 55,
                        cameraFocusPoint = oldFootWorldAt55,
                        title = "Legacy Foot Note",
                        commentText = "Lock ankle on strike"
                    }
                };

                var meta = new LeSoCo.Serialization.ClipMetadata
                {
                    title = "Legacy_Coach_Kick",
                    athleteName = "Coach",
                    isCoachStandard = true,
                    fps = 60f
                };
                var legacyClip = LeSoCo.Serialization.LeSoCoClip.CreateFromBuffer(buffer, meta, buffer, null, legacyAnnotations);

                UnityEngine.Object.DestroyImmediate(legacyAvatar);
                legacyAvatar = null;

                // 2. Simulate current LeSoCo v1.3.8 scene where the character model is rotated ~167.87 deg to face front
                testRoot = new GameObject("Test_LegacyImport_Root");
                Quaternion v138Rotation = new Quaternion(0f, 0.9944045f, 0f, 0.10563996f);
                GameObject currentAvatar = UnityEngine.Object.Instantiate(prefab, Vector3.zero, v138Rotation, testRoot.transform);
                Animator currentAnim = currentAvatar.GetComponentInChildren<Animator>(true);

                var replayMgr = testRoot.AddComponent<ReplayManager>();
                replayMgr.liveAvatar = currentAvatar;
                replayMgr.playerAnimator = currentAnim;
                replayMgr.replayAvatarAnimator = currentAnim;
                replayMgr.isCoachMode = true;

                var fileMgr = testRoot.AddComponent<LeSoCo.Serialization.MotionFileManager>();
                fileMgr.replayManager = replayMgr;

                var annoMgr = testRoot.AddComponent<AnnotationManager>();
                annoMgr.replayManager = replayMgr;

                // Import the legacy Coach clip (which scrubs ReplayManager to frame 0 while annotations are at frames 15, 45, 55)
                bool loaded = fileMgr.LoadClipInstance(legacyClip, "legacy_coach.lsc", setAsCoachStandard: true);
                Assert(loaded, "Expected legacy clip to load cleanly.");

                var markers = UnityEngine.Object.FindObjectsByType<Annotation3DMarker>(FindObjectsSortMode.None);
                Assert(markers.Length == 3, $"Expected 3 spawned annotation markers, got {markers.Length}");

                Array.Sort(markers, (a, b) => a.annotationData.tagID.CompareTo(b.annotationData.tagID));

                // 3. Verify sequential numbering 1, 2, 3
                Assert(markers[0].annotationData.tagID == 1 && markers[0].textMesh.text == "1", "First marker must be numbered 1.");
                Assert(markers[1].annotationData.tagID == 2 && markers[1].textMesh.text == "2", "Second marker must be numbered 2.");
                Assert(markers[2].annotationData.tagID == 3 && markers[2].textMesh.text == "3", "Third marker must be numbered 3.");

                // 4. Verify every marker is parented to a bone on currentAnim (NEVER floating unparented in space)
                for (int i = 0; i < markers.Length; i++)
                {
                    Assert(markers[i].transform.parent != null && markers[i].transform.IsChildOf(currentAnim.transform),
                        $"Marker #{markers[i].annotationData.tagID} must be parented directly to a character bone, not floating.");
                    Assert(markers[i].attachedBone != HumanBodyBones.LastBone,
                        $"Marker #{markers[i].annotationData.tagID} must have a valid HumanBodyBones attachment.");
                }

                // 5. Even at Frame 0, markers must sit directly on the Frame-0 character's body parts (not meters away at Frame 55's old world pos!)
                Transform currChest = currentAnim.GetBoneTransform(HumanBodyBones.Chest);
                Transform currHand = currentAnim.GetBoneTransform(HumanBodyBones.LeftHand);
                Transform currFoot = currentAnim.GetBoneTransform(HumanBodyBones.RightFoot);

                Assert(Vector3.Distance(markers[0].transform.position, currChest.position) < 0.32f,
                    $"Marker #1 should sit on the character's upper torso at Frame 0, dist={Vector3.Distance(markers[0].transform.position, currChest.position):F3}m");
                Assert(Vector3.Distance(markers[1].transform.position, currHand.position) < 0.25f,
                    $"Marker #2 should sit on the character's left hand/forearm at Frame 0, dist={Vector3.Distance(markers[1].transform.position, currHand.position):F3}m");
                Assert(Vector3.Distance(markers[2].transform.position, currFoot.position) < 0.30f,
                    $"Marker #3 should sit on the character's right foot at Frame 0, dist={Vector3.Distance(markers[2].transform.position, currFoot.position):F3}m");

                // 6. Scrubbing to Frame 55 must move all markers seamlessly along with the character's moving body parts
                Vector3 footMarkerAtFrame0 = markers[2].transform.position;
                replayMgr.ScrubToFrame(55);
                markers[2].SyncBodyPartAttachment(currentAnim);
                Vector3 footMarkerAtFrame55 = markers[2].transform.position;

                Assert(Vector3.Distance(footMarkerAtFrame0, footMarkerAtFrame55) > 1.5f,
                    "Foot marker must move across the field with the character's foot rather than floating stationary.");
                Assert(Vector3.Distance(footMarkerAtFrame55, currFoot.position) < 0.30f,
                    "Foot marker must remain attached to the right foot at Frame 55.");
            }
            finally
            {
                if (legacyAvatar != null) UnityEngine.Object.DestroyImmediate(legacyAvatar);
                if (testRoot != null)
                {
                    var allMarkers = UnityEngine.Object.FindObjectsByType<Annotation3DMarker>(FindObjectsInactive.Include, FindObjectsSortMode.None);
                    for (int i = 0; i < allMarkers.Length; i++)
                    {
                        if (allMarkers[i] != null) UnityEngine.Object.DestroyImmediate(allMarkers[i].gameObject);
                    }
                    UnityEngine.Object.DestroyImmediate(testRoot);
                }
            }
        }

        private static void TestAnnotationMarkerDoesNotShiftOrDriftWhenCameraTurns()
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Resources/Soccer_Player.prefab");
            if (prefab == null) return;

            GameObject testRoot = null;
            Annotation3DMarker marker = null;

            try
            {
                // 1. Verify DefaultExecutionOrder(1100) is strictly after CoachOrbitCamera's order
                var markerOrderAttr = (DefaultExecutionOrder)Attribute.GetCustomAttribute(
                    typeof(Annotation3DMarker), typeof(DefaultExecutionOrder));
                var camOrderAttr = (DefaultExecutionOrder)Attribute.GetCustomAttribute(
                    typeof(CoachOrbitCamera), typeof(DefaultExecutionOrder));
                Assert(markerOrderAttr != null && markerOrderAttr.order >= 1100,
                    $"Annotation3DMarker must run with DefaultExecutionOrder >= 1100, got {markerOrderAttr?.order}");
                if (camOrderAttr != null)
                {
                    Assert(markerOrderAttr.order > camOrderAttr.order,
                        $"Annotation3DMarker order ({markerOrderAttr.order}) must exceed CoachOrbitCamera order ({camOrderAttr.order}).");
                }

                // 2. Setup character + off-center surface annotation anchored on chest bone
                testRoot = new GameObject("Test_MarkerParallax_Root");
                GameObject avatar = UnityEngine.Object.Instantiate(prefab, Vector3.zero, Quaternion.identity, testRoot.transform);
                Animator anim = avatar.GetComponentInChildren<Animator>(true);
                Assert(anim != null && anim.isHuman, "Soccer_Player prefab must have a Humanoid Animator.");

                Transform chestBone = anim.GetBoneTransform(HumanBodyBones.Chest);
                Assert(chestBone != null, "Chest bone must exist.");

                CharacterHitboxHelper.EnsureCharacterColliders();

                var replayMgr = testRoot.AddComponent<ReplayManager>();
                replayMgr.liveAvatar = avatar;
                replayMgr.playerAnimator = anim;
                replayMgr.replayAvatarAnimator = anim;
                replayMgr.isCoachMode = true;

                Vector3 chestQuery = chestBone.position + new Vector3(0.18f, 0.04f, 0.25f);
                bool snapped = CharacterHitboxHelper.TrySnapToNearestBodySurface(anim, chestQuery, out var attach);
                Assert(snapped && attach.isValid, "Expected TrySnapToNearestBodySurface to succeed.");

                var anno = new LeSoCo.Serialization.SpatialAnnotation
                {
                    tagID = 1,
                    frameIndex = 0,
                    cameraFocusPoint = attach.surfaceWorldPoint,
                    hasBoneAttachment = true,
                    attachedBoneName = attach.boneType.ToString(),
                    boneLocalPosition = attach.boneLocalPosition,
                    boneLocalNormal = attach.boneLocalNormal,
                    bodyPartName = attach.bodyPartName
                };

                marker = Annotation3DMarker.SpawnMarker(anno, attach.boneTransform, isCoachAnnotation: true);
                Assert(marker != null, "SpawnMarker must succeed.");

                // 3. Verify co-planar zero-parallax pin geometry and flattened discs
                Transform rimT = marker.transform.Find("Rim");
                Transform bubbleT = marker.visualBubble != null ? marker.visualBubble.transform : marker.transform.Find("Bubble");
                Assert(rimT != null && bubbleT != null && marker.textMesh != null,
                    "Marker must contain Rim, Bubble, and TextMeshPro children.");

                Assert(Vector3.Distance(rimT.localPosition, Vector3.zero) < 1e-6f,
                    $"Rim localPosition must be Vector3.zero, got {rimT.localPosition}");
                Assert(Vector3.Distance(bubbleT.localPosition, Vector3.zero) < 1e-6f,
                    $"Bubble localPosition must be Vector3.zero (no Z parallax), got {bubbleT.localPosition}");
                Assert(Vector3.Distance(marker.textMesh.transform.localPosition, Vector3.zero) < 1e-6f,
                    $"TextMeshPro localPosition must be Vector3.zero (no Z parallax), got {marker.textMesh.transform.localPosition}");
                Assert(Mathf.Abs(rimT.localScale.z - 0.001f) < 1e-5f,
                    $"Rim must be flattened in Z (0.001f), got {rimT.localScale.z}");
                Assert(Mathf.Abs(bubbleT.localScale.z - 0.001f) < 1e-5f,
                    $"Bubble must be flattened in Z (0.001f), got {bubbleT.localScale.z}");

                // 4. Orbit camera across multiple yaw angles and run LateUpdate; world positions of marker pivot & number text must stay stationary
                GameObject camGO = new GameObject("TestOrbitCam", typeof(Camera));
                camGO.transform.SetParent(testRoot.transform, false);
                Camera testCam = camGO.GetComponent<Camera>();

                var mainCamField = typeof(Annotation3DMarker).GetField("mainCamera", BindingFlags.Instance | BindingFlags.NonPublic);
                var replayMgrField = typeof(Annotation3DMarker).GetField("replayManager", BindingFlags.Instance | BindingFlags.NonPublic);
                var lateUpdateMethod = typeof(Annotation3DMarker).GetMethod("LateUpdate", BindingFlags.Instance | BindingFlags.NonPublic);
                Assert(mainCamField != null && replayMgrField != null && lateUpdateMethod != null,
                    "Expected Annotation3DMarker private camera fields and LateUpdate method to exist.");

                mainCamField.SetValue(marker, testCam);
                replayMgrField.SetValue(marker, replayMgr);

                Vector3 expectedWorldAnchor = marker.transform.position;
                float[] yawAngles = new float[] { 0f, 45f, 90f, 180f, -60f };

                for (int i = 0; i < yawAngles.Length; i++)
                {
                    Quaternion rot = Quaternion.Euler(15f, yawAngles[i], 0f);
                    camGO.transform.rotation = rot;
                    camGO.transform.position = expectedWorldAnchor - (rot * Vector3.forward) * 2.2f + new Vector3(0.45f, 0.10f, 0f);

                    lateUpdateMethod.Invoke(marker, null);

                    float markerDrift = Vector3.Distance(marker.transform.position, expectedWorldAnchor);
                    float textDrift = Vector3.Distance(marker.textMesh.transform.position, expectedWorldAnchor);
                    float bubbleDrift = Vector3.Distance(bubbleT.position, expectedWorldAnchor);

                    Assert(markerDrift < 1e-5f,
                        $"Marker world position drifted by {markerDrift}m when camera turned to {yawAngles[i]} deg.");
                    Assert(textDrift < 1e-5f,
                        $"Number text world position shifted from circle center by {textDrift}m at {yawAngles[i]} deg.");
                    Assert(bubbleDrift < 1e-5f,
                        $"Bubble world position drifted by {bubbleDrift}m at {yawAngles[i]} deg.");
                }
            }
            finally
            {
                if (marker != null) UnityEngine.Object.DestroyImmediate(marker.gameObject);
                if (testRoot != null) UnityEngine.Object.DestroyImmediate(testRoot);
            }
        }

        private static void TestAnnotationMarkerNumberingVisibleWhenCameraIsClose()
        {
            GameObject testRoot = null;
            Annotation3DMarker marker = null;

            try
            {
                testRoot = new GameObject("Test_CloseMarkerNumbering_Root");

                // 1. Camera starts with Unity's default 0.30m nearClipPlane (which previously clipped close-up numbering)
                GameObject camGO = new GameObject("TestCoachCam", typeof(Camera), typeof(CoachOrbitCamera));
                camGO.transform.SetParent(testRoot.transform, false);
                Camera cam = camGO.GetComponent<Camera>();
                cam.nearClipPlane = 0.30f;

                CoachOrbitCamera orbitCam = camGO.GetComponent<CoachOrbitCamera>();
                var ensureClipMethod = typeof(CoachOrbitCamera).GetMethod("EnsureCloseInspectionNearClip", BindingFlags.Instance | BindingFlags.NonPublic);
                Assert(ensureClipMethod != null, "Expected CoachOrbitCamera.EnsureCloseInspectionNearClip method.");
                ensureClipMethod.Invoke(orbitCam, null);

                Assert(cam.nearClipPlane <= 0.05f,
                    $"CoachOrbitCamera must tighten nearClipPlane for close-up inspection, got {cam.nearClipPlane}");

                // 2. Spawn marker and simulate close inspection at 0.12m (well inside old 0.30m near clip plane)
                var anno = new LeSoCo.Serialization.SpatialAnnotation
                {
                    tagID = 1,
                    frameIndex = 0,
                    cameraFocusPoint = new Vector3(0f, 0.15f, 0f)
                };
                marker = Annotation3DMarker.SpawnMarker(anno, parentBone: null, isCoachAnnotation: true);
                Assert(marker != null && marker.textMesh != null && marker.bubbleRenderer != null && marker.rimRenderer != null,
                    "SpawnMarker must create Rim, Bubble, and TextMeshPro components.");

                marker.EnsureAlwaysOnTop();

                // Simulate camera starting with default 0.30m nearClipPlane even without CoachOrbitCamera helper
                cam.nearClipPlane = 0.30f;
                cam.transform.rotation = Quaternion.Euler(10f, 25f, 0f);
                cam.transform.position = marker.transform.position - cam.transform.forward * 0.12f;

                var mainCamField = typeof(Annotation3DMarker).GetField("mainCamera", BindingFlags.Instance | BindingFlags.NonPublic);
                var lateUpdateMethod = typeof(Annotation3DMarker).GetMethod("LateUpdate", BindingFlags.Instance | BindingFlags.NonPublic);
                Assert(mainCamField != null && lateUpdateMethod != null,
                    "Expected Annotation3DMarker.mainCamera and LateUpdate.");
                mainCamField.SetValue(marker, cam);
                lateUpdateMethod.Invoke(marker, null);

                Assert(cam.nearClipPlane <= 0.05f,
                    $"Annotation3DMarker must keep viewing camera nearClipPlane tight for close inspection, got {cam.nearClipPlane}");

                float viewDepth = Vector3.Dot(marker.textMesh.transform.position - cam.transform.position, cam.transform.forward);
                Assert(viewDepth > cam.nearClipPlane,
                    $"Number text view depth ({viewDepth:F3}m) must remain strictly beyond nearClipPlane ({cam.nearClipPlane:F3}m).");

                // 3. Verify render queue & sorting order keep Text strictly above Bubble and Rim
                int rimQueue = marker.rimRenderer.material != null ? marker.rimRenderer.material.renderQueue : -1;
                int bubbleQueue = marker.bubbleRenderer.material != null ? marker.bubbleRenderer.material.renderQueue : -1;
                int textQueue = marker.textMesh.fontSharedMaterial != null ? marker.textMesh.fontSharedMaterial.renderQueue : -1;

                Assert(rimQueue == 4000 && bubbleQueue == 4001 && textQueue == 4005,
                    $"Expected renderQueue ordering Rim(4000) < Bubble(4001) < Text(4005), got {rimQueue}, {bubbleQueue}, {textQueue}.");
                Assert(marker.textMesh.sortingOrder > marker.bubbleRenderer.sortingOrder &&
                       marker.bubbleRenderer.sortingOrder > marker.rimRenderer.sortingOrder,
                    $"Expected sortingOrder Rim({marker.rimRenderer.sortingOrder}) < Bubble({marker.bubbleRenderer.sortingOrder}) < Text({marker.textMesh.sortingOrder}).");
                Assert(marker.textMesh.text == "1" && marker.textMesh.color.a > 0.9f,
                    "Annotation numbering text must remain populated and opaque.");
            }
            finally
            {
                if (marker != null) UnityEngine.Object.DestroyImmediate(marker.gameObject);
                if (testRoot != null) UnityEngine.Object.DestroyImmediate(testRoot);
            }
        }

        private static void TestStandaloneExeOnlyUILayoutPersistence()
        {
            WorkspaceManager.ClearCapturedCoachUISnapshot();
            WorkspaceManager.PersistLayoutOnDiskOverrideForTests = null;
            WorkspaceManager.PersistedLayoutPathOverrideForTests = null;

            string tempPath = System.IO.Path.Combine(
                System.IO.Path.GetTempPath(),
                $"lesoco_ui_persist_test_{System.Guid.NewGuid():N}.json");

            GameObject scene1 = null;
            GameObject scene2 = null;

            try
            {
                // 1. Strictly verify Unity Editor mode does NOT persist or load the .exe layout preference
                Assert(!WorkspaceManager.ShouldPersistLayoutToDisk(),
                    "In Unity Editor (without standalone override), ShouldPersistLayoutToDisk() must be false.");

                WorkspaceManager.PersistedLayoutPathOverrideForTests = tempPath;
                scene1 = BuildMockCoachUIHierarchy(
                    out var wm1, out var dm1, out var rec1, out var anno1, out var ana1, out var ws1, out var timeline1, out var jvc1, out var jvcToggle1, out var cam1);

                Assert(!WorkspaceManager.SavePersistedCoachUILayout(),
                    "SavePersistedCoachUILayout must be a no-op in Unity Editor.");
                Assert(!System.IO.File.Exists(tempPath),
                    "Editor mode must never create the standalone .exe UI layout file.");
                Assert(!WorkspaceManager.TryLoadPersistedCoachUILayout(out _),
                    "TryLoadPersistedCoachUILayout must return false in Unity Editor.");

                // 2. Simulate standalone .exe mode: arrange fixed UI preferences
                WorkspaceManager.PersistLayoutOnDiskOverrideForTests = true;
                Assert(WorkspaceManager.ShouldPersistLayoutToDisk(),
                    "Standalone .exe simulation override must enable ShouldPersistLayoutToDisk().");

                rec1.panelRect.anchoredPosition = new Vector2(310f, -140f);
                ana1.SnapTo(rec1, true, Vector2.zero);
                timeline1.ToggleFold();
                anno1.MinimizeToCornerTab();
                wm1.UpdateParkingSlotVisual(anno1.panelID, true);
                jvc1.RestoreStateImmediate(visible: false, folded: false, savedExpandedHeight: 480f, savedFoldedHeight: 40f, savedPosY: 0f);

                // Also add transient draft text to confirm transient session fields are NOT saved to standalone UI preference
                var dash1 = rec1.gameObject.AddComponent<RecordingDashboardPanel>();
                GameObject titleGO = new GameObject("Title_Input", typeof(RectTransform), typeof(TMPro.TMP_InputField));
                titleGO.transform.SetParent(rec1.contentContainer.transform, false);
                dash1.titleInput = titleGO.GetComponent<TMPro.TMP_InputField>();
                dash1.titleInput.text = "Transient_Draft_Should_Not_Persist";

                bool saved = WorkspaceManager.SavePersistedCoachUILayout();
                Assert(saved && System.IO.File.Exists(tempPath),
                    "Standalone .exe mode must save fixed UI layout preference to disk.");

                // 3. Simulate closing .exe and reopening fresh (destroy scene1 + clear static in-memory snapshot)
                UnityEngine.Object.DestroyImmediate(scene1);
                scene1 = null;
                WorkspaceManager.ClearCapturedCoachUISnapshot();

                scene2 = BuildMockCoachUIHierarchy(
                    out var wm2, out var dm2, out var rec2, out var anno2, out var ana2, out var ws2, out var timeline2, out var jvc2, out var jvcToggle2, out var cam2);

                Assert(WorkspaceManager.TryLoadPersistedCoachUILayout(out var loadedSnapshot) && loadedSnapshot != null,
                    "Standalone .exe restart must load persisted UI layout preference from disk.");
                Assert(!loadedSnapshot.hasDashboardState && !loadedSnapshot.hasAnnotationToolboxDraft && !loadedSnapshot.hasCameraState,
                    "Persisted standalone UI layout must strip transient session drafts and camera state.");

                WorkspaceManager.ApplyCapturedCoachUISnapshot(loadedSnapshot, applyCameraState: false);

                Assert(Vector2.Distance(rec2.panelRect.anchoredPosition, new Vector2(310f, -140f)) < 1f,
                    $"RecordingDashboard position should persist across .exe restart, got {rec2.panelRect.anchoredPosition}");
                Assert(ana2.parentPanel == rec2 && ana2.SnappedSide == SnapSide.Right,
                    "AnalyticsDashboard right-snap attachment to RecordingDashboard should persist across .exe restart.");
                Assert(timeline2.IsFolded,
                    "Timeline folded state should persist across .exe restart.");
                Assert(anno2.CurrentState == DockState.Minimized && !anno2.gameObject.activeSelf,
                    "AnnotationToolbox minimized state should persist across .exe restart.");
                Assert(!jvc2.IsVisible,
                    "JVC_SubPanel closed state should persist across .exe restart.");

                // 4. Verify ResetToDefault clears the persisted file cleanly
                wm2.ResetToDefault();
                Assert(!System.IO.File.Exists(tempPath),
                    "ResetToDefault in standalone mode should clear the persisted layout file.");
            }
            finally
            {
                WorkspaceManager.PersistLayoutOnDiskOverrideForTests = null;
                WorkspaceManager.PersistedLayoutPathOverrideForTests = null;
                WorkspaceManager.ClearCapturedCoachUISnapshot();
                if (scene1 != null) UnityEngine.Object.DestroyImmediate(scene1);
                if (scene2 != null) UnityEngine.Object.DestroyImmediate(scene2);
                if (System.IO.File.Exists(tempPath)) System.IO.File.Delete(tempPath);
            }
        }

        private static void TestOccludedAnnotationMarkerTurnsTransparentAndYieldsPriority()
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Resources/Soccer_Player.prefab");
            if (prefab == null) return;

            GameObject testRoot = null;
            Annotation3DMarker frontMarker = null;
            Annotation3DMarker backMarker = null;

            try
            {
                testRoot = new GameObject("Test_MarkerOcclusion_Root");
                GameObject avatar = UnityEngine.Object.Instantiate(prefab, Vector3.zero, Quaternion.identity, testRoot.transform);
                Animator anim = avatar.GetComponentInChildren<Animator>(true);
                Assert(anim != null && anim.isHuman, "Soccer_Player prefab must have a Humanoid Animator.");

                Transform chestBone = anim.GetBoneTransform(HumanBodyBones.Chest);
                Assert(chestBone != null, "Chest bone must exist.");

                CharacterHitboxHelper.EnsureCharacterColliders();

                var replayMgr = testRoot.AddComponent<ReplayManager>();
                replayMgr.liveAvatar = avatar;
                replayMgr.playerAnimator = anim;
                replayMgr.replayAvatarAnimator = anim;
                replayMgr.isCoachMode = true;

                // Place #1 on the front (+Z) of chest and #2 on the back (-Z) of chest
                Vector3 frontDir = chestBone.forward.sqrMagnitude > 1e-4f ? chestBone.forward.normalized : Vector3.forward;
                Assert(CharacterHitboxHelper.TrySnapToNearestBodySurface(anim, chestBone.position + frontDir * 0.35f, out var frontAttach) && frontAttach.isValid,
                    "Expected front chest snap to succeed.");
                Assert(CharacterHitboxHelper.TrySnapToNearestBodySurface(anim, chestBone.position - frontDir * 0.35f, out var backAttach) && backAttach.isValid,
                    "Expected back chest snap to succeed.");

                var frontAnno = new LeSoCo.Serialization.SpatialAnnotation
                {
                    tagID = 1,
                    frameIndex = 0,
                    cameraFocusPoint = frontAttach.surfaceWorldPoint,
                    hasBoneAttachment = true,
                    attachedBoneName = frontAttach.boneType.ToString(),
                    boneLocalPosition = frontAttach.boneLocalPosition,
                    boneLocalNormal = frontAttach.boneLocalNormal,
                    bodyPartName = frontAttach.bodyPartName
                };
                var backAnno = new LeSoCo.Serialization.SpatialAnnotation
                {
                    tagID = 2,
                    frameIndex = 0,
                    cameraFocusPoint = backAttach.surfaceWorldPoint,
                    hasBoneAttachment = true,
                    attachedBoneName = backAttach.boneType.ToString(),
                    boneLocalPosition = backAttach.boneLocalPosition,
                    boneLocalNormal = backAttach.boneLocalNormal,
                    bodyPartName = backAttach.bodyPartName
                };

                frontMarker = Annotation3DMarker.SpawnMarker(frontAnno, frontAttach.boneTransform, isCoachAnnotation: true);
                backMarker = Annotation3DMarker.SpawnMarker(backAnno, backAttach.boneTransform, isCoachAnnotation: true);
                Assert(frontMarker != null && backMarker != null, "Expected both front and back markers to spawn.");

                GameObject camGO = new GameObject("TestOcclusionCam", typeof(Camera));
                camGO.transform.SetParent(testRoot.transform, false);
                Camera cam = camGO.GetComponent<Camera>();

                var mainCamField = typeof(Annotation3DMarker).GetField("mainCamera", BindingFlags.Instance | BindingFlags.NonPublic);
                var replayMgrField = typeof(Annotation3DMarker).GetField("replayManager", BindingFlags.Instance | BindingFlags.NonPublic);
                var lateUpdateMethod = typeof(Annotation3DMarker).GetMethod("LateUpdate", BindingFlags.Instance | BindingFlags.NonPublic);
                var topmostMethod = typeof(Annotation3DMarker).GetMethod("GetTopmostMarkerUnderRay", BindingFlags.Static | BindingFlags.NonPublic);
                Assert(mainCamField != null && replayMgrField != null && lateUpdateMethod != null && topmostMethod != null,
                    "Expected Annotation3DMarker visibility and hit-priority internals to exist.");

                mainCamField.SetValue(frontMarker, cam);
                mainCamField.SetValue(backMarker, cam);
                replayMgrField.SetValue(frontMarker, replayMgr);
                replayMgrField.SetValue(backMarker, replayMgr);

                // 1. Camera in front looking at +Z side of chest: #1 visible/opaque, #2 occluded/transparent
                Vector3 chestCenter = chestBone.position;
                cam.transform.position = chestCenter + frontDir * 2.0f;
                cam.transform.LookAt(chestCenter);

                lateUpdateMethod.Invoke(frontMarker, null);
                lateUpdateMethod.Invoke(backMarker, null);

                Assert(!frontMarker.IsOccluded && frontMarker.CurrentOpacityFactor > 0.95f,
                    $"Front-facing marker #1 should be visible and opaque, got IsOccluded={frontMarker.IsOccluded}, opacity={frontMarker.CurrentOpacityFactor}");
                Assert(backMarker.IsOccluded && backMarker.CurrentOpacityFactor <= Annotation3DMarker.OccludedOpacity + 0.01f,
                    $"Back-facing marker #2 should turn transparent, got IsOccluded={backMarker.IsOccluded}, opacity={backMarker.CurrentOpacityFactor}");

                Assert(frontMarker.bubbleRenderer.material.renderQueue == 4001 && backMarker.bubbleRenderer.material.renderQueue == 3991,
                    $"Visible marker queue (4001) must layer strictly above occluded marker queue (3991), got {frontMarker.bubbleRenderer.material.renderQueue} vs {backMarker.bubbleRenderer.material.renderQueue}");
                Assert(frontMarker.textMesh.color.a > 0.9f && backMarker.textMesh.color.a < 0.4f,
                    $"Visible text should stay opaque while occluded text turns transparent, got {frontMarker.textMesh.color.a} vs {backMarker.textMesh.color.a}");

                // Ray through #1 toward #2 must prioritize visible #1
                Ray rayFrontToBack = new Ray(cam.transform.position, (frontMarker.transform.position - cam.transform.position).normalized);
                var picked = topmostMethod.Invoke(null, new object[] { rayFrontToBack }) as Annotation3DMarker;
                Assert(picked == frontMarker,
                    $"Ray hitting both visible #1 and occluded #2 must select visible #1, got {(picked != null ? picked.name : "null")}");

                // 2. Turn camera 180 degrees to the back side: #2 becomes visible/opaque, #1 turns transparent
                cam.transform.position = chestCenter - frontDir * 2.0f;
                cam.transform.LookAt(chestCenter);

                lateUpdateMethod.Invoke(frontMarker, null);
                lateUpdateMethod.Invoke(backMarker, null);

                Assert(frontMarker.IsOccluded && frontMarker.CurrentOpacityFactor <= Annotation3DMarker.OccludedOpacity + 0.01f,
                    $"After turning camera 180 deg, marker #1 should turn transparent, got IsOccluded={frontMarker.IsOccluded}, opacity={frontMarker.CurrentOpacityFactor}");
                Assert(!backMarker.IsOccluded && backMarker.CurrentOpacityFactor > 0.95f,
                    $"After turning camera 180 deg, marker #2 should be visible and opaque, got IsOccluded={backMarker.IsOccluded}, opacity={backMarker.CurrentOpacityFactor}");
            }
            finally
            {
                if (frontMarker != null) UnityEngine.Object.DestroyImmediate(frontMarker.gameObject);
                if (backMarker != null) UnityEngine.Object.DestroyImmediate(backMarker.gameObject);
                if (testRoot != null) UnityEngine.Object.DestroyImmediate(testRoot);
            }
        }

        private static void TestMotionSaveInfoDialogTutorialButton()
        {
            GameObject canvasGO = null;
            try
            {
                canvasGO = new GameObject("Test_SaveDialog_Canvas", typeof(Canvas));
                canvasGO.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;

                MotionSaveInfoDialog.Dismiss();
                MotionSaveInfoDialog.Show(null, isCoach: false, initialTitle: "", initialAthlete: "EXP01", onConfirm: null, onCancel: null);

                Assert(MotionSaveInfoDialog.IsOpen && MotionSaveInfoDialog.Instance != null,
                    "MotionSaveInfoDialog should be open after Show().");
                Assert(!MotionSaveInfoDialog.Instance.IsTutorialOpen,
                    "Tutorial overlay should start closed when MotionSaveInfoDialog opens.");

                Transform dialogT = MotionSaveInfoDialog.Instance.transform.Find("MotionSaveInfo_Overlay/Dialog_Window");
                Assert(dialogT != null, "Expected Dialog_Window inside MotionSaveInfo_Overlay.");
                var dialogRect = dialogT.GetComponent<RectTransform>();
                Assert(dialogRect.sizeDelta.x >= 650f && dialogRect.sizeDelta.y >= 600f,
                    $"Expected enlarged MotionSaveInfoDialog window (>=650x600), got {dialogRect.sizeDelta}");

                Transform closeT = MotionSaveInfoDialog.Instance.transform.Find("MotionSaveInfo_Overlay/Dialog_Window/Title_Bar/Close_Btn");
                Transform tutBtnT = MotionSaveInfoDialog.Instance.transform.Find("MotionSaveInfo_Overlay/Dialog_Window/Title_Bar/Tutorial_Btn");
                Transform titleT = MotionSaveInfoDialog.Instance.transform.Find("MotionSaveInfo_Overlay/Dialog_Window/Title_Bar/Header_Title");
                Assert(closeT != null && tutBtnT != null && titleT != null,
                    "Title bar must contain Header_Title, Tutorial_Btn ('?'), and Close_Btn ('x').");

                var closeRect = closeT.GetComponent<RectTransform>();
                var tutRect = tutBtnT.GetComponent<RectTransform>();
                var titleRect = titleT.GetComponent<RectTransform>();
                Assert(tutRect.anchoredPosition.x < closeRect.anchoredPosition.x,
                    $"Tutorial '?' button ({tutRect.anchoredPosition.x}) must sit to the left of Close button ({closeRect.anchoredPosition.x}).");
                Assert(Mathf.Abs(closeRect.anchoredPosition.x - tutRect.anchoredPosition.x) >= closeRect.sizeDelta.x,
                    "Tutorial '?' button and Close button must not overlap.");
                Assert(titleRect.offsetMax.x <= tutRect.anchoredPosition.x - tutRect.sizeDelta.x,
                    "Header_Title right margin must clear Tutorial '?' button.");

                var tutLabel = tutBtnT.GetComponentInChildren<TMPro.TextMeshProUGUI>(true);
                Assert(tutLabel != null && tutLabel.text == "?",
                    $"Expected Tutorial_Btn label '?', got '{tutLabel?.text}'.");

                var tutBtn = tutBtnT.GetComponent<UnityEngine.UI.Button>();
                Assert(tutBtn != null, "Tutorial_Btn must have a Button component.");
                tutBtn.onClick.Invoke();
                Assert(MotionSaveInfoDialog.Instance.IsTutorialOpen && MotionSaveInfoDialog.IsOpen,
                    "Clicking '?' button must open the tutorial overlay while keeping the save dialog open.");

                var gotItT = MotionSaveInfoDialog.Instance.transform.Find("MotionSaveInfo_Overlay/TrialName_Tutorial_Overlay/Tutorial_Window/Tutorial_Footer/GotIt_Button");
                Assert(gotItT != null, "Expected GotIt_Button inside the tutorial window.");
                gotItT.GetComponent<UnityEngine.UI.Button>().onClick.Invoke();
                Assert(!MotionSaveInfoDialog.Instance.IsTutorialOpen && MotionSaveInfoDialog.IsOpen,
                    "Clicking 'Got It' must close only the tutorial overlay and leave the save dialog open.");
            }
            finally
            {
                MotionSaveInfoDialog.Dismiss();
                if (MotionSaveInfoDialog.Instance != null)
                {
                    UnityEngine.Object.DestroyImmediate(MotionSaveInfoDialog.Instance.gameObject);
                }
                if (canvasGO != null)
                {
                    UnityEngine.Object.DestroyImmediate(canvasGO);
                }
            }
        }

        private static void Assert(bool condition, string message)
        {
            if (!condition)
            {
                throw new Exception(message);
            }
        }
    }
}
