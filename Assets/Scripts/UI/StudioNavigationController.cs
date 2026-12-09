using UnityEngine;
using UnityEngine.UI;
using TMPro;
using LeSoCo.VideoEditor;
using LeSoCo.SplitScreen;

namespace LeSoCo.UI
{
    public enum StudioTab
    {
        Capture = 0,
        Annotate = 1,
        Metrics = 2,
        More = 3
    }

    /// <summary>
    /// Coordinates the 3-zone Apple Dark Pro Studio Stage UI:
    ///   1. Top Studio Capsule Bar (Status pill, 4-way Segmented Picker, Quick Scene/View Actions)
    ///   2. Single Contextual Side Sheet (smoothly slides/switches between Capture, Annotate, Metrics, More)
    ///   3. Unified Bottom Playback Dock + On-Demand Jog-Shuttle Popover
    /// Leaves ~75-80% of the canvas unobstructed for the 3D athlete viewport & CoachOrbitCamera.
    /// </summary>
    public class StudioNavigationController : MonoBehaviour
    {
        public static StudioNavigationController Instance { get; private set; }

        [Header("Primary Containers")]
        public RectTransform topBarRect;
        public RectTransform sideSheetRect;
        public CanvasGroup sideSheetCanvasGroup;
        public RectTransform bottomDockRect;

        [Header("Top Status Pill")]
        public Image statusDotImage;
        public TextMeshProUGUI statusClipText;
        public Image statusRoleBadgeBg;
        public TextMeshProUGUI statusRoleBadgeText;

        [Header("Segmented Mode Tabs (Capture, Annotate, Metrics, More)")]
        public Button[] tabButtons = new Button[4];
        public Image[] tabBackgrounds = new Image[4];
        public TextMeshProUGUI[] tabLabels = new TextMeshProUGUI[4];
        public GameObject[] tabContainers = new GameObject[4];
        public TextMeshProUGUI sheetTitleText;
        public Button drawerCollapseButton;
        public Button drawerExpandButton;

        [Header("Top Quick Actions")]
        public Button splitViewButton;
        public Button videoEditorButton;
        public Button guideButton;
        public Button zenModeButton;
        public Button quitButton;

        [Header("Jog-Shuttle Popover")]
        public GameObject jogPopoverRoot;
        public Button jogPopoverToggleButton;
        public Image jogPopoverToggleBg;
        public TextMeshProUGUI jogPopoverToggleText;
        public RectTransform jogPopoverChevronRect;

        [Header("Layout & Animation")]
        public float sheetOpenX = 20f;
        public float sheetClosedX = -390f;
        public float animationSpeed = 12f;

        public StudioTab ActiveTab { get; private set; } = StudioTab.Capture;
        public bool IsSideSheetOpen { get; private set; } = true;
        public bool IsJogPopoverOpen { get; private set; } = false;

        private RecordingDashboardPanel cachedDashboard;
        private ReplayManager cachedReplayManager;
        private RectTransform cachedBodyContentRect;
        private RectTransform cachedCanvasRect;
        private float currentSheetX;
        private float currentSheetAlpha = 1f;
        private string lastStatusClipTooltip;

        private static readonly string[] TabTitles = new string[]
        {
            "Capture & Clips",
            "3D Annotations",
            "Motion Metrics",
            "Workspace & Settings"
        };

        private void Awake()
        {
            if (Instance == null || Instance == this)
            {
                Instance = this;
            }

            currentSheetX = IsSideSheetOpen ? sheetOpenX : sheetClosedX;
            currentSheetAlpha = IsSideSheetOpen ? 1f : 0f;
        }

