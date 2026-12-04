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

        // Strictly the 7 inputs that appear in Trial Name: PK_{participant}_{session}_{block}_{foot}_{target}_{trial}_v{schema}
        private TMP_InputField participantInput;
        private TMP_InputField sessionInput;
        private TMP_InputField blockInput;
        private TMP_InputField footInput;
        private TMP_InputField targetInput;
        private TMP_InputField trialInput;
        private TMP_InputField schemaInput;
        private TextMeshProUGUI trialNamePreviewText;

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
            PopulateInputsFromMetadata(defaults);
            SetTutorialVisible(false);

            transform.SetAsLastSibling();
            overlayRoot.SetActive(true);
            overlayRoot.transform.SetAsLastSibling();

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
                (string.IsNullOrWhiteSpace(meta.participantPseudonym) || meta.participantPseudonym == "EXP01"))
            {
                meta.participantPseudonym = initialAthlete.Trim();
            }
            else if (string.IsNullOrWhiteSpace(meta.participantPseudonym))
            {
                meta.participantPseudonym = "EXP01";
            }

            if (string.IsNullOrWhiteSpace(meta.sessionId)) meta.sessionId = "S01";
            if (string.IsNullOrWhiteSpace(meta.natVarBlock)) meta.natVarBlock = "NAT";
            if (string.IsNullOrWhiteSpace(meta.kickingFoot)) meta.kickingFoot = "R";
            if (string.IsNullOrWhiteSpace(meta.intendedZone)) meta.intendedZone = "UR";
            if (string.IsNullOrWhiteSpace(meta.trialId)) meta.trialId = "T03";
            if (string.IsNullOrWhiteSpace(meta.metadataVersion)) meta.metadataVersion = "1.0";

            meta.trialName = meta.BuildFormattedTrialName();
            return meta;
        }

        private void PopulateInputsFromMetadata(TrialSaveMetadata meta)
        {
            SetInputText(participantInput, meta.participantPseudonym);
            SetInputText(sessionInput, meta.sessionId);
            SetInputText(blockInput, meta.natVarBlock);
            SetInputText(footInput, meta.kickingFoot);
            SetInputText(targetInput, meta.intendedZone);
            SetInputText(trialInput, meta.trialId);
            SetInputText(schemaInput, meta.metadataVersion);
            UpdateTrialNamePreview(meta.BuildFormattedTrialName());
        }

        private static void SetInputText(TMP_InputField field, string value)
        {
            if (field != null)
            {
                field.SetTextWithoutNotify(value ?? string.Empty);
            }
        }

        private void OnTrialNameComponentChanged(string _)
        {
            TrialSaveMetadata current = CollectMetadataFromInputs();
            UpdateTrialNamePreview(current.trialName);
        }

        private void UpdateTrialNamePreview(string formattedName)
        {
            if (trialNamePreviewText != null)
            {
                trialNamePreviewText.text = $"<color=#94A3B8>Trial Name:</color>  <color=#38BDF8><b>{formattedName}</b></color>";
            }
        }

        private TrialSaveMetadata CollectMetadataFromInputs()
        {
            TrialSaveMetadata meta = new TrialSaveMetadata
            {
                participantPseudonym = GetInputText(participantInput, "EXP01"),
                sessionId = GetInputText(sessionInput, "S01"),
                natVarBlock = GetInputText(blockInput, "NAT"),
                kickingFoot = GetInputText(footInput, "R"),
                intendedZone = GetInputText(targetInput, "UR"),
                trialId = GetInputText(trialInput, "T03"),
                metadataVersion = GetInputText(schemaInput, "1.0")
            };

            meta.trialName = meta.BuildFormattedTrialName();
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

            // 2. Centered Compact Dialog Box (Resembling Picture 1 in LeSoCo Dark UI Theme)
            GameObject dialogGO = new GameObject("Dialog_Window", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            dialogGO.transform.SetParent(overlayRoot.transform, false);
            RectTransform dialogRect = dialogGO.GetComponent<RectTransform>();
            dialogRect.anchorMin = new Vector2(0.5f, 0.5f);
            dialogRect.anchorMax = new Vector2(0.5f, 0.5f);
            dialogRect.pivot = new Vector2(0.5f, 0.5f);
            dialogRect.anchoredPosition = Vector2.zero;
            dialogRect.sizeDelta = new Vector2(690f, 620f);
            Image dialogImg = dialogGO.GetComponent<Image>();

            // 3. Title Bar (matches Picture 1 top bar with Title on left and '?' + '×' on right)
            GameObject headerGO = new GameObject("Title_Bar", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            headerGO.transform.SetParent(dialogGO.transform, false);
            RectTransform headerRect = headerGO.GetComponent<RectTransform>();
            headerRect.anchorMin = new Vector2(0f, 1f);
            headerRect.anchorMax = new Vector2(1f, 1f);
            headerRect.pivot = new Vector2(0.5f, 1f);
            headerRect.anchoredPosition = Vector2.zero;
            headerRect.sizeDelta = new Vector2(0f, 54f);

            ModernUITheme.ApplyPanelStyling(dialogGO, dialogImg, headerGO);

            var headerTitle = CreateTMP(
                "Header_Title",
                "Create Motion File's Trial Name",
                headerGO.transform,
                font,
                20f,
                FontStyles.Bold,
                ModernUITheme.TextPrimary,
                TextAlignmentOptions.Left);
            RectTransform hTitleRect = headerTitle.GetComponent<RectTransform>();
            hTitleRect.anchorMin = new Vector2(0f, 0f);
            hTitleRect.anchorMax = new Vector2(1f, 1f);
            hTitleRect.offsetMin = new Vector2(22f, 0f);
            hTitleRect.offsetMax = new Vector2(-114f, 0f);

            // Tutorial ('?') Button next to the Close button in Title Bar
            GameObject tutorialGO = new GameObject("Tutorial_Btn", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
            tutorialGO.transform.SetParent(headerGO.transform, false);
            RectTransform tutorialRect = tutorialGO.GetComponent<RectTransform>();
            tutorialRect.anchorMin = new Vector2(1f, 0.5f);
            tutorialRect.anchorMax = new Vector2(1f, 0.5f);
            tutorialRect.pivot = new Vector2(1f, 0.5f);
            tutorialRect.anchoredPosition = new Vector2(-60f, 0f);
            tutorialRect.sizeDelta = new Vector2(40f, 38f);
            tutorialGO.GetComponent<Image>().color = ModernUITheme.BtnSlateDark;
            ModernUITheme.ApplyButtonOutline(tutorialGO, ModernUITheme.BtnSlateBorder);
            tutorialButton = tutorialGO.GetComponent<Button>();
            tutorialButton.onClick.AddListener(OnTutorialClicked);
            TooltipTrigger.SetTooltip(tutorialButton, "<b>Trial Naming Tutorial</b>\nView what each trial field means and how the file name is formatted.");

            var tutorialTmp = CreateTMP("Text", "?", tutorialGO.transform, font, 22f, FontStyles.Bold, ModernUITheme.TextAccentCyan, TextAlignmentOptions.Center);
            StretchFull(tutorialTmp.GetComponent<RectTransform>());

            // Close ('×') Button in Title Bar
            GameObject closeGO = new GameObject("Close_Btn", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
            closeGO.transform.SetParent(headerGO.transform, false);
            RectTransform closeRect = closeGO.GetComponent<RectTransform>();
            closeRect.anchorMin = new Vector2(1f, 0.5f);
            closeRect.anchorMax = new Vector2(1f, 0.5f);
            closeRect.pivot = new Vector2(1f, 0.5f);
            closeRect.anchoredPosition = new Vector2(-12f, 0f);
            closeRect.sizeDelta = new Vector2(40f, 38f);
            closeGO.GetComponent<Image>().color = ModernUITheme.BtnSlateDark;
            ModernUITheme.ApplyButtonOutline(closeGO, ModernUITheme.BtnSlateBorder);
            closeButton = closeGO.GetComponent<Button>();
            closeButton.onClick.AddListener(OnCancelClicked);

            var closeTmp = CreateTMP("Text", "\u00D7", closeGO.transform, font, 26f, FontStyles.Bold, ModernUITheme.TextSecondary, TextAlignmentOptions.Center);
            StretchFull(closeTmp.GetComponent<RectTransform>());

            // 4. Instruction Header (matches Picture 1's "Enter the user information:")
            var instructionTmp = CreateTMP(
                "Instruction_Label",
                "Enter the trial information:",
                dialogGO.transform,
                font,
                19f,
                FontStyles.Normal,
                ModernUITheme.TextPrimary,
                TextAlignmentOptions.Left);
            RectTransform instRect = instructionTmp.GetComponent<RectTransform>();
            instRect.anchorMin = new Vector2(0f, 1f);
            instRect.anchorMax = new Vector2(1f, 1f);
            instRect.pivot = new Vector2(0.5f, 1f);
            instRect.offsetMin = new Vector2(30f, -96f);
            instRect.offsetMax = new Vector2(-30f, -64f);

            // Live Trial Name Preview text line
            trialNamePreviewText = CreateTMP(
                "TrialName_Preview",
                "<color=#94A3B8>Trial Name:</color>  <color=#38BDF8><b>PK_EXP01_S01_NAT_R_UR_T03_v1.0</b></color>",
                dialogGO.transform,
                font,
                18.5f,
                FontStyles.Normal,
                ModernUITheme.TextPrimary,
                TextAlignmentOptions.Left);
            RectTransform previewRect = trialNamePreviewText.GetComponent<RectTransform>();
            previewRect.anchorMin = new Vector2(0f, 1f);
            previewRect.anchorMax = new Vector2(1f, 1f);
            previewRect.pivot = new Vector2(0.5f, 1f);
            previewRect.offsetMin = new Vector2(30f, -134f);
            previewRect.offsetMax = new Vector2(-30f, -98f);

            // 5. Form Rows Container (strictly the 7 inputs in PK_{participant}_{session}_{block}_{foot}_{target}_{trial}_v{schema})
            GameObject formContainerGO = new GameObject("Form_Container", typeof(RectTransform), typeof(VerticalLayoutGroup));
            formContainerGO.transform.SetParent(dialogGO.transform, false);
            RectTransform formRect = formContainerGO.GetComponent<RectTransform>();
            formRect.anchorMin = new Vector2(0f, 0f);
            formRect.anchorMax = new Vector2(1f, 1f);
            formRect.offsetMin = new Vector2(30f, 94f);
            formRect.offsetMax = new Vector2(-30f, -146f);

            VerticalLayoutGroup vlg = formContainerGO.GetComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(0, 0, 0, 0);
            vlg.spacing = 10f;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            participantInput = CreateFormRow(formContainerGO.transform, font, "Participant:", "EXP01", OnTrialNameComponentChanged);
            sessionInput     = CreateFormRow(formContainerGO.transform, font, "Session:", "S01", OnTrialNameComponentChanged);
            blockInput       = CreateFormRow(formContainerGO.transform, font, "Block:", "NAT", OnTrialNameComponentChanged);
            footInput        = CreateFormRow(formContainerGO.transform, font, "Foot:", "R", OnTrialNameComponentChanged);
            targetInput      = CreateFormRow(formContainerGO.transform, font, "Target:", "UR", OnTrialNameComponentChanged);
            trialInput       = CreateFormRow(formContainerGO.transform, font, "Trial:", "T03", OnTrialNameComponentChanged);
            schemaInput      = CreateFormRow(formContainerGO.transform, font, "Schema:", "1.0", OnTrialNameComponentChanged);

            // 6. Bottom Buttons Row: OK, Cancel
            GameObject buttonRowGO = new GameObject("Bottom_Buttons_Row", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            buttonRowGO.transform.SetParent(dialogGO.transform, false);
            RectTransform btnRowRect = buttonRowGO.GetComponent<RectTransform>();
            btnRowRect.anchorMin = new Vector2(0f, 0f);
            btnRowRect.anchorMax = new Vector2(1f, 0f);
            btnRowRect.pivot = new Vector2(0.5f, 0f);
            btnRowRect.offsetMin = new Vector2(30f, 24f);
            btnRowRect.offsetMax = new Vector2(-30f, 72f);

            HorizontalLayoutGroup btnHlg = buttonRowGO.GetComponent<HorizontalLayoutGroup>();
            btnHlg.spacing = 24f;
            btnHlg.childAlignment = TextAnchor.MiddleCenter;
            btnHlg.childControlWidth = true;
            btnHlg.childControlHeight = true;
            btnHlg.childForceExpandWidth = true;
            btnHlg.childForceExpandHeight = true;

            okButton = CreateDialogButton(
                "OK_Button",
                "OK",
                buttonRowGO.transform,
                font,
                ModernUITheme.BtnSave,
                new Color(0.25f, 0.55f, 0.98f, 0.85f),
                OnOkClicked);

            cancelButton = CreateDialogButton(
                "Cancel_Button",
                "Cancel",
                buttonRowGO.transform,
                font,
                ModernUITheme.BtnSlateDark,
                ModernUITheme.BtnSlateBorder,
                OnCancelClicked);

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
            backdropImg.color = new Color(0.02f, 0.04f, 0.08f, 0.65f);
            backdropImg.raycastTarget = true;

            Button backdropBtn = tutorialOverlay.GetComponent<Button>();
            backdropBtn.transition = Selectable.Transition.None;
            backdropBtn.onClick.AddListener(() => SetTutorialVisible(false));

            // Centered Tutorial Card
            GameObject cardGO = new GameObject("Tutorial_Window", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            cardGO.transform.SetParent(tutorialOverlay.transform, false);
            RectTransform cardRect = cardGO.GetComponent<RectTransform>();
            cardRect.anchorMin = new Vector2(0.5f, 0.5f);
            cardRect.anchorMax = new Vector2(0.5f, 0.5f);
            cardRect.pivot = new Vector2(0.5f, 0.5f);
            cardRect.anchoredPosition = Vector2.zero;
            cardRect.sizeDelta = new Vector2(760f, 685f);
            Image cardImg = cardGO.GetComponent<Image>();
            cardImg.raycastTarget = true;

            // Title Bar
            GameObject headerGO = new GameObject("Title_Bar", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            headerGO.transform.SetParent(cardGO.transform, false);
            RectTransform headerRect = headerGO.GetComponent<RectTransform>();
            headerRect.anchorMin = new Vector2(0f, 1f);
            headerRect.anchorMax = new Vector2(1f, 1f);
            headerRect.pivot = new Vector2(0.5f, 1f);
            headerRect.anchoredPosition = Vector2.zero;
            headerRect.sizeDelta = new Vector2(0f, 54f);

            ModernUITheme.ApplyPanelStyling(cardGO, cardImg, headerGO);

            var titleTmp = CreateTMP(
                "Header_Title",
                "Trial Name Format Guide",
                headerGO.transform,
                font,
                20f,
                FontStyles.Bold,
                ModernUITheme.TextPrimary,
                TextAlignmentOptions.Left);
            RectTransform titleRect = titleTmp.GetComponent<RectTransform>();
            titleRect.anchorMin = Vector2.zero;
            titleRect.anchorMax = Vector2.one;
            titleRect.offsetMin = new Vector2(22f, 0f);
            titleRect.offsetMax = new Vector2(-64f, 0f);

            GameObject tutCloseGO = new GameObject("Tutorial_Close_Btn", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
            tutCloseGO.transform.SetParent(headerGO.transform, false);
            RectTransform tutCloseRect = tutCloseGO.GetComponent<RectTransform>();
            tutCloseRect.anchorMin = new Vector2(1f, 0.5f);
            tutCloseRect.anchorMax = new Vector2(1f, 0.5f);
            tutCloseRect.pivot = new Vector2(1f, 0.5f);
            tutCloseRect.anchoredPosition = new Vector2(-12f, 0f);
            tutCloseRect.sizeDelta = new Vector2(40f, 38f);
            tutCloseGO.GetComponent<Image>().color = ModernUITheme.BtnSlateDark;
            ModernUITheme.ApplyButtonOutline(tutCloseGO, ModernUITheme.BtnSlateBorder);
            tutCloseGO.GetComponent<Button>().onClick.AddListener(() => SetTutorialVisible(false));

            var tutCloseTmp = CreateTMP("Text", "\u00D7", tutCloseGO.transform, font, 26f, FontStyles.Bold, ModernUITheme.TextSecondary, TextAlignmentOptions.Center);
            StretchFull(tutCloseTmp.GetComponent<RectTransform>());

            // Content Body
            GameObject bodyGO = new GameObject("Tutorial_Body", typeof(RectTransform), typeof(VerticalLayoutGroup));
            bodyGO.transform.SetParent(cardGO.transform, false);
            RectTransform bodyRect = bodyGO.GetComponent<RectTransform>();
            bodyRect.anchorMin = Vector2.zero;
            bodyRect.anchorMax = Vector2.one;
            bodyRect.offsetMin = new Vector2(28f, 88f);
            bodyRect.offsetMax = new Vector2(-28f, -68f);

            VerticalLayoutGroup bodyVlg = bodyGO.GetComponent<VerticalLayoutGroup>();
            bodyVlg.spacing = 10f;
            bodyVlg.childControlWidth = true;
            bodyVlg.childControlHeight = true;
            bodyVlg.childForceExpandWidth = true;
            bodyVlg.childForceExpandHeight = false;

            // Format Summary Box
            GameObject summaryGO = new GameObject("Format_Summary_Card", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(LayoutElement));
            summaryGO.transform.SetParent(bodyGO.transform, false);
            LayoutElement sumLE = summaryGO.GetComponent<LayoutElement>();
            sumLE.minHeight = 76f;
            sumLE.preferredHeight = 76f;
            summaryGO.GetComponent<Image>().color = ModernUITheme.InputBg;
            ModernUITheme.ApplyCardOutline(summaryGO, ModernUITheme.BtnSlateBorder);

            var sumTmp = CreateTMP(
                "Summary_Text",
                "<color=#94A3B8>Pattern:</color>  <color=#38BDF8><b>PK_{Participant}_{Session}_{Block}_{Foot}_{Target}_{Trial}_v{Schema}</b></color>\n" +
                "<color=#94A3B8>Example:</color>  <color=#E2E8F0><b>PK_EXP01_S01_NAT_R_UR_T03_v1.0</b></color>  <color=#94A3B8>(spaces become _)</color>",
                summaryGO.transform,
                font,
                16.5f,
                FontStyles.Normal,
                ModernUITheme.TextPrimary,
                TextAlignmentOptions.MidlineLeft);
            sumTmp.enableWordWrapping = true;
            RectTransform sumTextRect = sumTmp.GetComponent<RectTransform>();
            sumTextRect.anchorMin = Vector2.zero;
            sumTextRect.anchorMax = Vector2.one;
            sumTextRect.offsetMin = new Vector2(14f, 6f);
            sumTextRect.offsetMax = new Vector2(-14f, -6f);

            // 7 Field Explanations
            CreateTutorialRow(bodyGO.transform, font, "Participant", "EXP01", "Athlete or participant pseudonym / ID (e.g. EXP01, P02).");
            CreateTutorialRow(bodyGO.transform, font, "Session", "S01", "Recording session identifier (e.g. S01, S02).");
            CreateTutorialRow(bodyGO.transform, font, "Block", "NAT", "Trial block or condition (e.g. NAT = Natural, VAR = Varied).");
            CreateTutorialRow(bodyGO.transform, font, "Foot", "R", "Kicking foot used for the attempt (R = Right, L = Left).");
            CreateTutorialRow(bodyGO.transform, font, "Target", "UR", "Intended goal target zone (e.g. UR, UL, LR, LL).");
            CreateTutorialRow(bodyGO.transform, font, "Trial", "T03", "Trial or attempt number within the block (e.g. T01, T03).");
            CreateTutorialRow(bodyGO.transform, font, "Schema", "1.0", "Metadata schema version; prefixed automatically as _v1.0.");

            // Helpful tip line
            GameObject tipGO = new GameObject("Tip_Row", typeof(RectTransform), typeof(LayoutElement));
            tipGO.transform.SetParent(bodyGO.transform, false);
            LayoutElement tipLE = tipGO.GetComponent<LayoutElement>();
            tipLE.minHeight = 44f;
            tipLE.preferredHeight = 44f;
            var tipTmp = CreateTMP(
                "Tip_Text",
                "<color=#94A3B8><i>Tip: Blank fields use their default values. The blue Trial Name preview updates live as you type.</i></color>",
                tipGO.transform,
                font,
                15.5f,
                FontStyles.Normal,
                ModernUITheme.TextSecondary,
                TextAlignmentOptions.MidlineLeft);
            tipTmp.enableWordWrapping = true;
            StretchFull(tipTmp.GetComponent<RectTransform>());

            // Bottom Got It button
            GameObject footerGO = new GameObject("Tutorial_Footer", typeof(RectTransform));
            footerGO.transform.SetParent(cardGO.transform, false);
            RectTransform footerRect = footerGO.GetComponent<RectTransform>();
            footerRect.anchorMin = new Vector2(0.5f, 0f);
            footerRect.anchorMax = new Vector2(0.5f, 0f);
            footerRect.pivot = new Vector2(0.5f, 0f);
            footerRect.anchoredPosition = new Vector2(0f, 24f);
            footerRect.sizeDelta = new Vector2(220f, 46f);

            Button gotItBtn = CreateDialogButton(
                "GotIt_Button",
                "Got It",
                footerGO.transform,
                font,
                ModernUITheme.BtnSave,
                new Color(0.25f, 0.55f, 0.98f, 0.85f),
                () => SetTutorialVisible(false));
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
            rowLE.minHeight = 44f;
            rowLE.preferredHeight = 44f;

            // Left Label
            var labelTmp = CreateTMP(
                "Field_Label",
                labelText,
                rowGO.transform,
                font,
                18.5f,
                FontStyles.Normal,
                ModernUITheme.TextPrimary,
                TextAlignmentOptions.Left);
            RectTransform labelRect = labelTmp.GetComponent<RectTransform>();
            labelRect.anchorMin = new Vector2(0f, 0f);
            labelRect.anchorMax = new Vector2(0f, 1f);
            labelRect.pivot = new Vector2(0f, 0.5f);
            labelRect.offsetMin = new Vector2(0f, 0f);
            labelRect.offsetMax = new Vector2(205f, 0f);

            // Right Input Box
            TMP_InputField input = CreateAnchoredInputField(
                "Field_Input",
                placeholderText,
                rowGO.transform,
                font,
                leftOffset: 212f,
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
            GameObject inputGO = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(RectMask2D));
            inputGO.transform.SetParent(parent, false);
            RectTransform inputRect = inputGO.GetComponent<RectTransform>();
            inputRect.anchorMin = new Vector2(0f, 0f);
            inputRect.anchorMax = new Vector2(1f, 1f);
            inputRect.offsetMin = new Vector2(leftOffset, 2f);
            inputRect.offsetMax = new Vector2(rightOffset, -2f);

            inputGO.GetComponent<Image>().color = ModernUITheme.InputBg;
            ModernUITheme.ApplyCardOutline(inputGO, ModernUITheme.InputBorder);

            var textTmp = CreateTMP("Text", "", inputGO.transform, font, 18.5f, FontStyles.Normal, ModernUITheme.TextPrimary, TextAlignmentOptions.Left);
            textTmp.enableWordWrapping = false;
            textTmp.overflowMode = TextOverflowModes.Overflow;
            RectTransform textRect = textTmp.GetComponent<RectTransform>();
            textRect.anchorMin = Vector2.zero;
            textRect.anchorMax = Vector2.one;
            textRect.offsetMin = new Vector2(12f, 2f);
            textRect.offsetMax = new Vector2(-12f, -2f);

            var placeholderTmp = CreateTMP("Placeholder", placeholder, inputGO.transform, font, 17.5f, FontStyles.Italic, ModernUITheme.TextMuted, TextAlignmentOptions.Left);
            placeholderTmp.enableWordWrapping = false;
            RectTransform phRect = placeholderTmp.GetComponent<RectTransform>();
            phRect.anchorMin = Vector2.zero;
            phRect.anchorMax = Vector2.one;
            phRect.offsetMin = new Vector2(12f, 2f);
            phRect.offsetMax = new Vector2(-12f, -2f);

            TMP_InputField inputField = inputGO.AddComponent<TMP_InputField>();
            inputField.textViewport = inputRect;
            inputField.textComponent = textTmp;
            inputField.placeholder = placeholderTmp;
            inputField.caretColor = ModernUITheme.TextAccentCyan;
            inputField.customCaretColor = true;
            inputField.selectionColor = new Color(0.22f, 0.74f, 0.97f, 0.25f);

            return inputField;
        }

        private static Button CreateDialogButton(
            string name,
            string label,
            Transform parent,
            TMP_FontAsset font,
            Color bgColor,
            Color borderColor,
            UnityEngine.Events.UnityAction onClick)
        {
            GameObject btnGO = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button), typeof(LayoutElement));
            btnGO.transform.SetParent(parent, false);
            btnGO.GetComponent<Image>().color = bgColor;
            ModernUITheme.ApplyButtonOutline(btnGO, borderColor);

            var tmp = CreateTMP("Text", label, btnGO.transform, font, 19f, FontStyles.Bold, ModernUITheme.TextPrimary, TextAlignmentOptions.Center);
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
