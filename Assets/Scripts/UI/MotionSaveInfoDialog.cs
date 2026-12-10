using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using LeSoCo.Serialization;

namespace LeSoCo.UI
{
    /// <summary>
    /// Compact modal dialog box that pops up when the user presses the Save button.
    /// Prompts the user to enter only the 7 fields that have an input in the standardized Trial Name:
    /// PK_{participant}_{session}_{block}_{foot}_{target}_{trial}_v{schema}
    /// (Example: PK_EXP01_S01_NAT_R_UR_T03_v1.0).
    /// Styled in LeSoCo's dark UI theme with a classic Windows dialog layout (Label on left, Input on right,
    /// OK / Cancel buttons at the bottom).
    /// </summary>
    public class MotionSaveInfoDialog : MonoBehaviour
    {
        public static MotionSaveInfoDialog Instance { get; private set; }
        public static bool IsOpen => Instance != null && Instance.overlayRoot != null && Instance.overlayRoot.activeSelf;

        private GameObject overlayRoot;
        private CanvasGroup overlayCanvasGroup;

        // Quick Coaching Save inputs (always visible)
        private TMP_InputField fileNameInput;
        private TMP_InputField identityInput;
        private TMP_InputField intendedZoneInput;
        private TMP_InputField outcomeInput;
        private TMP_InputField actualZoneInput;
        private TMP_InputField failureCauseInput;
        private TMP_InputField takeInput;

        // Advanced / Research Metadata inputs (collapsed by default)
        private TMP_InputField expertiseInput;
        private TMP_InputField consentVersionInput;
        private TMP_InputField sessionInput;
        private TMP_InputField venueSurfaceInput;
        private TMP_InputField operatorIdsInput;
        private TMP_InputField weatherInput;
        private TMP_InputField ballIdInput;
        private TMP_InputField zoneInput;
        private TMP_InputField kickingFootInput;
        private TMP_InputField approachSideInput;
        private TMP_InputField startMarkerInput;
        private TMP_InputField eventsInput;
        private TMP_InputField captureInput;
        private TMP_InputField qcInput;
        private TMP_InputField traceabilityInput;

        private GameObject intendedZoneRow;
        private GameObject actualZoneRow;
        private GameObject failureCauseRow;
        private GameObject advancedToggleRow;
        private TextMeshProUGUI outcomeLabel;
        private GameObject advancedContainer;
        private TextMeshProUGUI advancedToggleText;
        private RectTransform advancedArrowRect;
        private Button simpleKickTabButton;
        private Button penaltyTabButton;
        private Image simpleKickTabBg;
        private Image penaltyTabBg;
        private TextMeshProUGUI simpleKickTabText;
        private TextMeshProUGUI penaltyTabText;
        private bool isPenaltyNamingMode;
        private bool isAdvancedExpanded;
        private bool hasCustomFileName;

        private TextMeshProUGUI trialNamePreviewText;
        private RectTransform previewViewportRect;
        private ScrollRect previewScrollRect;
        private ScrollRect formScrollRect;
        private TMP_FontAsset cachedFont;

        private ComboDropdownController identityCombo;
        private ComboDropdownController expertiseCombo;
        private ComboDropdownController venueSurfaceCombo;
        private ComboDropdownController weatherCombo;
        private ComboDropdownController zoneCombo;
        private ComboDropdownController kickingFootCombo;
        private ComboDropdownController approachSideCombo;
        private ComboDropdownController intendedZoneCombo;
        private ComboDropdownController outcomeCombo;
        private ComboDropdownController actualZoneCombo;
        private ComboDropdownController failureCauseCombo;
        private ComboDropdownController qcCombo;
        private readonly System.Collections.Generic.List<ComboDropdownController> allCombos = new System.Collections.Generic.List<ComboDropdownController>();

        // Sticky session defaults so consecutive takes require minimal typing
        private static string sessionLastPerson;
        private static string sessionLastTarget;
        private static string sessionLastKickingFoot;
        private static string sessionLastVenue;
        private static string sessionLastWeather;
        private static string sessionLastOperators;
        private static int sessionTakeCounter = 1;
        private static bool sessionLastPenaltyMode = false;

        private static readonly string[] SimpleMotionOptions =
            new[] { "Pass", "Long Pass", "Shot", "Cross", "Dribble", "Volley", "Free Kick", "First Touch" };

        private static readonly string[] PenaltyOutcomeOptions =
            new[] { "Goal", "Miss", "Saved", "Hit Post" };

        private Button okButton;
        private Button cancelButton;
        private Button closeButton;
        private Button tutorialButton;
        private GameObject tutorialOverlay;

        public bool IsTutorialOpen => tutorialOverlay != null && tutorialOverlay.activeSelf;

        private Action<TrialSaveMetadata> onConfirmCallback;
        private Action onCancelCallback;
        private Coroutine fadeCoroutine;

        /// <summary>
        /// Displays the Motion Save Information dialog over the active workspace Canvas.
        /// </summary>
        public static void Show(
            LeSoCoClip activeClip,
            bool isCoach,
            string initialTitle,
            string initialAthlete,
            Action<TrialSaveMetadata> onConfirm,
            Action onCancel = null)
        {
            Canvas rootCanvas = FindActiveRootCanvas();
            if (rootCanvas == null)
            {
                Debug.LogWarning("[MotionSaveInfoDialog] Could not find an active Canvas to display the save info dialog.");
                var fallbackMeta = BuildDefaultMetadata(activeClip, isCoach, initialTitle, initialAthlete);
                onConfirm?.Invoke(fallbackMeta);
                return;
            }

            if (Instance == null)
            {
                GameObject hostGO = new GameObject("MotionSaveInfoDialog_Manager");
                hostGO.transform.SetParent(rootCanvas.transform, false);
                Instance = hostGO.AddComponent<MotionSaveInfoDialog>();
            }
            else if (Instance.transform.parent != rootCanvas.transform)
            {
                Instance.transform.SetParent(rootCanvas.transform, false);
            }

            Instance.Present(rootCanvas, activeClip, isCoach, initialTitle, initialAthlete, onConfirm, onCancel);
        }

        /// <summary>
        /// Immediately hides the dialog if currently open.
        /// </summary>
        public static void Dismiss()
        {
            if (Instance != null)
            {
                Instance.HideImmediate();
            }
        }

        private static Canvas FindActiveRootCanvas()
        {
            var dashboard = FindFirstObjectByType<RecordingDashboardPanel>(FindObjectsInactive.Include);
            if (dashboard != null)
            {
                if (dashboard.recordButton != null)
                {
                    var c = dashboard.recordButton.GetComponentInParent<Canvas>();
                    if (c != null) return c.rootCanvas;
                }
                if (dashboard.statusText != null)
                {
                    var c = dashboard.statusText.GetComponentInParent<Canvas>();
                    if (c != null) return c.rootCanvas;
                }
            }

            var wsCanvasGO = GameObject.Find("WorkspaceCanvas") ?? GameObject.Find("Canvas");
            if (wsCanvasGO != null)
            {
                var c = wsCanvasGO.GetComponent<Canvas>();
                if (c != null) return c.rootCanvas;
            }

            var anyCanvas = FindFirstObjectByType<Canvas>();
            return anyCanvas != null ? anyCanvas.rootCanvas : null;
        }

        private static TMP_FontAsset ResolveSceneFont(Canvas canvas)
        {
            if (canvas != null)
            {
                var existingTmp = canvas.GetComponentInChildren<TextMeshProUGUI>(true);
                if (existingTmp != null && existingTmp.font != null)
                {
                    return existingTmp.font;
                }
            }
            return TMP_Settings.defaultFontAsset;
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        private void Update()
        {
            if (!IsOpen) return;

            if (Input.GetKeyDown(KeyCode.Escape))
            {
                if (IsTutorialOpen)
                {
                    SetTutorialVisible(false);
                }
                else
                {
                    OnCancelClicked();
                }
            }
            else if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter))
            {
                if (IsTutorialOpen)
                {
                    SetTutorialVisible(false);
                }
                else if (!ModernUITheme.IsAnyInputFieldFocused())
                {
                    OnOkClicked();
                }
            }
        }

        private void Present(
            Canvas rootCanvas,
            LeSoCoClip activeClip,
            bool isCoach,
            string initialTitle,
            string initialAthlete,
            Action<TrialSaveMetadata> onConfirm,
            Action onCancel)
        {
            SaveReminderPrompt.Dismiss();
            MotionSavedPrompt.Dismiss();

            EnsureUIBuilt(rootCanvas);

            onConfirmCallback = onConfirm;
            onCancelCallback = onCancel;

            TrialSaveMetadata defaults = BuildDefaultMetadata(activeClip, isCoach, initialTitle, initialAthlete);
            hasCustomFileName = false;
            isPenaltyNamingMode = defaults.isPenaltyMode;
            SetAdvancedExpanded(false);
            ApplyNamingModeVisuals();
            PopulateInputsFromMetadata(defaults);
            SetTutorialVisible(false);
            CloseAllComboDropdowns(immediate: true);

            transform.SetAsLastSibling();
            overlayRoot.SetActive(true);
            overlayRoot.transform.SetAsLastSibling();

            if (formScrollRect != null)
            {
                Canvas.ForceUpdateCanvases();
                formScrollRect.verticalNormalizedPosition = 1f;
            }

            if (fadeCoroutine != null) StopCoroutine(fadeCoroutine);
            fadeCoroutine = StartCoroutine(AnimateFadeIn());
        }

        private static TrialSaveMetadata BuildDefaultMetadata(
            LeSoCoClip activeClip,
            bool isCoach,
            string initialTitle,
            string initialAthlete)
        {
            TrialSaveMetadata meta = null;
            if (activeClip != null && activeClip.metadata != null && activeClip.metadata.trialMetadata != null)
            {
                meta = activeClip.metadata.trialMetadata.Clone();
            }
            else
            {
                meta = new TrialSaveMetadata();
            }

            if (!string.IsNullOrWhiteSpace(initialAthlete) &&
                initialAthlete != "Athlete" &&
                initialAthlete != "Coach" &&
                (string.IsNullOrWhiteSpace(meta.participantPseudonym) || meta.participantPseudonym == "EXP01" || meta.participantPseudonym == "Coach"))
            {
                meta.participantPseudonym = initialAthlete.Trim();
            }
            else if (!string.IsNullOrWhiteSpace(sessionLastPerson))
            {
                meta.participantPseudonym = sessionLastPerson;
            }
            else if (string.IsNullOrWhiteSpace(meta.participantPseudonym) || meta.participantPseudonym == "EXP01")
            {
                meta.participantPseudonym = isCoach ? "Coach" : "Athlete";
            }

            if (string.IsNullOrWhiteSpace(meta.sessionId) || meta.sessionId == "S01")
            {
                meta.sessionId = DateTime.Now.ToString("yyyy-MM-dd");
            }
            if (string.IsNullOrWhiteSpace(meta.intendedZone) || meta.intendedZone == "UR")
            {
                meta.intendedZone = !string.IsNullOrWhiteSpace(sessionLastTarget) ? sessionLastTarget : "Top Right";
            }
            if (activeClip == null || activeClip.metadata == null || activeClip.metadata.trialMetadata == null)
            {
                meta.isPenaltyMode = sessionLastPenaltyMode;
            }
            if (string.IsNullOrWhiteSpace(meta.outcomeResult) ||
                meta.outcomeResult == "UL" || meta.outcomeResult == "UR" ||
                meta.outcomeResult == "LL" || meta.outcomeResult == "LR")
            {
                meta.outcomeResult = meta.isPenaltyMode ? "Goal" : "Pass";
            }
            if (string.IsNullOrWhiteSpace(meta.trialId) || meta.trialId == "T03")
            {
                meta.trialId = sessionTakeCounter.ToString("00");
            }
            if (string.IsNullOrWhiteSpace(meta.natVarBlock)) meta.natVarBlock = "NAT";
            if (string.IsNullOrWhiteSpace(meta.kickingFoot) || meta.kickingFoot == "R")
            {
                meta.kickingFoot = !string.IsNullOrWhiteSpace(sessionLastKickingFoot) ? sessionLastKickingFoot : "Right";
            }
            if (string.IsNullOrWhiteSpace(meta.venueSurface) && !string.IsNullOrWhiteSpace(sessionLastVenue))
            {
                meta.venueSurface = sessionLastVenue;
            }
            if (string.IsNullOrWhiteSpace(meta.weather) && !string.IsNullOrWhiteSpace(sessionLastWeather))
            {
                meta.weather = sessionLastWeather;
            }
            if (string.IsNullOrWhiteSpace(meta.operatorIds) && !string.IsNullOrWhiteSpace(sessionLastOperators))
            {
                meta.operatorIds = sessionLastOperators;
            }
            if (string.IsNullOrWhiteSpace(meta.metadataVersion)) meta.metadataVersion = "1.0";
            if (string.IsNullOrWhiteSpace(meta.rawBvhHash)) meta.rawBvhHash = GenerateTraceabilityCode(5);

            meta.trialName = meta.BuildFormattedTrialName(includeAdvanced: false, includeTarget: meta.isPenaltyMode);
            return meta;
        }