        private void Start()
        {
            WireButtons();
            ApplyTabVisuals();
            ApplySideSheetImmediate(IsSideSheetOpen);
            SetJogPopoverOpen(IsJogPopoverOpen);
            SetupTooltips();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public void WireButtons()
        {
            if (tabButtons != null)
            {
                for (int i = 0; i < tabButtons.Length; i++)
                {
                    if (tabButtons[i] == null) continue;
                    StudioTab tab = (StudioTab)i;
                    tabButtons[i].onClick.RemoveAllListeners();
                    tabButtons[i].onClick.AddListener(() => OnTabButtonClicked(tab));
                }
            }

            if (drawerCollapseButton != null)
            {
                drawerCollapseButton.onClick.RemoveAllListeners();
                drawerCollapseButton.onClick.AddListener(() => SetSideSheetOpen(false));
            }

            if (drawerExpandButton == null && sideSheetRect != null && sideSheetRect.parent != null)
            {
                drawerExpandButton = sideSheetRect.parent.Find("Btn_DrawerExpand")?.GetComponent<Button>();
                if (drawerExpandButton == null)
                {
                    drawerExpandButton = CreateRuntimeDrawerExpandButton(sideSheetRect.parent);
                }
            }
            if (drawerExpandButton != null)
            {
                drawerExpandButton.onClick.RemoveAllListeners();
                drawerExpandButton.onClick.AddListener(() => SetSideSheetOpen(true));
            }

            if (splitViewButton != null)
            {
                splitViewButton.onClick.RemoveAllListeners();
                splitViewButton.onClick.AddListener(() => CoachTraineeSplitScreenController.OpenSplitScreen());
            }

            if (videoEditorButton != null)
            {
                videoEditorButton.onClick.RemoveAllListeners();
                videoEditorButton.onClick.AddListener(() => VideoEditorController.OpenVideoEditor());
            }

            if (guideButton != null)
            {
                guideButton.onClick.RemoveAllListeners();
                guideButton.onClick.AddListener(() => OnboardingTutorialController.Instance?.LaunchTutorial(true));
            }

            if (zenModeButton != null)
            {
                zenModeButton.onClick.RemoveAllListeners();
                zenModeButton.onClick.AddListener(() => WorkspaceManager.Instance?.ToggleZenMode(true));
            }

            if (quitButton != null)
            {
                quitButton.onClick.RemoveAllListeners();
                quitButton.onClick.AddListener(QuitConfirmationPrompt.Show);
            }

            if (jogPopoverToggleButton != null)
            {
                jogPopoverToggleButton.onClick.RemoveAllListeners();
                jogPopoverToggleButton.onClick.AddListener(() => ToggleJogPopover());
            }

            EnsureJvcSpeedDropdown();
        }

        private void SetupTooltips()
        {
            if (tabButtons != null && tabButtons.Length >= 4)
            {
                TooltipTrigger.SetTooltip(tabButtons[0], "<b>Capture & Clips</b>\nRecord Coach/Trainee motions, smooth IMU data, and save or load .lsc clips.");
                TooltipTrigger.SetTooltip(tabButtons[1], "<b>3D Annotations</b>\nFreeze key poses and pin spatial coaching notes onto the 3D athlete.");
                TooltipTrigger.SetTooltip(tabButtons[2], "<b>Motion Metrics</b>\nInspect live Coach vs. Trainee shoulder/arm angles and posture feedback.");
                TooltipTrigger.SetTooltip(tabButtons[3], "<b>Workspace & Settings</b>\nRaw IMU toggle, layout presets, onboarding tour, and app controls.");
            }
            TooltipTrigger.SetTooltip(drawerCollapseButton, "<b>Hide Side Sheet</b>\nCollapse the side sheet for a full view of the 3D athlete.");
            TooltipTrigger.SetTooltip(drawerExpandButton, "<b>Show Side Sheet</b>\nRe-open the side sheet for the selected top bar feature.");
            TooltipTrigger.SetTooltip(splitViewButton, "<b>Split View</b>\nCompare Coach and Trainee motions side-by-side in 50/50 split screen.");
            TooltipTrigger.SetTooltip(videoEditorButton, "<b>Motion Editor</b>\nTrim and polish .lsc motion clips in the studio editor.");
            TooltipTrigger.SetTooltip(guideButton, "<b>Interactive Guide (F1)</b>\nStart the step-by-step LeSoCo walkthrough tour.");
            TooltipTrigger.SetTooltip(zenModeButton, "<b>Focus Mode</b>\nHide all UI controls for an unobstructed view (press Esc to exit).");
            TooltipTrigger.SetTooltip(quitButton, "<b>Quit LeSoCo</b>\nExit the application cleanly.");
            TooltipTrigger.SetTooltip(jogPopoverToggleButton, "<b>Playback Speed (JVC)</b>\nSelect playback speed, slow-motion, or reverse shuttle.");
            EnsureStatusClipLayoutAndTooltip();
        }

        private void EnsureStatusClipLayoutAndTooltip()
        {
            if (statusClipText == null) return;

            statusClipText.overflowMode = TextOverflowModes.Ellipsis;
            statusClipText.enableWordWrapping = false;
            statusClipText.raycastTarget = true;

            LayoutElement clipLE = statusClipText.GetComponent<LayoutElement>() ?? statusClipText.gameObject.AddComponent<LayoutElement>();
            clipLE.minWidth = 40f;
            clipLE.preferredWidth = 178f;
            clipLE.flexibleWidth = 1f;
            clipLE.preferredHeight = 24f;

            if (statusClipText.transform.parent != null)
            {
                HorizontalLayoutGroup parentHlg = statusClipText.transform.parent.GetComponent<HorizontalLayoutGroup>();
                if (parentHlg != null)
                {
                    parentHlg.childControlWidth = true;
                }
            }

            string initialTitle = string.IsNullOrWhiteSpace(statusClipText.text) ? "No Clip Loaded" : statusClipText.text;
            UpdateStatusClipTooltip(initialTitle);
        }

        private void UpdateStatusClipTooltip(string fullTitle)
        {
            if (statusClipText == null || string.IsNullOrWhiteSpace(fullTitle)) return;
            if (string.Equals(lastStatusClipTooltip, fullTitle, System.StringComparison.Ordinal)) return;

            lastStatusClipTooltip = fullTitle;
            TooltipTrigger.SetTooltip(statusClipText.gameObject, fullTitle);
        }

        public void OnTabButtonClicked(StudioTab tab)
        {
            if (IsSideSheetOpen && ActiveTab == tab)
            {
                SetSideSheetOpen(false);
            }
            else
            {
                SelectTab(tab, openSheet: true);
            }
        }

        public void SelectTab(StudioTab tab, bool openSheet = true, bool immediate = false)
        {
            ActiveTab = tab;
            if (openSheet)
            {
                IsSideSheetOpen = true;
            }

            ApplyTabVisuals();
            UpdateDrawerExpandButtonVisibility();
            if (immediate || !Application.isPlaying)
            {
                ApplySideSheetImmediate(IsSideSheetOpen);
            }

            WorkspaceManager.ScheduleSavePersistedUILayout();
        }

        public void SetSideSheetOpen(bool open, bool immediate = false)
        {
            IsSideSheetOpen = open;
            ApplyTabVisuals();
            UpdateDrawerExpandButtonVisibility();
            if (immediate || !Application.isPlaying)
            {
                ApplySideSheetImmediate(open);
            }

            WorkspaceManager.ScheduleSavePersistedUILayout();
        }

        public void ToggleJogPopover(bool? forceState = null)
        {
            bool next = forceState.HasValue ? forceState.Value : !IsJogPopoverOpen;
            SetJogPopoverOpen(next);
            WorkspaceManager.ScheduleSavePersistedUILayout();
        }

        public void SetJogPopoverOpen(bool open)
        {
            IsJogPopoverOpen = open;
            if (jogPopoverRoot != null)
            {
                jogPopoverRoot.SetActive(open);
                if (open)
                {
                    jogPopoverRoot.transform.SetAsLastSibling();
                }
            }

            if (jogPopoverToggleBg != null)
            {
                jogPopoverToggleBg.color = open ? ModernUITheme.AppleBlue : ModernUITheme.AppleControlBg;
            }
            if (jogPopoverToggleText != null)
            {
                jogPopoverToggleText.text = "Speed";
                jogPopoverToggleText.color = ModernUITheme.AppleTextPrimary;
            }
            if (jogPopoverChevronRect != null)
            {
                jogPopoverChevronRect.localRotation = open ? Quaternion.Euler(0f, 0f, 180f) : Quaternion.identity;
            }
        }

        private void EnsureJvcSpeedDropdown()
        {
            if (jogPopoverToggleButton != null && jogPopoverChevronRect == null)
            {
                Transform existingIcon = jogPopoverToggleButton.transform.Find("Chevron_Badge/Chevron_Icon");
                if (existingIcon != null)
                {
                    jogPopoverChevronRect = existingIcon as RectTransform;
                }
                else
                {
                    RectTransform toggleRect = jogPopoverToggleButton.GetComponent<RectTransform>();
                    if (toggleRect != null && toggleRect.sizeDelta.x < 96f)
                    {
                        toggleRect.sizeDelta = new Vector2(96f, toggleRect.sizeDelta.y);
                        var le = jogPopoverToggleButton.GetComponent<LayoutElement>();
                        if (le != null)
                        {
                            le.minWidth = 96f;
                            le.preferredWidth = 96f;
                        }
                    }

                    if (jogPopoverToggleText != null)
                    {
                        jogPopoverToggleText.text = "Speed";
                        jogPopoverToggleText.alignment = TextAlignmentOptions.Left;
                        jogPopoverToggleText.rectTransform.offsetMin = new Vector2(14f, 0f);
                        jogPopoverToggleText.rectTransform.offsetMax = new Vector2(-34f, 0f);
                    }

                    GameObject badgeGO = new GameObject("Chevron_Badge", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                    badgeGO.transform.SetParent(jogPopoverToggleButton.transform, false);
                    RectTransform badgeRect = badgeGO.GetComponent<RectTransform>();
                    badgeRect.anchorMin = new Vector2(1f, 0.5f);
                    badgeRect.anchorMax = new Vector2(1f, 0.5f);
                    badgeRect.pivot = new Vector2(1f, 0.5f);
                    badgeRect.anchoredPosition = new Vector2(-7f, 0f);
                    badgeRect.sizeDelta = new Vector2(22f, 22f);
                    ModernUITheme.ApplyAppleInnerCard(badgeGO, new Color(1f, 1f, 1f, 0.14f));
                    badgeGO.GetComponent<Image>().raycastTarget = false;

                    GameObject iconGO = new GameObject("Chevron_Icon", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                    iconGO.transform.SetParent(badgeGO.transform, false);
                    RectTransform iconRect = iconGO.GetComponent<RectTransform>();
                    iconRect.anchorMin = new Vector2(0.5f, 0.5f);
                    iconRect.anchorMax = new Vector2(0.5f, 0.5f);
                    iconRect.pivot = new Vector2(0.5f, 0.5f);
                    iconRect.sizeDelta = new Vector2(13f, 13f);
                    Image iconImg = iconGO.GetComponent<Image>();
                    iconImg.sprite = ModernUITheme.GetVectorDropdownArrowSprite();
                    iconImg.color = ModernUITheme.AppleTextPrimary;
                    iconImg.preserveAspect = true;
                    iconImg.raycastTarget = false;

                    jogPopoverChevronRect = iconRect;
                    jogPopoverChevronRect.localRotation = IsJogPopoverOpen ? Quaternion.Euler(0f, 0f, 180f) : Quaternion.identity;
                }
            }
            else if (jogPopoverToggleText != null && (jogPopoverToggleText.text.Contains("Dial") || jogPopoverToggleText.text.Contains(" v") || jogPopoverToggleText.text.Contains(" ^")))
            {
                jogPopoverToggleText.text = "Speed";
            }

            if (jogPopoverRoot == null) return;
            if (jogPopoverRoot.GetComponent<JvcSpeedDropdownController>() != null) return;

            // Runtime upgrade from legacy circular Jog-Shuttle Dial to clean JVC Speed dropdown
            for (int i = jogPopoverRoot.transform.childCount - 1; i >= 0; i--)
            {
                Transform child = jogPopoverRoot.transform.GetChild(i);
                if (Application.isPlaying) Destroy(child.gameObject);
                else DestroyImmediate(child.gameObject);
            }

            RectTransform popRect = jogPopoverRoot.GetComponent<RectTransform>();
            if (popRect != null)
            {
                popRect.sizeDelta = new Vector2(236f, 434f);
            }

            JvcSpeedDropdownController speedCtrl = jogPopoverRoot.AddComponent<JvcSpeedDropdownController>();
            speedCtrl.replayManager = FindFirstObjectByType<ReplayManager>(FindObjectsInactive.Include);

            GameObject listGO = new GameObject("Speed_Options_List", typeof(RectTransform), typeof(VerticalLayoutGroup));
            listGO.transform.SetParent(jogPopoverRoot.transform, false);
            RectTransform listRect = listGO.GetComponent<RectTransform>();
            listRect.anchorMin = Vector2.zero;
            listRect.anchorMax = Vector2.one;
            listRect.offsetMin = Vector2.zero;
            listRect.offsetMax = Vector2.zero;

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

                GameObject lblGO = new GameObject("Label", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI), typeof(LayoutElement));
                lblGO.transform.SetParent(rowGO.transform, false);
                lblGO.GetComponent<LayoutElement>().flexibleWidth = 1f;
                TextMeshProUGUI lbl = lblGO.GetComponent<TextMeshProUGUI>();
                lbl.text = entry.label;
                lbl.fontSize = 13f;
                lbl.color = ModernUITheme.AppleTextSecondary;
                lbl.alignment = TextAlignmentOptions.Left;
                lbl.raycastTarget = false;

                GameObject chkGO = new GameObject("Check", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI), typeof(LayoutElement));
                chkGO.transform.SetParent(rowGO.transform, false);
                var chkLE = chkGO.GetComponent<LayoutElement>();
                chkLE.minWidth = 18f;
                chkLE.preferredWidth = 18f;
                TextMeshProUGUI check = chkGO.GetComponent<TextMeshProUGUI>();
                check.text = "";
                check.fontSize = 13f;
                check.color = ModernUITheme.AppleBlue;
                check.fontStyle = FontStyles.Bold;
                check.alignment = TextAlignmentOptions.Right;
                check.raycastTarget = false;

                speedCtrl.optionButtons.Add(rowBtn);
                speedCtrl.optionBackgrounds.Add(rowImg);
                speedCtrl.optionLabels.Add(lbl);
                speedCtrl.optionCheckmarks.Add(check);
                speedCtrl.optionSpeeds.Add(entry.speedMultiplier);
            }

            speedCtrl.WireOptions();
            speedCtrl.RefreshSelectionVisuals();
        }

