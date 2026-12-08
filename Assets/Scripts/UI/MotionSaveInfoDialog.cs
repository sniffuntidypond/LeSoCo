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

        // 7 filename inputs + remaining required fields across all 9 field groups
        private TMP_InputField participantInput;
        private TMP_InputField expertiseInput;
        private TMP_InputField consentVersionInput;

        private TMP_InputField sessionInput;
        private TMP_InputField sessionDateTimeInput;
        private TMP_InputField venueSurfaceInput;
        private TMP_InputField operatorIdsInput;
        private TMP_InputField weatherInput;
        private TMP_InputField ballIdInput;

        private TMP_InputField trialInput;
        private TMP_InputField blockInput;
        private TMP_InputField variationExtremeInput;
        private TMP_InputField repetitionInput;

        private TMP_InputField footInput;
        private TMP_InputField approachSideInput;
        private TMP_InputField startMarkerCoordsInput;
        private TMP_InputField targetInput;

        private TMP_InputField actualZoneCoordsInput;
        private TMP_InputField outcomeResultInput;

        private TMP_InputField runUpTimestampInput;
        private TMP_InputField preparationTimestampInput;
        private TMP_InputField contactTimestampInput;
        private TMP_InputField kickEndTimestampInput;
        private TMP_InputField followThroughTimestampInput;
        private TMP_InputField annotatorConfidenceInput;

        private TMP_InputField sensorIdsLocationsInput;
        private TMP_InputField receiverIdsInput;
        private TMP_InputField appFirmwareVersionInput;
        private TMP_InputField calibrationIdInput;
        private TMP_InputField exportedFrameTimeInput;

        private TMP_InputField qcSlippageInput;
        private TMP_InputField qcDriftInput;
        private TMP_InputField qcDisconnectInput;
        private TMP_InputField qcDroppedFrameInput;
        private TMP_InputField qcSyncInput;
        private TMP_InputField qcRetakeReasonInput;

        private TMP_InputField rawBvhHashInput;
        private TMP_InputField videoFilenameHashInput;
        private TMP_InputField schemaInput;
        private TMP_InputField preprocessingCommitInput;

        private TextMeshProUGUI trialNamePreviewText;
        private ScrollRect formScrollRect;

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
            SetInputText(expertiseInput, meta.expertiseCriterion);
            SetInputText(consentVersionInput, meta.consentVersion);

            SetInputText(sessionInput, meta.sessionId);
            SetInputText(sessionDateTimeInput, meta.sessionDateTime);
            SetInputText(venueSurfaceInput, meta.venueSurface);
            SetInputText(operatorIdsInput, meta.operatorIds);
            SetInputText(weatherInput, meta.weather);
            SetInputText(ballIdInput, meta.ballId);

            SetInputText(trialInput, meta.trialId);
            SetInputText(blockInput, meta.natVarBlock);
            SetInputText(variationExtremeInput, meta.variationExtreme);
            SetInputText(repetitionInput, meta.repetition);

            SetInputText(footInput, meta.kickingFoot);
            SetInputText(approachSideInput, meta.approachSide);
            SetInputText(startMarkerCoordsInput, meta.startMarkerCoordinates);
            SetInputText(targetInput, meta.intendedZone);

            SetInputText(actualZoneCoordsInput, meta.actualZoneCoordinates);
            SetInputText(outcomeResultInput, meta.outcomeResult);

            SetInputText(runUpTimestampInput, meta.runUpTimestamp);
            SetInputText(preparationTimestampInput, meta.preparationTimestamp);
            SetInputText(contactTimestampInput, meta.contactTimestamp);
            SetInputText(kickEndTimestampInput, meta.kickEndTimestamp);
            SetInputText(followThroughTimestampInput, meta.followThroughTimestamp);
            SetInputText(annotatorConfidenceInput, meta.annotatorAndConfidence);

            SetInputText(sensorIdsLocationsInput, meta.sensorIdsLocations);
            SetInputText(receiverIdsInput, meta.receiverIds);
            SetInputText(appFirmwareVersionInput, meta.appFirmwareVersion);
            SetInputText(calibrationIdInput, meta.calibrationId);
            SetInputText(exportedFrameTimeInput, meta.exportedFrameTime);

            SetInputText(qcSlippageInput, meta.qcSlippage);
            SetInputText(qcDriftInput, meta.qcDrift);
            SetInputText(qcDisconnectInput, meta.qcDisconnect);
            SetInputText(qcDroppedFrameInput, meta.qcDroppedFrame);
            SetInputText(qcSyncInput, meta.qcSync);
            SetInputText(qcRetakeReasonInput, meta.qcRetakeExclusionReason);

            SetInputText(rawBvhHashInput, meta.rawBvhHash);
            SetInputText(videoFilenameHashInput, meta.videoFilenameHash);
            SetInputText(schemaInput, meta.metadataVersion);
            SetInputText(preprocessingCommitInput, meta.preprocessingCommitModelVersion);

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
                expertiseCriterion = GetInputText(expertiseInput, string.Empty),
                consentVersion = GetInputText(consentVersionInput, string.Empty),

                sessionId = GetInputText(sessionInput, "S01"),
                sessionDateTime = GetInputText(sessionDateTimeInput, string.Empty),
                venueSurface = GetInputText(venueSurfaceInput, string.Empty),
                operatorIds = GetInputText(operatorIdsInput, string.Empty),
                weather = GetInputText(weatherInput, string.Empty),
                ballId = GetInputText(ballIdInput, string.Empty),

                trialId = GetInputText(trialInput, "T03"),
                natVarBlock = GetInputText(blockInput, "NAT"),
                variationExtreme = GetInputText(variationExtremeInput, string.Empty),
                repetition = GetInputText(repetitionInput, string.Empty),

                kickingFoot = GetInputText(footInput, "R"),
                approachSide = GetInputText(approachSideInput, string.Empty),
                startMarkerCoordinates = GetInputText(startMarkerCoordsInput, string.Empty),
                intendedZone = GetInputText(targetInput, "UR"),

                actualZoneCoordinates = GetInputText(actualZoneCoordsInput, string.Empty),
                outcomeResult = GetInputText(outcomeResultInput, string.Empty),

                runUpTimestamp = GetInputText(runUpTimestampInput, string.Empty),
                preparationTimestamp = GetInputText(preparationTimestampInput, string.Empty),
                contactTimestamp = GetInputText(contactTimestampInput, string.Empty),
                kickEndTimestamp = GetInputText(kickEndTimestampInput, string.Empty),
                followThroughTimestamp = GetInputText(followThroughTimestampInput, string.Empty),
                annotatorAndConfidence = GetInputText(annotatorConfidenceInput, string.Empty),

                sensorIdsLocations = GetInputText(sensorIdsLocationsInput, string.Empty),
                receiverIds = GetInputText(receiverIdsInput, string.Empty),
                appFirmwareVersion = GetInputText(appFirmwareVersionInput, string.Empty),
                calibrationId = GetInputText(calibrationIdInput, string.Empty),
                exportedFrameTime = GetInputText(exportedFrameTimeInput, string.Empty),

                qcSlippage = GetInputText(qcSlippageInput, string.Empty),
                qcDrift = GetInputText(qcDriftInput, string.Empty),
                qcDisconnect = GetInputText(qcDisconnectInput, string.Empty),
                qcDroppedFrame = GetInputText(qcDroppedFrameInput, string.Empty),
                qcSync = GetInputText(qcSyncInput, string.Empty),
                qcRetakeExclusionReason = GetInputText(qcRetakeReasonInput, string.Empty),

                rawBvhHash = GetInputText(rawBvhHashInput, string.Empty),
                videoFilenameHash = GetInputText(videoFilenameHashInput, string.Empty),
                metadataVersion = GetInputText(schemaInput, "1.0"),
                preprocessingCommitModelVersion = GetInputText(preprocessingCommitInput, string.Empty)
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

            // 2. Centered Compact Dialog Box (Picture 1 layout in LeSoCo Dark UI Theme)
            GameObject dialogGO = new GameObject("Dialog_Window", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            dialogGO.transform.SetParent(overlayRoot.transform, false);
            RectTransform dialogRect = dialogGO.GetComponent<RectTransform>();
            dialogRect.anchorMin = new Vector2(0.5f, 0.5f);
            dialogRect.anchorMax = new Vector2(0.5f, 0.5f);
            dialogRect.pivot = new Vector2(0.5f, 0.5f);
            dialogRect.anchoredPosition = Vector2.zero;
            dialogRect.sizeDelta = new Vector2(560f, 510f);
            Image dialogImg = dialogGO.GetComponent<Image>();

            ModernUITheme.ApplyAppleRoundedCard(dialogGO, ModernUITheme.PanelBg, ModernUITheme.PanelBorder, addShadow: true);

            // 3. Header Section (aligned with input column, Picture 1 style)
            var headerTitle = CreateTMP(
                "Header_Title",
                "Create Motion File's Trial Name",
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
            hTitleRect.offsetMin = new Vector2(158f, -52f);
            hTitleRect.offsetMax = new Vector2(-28f, -22f);

            var instructionTmp = CreateTMP(
                "Instruction_Label",
                "Enter the trial information:",
                dialogGO.transform,
                font,
                14.5f,
                FontStyles.Normal,
                ModernUITheme.TextSecondary,
                TextAlignmentOptions.Left);
            RectTransform instRect = instructionTmp.GetComponent<RectTransform>();
            instRect.anchorMin = new Vector2(0f, 1f);
            instRect.anchorMax = new Vector2(1f, 1f);
            instRect.pivot = new Vector2(0.5f, 1f);
            instRect.offsetMin = new Vector2(158f, -76f);
            instRect.offsetMax = new Vector2(-28f, -54f);

            // Live Trial Name Preview text line
            trialNamePreviewText = CreateTMP(
                "TrialName_Preview",
                "<color=#94A3B8>Trial Name:</color>  <color=#38BDF8><b>PK_EXP01_S01_NAT_R_UR_T03_v1.0</b></color>",
                dialogGO.transform,
                font,
                14.5f,
                FontStyles.Normal,
                ModernUITheme.TextPrimary,
                TextAlignmentOptions.Left);
            RectTransform previewRect = trialNamePreviewText.GetComponent<RectTransform>();
            previewRect.anchorMin = new Vector2(0f, 1f);
            previewRect.anchorMax = new Vector2(1f, 1f);
            previewRect.pivot = new Vector2(0.5f, 1f);
            previewRect.offsetMin = new Vector2(158f, -104f);
            previewRect.offsetMax = new Vector2(-28f, -78f);

            // 5. Scrollable Form Container covering all 9 Field Groups
            GameObject scrollGO = new GameObject("Form_ScrollView", typeof(RectTransform), typeof(Image), typeof(ScrollRect), typeof(RectMask2D));
            scrollGO.transform.SetParent(dialogGO.transform, false);
            Image scrollBgImg = scrollGO.GetComponent<Image>();
            scrollBgImg.color = new Color(0f, 0f, 0f, 0f);
            scrollBgImg.raycastTarget = true;

            RectTransform scrollRectTransform = scrollGO.GetComponent<RectTransform>();
            scrollRectTransform.anchorMin = new Vector2(0f, 0f);
            scrollRectTransform.anchorMax = new Vector2(1f, 1f);
            scrollRectTransform.offsetMin = new Vector2(28f, 76f);
            scrollRectTransform.offsetMax = new Vector2(-20f, -118f);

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
            sbRect.offsetMax = new Vector2(-10f, -122f);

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

            // Identity
            CreateGroupHeader(formContainerGO.transform, font, "Identity");
            participantInput    = CreateFormRow(formContainerGO.transform, font, "Participant:", "EXP01", OnTrialNameComponentChanged);
            expertiseInput      = CreateFormRow(formContainerGO.transform, font, "Expertise:", "e.g. Varsity / Pro");
            consentVersionInput = CreateFormRow(formContainerGO.transform, font, "Consent Ver.:", "e.g. v1.0");

            // Session
            CreateGroupHeader(formContainerGO.transform, font, "Session");
            sessionInput         = CreateFormRow(formContainerGO.transform, font, "Session:", "S01", OnTrialNameComponentChanged);
            sessionDateTimeInput = CreateFormRow(formContainerGO.transform, font, "Date / Time:", "YYYY-MM-DD HH:mm");
            venueSurfaceInput    = CreateFormRow(formContainerGO.transform, font, "Venue / Surface:", "e.g. Pitch A / Turf");
            operatorIdsInput     = CreateFormRow(formContainerGO.transform, font, "Operator IDs:", "e.g. OP01, OP02");
            weatherInput         = CreateFormRow(formContainerGO.transform, font, "Weather:", "e.g. Clear 22C");
            ballIdInput          = CreateFormRow(formContainerGO.transform, font, "Ball ID:", "e.g. BALL_01");

            // Trial
            CreateGroupHeader(formContainerGO.transform, font, "Trial");
            trialInput            = CreateFormRow(formContainerGO.transform, font, "Trial:", "T03", OnTrialNameComponentChanged);
            blockInput            = CreateFormRow(formContainerGO.transform, font, "Block:", "NAT", OnTrialNameComponentChanged);
            variationExtremeInput = CreateFormRow(formContainerGO.transform, font, "Variation:", "e.g. Extreme / Normal");
            repetitionInput       = CreateFormRow(formContainerGO.transform, font, "Repetition:", "e.g. 1");

            // Context
            CreateGroupHeader(formContainerGO.transform, font, "Context");
            footInput              = CreateFormRow(formContainerGO.transform, font, "Foot:", "R", OnTrialNameComponentChanged);
            approachSideInput      = CreateFormRow(formContainerGO.transform, font, "Approach Side:", "e.g. Left / Center");
            startMarkerCoordsInput = CreateFormRow(formContainerGO.transform, font, "Start Marker:", "e.g. (0.0, 0.0)");
            targetInput            = CreateFormRow(formContainerGO.transform, font, "Target:", "UR", OnTrialNameComponentChanged);

            // Outcome
            CreateGroupHeader(formContainerGO.transform, font, "Outcome");
            actualZoneCoordsInput = CreateFormRow(formContainerGO.transform, font, "Actual Zone:", "e.g. UR (1.2, 1.8)");
            outcomeResultInput    = CreateFormRow(formContainerGO.transform, font, "Result:", "goal / save / post / wide / high");

            // Events
            CreateGroupHeader(formContainerGO.transform, font, "Events");
            runUpTimestampInput         = CreateFormRow(formContainerGO.transform, font, "Run-up:", "Timestamp (s)");
            preparationTimestampInput   = CreateFormRow(formContainerGO.transform, font, "Preparation:", "Timestamp (s)");
            contactTimestampInput       = CreateFormRow(formContainerGO.transform, font, "Contact:", "Timestamp (s)");
            kickEndTimestampInput       = CreateFormRow(formContainerGO.transform, font, "Kick-end:", "Timestamp (s)");
            followThroughTimestampInput = CreateFormRow(formContainerGO.transform, font, "Follow-through:", "Timestamp (s)");
            annotatorConfidenceInput    = CreateFormRow(formContainerGO.transform, font, "Annotator / Conf.:", "e.g. AN01 (0.95)");

            // Capture
            CreateGroupHeader(formContainerGO.transform, font, "Capture");
            sensorIdsLocationsInput = CreateFormRow(formContainerGO.transform, font, "12 Sensor IDs:", "IDs / locations");
            receiverIdsInput        = CreateFormRow(formContainerGO.transform, font, "Receiver IDs:", "e.g. RX01");
            appFirmwareVersionInput = CreateFormRow(formContainerGO.transform, font, "App / Firmware:", "e.g. LeSoCo v1.3.10");
            calibrationIdInput      = CreateFormRow(formContainerGO.transform, font, "Calibration ID:", "e.g. CAL_01");
            exportedFrameTimeInput  = CreateFormRow(formContainerGO.transform, font, "Exported Time:", "Frame / timestamp");

            // QC
            CreateGroupHeader(formContainerGO.transform, font, "QC");
            qcSlippageInput     = CreateFormRow(formContainerGO.transform, font, "Slippage:", "None / notes");
            qcDriftInput        = CreateFormRow(formContainerGO.transform, font, "Drift:", "None / notes");
            qcDisconnectInput   = CreateFormRow(formContainerGO.transform, font, "Disconnect:", "None / notes");
            qcDroppedFrameInput = CreateFormRow(formContainerGO.transform, font, "Dropped-frame:", "0 / notes");
            qcSyncInput         = CreateFormRow(formContainerGO.transform, font, "Sync:", "OK / offset");
            qcRetakeReasonInput = CreateFormRow(formContainerGO.transform, font, "Retake / Excl.:", "Keep / reason");

            // Traceability
            CreateGroupHeader(formContainerGO.transform, font, "Traceability");
            rawBvhHashInput         = CreateFormRow(formContainerGO.transform, font, "Raw BVH Hash:", "SHA-256 / hash");
            videoFilenameHashInput  = CreateFormRow(formContainerGO.transform, font, "Video File / Hash:", "Filename / hash");
            schemaInput             = CreateFormRow(formContainerGO.transform, font, "Schema:", "1.0", OnTrialNameComponentChanged);
            preprocessingCommitInput = CreateFormRow(formContainerGO.transform, font, "Preproc. Commit:", "Commit / model ver.");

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
            ringRect.offsetMin = new Vector2(leftOffset - 2f, 0f);
            ringRect.offsetMax = new Vector2(rightOffset + 2f, 0f);
            Image ringImg = ringGO.GetComponent<Image>();
            ringImg.sprite = ModernUITheme.GetVectorCardSprite();
            ringImg.type = Image.Type.Sliced;
            ringImg.pixelsPerUnitMultiplier = 0.65f;
            ringImg.color = ModernUITheme.InputBorder;
            ringImg.raycastTarget = false;

            GameObject inputGO = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(RectMask2D));
            inputGO.transform.SetParent(parent, false);
            RectTransform inputRect = inputGO.GetComponent<RectTransform>();
            inputRect.anchorMin = new Vector2(0f, 0f);
            inputRect.anchorMax = new Vector2(1f, 1f);
            inputRect.offsetMin = new Vector2(leftOffset, 2f);
            inputRect.offsetMax = new Vector2(rightOffset, -2f);

            Image inputBgImg = inputGO.GetComponent<Image>();
            inputBgImg.sprite = ModernUITheme.GetVectorCardSprite();
            inputBgImg.type = Image.Type.Sliced;
            inputBgImg.pixelsPerUnitMultiplier = 0.75f;
            inputBgImg.color = ModernUITheme.InputBg;

            var textTmp = CreateTMP("Text", "", inputGO.transform, font, 16f, FontStyles.Normal, ModernUITheme.TextPrimary, TextAlignmentOptions.Left);
            textTmp.enableWordWrapping = false;
            textTmp.overflowMode = TextOverflowModes.Overflow;
            RectTransform textRect = textTmp.GetComponent<RectTransform>();
            textRect.anchorMin = Vector2.zero;
            textRect.anchorMax = Vector2.one;
            textRect.offsetMin = new Vector2(12f, 2f);
            textRect.offsetMax = new Vector2(-34f, -2f);

            var placeholderTmp = CreateTMP("Placeholder", placeholder, inputGO.transform, font, 15.5f, FontStyles.Italic, ModernUITheme.TextMuted, TextAlignmentOptions.Left);
            placeholderTmp.enableWordWrapping = false;
            RectTransform phRect = placeholderTmp.GetComponent<RectTransform>();
            phRect.anchorMin = Vector2.zero;
            phRect.anchorMax = Vector2.one;
            phRect.offsetMin = new Vector2(12f, 2f);
            phRect.offsetMax = new Vector2(-34f, -2f);

            TMP_InputField inputField = inputGO.AddComponent<TMP_InputField>();
            inputField.textViewport = inputRect;
            inputField.textComponent = textTmp;
            inputField.placeholder = placeholderTmp;
            inputField.caretColor = ModernUITheme.TextAccentCyan;
            inputField.customCaretColor = true;
            inputField.selectionColor = new Color(0.22f, 0.74f, 0.97f, 0.25f);

            // Circular Clear ('×') button inside right edge (Picture 1 style)
            GameObject clearGO = new GameObject("Clear_Btn", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
            clearGO.transform.SetParent(inputGO.transform, false);
            RectTransform clearRect = clearGO.GetComponent<RectTransform>();
            clearRect.anchorMin = new Vector2(1f, 0.5f);
            clearRect.anchorMax = new Vector2(1f, 0.5f);
            clearRect.pivot = new Vector2(1f, 0.5f);
            clearRect.anchoredPosition = new Vector2(-8f, 0f);
            clearRect.sizeDelta = new Vector2(18f, 18f);

            Image clearImg = clearGO.GetComponent<Image>();
            clearImg.sprite = ModernUITheme.GetVectorCircleSprite();
            clearImg.color = new Color(0.58f, 0.64f, 0.72f, 0.85f);

            var clearTmp = CreateTMP("Text", "\u00D7", clearGO.transform, font, 14f, FontStyles.Bold, new Color(0.10f, 0.12f, 0.16f, 1f), TextAlignmentOptions.Center);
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
            Color focusColor = new Color(0.15f, 0.52f, 0.96f, 0.95f);
            inputField.onSelect.AddListener(_ => ringImg.color = focusColor);
            inputField.onDeselect.AddListener(_ => ringImg.color = ModernUITheme.InputBorder);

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
