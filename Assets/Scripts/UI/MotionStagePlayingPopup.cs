using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using LeSoCo.PoseAssess;
using LeSoCo.Serialization;

namespace LeSoCo.UI
{
    /// <summary>
    /// Top-positioned HUD pop-up displayed on the Coach Dashboard whenever motion playback is running
    /// or scrubbed, actively showing which motion stage the playing motion is currently at:
    /// - Red for Run (Stage 1)
    /// - Yellow for Preparation (Stage 2)
    /// - Green for Kick / Contact (Stage 3)
    /// - Blue for Follow-Through (Stage 4)
    /// - Automatically hides (no color) when outside the 4 stages or when no motion is playing.
    /// </summary>
    public class MotionStagePlayingPopup : MonoBehaviour
    {
        public static MotionStagePlayingPopup Instance { get; private set; }

        // Color coding constants matching user guidelines:
        public static readonly Color ColorRun = new Color(0.94f, 0.27f, 0.27f, 1f);          // #EF4444 Red
        public static readonly Color ColorPreparation = new Color(0.96f, 0.72f, 0.15f, 1f);  // #F59E0B / #FBBF24 Yellow/Gold
        public static readonly Color ColorKick = new Color(0.16f, 0.82f, 0.35f, 1f);         // #22C55E Vibrant Green
        public static readonly Color ColorFollow = new Color(0.23f, 0.51f, 0.96f, 1f);       // #3B82F6 Royal Blue
        public static readonly Color ColorCardBg = new Color(0.08f, 0.10f, 0.15f, 0.94f);     // Dark Obsidian Slate
        public static readonly Color ColorMuted = new Color(0.40f, 0.46f, 0.54f, 1f);

        // Cached detection data armed exclusively when the user clicks "AUTO DETECT"
        public static bool IsCoachAutoDetected { get; private set; } = false;
        public static KickStageDetectionResult CoachDetectionResult { get; private set; }
        public static LeSoCoClip CoachClip { get; private set; }

        public static bool IsTraineeAutoDetected { get; private set; } = false;
        public static KickStageDetectionResult TraineeDetectionResult { get; private set; }
        public static LeSoCoClip TraineeClip { get; private set; }

        public static bool HasUserPressedAutoDetect => IsCoachAutoDetected || IsTraineeAutoDetected;

        public static KickStageDetectionResult ActiveDetectionResult { get; private set; }
        public static LeSoCoClip ActiveClip { get; private set; }

        public KickStage CurrentDisplayedStage => currentDisplayedStage;
        public bool IsPopupShowing => targetAlpha > 0.5f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticStateOnStartup()
        {
            ClearStages();
            if (PlayerPrefs.HasKey("LeSoCo_ShowAutoDetectStagesPopup"))
            {
                PlayerPrefs.DeleteKey("LeSoCo_ShowAutoDetectStagesPopup");
            }
        }

        private GameObject popupRoot;
        private RectTransform popupRect;
        private CanvasGroup canvasGroup;
        private Image cardBackground;
        private Outline cardOutline;

        private Image stageBadgeBg;
        private TextMeshProUGUI stageBadgeText;
        private TextMeshProUGUI stageTitleText;
        private TextMeshProUGUI frameRangeText;
        private TextMeshProUGUI biomechanicsText;
        private RectTransform progressFillRect;
        private Image progressFillImage;

        private ReplayManager replayManager;
        private ReplayControllerPanel replayController;

        private KickStage currentDisplayedStage = KickStage.None;
        private float targetAlpha = 0f;
        private float currentAlpha = 0f;
        private Color currentStageColor = ColorRun;
        private Color targetStageColor = ColorRun;

        private static readonly Vector2 VisibleTopPos = new Vector2(0f, -16f);
        private static readonly Vector2 HiddenTopPos = new Vector2(0f, 24f);

        /// <summary>
        /// Ensures a persistent instance of MotionStagePlayingPopup exists on the active Canvas.
        /// </summary>
        public static MotionStagePlayingPopup EnsureInstance()
        {
            if (Instance != null) return Instance;

            Canvas rootCanvas = FindActiveRootCanvas();
            if (rootCanvas == null) return null;

            GameObject hostGO = new GameObject("MotionStage_PlayingPopup_Host");
            hostGO.transform.SetParent(rootCanvas.transform, false);
            Instance = hostGO.AddComponent<MotionStagePlayingPopup>();
            Instance.EnsureUIBuilt(rootCanvas);
            return Instance;
        }