        public void RestoreStateImmediate(int tabIndex, bool sheetOpen, bool jogOpen)
        {
            int clamped = Mathf.Clamp(tabIndex, 0, 3);
            ActiveTab = (StudioTab)clamped;
            IsSideSheetOpen = sheetOpen;
            ApplyTabVisuals();
            ApplySideSheetImmediate(sheetOpen);
            SetJogPopoverOpen(jogOpen);
        }

        private void ApplyTabVisuals()
        {
            int activeIdx = (int)ActiveTab;

            if (tabContainers != null)
            {
                for (int i = 0; i < tabContainers.Length; i++)
                {
                    if (tabContainers[i] != null)
                    {
                        tabContainers[i].SetActive(i == activeIdx);
                    }
                }
            }

            if (tabBackgrounds != null)
            {
                for (int i = 0; i < tabBackgrounds.Length; i++)
                {
                    if (tabBackgrounds[i] == null) continue;
                    bool highlighted = IsSideSheetOpen && i == activeIdx;
                    tabBackgrounds[i].color = highlighted ? ModernUITheme.AppleBlue : ModernUITheme.ApplePillInactive;
                }
            }

            if (tabLabels != null)
            {
                for (int i = 0; i < tabLabels.Length; i++)
                {
                    if (tabLabels[i] == null) continue;
                    bool highlighted = IsSideSheetOpen && i == activeIdx;
                    tabLabels[i].color = highlighted ? ModernUITheme.AppleTextPrimary : ModernUITheme.AppleTextSecondary;
                    tabLabels[i].fontStyle = highlighted ? FontStyles.Bold : FontStyles.Normal;
                }
            }

            if (sheetTitleText != null && activeIdx >= 0 && activeIdx < TabTitles.Length)
            {
                sheetTitleText.text = TabTitles[activeIdx];
            }

            UpdateSideSheetHeight(forceRebuild: true);
        }

