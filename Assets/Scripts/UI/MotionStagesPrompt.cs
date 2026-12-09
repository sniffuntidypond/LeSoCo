using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using LeSoCo.Serialization;
using LeSoCo.PoseAssess;

namespace LeSoCo.UI
{
    /// <summary>
    /// Modal pop-up dialog displayed at the TOP of the Coach Dashboard when returning from the Motion Editor
    /// after the user clicks "AUTO DETECT". Visually summarizes all 4 biomechanical motion stages
    /// (Run, Preparation, Kick, and Follow-Through) with distinct color coding, frame boundaries,
    /// durations, and key performance metrics.
    /// </summary>
    public class MotionStagesPrompt : MonoBehaviour
    {
        public static MotionStagesPrompt Instance { get; private set; }
        public static bool IsOpen => Instance != null && Instance.overlayRoot != null && Instance.overlayRoot.activeSelf;

        private GameObject overlayRoot;
        private CanvasGroup overlayCanvasGroup;
        private RectTransform cardRect;
        private TextMeshProUGUI headerTitleText;
        private TextMeshProUGUI badgeSummaryText;

        // Stage row text readouts
        private TextMeshProUGUI runRangeText;
        private TextMeshProUGUI runMetricsText;
        private Image runAccentBar;
        private TextMeshProUGUI runBadgeText;

        private TextMeshProUGUI prepRangeText;
        private TextMeshProUGUI prepMetricsText;
        private Image prepAccentBar;
        private TextMeshProUGUI prepBadgeText;

        private TextMeshProUGUI kickRangeText;
        private TextMeshProUGUI kickMetricsText;
        private Image kickAccentBar;
        private TextMeshProUGUI kickBadgeText;

        private TextMeshProUGUI followRangeText;
        private TextMeshProUGUI followMetricsText;
        private Image followAccentBar;
        private TextMeshProUGUI followBadgeText;

        private Button confirmButton;
        private Button closeButton;

        private Action onDismissCallback;
        private Coroutine fadeCoroutine;

        // Target anchored position at the top of the screen
        private static readonly Vector2 TargetTopPosition = new Vector2(0f, -16f);

        // Color coding constants matching user guidelines:
        // Red for Run, Yellow for Preparation, Green for Kick, Blue for Follow-Through
        public static readonly Color ColorRun = new Color(0.94f, 0.27f, 0.27f, 1f);          // #EF4444 Red
        public static readonly Color ColorPreparation = new Color(0.96f, 0.72f, 0.15f, 1f);  // #F59E0B / #FBBF24 Yellow/Gold
        public static readonly Color ColorKick = new Color(0.16f, 0.82f, 0.35f, 1f);         // #22C55E Vibrant Green
        public static readonly Color ColorFollow = new Color(0.23f, 0.51f, 0.96f, 1f);       // #3B82F6 Royal Blue
        public static readonly Color ColorMuted = new Color(0.40f, 0.46f, 0.54f, 1f);        // #64748B Muted Slate

        /// <summary>
        /// Displays the Auto-Detected Motion Stages modal at the top of the active workspace Canvas.
        /// </summary>
        public static void Show(LeSoCoClip clip = null, KickStageDetectionResult result = null, Action onDismiss = null)
        {
            Canvas rootCanvas = FindActiveRootCanvas();
            if (rootCanvas == null)
            {
                Debug.LogWarning("[MotionStagesPrompt] Could not find an active Canvas to display the motion stages pop-up.");
                return;
            }

            if (Instance == null)
            {
                GameObject hostGO = new GameObject("MotionStagesPrompt_Manager");
                hostGO.transform.SetParent(rootCanvas.transform, false);
                Instance = hostGO.AddComponent<MotionStagesPrompt>();
            }
            else if (Instance.transform.parent != rootCanvas.transform)
            {
                Instance.transform.SetParent(rootCanvas.transform, false);
            }

            Instance.Present(rootCanvas, clip, result, onDismiss);
        }

        /// <summary>
        /// Immediately dismisses the pop-up modal if currently open.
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

