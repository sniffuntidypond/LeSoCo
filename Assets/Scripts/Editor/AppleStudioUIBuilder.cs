using UnityEngine;
using UnityEditor;
using UnityEngine.UI;
using TMPro;
using LeSoCo.UI;

namespace LeSoCo.EditorScripts
{
    /// <summary>
    /// Builds the streamlined Apple Dark Pro (iPadOS / macOS Studio Stage) UI for LeSoCo's primary coaching scenes.
    /// Replaces legacy multi-window DockablePanels, ParkingLot_2x2, and Global_Toolbar with 3 non-overlapping zones:
    ///   1. Top_Studio_Bar (Session status pill, 4-way segmented mode picker, quick actions)
    ///   2. Side_Sheet (Single collapsible contextual drawer switching between Capture, Annotate, Metrics, More)
    ///   3. Bottom_Playback_Dock (Unified timeline scrubber, transport, annotation nav, + on-demand Jog_Popover)
    /// All existing runtime controllers (RecordingDashboardPanel, ReplayControllerPanel, AnnotationToolboxPanel,
    /// AnalyticsDashboardPanel, WorkspaceMenuController) are preserved and bound directly.
    /// </summary>
    public static class AppleStudioUIBuilder
    {
        private static readonly string[] TabDisplayNames = new string[] { "Capture", "Annotate", "Metrics", "More" };