        private static readonly char[] TraceabilityAlphanumericList =
            "0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZ".ToCharArray();

        private static readonly System.Random TraceabilityRng = new System.Random();

        /// <summary>
        /// Generates a random alphanumeric code of the specified length from <see cref="TraceabilityAlphanumericList"/>.
        /// </summary>
        public static string GenerateTraceabilityCode(int length = 5)
        {
            char[] buffer = new char[length];
            for (int i = 0; i < length; i++)
            {
                buffer[i] = TraceabilityAlphanumericList[TraceabilityRng.Next(TraceabilityAlphanumericList.Length)];
            }
            return new string(buffer);
        }

        private void PopulateInputsFromMetadata(TrialSaveMetadata meta)
        {
            SetInputText(identityInput, meta.participantPseudonym);
            SetInputText(intendedZoneInput, meta.intendedZone);
            SetInputText(outcomeInput, meta.outcomeResult);
            SetInputText(actualZoneInput, meta.actualZoneCoordinates);
            SetInputText(failureCauseInput, meta.failureCause);
            SetInputText(takeInput, meta.trialId);

            SetInputText(expertiseInput, meta.expertiseCriterion);
            SetInputText(consentVersionInput, meta.consentVersion);
            SetInputText(sessionInput, meta.sessionId);
            SetInputText(venueSurfaceInput, meta.venueSurface);
            SetInputText(operatorIdsInput, meta.operatorIds);
            SetInputText(weatherInput, meta.weather);
            SetInputText(ballIdInput, meta.ballId);
            SetInputText(zoneInput, meta.natVarBlock);
            SetInputText(kickingFootInput, meta.kickingFoot);
            SetInputText(approachSideInput, meta.approachSide);
            SetInputText(startMarkerInput, meta.startMarkerCoordinates);
            SetInputText(eventsInput, meta.annotatorAndConfidence);
            SetInputText(captureInput, meta.sensorIdsLocations);
            SetInputText(qcInput, meta.qcSlippage);
            SetInputText(traceabilityInput, meta.rawBvhHash);

            string autoName = meta.BuildFormattedTrialName(isAdvancedExpanded, isPenaltyNamingMode);
            SetInputText(fileNameInput, autoName);
            UpdateOutcomeVisibility();
            UpdateTrialNamePreview(autoName);
        }

        private static void SetInputText(TMP_InputField field, string value)
        {
            if (field != null)
            {
                field.SetTextWithoutNotify(value ?? string.Empty);
            }
        }

        private void OnFileNameInputChanged(string value)
        {
            hasCustomFileName = !string.IsNullOrWhiteSpace(value);
            UpdateTrialNamePreview(string.IsNullOrWhiteSpace(value) ? CollectMetadataFromInputs().BuildFormattedTrialName(isAdvancedExpanded, isPenaltyNamingMode) : value.Trim());
        }

        private void OnAutoFileNameClicked()
        {
            hasCustomFileName = false;
            TrialSaveMetadata current = CollectMetadataFromInputs();
            string autoName = current.BuildFormattedTrialName(isAdvancedExpanded, isPenaltyNamingMode);
            SetInputText(fileNameInput, autoName);
            UpdateTrialNamePreview(autoName);
        }

        private void OnTrialNameComponentChanged(string _)
        {
            UpdateOutcomeVisibility();
            TrialSaveMetadata current = CollectMetadataFromInputs();
            if (!hasCustomFileName)
            {
                string autoName = current.BuildFormattedTrialName(isAdvancedExpanded, isPenaltyNamingMode);
                SetInputText(fileNameInput, autoName);
                UpdateTrialNamePreview(autoName);
            }
            else
            {
                UpdateTrialNamePreview(current.trialName);
            }
        }

        private void UpdateOutcomeVisibility()
        {
            if (actualZoneRow == null) return;
            if (!isPenaltyNamingMode)
            {
                actualZoneRow.SetActive(false);
                return;
            }
            string outcome = outcomeInput != null ? outcomeInput.text.Trim() : "Goal";
            bool isGoal = string.IsNullOrEmpty(outcome) || string.Equals(outcome, "Goal", StringComparison.OrdinalIgnoreCase);
            bool hasActualValue = actualZoneInput != null && !string.IsNullOrWhiteSpace(actualZoneInput.text);
            actualZoneRow.SetActive(!isGoal || hasActualValue);
        }

        private void UpdateTrialNamePreview(string formattedName)
        {
            if (trialNamePreviewText == null) return;

            trialNamePreviewText.text = $"<color=#38BDF8><b>{formattedName}.lsc</b></color>";
            trialNamePreviewText.ForceMeshUpdate();

            if (previewViewportRect != null)
            {
                RectTransform textRect = trialNamePreviewText.rectTransform;
                float viewportWidth = previewViewportRect.rect.width;
                if (viewportWidth <= 0f) viewportWidth = 420f;

                float preferredWidth = trialNamePreviewText.preferredWidth;
                textRect.anchorMin = new Vector2(0f, 0f);
                textRect.anchorMax = new Vector2(0f, 1f);
                textRect.pivot = new Vector2(0f, 0.5f);
                textRect.sizeDelta = new Vector2(Mathf.Max(viewportWidth, preferredWidth + 4f), 0f);

                if (previewScrollRect != null)
                {
                    Canvas.ForceUpdateCanvases();
                    previewScrollRect.horizontalNormalizedPosition = preferredWidth > viewportWidth ? 1f : 0f;
                }
            }
        }

        private TrialSaveMetadata CollectMetadataFromInputs()
        {
            TrialSaveMetadata meta = new TrialSaveMetadata
            {
                participantPseudonym = GetInputText(identityInput, "Coach"),
                intendedZone = GetInputText(intendedZoneInput, "Top Right"),
                outcomeResult = GetInputText(outcomeInput, "Goal"),
                actualZoneCoordinates = GetInputText(actualZoneInput, string.Empty),
                failureCause = GetInputText(failureCauseInput, string.Empty),
                trialId = GetInputText(takeInput, sessionTakeCounter.ToString("00")),

                expertiseCriterion = GetInputText(expertiseInput, string.Empty),
                consentVersion = GetInputText(consentVersionInput, string.Empty),
                sessionId = GetInputText(sessionInput, DateTime.Now.ToString("yyyy-MM-dd")),
                venueSurface = GetInputText(venueSurfaceInput, string.Empty),
                operatorIds = GetInputText(operatorIdsInput, string.Empty),
                weather = GetInputText(weatherInput, string.Empty),
                ballId = GetInputText(ballIdInput, string.Empty),
                natVarBlock = GetInputText(zoneInput, "NAT"),
                kickingFoot = GetInputText(kickingFootInput, "Right"),
                approachSide = GetInputText(approachSideInput, string.Empty),
                startMarkerCoordinates = GetInputText(startMarkerInput, string.Empty),
                annotatorAndConfidence = GetInputText(eventsInput, string.Empty),
                sensorIdsLocations = GetInputText(captureInput, string.Empty),
                qcSlippage = GetInputText(qcInput, string.Empty),
                rawBvhHash = GetInputText(traceabilityInput, GenerateTraceabilityCode(5)),
                isPenaltyMode = isPenaltyNamingMode
            };

            string autoName = meta.BuildFormattedTrialName(isAdvancedExpanded, isPenaltyNamingMode);
            if (hasCustomFileName && fileNameInput != null && !string.IsNullOrWhiteSpace(fileNameInput.text))
            {
                string custom = fileNameInput.text.Trim();
                if (custom.EndsWith(".lsc", StringComparison.OrdinalIgnoreCase))
                {
                    custom = custom.Substring(0, custom.Length - 4);
                }
                meta.trialName = custom;
            }
            else
            {
                meta.trialName = autoName;
            }
            return meta;
        }

        private static string GetInputText(TMP_InputField field, string fallback)
        {
            if (field == null || string.IsNullOrWhiteSpace(field.text))
            {
                return fallback;
            }
            return field.text.Trim();
        }