        /// <summary>
        /// Arms stage detection results from Split Screen when the user explicitly clicks "AUTO DETECT".
        /// </summary>
        public static void ArmFromSplitScreenAutoDetect(
            KickStageDetectionResult coachResult,
            LeSoCoClip coachClip,
            KickStageDetectionResult traineeResult,
            LeSoCoClip traineeClip,
            bool activeSideIsCoach)
        {
            if (coachResult != null && coachResult.success)
            {
                IsCoachAutoDetected = true;
                CoachDetectionResult = coachResult;
                CoachClip = coachClip;
            }
            else if (coachClip == null)
            {
                IsCoachAutoDetected = false;
                CoachDetectionResult = null;
                CoachClip = null;
            }

            if (traineeResult != null && traineeResult.success)
            {
                IsTraineeAutoDetected = true;
                TraineeDetectionResult = traineeResult;
                TraineeClip = traineeClip;
            }
            else if (traineeClip == null)
            {
                IsTraineeAutoDetected = false;
                TraineeDetectionResult = null;
                TraineeClip = null;
            }

            if (activeSideIsCoach && IsCoachAutoDetected)
            {
                ActiveDetectionResult = CoachDetectionResult;
                ActiveClip = CoachClip;
            }
            else if (!activeSideIsCoach && IsTraineeAutoDetected)
            {
                ActiveDetectionResult = TraineeDetectionResult;
                ActiveClip = TraineeClip;
            }
            else if (IsCoachAutoDetected)
            {
                ActiveDetectionResult = CoachDetectionResult;
                ActiveClip = CoachClip;
            }
            else if (IsTraineeAutoDetected)
            {
                ActiveDetectionResult = TraineeDetectionResult;
                ActiveClip = TraineeClip;
            }
            else
            {
                ActiveDetectionResult = null;
                ActiveClip = null;
            }

            if (Instance != null)
            {
                Instance.OnDetectionResultUpdated();
            }
        }

        /// <summary>
        /// Updates the active motion stage detection result when explicitly triggered by the user clicking "AUTO DETECT".
        /// </summary>
        public static void SetDetectionResult(KickStageDetectionResult result, LeSoCoClip clip = null)
        {
            if (result != null && result.success)
            {
                if (clip != null && clip.metadata != null)
                {
                    if (clip.metadata.isCoachStandard)
                    {
                        IsCoachAutoDetected = true;
                        CoachDetectionResult = result;
                        CoachClip = clip;
                    }
                    else
                    {
                        IsTraineeAutoDetected = true;
                        TraineeDetectionResult = result;
                        TraineeClip = clip;
                    }
                }
                else
                {
                    IsCoachAutoDetected = true;
                    CoachDetectionResult = result;
                    IsTraineeAutoDetected = true;
                    TraineeDetectionResult = result;
                }

                ActiveDetectionResult = result;
                if (clip != null) ActiveClip = clip;
            }
            else
            {
                ClearStages();
                return;
            }

            if (Instance != null)
            {
                Instance.OnDetectionResultUpdated();
            }
        }

        public static void ClearCoachStages()
        {
            IsCoachAutoDetected = false;
            CoachDetectionResult = null;
            CoachClip = null;

            if (IsTraineeAutoDetected)
            {
                ActiveDetectionResult = TraineeDetectionResult;
                ActiveClip = TraineeClip;
            }
            else
            {
                ActiveDetectionResult = null;
                ActiveClip = null;
                if (Instance != null)
                {
                    Instance.currentDisplayedStage = KickStage.None;
                    Instance.targetAlpha = 0f;
                }
            }
        }

        public static void ClearTraineeStages()
        {
            IsTraineeAutoDetected = false;
            TraineeDetectionResult = null;
            TraineeClip = null;

            if (IsCoachAutoDetected)
            {
                ActiveDetectionResult = CoachDetectionResult;
                ActiveClip = CoachClip;
            }
            else
            {
                ActiveDetectionResult = null;
                ActiveClip = null;
                if (Instance != null)
                {
                    Instance.currentDisplayedStage = KickStage.None;
                    Instance.targetAlpha = 0f;
                }
            }
        }