        private void UpdateDrawerExpandButtonVisibility()
        {
            if (drawerExpandButton != null)
            {
                drawerExpandButton.gameObject.SetActive(!IsSideSheetOpen);
            }
        }

        private Button CreateRuntimeDrawerExpandButton(Transform canvasTransform)
        {
            GameObject btnGO = new GameObject("Btn_DrawerExpand", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
            btnGO.transform.SetParent(canvasTransform, false);

            RectTransform rect = btnGO.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = new Vector2(20f, -90f);
            rect.sizeDelta = new Vector2(36f, 36f);

            ModernUITheme.ApplyAppleCircle(btnGO, ModernUITheme.AppleGlassBg, ModernUITheme.AppleGlassBorder);

            GameObject lblGO = new GameObject("Label", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
            lblGO.transform.SetParent(btnGO.transform, false);
            RectTransform lblRect = lblGO.GetComponent<RectTransform>();
            lblRect.anchorMin = Vector2.zero;
            lblRect.anchorMax = Vector2.one;
            lblRect.offsetMin = Vector2.zero;
            lblRect.offsetMax = Vector2.zero;

            TextMeshProUGUI tmp = lblGO.GetComponent<TextMeshProUGUI>();
            tmp.text = "\u203A";
            tmp.fontSize = 18f;
            tmp.color = ModernUITheme.AppleTextPrimary;
            tmp.fontStyle = FontStyles.Bold;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.raycastTarget = false;

            btnGO.SetActive(!IsSideSheetOpen);
            return btnGO.GetComponent<Button>();
        }

        private void ApplySideSheetImmediate(bool open)
        {
            currentSheetX = open ? sheetOpenX : sheetClosedX;
            currentSheetAlpha = open ? 1f : 0f;

            if (sideSheetRect != null)
            {
                EnsureTopLeftSideSheetAnchor();
                Vector2 pos = sideSheetRect.anchoredPosition;
                pos.x = currentSheetX;
                pos.y = -82f;
                sideSheetRect.anchoredPosition = pos;
                UpdateSideSheetHeight(forceRebuild: true);
            }

            if (sideSheetCanvasGroup != null)
            {
                sideSheetCanvasGroup.alpha = currentSheetAlpha;
                sideSheetCanvasGroup.interactable = open;
                sideSheetCanvasGroup.blocksRaycasts = open;
            }

            UpdateDrawerExpandButtonVisibility();
        }

        private void EnsureTopLeftSideSheetAnchor()
        {
            if (sideSheetRect == null) return;
            if (sideSheetRect.anchorMin != new Vector2(0f, 1f) ||
                sideSheetRect.anchorMax != new Vector2(0f, 1f) ||
                sideSheetRect.pivot != new Vector2(0f, 1f))
            {
                sideSheetRect.anchorMin = new Vector2(0f, 1f);
                sideSheetRect.anchorMax = new Vector2(0f, 1f);
                sideSheetRect.pivot = new Vector2(0f, 1f);
            }
        }

        public void UpdateSideSheetHeight(bool forceRebuild = false)
        {
            if (sideSheetRect == null) return;
            EnsureTopLeftSideSheetAnchor();

            if (cachedBodyContentRect == null)
            {
                cachedBodyContentRect = sideSheetRect.Find("Sheet_Scroll/Viewport/Body_Content") as RectTransform;
            }
            if (cachedCanvasRect == null && sideSheetRect.parent != null)
            {
                cachedCanvasRect = sideSheetRect.parent as RectTransform;
            }
            if (cachedBodyContentRect == null) return;

            if (forceRebuild)
            {
                LayoutRebuilder.ForceRebuildLayoutImmediate(cachedBodyContentRect);
            }

            float bodyHeight = LayoutUtility.GetPreferredHeight(cachedBodyContentRect);
            float desiredHeight = 54f + 8f + bodyHeight;
            float canvasHeight = cachedCanvasRect != null && cachedCanvasRect.rect.height > 0f
                ? cachedCanvasRect.rect.height
                : 1080f;
            float maxAllowedHeight = Mathf.Max(200f, canvasHeight - 210f);
            float targetHeight = Mathf.Clamp(desiredHeight, 120f, maxAllowedHeight);

            Vector2 size = sideSheetRect.sizeDelta;
            if (Mathf.Abs(size.y - targetHeight) > 0.5f)
            {
                size.y = targetHeight;
                sideSheetRect.sizeDelta = size;
            }
        }

        private void Update()
        {
            UpdateSideSheetAnimation();
            UpdateSideSheetHeight();
            UpdateStatusPill();
        }

        private void UpdateSideSheetAnimation()
        {
            if (sideSheetRect == null) return;

            float targetX = IsSideSheetOpen ? sheetOpenX : sheetClosedX;
            float targetAlpha = IsSideSheetOpen ? 1f : 0f;

            if (!Mathf.Approximately(currentSheetX, targetX) || !Mathf.Approximately(currentSheetAlpha, targetAlpha))
            {
                float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
                currentSheetX = Mathf.Lerp(currentSheetX, targetX, dt * animationSpeed);
                currentSheetAlpha = Mathf.Lerp(currentSheetAlpha, targetAlpha, dt * animationSpeed);

                if (Mathf.Abs(currentSheetX - targetX) < 0.5f) currentSheetX = targetX;
                if (Mathf.Abs(currentSheetAlpha - targetAlpha) < 0.01f) currentSheetAlpha = targetAlpha;

                Vector2 pos = sideSheetRect.anchoredPosition;
                pos.x = currentSheetX;
                sideSheetRect.anchoredPosition = pos;

                if (sideSheetCanvasGroup != null)
                {
                    sideSheetCanvasGroup.alpha = currentSheetAlpha;
                    bool interactive = IsSideSheetOpen && currentSheetAlpha > 0.5f;
                    sideSheetCanvasGroup.interactable = interactive;
                    sideSheetCanvasGroup.blocksRaycasts = interactive;
                }
            }
        }

        private void UpdateStatusPill()
        {
            if (cachedDashboard == null)
            {
                cachedDashboard = FindFirstObjectByType<RecordingDashboardPanel>(FindObjectsInactive.Include);
            }
            if (cachedReplayManager == null)
            {
                cachedReplayManager = FindFirstObjectByType<ReplayManager>(FindObjectsInactive.Include);
            }

            bool isRecording = cachedDashboard != null && cachedDashboard.IsSessionRecording();
            bool isPlaying = cachedReplayManager != null && cachedReplayManager.isPlaying;

            if (statusDotImage != null)
            {
                if (isRecording)
                {
                    float pulse = (Mathf.Sin(Time.unscaledTime * 6f) + 1f) * 0.5f;
                    statusDotImage.color = Color.Lerp(new Color(0.65f, 0.12f, 0.12f, 1f), ModernUITheme.AppleRed, pulse);
                }
                else if (isPlaying)
                {
                    statusDotImage.color = ModernUITheme.AppleCyan;
                }
                else
                {
                    statusDotImage.color = ModernUITheme.AppleGreen;
                }
            }

            if (statusClipText != null && cachedDashboard != null && cachedDashboard.currentlyLoadedText != null)
            {
                string raw = cachedDashboard.currentlyLoadedText.text ?? string.Empty;
                string cleaned = raw.Replace("Currently Loaded:", "").Trim();
                if (string.IsNullOrEmpty(cleaned)) cleaned = "No Clip Loaded";
                if (isRecording) cleaned = "Recording Live...";
                if (statusClipText.text != cleaned)
                {
                    statusClipText.text = cleaned;
                }
                UpdateStatusClipTooltip(cleaned);
            }

            if (cachedDashboard != null)
            {
                bool isCoach = cachedDashboard.currentTargetMode == RecordingDashboardPanel.RecordTargetMode.Coach;
                if (statusRoleBadgeBg != null)
                {
                    statusRoleBadgeBg.color = isCoach
                        ? new Color(ModernUITheme.AppleAmber.r, ModernUITheme.AppleAmber.g, ModernUITheme.AppleAmber.b, 0.22f)
                        : new Color(ModernUITheme.AppleCyan.r, ModernUITheme.AppleCyan.g, ModernUITheme.AppleCyan.b, 0.22f);
                }
                if (statusRoleBadgeText != null)
                {
                    string badge = isCoach ? "COACH" : "TRAINEE";
                    if (statusRoleBadgeText.text != badge) statusRoleBadgeText.text = badge;
                    statusRoleBadgeText.color = isCoach ? ModernUITheme.AppleAmber : ModernUITheme.AppleCyan;
                }
            }
        }
    }
}