        private IEnumerator AnimateFadeIn()
        {
            if (overlayCanvasGroup == null) yield break;
            overlayCanvasGroup.alpha = 0f;
            float duration = 0.15f;
            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                overlayCanvasGroup.alpha = Mathf.Clamp01(elapsed / duration);
                yield return null;
            }
            overlayCanvasGroup.alpha = 1f;
        }

        public void HideImmediate()
        {
            if (fadeCoroutine != null)
            {
                StopCoroutine(fadeCoroutine);
                fadeCoroutine = null;
            }
            if (overlayRoot != null)
            {
                overlayRoot.SetActive(false);
            }
            SetTutorialVisible(false);
            CloseAllComboDropdowns(immediate: true);
        }

        private void OnTutorialClicked()
        {
            SetTutorialVisible(!IsTutorialOpen);
        }

        public void SetTutorialVisible(bool visible)
        {
            if (tutorialOverlay == null) return;
            tutorialOverlay.SetActive(visible);
            if (visible)
            {
                tutorialOverlay.transform.SetAsLastSibling();
            }
        }

        private void OnOkClicked()
        {
            TrialSaveMetadata collected = CollectMetadataFromInputs();
            if (identityCombo != null && identityInput != null && !string.IsNullOrWhiteSpace(identityInput.text))
            {
                identityCombo.SaveToHistory(identityInput.text.Trim());
            }
            if (failureCauseCombo != null && failureCauseInput != null && !string.IsNullOrWhiteSpace(failureCauseInput.text))
            {
                failureCauseCombo.SaveToHistory(failureCauseInput.text.Trim());
            }

            // Persist sticky session defaults & auto-increment take counter for the next attempt
            sessionLastPerson = collected.participantPseudonym;
            sessionLastTarget = collected.intendedZone;
            sessionLastKickingFoot = collected.kickingFoot;
            sessionLastVenue = collected.venueSurface;
            sessionLastWeather = collected.weather;
            sessionLastOperators = collected.operatorIds;
            sessionLastPenaltyMode = collected.isPenaltyMode;

            if (int.TryParse(collected.trialId, out int parsedTake) && parsedTake >= 1)
            {
                sessionTakeCounter = parsedTake + 1;
            }
            else
            {
                sessionTakeCounter++;
            }

            var cb = onConfirmCallback;
            HideImmediate();
            cb?.Invoke(collected);
        }

        private void OnCancelClicked()
        {
            var cb = onCancelCallback;
            HideImmediate();
            cb?.Invoke();
        }

        private void EnsureUIBuilt(Canvas rootCanvas)
        {
            if (overlayRoot != null) return;

            TMP_FontAsset font = ResolveSceneFont(rootCanvas);
            cachedFont = font;

            RectTransform hostRect = gameObject.GetComponent<RectTransform>();
            if (hostRect == null) hostRect = gameObject.AddComponent<RectTransform>();
            StretchFull(hostRect);

            // 1. Fullscreen Backdrop Scrim
            overlayRoot = new GameObject("MotionSaveInfo_Overlay", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(CanvasGroup));
            overlayRoot.transform.SetParent(transform, false);
            StretchFull(overlayRoot.GetComponent<RectTransform>());

            Image scrimImg = overlayRoot.GetComponent<Image>();
            scrimImg.color = new Color(0.02f, 0.04f, 0.08f, 0.72f);
            scrimImg.raycastTarget = true;

            overlayCanvasGroup = overlayRoot.GetComponent<CanvasGroup>();
            overlayCanvasGroup.interactable = true;
            overlayCanvasGroup.blocksRaycasts = true;

            // 2. Centered Compact Dialog Box (Picture 1 layout in LeSoCo Dark UI Theme)
            GameObject dialogGO = new GameObject("Dialog_Window", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            dialogGO.transform.SetParent(overlayRoot.transform, false);
            RectTransform dialogRect = dialogGO.GetComponent<RectTransform>();
            dialogRect.anchorMin = new Vector2(0.5f, 0.5f);
            dialogRect.anchorMax = new Vector2(0.5f, 0.5f);
            dialogRect.pivot = new Vector2(0.5f, 0.5f);
            dialogRect.anchoredPosition = Vector2.zero;
            dialogRect.sizeDelta = new Vector2(560f, 590f);
            Image dialogImg = dialogGO.GetComponent<Image>();

            ModernUITheme.ApplyAppleGlassCard(dialogGO, ModernUITheme.PanelBg, ModernUITheme.PanelBorder, addShadow: true);

            // 3. Header Section
            var headerTitle = CreateTMP(
                "Header_Title",
                "Save Motion Clip",
                dialogGO.transform,
                font,
                19f,
                FontStyles.Bold,
                ModernUITheme.TextPrimary,
                TextAlignmentOptions.Left);
            RectTransform hTitleRect = headerTitle.GetComponent<RectTransform>();
            hTitleRect.anchorMin = new Vector2(0f, 1f);
            hTitleRect.anchorMax = new Vector2(1f, 1f);
            hTitleRect.pivot = new Vector2(0.5f, 1f);
            hTitleRect.offsetMin = new Vector2(28f, -52f);
            hTitleRect.offsetMax = new Vector2(-28f, -22f);

            var instructionTmp = CreateTMP(
                "Instruction_Label",
                "Log the kick outcome & cause, or edit the file name directly:",
                dialogGO.transform,
                font,
                14f,
                FontStyles.Normal,
                ModernUITheme.TextSecondary,
                TextAlignmentOptions.Left);
            RectTransform instRect = instructionTmp.GetComponent<RectTransform>();
            instRect.anchorMin = new Vector2(0f, 1f);
            instRect.anchorMax = new Vector2(1f, 1f);
            instRect.pivot = new Vector2(0.5f, 1f);
            instRect.offsetMin = new Vector2(28f, -76f);
            instRect.offsetMax = new Vector2(-28f, -54f);

            // Live Filename Preview single-line clipped row (scrolls left as name grows)
            GameObject previewRowGO = new GameObject("SavesAs_Row", typeof(RectTransform));
            previewRowGO.transform.SetParent(dialogGO.transform, false);
            RectTransform previewRect = previewRowGO.GetComponent<RectTransform>();
            previewRect.anchorMin = new Vector2(0f, 1f);
            previewRect.anchorMax = new Vector2(1f, 1f);
            previewRect.pivot = new Vector2(0.5f, 1f);
            previewRect.offsetMin = new Vector2(28f, -104f);
            previewRect.offsetMax = new Vector2(-28f, -78f);

            var savesAsPrefix = CreateTMP(
                "SavesAs_Prefix",
                "<color=#94A3B8>Saves as:</color>",
                previewRowGO.transform,
                font,
                13.5f,
                FontStyles.Normal,
                ModernUITheme.TextSecondary,
                TextAlignmentOptions.MidlineLeft);
            RectTransform prefixRect = savesAsPrefix.GetComponent<RectTransform>();
            prefixRect.anchorMin = new Vector2(0f, 0f);
            prefixRect.anchorMax = new Vector2(0f, 1f);
            prefixRect.pivot = new Vector2(0f, 0.5f);
            prefixRect.offsetMin = Vector2.zero;
            prefixRect.offsetMax = new Vector2(68f, 0f);

            GameObject previewVpGO = new GameObject("Preview_Viewport", typeof(RectTransform), typeof(Image), typeof(ScrollRect), typeof(RectMask2D));
            previewVpGO.transform.SetParent(previewRowGO.transform, false);
            Image vpImg = previewVpGO.GetComponent<Image>();
            vpImg.color = Color.clear;
            vpImg.raycastTarget = true;

            previewViewportRect = previewVpGO.GetComponent<RectTransform>();
            previewViewportRect.anchorMin = new Vector2(0f, 0f);
            previewViewportRect.anchorMax = new Vector2(1f, 1f);
            previewViewportRect.offsetMin = new Vector2(72f, 0f);
            previewViewportRect.offsetMax = Vector2.zero;

            trialNamePreviewText = CreateTMP(
                "TrialName_Preview",
                "<color=#38BDF8><b>2026-12-09_Coach_Pass_01.lsc</b></color>",
                previewVpGO.transform,
                font,
                13.5f,
                FontStyles.Normal,
                ModernUITheme.TextPrimary,
                TextAlignmentOptions.MidlineLeft);
            trialNamePreviewText.enableWordWrapping = false;
            trialNamePreviewText.overflowMode = TextOverflowModes.Overflow;
            RectTransform textRect = trialNamePreviewText.GetComponent<RectTransform>();
            textRect.anchorMin = new Vector2(0f, 0f);
            textRect.anchorMax = new Vector2(0f, 1f);
            textRect.pivot = new Vector2(0f, 0.5f);
            textRect.anchoredPosition = Vector2.zero;

            previewScrollRect = previewVpGO.GetComponent<ScrollRect>();
            previewScrollRect.viewport = previewViewportRect;
            previewScrollRect.content = textRect;
            previewScrollRect.horizontal = true;
            previewScrollRect.vertical = false;
            previewScrollRect.movementType = ScrollRect.MovementType.Clamped;
            previewScrollRect.scrollSensitivity = 24f;

            // 4. Apple-style Segmented Pill Tabs: Simple Kick | Penalty
            GameObject segTrackGO = new GameObject("Naming_Segmented_Track", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(HorizontalLayoutGroup));
            segTrackGO.transform.SetParent(dialogGO.transform, false);
            RectTransform segTrackRect = segTrackGO.GetComponent<RectTransform>();
            segTrackRect.anchorMin = new Vector2(0f, 1f);
            segTrackRect.anchorMax = new Vector2(1f, 1f);
            segTrackRect.pivot = new Vector2(0.5f, 1f);
            segTrackRect.offsetMin = new Vector2(28f, -148f);
            segTrackRect.offsetMax = new Vector2(-28f, -112f);
            ModernUITheme.ApplyApplePill(segTrackGO, ModernUITheme.ApplePillTrack, ModernUITheme.AppleDivider);

            HorizontalLayoutGroup segHlg = segTrackGO.GetComponent<HorizontalLayoutGroup>();
            segHlg.padding = new RectOffset(4, 4, 4, 4);
            segHlg.spacing = 4f;
            segHlg.childControlWidth = true;
            segHlg.childControlHeight = true;
            segHlg.childForceExpandWidth = true;
            segHlg.childForceExpandHeight = true;

            simpleKickTabButton = CreateSegmentedTabPill("SimpleKick_Tab_Btn", "Simple Kick", segTrackGO.transform, font, out simpleKickTabBg, out simpleKickTabText, () => SetNamingMode(false));
            penaltyTabButton = CreateSegmentedTabPill("Penalty_Tab_Btn", "Penalty", segTrackGO.transform, font, out penaltyTabBg, out penaltyTabText, () => SetNamingMode(true));

            // 5. Scrollable Form Container
            GameObject scrollGO = new GameObject("Form_ScrollView", typeof(RectTransform), typeof(Image), typeof(ScrollRect), typeof(RectMask2D));
            scrollGO.transform.SetParent(dialogGO.transform, false);
            Image scrollBgImg = scrollGO.GetComponent<Image>();
            scrollBgImg.color = new Color(0f, 0f, 0f, 0f);
            scrollBgImg.raycastTarget = true;

            RectTransform scrollRectTransform = scrollGO.GetComponent<RectTransform>();
            scrollRectTransform.anchorMin = new Vector2(0f, 0f);
            scrollRectTransform.anchorMax = new Vector2(1f, 1f);
            scrollRectTransform.offsetMin = new Vector2(28f, 76f);
            scrollRectTransform.offsetMax = new Vector2(-20f, -158f);

            GameObject formContainerGO = new GameObject("Form_Container", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
            formContainerGO.transform.SetParent(scrollGO.transform, false);
            RectTransform formRect = formContainerGO.GetComponent<RectTransform>();
            formRect.anchorMin = new Vector2(0f, 1f);
            formRect.anchorMax = new Vector2(1f, 1f);
            formRect.pivot = new Vector2(0.5f, 1f);
            formRect.anchoredPosition = Vector2.zero;
            formRect.sizeDelta = new Vector2(-14f, 0f);

            // Floating macOS-style capsule scrollbar on the right edge (no visible track)
            GameObject scrollbarGO = new GameObject("Form_Scrollbar", typeof(RectTransform), typeof(Image), typeof(Scrollbar));
            scrollbarGO.transform.SetParent(dialogGO.transform, false);
            RectTransform sbRect = scrollbarGO.GetComponent<RectTransform>();
            sbRect.anchorMin = new Vector2(1f, 0f);
            sbRect.anchorMax = new Vector2(1f, 1f);
            sbRect.pivot = new Vector2(1f, 0.5f);
            sbRect.offsetMin = new Vector2(-18f, 80f);
            sbRect.offsetMax = new Vector2(-10f, -154f);

            Image sbTrackImg = scrollbarGO.GetComponent<Image>();
            sbTrackImg.color = Color.clear;

            GameObject slidingAreaGO = new GameObject("Sliding Area", typeof(RectTransform));
            slidingAreaGO.transform.SetParent(scrollbarGO.transform, false);
            StretchFull(slidingAreaGO.GetComponent<RectTransform>());

            GameObject handleGO = new GameObject("Handle", typeof(RectTransform), typeof(Image));
            handleGO.transform.SetParent(slidingAreaGO.transform, false);
            RectTransform handleRect = handleGO.GetComponent<RectTransform>();
            StretchFull(handleRect);
            Image handleImg = handleGO.GetComponent<Image>();
            handleImg.sprite = ModernUITheme.GetVectorCapsuleSprite();
            handleImg.type = Image.Type.Sliced;
            handleImg.pixelsPerUnitMultiplier = 8f;
            handleImg.color = Color.white;

            Scrollbar scrollbar = scrollbarGO.GetComponent<Scrollbar>();
            scrollbar.direction = Scrollbar.Direction.BottomToTop;
            scrollbar.handleRect = handleRect;
            scrollbar.targetGraphic = handleImg;
            ColorBlock sbColors = scrollbar.colors;
            sbColors.normalColor = new Color(1f, 1f, 1f, 0.72f);
            sbColors.highlightedColor = new Color(1f, 1f, 1f, 0.88f);
            sbColors.pressedColor = Color.white;
            sbColors.colorMultiplier = 1f;
            scrollbar.colors = sbColors;

            ScrollRect scrollRect = scrollGO.GetComponent<ScrollRect>();
            formScrollRect = scrollRect;
            scrollRect.viewport = scrollRectTransform;
            scrollRect.content = formRect;
            scrollRect.verticalScrollbar = scrollbar;
            scrollRect.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.Permanent;
            scrollRect.horizontal = false;
            scrollRect.vertical = true;
            scrollRect.movementType = ScrollRect.MovementType.Clamped;
            scrollRect.scrollSensitivity = 48f;

            ContentSizeFitter csf = formContainerGO.GetComponent<ContentSizeFitter>();
            csf.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            VerticalLayoutGroup vlg = formContainerGO.GetComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(0, 8, 2, 8);
            vlg.spacing = 8f;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            // Quick Coaching Save Section (always visible)
            CreateGroupHeader(formContainerGO.transform, font, "Quick Coaching Save");
            fileNameInput = CreateFileNameRow(formContainerGO.transform, font);

            identityCombo = CreateHistoryComboRow(formContainerGO.transform, dialogGO.transform, font, "Person:", "Coach / Athlete name", "LeSoCo_SavedIdentities", "No saved names yet", OnTrialNameComponentChanged);
            identityInput = identityCombo.inputField;

            intendedZoneCombo = CreateHistoryComboRow(
                formContainerGO.transform, dialogGO.transform, font,
                "Intended Target:", "Top Right / Top Left / Center...",
                null, "No options", OnTrialNameComponentChanged,
                fixedOptions: new[] { "Top Right", "Top Left", "Center", "Bottom Right", "Bottom Left", "Low Right", "Low Left" });
            intendedZoneInput = intendedZoneCombo.inputField;
            intendedZoneRow = intendedZoneInput.transform.parent.gameObject;

            outcomeCombo = CreateHistoryComboRow(
                formContainerGO.transform, dialogGO.transform, font,
                "Motion:", "Pass / Shot / Cross / Dribble...",
                null, "No options", OnTrialNameComponentChanged,
                fixedOptions: SimpleMotionOptions);
            outcomeInput = outcomeCombo.inputField;
            outcomeLabel = outcomeInput.transform.parent.Find("Field_Label")?.GetComponent<TextMeshProUGUI>();

            actualZoneCombo = CreateHistoryComboRow(
                formContainerGO.transform, dialogGO.transform, font,
                "Landed Instead:", "Where it went (e.g. High / Over, Wide Left)",
                null, "No options", OnTrialNameComponentChanged,
                fixedOptions: new[] { "High / Over", "Wide Left", "Wide Right", "Top Left", "Top Right", "Center", "Bottom Left", "Bottom Right", "Short / Ground" });
            actualZoneInput = actualZoneCombo.inputField;
            actualZoneRow = actualZoneInput.transform.parent.gameObject;

            failureCauseCombo = CreateHistoryComboRow(
                formContainerGO.transform, dialogGO.transform, font,
                "What Caused It:", "e.g. Leaned back, Plant foot too far...",
                "LeSoCo_SavedFailureCauses", "No saved causes yet", OnTrialNameComponentChanged,
                fixedOptions: new[] { "Leaned back", "Plant foot too far", "Plant foot too close", "Early hip rotation", "Locked ankle / toe poke", "Rushed approach", "Off balance", "Good form" });
            failureCauseInput = failureCauseCombo.inputField;
            failureCauseRow = failureCauseInput.transform.parent.gameObject;

            takeInput = CreateFormRow(formContainerGO.transform, font, "Take #:", "01", OnTrialNameComponentChanged);

            // Collapsible Advanced / Research Metadata Toggle
            CreateAdvancedToggleRow(formContainerGO.transform, font);

            advancedContainer = new GameObject("Advanced_Metadata_Container", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
            advancedContainer.transform.SetParent(formContainerGO.transform, false);
            VerticalLayoutGroup advVlg = advancedContainer.GetComponent<VerticalLayoutGroup>();
            advVlg.spacing = 8f;
            advVlg.childControlWidth = true;
            advVlg.childControlHeight = true;
            advVlg.childForceExpandWidth = true;
            advVlg.childForceExpandHeight = false;
            ContentSizeFitter advCsf = advancedContainer.GetComponent<ContentSizeFitter>();
            advCsf.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            advCsf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            // Identity (Advanced)
            CreateGroupHeader(advancedContainer.transform, font, "Identity (Optional)");
            expertiseCombo      = CreateHistoryComboRow(advancedContainer.transform, dialogGO.transform, font, "Expertise:", "Coach / Trainee", null, "No options", OnTrialNameComponentChanged, fixedOptions: new[] { "Coach", "Trainee" });
            expertiseInput      = expertiseCombo.inputField;
            consentVersionInput = CreateFormRow(advancedContainer.transform, font, "Consent Ver.:", "e.g. v1.0", OnTrialNameComponentChanged);

            // Session section
            CreateGroupHeader(advancedContainer.transform, font, "Session");
            sessionInput      = CreateFormRow(advancedContainer.transform, font, "Date / Session:", DateTime.Now.ToString("yyyy-MM-dd"), OnTrialNameComponentChanged);
            venueSurfaceCombo = CreateHistoryComboRow(advancedContainer.transform, dialogGO.transform, font, "Venue / Surface:", "Natural Grass / Turf / Indoor", null, "No options", OnTrialNameComponentChanged, fixedOptions: new[] { "Natural Grass", "Artificial Turf", "Hybrid Turf", "Indoor Court", "Lab / Studio" });
            venueSurfaceInput = venueSurfaceCombo.inputField;
            operatorIdsInput  = CreateFormRow(advancedContainer.transform, font, "Operator IDs:", "e.g. OP01, OP02", OnTrialNameComponentChanged);
            weatherCombo      = CreateHistoryComboRow(advancedContainer.transform, dialogGO.transform, font, "Weather:", "Sunny / Cloudy / Rainy / Indoor", null, "No options", OnTrialNameComponentChanged, fixedOptions: new[] { "Sunny", "Cloudy", "Rainy", "Windy", "Indoor" });
            weatherInput      = weatherCombo.inputField;
            ballIdInput       = CreateFormRow(advancedContainer.transform, font, "Ball ID:", "e.g. BALL_01", OnTrialNameComponentChanged);

            // Zone section
            CreateGroupHeader(advancedContainer.transform, font, "Block");
            zoneCombo         = CreateHistoryComboRow(advancedContainer.transform, dialogGO.transform, font, "Block:", "NAT / VAR", null, "No options", OnTrialNameComponentChanged, fixedOptions: new[] { "NAT", "VAR" });
            zoneInput         = zoneCombo.inputField;

            // Context section
            CreateGroupHeader(advancedContainer.transform, font, "Context");
            kickingFootCombo  = CreateHistoryComboRow(advancedContainer.transform, dialogGO.transform, font, "Kicking Foot:", "Left / Right", null, "No options", OnTrialNameComponentChanged, fixedOptions: new[] { "Left", "Right" });
            kickingFootInput  = kickingFootCombo.inputField;
            approachSideCombo = CreateHistoryComboRow(advancedContainer.transform, dialogGO.transform, font, "Approach Side:", "Left / Right", null, "No options", OnTrialNameComponentChanged, fixedOptions: new[] { "Left", "Right" });
            approachSideInput = approachSideCombo.inputField;
            startMarkerInput  = CreateFormRow(advancedContainer.transform, font, "Start Marker:", "Coordinates (x, y)", OnTrialNameComponentChanged);

            // Events section
            CreateGroupHeader(advancedContainer.transform, font, "Events");
            eventsInput       = CreateFormRow(advancedContainer.transform, font, "Events:", "Run-up, prep, contact, kick-end, follow-through", OnTrialNameComponentChanged);

            // Capture section
            CreateGroupHeader(advancedContainer.transform, font, "Capture");
            captureInput      = CreateFormRow(advancedContainer.transform, font, "Capture:", "12 sensor IDs, receiver, firmware, cal.", OnTrialNameComponentChanged);

            // QC section
            CreateGroupHeader(advancedContainer.transform, font, "QC");
            qcCombo           = CreateHistoryComboRow(advancedContainer.transform, dialogGO.transform, font, "QC:", "Pass / Slippage / Drift / Sync", null, "No options", OnTrialNameComponentChanged, fixedOptions: new[] { "Pass", "Slippage", "Drift", "Disconnect", "Dropped-frame", "Sync", "Retake / Exclusion" });
            qcInput           = qcCombo.inputField;

            // Traceability section
            CreateGroupHeader(advancedContainer.transform, font, "Traceability");
            traceabilityInput = CreateFormRow(advancedContainer.transform, font, "Traceability:", "BVH hash, video hash, version, commit", OnTrialNameComponentChanged);

            SetAdvancedExpanded(false);

            // 6. Bottom Buttons Row: right-aligned Cancel and Save/OK (Picture 1 style)
            GameObject buttonRowGO = new GameObject("Bottom_Buttons_Row", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            buttonRowGO.transform.SetParent(dialogGO.transform, false);
            RectTransform btnRowRect = buttonRowGO.GetComponent<RectTransform>();
            btnRowRect.anchorMin = new Vector2(0f, 0f);
            btnRowRect.anchorMax = new Vector2(1f, 0f);
            btnRowRect.pivot = new Vector2(0.5f, 0f);
            btnRowRect.offsetMin = new Vector2(28f, 20f);
            btnRowRect.offsetMax = new Vector2(-28f, 56f);

            HorizontalLayoutGroup btnHlg = buttonRowGO.GetComponent<HorizontalLayoutGroup>();
            btnHlg.spacing = 12f;
            btnHlg.childAlignment = TextAnchor.MiddleLeft;
            btnHlg.childControlWidth = true;
            btnHlg.childControlHeight = true;
            btnHlg.childForceExpandWidth = false;
            btnHlg.childForceExpandHeight = true;

            tutorialButton = CreateDialogButton(
                "Tutorial_Btn",
                "Help",
                buttonRowGO.transform,
                font,
                ModernUITheme.BtnSlateDark,
                ModernUITheme.BtnSlateBorder,
                OnTutorialClicked,
                preferredWidth: 96f);
            TooltipTrigger.SetTooltip(tutorialButton, "<b>Trial Naming Tutorial</b>\nView what each trial field means and how the file name is formatted.");

            GameObject spacerGO = new GameObject("Spacer", typeof(RectTransform), typeof(LayoutElement));
            spacerGO.transform.SetParent(buttonRowGO.transform, false);
            spacerGO.GetComponent<LayoutElement>().flexibleWidth = 1f;

            cancelButton = CreateDialogButton(
                "Cancel_Button",
                "Cancel",
                buttonRowGO.transform,
                font,
                ModernUITheme.BtnSlateDark,
                ModernUITheme.BtnSlateBorder,
                OnCancelClicked,
                preferredWidth: 100f);

            okButton = CreateDialogButton(
                "OK_Button",
                "Save",
                buttonRowGO.transform,
                font,
                ModernUITheme.BtnSave,
                new Color(0.25f, 0.55f, 0.98f, 0.85f),
                OnOkClicked,
                preferredWidth: 100f);

            BuildTutorialOverlay(font);

            overlayRoot.SetActive(false);
        }

        private void BuildTutorialOverlay(TMP_FontAsset font)
        {
            if (overlayRoot == null || tutorialOverlay != null) return;

            tutorialOverlay = new GameObject("TrialName_Tutorial_Overlay", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
            tutorialOverlay.transform.SetParent(overlayRoot.transform, false);
            StretchFull(tutorialOverlay.GetComponent<RectTransform>());

            Image backdropImg = tutorialOverlay.GetComponent<Image>();
            backdropImg.color = new Color(0.02f, 0.04f, 0.08f, 0.82f);
            backdropImg.raycastTarget = true;

            Button backdropBtn = tutorialOverlay.GetComponent<Button>();
            backdropBtn.transition = Selectable.Transition.None;
            backdropBtn.onClick.AddListener(() => SetTutorialVisible(false));

            // Centered Tutorial Card (matches main dialog's macOS-style rounded card)
            GameObject cardGO = new GameObject("Tutorial_Window", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            cardGO.transform.SetParent(tutorialOverlay.transform, false);
            RectTransform cardRect = cardGO.GetComponent<RectTransform>();
            cardRect.anchorMin = new Vector2(0.5f, 0.5f);
            cardRect.anchorMax = new Vector2(0.5f, 0.5f);
            cardRect.pivot = new Vector2(0.5f, 0.5f);
            cardRect.anchoredPosition = Vector2.zero;
            cardRect.sizeDelta = new Vector2(780f, 640f);
            Image cardImg = cardGO.GetComponent<Image>();
            cardImg.raycastTarget = true;

            ModernUITheme.ApplyAppleGlassCard(cardGO, ModernUITheme.PanelBg, ModernUITheme.PanelBorder, addShadow: true);

            // Clean Header Section (no heavy title bar, matches main dialog)
            var titleTmp = CreateTMP(
                "Header_Title",
                "Trial Name Format Guide",
                cardGO.transform,
                font,
                19f,
                FontStyles.Bold,
                ModernUITheme.TextPrimary,
                TextAlignmentOptions.Left);
            RectTransform titleRect = titleTmp.GetComponent<RectTransform>();
            titleRect.anchorMin = new Vector2(0f, 1f);
            titleRect.anchorMax = new Vector2(1f, 1f);
            titleRect.pivot = new Vector2(0.5f, 1f);
            titleRect.offsetMin = new Vector2(28f, -52f);
            titleRect.offsetMax = new Vector2(-28f, -22f);

            var subTmp = CreateTMP(
                "Subtitle_Label",
                "Each segment of the Trial Name is built from these fields:",
                cardGO.transform,
                font,
                14.5f,
                FontStyles.Normal,
                ModernUITheme.TextSecondary,
                TextAlignmentOptions.Left);
            RectTransform subRect = subTmp.GetComponent<RectTransform>();
            subRect.anchorMin = new Vector2(0f, 1f);
            subRect.anchorMax = new Vector2(1f, 1f);
            subRect.pivot = new Vector2(0.5f, 1f);
            subRect.offsetMin = new Vector2(28f, -76f);
            subRect.offsetMax = new Vector2(-28f, -54f);

            // Content Body
            GameObject bodyGO = new GameObject("Tutorial_Body", typeof(RectTransform), typeof(VerticalLayoutGroup));
            bodyGO.transform.SetParent(cardGO.transform, false);
            RectTransform bodyRect = bodyGO.GetComponent<RectTransform>();
            bodyRect.anchorMin = Vector2.zero;
            bodyRect.anchorMax = Vector2.one;
            bodyRect.offsetMin = new Vector2(28f, 76f);
            bodyRect.offsetMax = new Vector2(-28f, -88f);

            VerticalLayoutGroup bodyVlg = bodyGO.GetComponent<VerticalLayoutGroup>();
            bodyVlg.spacing = 10f;
            bodyVlg.childControlWidth = true;
            bodyVlg.childControlHeight = true;
            bodyVlg.childForceExpandWidth = true;
            bodyVlg.childForceExpandHeight = false;

            // Format Summary Box (rounded card)
            GameObject summaryGO = new GameObject("Format_Summary_Card", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(LayoutElement));
            summaryGO.transform.SetParent(bodyGO.transform, false);
            LayoutElement sumLE = summaryGO.GetComponent<LayoutElement>();
            sumLE.minHeight = 66f;
            sumLE.preferredHeight = 66f;
            Image sumImg = summaryGO.GetComponent<Image>();
            sumImg.sprite = ModernUITheme.GetVectorCardSprite();
            sumImg.type = Image.Type.Sliced;
            sumImg.pixelsPerUnitMultiplier = 0.7f;
            sumImg.color = ModernUITheme.InputBg;

            var sumTmp = CreateTMP(
                "Summary_Text",
                "<color=#94A3B8>Pattern:</color>  <color=#38BDF8><b>{Date}_{Person}_Target-{Target}_{Outcome}_{Take}</b></color>\n" +
                "<color=#94A3B8>Example:</color>  <color=#E2E8F0><b>2026-12-09_Alex_Target-TopRight_Miss-HighOver_02</b></color>",
                summaryGO.transform,
                font,
                14.5f,
                FontStyles.Normal,
                ModernUITheme.TextPrimary,
                TextAlignmentOptions.MidlineLeft);
            sumTmp.enableWordWrapping = true;
            RectTransform sumTextRect = sumTmp.GetComponent<RectTransform>();
            sumTextRect.anchorMin = Vector2.zero;
            sumTextRect.anchorMax = Vector2.one;
            sumTextRect.offsetMin = new Vector2(14f, 6f);
            sumTextRect.offsetMax = new Vector2(-14f, -6f);

            // Coaching Field Explanations
            CreateTutorialRow(bodyGO.transform, font, "File Name", "Editable", "Auto-generated in plain English, or type any custom name.");
            CreateTutorialRow(bodyGO.transform, font, "Person", "Coach / Alex", "Who performed the kick; remembered between takes.");
            CreateTutorialRow(bodyGO.transform, font, "Intended Target", "Top Right", "Where the kicker aimed (Top/Bottom Left/Right, Center).");
            CreateTutorialRow(bodyGO.transform, font, "Outcome", "Goal / Miss", "Whether the kick succeeded or failed (Goal, Miss, Saved, Hit Post).");
            CreateTutorialRow(bodyGO.transform, font, "Landed Instead", "High / Over", "Shown when Outcome isn't Goal—logs where the ball actually went.");
            CreateTutorialRow(bodyGO.transform, font, "What Caused It", "Note", "Coach note on why it missed/succeeded; saved inside the .lsc file.");
            CreateTutorialRow(bodyGO.transform, font, "Take #", "01, 02...", "Auto-increments after each save so takes stay in order.");

            // Helpful tip line
            GameObject tipGO = new GameObject("Tip_Row", typeof(RectTransform), typeof(LayoutElement));
            tipGO.transform.SetParent(bodyGO.transform, false);
            LayoutElement tipLE = tipGO.GetComponent<LayoutElement>();
            tipLE.minHeight = 32f;
            tipLE.preferredHeight = 32f;
            var tipTmp = CreateTMP(
                "Tip_Text",
                "<color=#94A3B8><i>Tip: Blank fields use their default values. The blue Trial Name preview updates live as you type.</i></color>",
                tipGO.transform,
                font,
                13.5f,
                FontStyles.Normal,
                ModernUITheme.TextSecondary,
                TextAlignmentOptions.MidlineLeft);
            tipTmp.enableWordWrapping = true;
            StretchFull(tipTmp.GetComponent<RectTransform>());

            // Bottom Got It button (right-aligned, matching main dialog's Save button)
            GameObject footerGO = new GameObject("Tutorial_Footer", typeof(RectTransform));
            footerGO.transform.SetParent(cardGO.transform, false);
            RectTransform footerRect = footerGO.GetComponent<RectTransform>();
            footerRect.anchorMin = new Vector2(1f, 0f);
            footerRect.anchorMax = new Vector2(1f, 0f);
            footerRect.pivot = new Vector2(1f, 0f);
            footerRect.anchoredPosition = new Vector2(-28f, 20f);
            footerRect.sizeDelta = new Vector2(100f, 36f);

            Button gotItBtn = CreateDialogButton(
                "GotIt_Button",
                "Got It",
                footerGO.transform,
                font,
                ModernUITheme.BtnSave,
                new Color(0.25f, 0.55f, 0.98f, 0.85f),
                () => SetTutorialVisible(false),
                preferredWidth: 100f);
            StretchFull(gotItBtn.GetComponent<RectTransform>());

            tutorialOverlay.SetActive(false);
        }

        private static void CreateTutorialRow(
            Transform parent,
            TMP_FontAsset font,
            string fieldName,
            string exampleCode,
            string description)
        {
            GameObject rowGO = new GameObject($"TutRow_{fieldName}", typeof(RectTransform), typeof(LayoutElement));
            rowGO.transform.SetParent(parent, false);
            LayoutElement rowLE = rowGO.GetComponent<LayoutElement>();
            rowLE.minHeight = 46f;
            rowLE.preferredHeight = 46f;

            var labelTmp = CreateTMP(
                "Label",
                $"<b>{fieldName}</b> <color=#38BDF8>({exampleCode})</color>",
                rowGO.transform,
                font,
                17f,
                FontStyles.Normal,
                ModernUITheme.TextPrimary,
                TextAlignmentOptions.MidlineLeft);
            RectTransform labelRect = labelTmp.GetComponent<RectTransform>();
            labelRect.anchorMin = new Vector2(0f, 0f);
            labelRect.anchorMax = new Vector2(0f, 1f);
            labelRect.pivot = new Vector2(0f, 0.5f);
            labelRect.offsetMin = Vector2.zero;
            labelRect.offsetMax = new Vector2(225f, 0f);

            var descTmp = CreateTMP(
                "Description",
                description,
                rowGO.transform,
                font,
                16.5f,
                FontStyles.Normal,
                ModernUITheme.TextSecondary,
                TextAlignmentOptions.MidlineLeft);
            descTmp.enableWordWrapping = true;
            RectTransform descRect = descTmp.GetComponent<RectTransform>();
            descRect.anchorMin = new Vector2(0f, 0f);
            descRect.anchorMax = new Vector2(1f, 1f);
            descRect.offsetMin = new Vector2(234f, 0f);
            descRect.offsetMax = Vector2.zero;
        }

        /// <summary>
        /// Creates a classic dialog row with Label on the left and Input Box on the right (matching Picture 1).
        /// </summary>
        private static void CreateGroupHeader(Transform parent, TMP_FontAsset font, string groupTitle)
        {
            GameObject headerGO = new GameObject($"Group_{groupTitle}", typeof(RectTransform), typeof(LayoutElement));
            headerGO.transform.SetParent(parent, false);

            LayoutElement le = headerGO.GetComponent<LayoutElement>();
            le.minHeight = 26f;
            le.preferredHeight = 26f;

            var tmp = CreateTMP(
                "Group_Label",
                groupTitle.ToUpperInvariant(),
                headerGO.transform,
                font,
                12.5f,
                FontStyles.Bold,
                ModernUITheme.TextAccentCyan,
                TextAlignmentOptions.Left);
            RectTransform rect = tmp.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(0f, 0f);
            rect.anchorMax = new Vector2(1f, 1f);
            rect.offsetMin = new Vector2(130f, 4f);
            rect.offsetMax = new Vector2(0f, 0f);
        }

        private const int MaxSavedHistoryItems = 20;

        private sealed class ComboDropdownController
        {
            public TMP_InputField inputField;
            public RectTransform inputRect;
            public Transform dialogParent;
            public GameObject panel;
            public RectTransform panelRect;
            public CanvasGroup canvasGroup;
            public RectTransform arrowRect;
            public Coroutine animCoroutine;
            public bool isOpen;
            public string prefsKey;
            public string emptyMessage;
            public string[] fixedOptions;

            public System.Collections.Generic.List<string> LoadHistory()
            {
                var list = new System.Collections.Generic.List<string>();
                if (fixedOptions != null && fixedOptions.Length > 0)
                {
                    list.AddRange(fixedOptions);
                    return list;
                }
                if (string.IsNullOrEmpty(prefsKey)) return list;
                string raw = PlayerPrefs.GetString(prefsKey, string.Empty);
                if (!string.IsNullOrEmpty(raw))
                {
                    string[] parts = raw.Split(new[] { '|' }, StringSplitOptions.RemoveEmptyEntries);
                    foreach (string p in parts)
                    {
                        string trimmed = p.Trim();
                        if (!string.IsNullOrEmpty(trimmed) && !list.Contains(trimmed))
                        {
                            list.Add(trimmed);
                        }
                    }
                }
                return list;
            }

            public void SaveToHistory(string value)
            {
                if (string.IsNullOrWhiteSpace(value)) return;
                string clean = value.Trim().Replace("|", "_");
                var list = LoadHistory();
                list.RemoveAll(x => string.Equals(x, clean, StringComparison.OrdinalIgnoreCase));
                list.Insert(0, clean);
                if (list.Count > MaxSavedHistoryItems)
                {
                    list.RemoveRange(MaxSavedHistoryItems, list.Count - MaxSavedHistoryItems);
                }
                PlayerPrefs.SetString(prefsKey, string.Join("|", list));
                PlayerPrefs.Save();
            }
        }

        private void CloseAllComboDropdowns(bool immediate = false, ComboDropdownController except = null)
        {
            foreach (var combo in allCombos)
            {
                if (combo != null && combo != except && (combo.isOpen || (combo.panel != null && combo.panel.activeSelf)))
                {
                    SetComboDropdownVisible(combo, false, immediate);
                }
            }
        }

        private void ToggleComboDropdown(ComboDropdownController combo)
        {
            if (combo == null || combo.panel == null) return;
            bool nextState = !combo.isOpen;
            if (nextState)
            {
                CloseAllComboDropdowns(immediate: false, except: combo);
            }
            SetComboDropdownVisible(combo, nextState);
        }

        private void SetComboDropdownVisible(ComboDropdownController combo, bool visible, bool immediate = false)
        {
            if (combo == null || combo.panel == null) return;
            combo.isOpen = visible;

            if (combo.animCoroutine != null)
            {
                StopCoroutine(combo.animCoroutine);
                combo.animCoroutine = null;
            }

            if (visible)
            {
                RebuildComboDropdownItems(combo);
                if (combo.inputRect != null && combo.dialogParent != null && combo.panelRect != null)
                {
                    Vector3[] corners = new Vector3[4];
                    combo.inputRect.GetWorldCorners(corners);
                    Vector3 localBL = combo.dialogParent.InverseTransformPoint(corners[0]);
                    Vector3 localTR = combo.dialogParent.InverseTransformPoint(corners[2]);
                    combo.panelRect.anchoredPosition = new Vector2((localBL.x + localTR.x) * 0.5f, localBL.y - 4f);
                    combo.panelRect.sizeDelta = new Vector2(localTR.x - localBL.x, combo.panelRect.sizeDelta.y);
                }
                combo.panel.SetActive(true);
                combo.panel.transform.SetAsLastSibling();
            }

            if (immediate || !gameObject.activeInHierarchy)
            {
                if (combo.arrowRect != null)
                {
                    combo.arrowRect.localEulerAngles = new Vector3(0f, 0f, visible ? 180f : 0f);
                }
                if (combo.canvasGroup != null)
                {
                    combo.canvasGroup.alpha = visible ? 1f : 0f;
                }
                combo.panel.transform.localScale = new Vector3(1f, visible ? 1f : 0f, 1f);
                if (!visible)
                {
                    combo.panel.SetActive(false);
                }
                return;
            }

            combo.animCoroutine = StartCoroutine(AnimateComboDropdown(combo, visible));
        }

        private IEnumerator AnimateComboDropdown(ComboDropdownController combo, bool open)
        {
            float duration = 0.16f;
            float elapsed = 0f;

            float startAngle = combo.arrowRect != null ? combo.arrowRect.localEulerAngles.z : (open ? 0f : 180f);
            if (startAngle > 180f) startAngle -= 360f;
            float targetAngle = open ? 180f : 0f;

            float startScaleY = combo.panel.transform.localScale.y;
            float targetScaleY = open ? 1f : 0f;

            float startAlpha = combo.canvasGroup != null ? combo.canvasGroup.alpha : (open ? 0f : 1f);
            float targetAlpha = open ? 1f : 0f;

            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                float eased = 1f - Mathf.Pow(1f - t, 3f);

                if (combo.arrowRect != null)
                {
                    combo.arrowRect.localEulerAngles = new Vector3(0f, 0f, Mathf.Lerp(startAngle, targetAngle, eased));
                }
                if (combo.canvasGroup != null)
                {
                    combo.canvasGroup.alpha = Mathf.Lerp(startAlpha, targetAlpha, eased);
                }
                combo.panel.transform.localScale = new Vector3(1f, Mathf.Lerp(startScaleY, targetScaleY, eased), 1f);
                yield return null;
            }

            if (combo.arrowRect != null)
            {
                combo.arrowRect.localEulerAngles = new Vector3(0f, 0f, targetAngle);
            }
            if (combo.canvasGroup != null)
            {
                combo.canvasGroup.alpha = targetAlpha;
            }
            combo.panel.transform.localScale = new Vector3(1f, targetScaleY, 1f);

            if (!open)
            {
                combo.panel.SetActive(false);
            }
            combo.animCoroutine = null;
        }

        private void RebuildComboDropdownItems(ComboDropdownController combo)
        {
            if (combo == null || combo.panel == null) return;
            Transform container = combo.panel.transform;
            for (int i = container.childCount - 1; i >= 0; i--)
            {
                Destroy(container.GetChild(i).gameObject);
            }

            var items = combo.LoadHistory();
            if (items.Count == 0)
            {
                GameObject emptyGO = new GameObject("Empty_Item", typeof(RectTransform), typeof(LayoutElement));
                emptyGO.transform.SetParent(container, false);
                LayoutElement le = emptyGO.GetComponent<LayoutElement>();
                le.minHeight = 30f;
                le.preferredHeight = 30f;

                var emptyTmp = CreateTMP("Text", combo.emptyMessage, emptyGO.transform, cachedFont, 14f, FontStyles.Italic, ModernUITheme.TextMuted, TextAlignmentOptions.MidlineLeft);
                RectTransform r = emptyTmp.GetComponent<RectTransform>();
                r.anchorMin = Vector2.zero;
                r.anchorMax = Vector2.one;
                r.offsetMin = new Vector2(10f, 0f);
                r.offsetMax = new Vector2(-10f, 0f);
                return;
            }

            foreach (string entry in items)
            {
                string captured = entry;
                GameObject itemGO = new GameObject("Item_" + captured, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button), typeof(LayoutElement));
                itemGO.transform.SetParent(container, false);
                LayoutElement le = itemGO.GetComponent<LayoutElement>();
                le.minHeight = 30f;
                le.preferredHeight = 30f;

                Image itemImg = itemGO.GetComponent<Image>();
                itemImg.sprite = ModernUITheme.GetVectorCardSprite();
                itemImg.type = Image.Type.Sliced;
                itemImg.pixelsPerUnitMultiplier = 0.8f;
                itemImg.color = Color.white;

                var itemTmp = CreateTMP("Text", captured, itemGO.transform, cachedFont, 13f, FontStyles.Normal, ModernUITheme.AppleTextPrimary, TextAlignmentOptions.MidlineLeft);
                RectTransform r = itemTmp.GetComponent<RectTransform>();
                r.anchorMin = Vector2.zero;
                r.anchorMax = Vector2.one;
                r.offsetMin = new Vector2(10f, 0f);
                r.offsetMax = new Vector2(-8f, 0f);

                Button itemBtn = itemGO.GetComponent<Button>();
                ColorBlock cb = itemBtn.colors;
                cb.normalColor = new Color(1f, 1f, 1f, 0.0f);
                cb.highlightedColor = new Color(1f, 1f, 1f, 0.10f);
                cb.pressedColor = new Color(1f, 1f, 1f, 0.16f);
                cb.selectedColor = new Color(1f, 1f, 1f, 0.06f);
                cb.colorMultiplier = 1f;
                cb.fadeDuration = 0.08f;
                itemBtn.colors = cb;
                itemBtn.onClick.AddListener(() =>
                {
                    if (combo.inputField != null)
                    {
                        combo.inputField.text = captured;
                    }
                    SetComboDropdownVisible(combo, false);
                });
            }
        }

        private ComboDropdownController CreateHistoryComboRow(
            Transform formParent,
            Transform dialogParent,
            TMP_FontAsset font,
            string labelText,
            string placeholderText,
            string prefsKey,
            string emptyMessage,
            UnityEngine.Events.UnityAction<string> onValueChanged = null,
            string[] fixedOptions = null)
        {
            TMP_InputField input = CreateFormRow(formParent, font, labelText, placeholderText, onValueChanged);

            Transform textAreaT = input.transform.Find("Text Area");
            if (textAreaT != null)
            {
                RectTransform taRect = textAreaT.GetComponent<RectTransform>();
                taRect.offsetMax = new Vector2(-60f, -2f);
            }

            Transform clearT = input.transform.Find("Clear_Btn");
            if (clearT != null)
            {
                RectTransform clearRect = clearT.GetComponent<RectTransform>();
                clearRect.anchoredPosition = new Vector2(-34f, 0f);
            }

            GameObject dropBtnGO = new GameObject("Dropdown_Btn", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
            dropBtnGO.transform.SetParent(input.transform, false);
            RectTransform dropBtnRect = dropBtnGO.GetComponent<RectTransform>();
            dropBtnRect.anchorMin = new Vector2(1f, 0.5f);
            dropBtnRect.anchorMax = new Vector2(1f, 0.5f);
            dropBtnRect.pivot = new Vector2(1f, 0.5f);
            dropBtnRect.anchoredPosition = new Vector2(-5f, 0f);
            dropBtnRect.sizeDelta = new Vector2(24f, 24f);

            Image dropBtnImg = dropBtnGO.GetComponent<Image>();
            dropBtnImg.sprite = ModernUITheme.GetVectorCardSprite();
            dropBtnImg.type = Image.Type.Sliced;
            dropBtnImg.pixelsPerUnitMultiplier = 0.7f;
            dropBtnImg.color = new Color(0f, 0f, 0f, 0.24f);

            GameObject arrowGO = new GameObject("Arrow", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            arrowGO.transform.SetParent(dropBtnGO.transform, false);
            RectTransform arrowRect = arrowGO.GetComponent<RectTransform>();
            arrowRect.anchorMin = new Vector2(0.5f, 0.5f);
            arrowRect.anchorMax = new Vector2(0.5f, 0.5f);
            arrowRect.pivot = new Vector2(0.5f, 0.5f);
            arrowRect.sizeDelta = new Vector2(12f, 12f);
            Image arrowImg = arrowGO.GetComponent<Image>();
            arrowImg.sprite = ModernUITheme.GetVectorDropdownArrowSprite();
            arrowImg.color = ModernUITheme.AppleTextPrimary;
            arrowImg.raycastTarget = false;

            GameObject panelGO = new GameObject(labelText + "_Dropdown_Panel", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(CanvasGroup), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
            panelGO.transform.SetParent(dialogParent, false);
            RectTransform panelRect = panelGO.GetComponent<RectTransform>();
            panelRect.anchorMin = new Vector2(0.5f, 0.5f);
            panelRect.anchorMax = new Vector2(0.5f, 0.5f);
            panelRect.pivot = new Vector2(0.5f, 1f);
            panelRect.localScale = new Vector3(1f, 0f, 1f);

            CanvasGroup cg = panelGO.GetComponent<CanvasGroup>();
            cg.alpha = 0f;

            Image panelImg = panelGO.GetComponent<Image>();
            panelImg.sprite = ModernUITheme.GetVectorCardSprite();
            panelImg.type = Image.Type.Sliced;
            panelImg.pixelsPerUnitMultiplier = 0.5f;
            panelImg.color = new Color(0.13f, 0.15f, 0.19f, 0.98f);

            Outline panelOutline = panelGO.AddComponent<Outline>();
            panelOutline.effectColor = new Color(1f, 1f, 1f, 0.14f);
            panelOutline.effectDistance = new Vector2(1f, -1f);

            Shadow panelShadow = panelGO.AddComponent<Shadow>();
            panelShadow.effectColor = ModernUITheme.DropShadow;
            panelShadow.effectDistance = new Vector2(0f, -6f);

            VerticalLayoutGroup panelVlg = panelGO.GetComponent<VerticalLayoutGroup>();
            panelVlg.padding = new RectOffset(4, 4, 4, 4);
            panelVlg.spacing = 2f;
            panelVlg.childControlWidth = true;
            panelVlg.childControlHeight = true;
            panelVlg.childForceExpandWidth = true;
            panelVlg.childForceExpandHeight = false;

            ContentSizeFitter panelCsf = panelGO.GetComponent<ContentSizeFitter>();
            panelCsf.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            panelCsf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            panelGO.SetActive(false);

            var controller = new ComboDropdownController
            {
                inputField = input,
                inputRect = input.GetComponent<RectTransform>(),
                dialogParent = dialogParent,
                panel = panelGO,
                panelRect = panelRect,
                canvasGroup = cg,
                arrowRect = arrowRect,
                prefsKey = prefsKey,
                emptyMessage = emptyMessage,
                fixedOptions = fixedOptions
            };
            allCombos.Add(controller);

            Button dropBtn = dropBtnGO.GetComponent<Button>();
            dropBtn.onClick.AddListener(() => ToggleComboDropdown(controller));

            return controller;
        }

        private TMP_InputField CreateFileNameRow(Transform parent, TMP_FontAsset font)
        {
            GameObject rowGO = new GameObject("Row_FileName", typeof(RectTransform), typeof(LayoutElement));
            rowGO.transform.SetParent(parent, false);

            LayoutElement rowLE = rowGO.GetComponent<LayoutElement>();
            rowLE.minHeight = 36f;
            rowLE.preferredHeight = 36f;

            var labelTmp = CreateTMP(
                "Field_Label",
                "File Name:",
                rowGO.transform,
                font,
                15.5f,
                FontStyles.Bold,
                ModernUITheme.TextPrimary,
                TextAlignmentOptions.Right);
            RectTransform labelRect = labelTmp.GetComponent<RectTransform>();
            labelRect.anchorMin = new Vector2(0f, 0f);
            labelRect.anchorMax = new Vector2(0f, 1f);
            labelRect.pivot = new Vector2(0f, 0.5f);
            labelRect.offsetMin = new Vector2(0f, 0f);
            labelRect.offsetMax = new Vector2(118f, 0f);

            TMP_InputField input = CreateAnchoredInputField(
                "FileName_Input",
                "Auto-generated or type a custom name...",
                rowGO.transform,
                font,
                leftOffset: 130f,
                rightOffset: -66f);
            input.onValueChanged.AddListener(OnFileNameInputChanged);

            Button autoBtn = CreateDialogButton(
                "Auto_Btn",
                "Auto",
                rowGO.transform,
                font,
                ModernUITheme.BtnSlateDark,
                ModernUITheme.BtnSlateBorder,
                OnAutoFileNameClicked,
                preferredWidth: 58f);
            RectTransform autoRect = autoBtn.GetComponent<RectTransform>();
            autoRect.anchorMin = new Vector2(1f, 0f);
            autoRect.anchorMax = new Vector2(1f, 1f);
            autoRect.pivot = new Vector2(1f, 0.5f);
            autoRect.offsetMin = new Vector2(-58f, 0f);
            autoRect.offsetMax = new Vector2(0f, 0f);
            TooltipTrigger.SetTooltip(autoBtn, "Reset to the auto-generated plain-English file name.");

            return input;
        }

        private void CreateAdvancedToggleRow(Transform parent, TMP_FontAsset font)
        {
            GameObject rowGO = new GameObject("Advanced_Toggle_Row", typeof(RectTransform), typeof(LayoutElement), typeof(Image), typeof(Button));
            advancedToggleRow = rowGO;
            rowGO.transform.SetParent(parent, false);

            LayoutElement rowLE = rowGO.GetComponent<LayoutElement>();
            rowLE.minHeight = 34f;
            rowLE.preferredHeight = 34f;

            Image bg = rowGO.GetComponent<Image>();
            bg.sprite = ModernUITheme.GetVectorCardSprite();
            bg.type = Image.Type.Sliced;
            bg.pixelsPerUnitMultiplier = 0.7f;
            bg.color = new Color(1f, 1f, 1f, 0.05f);

            advancedToggleText = CreateTMP(
                "Toggle_Label",
                "Advanced / Research Metadata (Optional)",
                rowGO.transform,
                font,
                13.5f,
                FontStyles.Bold,
                ModernUITheme.TextAccentCyan,
                TextAlignmentOptions.MidlineLeft);
            RectTransform textRect = advancedToggleText.GetComponent<RectTransform>();
            textRect.anchorMin = Vector2.zero;
            textRect.anchorMax = Vector2.one;
            textRect.offsetMin = new Vector2(14f, 0f);
            textRect.offsetMax = new Vector2(-38f, 0f);

            // Rounded square chevron badge on the right (matching Picture 1)
            GameObject badgeGO = new GameObject("Dropdown_Badge", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            badgeGO.transform.SetParent(rowGO.transform, false);
            RectTransform badgeRect = badgeGO.GetComponent<RectTransform>();
            badgeRect.anchorMin = new Vector2(1f, 0.5f);
            badgeRect.anchorMax = new Vector2(1f, 0.5f);
            badgeRect.pivot = new Vector2(1f, 0.5f);
            badgeRect.anchoredPosition = new Vector2(-6f, 0f);
            badgeRect.sizeDelta = new Vector2(24f, 24f);

            Image badgeImg = badgeGO.GetComponent<Image>();
            badgeImg.sprite = ModernUITheme.GetVectorCardSprite();
            badgeImg.type = Image.Type.Sliced;
            badgeImg.pixelsPerUnitMultiplier = 0.7f;
            badgeImg.color = ModernUITheme.BtnSlateDark;
            badgeImg.raycastTarget = false;

            GameObject arrowGO = new GameObject("Arrow", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            arrowGO.transform.SetParent(badgeGO.transform, false);
            advancedArrowRect = arrowGO.GetComponent<RectTransform>();
            advancedArrowRect.anchorMin = new Vector2(0.5f, 0.5f);
            advancedArrowRect.anchorMax = new Vector2(0.5f, 0.5f);
            advancedArrowRect.pivot = new Vector2(0.5f, 0.5f);
            advancedArrowRect.sizeDelta = new Vector2(12f, 12f);

            Image arrowImg = arrowGO.GetComponent<Image>();
            arrowImg.sprite = ModernUITheme.GetVectorDropdownArrowSprite();
            arrowImg.color = ModernUITheme.TextPrimary;
            arrowImg.raycastTarget = false;

            Button btn = rowGO.GetComponent<Button>();
            btn.transition = Selectable.Transition.ColorTint;
            btn.onClick.AddListener(() => SetAdvancedExpanded(!isAdvancedExpanded));
        }

        private static Button CreateSegmentedTabPill(
            string name,
            string label,
            Transform parent,
            TMP_FontAsset font,
            out Image bgImg,
            out TextMeshProUGUI labelTmp,
            UnityEngine.Events.UnityAction onClick)
        {
            GameObject btnGO = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button), typeof(LayoutElement));
            btnGO.transform.SetParent(parent, false);
            LayoutElement le = btnGO.GetComponent<LayoutElement>();
            le.flexibleWidth = 1f;
            le.minHeight = 28f;

            bgImg = btnGO.GetComponent<Image>();
            bgImg.sprite = ModernUITheme.GetVectorCapsuleSprite();
            bgImg.type = Image.Type.Sliced;
            bgImg.pixelsPerUnitMultiplier = 6f;
            bgImg.color = Color.clear;

            Button btn = btnGO.GetComponent<Button>();
            btn.transition = Selectable.Transition.None;
            btn.onClick.AddListener(onClick);

            labelTmp = CreateTMP("Label", label, btnGO.transform, font, 13.5f, FontStyles.Bold, ModernUITheme.TextSecondary, TextAlignmentOptions.Center);
            StretchFull(labelTmp.GetComponent<RectTransform>());
            labelTmp.raycastTarget = false;

            return btn;
        }

        private void SetNamingMode(bool penaltyMode)
        {
            isPenaltyNamingMode = penaltyMode;
            ApplyNamingModeVisuals();
            UpdateOutcomeVisibility();
            if (!hasCustomFileName && fileNameInput != null)
            {
                TrialSaveMetadata current = CollectMetadataFromInputs();
                string autoName = current.BuildFormattedTrialName(isAdvancedExpanded, isPenaltyNamingMode);
                SetInputText(fileNameInput, autoName);
                UpdateTrialNamePreview(autoName);
            }
        }

        private void ApplyNamingModeVisuals()
        {
            if (simpleKickTabBg != null)
            {
                simpleKickTabBg.color = !isPenaltyNamingMode ? ModernUITheme.AppleBlue : Color.clear;
            }
            if (simpleKickTabText != null)
            {
                simpleKickTabText.color = !isPenaltyNamingMode ? ModernUITheme.TextPrimary : ModernUITheme.TextSecondary;
                simpleKickTabText.fontStyle = !isPenaltyNamingMode ? FontStyles.Bold : FontStyles.Normal;
            }
            if (penaltyTabBg != null)
            {
                penaltyTabBg.color = isPenaltyNamingMode ? ModernUITheme.AppleBlue : Color.clear;
            }
            if (penaltyTabText != null)
            {
                penaltyTabText.color = isPenaltyNamingMode ? ModernUITheme.TextPrimary : ModernUITheme.TextSecondary;
                penaltyTabText.fontStyle = isPenaltyNamingMode ? FontStyles.Bold : FontStyles.Normal;
            }
            if (intendedZoneRow != null)
            {
                intendedZoneRow.SetActive(isPenaltyNamingMode);
            }
            if (failureCauseRow != null)
            {
                failureCauseRow.SetActive(isPenaltyNamingMode);
            }
            if (advancedToggleRow != null)
            {
                advancedToggleRow.SetActive(isPenaltyNamingMode);
            }
            if (!isPenaltyNamingMode && isAdvancedExpanded)
            {
                SetAdvancedExpanded(false);
            }
            if (outcomeLabel != null)
            {
                outcomeLabel.text = isPenaltyNamingMode ? "Outcome:" : "Motion:";
            }
            if (outcomeCombo != null)
            {
                outcomeCombo.fixedOptions = isPenaltyNamingMode ? PenaltyOutcomeOptions : SimpleMotionOptions;
            }
            if (outcomeInput != null)
            {
                string current = outcomeInput.text != null ? outcomeInput.text.Trim() : string.Empty;
                if (isPenaltyNamingMode)
                {
                    if (string.IsNullOrEmpty(current) || Array.IndexOf(SimpleMotionOptions, current) >= 0)
                    {
                        SetInputText(outcomeInput, "Goal");
                    }
                }
                else
                {
                    if (string.IsNullOrEmpty(current) || Array.IndexOf(PenaltyOutcomeOptions, current) >= 0)
                    {
                        SetInputText(outcomeInput, "Pass");
                    }
                }
            }
        }

        private void SetAdvancedExpanded(bool expanded)
        {
            isAdvancedExpanded = expanded;
            if (advancedContainer != null)
            {
                advancedContainer.SetActive(expanded);
            }
            if (advancedArrowRect != null)
            {
                advancedArrowRect.localEulerAngles = new Vector3(0f, 0f, expanded ? 180f : 0f);
            }
            if (!hasCustomFileName && fileNameInput != null)
            {
                TrialSaveMetadata current = CollectMetadataFromInputs();
                string autoName = current.BuildFormattedTrialName(isAdvancedExpanded, isPenaltyNamingMode);
                SetInputText(fileNameInput, autoName);
                UpdateTrialNamePreview(autoName);
            }
        }

        private static TMP_InputField CreateFormRow(
            Transform parent,
            TMP_FontAsset font,
            string labelText,
            string placeholderText,
            UnityEngine.Events.UnityAction<string> onValueChanged = null)
        {
            GameObject rowGO = new GameObject($"Row_{labelText}", typeof(RectTransform), typeof(LayoutElement));
            rowGO.transform.SetParent(parent, false);

            LayoutElement rowLE = rowGO.GetComponent<LayoutElement>();
            rowLE.minHeight = 36f;
            rowLE.preferredHeight = 36f;

            // Left Label (right-aligned, Picture 1 style)
            var labelTmp = CreateTMP(
                "Field_Label",
                labelText,
                rowGO.transform,
                font,
                15.5f,
                FontStyles.Normal,
                ModernUITheme.TextSecondary,
                TextAlignmentOptions.Right);
            RectTransform labelRect = labelTmp.GetComponent<RectTransform>();
            labelRect.anchorMin = new Vector2(0f, 0f);
            labelRect.anchorMax = new Vector2(0f, 1f);
            labelRect.pivot = new Vector2(0f, 0.5f);
            labelRect.offsetMin = new Vector2(0f, 0f);
            labelRect.offsetMax = new Vector2(118f, 0f);

            // Right Input Box
            TMP_InputField input = CreateAnchoredInputField(
                "Field_Input",
                placeholderText,
                rowGO.transform,
                font,
                leftOffset: 130f,
                rightOffset: 0f);

            if (onValueChanged != null)
            {
                input.onValueChanged.AddListener(onValueChanged);
            }

            return input;
        }

        private static TMP_InputField CreateAnchoredInputField(
            string name,
            string placeholder,
            Transform parent,
            TMP_FontAsset font,
            float leftOffset,
            float rightOffset)
        {
            // Outer rounded border / focus ring (matches Picture 1's rounded focus ring)
            GameObject ringGO = new GameObject(name + "_Ring", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            ringGO.transform.SetParent(parent, false);
            RectTransform ringRect = ringGO.GetComponent<RectTransform>();
            ringRect.anchorMin = new Vector2(0f, 0f);
            ringRect.anchorMax = new Vector2(1f, 1f);
            ringRect.offsetMin = new Vector2(leftOffset - 1.5f, 0.5f);
            ringRect.offsetMax = new Vector2(rightOffset + 1.5f, -0.5f);
            Image ringImg = ringGO.GetComponent<Image>();
            ringImg.sprite = ModernUITheme.GetVectorCardSprite();
            ringImg.type = Image.Type.Sliced;
            ringImg.pixelsPerUnitMultiplier = 0.5f;
            Color defaultRingColor = new Color(1f, 1f, 1f, 0.14f);
            ringImg.color = defaultRingColor;
            ringImg.raycastTarget = false;

            GameObject inputGO = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            inputGO.transform.SetParent(parent, false);
            RectTransform inputRect = inputGO.GetComponent<RectTransform>();
            inputRect.anchorMin = new Vector2(0f, 0f);
            inputRect.anchorMax = new Vector2(1f, 1f);
            inputRect.offsetMin = new Vector2(leftOffset, 2f);
            inputRect.offsetMax = new Vector2(rightOffset, -2f);

            Image inputBgImg = inputGO.GetComponent<Image>();
            inputBgImg.sprite = ModernUITheme.GetVectorCardSprite();
            inputBgImg.type = Image.Type.Sliced;
            inputBgImg.pixelsPerUnitMultiplier = 0.5f;
            inputBgImg.color = ModernUITheme.AppleInputBg;

            // Dedicated Text Area viewport so TMP_InputField keeps text flush-left even when focused/selected
            GameObject textAreaGO = new GameObject("Text Area", typeof(RectTransform), typeof(RectMask2D));
            textAreaGO.transform.SetParent(inputGO.transform, false);
            RectTransform textAreaRect = textAreaGO.GetComponent<RectTransform>();
            textAreaRect.anchorMin = Vector2.zero;
            textAreaRect.anchorMax = Vector2.one;
            textAreaRect.offsetMin = new Vector2(12f, 2f);
            textAreaRect.offsetMax = new Vector2(-34f, -2f);

            var textTmp = CreateTMP("Text", "", textAreaGO.transform, font, 16f, FontStyles.Normal, ModernUITheme.TextPrimary, TextAlignmentOptions.MidlineLeft);
            textTmp.enableWordWrapping = false;
            textTmp.overflowMode = TextOverflowModes.Overflow;
            StretchFull(textTmp.GetComponent<RectTransform>());

            var placeholderTmp = CreateTMP("Placeholder", placeholder, textAreaGO.transform, font, 15.5f, FontStyles.Italic, ModernUITheme.TextMuted, TextAlignmentOptions.MidlineLeft);
            placeholderTmp.enableWordWrapping = false;
            StretchFull(placeholderTmp.GetComponent<RectTransform>());

            TMP_InputField inputField = inputGO.AddComponent<TMP_InputField>();
            inputField.textViewport = textAreaRect;
            inputField.textComponent = textTmp;
            inputField.placeholder = placeholderTmp;
            inputField.caretColor = ModernUITheme.AppleBlue;
            inputField.customCaretColor = true;
            inputField.caretWidth = 2;
            inputField.selectionColor = new Color(ModernUITheme.AppleBlue.r, ModernUITheme.AppleBlue.g, ModernUITheme.AppleBlue.b, 0.28f);

            // Circular Clear ('×') button inside right edge (Picture 1 style)
            GameObject clearGO = new GameObject("Clear_Btn", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
            clearGO.transform.SetParent(inputGO.transform, false);
            RectTransform clearRect = clearGO.GetComponent<RectTransform>();
            clearRect.anchorMin = new Vector2(1f, 0.5f);
            clearRect.anchorMax = new Vector2(1f, 0.5f);
            clearRect.pivot = new Vector2(1f, 0.5f);
            clearRect.anchoredPosition = new Vector2(-10f, 0f);
            clearRect.sizeDelta = new Vector2(18f, 18f);

            Image clearImg = clearGO.GetComponent<Image>();
            clearImg.sprite = ModernUITheme.GetVectorCircleSprite();
            clearImg.color = new Color(0.68f, 0.72f, 0.78f, 0.85f);

            var clearTmp = CreateTMP("Text", "\u00D7", clearGO.transform, font, 13f, FontStyles.Bold, new Color(0.10f, 0.12f, 0.16f, 1f), TextAlignmentOptions.Center);
            clearTmp.raycastTarget = false;
            StretchFull(clearTmp.GetComponent<RectTransform>());

            Button clearBtn = clearGO.GetComponent<Button>();
            clearBtn.onClick.AddListener(() =>
            {
                inputField.text = string.Empty;
                inputField.ActivateInputField();
            });

            clearGO.SetActive(!string.IsNullOrEmpty(inputField.text));
            inputField.onValueChanged.AddListener(val => clearGO.SetActive(!string.IsNullOrEmpty(val)));

            // Focus ring highlight (Picture 1 style)
            Color focusColor = new Color(ModernUITheme.AppleBlue.r, ModernUITheme.AppleBlue.g, ModernUITheme.AppleBlue.b, 0.85f);
            inputField.onSelect.AddListener(_ => ringImg.color = focusColor);
            inputField.onDeselect.AddListener(_ => ringImg.color = defaultRingColor);

            return inputField;
        }

        private static Button CreateDialogButton(
            string name,
            string label,
            Transform parent,
            TMP_FontAsset font,
            Color bgColor,
            Color borderColor,
            UnityEngine.Events.UnityAction onClick,
            float preferredWidth = -1f)
        {
            GameObject btnGO = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button), typeof(LayoutElement));
            btnGO.transform.SetParent(parent, false);
            Image btnImg = btnGO.GetComponent<Image>();
            btnImg.sprite = ModernUITheme.GetVectorCardSprite();
            btnImg.type = Image.Type.Sliced;
            btnImg.pixelsPerUnitMultiplier = 0.7f;
            btnImg.color = bgColor;

            if (preferredWidth > 0f)
            {
                LayoutElement le = btnGO.GetComponent<LayoutElement>();
                le.preferredWidth = preferredWidth;
                le.minWidth = preferredWidth;
            }

            var tmp = CreateTMP("Text", label, btnGO.transform, font, 15.5f, FontStyles.Bold, ModernUITheme.TextPrimary, TextAlignmentOptions.Center);
            StretchFull(tmp.GetComponent<RectTransform>());

            Button btn = btnGO.GetComponent<Button>();
            btn.onClick.AddListener(onClick);
            return btn;
        }

        private static TextMeshProUGUI CreateTMP(
            string name,
            string text,
            Transform parent,
            TMP_FontAsset font,
            float fontSize,
            FontStyles style,
            Color color,
            TextAlignmentOptions alignment)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            TextMeshProUGUI tmp = go.GetComponent<TextMeshProUGUI>();
            if (font != null) tmp.font = font;
            tmp.text = text;
            tmp.fontSize = fontSize;
            tmp.fontStyle = style;
            tmp.color = color;
            tmp.alignment = alignment;
            tmp.raycastTarget = false;
            return tmp;
        }

        private static void StretchFull(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }
    }
}