        public static void ClearStages()
        {
            IsCoachAutoDetected = false;
            CoachDetectionResult = null;
            CoachClip = null;

            IsTraineeAutoDetected = false;
            TraineeDetectionResult = null;
            TraineeClip = null;

            ActiveDetectionResult = null;
            ActiveClip = null;

            if (Instance != null)
            {
                Instance.currentDisplayedStage = KickStage.None;
                Instance.targetAlpha = 0f;
                if (Instance.popupRoot != null) Instance.popupRoot.SetActive(false);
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

        private void Start()
        {
            Canvas rootCanvas = FindActiveRootCanvas();
            if (rootCanvas != null)
            {
                EnsureUIBuilt(rootCanvas);
            }
        }

        private void OnEnable()
        {
            if (popupRoot != null)
            {
                currentAlpha = 0f;
                targetAlpha = 0f;
                if (canvasGroup != null) canvasGroup.alpha = 0f;
            }
        }

        private void Update()
        {
            if (popupRoot == null)
            {
                Canvas rootCanvas = FindActiveRootCanvas();
                if (rootCanvas != null) EnsureUIBuilt(rootCanvas);
                if (popupRoot == null) return;
            }

            if (replayManager == null)
            {
                replayManager = FindFirstObjectByType<ReplayManager>(FindObjectsInactive.Include);
            }
            if (replayController == null)
            {
                replayController = FindFirstObjectByType<ReplayControllerPanel>(FindObjectsInactive.Include);
            }

            // Evaluate current motion stage from playing frame (strictly only when user has pressed "AUTO DETECT")
            EvaluateActiveStage();

            // Smooth transition animations
            AnimatePopupVisuals();
        }

        public void RefreshImmediate()
        {
            if (popupRoot == null)
            {
                Canvas rootCanvas = FindActiveRootCanvas();
                if (rootCanvas != null) EnsureUIBuilt(rootCanvas);
            }
            if (replayManager == null)
            {
                replayManager = FindFirstObjectByType<ReplayManager>(FindObjectsInactive.Include);
            }
            if (replayController == null)
            {
                replayController = FindFirstObjectByType<ReplayControllerPanel>(FindObjectsInactive.Include);
            }

            EvaluateActiveStage();

            if (canvasGroup != null && popupRect != null)
            {
                currentAlpha = targetAlpha;
                canvasGroup.alpha = currentAlpha;
                if (popupRoot != null) popupRoot.SetActive(currentAlpha > 0.01f);
                popupRect.anchoredPosition = (targetAlpha > 0.01f) ? VisibleTopPos : HiddenTopPos;
                currentStageColor = targetStageColor;
                if (cardOutline != null)
                {
                    cardOutline.effectColor = new Color(currentStageColor.r, currentStageColor.g, currentStageColor.b, 0.85f * currentAlpha);
                }
                if (stageBadgeBg != null) stageBadgeBg.color = currentStageColor;
                if (progressFillImage != null) progressFillImage.color = currentStageColor;
            }
        }

        private (KickStageDetectionResult result, LeSoCoClip clip) ResolveArmedStageData(
            bool isSplitActive,
            SplitScreen.CoachTraineeSplitScreenController split)
        {
            if (!HasUserPressedAutoDetect)
            {
                return (null, null);
            }

            if (isSplitActive && split != null)
            {
                if (split.lastClickedSide == SplitScreen.CoachTraineeSplitScreenController.SplitScreenTargetSide.Coach && IsCoachAutoDetected && CoachDetectionResult != null && CoachDetectionResult.success)
                {
                    return (CoachDetectionResult, CoachClip);
                }
                if (split.lastClickedSide == SplitScreen.CoachTraineeSplitScreenController.SplitScreenTargetSide.Trainee && IsTraineeAutoDetected && TraineeDetectionResult != null && TraineeDetectionResult.success)
                {
                    return (TraineeDetectionResult, TraineeClip);
                }
                if (IsCoachAutoDetected && CoachDetectionResult != null && CoachDetectionResult.success)
                {
                    return (CoachDetectionResult, CoachClip);
                }
                if (IsTraineeAutoDetected && TraineeDetectionResult != null && TraineeDetectionResult.success)
                {
                    return (TraineeDetectionResult, TraineeClip);
                }
                return (null, null);
            }

            // Coach UI: hide during active live recording
            if (replayManager != null && replayManager.dataBuffer != null && replayManager.dataBuffer.isManualRecording)
            {
                return (null, null);
            }

            bool isCoachMode = replayManager != null ? replayManager.IsCoachModeActive() : true;
            if (isCoachMode)
            {
                if (!IsCoachAutoDetected || CoachDetectionResult == null || !CoachDetectionResult.success)
                {
                    return (null, null);
                }
                if (replayManager != null && !replayManager.HasPlayableMotion(true))
                {
                    return (null, null);
                }
                return (CoachDetectionResult, CoachClip);
            }
            else
            {
                if (!IsTraineeAutoDetected || TraineeDetectionResult == null || !TraineeDetectionResult.success)
                {
                    return (null, null);
                }
                if (replayManager != null && !replayManager.HasPlayableMotion(false))
                {
                    return (null, null);
                }
                return (TraineeDetectionResult, TraineeClip);
            }
        }

        private void EvaluateActiveStage()
        {
            // Never show the pop-up if the user has never clicked "AUTO DETECT"
            if (!HasUserPressedAutoDetect)
            {
                targetAlpha = 0f;
                currentDisplayedStage = KickStage.None;
                return;
            }

            // Check playback / review state
            bool isReview = replayManager != null && replayManager.isReviewMode;
            bool isPlaying = replayManager != null && replayManager.isPlaying;
            bool isScrubbing = replayController != null && replayController.isUserScrubbing;

            // Check Split Screen playback / review state
            var split = SplitScreen.CoachTraineeSplitScreenController.Instance;
            bool isSplitActive = split != null && split.gameObject.activeInHierarchy;
            bool isSplitPlaying = isSplitActive && split.isPlaying;
            bool isSplitScrubbing = isSplitActive && split.isUserScrubbing;

            // Display pop-up when motion is playing or actively scrubbed/reviewed
            if (!isReview && !isPlaying && !isScrubbing && !isSplitPlaying && !isSplitScrubbing)
            {
                targetAlpha = 0f;
                currentDisplayedStage = KickStage.None;
                return;
            }

            var (activeResult, activeClip) = ResolveArmedStageData(isSplitActive, split);
            if (activeResult == null || !activeResult.success)
            {
                targetAlpha = 0f;
                currentDisplayedStage = KickStage.None;
                return;
            }

            ActiveDetectionResult = activeResult;
            ActiveClip = activeClip;

            int currentFrame = isSplitActive ? split.currentFrame : (replayManager != null ? replayManager.currentFrame : 0);
            int totalFrames = activeResult.totalFrameCount > 0 ? activeResult.totalFrameCount : 100;
            float fps = activeClip != null && activeClip.metadata != null && activeClip.metadata.fps > 0 ? activeClip.metadata.fps : 60f;

            KickStage detectedStage = KickStage.None;
            int stageStart = 0;
            int stageEnd = 0;
            string stageTitle = "";
            string badgeText = "";
            string bioMetric = "";
            Color stageColor = ColorRun;

            // Check Stage 1: RUN (RED)
            if (activeResult.isRunDetected &&
                currentFrame >= activeResult.runStartFrame &&
                currentFrame <= activeResult.runEndFrame)
            {
                detectedStage = KickStage.RunUp;
                stageStart = activeResult.runStartFrame;
                stageEnd = activeResult.runEndFrame;
                stageColor = ColorRun;
                badgeText = "🔴 RUN";
                stageTitle = "<color=#EF4444><b>STAGE 1: RUN-UP (APPROACH)</b></color>";
                bioMetric = $"Peak: <b>{activeResult.runPeakSpeedMs:F1} m/s</b> • Cadence: <b>{activeResult.runCadenceSpm:F0} spm</b>";
            }
            // Check Stage 2: PREPARATION (YELLOW/GOLD)
            else if (activeResult.isPreparationDetected &&
                     currentFrame >= activeResult.prepStartFrame &&
                     currentFrame <= activeResult.prepEndFrame)
            {
                detectedStage = KickStage.Preparation;
                stageStart = activeResult.prepStartFrame;
                stageEnd = activeResult.prepEndFrame;
                stageColor = ColorPreparation;
                badgeText = "🟡 PREP";
                stageTitle = "<color=#FBBF24><b>STAGE 2: PREPARATION (WIND-UP)</b></color>";
                bioMetric = $"Knee Flex: <b>{activeResult.prepMaxKneeFlexionBendDeg:F0}°</b> • Stability: <b>{activeResult.prepPlantStabilityScore:F0}%</b>";
            }
            // Check Stage 3: KICK (GREEN)
            else if (activeResult.isKickDetected &&
                     currentFrame >= activeResult.kickStartFrame &&
                     currentFrame <= activeResult.kickEndFrame)
            {
                detectedStage = KickStage.BallContact;
                stageStart = activeResult.kickStartFrame;
                stageEnd = activeResult.kickEndFrame;
                stageColor = ColorKick;
                badgeText = "🟢 KICK";
                stageTitle = "<color=#22C55E><b>STAGE 3: BALL CONTACT & STRIKE</b></color>";
                bioMetric = $"Strike: <b>{activeResult.kickContactSpeedMs:F1} m/s</b> • Snap: <b>{activeResult.kickKneeSnapAngVelDegPerSec:F0}°/s</b>";
            }
            // Check Stage 4: FOLLOW-THROUGH (BLUE)
            else if ((activeResult.followThrough != null &&
                      activeResult.followThrough.endFrame > activeResult.followThrough.startFrame &&
                      currentFrame >= activeResult.followThrough.startFrame &&
                      currentFrame <= activeResult.followThrough.endFrame) ||
                     (activeResult.isFollowThroughDetected &&
                      activeResult.followEndFrame > activeResult.followStartFrame &&
                      currentFrame >= activeResult.followStartFrame &&
                      currentFrame <= activeResult.followEndFrame))
            {
                detectedStage = KickStage.FollowThrough;
                stageStart = activeResult.followThrough != null && activeResult.followThrough.endFrame > activeResult.followThrough.startFrame
                    ? activeResult.followThrough.startFrame
                    : activeResult.followStartFrame;
                stageEnd = activeResult.followThrough != null && activeResult.followThrough.endFrame > activeResult.followThrough.startFrame
                    ? activeResult.followThrough.endFrame
                    : activeResult.followEndFrame;
                stageColor = ColorFollow;
                badgeText = "🔵 FOLLOW";
                stageTitle = "<color=#3B82F6><b>STAGE 4: FOLLOW-THROUGH (DECELERATION)</b></color>";
                float apex = activeResult.followThrough != null ? activeResult.followThrough.followThroughApexHeightMeters : 0f;
                float rot = activeResult.followThrough != null ? Mathf.Abs(activeResult.followThrough.pelvicRotationDeg) : 0f;
                bioMetric = $"Apex: <b>{apex:F2}m</b> • Rot: <b>{rot:F0}°</b> • Decel: <b>{activeResult.followDecelerationScore:F0}%</b>";
            }

            if (detectedStage != KickStage.None)
            {
                targetAlpha = 1f;
                currentDisplayedStage = detectedStage;
                targetStageColor = stageColor;

                // Update text fields
                if (stageBadgeText != null) stageBadgeText.text = $"<b>{badgeText}</b>";
                if (stageTitleText != null) stageTitleText.text = stageTitle;

                float stageDur = (float)Mathf.Max(1, stageEnd - stageStart) / fps;
                float currentSec = (float)currentFrame / fps;
                if (frameRangeText != null)
                {
                    frameRangeText.text = $"Frame <b>{currentFrame}</b> / {totalFrames} ({currentSec:F2}s) • Stage: Frames {stageStart}–{stageEnd} ({stageDur:F2}s)";
                }

                if (biomechanicsText != null) biomechanicsText.text = bioMetric;

                // Stage progress fill bar (0..1 inside the stage frame interval)
                if (progressFillRect != null)
                {
                    int span = Mathf.Max(1, stageEnd - stageStart);
                    float progress = Mathf.Clamp01((float)(currentFrame - stageStart) / span);
                    progressFillRect.anchorMax = new Vector2(progress, 1f);
                }
            }
            else
            {
                // Outside the 4 stages -> smoothly hide (no color)
                targetAlpha = 0f;
                currentDisplayedStage = KickStage.None;
            }
        }

        private void AnimatePopupVisuals()
        {
            if (canvasGroup == null || popupRect == null) return;

            // Alpha lerp
            currentAlpha = Mathf.MoveTowards(currentAlpha, targetAlpha, Time.unscaledDeltaTime * 6f);
            canvasGroup.alpha = currentAlpha;
            popupRoot.SetActive(currentAlpha > 0.01f);

            // Vertical slide lerp
            Vector2 targetPos = (targetAlpha > 0.01f) ? VisibleTopPos : HiddenTopPos;
            popupRect.anchoredPosition = Vector2.Lerp(popupRect.anchoredPosition, targetPos, Time.unscaledDeltaTime * 10f);

            // Stage color transition
            currentStageColor = Color.Lerp(currentStageColor, targetStageColor, Time.unscaledDeltaTime * 12f);

            if (cardOutline != null)
            {
                cardOutline.effectColor = new Color(currentStageColor.r, currentStageColor.g, currentStageColor.b, 0.85f * currentAlpha);
            }

            if (stageBadgeBg != null)
            {
                stageBadgeBg.color = currentStageColor;
            }

            if (progressFillImage != null)
            {
                progressFillImage.color = currentStageColor;
            }
        }

        private void OnDetectionResultUpdated()
        {
            currentDisplayedStage = KickStage.None;
        }

        private void EnsureUIBuilt(Canvas rootCanvas)
        {
            if (popupRoot != null) return;

            TMP_FontAsset font = ResolveSceneFont(rootCanvas);

            RectTransform hostRect = gameObject.GetComponent<RectTransform>();
            if (hostRect == null) hostRect = gameObject.AddComponent<RectTransform>();
            hostRect.anchorMin = Vector2.zero;
            hostRect.anchorMax = Vector2.one;
            hostRect.offsetMin = Vector2.zero;
            hostRect.offsetMax = Vector2.zero;

            // Top HUD Banner Container (Anchored at TOP Center: 580w x 56h)
            popupRoot = new GameObject("MotionStage_PlayingPopup_Card", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(CanvasGroup), typeof(Outline));
            popupRoot.transform.SetParent(transform, false);

            popupRect = popupRoot.GetComponent<RectTransform>();
            popupRect.anchorMin = new Vector2(0.5f, 1f); // TOP Center
            popupRect.anchorMax = new Vector2(0.5f, 1f);
            popupRect.pivot = new Vector2(0.5f, 1f);
            popupRect.anchoredPosition = HiddenTopPos;
            popupRect.sizeDelta = new Vector2(636f, 58f);

            cardBackground = popupRoot.GetComponent<Image>();
            cardBackground.color = ColorCardBg;
            cardBackground.raycastTarget = false; // Does NOT block coach clicks or camera controls

            cardOutline = popupRoot.GetComponent<Outline>();
            cardOutline.effectColor = new Color(ColorRun.r, ColorRun.g, ColorRun.b, 0.85f);
            cardOutline.effectDistance = new Vector2(1.5f, -1.5f);

            canvasGroup = popupRoot.GetComponent<CanvasGroup>();
            canvasGroup.alpha = 0f;
            canvasGroup.interactable = false;
            canvasGroup.blocksRaycasts = false; // Non-blocking HUD

            // 1. Left Stage Badge Pill (e.g. [🔴 RUN], [🟡 PREP], [🟢 KICK], [🔵 FOLLOW])
            GameObject badgeGO = new GameObject("Stage_Badge_Pill", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            badgeGO.transform.SetParent(popupRoot.transform, false);
            RectTransform bRect = badgeGO.GetComponent<RectTransform>();
            bRect.anchorMin = new Vector2(0f, 0.5f);
            bRect.anchorMax = new Vector2(0f, 0.5f);
            bRect.pivot = new Vector2(0f, 0.5f);
            bRect.anchoredPosition = new Vector2(10f, 0f);
            bRect.sizeDelta = new Vector2(96f, 36f);

            stageBadgeBg = badgeGO.GetComponent<Image>();
            stageBadgeBg.color = ColorRun;
            ModernUITheme.ApplyButtonOutline(badgeGO, new Color(1f, 1f, 1f, 0.35f));

            stageBadgeText = CreateTMP("Badge_Text", "🔴 RUN", badgeGO.transform, font, 11f, FontStyles.Bold, Color.white, TextAlignmentOptions.Center);
            StretchFull(stageBadgeText.GetComponent<RectTransform>());

            // 2. Middle Content Column (Title & Frame Readout)
            GameObject centerColGO = new GameObject("Center_Column", typeof(RectTransform));
            centerColGO.transform.SetParent(popupRoot.transform, false);
            RectTransform cRect = centerColGO.GetComponent<RectTransform>();
            cRect.anchorMin = new Vector2(0f, 0f);
            cRect.anchorMax = new Vector2(1f, 1f);
            cRect.offsetMin = new Vector2(116f, 6f);
            cRect.offsetMax = new Vector2(-208f, -4f);

            stageTitleText = CreateTMP("Stage_Title", "STAGE 1: RUN-UP (APPROACH)", centerColGO.transform, font, 11.5f, FontStyles.Bold, ModernUITheme.TextPrimary, TextAlignmentOptions.Left);
            RectTransform stRect = stageTitleText.GetComponent<RectTransform>();
            stRect.anchorMin = new Vector2(0f, 0.5f);
            stRect.anchorMax = new Vector2(1f, 1f);
            stRect.offsetMin = Vector2.zero;
            stRect.offsetMax = Vector2.zero;

            frameRangeText = CreateTMP("Frame_Range", "Frame 0 / 120 • Stage: Frames 0–32", centerColGO.transform, font, 10f, FontStyles.Normal, ModernUITheme.TextSecondary, TextAlignmentOptions.Left);
            RectTransform frRect = frameRangeText.GetComponent<RectTransform>();
            frRect.anchorMin = new Vector2(0f, 0f);
            frRect.anchorMax = new Vector2(1f, 0.5f);
            frRect.offsetMin = Vector2.zero;
            frRect.offsetMax = Vector2.zero;

            // 3. Right Biomechanical Stat Box
            GameObject statBoxGO = new GameObject("Stat_Box", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            statBoxGO.transform.SetParent(popupRoot.transform, false);
            RectTransform sRect = statBoxGO.GetComponent<RectTransform>();
            sRect.anchorMin = new Vector2(1f, 0.5f);
            sRect.anchorMax = new Vector2(1f, 0.5f);
            sRect.pivot = new Vector2(1f, 0.5f);
            sRect.anchoredPosition = new Vector2(-10f, 0f);
            sRect.sizeDelta = new Vector2(190f, 38f);

            Image sbImg = statBoxGO.GetComponent<Image>();
            sbImg.color = ModernUITheme.CardBg;
            ModernUITheme.ApplyCardOutline(statBoxGO, ModernUITheme.CardBorder);

            biomechanicsText = CreateTMP("Biomechanics_Text", "Peak: 3.2 m/s", statBoxGO.transform, font, 9.5f, FontStyles.Normal, ModernUITheme.TextPrimary, TextAlignmentOptions.Center);
            StretchFull(biomechanicsText.GetComponent<RectTransform>());

            // 4. Bottom Micro Progress Fill Bar (3px height along bottom edge)
            GameObject progTrackGO = new GameObject("Progress_Track", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            progTrackGO.transform.SetParent(popupRoot.transform, false);
            RectTransform ptRect = progTrackGO.GetComponent<RectTransform>();
            ptRect.anchorMin = new Vector2(0f, 0f);
            ptRect.anchorMax = new Vector2(1f, 0f);
            ptRect.pivot = new Vector2(0.5f, 0f);
            ptRect.anchoredPosition = Vector2.zero;
            ptRect.sizeDelta = new Vector2(0f, 3f);
            progTrackGO.GetComponent<Image>().color = new Color(0.12f, 0.16f, 0.22f, 0.6f);

            GameObject progFillGO = new GameObject("Progress_Fill", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            progFillGO.transform.SetParent(progTrackGO.transform, false);
            progressFillRect = progFillGO.GetComponent<RectTransform>();
            progressFillRect.anchorMin = new Vector2(0f, 0f);
            progressFillRect.anchorMax = new Vector2(0f, 1f);
            progressFillRect.offsetMin = Vector2.zero;
            progressFillRect.offsetMax = Vector2.zero;

            progressFillImage = progFillGO.GetComponent<Image>();
            progressFillImage.color = ColorRun;

            popupRoot.transform.SetAsLastSibling();
            popupRoot.SetActive(false);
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