        [MenuItem("LeSoCo/UI/Build Apple Studio UI", false, 20)]
        public static void BuildAppleStudioUI()
        {
            Canvas canvas = Object.FindFirstObjectByType<Canvas>();
            if (canvas == null)
            {
                GameObject canvasGO = new GameObject("Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
                canvas = canvasGO.GetComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            }

            ModernUITheme.ConfigureCanvasFor4K(canvas, 0.88f);

            if (Object.FindFirstObjectByType<UnityEngine.EventSystems.EventSystem>() == null)
            {
                new GameObject("EventSystem", typeof(UnityEngine.EventSystems.EventSystem), typeof(UnityEngine.EventSystems.StandaloneInputModule));
            }

            // Clean up any existing Apple Studio containers before rebuilding
            DestroyIfExists(canvas.transform, "Top_Studio_Bar");
            DestroyIfExists(canvas.transform, "Side_Sheet");
            DestroyIfExists(canvas.transform, "Btn_DrawerExpand");
            DestroyIfExists(canvas.transform, "Bottom_Playback_Dock");
            DestroyIfExists(canvas.transform, "Jog_Popover");
            DestroyIfExists(canvas.transform, "ParkingLot_2x2");
            DestroyIfExists(canvas.transform, "Global_Toolbar");

            // Ensure WorkspaceManager and core controllers exist on WorkspaceManager root
            GameObject wmGO = GameObject.Find("WorkspaceManager");
            if (wmGO == null)
            {
                wmGO = new GameObject("WorkspaceManager");
                wmGO.transform.SetParent(canvas.transform, false);
            }

            WorkspaceManager wm = wmGO.GetComponent<WorkspaceManager>() ?? wmGO.AddComponent<WorkspaceManager>();
            StudioNavigationController studioNav = wmGO.GetComponent<StudioNavigationController>() ?? wmGO.AddComponent<StudioNavigationController>();
            RecordingDashboardPanel recDashboard = wmGO.GetComponent<RecordingDashboardPanel>() ?? wmGO.AddComponent<RecordingDashboardPanel>();
            AnalyticsDashboardPanel analyticsPanel = wmGO.GetComponent<AnalyticsDashboardPanel>() ?? wmGO.AddComponent<AnalyticsDashboardPanel>();
            WorkspaceMenuController wsMenuCtrl = wmGO.GetComponent<WorkspaceMenuController>() ?? wmGO.AddComponent<WorkspaceMenuController>();

            analyticsPanel.analyzer = Object.FindFirstObjectByType<LeSoCo.PoseAssess.CoachMetricsAnalyzer>()
                                      ?? wmGO.GetComponent<LeSoCo.PoseAssess.CoachMetricsAnalyzer>()
                                      ?? wmGO.AddComponent<LeSoCo.PoseAssess.CoachMetricsAnalyzer>();

            // 1. Top Studio Capsule Bar
            BuildTopStudioBar(canvas.transform, studioNav, recDashboard);

            // 2. Single Contextual Side Sheet (Capture | Annotate | Metrics | More)
            BuildSideSheet(canvas.transform, studioNav, recDashboard, analyticsPanel, wsMenuCtrl);

            // 3. Unified Bottom Playback Dock
            ReplayControllerPanel replayCtrl = BuildBottomPlaybackDock(canvas.transform, studioNav);

            // 4. On-Demand Precision Jog-Shuttle Popover
            BuildJogPopover(canvas.transform, studioNav, replayCtrl);

            // Sync initial state cleanly
            studioNav.WireButtons();
            studioNav.SelectTab(StudioTab.Capture, openSheet: true, immediate: true);
            studioNav.SetJogPopoverOpen(false);
            wm.EnsureZenModeOverlay();

            // Bind recording indicator to Top Status Dot
            recDashboard.recordingIndicator = studioNav.statusDotImage;
            recDashboard.UpdateModeButtonVisuals();
            recDashboard.UpdateRecordingGlowVisuals(false);

            // Upgrade typography & vector surfaces across canvas
            ModernUITheme.UpgradeHierarchyToVectorFidelity(canvas.transform);

            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(canvas.gameObject.scene);
            Debug.Log("[LeSoCo] Apple Dark Pro Studio Stage UI built successfully!");
        }

        // =====================================================================
        // 1. TOP STUDIO CAPSULE BAR
        // =====================================================================
        private static void BuildTopStudioBar(Transform canvasTransform, StudioNavigationController nav, RecordingDashboardPanel recDash)
        {
            GameObject topBarGO = new GameObject("Top_Studio_Bar", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            topBarGO.transform.SetParent(canvasTransform, false);

            RectTransform barRect = topBarGO.GetComponent<RectTransform>();
            barRect.anchorMin = new Vector2(0f, 1f);
            barRect.anchorMax = new Vector2(1f, 1f);
            barRect.pivot = new Vector2(0.5f, 1f);
            barRect.offsetMin = new Vector2(20f, -68f);
            barRect.offsetMax = new Vector2(-20f, -14f);

            ModernUITheme.ApplyAppleGlassCard(topBarGO, ModernUITheme.AppleGlassBg, ModernUITheme.AppleGlassBorder, addShadow: true);
            nav.topBarRect = barRect;

            // --- LEFT: Session Status Pill ---
            GameObject statusPillGO = new GameObject("Status_Pill", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(HorizontalLayoutGroup));
            statusPillGO.transform.SetParent(topBarGO.transform, false);
            RectTransform statusRect = statusPillGO.GetComponent<RectTransform>();
            statusRect.anchorMin = new Vector2(0f, 0.5f);
            statusRect.anchorMax = new Vector2(0f, 0.5f);
            statusRect.pivot = new Vector2(0f, 0.5f);
            statusRect.anchoredPosition = new Vector2(12f, 0f);
            statusRect.sizeDelta = new Vector2(390f, 36f);
            ModernUITheme.ApplyApplePill(statusPillGO, ModernUITheme.ApplePillTrack, ModernUITheme.AppleDivider);

            HorizontalLayoutGroup statusHlg = statusPillGO.GetComponent<HorizontalLayoutGroup>();
            statusHlg.padding = new RectOffset(14, 10, 4, 4);
            statusHlg.spacing = 9f;
            statusHlg.childAlignment = TextAnchor.MiddleLeft;
            statusHlg.childControlWidth = true;
            statusHlg.childControlHeight = true;
            statusHlg.childForceExpandWidth = false;
            statusHlg.childForceExpandHeight = false;

            TextMeshProUGUI brandText = CreateText("Brand_Text", "LeSoCo", statusPillGO.transform, 14f, ModernUITheme.AppleTextPrimary, FontStyles.Bold, TextAlignmentOptions.Left);
            SetLayoutSize(brandText.gameObject, 60f, 24f);

            // Subtle divider
            GameObject divGO = new GameObject("Divider", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(LayoutElement));
            divGO.transform.SetParent(statusPillGO.transform, false);
            divGO.GetComponent<Image>().color = ModernUITheme.AppleGlassBorder;
            SetLayoutSize(divGO, 1f, 16f);

            // Status Dot
            GameObject dotWrap = new GameObject("Status_Dot_Wrap", typeof(RectTransform), typeof(LayoutElement));
            dotWrap.transform.SetParent(statusPillGO.transform, false);
            SetLayoutSize(dotWrap, 12f, 24f);

            GameObject dotGO = new GameObject("Status_Dot", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            dotGO.transform.SetParent(dotWrap.transform, false);
            RectTransform dotRect = dotGO.GetComponent<RectTransform>();
            dotRect.anchorMin = new Vector2(0.5f, 0.5f);
            dotRect.anchorMax = new Vector2(0.5f, 0.5f);
            dotRect.sizeDelta = new Vector2(9f, 9f);
            ModernUITheme.ApplyAppleCircle(dotGO, ModernUITheme.AppleGreen);
            nav.statusDotImage = dotGO.GetComponent<Image>();

            // Active Clip Name
            TextMeshProUGUI clipText = CreateText("Status_Clip_Text", "No Clip Loaded", statusPillGO.transform, 12.5f, ModernUITheme.AppleTextPrimary, FontStyles.Normal, TextAlignmentOptions.Left);
            clipText.overflowMode = TextOverflowModes.Ellipsis;
            clipText.enableWordWrapping = false;
            clipText.raycastTarget = true;
            clipText.rectTransform.sizeDelta = new Vector2(178f, 24f);
            var clipLE = clipText.gameObject.AddComponent<LayoutElement>();
            clipLE.minWidth = 40f;
            clipLE.preferredWidth = 178f;
            clipLE.flexibleWidth = 1f;
            clipLE.preferredHeight = 24f;
            TooltipTrigger.SetTooltip(clipText.gameObject, "No Clip Loaded");
            nav.statusClipText = clipText;

            // Role Badge Pill (COACH / TRAINEE)
            GameObject roleBadgeGO = new GameObject("Role_Badge_Pill", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(LayoutElement));
            roleBadgeGO.transform.SetParent(statusPillGO.transform, false);
            SetLayoutSize(roleBadgeGO, 72f, 24f);
            ModernUITheme.ApplyApplePill(roleBadgeGO, new Color(ModernUITheme.AppleAmber.r, ModernUITheme.AppleAmber.g, ModernUITheme.AppleAmber.b, 0.22f));
            nav.statusRoleBadgeBg = roleBadgeGO.GetComponent<Image>();

            TextMeshProUGUI roleBadgeTxt = CreateText("Role_Badge_Text", "COACH", roleBadgeGO.transform, 10.5f, ModernUITheme.AppleAmber, FontStyles.Bold, TextAlignmentOptions.Center);
            StretchFill(roleBadgeTxt.rectTransform);
            nav.statusRoleBadgeText = roleBadgeTxt;

            // --- CENTER: 4-Way iOS Segmented Mode Picker ---
            GameObject segTrackGO = new GameObject("Mode_Segmented_Control", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(HorizontalLayoutGroup));
            segTrackGO.transform.SetParent(topBarGO.transform, false);
            RectTransform segRect = segTrackGO.GetComponent<RectTransform>();
            segRect.anchorMin = new Vector2(0.5f, 0.5f);
            segRect.anchorMax = new Vector2(0.5f, 0.5f);
            segRect.pivot = new Vector2(0.5f, 0.5f);
            segRect.anchoredPosition = Vector2.zero;
            segRect.sizeDelta = new Vector2(416f, 38f);
            ModernUITheme.ApplyApplePill(segTrackGO, ModernUITheme.ApplePillTrack, ModernUITheme.AppleDivider);

            HorizontalLayoutGroup segHlg = segTrackGO.GetComponent<HorizontalLayoutGroup>();
            segHlg.padding = new RectOffset(4, 4, 4, 4);
            segHlg.spacing = 4f;
            segHlg.childControlWidth = true;
            segHlg.childControlHeight = true;
            segHlg.childForceExpandWidth = true;
            segHlg.childForceExpandHeight = true;

            nav.tabButtons = new Button[4];
            nav.tabBackgrounds = new Image[4];
            nav.tabLabels = new TextMeshProUGUI[4];

            for (int i = 0; i < 4; i++)
            {
                string tabName = TabDisplayNames[i];
                GameObject tabGO = new GameObject($"Tab_{tabName}", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
                tabGO.transform.SetParent(segTrackGO.transform, false);
                ModernUITheme.ApplyApplePill(tabGO, i == 0 ? ModernUITheme.AppleBlue : ModernUITheme.ApplePillInactive);

                TextMeshProUGUI tabLbl = CreateText("Label", tabName, tabGO.transform, 13f, i == 0 ? ModernUITheme.AppleTextPrimary : ModernUITheme.AppleTextSecondary, i == 0 ? FontStyles.Bold : FontStyles.Normal, TextAlignmentOptions.Center);
                StretchFill(tabLbl.rectTransform);

                nav.tabButtons[i] = tabGO.GetComponent<Button>();
                nav.tabBackgrounds[i] = tabGO.GetComponent<Image>();
                nav.tabLabels[i] = tabLbl;
            }

            // --- RIGHT: Quick Scene & View Actions ---
            GameObject actionsGO = new GameObject("Quick_Actions", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            actionsGO.transform.SetParent(topBarGO.transform, false);
            RectTransform actRect = actionsGO.GetComponent<RectTransform>();
            actRect.anchorMin = new Vector2(1f, 0.5f);
            actRect.anchorMax = new Vector2(1f, 0.5f);
            actRect.pivot = new Vector2(1f, 0.5f);
            actRect.anchoredPosition = new Vector2(-12f, 0f);
            actRect.sizeDelta = new Vector2(360f, 36f);

            HorizontalLayoutGroup actHlg = actionsGO.GetComponent<HorizontalLayoutGroup>();
            actHlg.spacing = 8f;
            actHlg.childAlignment = TextAnchor.MiddleRight;
            actHlg.childControlWidth = false;
            actHlg.childControlHeight = true;
            actHlg.childForceExpandWidth = false;
            actHlg.childForceExpandHeight = false;

            nav.splitViewButton = CreateApplePillButton(
                "Btn_SplitView",
                "Split View",
                actionsGO.transform,
                96f,
                34f,
                new Color(ModernUITheme.AppleAmber.r, ModernUITheme.AppleAmber.g, ModernUITheme.AppleAmber.b, 0.20f),
                ModernUITheme.AppleAmber,
                new Color(ModernUITheme.AppleAmber.r, ModernUITheme.AppleAmber.g, ModernUITheme.AppleAmber.b, 0.40f));

            nav.videoEditorButton = CreateApplePillButton(
                "Btn_VideoEditor",
                "Editor",
                actionsGO.transform,
                76f,
                34f,
                new Color(ModernUITheme.AppleIndigo.r, ModernUITheme.AppleIndigo.g, ModernUITheme.AppleIndigo.b, 0.24f),
                new Color(0.75f, 0.76f, 1f, 1f),
                new Color(ModernUITheme.AppleIndigo.r, ModernUITheme.AppleIndigo.g, ModernUITheme.AppleIndigo.b, 0.45f));

            nav.zenModeButton = CreateApplePillButton(
                "Btn_ZenMode",
                "Focus",
                actionsGO.transform,
                70f,
                34f,
                ModernUITheme.AppleControlBg,
                ModernUITheme.AppleTextPrimary,
                ModernUITheme.AppleGlassBorder);

            nav.guideButton = CreateAppleCircleButton(
                "Btn_Guide",
                "?",
                actionsGO.transform,
                34f,
                ModernUITheme.AppleControlBg,
                ModernUITheme.AppleTextPrimary,
                ModernUITheme.AppleGlassBorder);

            nav.quitButton = CreateAppleCircleButton(
                "Btn_Quit",
                "\u00D7",
                actionsGO.transform,
                34f,
                new Color(ModernUITheme.AppleRed.r, ModernUITheme.AppleRed.g, ModernUITheme.AppleRed.b, 0.18f),
                ModernUITheme.AppleRed,
                new Color(ModernUITheme.AppleRed.r, ModernUITheme.AppleRed.g, ModernUITheme.AppleRed.b, 0.40f));
        }

        // =====================================================================
        // 2. SINGLE CONTEXTUAL SIDE SHEET
        // =====================================================================
        private static void BuildSideSheet(
            Transform canvasTransform,
            StudioNavigationController nav,
            RecordingDashboardPanel recDash,
            AnalyticsDashboardPanel analyticsPanel,
            WorkspaceMenuController wsMenuCtrl)
        {
            GameObject sheetGO = new GameObject("Side_Sheet", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(CanvasGroup));
            sheetGO.transform.SetParent(canvasTransform, false);

            RectTransform sheetRect = sheetGO.GetComponent<RectTransform>();
            sheetRect.anchorMin = new Vector2(0f, 1f);
            sheetRect.anchorMax = new Vector2(0f, 1f);
            sheetRect.pivot = new Vector2(0f, 1f);
            // Top offset = -82 (below 68px top bar + 14px gap); height hugs active tab content
            sheetRect.sizeDelta = new Vector2(360f, 600f);
            sheetRect.anchoredPosition = new Vector2(20f, -82f);

            ModernUITheme.ApplyAppleGlassCard(sheetGO, ModernUITheme.AppleGlassBg, ModernUITheme.AppleGlassBorder, addShadow: true);
            nav.sideSheetRect = sheetRect;
            nav.sideSheetCanvasGroup = sheetGO.GetComponent<CanvasGroup>();
            nav.sheetOpenX = 20f;
            nav.sheetClosedX = -390f;

            // Floating expand arrow button shown when the side sheet is collapsed
            Button expandBtn = CreateAppleCircleButton("Btn_DrawerExpand", "\u203A", canvasTransform, 36f, ModernUITheme.AppleGlassBg, ModernUITheme.AppleTextPrimary, ModernUITheme.AppleGlassBorder);
            RectTransform expRect = expandBtn.GetComponent<RectTransform>();
            expRect.anchorMin = new Vector2(0f, 1f);
            expRect.anchorMax = new Vector2(0f, 1f);
            expRect.pivot = new Vector2(0f, 1f);
            expRect.anchoredPosition = new Vector2(20f, -90f);
            expandBtn.gameObject.SetActive(false);
            nav.drawerExpandButton = expandBtn;

            // --- Sheet Header (52px) ---
            GameObject headerGO = new GameObject("Sheet_Header", typeof(RectTransform));
            headerGO.transform.SetParent(sheetGO.transform, false);
            RectTransform headerRect = headerGO.GetComponent<RectTransform>();
            headerRect.anchorMin = new Vector2(0f, 1f);
            headerRect.anchorMax = new Vector2(1f, 1f);
            headerRect.pivot = new Vector2(0.5f, 1f);
            headerRect.anchoredPosition = Vector2.zero;
            headerRect.sizeDelta = new Vector2(0f, 52f);

            TextMeshProUGUI titleTMP = CreateText("Sheet_Title", "Capture & Clips", headerGO.transform, 16.5f, ModernUITheme.AppleTextPrimary, FontStyles.Bold, TextAlignmentOptions.Left);
            titleTMP.rectTransform.anchorMin = Vector2.zero;
            titleTMP.rectTransform.anchorMax = Vector2.one;
            titleTMP.rectTransform.offsetMin = new Vector2(18f, 0f);
            titleTMP.rectTransform.offsetMax = new Vector2(-56f, 0f);
            nav.sheetTitleText = titleTMP;

            Button collapseBtn = CreateAppleCircleButton("Btn_DrawerCollapse", "\u2039", headerGO.transform, 30f, ModernUITheme.AppleControlBg, ModernUITheme.AppleTextSecondary, ModernUITheme.AppleDivider);
            RectTransform colRect = collapseBtn.GetComponent<RectTransform>();
            colRect.anchorMin = new Vector2(1f, 0.5f);
            colRect.anchorMax = new Vector2(1f, 0.5f);
            colRect.pivot = new Vector2(1f, 0.5f);
            colRect.anchoredPosition = new Vector2(-14f, 0f);
            nav.drawerCollapseButton = collapseBtn;

            // Subtle header bottom hairline
            GameObject hairlineGO = new GameObject("Header_Divider", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            hairlineGO.transform.SetParent(headerGO.transform, false);
            RectTransform hlRect = hairlineGO.GetComponent<RectTransform>();
            hlRect.anchorMin = new Vector2(0f, 0f);
            hlRect.anchorMax = new Vector2(1f, 0f);
            hlRect.pivot = new Vector2(0.5f, 0f);
            hlRect.offsetMin = new Vector2(16f, 0f);
            hlRect.offsetMax = new Vector2(-16f, 1f);
            hairlineGO.GetComponent<Image>().color = ModernUITheme.AppleDivider;

            // --- Scrollable Sheet Body ---
            GameObject scrollGO = new GameObject("Sheet_Scroll", typeof(RectTransform), typeof(ScrollRect));
            scrollGO.transform.SetParent(sheetGO.transform, false);
            RectTransform scrollRect = scrollGO.GetComponent<RectTransform>();
            scrollRect.anchorMin = Vector2.zero;
            scrollRect.anchorMax = Vector2.one;
            scrollRect.offsetMin = new Vector2(0f, 8f);
            scrollRect.offsetMax = new Vector2(0f, -54f);

            GameObject viewportGO = new GameObject("Viewport", typeof(RectTransform), typeof(RectMask2D), typeof(Image));
            viewportGO.transform.SetParent(scrollGO.transform, false);
            StretchFill(viewportGO.GetComponent<RectTransform>());
            viewportGO.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0f);

            GameObject bodyContentGO = new GameObject("Body_Content", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
            bodyContentGO.transform.SetParent(viewportGO.transform, false);
            RectTransform bodyRect = bodyContentGO.GetComponent<RectTransform>();
            bodyRect.anchorMin = new Vector2(0f, 1f);
            bodyRect.anchorMax = new Vector2(1f, 1f);
            bodyRect.pivot = new Vector2(0.5f, 1f);
            bodyRect.anchoredPosition = Vector2.zero;
            bodyRect.sizeDelta = Vector2.zero;

            VerticalLayoutGroup bodyVlg = bodyContentGO.GetComponent<VerticalLayoutGroup>();
            bodyVlg.padding = new RectOffset(14, 14, 12, 16);
            bodyVlg.spacing = 12f;
            bodyVlg.childControlWidth = true;
            bodyVlg.childControlHeight = true;
            bodyVlg.childForceExpandWidth = true;
            bodyVlg.childForceExpandHeight = false;

            ContentSizeFitter bodyCsf = bodyContentGO.GetComponent<ContentSizeFitter>();
            bodyCsf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            ScrollRect sr = scrollGO.GetComponent<ScrollRect>();
            sr.viewport = viewportGO.GetComponent<RectTransform>();
            sr.content = bodyRect;
            sr.horizontal = false;
            sr.vertical = true;
            sr.movementType = ScrollRect.MovementType.Clamped;
            sr.scrollSensitivity = 28f;

            // Create the 4 Tab Content Roots
            nav.tabContainers = new GameObject[4];
            nav.tabContainers[0] = BuildCaptureTab(bodyContentGO.transform, recDash);
            nav.tabContainers[1] = BuildAnnotateTab(bodyContentGO.transform);
            nav.tabContainers[2] = BuildMetricsTab(bodyContentGO.transform, analyticsPanel);
            nav.tabContainers[3] = BuildMoreTab(bodyContentGO.transform, wsMenuCtrl);
        }

        // --- TAB 0: CAPTURE & CLIPS ---
        private static GameObject BuildCaptureTab(Transform parent, RecordingDashboardPanel dashboard)
        {
            GameObject tabGO = CreateTabContainer("Capture_Tab", parent);
            dashboard.dashboardPanelRoot = tabGO;

            // 1. Role Segmented Control (Trainee | Coach)
            GameObject segCard = new GameObject("Mode_Segmented_Track", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
            segCard.transform.SetParent(tabGO.transform, false);
            segCard.GetComponent<LayoutElement>().preferredHeight = 40f;
            segCard.GetComponent<LayoutElement>().minHeight = 40f;
            ModernUITheme.ApplyApplePill(segCard, ModernUITheme.ApplePillTrack, ModernUITheme.AppleDivider);

            HorizontalLayoutGroup segHlg = segCard.GetComponent<HorizontalLayoutGroup>();
            segHlg.padding = new RectOffset(4, 4, 4, 4);
            segHlg.spacing = 4f;
            segHlg.childControlWidth = true;
            segHlg.childControlHeight = true;
            segHlg.childForceExpandWidth = true;
            segHlg.childForceExpandHeight = true;

            Button traineeBtn = CreateFlexPillButton("Trainee_Mode_Button", "Trainee", segCard.transform, 32f, ModernUITheme.ApplePillInactive, ModernUITheme.AppleTextSecondary);
            Button coachBtn = CreateFlexPillButton("Coach_Mode_Button", "Coach", segCard.transform, 32f, ModernUITheme.AppleAmber, ModernUITheme.AppleTextPrimary);
            dashboard.traineeModeButton = traineeBtn;
            dashboard.coachModeButton = coachBtn;

            // 1.5 Recording Frame Rate Segmented Control (60 FPS | 120 FPS)
            GameObject fpsCard = new GameObject("FPS_Segmented_Track", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
            fpsCard.transform.SetParent(tabGO.transform, false);
            fpsCard.GetComponent<LayoutElement>().preferredHeight = 36f;
            fpsCard.GetComponent<LayoutElement>().minHeight = 36f;
            ModernUITheme.ApplyApplePill(fpsCard, ModernUITheme.ApplePillTrack, ModernUITheme.AppleDivider);

            HorizontalLayoutGroup fpsHlg = fpsCard.GetComponent<HorizontalLayoutGroup>();
            fpsHlg.padding = new RectOffset(4, 4, 4, 4);
            fpsHlg.spacing = 4f;
            fpsHlg.childControlWidth = true;
            fpsHlg.childControlHeight = true;
            fpsHlg.childForceExpandWidth = true;
            fpsHlg.childForceExpandHeight = true;

            Button fps60Btn = CreateFlexPillButton("FPS_60_Button", "60 FPS", fpsCard.transform, 28f, ModernUITheme.BtnTraineeActive, ModernUITheme.AppleTextPrimary, 12.5f);
            Button fps120Btn = CreateFlexPillButton("FPS_120_Button", "120 FPS", fpsCard.transform, 28f, ModernUITheme.ApplePillInactive, ModernUITheme.AppleTextSecondary, 12.5f);
            TooltipTrigger.SetTooltip(fps60Btn.gameObject, "<b>60 FPS Recording</b>\nStandard 60 frames per second capture session.");
            TooltipTrigger.SetTooltip(fps120Btn.gameObject, "<b>120 FPS Recording</b>\nHigh-speed 120 FPS capture for smoother JVC speed tuning and Motion Editor slow-motion playback.");
            dashboard.fps60Button = fps60Btn;
            dashboard.fps120Button = fps120Btn;

            // 2. Transport Hero Card (Full-capsule Apple pills: Record | Stop | Play)
            GameObject transportCard = CreateInnerCard("Transport_Card", tabGO.transform, 14, 10);
            CreateSectionCaption("Transport_Caption", "SESSION CONTROLS", transportCard.transform);

            GameObject recRow = CreateFlexRow("Record_Row", transportCard.transform, 44f, 8f);
            Button recordBtn = CreateFlexPillButton("Record_Button", "\u25CF  Record", recRow.transform, 44f, ModernUITheme.AppleRed, ModernUITheme.AppleTextPrimary, 13.5f);
            Button stopBtn = CreateFlexPillButton("Stop_Button", "\u25A0  Stop", recRow.transform, 44f, ModernUITheme.AppleControlBg, ModernUITheme.AppleTextPrimary, 13.5f);
            Button playBtn = CreateFlexPillButton("Play_Button", "\u25B6  Play", recRow.transform, 44f, ModernUITheme.AppleGreen, ModernUITheme.AppleTextPrimary, 13.5f);

            dashboard.recordButton = recordBtn;
            dashboard.stopButton = stopBtn;
            dashboard.playButton = playBtn;

            CreateHairlineDivider("Session_Divider", transportCard.transform);

            // 3. Plain-English Motion Actions Row (Full-capsule pill: New Session)
            GameObject actionRow = CreateFlexRow("Action_Row", transportCard.transform, 38f, 8f);
            Button resetBtn = CreateFlexPillButton("Reset_Button", "New Session", actionRow.transform, 38f, ModernUITheme.AppleRedTint, ModernUITheme.AppleRed, 12.5f);

            dashboard.polishButton = null;
            dashboard.compareButton = null;
            dashboard.resetButton = resetBtn;
            dashboard.alignButton = resetBtn;

            // 4. Clip Metadata & Library Card (Grouped Dark Box with hairline dividers)
            GameObject clipCard = CreateInnerCard("Clip_Library_Card", tabGO.transform, 14, 10);
            CreateSectionCaption("Clip_Caption", "CLIP DETAILS & FILES", clipCard.transform);

            TextMeshProUGUI loadedText = CreateText("CurrentlyLoaded_Text", "Currently Loaded: None", clipCard.transform, 12.5f, ModernUITheme.AppleGreen, FontStyles.Bold, TextAlignmentOptions.Left);
            loadedText.overflowMode = TextOverflowModes.Ellipsis;
            loadedText.enableWordWrapping = false;
            var loadedLE = loadedText.gameObject.AddComponent<LayoutElement>();
            loadedLE.minHeight = 20f;
            loadedLE.preferredHeight = 20f;
            dashboard.currentlyLoadedText = loadedText;

            TMP_InputField titleInput = CreateAppleInputField("Title_Input", "Clip title...", clipCard.transform, 40f);
            dashboard.titleInput = titleInput;

            TMP_InputField athleteInput = CreateAppleInputField("Athlete_Input", "Athlete name...", clipCard.transform, 40f);
            dashboard.athleteInput = athleteInput;

            GameObject saveLoadRow = CreateFlexRow("SaveLoad_Row", clipCard.transform, 40f, 8f);
            Button saveBtn = CreateFlexPillButton("Save_Button", "Save Clip", saveLoadRow.transform, 40f, ModernUITheme.AppleBlue, ModernUITheme.AppleTextPrimary, 13f);
            Button loadBtn = CreateFlexPillButton("Load_Button", "Open...", saveLoadRow.transform, 40f, ModernUITheme.AppleControlBg, ModernUITheme.AppleTextPrimary, 13f);
            Button folderBtn = CreateFlexPillButton("Folder_Button", "Folder", saveLoadRow.transform, 40f, ModernUITheme.AppleControlBg, ModernUITheme.AppleTextSecondary, 12.5f);
            folderBtn.GetComponent<LayoutElement>().flexibleWidth = 0.72f;

            dashboard.saveButton = saveBtn;
            dashboard.loadButton = loadBtn;
            dashboard.folderButton = folderBtn;
            dashboard.saveTraineeButton = saveBtn;
            dashboard.loadTraineeButton = loadBtn;

            Button exportPdfBtn = CreateFlexPillButton("Export_PDF_Button", "Export Coaching PDF", clipCard.transform, 38f, new Color(ModernUITheme.AppleCyan.r, ModernUITheme.AppleCyan.g, ModernUITheme.AppleCyan.b, 0.18f), ModernUITheme.AppleCyan, 12.5f);
            dashboard.exportPdfButton = exportPdfBtn;

            CreateHairlineDivider("Library_Divider", clipCard.transform);

            CreateSectionCaption("Recent_Caption", "SAVED CLIPS", clipCard.transform);
            Dropdown loadDropdown = CreateAppleDropdown("Load_Dropdown", clipCard.transform, 40f);
            dashboard.loadDropdown = loadDropdown;

            // 5. Status Banner
            GameObject statusCard = CreateInnerCard("Status_Card", tabGO.transform, 10, 4);
            TextMeshProUGUI statusText = CreateText("Status_Text", "Ready — press Record or open a saved .lsc clip.", statusCard.transform, 12f, ModernUITheme.AppleTextSecondary, FontStyles.Normal, TextAlignmentOptions.Center);
            statusText.enableWordWrapping = true;
            var statusLE = statusText.gameObject.AddComponent<LayoutElement>();
            statusLE.minHeight = 28f;
            dashboard.statusText = statusText;

            return tabGO;
        }

        // --- TAB 1: 3D ANNOTATIONS ---
        private static GameObject BuildAnnotateTab(Transform parent)
        {
            GameObject tabGO = CreateTabContainer("Annotate_Tab", parent);
            AnnotationToolboxPanel panel = tabGO.AddComponent<AnnotationToolboxPanel>();
            AnnotationManager annoMgr = Object.FindFirstObjectByType<AnnotationManager>() ?? tabGO.AddComponent<AnnotationManager>();
            annoMgr.toolboxPanel = panel;

            // Step 1: Capture Pin Card
            GameObject captureCard = CreateInnerCard("Capture_Pin_Card", tabGO.transform, 14, 10);
            CreateSectionCaption("Step1_Caption", "STEP 1 · FREEZE & PIN", captureCard.transform);

            GameObject actionRow = CreateFlexRow("Action_Row", captureCard.transform, 42f, 8f);
            Button snapshotBtn = CreateFlexPillButton("Snapshot_Btn", "Capture 3D Pin  (O)", actionRow.transform, 42f, ModernUITheme.AppleIndigo, ModernUITheme.AppleTextPrimary, 13.5f);
            panel.snapshotButton = snapshotBtn;

            TextMeshProUGUI hintText = CreateText("Pin_Hint", "Freezes the current frame so you can click directly on any body part to pin a coaching note.", captureCard.transform, 12f, ModernUITheme.AppleTextSecondary, FontStyles.Normal, TextAlignmentOptions.Left);
            hintText.enableWordWrapping = true;
            hintText.gameObject.AddComponent<LayoutElement>().minHeight = 32f;

            // Step 2: Note Details Card
            GameObject infoCard = CreateInnerCard("Info_Section", tabGO.transform, 14, 10);
            TextMeshProUGUI infoHeader = CreateSectionCaption("Label", "Note Details", infoCard.transform);
            panel.sectionHeaderLabel = infoHeader;

            GameObject titleRow = CreateFlexRow("Title_Row", infoCard.transform, 38f, 8f);
            TextMeshProUGUI prefixTMP = CreateText("Prefix_Text", "Title", titleRow.transform, 12.5f, ModernUITheme.AppleTextSecondary, FontStyles.Normal, TextAlignmentOptions.Left);
            var prefixLE = prefixTMP.gameObject.AddComponent<LayoutElement>();
            prefixLE.preferredWidth = 45f;
            prefixLE.minWidth = 45f;
            prefixLE.flexibleWidth = 0f;
            panel.prefixText = prefixTMP;

            TMP_InputField titleInput = CreateAppleInputField("Title_Input", "e.g. Knee drive at impact...", titleRow.transform, 38f);
            titleInput.GetComponent<LayoutElement>().flexibleWidth = 1f;
            panel.titleInput = titleInput;

            TMP_InputField commentInput = CreateAppleInputField("Comment_Input", "Write coaching feedback or technique cues...", infoCard.transform, 110f, multiline: true);
            panel.commentInput = commentInput;

            // Step 3: Commit / Save Row
            GameObject saveRow = CreateFlexRow("Save_Row", tabGO.transform, 44f, 8f);
            Button saveBtn = CreateFlexPillButton("Save_Btn", "Save Note  (V)", saveRow.transform, 44f, ModernUITheme.AppleGreen, ModernUITheme.AppleTextPrimary, 13.5f);
            panel.saveButton = saveBtn;

            panel.EnsureEditControlsBuilt();
            panel.ApplyModernToolboxStyling();

            return tabGO;
        }

        // --- TAB 2: MOTION METRICS ---
        private static GameObject BuildMetricsTab(Transform parent, AnalyticsDashboardPanel panel)
        {
            GameObject tabGO = CreateTabContainer("Metrics_Tab", parent);

            // 1. Shoulder Angle Card
            BuildMetricCard(
                "Shoulder_Card",
                "SHOULDER ANGLE",
                tabGO.transform,
                out panel.coachShoulderText,
                out panel.traineeShoulderText,
                out panel.coachShoulderBarFill,
                out panel.traineeShoulderBarFill,
                out panel.shoulderDeltaText);

            // 2. Arm Elevation Card
            BuildMetricCard(
                "Arm_Card",
                "ARM ELEVATION",
                tabGO.transform,
                out panel.coachArmText,
                out panel.traineeArmText,
                out panel.coachArmBarFill,
                out panel.traineeArmBarFill,
                out panel.armDeltaText);

            // 3. Coaching Feedback Card
            GameObject fbCard = CreateInnerCard("Feedback_Card", tabGO.transform, 14, 8);
            CreateSectionCaption("Feedback_Caption", "POSTURE FEEDBACK", fbCard.transform);

            TextMeshProUGUI fbText = CreateText("FeedbackText", "Posture aligns cleanly with the coach benchmark.", fbCard.transform, 13f, ModernUITheme.AppleGreen, FontStyles.Normal, TextAlignmentOptions.Left);
            fbText.enableWordWrapping = true;
            var fbLE = fbText.gameObject.AddComponent<LayoutElement>();
            fbLE.minHeight = 56f;
            panel.feedbackText = fbText;

            // 4. Coaching PDF Report Card
            GameObject pdfCard = CreateInnerCard("Coaching_Report_Card", tabGO.transform, 14, 10);
            CreateSectionCaption("Report_Caption", "COACHING REPORT", pdfCard.transform);

            Button metricsPdfBtn = CreateFlexPillButton("Export_PDF_Button", "Export Coaching PDF", pdfCard.transform, 40f, ModernUITheme.AppleBlue, ModernUITheme.AppleTextPrimary, 13f);
            panel.exportPdfButton = metricsPdfBtn;

            TextMeshProUGUI pdfStatus = CreateText("PDF_Status_Text", "Generate a PDF summary of areas for improvement.", pdfCard.transform, 11.5f, ModernUITheme.AppleTextSecondary, FontStyles.Normal, TextAlignmentOptions.Left);
            pdfStatus.enableWordWrapping = true;
            var pdfStatusLE = pdfStatus.gameObject.AddComponent<LayoutElement>();
            pdfStatusLE.minHeight = 24f;
            panel.pdfStatusText = pdfStatus;

            panel.coachShoulderSlider = null;
            panel.traineeShoulderSlider = null;
            panel.coachArmSlider = null;
            panel.traineeArmSlider = null;

            return tabGO;
        }

        private static void BuildMetricCard(
            string cardName,
            string caption,
            Transform parent,
            out TextMeshProUGUI coachValueTxt,
            out TextMeshProUGUI traineeValueTxt,
            out Image coachBarFill,
            out Image traineeBarFill,
            out TextMeshProUGUI deltaTxt)
        {
            GameObject card = CreateInnerCard(cardName, parent, 14, 10);

            // Header row: Caption + Delta Badge
            GameObject headRow = CreateFlexRow("Header_Row", card.transform, 22f, 6f);
            TextMeshProUGUI capTxt = CreateText("Caption", caption, headRow.transform, 11f, ModernUITheme.AppleTextSecondary, FontStyles.Bold, TextAlignmentOptions.Left);
            capTxt.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;

            deltaTxt = CreateText("Delta_Text", "\u0394 +0.0\u00B0", headRow.transform, 12f, ModernUITheme.AppleGreen, FontStyles.Bold, TextAlignmentOptions.Right);
            var deltaLE = deltaTxt.gameObject.AddComponent<LayoutElement>();
            deltaLE.preferredWidth = 76f;
            deltaLE.flexibleWidth = 0f;

            // Coach Metric Row
            BuildMetricBarRow("Coach_Row", "Coach", ModernUITheme.AppleAmber, card.transform, out coachValueTxt, out coachBarFill);

            // Trainee Metric Row
            BuildMetricBarRow("Trainee_Row", "Trainee", ModernUITheme.AppleCyan, card.transform, out traineeValueTxt, out traineeBarFill);
        }

        private static void BuildMetricBarRow(
            string rowName,
            string label,
            Color accentColor,
            Transform parent,
            out TextMeshProUGUI valueText,
            out Image fillImage)
        {
            GameObject wrap = new GameObject(rowName, typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(LayoutElement));
            wrap.transform.SetParent(parent, false);
            VerticalLayoutGroup vlg = wrap.GetComponent<VerticalLayoutGroup>();
            vlg.spacing = 4f;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            GameObject topRow = CreateFlexRow("Top_Row", wrap.transform, 22f, 6f);
            TextMeshProUGUI lblTxt = CreateText("Label", label, topRow.transform, 12.5f, accentColor, FontStyles.Bold, TextAlignmentOptions.Left);
            lblTxt.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;

            valueText = CreateText("Value", "0.0\u00B0", topRow.transform, 16f, ModernUITheme.AppleTextPrimary, FontStyles.Bold, TextAlignmentOptions.Right);
            var valLE = valueText.gameObject.AddComponent<LayoutElement>();
            valLE.preferredWidth = 76f;
            valLE.flexibleWidth = 0f;

            // Sleek 6px pill progress bar
            GameObject trackGO = new GameObject("Bar_Track", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(LayoutElement));
            trackGO.transform.SetParent(wrap.transform, false);
            var trackLE = trackGO.GetComponent<LayoutElement>();
            trackLE.minHeight = 7f;
            trackLE.preferredHeight = 7f;
            ModernUITheme.ApplyApplePill(trackGO, new Color(1f, 1f, 1f, 0.10f));

            GameObject fillGO = new GameObject("Bar_Fill", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            fillGO.transform.SetParent(trackGO.transform, false);
            RectTransform fillRect = fillGO.GetComponent<RectTransform>();
            fillRect.anchorMin = Vector2.zero;
            fillRect.anchorMax = new Vector2(0.05f, 1f);
            fillRect.offsetMin = Vector2.zero;
            fillRect.offsetMax = Vector2.zero;
            ModernUITheme.ApplyApplePill(fillGO, accentColor);
            fillImage = fillGO.GetComponent<Image>();
        }

        // --- TAB 3: WORKSPACE & SETTINGS (MORE) ---
        private static GameObject BuildMoreTab(Transform parent, WorkspaceMenuController controller)
        {
            GameObject tabGO = CreateTabContainer("More_Tab", parent);

            // 1. Telemetry & View Card
            GameObject sensorCard = CreateInnerCard("Sensor_View_Card", tabGO.transform, 14, 10);
            CreateSectionCaption("Sensor_Caption", "TELEMETRY & VIEW", sensorCard.transform);

            GameObject rawStreamRow = CreateFlexRow("RawIMU_Stream_Row", sensorCard.transform, 32f, 8f, forceExpandWidth: false);
            TextMeshProUGUI rawStreamLabel = CreateText("RawIMU_Stream_Label", "RAW IMU Sensor Stream", rawStreamRow.transform, 12.5f, ModernUITheme.AppleTextPrimary, FontStyles.Normal, TextAlignmentOptions.Left);
            var rawStreamLE = rawStreamLabel.gameObject.AddComponent<LayoutElement>();
            rawStreamLE.flexibleWidth = 1f;
            rawStreamLE.preferredHeight = 28f;
            controller.rawImuToggle = CreateAppleSwitch("More_RawData_Toggle", rawStreamRow.transform, initialOn: false);

            GameObject viewRow = CreateFlexRow("View_Row", sensorCard.transform, 38f, 8f);
            controller.foldAllBtn = CreateFlexPillButton("FoldAll_Btn", "Hide Sheet", viewRow.transform, 38f, ModernUITheme.AppleControlBg, ModernUITheme.AppleTextPrimary, 12.5f);
            controller.unfoldAllBtn = CreateFlexPillButton("UnfoldAll_Btn", "Show Sheet", viewRow.transform, 38f, ModernUITheme.AppleControlBg, ModernUITheme.AppleTextPrimary, 12.5f);

            controller.zenModeBtn = CreateFlexPillButton("HideAll_Btn", "Focus Mode  (Hide All UI)", sensorCard.transform, 40f, ModernUITheme.AppleControlBg, ModernUITheme.AppleTextPrimary, 13f);
            controller.tutorialBtn = CreateFlexPillButton("Tutorial_Btn", "Replay Walkthrough Tour  (F1)", sensorCard.transform, 40f, ModernUITheme.AppleBlue, ModernUITheme.AppleTextPrimary, 13f);

            // 2. Workspaces & Scene Shortcuts Card
            GameObject scenesCard = CreateInnerCard("Scenes_Card", tabGO.transform, 14, 10);
            CreateSectionCaption("Scenes_Caption", "STUDIO MODES", scenesCard.transform);

            controller.splitScreenBtn = CreateFlexPillButton("SplitScreen_Btn", "Coach & Trainee Split View", scenesCard.transform, 38f, new Color(ModernUITheme.AppleAmber.r, ModernUITheme.AppleAmber.g, ModernUITheme.AppleAmber.b, 0.22f), ModernUITheme.AppleAmber, 13f, new Color(ModernUITheme.AppleAmber.r, ModernUITheme.AppleAmber.g, ModernUITheme.AppleAmber.b, 0.45f));
            controller.videoEditorBtn = CreateFlexPillButton("VideoEditor_Btn", "Open Motion Editor", scenesCard.transform, 38f, new Color(ModernUITheme.AppleIndigo.r, ModernUITheme.AppleIndigo.g, ModernUITheme.AppleIndigo.b, 0.26f), new Color(0.76f, 0.77f, 1f, 1f), 13f, new Color(ModernUITheme.AppleIndigo.r, ModernUITheme.AppleIndigo.g, ModernUITheme.AppleIndigo.b, 0.45f));

            // 3. Layout Presets Card (Progressive Disclosure)
            GameObject presetsCard = CreateInnerCard("Presets_Card", tabGO.transform, 14, 10);
            CreateSectionCaption("Presets_Caption", "SAVED PRESETS", presetsCard.transform);

            controller.presetDropdown = CreateAppleDropdown("Preset_Dropdown", presetsCard.transform, 36f);
            controller.newPresetInput = CreateAppleInputField("Preset_Name_Input", "New preset name...", presetsCard.transform, 36f);

            GameObject presetBtnRow = CreateFlexRow("Preset_Btn_Row", presetsCard.transform, 34f, 6f);
            controller.loadBtn = CreateFlexPillButton("LoadPreset_Btn", "Load", presetBtnRow.transform, 34f, ModernUITheme.AppleControlBg, ModernUITheme.AppleTextPrimary, 12.5f, ModernUITheme.AppleDivider);
            controller.saveBtn = CreateFlexPillButton("SavePreset_Btn", "Save", presetBtnRow.transform, 34f, ModernUITheme.AppleBlue, ModernUITheme.AppleTextPrimary, 12.5f);
            controller.deleteBtn = CreateFlexPillButton("DeletePreset_Btn", "Delete", presetBtnRow.transform, 34f, new Color(ModernUITheme.AppleRed.r, ModernUITheme.AppleRed.g, ModernUITheme.AppleRed.b, 0.20f), ModernUITheme.AppleRed, 12.5f, new Color(ModernUITheme.AppleRed.r, ModernUITheme.AppleRed.g, ModernUITheme.AppleRed.b, 0.40f));

            // 4. Quit Button
            controller.quitAppBtn = CreateFlexPillButton("QuitApp_Btn", "Quit LeSoCo", tabGO.transform, 40f, new Color(ModernUITheme.AppleRed.r, ModernUITheme.AppleRed.g, ModernUITheme.AppleRed.b, 0.16f), ModernUITheme.AppleRed, 13f, new Color(ModernUITheme.AppleRed.r, ModernUITheme.AppleRed.g, ModernUITheme.AppleRed.b, 0.35f));

            return tabGO;
        }

        // =====================================================================
        // 3. UNIFIED BOTTOM PLAYBACK DOCK
        // =====================================================================
        private static ReplayControllerPanel BuildBottomPlaybackDock(Transform canvasTransform, StudioNavigationController nav)
        {
            GameObject dockGO = new GameObject("Bottom_Playback_Dock", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(ReplayControllerPanel));
            dockGO.transform.SetParent(canvasTransform, false);

            RectTransform dockRect = dockGO.GetComponent<RectTransform>();
            dockRect.anchorMin = new Vector2(0.5f, 0f);
            dockRect.anchorMax = new Vector2(0.5f, 0f);
            dockRect.pivot = new Vector2(0.5f, 0f);
            dockRect.anchoredPosition = new Vector2(0f, 18f);
            dockRect.sizeDelta = new Vector2(940f, 96f);

            ModernUITheme.ApplyAppleGlassCard(dockGO, ModernUITheme.AppleGlassBg, ModernUITheme.AppleGlassBorder, addShadow: true);
            nav.bottomDockRect = dockRect;

            ReplayControllerPanel controller = dockGO.GetComponent<ReplayControllerPanel>();
            controller.replayManager = Object.FindFirstObjectByType<ReplayManager>();
            controller.timelinePanel = dockRect;

            // Inner vertical layout
            GameObject innerGO = new GameObject("Content_Container", typeof(RectTransform), typeof(VerticalLayoutGroup));
            innerGO.transform.SetParent(dockGO.transform, false);
            StretchFill(innerGO.GetComponent<RectTransform>());

            VerticalLayoutGroup vlg = innerGO.GetComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(18, 18, 10, 10);
            vlg.spacing = 8f;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            // --- ROW 1: Scrubber Track Row ---
            GameObject scrubRow = CreateFlexRow("Scrubber_Row", innerGO.transform, 32f, 12f, forceExpandWidth: false);

            TextMeshProUGUI frameTxt = CreateText("Frame_Text", "Frame: 0", scrubRow.transform, 12.5f, ModernUITheme.AppleCyan, FontStyles.Bold, TextAlignmentOptions.Left);
            var frameLE = frameTxt.gameObject.AddComponent<LayoutElement>();
            frameLE.minWidth = 132f;
            frameLE.preferredWidth = 132f;
            frameLE.flexibleWidth = 0f;
            controller.frameText = frameTxt;

            // Apple Control Center thick knobless capsule slider (Image 3 style)
            GameObject sliderGO = DefaultControls.CreateSlider(new DefaultControls.Resources());
            sliderGO.name = "Timeline_Slider";
            sliderGO.transform.SetParent(scrubRow.transform, false);
            var sliderLE = sliderGO.AddComponent<LayoutElement>();
            sliderLE.flexibleWidth = 1f;
            sliderLE.minHeight = 24f;
            sliderLE.preferredHeight = 24f;

            Slider slider = sliderGO.GetComponent<Slider>();
            slider.wholeNumbers = true;
            controller.timelineSlider = slider;

            // Thick 18px translucent glass capsule track with crisp specular rim
            Transform bgT = sliderGO.transform.Find("Background");
            if (bgT != null)
            {
                RectTransform bgR = bgT.GetComponent<RectTransform>();
                bgR.anchorMin = new Vector2(0f, 0.125f);
                bgR.anchorMax = new Vector2(1f, 0.875f);
                bgR.offsetMin = Vector2.zero;
                bgR.offsetMax = Vector2.zero;
                ModernUITheme.ApplyApplePill(bgT.gameObject, ModernUITheme.TimelineTrackBg, new Color(1f, 1f, 1f, 0.22f));
            }
            Transform fillAreaT = sliderGO.transform.Find("Fill Area");
            if (fillAreaT != null)
            {
                RectTransform faR = fillAreaT.GetComponent<RectTransform>();
                faR.anchorMin = new Vector2(0f, 0.125f);
                faR.anchorMax = new Vector2(1f, 0.875f);
                faR.offsetMin = new Vector2(1f, 1f);
                faR.offsetMax = new Vector2(-1f, -1f);
            }
            Transform fillT = sliderGO.transform.Find("Fill Area/Fill");
            if (fillT != null)
            {
                RectTransform fR = fillT.GetComponent<RectTransform>();
                fR.offsetMin = Vector2.zero;
                fR.offsetMax = Vector2.zero;
                ModernUITheme.ApplyApplePill(fillT.gameObject, ModernUITheme.TimelineFill);
            }
            Transform handleAreaT = sliderGO.transform.Find("Handle Slide Area");
            if (handleAreaT != null)
            {
                RectTransform haR = handleAreaT.GetComponent<RectTransform>();
                haR.offsetMin = Vector2.zero;
                haR.offsetMax = Vector2.zero;
            }
            Transform handleT = sliderGO.transform.Find("Handle Slide Area/Handle");
            if (handleT != null)
            {
                RectTransform hR = handleT.GetComponent<RectTransform>();
                hR.sizeDelta = new Vector2(28f, 28f);
                var hImg = handleT.GetComponent<Image>();
                if (hImg != null) hImg.color = new Color(1f, 1f, 1f, 0f); // Knobless: fill capsule is the visual thumb
            }

            Button tagPoseBtn = CreateApplePillButton(
                "Tag_Pose_Btn",
                "+ Key Pose",
                scrubRow.transform,
                104f,
                28f,
                new Color(ModernUITheme.AppleAmber.r, ModernUITheme.AppleAmber.g, ModernUITheme.AppleAmber.b, 0.22f),
                ModernUITheme.AppleAmber,
                new Color(ModernUITheme.AppleAmber.r, ModernUITheme.AppleAmber.g, ModernUITheme.AppleAmber.b, 0.45f),
                12f);
            tagPoseBtn.onClick.AddListener(controller.TagCurrentPose);
            controller.tagPoseBtn = tagPoseBtn;

            // --- ROW 2: Transport & Milestone Navigation Row ---
            GameObject transportRow = CreateFlexRow("Transport_Row", innerGO.transform, 36f, 10f, forceExpandWidth: false);

            // Play / Pause + Single Frame Steppers
            Button playPauseBtn = CreateApplePillButton("PlayPause_Btn", "\u25B6  Play", transportRow.transform, 96f, 34f, ModernUITheme.AppleGreen, ModernUITheme.AppleTextPrimary, null, 12.5f);
            playPauseBtn.onClick.AddListener(controller.TogglePlayPause);
            controller.playPauseButton = playPauseBtn;
            controller.playPauseText = playPauseBtn.GetComponentInChildren<TextMeshProUGUI>();

            Button stepBackBtn = CreateApplePillButton("StepBack_Btn", "< 1f", transportRow.transform, 48f, 34f, ModernUITheme.AppleControlBg, ModernUITheme.AppleTextPrimary, ModernUITheme.AppleDivider, 12f);
            Button stepFwdBtn = CreateApplePillButton("StepFwd_Btn", "1f >", transportRow.transform, 48f, 34f, ModernUITheme.AppleControlBg, ModernUITheme.AppleTextPrimary, ModernUITheme.AppleDivider, 12f);
            controller.stepBackButton = stepBackBtn;
            controller.stepForwardButton = stepFwdBtn;

            // Spacer left
            CreateFlexibleSpacer(transportRow.transform);

            // Annotation Milestone Pill
            GameObject navBarGO = new GameObject("AnnotationNav_Bar", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
            navBarGO.transform.SetParent(transportRow.transform, false);
            SetLayoutSize(navBarGO, 290f, 34f);
            ModernUITheme.ApplyApplePill(navBarGO, ModernUITheme.ApplePillTrack, ModernUITheme.AppleDivider);

            HorizontalLayoutGroup navHlg = navBarGO.GetComponent<HorizontalLayoutGroup>();
            navHlg.padding = new RectOffset(3, 3, 3, 3);
            navHlg.spacing = 6f;
            navHlg.childAlignment = TextAnchor.MiddleCenter;
            navHlg.childControlWidth = true;
            navHlg.childControlHeight = true;
            navHlg.childForceExpandWidth = false;
            navHlg.childForceExpandHeight = false;

            Button prevBtn = CreateAppleCircleButton("Prev_Btn", "\u2039", navBarGO.transform, 28f, ModernUITheme.AppleControlBg, ModernUITheme.AppleTextPrimary, null);
            controller.prevAnnotationBtn = prevBtn;

            TextMeshProUGUI annoTitle = CreateText("Annotation_Title", "No Annotations", navBarGO.transform, 12.5f, ModernUITheme.AppleTextPrimary, FontStyles.Normal, TextAlignmentOptions.Center);
            annoTitle.overflowMode = TextOverflowModes.Ellipsis;
            annoTitle.enableWordWrapping = false;
            var atLE = annoTitle.gameObject.AddComponent<LayoutElement>();
            atLE.minWidth = 0f;
            atLE.preferredWidth = 0f;
            atLE.flexibleWidth = 1f;
            atLE.preferredHeight = 28f;
            controller.annotationTitleText = annoTitle;

            Button nextBtn = CreateAppleCircleButton("Next_Btn", "\u203A", navBarGO.transform, 28f, ModernUITheme.AppleControlBg, ModernUITheme.AppleTextPrimary, null);
            controller.nextAnnotationBtn = nextBtn;

            // Contextual Focus/Edit Camera View pill (auto-shown when annotations exist)
            Button editViewBtn = CreateApplePillButton("EditCameraView_Btn", "EDIT VIEW", transportRow.transform, 88f, 34f, ModernUITheme.AppleIndigo, ModernUITheme.AppleTextPrimary, null, 11.5f);
            editViewBtn.gameObject.SetActive(false);
            controller.editCameraViewBtn = editViewBtn;

            // RAW IMU Label + Apple Switch directly beside the Annotation Bar
            GameObject rawImuGroup = new GameObject("RawIMU_Group", typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
            rawImuGroup.transform.SetParent(transportRow.transform, false);
            SetLayoutSize(rawImuGroup, 126f, 34f);

            HorizontalLayoutGroup rawHlg = rawImuGroup.GetComponent<HorizontalLayoutGroup>();
            rawHlg.spacing = 6f;
            rawHlg.childAlignment = TextAnchor.MiddleCenter;
            rawHlg.childControlWidth = false;
            rawHlg.childControlHeight = false;
            rawHlg.childForceExpandWidth = false;
            rawHlg.childForceExpandHeight = false;

            TextMeshProUGUI rawLabel = CreateText("RawIMU_Label", "RAW IMU", rawImuGroup.transform, 11.5f, ModernUITheme.AppleTextSecondary, FontStyles.Bold, TextAlignmentOptions.Right);
            SetLayoutSize(rawLabel.gameObject, 64f, 26f);

            controller.rawDataToggle = CreateAppleSwitch("RawData_Toggle", rawImuGroup.transform, initialOn: false);

            // Spacer right
            CreateFlexibleSpacer(transportRow.transform);

            // Playback Speed (JVC) Dropdown Toggle Button
            Button dialToggleBtn = CreateApplePillButton("Dial_Toggle_Btn", "Speed", transportRow.transform, 96f, 34f, ModernUITheme.AppleControlBg, ModernUITheme.AppleTextPrimary, ModernUITheme.AppleGlassBorder, 12.5f);
            nav.jogPopoverToggleButton = dialToggleBtn;
            nav.jogPopoverToggleBg = dialToggleBtn.GetComponent<Image>();
            nav.jogPopoverToggleText = dialToggleBtn.GetComponentInChildren<TextMeshProUGUI>();
            if (nav.jogPopoverToggleText != null)
            {
                nav.jogPopoverToggleText.alignment = TextAlignmentOptions.Left;
                nav.jogPopoverToggleText.rectTransform.offsetMin = new Vector2(14f, 0f);
                nav.jogPopoverToggleText.rectTransform.offsetMax = new Vector2(-34f, 0f);
            }

            GameObject speedBadgeGO = new GameObject("Chevron_Badge", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            speedBadgeGO.transform.SetParent(dialToggleBtn.transform, false);
            RectTransform speedBadgeRect = speedBadgeGO.GetComponent<RectTransform>();
            speedBadgeRect.anchorMin = new Vector2(1f, 0.5f);
            speedBadgeRect.anchorMax = new Vector2(1f, 0.5f);
            speedBadgeRect.pivot = new Vector2(1f, 0.5f);
            speedBadgeRect.anchoredPosition = new Vector2(-7f, 0f);
            speedBadgeRect.sizeDelta = new Vector2(22f, 22f);
            ModernUITheme.ApplyAppleInnerCard(speedBadgeGO, new Color(1f, 1f, 1f, 0.14f));
            speedBadgeGO.GetComponent<Image>().raycastTarget = false;

            GameObject speedIconGO = new GameObject("Chevron_Icon", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            speedIconGO.transform.SetParent(speedBadgeGO.transform, false);
            RectTransform speedIconRect = speedIconGO.GetComponent<RectTransform>();
            speedIconRect.anchorMin = new Vector2(0.5f, 0.5f);
            speedIconRect.anchorMax = new Vector2(0.5f, 0.5f);
            speedIconRect.pivot = new Vector2(0.5f, 0.5f);
            speedIconRect.sizeDelta = new Vector2(13f, 13f);
            Image speedIconImg = speedIconGO.GetComponent<Image>();
            speedIconImg.sprite = ModernUITheme.GetVectorDropdownArrowSprite();
            speedIconImg.color = ModernUITheme.AppleTextPrimary;
            speedIconImg.preserveAspect = true;
            speedIconImg.raycastTarget = false;
            nav.jogPopoverChevronRect = speedIconRect;

            controller.SetupAnnotationNavigation();
            return controller;
        }

        // =====================================================================
        // 4. ON-DEMAND JVC PLAYBACK SPEED DROPDOWN DIALOG
        // =====================================================================
        private static void BuildJogPopover(Transform canvasTransform, StudioNavigationController nav, ReplayControllerPanel controller)
        {
            GameObject popoverGO = new GameObject("Jog_Popover", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(CanvasGroup), typeof(JvcSpeedDropdownController));
            popoverGO.transform.SetParent(canvasTransform, false);

            RectTransform popRect = popoverGO.GetComponent<RectTransform>();
            popRect.anchorMin = new Vector2(0.5f, 0f);
            popRect.anchorMax = new Vector2(0.5f, 0f);
            popRect.pivot = new Vector2(1f, 0f);
            popRect.anchoredPosition = new Vector2(470f, 126f);
            popRect.sizeDelta = new Vector2(236f, 434f);

            ModernUITheme.ApplyAppleGlassCard(popoverGO, ModernUITheme.AppleGlassElevated, ModernUITheme.AppleGlassBorder, addShadow: true);
            nav.jogPopoverRoot = popoverGO;

            JvcSpeedDropdownController speedCtrl = popoverGO.GetComponent<JvcSpeedDropdownController>();
            speedCtrl.replayManager = controller != null ? controller.replayManager : Object.FindFirstObjectByType<ReplayManager>();

            GameObject listGO = new GameObject("Speed_Options_List", typeof(RectTransform), typeof(VerticalLayoutGroup));
            listGO.transform.SetParent(popoverGO.transform, false);
            StretchFill(listGO.GetComponent<RectTransform>());

            VerticalLayoutGroup vlg = listGO.GetComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(8, 8, 8, 8);
            vlg.spacing = 2f;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            var entries = JvcSpeedDropdownController.DefaultEntries;
            for (int i = 0; i < entries.Length; i++)
            {
                var entry = entries[i];
                GameObject rowGO = new GameObject($"Speed_Option_{i}", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
                rowGO.transform.SetParent(listGO.transform, false);

                var rowLE = rowGO.GetComponent<LayoutElement>();
                rowLE.minHeight = 30f;
                rowLE.preferredHeight = 30f;

                ModernUITheme.ApplyApplePill(rowGO, new Color(1f, 1f, 1f, 0.03f));
                Image rowImg = rowGO.GetComponent<Image>();
                Button rowBtn = rowGO.GetComponent<Button>();

                HorizontalLayoutGroup rowHlg = rowGO.GetComponent<HorizontalLayoutGroup>();
                rowHlg.padding = new RectOffset(12, 10, 0, 0);
                rowHlg.spacing = 6f;
                rowHlg.childAlignment = TextAnchor.MiddleLeft;
                rowHlg.childControlWidth = true;
                rowHlg.childControlHeight = true;
                rowHlg.childForceExpandWidth = false;
                rowHlg.childForceExpandHeight = true;

                TextMeshProUGUI lbl = CreateText("Label", entry.label, rowGO.transform, 13f, ModernUITheme.AppleTextSecondary, FontStyles.Normal, TextAlignmentOptions.Left);
                lbl.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;
                lbl.raycastTarget = false;

                TextMeshProUGUI check = CreateText("Check", "", rowGO.transform, 13f, ModernUITheme.AppleBlue, FontStyles.Bold, TextAlignmentOptions.Right);
                var chkLE = check.gameObject.AddComponent<LayoutElement>();
                chkLE.minWidth = 18f;
                chkLE.preferredWidth = 18f;
                check.raycastTarget = false;

                speedCtrl.optionButtons.Add(rowBtn);
                speedCtrl.optionBackgrounds.Add(rowImg);
                speedCtrl.optionLabels.Add(lbl);
                speedCtrl.optionCheckmarks.Add(check);
                speedCtrl.optionSpeeds.Add(entry.speedMultiplier);
            }

            speedCtrl.WireOptions();
            speedCtrl.RefreshSelectionVisuals();
            popoverGO.SetActive(false);
        }

        // =====================================================================
        // SHARED APPLE UI PRIMITIVE HELPERS
        // =====================================================================
        private static GameObject CreateTabContainer(string name, Transform parent)
        {
            GameObject tabGO = new GameObject(name, typeof(RectTransform), typeof(VerticalLayoutGroup));
            tabGO.transform.SetParent(parent, false);
            VerticalLayoutGroup vlg = tabGO.GetComponent<VerticalLayoutGroup>();
            vlg.spacing = 12f;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;
            return tabGO;
        }

        private static GameObject CreateInnerCard(string name, Transform parent, int pad, float spacing)
        {
            GameObject cardGO = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(VerticalLayoutGroup));
            cardGO.transform.SetParent(parent, false);
            ModernUITheme.ApplyAppleInnerCard(cardGO, ModernUITheme.AppleCardSurface, ModernUITheme.AppleDivider);

            VerticalLayoutGroup vlg = cardGO.GetComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(pad, pad, pad, pad);
            vlg.spacing = spacing;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;
            return cardGO;
        }

        private static GameObject CreateFlexRow(string name, Transform parent, float height, float spacing, bool forceExpandWidth = true)
        {
            GameObject rowGO = new GameObject(name, typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
            rowGO.transform.SetParent(parent, false);
            var le = rowGO.GetComponent<LayoutElement>();
            le.minHeight = height;
            le.preferredHeight = height;

            HorizontalLayoutGroup hlg = rowGO.GetComponent<HorizontalLayoutGroup>();
            hlg.spacing = spacing;
            hlg.childAlignment = TextAnchor.MiddleCenter;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = forceExpandWidth;
            hlg.childForceExpandHeight = false;
            return rowGO;
        }

        private static TextMeshProUGUI CreateSectionCaption(string name, string text, Transform parent)
        {
            TextMeshProUGUI tmp = CreateText(name, text, parent, 11f, ModernUITheme.AppleTextSecondary, FontStyles.Bold, TextAlignmentOptions.Left);
            var le = tmp.gameObject.AddComponent<LayoutElement>();
            le.minHeight = 16f;
            le.preferredHeight = 16f;
            return tmp;
        }

        private static Button CreateApplePillButton(
            string name,
            string label,
            Transform parent,
            float width,
            float height,
            Color bgColor,
            Color textColor,
            Color? borderColor = null,
            float fontSize = 12.5f)
        {
            GameObject btnGO = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button), typeof(LayoutElement));
            btnGO.transform.SetParent(parent, false);
            SetLayoutSize(btnGO, width, height);
            ModernUITheme.ApplyApplePill(btnGO, bgColor, borderColor);

            TextMeshProUGUI tmp = CreateText("Text", label, btnGO.transform, fontSize, textColor, FontStyles.Bold, TextAlignmentOptions.Center);
            StretchFill(tmp.rectTransform);
            tmp.raycastTarget = false;
            return btnGO.GetComponent<Button>();
        }

        private static Button CreateFlexPillButton(
            string name,
            string label,
            Transform parent,
            float height,
            Color bgColor,
            Color textColor,
            float fontSize = 13f,
            Color? borderColor = null)
        {
            GameObject btnGO = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button), typeof(LayoutElement));
            btnGO.transform.SetParent(parent, false);
            var le = btnGO.GetComponent<LayoutElement>();
            le.minHeight = height;
            le.preferredHeight = height;
            le.flexibleWidth = 1f;
            ModernUITheme.ApplyApplePill(btnGO, bgColor, borderColor);

            TextMeshProUGUI tmp = CreateText("Text", label, btnGO.transform, fontSize, textColor, FontStyles.Bold, TextAlignmentOptions.Center);
            StretchFill(tmp.rectTransform);
            tmp.raycastTarget = false;
            return btnGO.GetComponent<Button>();
        }

        private static Button CreateFlexRoundedButton(
            string name,
            string label,
            Transform parent,
            float height,
            Color bgColor,
            Color textColor,
            float fontSize = 13f,
            Color? borderColor = null)
        {
            GameObject btnGO = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button), typeof(LayoutElement));
            btnGO.transform.SetParent(parent, false);
            var le = btnGO.GetComponent<LayoutElement>();
            le.minHeight = height;
            le.preferredHeight = height;
            le.flexibleWidth = 1f;
            ModernUITheme.ApplyAppleInnerCard(btnGO, bgColor, borderColor ?? new Color(1f, 1f, 1f, 0.08f));

            TextMeshProUGUI tmp = CreateText("Text", label, btnGO.transform, fontSize, textColor, FontStyles.Bold, TextAlignmentOptions.Center);
            StretchFill(tmp.rectTransform);
            tmp.raycastTarget = false;
            return btnGO.GetComponent<Button>();
        }

        private static Button CreateAppleCircleButton(
            string name,
            string symbol,
            Transform parent,
            float diameter,
            Color bgColor,
            Color textColor,
            Color? borderColor)
        {
            GameObject btnGO = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button), typeof(LayoutElement));
            btnGO.transform.SetParent(parent, false);
            SetLayoutSize(btnGO, diameter, diameter);
            ModernUITheme.ApplyAppleCircle(btnGO, bgColor, borderColor);

            TextMeshProUGUI tmp = CreateText("Text", symbol, btnGO.transform, diameter * 0.50f, textColor, FontStyles.Bold, TextAlignmentOptions.Center);
            StretchFill(tmp.rectTransform);
            tmp.raycastTarget = false;
            return btnGO.GetComponent<Button>();
        }

        private static TMP_InputField CreateAppleInputField(string name, string placeholder, Transform parent, float height, bool multiline = false)
        {
            GameObject inputGO = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(LayoutElement));
            inputGO.transform.SetParent(parent, false);
            var le = inputGO.GetComponent<LayoutElement>();
            le.minHeight = height;
            le.preferredHeight = height;

            GameObject textAreaGO = new GameObject("Text Area", typeof(RectTransform), typeof(RectMask2D));
            textAreaGO.transform.SetParent(inputGO.transform, false);
            RectTransform taRect = textAreaGO.GetComponent<RectTransform>();
            taRect.anchorMin = Vector2.zero;
            taRect.anchorMax = Vector2.one;
            taRect.offsetMin = new Vector2(14f, multiline ? 10f : 4f);
            taRect.offsetMax = new Vector2(-34f, multiline ? -10f : -4f);

            TextMeshProUGUI textTMP = CreateText("TMP_Text", "", textAreaGO.transform, 13.5f, ModernUITheme.AppleTextPrimary, FontStyles.Normal, multiline ? TextAlignmentOptions.TopLeft : TextAlignmentOptions.MidlineLeft);
            StretchFill(textTMP.rectTransform);
            textTMP.enableWordWrapping = multiline;

            TextMeshProUGUI phTMP = CreateText("TMP_Placeholder", placeholder, textAreaGO.transform, 13.5f, ModernUITheme.AppleTextMuted, FontStyles.Normal, multiline ? TextAlignmentOptions.TopLeft : TextAlignmentOptions.MidlineLeft);
            StretchFill(phTMP.rectTransform);
            phTMP.enableWordWrapping = multiline;

            TMP_InputField input = inputGO.AddComponent<TMP_InputField>();
            input.textViewport = taRect;
            input.textComponent = textTMP;
            input.placeholder = phTMP;
            if (multiline) input.lineType = TMP_InputField.LineType.MultiLineNewline;
            ModernUITheme.ApplyAppleInputStyling(input);
            return input;
        }

        private static Dropdown CreateAppleDropdown(string name, Transform parent, float height)
        {
            DefaultControls.Resources res = new DefaultControls.Resources
            {
                dropdown = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/DropdownArrow.psd"),
                background = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd"),
                checkmark = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Checkmark.psd")
            };
            GameObject ddGO = DefaultControls.CreateDropdown(res);
            ddGO.name = name;
            ddGO.transform.SetParent(parent, false);
            var le = ddGO.AddComponent<LayoutElement>();
            le.minHeight = height;
            le.preferredHeight = height;

            Dropdown dd = ddGO.GetComponent<Dropdown>();
            ModernUITheme.ApplyAppleDropdownStyling(dd);
            return dd;
        }

        private static Toggle CreateAppleSwitch(string name, Transform parent, bool initialOn)
        {
            GameObject swGO = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Toggle), typeof(LayoutElement), typeof(AppleSwitchToggle));
            swGO.transform.SetParent(parent, false);
            SetLayoutSize(swGO, 56f, 26f);

            ModernUITheme.ApplyApplePill(swGO, initialOn ? ModernUITheme.AppleBlue : new Color(0.220f, 0.220f, 0.239f, 1f));

            // iOS 26 elongated white capsule thumb with 2px uniform inset
            GameObject thumbGO = new GameObject("Thumb", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            thumbGO.transform.SetParent(swGO.transform, false);
            RectTransform thumbRect = thumbGO.GetComponent<RectTransform>();
            thumbRect.anchorMin = new Vector2(0.5f, 0.5f);
            thumbRect.anchorMax = new Vector2(0.5f, 0.5f);
            thumbRect.sizeDelta = new Vector2(34f, 22f);
            thumbRect.anchoredPosition = new Vector2(initialOn ? 9f : -9f, 0f);
            ModernUITheme.ApplyApplePill(thumbGO, Color.white);

            Toggle toggle = swGO.GetComponent<Toggle>();
            toggle.isOn = initialOn;
            toggle.transition = Selectable.Transition.None;
            toggle.targetGraphic = swGO.GetComponent<Image>();

            AppleSwitchToggle sw = swGO.GetComponent<AppleSwitchToggle>();
            sw.targetToggle = toggle;
            sw.trackImage = swGO.GetComponent<Image>();
            sw.thumbRect = thumbRect;
            sw.onTrackColor = ModernUITheme.AppleBlue;
            sw.offThumbX = -9f;
            sw.onThumbX = 9f;
            sw.ApplyVisualsImmediate();

            return toggle;
        }

        private static void CreateHairlineDivider(string name, Transform parent)
        {
            GameObject divGO = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(LayoutElement));
            divGO.transform.SetParent(parent, false);
            var le = divGO.GetComponent<LayoutElement>();
            le.minHeight = 1f;
            le.preferredHeight = 1f;
            var img = divGO.GetComponent<Image>();
            img.color = ModernUITheme.AppleDivider;
            img.raycastTarget = false;
        }

        private static TextMeshProUGUI CreateText(string name, string text, Transform parent, float fontSize, Color color, FontStyles style, TextAlignmentOptions alignment)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            TextMeshProUGUI tmp = go.GetComponent<TextMeshProUGUI>();
            tmp.text = text;
            tmp.fontSize = fontSize;
            tmp.color = color;
            tmp.fontStyle = style;
            tmp.alignment = alignment;
            ModernUITheme.ApplyCrispSDFText(tmp);
            return tmp;
        }

        private static void CreateFlexibleSpacer(Transform parent)
        {
            GameObject spacer = new GameObject("Spacer", typeof(RectTransform), typeof(LayoutElement));
            spacer.transform.SetParent(parent, false);
            spacer.GetComponent<LayoutElement>().flexibleWidth = 1f;
        }

        private static void SetLayoutSize(GameObject go, float width, float height)
        {
            LayoutElement le = go.GetComponent<LayoutElement>() ?? go.AddComponent<LayoutElement>();
            le.minWidth = width;
            le.preferredWidth = width;
            le.minHeight = height;
            le.preferredHeight = height;
            le.flexibleWidth = 0f;
            RectTransform rt = go.GetComponent<RectTransform>();
            if (rt != null) rt.sizeDelta = new Vector2(width, height);
        }

        private static void StretchFill(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        private static void DestroyIfExists(Transform parent, string objectName)
        {
            Transform[] children = parent.GetComponentsInChildren<Transform>(true);
            for (int i = children.Length - 1; i >= 0; i--)
            {
                Transform child = children[i];
                if (child != null && child.gameObject != null && child.name == objectName)
                {
                    Object.DestroyImmediate(child.gameObject);
                }
            }
        }
    }
}
