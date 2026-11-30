using System;
using System.Collections.Generic;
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

        private static void Assert(bool condition, string message)
        {
            if (!condition)
            {
                throw new Exception(message);
            }
        }
    }
}