            // Hotkeys: Escape, Return, or Space dismisses the modal dialog
            if (Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.Space))
            {
                OnDismissClicked();
            }
        }

        private void Present(Canvas rootCanvas, LeSoCoClip clip, KickStageDetectionResult result, Action onDismiss)
        {
            SaveReminderPrompt.Dismiss();
            MotionSavedPrompt.Dismiss();

            EnsureUIBuilt(rootCanvas);
            onDismissCallback = onDismiss;

            // If result was not supplied, calculate from clip frames if available
            if (result == null && clip != null)
            {
                var frames = clip.ToRuntimeFrames(useRaw: false);
                if (frames != null && frames.Count >= 10)
                {
                    float fps = clip.metadata != null && clip.metadata.fps > 0 ? clip.metadata.fps : 60f;
                    result = KickStageDetector.DetectStages(frames, fps, KickLegPreference.AutoDetect);
                }
            }

            PopulateStageData(clip, result);

            transform.SetAsLastSibling();
            overlayRoot.SetActive(true);
            overlayRoot.transform.SetAsLastSibling();

            if (fadeCoroutine != null) StopCoroutine(fadeCoroutine);
            fadeCoroutine = StartCoroutine(AnimateFadeIn());
        }

        private void PopulateStageData(LeSoCoClip clip, KickStageDetectionResult result)
        {
            string clipTitle = !string.IsNullOrEmpty(clip?.metadata?.title) ? clip.metadata.title : "Active Motion Recording";
            int totalFrames = clip?.metadata?.frameCount ?? result?.totalFrameCount ?? 0;
            float fps = clip?.metadata?.fps ?? 60f;
            if (fps <= 0f) fps = 60f;
            float totalDuration = totalFrames > 0 ? (float)totalFrames / fps : (result?.totalDurationSeconds ?? 0f);

            string legText = result != null && result.identifiedKickingLeg == KickLegPreference.LeftLeg ? "Left-Foot Kick" : "Right-Foot Kick";
            int stagesCount = 0;
            if (result != null)
            {
                if (result.isRunDetected) stagesCount++;
                if (result.isPreparationDetected) stagesCount++;
                if (result.isKickDetected) stagesCount++;
                if (result.isFollowThroughDetected) stagesCount++;
            }

            // Summary Subtitle Badge
            if (badgeSummaryText != null)
            {
                badgeSummaryText.text =
                    $"<b><color=#F5F7FA>{clipTitle}</color></b>   •   <b>{totalFrames} Frames ({totalDuration:F2}s @ {fps:F0} FPS)</b>   •   <color=#38BDF8><b>{legText}</b></color>   •   <color=#34D399><b>{stagesCount}/4 Stages Detected</b></color>";
            }

            // 1. RUN (RED)
            if (result != null && result.isRunDetected)
            {
                float runDur = (float)Mathf.Max(1, result.runEndFrame - result.runStartFrame) / fps;
                if (runBadgeText != null) runBadgeText.text = "<color=#EF4444><b>🔴 RUN</b></color>";
                if (runRangeText != null) runRangeText.text = $"<color=#F5F7FA>Frames {result.runStartFrame} – {result.runEndFrame}</color>  <color=#94A3B8>({runDur:F2}s)</color>";
                if (runMetricsText != null)
                {
                    runMetricsText.text =
                        $"Peak Speed: <color=#EF4444><b>{result.runPeakSpeedMs:F1} m/s</b></color> ({result.runPeakSpeedMs * 3.6f:F1} km/h)   •   Cadence: <b>{result.runCadenceSpm:F0} spm</b>   •   Steps: <b>{result.runStepCount}</b>   •   Arm-Leg Sync: <b>{result.runArmLegSyncScore:F0}%</b>";
                }
                if (runAccentBar != null) runAccentBar.color = ColorRun;
            }
            else
            {
                if (runBadgeText != null) runBadgeText.text = "<color=#64748B>⚪ RUN</color>";
                if (runRangeText != null) runRangeText.text = "<color=#64748B>Not Detected</color>";
                if (runMetricsText != null) runMetricsText.text = "<color=#64748B>No cyclic forward running approach gait detected before preparation.</color>";
                if (runAccentBar != null) runAccentBar.color = ColorMuted;
            }

            // 2. PREPARATION (YELLOW/GOLD)
            if (result != null && result.isPreparationDetected)
            {
                float prepDur = (float)Mathf.Max(1, result.prepEndFrame - result.prepStartFrame) / fps;
                if (prepBadgeText != null) prepBadgeText.text = "<color=#FBBF24><b>🟡 PREPARATION</b></color>";
                if (prepRangeText != null) prepRangeText.text = $"<color=#F5F7FA>Frames {result.prepStartFrame} – {result.prepEndFrame}</color>  <color=#94A3B8>({prepDur:F2}s)</color>";
                if (prepMetricsText != null)
                {
                    prepMetricsText.text =
                        $"Knee Flexion Bend: <color=#FBBF24><b>{result.prepMaxKneeFlexionBendDeg:F0}°</b></color> (Interior: {result.prepMinInteriorKneeAngleDeg:F0}°)   •   Plant Foot Stability: <b>{result.prepPlantStabilityScore:F0}%</b>   •   Hip Ext: <b>{result.prepHipExtensionDeg:F0}°</b>";
                }
                if (prepAccentBar != null) prepAccentBar.color = ColorPreparation;
            }
            else
            {
                if (prepBadgeText != null) prepBadgeText.text = "<color=#64748B>⚪ PREPARATION</color>";
                if (prepRangeText != null) prepRangeText.text = "<color=#64748B>Not Detected</color>";
                if (prepMetricsText != null) prepMetricsText.text = "<color=#64748B>No plant foot anchoring or backswing flexion detected before kick.</color>";
                if (prepAccentBar != null) prepAccentBar.color = ColorMuted;
            }

            // 3. KICK (GREEN)
            if (result != null && result.isKickDetected)
            {
                float kickDur = (float)Mathf.Max(1, result.kickEndFrame - result.kickStartFrame) / fps;
                if (kickBadgeText != null) kickBadgeText.text = "<color=#22C55E><b>🟢 KICK (STRIKE)</b></color>";
                if (kickRangeText != null) kickRangeText.text = $"<color=#F5F7FA>Frames {result.kickStartFrame} – {result.kickEndFrame}</color>  <color=#94A3B8>({kickDur:F2}s)</color>   •   <color=#34D399>Impact: F{result.kickImpactFrame}</color>";
                if (kickMetricsText != null)
                {
                    kickMetricsText.text =
                        $"Strike Velocity: <color=#22C55E><b>{result.kickContactSpeedMs:F1} m/s</b></color> ({result.kickContactSpeedMs * 3.6f:F1} km/h)   •   Knee Snap: <b>{result.kickKneeSnapAngVelDegPerSec:F0}°/s</b>   •   Knee Angle: <b>{result.kickKneeAngleDeg:F0}°</b>";
                }
                if (kickAccentBar != null) kickAccentBar.color = ColorKick;
            }
            else
            {
                if (kickBadgeText != null) kickBadgeText.text = "<color=#64748B>⚪ KICK</color>";
                if (kickRangeText != null) kickRangeText.text = "<color=#64748B>Not Detected</color>";
                if (kickMetricsText != null) kickMetricsText.text = "<color=#64748B>No forward foot strike acceleration or ball contact detected.</color>";
                if (kickAccentBar != null) kickAccentBar.color = ColorMuted;
            }

            // 4. FOLLOW-THROUGH (BLUE)
            bool hasFollow = result != null && result.isFollowThroughDetected;
            if (hasFollow)
            {
                float followDur = (float)Mathf.Max(1, result.followThrough.endFrame - result.followThrough.startFrame) / fps;
                if (followBadgeText != null) followBadgeText.text = "<color=#3B82F6><b>🔵 FOLLOW-THROUGH</b></color>";
                if (followRangeText != null) followRangeText.text = $"<color=#F5F7FA>Frames {result.followThrough.startFrame} – {result.followThrough.endFrame}</color>  <color=#94A3B8>({followDur:F2}s)</color>";
                if (followMetricsText != null)
                {
                    string decelInfo = result.followDecelerationScore > 0f ? $"{result.followDecelerationScore:F0}%" : "Controlled Extension";
                    followMetricsText.text =
                        $"Apex Foot Height: <color=#3B82F6><b>{result.followThrough.followThroughApexHeightMeters:F2} m</b></color>   •   Pelvic Rotation: <b>{Mathf.Abs(result.followThrough.pelvicRotationDeg):F0}°</b>   •   Deceleration: <b>{decelInfo}</b>";
                }
                if (followAccentBar != null) followAccentBar.color = ColorFollow;
            }
            else
            {
                if (followBadgeText != null) followBadgeText.text = "<color=#64748B>⚪ FOLLOW-THROUGH</color>";
                if (followRangeText != null) followRangeText.text = "<color=#64748B>Not Detected</color>";
                if (followMetricsText != null) followMetricsText.text = "<color=#64748B>No follow-through extension or post-strike apex detected.</color>";
                if (followAccentBar != null) followAccentBar.color = ColorMuted;
            }
        }

        private IEnumerator AnimateFadeIn()
        {
            if (overlayCanvasGroup == null) yield break;
            overlayCanvasGroup.alpha = 0f;

            Vector2 startPos = TargetTopPosition + new Vector2(0f, 30f);
            if (cardRect != null)
            {
                cardRect.anchoredPosition = startPos;
            }

            float duration = 0.20f;
            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                float ease = 1f - Mathf.Pow(1f - t, 3f); // Ease-out cubic

                overlayCanvasGroup.alpha = ease;
                if (cardRect != null)
                {
                    cardRect.anchoredPosition = Vector2.Lerp(startPos, TargetTopPosition, ease);
                }
                yield return null;
            }

            overlayCanvasGroup.alpha = 1f;
            if (cardRect != null)
            {
                cardRect.anchoredPosition = TargetTopPosition;
            }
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
        }

        private void OnDismissClicked()
        {
            var cb = onDismissCallback;
            HideImmediate();
            cb?.Invoke();
        }

        private void EnsureUIBuilt(Canvas rootCanvas)
        {
            if (overlayRoot != null) return;

            TMP_FontAsset font = ResolveSceneFont(rootCanvas);

            RectTransform hostRect = gameObject.GetComponent<RectTransform>();
            if (hostRect == null) hostRect = gameObject.AddComponent<RectTransform>();
            hostRect.anchorMin = Vector2.zero;
            hostRect.anchorMax = Vector2.one;
            hostRect.offsetMin = Vector2.zero;
            hostRect.offsetMax = Vector2.zero;

            // 1. Fullscreen Backdrop Scrim (Soft ambient tint, clicking dismisses)
            overlayRoot = new GameObject("MotionStages_Overlay", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(CanvasGroup), typeof(Button));
            overlayRoot.transform.SetParent(transform, false);
            RectTransform overlayRect = overlayRoot.GetComponent<RectTransform>();
            overlayRect.anchorMin = Vector2.zero;
            overlayRect.anchorMax = Vector2.one;
            overlayRect.offsetMin = Vector2.zero;
            overlayRect.offsetMax = Vector2.zero;

            Image scrimImg = overlayRoot.GetComponent<Image>();
            scrimImg.color = new Color(0.02f, 0.04f, 0.08f, 0.35f); // Subtle scrim so 3D pitch/sky remains visible
            scrimImg.raycastTarget = true;

            Button scrimBtn = overlayRoot.GetComponent<Button>();
            scrimBtn.transition = Selectable.Transition.None;
            scrimBtn.onClick.AddListener(OnDismissClicked);

            overlayCanvasGroup = overlayRoot.GetComponent<CanvasGroup>();
            overlayCanvasGroup.interactable = true;
            overlayCanvasGroup.blocksRaycasts = true;

            // 2. Modal Card Positioned At The TOP Center (648w x 415h)
            GameObject cardGO = new GameObject("Stages_Card", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            cardGO.transform.SetParent(overlayRoot.transform, false);
            cardRect = cardGO.GetComponent<RectTransform>();
            cardRect.anchorMin = new Vector2(0.5f, 1f); // Anchored to TOP Center
            cardRect.anchorMax = new Vector2(0.5f, 1f);
            cardRect.pivot = new Vector2(0.5f, 1f);
            cardRect.anchoredPosition = TargetTopPosition;
            cardRect.sizeDelta = new Vector2(648f, 415f);
            Image cardImg = cardGO.GetComponent<Image>();
            cardImg.raycastTarget = true; // Blocks clicks from propagating to the dismiss scrim behind

            // 3. Header Bar
            GameObject headerGO = new GameObject("Header_Bar", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            headerGO.transform.SetParent(cardGO.transform, false);
            RectTransform headerRect = headerGO.GetComponent<RectTransform>();
            headerRect.anchorMin = new Vector2(0f, 1f);
            headerRect.anchorMax = new Vector2(1f, 1f);
            headerRect.pivot = new Vector2(0.5f, 1f);
            headerRect.anchoredPosition = Vector2.zero;
            headerRect.sizeDelta = new Vector2(0f, 40f);

            ModernUITheme.ApplyPanelStyling(cardGO, cardImg, headerGO);

            // Left Target Icon Badge
            GameObject iconBadgeGO = new GameObject("Target_Icon_Badge", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            iconBadgeGO.transform.SetParent(headerGO.transform, false);
            RectTransform iconBadgeRect = iconBadgeGO.GetComponent<RectTransform>();
            iconBadgeRect.anchorMin = new Vector2(0f, 0.5f);
            iconBadgeRect.anchorMax = new Vector2(0f, 0.5f);
            iconBadgeRect.pivot = new Vector2(0f, 0.5f);
            iconBadgeRect.anchoredPosition = new Vector2(12f, 0f);
            iconBadgeRect.sizeDelta = new Vector2(24f, 24f);
            iconBadgeGO.GetComponent<Image>().color = new Color(0.12f, 0.42f, 0.52f, 1f);
            ModernUITheme.ApplyButtonOutline(iconBadgeGO, new Color(0.22f, 0.74f, 0.97f, 0.55f));

            var iconTmp = CreateTMP("IconText", "4S", iconBadgeGO.transform, font, 10f, FontStyles.Bold, Color.white, TextAlignmentOptions.Center);
            StretchFull(iconTmp.GetComponent<RectTransform>());

            // Header Title
            headerTitleText = CreateTMP("Header_Title", "AUTO-DETECTED MOTION STAGES", headerGO.transform, font, 14f, FontStyles.Bold, ModernUITheme.TextPrimary, TextAlignmentOptions.Left);
            RectTransform hTitleRect = headerTitleText.GetComponent<RectTransform>();
            hTitleRect.anchorMin = new Vector2(0f, 0f);
            hTitleRect.anchorMax = new Vector2(1f, 1f);
            hTitleRect.offsetMin = new Vector2(44f, 0f);
            hTitleRect.offsetMax = new Vector2(-44f, 0f);

            // Close Button ('×')
            GameObject closeGO = new GameObject("Close_Btn", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
            closeGO.transform.SetParent(headerGO.transform, false);
            RectTransform closeRect = closeGO.GetComponent<RectTransform>();
            closeRect.anchorMin = new Vector2(1f, 0.5f);
            closeRect.anchorMax = new Vector2(1f, 0.5f);
            closeRect.pivot = new Vector2(1f, 0.5f);
            closeRect.anchoredPosition = new Vector2(-10f, 0f);
            closeRect.sizeDelta = new Vector2(24f, 24f);
            closeGO.GetComponent<Image>().color = ModernUITheme.BtnSlateDark;
            ModernUITheme.ApplyButtonOutline(closeGO, ModernUITheme.BtnSlateBorder);
            closeButton = closeGO.GetComponent<Button>();
            closeButton.onClick.AddListener(OnDismissClicked);

            var closeTmp = CreateTMP("Text", "\u00D7", closeGO.transform, font, 16f, FontStyles.Bold, ModernUITheme.TextSecondary, TextAlignmentOptions.Center);
            StretchFull(closeTmp.GetComponent<RectTransform>());

            // 4. Subtitle Summary Badge
            GameObject summaryCardGO = new GameObject("Summary_Badge", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            summaryCardGO.transform.SetParent(cardGO.transform, false);
            RectTransform summaryRect = summaryCardGO.GetComponent<RectTransform>();
            summaryRect.anchorMin = new Vector2(0f, 1f);
            summaryRect.anchorMax = new Vector2(1f, 1f);
            summaryRect.pivot = new Vector2(0.5f, 1f);
            summaryRect.offsetMin = new Vector2(14f, -72f);
            summaryRect.offsetMax = new Vector2(-14f, -46f);
            summaryCardGO.GetComponent<Image>().color = ModernUITheme.CardBg;
            ModernUITheme.ApplyCardOutline(summaryCardGO, ModernUITheme.CardBorder);

            badgeSummaryText = CreateTMP("Summary_Text", "", summaryCardGO.transform, font, 11f, FontStyles.Normal, ModernUITheme.TextPrimary, TextAlignmentOptions.Center);
            StretchFull(badgeSummaryText.GetComponent<RectTransform>());

            // 5. 4 Color-Coded Motion Stages (Red, Yellow, Green, Blue)
            float startY = -78f;
            float rowHeight = 65f;
            float rowSpacing = 6f;

            // Row 1: RUN (RED)
            CreateStageCard(cardGO.transform, font, startY, rowHeight, ColorRun, "🔴 RUN",
                out runAccentBar, out runBadgeText, out runRangeText, out runMetricsText);

            // Row 2: PREPARATION (YELLOW/GOLD)
            CreateStageCard(cardGO.transform, font, startY - (rowHeight + rowSpacing), rowHeight, ColorPreparation, "🟡 PREPARATION",
                out prepAccentBar, out prepBadgeText, out prepRangeText, out prepMetricsText);

            // Row 3: KICK (GREEN)
            CreateStageCard(cardGO.transform, font, startY - 2 * (rowHeight + rowSpacing), rowHeight, ColorKick, "🟢 KICK (STRIKE)",
                out kickAccentBar, out kickBadgeText, out kickRangeText, out kickMetricsText);

            // Row 4: FOLLOW-THROUGH (BLUE)
            CreateStageCard(cardGO.transform, font, startY - 3 * (rowHeight + rowSpacing), rowHeight, ColorFollow, "🔵 FOLLOW-THROUGH",
                out followAccentBar, out followBadgeText, out followRangeText, out followMetricsText);

            // 6. Footer Button
            GameObject btnGO = new GameObject("Confirm_Btn", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
            btnGO.transform.SetParent(cardGO.transform, false);
            RectTransform btnRect = btnGO.GetComponent<RectTransform>();
            btnRect.anchorMin = new Vector2(0.5f, 0f);
            btnRect.anchorMax = new Vector2(0.5f, 0f);
            btnRect.pivot = new Vector2(0.5f, 0f);
            btnRect.anchoredPosition = new Vector2(0f, 12f);
            btnRect.sizeDelta = new Vector2(260f, 32f);

            Image btnImg = btnGO.GetComponent<Image>();
            btnImg.color = ModernUITheme.BtnPlay; // Energetic Mint Emerald #10B981
            ModernUITheme.ApplyButtonOutline(btnGO, new Color(0.20f, 0.83f, 0.60f, 0.55f));

            confirmButton = btnGO.GetComponent<Button>();
            confirmButton.onClick.AddListener(OnDismissClicked);

            var btnTxt = CreateTMP("Btn_Text", "CONTINUE TO COACH DASHBOARD", btnGO.transform, font, 11.5f, FontStyles.Bold, Color.white, TextAlignmentOptions.Center);
            StretchFull(btnTxt.GetComponent<RectTransform>());
        }

        private void CreateStageCard(Transform parent, TMP_FontAsset font, float topOffset, float height, Color accentColor, string defaultBadge,
            out Image accentBar, out TextMeshProUGUI badgeTmp, out TextMeshProUGUI rangeTmp, out TextMeshProUGUI metricsTmp)
        {
            GameObject rowGO = new GameObject("StageCard_" + defaultBadge, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            rowGO.transform.SetParent(parent, false);
            RectTransform rowRect = rowGO.GetComponent<RectTransform>();
            rowRect.anchorMin = new Vector2(0f, 1f);
            rowRect.anchorMax = new Vector2(1f, 1f);
            rowRect.pivot = new Vector2(0.5f, 1f);
            rowRect.offsetMin = new Vector2(14f, topOffset - height);
            rowRect.offsetMax = new Vector2(-14f, topOffset);

            Image rowImg = rowGO.GetComponent<Image>();
            rowImg.color = ModernUITheme.CardBg;
            ModernUITheme.ApplyCardOutline(rowGO, ModernUITheme.CardBorder);

            // Left color accent vertical bar
            GameObject barGO = new GameObject("Accent_Bar", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            barGO.transform.SetParent(rowGO.transform, false);
            RectTransform barRect = barGO.GetComponent<RectTransform>();
            barRect.anchorMin = new Vector2(0f, 0f);
            barRect.anchorMax = new Vector2(0f, 1f);
            barRect.pivot = new Vector2(0f, 0.5f);
            barRect.anchoredPosition = Vector2.zero;
            barRect.sizeDelta = new Vector2(4f, 0f);

            accentBar = barGO.GetComponent<Image>();
            accentBar.color = accentColor;

            // Top Row Left: Stage Badge
            badgeTmp = CreateTMP("Stage_Badge", defaultBadge, rowGO.transform, font, 11.5f, FontStyles.Bold, Color.white, TextAlignmentOptions.Left);
            RectTransform bRect = badgeTmp.GetComponent<RectTransform>();
            bRect.anchorMin = new Vector2(0f, 1f);
            bRect.anchorMax = new Vector2(0.45f, 1f);
            bRect.pivot = new Vector2(0f, 1f);
            bRect.offsetMin = new Vector2(14f, -24f);
            bRect.offsetMax = new Vector2(0f, -4f);

            // Top Row Right: Frame Range & Time
            rangeTmp = CreateTMP("Stage_Range", "Frames ...", rowGO.transform, font, 11f, FontStyles.Normal, ModernUITheme.TextPrimary, TextAlignmentOptions.Right);
            RectTransform rRect = rangeTmp.GetComponent<RectTransform>();
            rRect.anchorMin = new Vector2(0.45f, 1f);
            rRect.anchorMax = new Vector2(1f, 1f);
            rRect.pivot = new Vector2(1f, 1f);
            rRect.offsetMin = new Vector2(0f, -24f);
            rRect.offsetMax = new Vector2(-12f, -4f);

            // Bottom Row: Biomechanical Metrics
            metricsTmp = CreateTMP("Stage_Metrics", "...", rowGO.transform, font, 10f, FontStyles.Normal, ModernUITheme.TextSecondary, TextAlignmentOptions.Left);
            RectTransform mRect = metricsTmp.GetComponent<RectTransform>();
            mRect.anchorMin = new Vector2(0f, 0f);
            mRect.anchorMax = new Vector2(1f, 1f);
            mRect.offsetMin = new Vector2(14f, 4f);
            mRect.offsetMax = new Vector2(-12f, -24f);
        }

        private static TextMeshProUGUI CreateTMP(string name, string text, Transform parent, TMP_FontAsset font, float fontSize, FontStyles style, Color color, TextAlignmentOptions align)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            TextMeshProUGUI tmp = go.GetComponent<TextMeshProUGUI>();
            if (font != null) tmp.font = font;
            tmp.text = text;
            tmp.fontSize = fontSize;
            tmp.fontStyle = style;
            tmp.color = color;
            tmp.alignment = align;
            tmp.raycastTarget = false;
            return tmp;
        }

        private static void StretchFull(RectTransform rect)
        {
            if (rect == null) return;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }
    }
}
