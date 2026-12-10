using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System.Collections.Generic;
using System.IO;
using LeSoCo.Serialization;
using LeSoCo.VideoEditor;
using LeSoCo.SplitScreen;

namespace LeSoCo.UI
{
    public class RecordingDashboardPanel : MonoBehaviour
    {
        public enum RecordTargetMode { Trainee, Coach }

        public const string PREF_KEY_RECORDING_FPS = "LeSoCo_RecordingFPS";

        [Header("Target Mode")]
        public RecordTargetMode currentTargetMode = RecordTargetMode.Coach;
        public Button traineeModeButton;
        public Button coachModeButton;

        [Header("Frame Rate")]
        public float selectedRecordingFPS = 60f;
        public Button fps60Button;
        public Button fps120Button;

        [Header("Record Controls")]
        public Button recordButton;
        public Button stopButton;
        public Image recordingIndicator; // A red glowing dot

        [Header("Action Controls")]
        public Button playButton;
        public Button polishButton;
        public Button compareButton;
        public Button resetButton;
        public Button alignButton; // Backward compatibility alias
        public Button splitScreenButton; // Coach & Trainee Split Screen

        [Header("Save UI")]
        public TMP_InputField titleInput;
        public TMP_InputField athleteInput;
        public Button saveButton;
        public Button saveTraineeButton; // Inspector/legacy fallback
        public Button saveCoachButton;
        public Button folderButton;
        public Button exportPdfButton;

        [Header("Load UI")]
        public Dropdown loadDropdown;
        public Button loadButton;
        public Button loadTraineeButton; // Inspector/legacy fallback
        public Button loadCoachButton;
        public Button searchWiderButton;

        [Header("Feedback")]
        public TextMeshProUGUI statusText;
        public TextMeshProUGUI currentlyLoadedText;

        [Header("Recording Session Glow")]
        public GameObject dashboardPanelRoot;
        public GameObject recordingGlowFrame;
        private readonly List<Image> glowBorderImages = new List<Image>();
        private readonly List<Image> glowInnerRimImages = new List<Image>();
        private readonly List<Image> glowHaloImages = new List<Image>();
        private Image iconRadialGlowImage;
        private Image dashboardIconFrameImage;
        private Outline dashboardIconFrameOutline;
        private static Sprite s_RecordingIconRadialGlowSprite;

        /// <summary>
        /// True when the Recording Dashboard icon picture is actively displaying its live recording glow.
        /// </summary>
        public bool IsRecordingGlowActive => recordingGlowFrame != null && recordingGlowFrame.activeSelf;

        private List<string> availableFiles = new List<string>();
        private bool isUpdatingDropdown = false;
        private bool hasRecordedThisSession = false;
        public bool HasRecordedThisSession => hasRecordedThisSession;

        private void Start()
        {
            ResolveUIReferences();

            if (traineeModeButton != null)
            {
                traineeModeButton.onClick.RemoveAllListeners();
                traineeModeButton.onClick.AddListener(() => SetRecordTargetMode(RecordTargetMode.Trainee));
            }
            if (coachModeButton != null)
            {
                coachModeButton.onClick.RemoveAllListeners();
                coachModeButton.onClick.AddListener(() => SetRecordTargetMode(RecordTargetMode.Coach));
            }
            UpdateModeButtonVisuals();

            selectedRecordingFPS = 60f;
            if (fps60Button != null)
            {
                fps60Button.onClick.RemoveAllListeners();
                fps60Button.onClick.AddListener(() => SetRecordingFPS(60f));
            }
            if (fps120Button != null)
            {
                fps120Button.onClick.RemoveAllListeners();
                fps120Button.onClick.AddListener(() => SetRecordingFPS(120f));
            }
            UpdateFpsButtonVisuals();
            var initialRingBuffer = GetRingBuffer();
            if (initialRingBuffer != null)
            {
                initialRingBuffer.SetTargetFPS(selectedRecordingFPS);
            }
            var initialRm = GetReplayManager();
            if (initialRm != null)
            {
                initialRm.SetCoachMode(currentTargetMode == RecordTargetMode.Coach);
            }

            if (recordButton != null)
            {
                recordButton.onClick.RemoveAllListeners();
                recordButton.onClick.AddListener(OnRecordClicked);
            }
            if (stopButton != null)
            {
                stopButton.onClick.RemoveAllListeners();
                stopButton.onClick.AddListener(OnStopClicked);
            }
            if (playButton != null)
            {
                playButton.onClick.RemoveAllListeners();
                playButton.onClick.AddListener(OnPlayClicked);
            }
            if (polishButton != null)
            {
                polishButton.onClick.RemoveAllListeners();
                polishButton.onClick.AddListener(OnPolishClicked);
            }
            if (compareButton != null)
            {
                compareButton.onClick.RemoveAllListeners();
                compareButton.onClick.AddListener(OnCompareClicked);
            }
            if (splitScreenButton != null)
            {
                splitScreenButton.onClick.RemoveAllListeners();
                splitScreenButton.onClick.AddListener(OnSplitScreenClicked);
            }
            if (resetButton != null)
            {
                resetButton.onClick.RemoveAllListeners();
                resetButton.onClick.AddListener(OnResetSessionClicked);
            }
            if (alignButton != null && alignButton != resetButton)
            {
                alignButton.onClick.RemoveAllListeners();
                alignButton.onClick.AddListener(OnResetSessionClicked);
            }
            HideSmoothAndCompareButtons();
            var autoPanel = GameObject.Find("RecordingDashboard_AutoBuilt");
            if (autoPanel != null)
            {
                var autoResetBtn = autoPanel.transform.Find("Content_Container/Action_Row/Reset_Button")?.GetComponent<Button>();
                if (autoResetBtn != null && autoResetBtn != resetButton && autoResetBtn != alignButton)
                {
                    autoResetBtn.onClick.RemoveAllListeners();
                    autoResetBtn.onClick.AddListener(OnResetSessionClicked);
                }
            }
            
            Button actualSaveBtn = saveButton != null ? saveButton : saveTraineeButton;
            if (actualSaveBtn != null)
            {
                actualSaveBtn.onClick.RemoveAllListeners();
                actualSaveBtn.onClick.AddListener(OnSaveWithFileManagerClicked);
            }

            Button actualLoadBtn = loadButton != null ? loadButton : loadTraineeButton;
            if (actualLoadBtn != null)
            {
                actualLoadBtn.onClick.RemoveAllListeners();
                actualLoadBtn.onClick.AddListener(OnLoadWithFileManagerClicked);
            }

            if (folderButton != null)
            {
                folderButton.onClick.RemoveAllListeners();
                folderButton.onClick.AddListener(OpenRecordingsFolder);
            }

            if (exportPdfButton != null)
            {
                exportPdfButton.onClick.RemoveAllListeners();
                exportPdfButton.onClick.AddListener(OnExportPdfClicked);
            }

            if (searchWiderButton != null && searchWiderButton != actualLoadBtn)
            {
                searchWiderButton.onClick.RemoveAllListeners();
                searchWiderButton.onClick.AddListener(OnLoadWithFileManagerClicked);
            }
            if (loadDropdown != null)
            {
                loadDropdown.onValueChanged.RemoveAllListeners();
                loadDropdown.onValueChanged.AddListener(OnDropdownValueChanged);
            }
            
            RefreshDropdown();
            UpdateCurrentlyLoadedText(null);
            ApplyModernDashboardStyling();
            SetupTooltips();
            HideSmoothAndCompareButtons();
            MotionStagePlayingPopup.EnsureInstance();

            // Check if returning from the Video Editor and seamlessly restore session state
            CheckAndRestoreSessionFromVideoEditor();
        }

        private void HideSmoothAndCompareButtons()
        {
            if (polishButton != null)
            {
                polishButton.gameObject.SetActive(false);
            }
            if (compareButton != null)
            {
                compareButton.gameObject.SetActive(false);
            }
            if (folderButton != null)
            {
                folderButton.gameObject.SetActive(false);
            }
            if (exportPdfButton != null)
            {
                exportPdfButton.gameObject.SetActive(false);
            }
            if (fps60Button != null && fps60Button.transform.parent != null)
            {
                fps60Button.transform.parent.gameObject.SetActive(false);
            }
            else if (fps120Button != null && fps120Button.transform.parent != null)
            {
                fps120Button.transform.parent.gameObject.SetActive(false);
            }

            Button saveBtnRef = saveButton != null ? saveButton : saveTraineeButton;
            if (saveBtnRef != null && saveBtnRef.transform.parent != null)
            {
                Transform folderT = saveBtnRef.transform.parent.Find("Folder_Button");
                if (folderT != null)
                {
                    folderT.gameObject.SetActive(false);
                }
                Transform clipCardT = saveBtnRef.transform.parent.parent;
                if (clipCardT != null)
                {
                    Transform exportPdfT = clipCardT.Find("Export_PDF_Button");
                    if (exportPdfT != null)
                    {
                        exportPdfT.gameObject.SetActive(false);
                    }
                }
            }

            Button newSessionBtn = resetButton != null ? resetButton : alignButton;
            if (newSessionBtn != null)
            {
                Transform rowParent = newSessionBtn.transform.parent;
                if (rowParent != null)
                {
                    // Also hide any Polish_Button / Compare_Button siblings if not directly assigned
                    for (int i = 0; i < rowParent.childCount; i++)
                    {
                        Transform child = rowParent.GetChild(i);
                        if (child.name == "Polish_Button" || child.name == "Compare_Button")
                        {
                            child.gameObject.SetActive(false);
                        }
                    }

                    // Reposition New Session to the first slot (where Smooth was)
                    newSessionBtn.transform.SetSiblingIndex(0);
                }
            }
        }

        /// <summary>
        /// Registers comprehensive tooltips for all interactive controls in the Coach Dashboard.
        /// </summary>
        public void SetupTooltips()
        {
            TooltipTrigger.SetTooltip(traineeModeButton, "<b>Trainee Mode</b>\nRecord, load, or review trainee drill attempts.");
            TooltipTrigger.SetTooltip(coachModeButton, "<b>Coach Mode</b>\nRecord, load, or set professional benchmark standard.");
            TooltipTrigger.SetTooltip(recordButton, "<b>Record Drill (R)</b>\nStarts live IMU sensor stream recording.");
            TooltipTrigger.SetTooltip(stopButton, "<b>Stop Recording (R)</b>\nStops recording and holds captured motion in memory.");
            TooltipTrigger.SetTooltip(playButton, "<b>Review / Play Motion (Space)</b>\nPlays back the captured or loaded motion attempt.");
            TooltipTrigger.SetTooltip(polishButton, "<b>Polish & Filter Motion</b>\nApplies Butterworth low-pass kinematic filtering to remove jitter.");
            TooltipTrigger.SetTooltip(compareButton, "<b>Compare Mode</b>\nSide-by-side comparison between Trainee attempt and Coach standard benchmark.");
            TooltipTrigger.SetTooltip(splitScreenButton, "<b>Split Screen View</b>\nOpen Coach & Trainee dual-viewport motion comparison workspace.");
            TooltipTrigger.SetTooltip(resetButton, "<b>Start New Session</b>\nClears recording and resets sensor buffers for a fresh drill.");
            if (alignButton != null && alignButton != resetButton)
            {
                TooltipTrigger.SetTooltip(alignButton, "<b>Start New Session</b>\nClears recording and resets sensor buffers for a fresh drill.");
            }

            Button actualSaveBtn = saveButton != null ? saveButton : saveTraineeButton;
            TooltipTrigger.SetTooltip(actualSaveBtn, "<b>Save .lsc File</b>\nSaves recorded motion to your computer recordings folder.");

            Button actualLoadBtn = loadButton != null ? loadButton : loadTraineeButton;
            TooltipTrigger.SetTooltip(actualLoadBtn, "<b>Load .lsc File</b>\nOpens file explorer to load a saved motion clip.");

            TooltipTrigger.SetTooltip(folderButton, "<b>Open Recordings Folder</b>\nReveals your LeSoCo recordings directory in Windows File Explorer.");
            TooltipTrigger.SetTooltip(searchWiderButton, "<b>Browse .lsc Files</b>\nBrowse any folder on your computer for .lsc motion clips.");
            TooltipTrigger.SetTooltip(loadDropdown, "<b>Clip Library</b>\nSelect from previously recorded .lsc clips in your recordings library.");
            TooltipTrigger.SetTooltip(titleInput, "<b>Clip Title</b>\nName of the motion clip or drill attempt.");
            TooltipTrigger.SetTooltip(athleteInput, "<b>Athlete Name</b>\nName of the athlete performing this motion drill.");

            Transform jvcTag = transform.Find("JVC_Slideout_Tag");
            if (jvcTag != null)
            {
                TooltipTrigger.SetTooltip(jvcTag.gameObject, "<b>JVC Jog-Shuttle Remote</b>\nToggle slide-out remote for frame scrubbing and key poses.");
            }
        }

        /// <summary>
        /// Detects if returning from the Video Editor or Split Screen with active session motion clips.
        /// Seamlessly restores the session, reloading the active clip, Trainee attempt, Coach standard,
        /// and UI fields so the coach does not start a blank new session.
        /// </summary>
        public void CheckAndRestoreSessionFromVideoEditor()
        {
            bool isReturningFromEditor = VideoEditorController.IsReturningFromEditor ||
                                         PlayerPrefs.GetInt(VideoEditorController.PREF_KEY_RETURNING_FROM_EDITOR, 0) == 1;
            bool isReturningFromSplitScreen = CoachTraineeSplitScreenController.IsReturningFromSplitScreen ||
                                               PlayerPrefs.GetInt(CoachTraineeSplitScreenController.PREF_KEY_RETURNING_FROM_SPLITSCREEN, 0) == 1;

            bool isReturning = isReturningFromEditor || isReturningFromSplitScreen;

            if (!isReturning) return;

            // Ensure Onboarding Tutorial does not show up during or after transition from video editor or split screen
            if (OnboardingTutorialController.Instance != null)
            {
                OnboardingTutorialController.Instance.DismissTutorialImmediate();
            }
            var tut = FindFirstObjectByType<OnboardingTutorialController>(FindObjectsInactive.Include);
            if (tut != null)
            {
                tut.DismissTutorialImmediate();
            }

            var fileMgr = MotionFileManager.Instance ?? FindFirstObjectByType<MotionFileManager>(FindObjectsInactive.Include);
            var replayMgr = GetReplayManager();

            LeSoCoClip coachClip = VideoEditorController.SessionCoachClip ?? CoachTraineeSplitScreenController.HandoffCoachClip;
            string coachPath = !string.IsNullOrEmpty(VideoEditorController.SessionCoachClipPath) ? VideoEditorController.SessionCoachClipPath : CoachTraineeSplitScreenController.HandoffCoachPath;
            LeSoCoClip traineeClip = VideoEditorController.SessionTraineeClip ?? CoachTraineeSplitScreenController.HandoffTraineeClip;
            string traineePath = !string.IsNullOrEmpty(VideoEditorController.SessionTraineeClipPath) ? VideoEditorController.SessionTraineeClipPath : CoachTraineeSplitScreenController.HandoffTraineePath;

            LeSoCoClip activeClip = VideoEditorController.ActiveSessionClip;
            string activePath = VideoEditorController.ActiveSessionClipPath;
            string activeMode = VideoEditorController.SessionActiveMode;

            if (isReturningFromSplitScreen)
            {
                if (!string.IsNullOrEmpty(CoachTraineeSplitScreenController.HandoffActiveMode))
                {
                    activeMode = CoachTraineeSplitScreenController.HandoffActiveMode;
                }
                else
                {
                    activeMode = PlayerPrefs.GetString(CoachTraineeSplitScreenController.PREF_KEY_SPLITSCREEN_ACTIVE_TARGET, "Coach");
                }

                if (activeMode == "Coach")
                {
                    activeClip = coachClip;
                    activePath = coachPath;
                }
                else
                {
                    activeClip = traineeClip;
                    activePath = traineePath;
                }
            }

            // Fallback to disk if in-memory active clip was lost during scene unload
            if (activeClip == null)
            {
                string savedClipPath = PlayerPrefs.GetString(VideoEditorController.PREF_KEY_SESSION_CLIP_PATH, "");
                if (!string.IsNullOrEmpty(savedClipPath) && File.Exists(savedClipPath))
                {
                    activeClip = MotionSerializer.LoadClipFromFile(savedClipPath);
                    activePath = savedClipPath;
                }
            }

            if (activeClip == null && coachClip == null && traineeClip == null)
            {
                Debug.LogWarning("[RecordingDashboardPanel] Returning from editor or split screen, but no session motion was found to restore.");
                if (isReturningFromSplitScreen || isReturningFromEditor)
                {
                    OnResetSessionClicked();
                }

                if (!string.IsNullOrEmpty(activeMode))
                {
                    currentTargetMode = (activeMode == "Trainee") ? RecordTargetMode.Trainee : RecordTargetMode.Coach;
                }
                else if (WorkspaceManager.CapturedCoachUISnapshot != null && WorkspaceManager.CapturedCoachUISnapshot.hasDashboardState)
                {
                    currentTargetMode = WorkspaceManager.CapturedCoachUISnapshot.targetMode;
                }
                UpdateModeButtonVisuals();
                if (replayMgr != null)
                {
                    replayMgr.SetCoachMode(currentTargetMode == RecordTargetMode.Coach);
                }

                WorkspaceManager.ApplyCapturedCoachUISnapshotIfPending(consumePendingFlag: false);

                VideoEditorController.IsReturningFromEditor = false;
                if (PlayerPrefs.HasKey(VideoEditorController.PREF_KEY_RETURNING_FROM_EDITOR))
                {
                    PlayerPrefs.DeleteKey(VideoEditorController.PREF_KEY_RETURNING_FROM_EDITOR);
                }

                CoachTraineeSplitScreenController.IsReturningFromSplitScreen = false;
                if (PlayerPrefs.HasKey(CoachTraineeSplitScreenController.PREF_KEY_RETURNING_FROM_SPLITSCREEN))
                {
                    PlayerPrefs.DeleteKey(CoachTraineeSplitScreenController.PREF_KEY_RETURNING_FROM_SPLITSCREEN);
                }
                PlayerPrefs.Save();
                return;
            }

            bool isCoachActive = (activeMode == "Coach");
            if (!isReturningFromSplitScreen)
            {
                isCoachActive = (activeMode == "Coach") ||
                                (activeClip != null && activeClip.metadata != null && activeClip.metadata.isCoachStandard) ||
                                (VideoEditorController.ActiveSessionClipSource == "Coach Standard");
            }

            if (activeClip != null)
            {
                if (isCoachActive)
                {
                    if (coachClip == null) { coachClip = activeClip; coachPath = activePath; }
                }
                else
                {
                    if (traineeClip == null) { traineeClip = activeClip; traineePath = activePath; }
                }
            }

            // 1. Restore Coach Standard Benchmark if present
            if (fileMgr != null)
            {
                if (coachClip != null && coachClip.HasMotionFrames(0))
                {
                    fileMgr.LoadClipInstance(coachClip, coachPath, setAsCoachStandard: true);
                }
                else if (isReturningFromSplitScreen)
                {
                    fileMgr.SetCurrentCoachStandard(null);
                }
            }

            // 2. Restore Trainee Attempt if present
            if (fileMgr != null)
            {
                if (traineeClip != null && traineeClip.HasMotionFrames(0))
                {
                    fileMgr.LoadClipInstance(traineeClip, traineePath, setAsCoachStandard: false);
                }
                else if (isReturningFromSplitScreen)
                {
                    fileMgr.SetCurrentTraineeAttempt(null);
                }
            }

            // 3. Prepare review data and focus ReplayManager on the selected motion (Coach benchmark or Trainee attempt)
            LeSoCoClip focusedClip = isCoachActive ? coachClip : traineeClip;

            if (focusedClip != null && replayMgr != null)
            {
                var frames = focusedClip.ToRuntimeFrames(useRaw: false);
                var rawFrames = focusedClip.ToRuntimeFrames(useRaw: true);
                if (frames != null && frames.Count > 0)
                {
                    if (isCoachActive)
                    {
                        replayMgr.SetCoachBuffer(frames, false, rawFrames);
                        replayMgr.StartManualReview();
                    }
                    else
                    {
                        int count = frames.Count;
                        int ru = 0;
                        int wu = Mathf.Clamp(count / 4, Mathf.Min(1, count - 1), Mathf.Max(0, count - 1));
                        int imp = Mathf.Clamp(count / 2, Mathf.Min(wu + 1, count - 1), Mathf.Max(0, count - 1));
                        int ft = Mathf.Max(0, count - 1);
                        replayMgr.PrepareReviewData(frames, rawFrames, ru, wu, imp, ft);
                        replayMgr.StartManualReview();
                    }
                }
            }

            // 4. Align target mode button & visuals
            SetRecordTargetMode(isCoachActive ? RecordTargetMode.Coach : RecordTargetMode.Trainee);

            // 5. Populate Dashboard text input fields
            if (titleInput != null)
            {
                if (isReturningFromSplitScreen && !string.IsNullOrEmpty(CoachTraineeSplitScreenController.HandoffTitle) && (isCoachActive == (CoachTraineeSplitScreenController.HandoffActiveMode == "Coach")))
                    titleInput.text = CoachTraineeSplitScreenController.HandoffTitle;
                else if (focusedClip != null && focusedClip.metadata != null && !string.IsNullOrEmpty(focusedClip.metadata.title))
                    titleInput.text = focusedClip.metadata.title;
            }
            if (athleteInput != null)
            {
                if (isReturningFromSplitScreen && !string.IsNullOrEmpty(CoachTraineeSplitScreenController.HandoffAthlete) && (isCoachActive == (CoachTraineeSplitScreenController.HandoffActiveMode == "Coach")))
                    athleteInput.text = CoachTraineeSplitScreenController.HandoffAthlete;
                else if (focusedClip != null && focusedClip.metadata != null && !string.IsNullOrEmpty(focusedClip.metadata.athleteName))
                    athleteInput.text = focusedClip.metadata.athleteName;
            }

            if (isReturningFromSplitScreen)
            {
                hasRecordedThisSession = CoachTraineeSplitScreenController.HandoffHasRecordedThisSession || (coachClip != null || traineeClip != null);
            }
            else
            {
                hasRecordedThisSession = true;
            }

            string focusedPath = isCoachActive ? coachPath : traineePath;
            if (string.IsNullOrEmpty(focusedPath)) focusedPath = activePath;

            // 6. Update UI status indicators & file dropdown
            UpdateCurrentlyLoadedText(focusedPath);
            RefreshDropdown(focusedPath);

            var replayCtrl = FindFirstObjectByType<ReplayControllerPanel>(FindObjectsInactive.Include);
            if (replayCtrl != null)
            {
                replayCtrl.RefreshAnnotationNavigation();
                replayCtrl.RebuildTimelineMarkers();
                replayCtrl.UpdateLoadedStatusBar();
            }

            string sourceName = isReturningFromSplitScreen ? "Split Screen" : "Video Editor";
            string clipTitle = focusedClip?.metadata?.title ?? (isCoachActive ? "Coach Standard" : "Trainee Attempt");
            ShowStatus($"RESUMED SESSION: {clipTitle}", isCoachActive ? new Color(1f, 0.8f, 0.2f) : Color.cyan);
            Debug.Log($"[RecordingDashboardPanel] Successfully restored coach session from {sourceName}: '{clipTitle}' (Target: {(isCoachActive ? "Coach" : "Trainee")})");

            // Restore pre-existing Coach UI layout and panel settings immediately
            WorkspaceManager.ApplyCapturedCoachUISnapshotIfPending(consumePendingFlag: false);

            // Schedule a 1-frame deferred refresh to handle any late UI layout adjustments
            StartCoroutine(DeferredEditorReturnRefresh(focusedPath));
        }

        private System.Collections.IEnumerator DeferredEditorReturnRefresh(string activePath)
        {
            yield return null;

            // Ensure tutorial remains hidden after all initial frame scripts and layouts complete
            if (OnboardingTutorialController.Instance != null)
            {
                OnboardingTutorialController.Instance.DismissTutorialImmediate();
            }
            var tut = FindFirstObjectByType<OnboardingTutorialController>(FindObjectsInactive.Include);
            if (tut != null)
            {
                tut.DismissTutorialImmediate();
            }

            // Re-verify pre-existing Coach UI layout after all initial frame Start() / layout rebuilds complete
            WorkspaceManager.ApplyCapturedCoachUISnapshotIfPending(consumePendingFlag: true, applyCameraState: false);

            // Clear the return flags now that all scene scripts (Awake, Start, UI layouts) have finished
            VideoEditorController.IsReturningFromEditor = false;
            if (PlayerPrefs.HasKey(VideoEditorController.PREF_KEY_RETURNING_FROM_EDITOR))
            {
                PlayerPrefs.DeleteKey(VideoEditorController.PREF_KEY_RETURNING_FROM_EDITOR);
            }

            CoachTraineeSplitScreenController.IsReturningFromSplitScreen = false;
            if (PlayerPrefs.HasKey(CoachTraineeSplitScreenController.PREF_KEY_RETURNING_FROM_SPLITSCREEN))
            {
                PlayerPrefs.DeleteKey(CoachTraineeSplitScreenController.PREF_KEY_RETURNING_FROM_SPLITSCREEN);
            }
            PlayerPrefs.Save();

            UpdateCurrentlyLoadedText(activePath);
            RefreshDropdown(activePath);

            var replayCtrl = FindFirstObjectByType<ReplayControllerPanel>(FindObjectsInactive.Include);
            if (replayCtrl != null)
            {
                replayCtrl.RefreshAnnotationNavigation();
                replayCtrl.RebuildTimelineMarkers();
                replayCtrl.UpdateLoadedStatusBar();
            }

            // Check if user explicitly clicked "AUTO DETECT" before returning to the Coach UI
            MotionStagePlayingPopup.EnsureInstance();

            bool splitAutoDetected = CoachTraineeSplitScreenController.HandoffCoachAutoDetected ||
                                     CoachTraineeSplitScreenController.HandoffTraineeAutoDetected;
            bool editorAutoDetected = VideoEditorController.ShowStagesPopupOnReturn &&
                                      VideoEditorController.LastAutoDetectResult != null;

            if (PlayerPrefs.HasKey(VideoEditorController.PREF_KEY_SHOW_STAGES_POPUP))
            {
                PlayerPrefs.DeleteKey(VideoEditorController.PREF_KEY_SHOW_STAGES_POPUP);
                PlayerPrefs.Save();
            }

            if (splitAutoDetected)
            {
                var fileMgr = MotionFileManager.Instance ?? FindFirstObjectByType<MotionFileManager>(FindObjectsInactive.Include);
                LeSoCoClip coachPopupClip = fileMgr != null ? fileMgr.CurrentCoachStandard : CoachTraineeSplitScreenController.HandoffCoachClip;
                LeSoCoClip traineePopupClip = fileMgr != null ? fileMgr.CurrentTraineeAttempt : CoachTraineeSplitScreenController.HandoffTraineeClip;

                MotionStagePlayingPopup.ArmFromSplitScreenAutoDetect(
                    CoachTraineeSplitScreenController.HandoffCoachAutoDetected ? CoachTraineeSplitScreenController.HandoffCoachDetectionResult : null,
                    coachPopupClip,
                    CoachTraineeSplitScreenController.HandoffTraineeAutoDetected ? CoachTraineeSplitScreenController.HandoffTraineeDetectionResult : null,
                    traineePopupClip,
                    currentTargetMode == RecordTargetMode.Coach);

                Debug.Log("[RecordingDashboardPanel] Auto-detected Split Screen motion stages armed for Coach UI top pop-up display.");
            }
            else if (editorAutoDetected)
            {
                VideoEditorController.ShowStagesPopupOnReturn = false;

                var fileMgr = MotionFileManager.Instance ?? FindFirstObjectByType<MotionFileManager>(FindObjectsInactive.Include);
                LeSoCoClip popupClip = (currentTargetMode == RecordTargetMode.Coach && fileMgr != null && fileMgr.CurrentCoachStandard != null)
                    ? fileMgr.CurrentCoachStandard
                    : (fileMgr != null ? fileMgr.CurrentTraineeAttempt : null);

                if (popupClip == null)
                {
                    popupClip = VideoEditorController.ActiveSessionClip ?? VideoEditorController.SessionTraineeClip ?? VideoEditorController.SessionCoachClip;
                }

                var stageResult = VideoEditorController.LastAutoDetectResult;
                MotionStagePlayingPopup.SetDetectionResult(stageResult, popupClip);
                Debug.Log("[RecordingDashboardPanel] Auto-detected motion stages armed for playback top pop-up display.");
            }
        }

        private bool IsAppleStudioLayout()
        {
            return StudioNavigationController.Instance != null ||
                   FindFirstObjectByType<StudioNavigationController>(FindObjectsInactive.Include) != null;
        }

        public void ApplyModernDashboardStyling()
        {
            bool isApple = IsAppleStudioLayout();
            if (isApple)
            {
                if (compareButton != null)
                {
                    bool isCoach = currentTargetMode == RecordTargetMode.Coach;
                    compareButton.interactable = !isCoach;
                    var txt = compareButton.GetComponentInChildren<TextMeshProUGUI>();
                    if (txt != null) txt.color = !isCoach ? ModernUITheme.AppleCyan : new Color(1f, 1f, 1f, 0.30f);
                }
                if (titleInput != null) ModernUITheme.ApplyAppleInputStyling(titleInput);
                if (athleteInput != null) ModernUITheme.ApplyAppleInputStyling(athleteInput);
                if (loadDropdown != null)
                {
                    ModernUITheme.ApplyAppleDropdownStyling(loadDropdown, pillShape: true);
                }
                UpdateModeButtonVisuals();
                EnsureRecordingGlowUI();
                UpdateRecordingGlowVisuals();
                return;
            }

            if (recordButton != null)
            {
                var img = recordButton.GetComponent<Image>();
                if (img != null) img.color = ModernUITheme.BtnRecord;
                ModernUITheme.ApplyButtonOutline(recordButton.gameObject, new Color(0.94f, 0.27f, 0.27f, 0.45f));
            }
            if (stopButton != null)
            {
                var img = stopButton.GetComponent<Image>();
                if (img != null) img.color = ModernUITheme.BtnStop;
                ModernUITheme.ApplyButtonOutline(stopButton.gameObject, ModernUITheme.BtnSlateBorder);
            }
            if (playButton != null)
            {
                ModernUITheme.ApplyButtonOutline(playButton.gameObject, new Color(0.06f, 0.72f, 0.51f, 0.45f));
            }
            if (polishButton != null)
            {
                var img = polishButton.GetComponent<Image>();
                if (img != null && img.color.a < 0.1f) img.color = ModernUITheme.BtnSlateDark;
                ModernUITheme.ApplyButtonOutline(polishButton.gameObject, ModernUITheme.BtnSlateBorder);
            }
            if (compareButton != null)
            {
                var img = compareButton.GetComponent<Image>();
                if (img != null && img.color.a < 0.1f) img.color = ModernUITheme.BtnSlateDark;
                ModernUITheme.ApplyButtonOutline(compareButton.gameObject, ModernUITheme.BtnSlateBorder);
                bool isCoach = currentTargetMode == RecordTargetMode.Coach;
                compareButton.interactable = !isCoach;
                var txt = compareButton.GetComponentInChildren<TextMeshProUGUI>();
                if (txt != null) txt.color = !isCoach ? ModernUITheme.TextAccentCyan : new Color(1f, 1f, 1f, 0.30f);
            }
            if (splitScreenButton != null)
            {
                var img = splitScreenButton.GetComponent<Image>();
                if (img != null) img.color = ModernUITheme.BtnCoachActive;
                ModernUITheme.ApplyButtonOutline(splitScreenButton.gameObject, ModernUITheme.TextAccentGold);
                var txt = splitScreenButton.GetComponentInChildren<TextMeshProUGUI>();
                if (txt != null) { txt.color = ModernUITheme.TextPrimary; txt.fontStyle = FontStyles.Bold; }
            }
            Button resetBtn = resetButton != null ? resetButton : alignButton;
            if (resetBtn != null)
            {
                var img = resetBtn.GetComponent<Image>();
                if (img != null && img.color.a < 0.1f) img.color = ModernUITheme.BtnSlateDark;
                ModernUITheme.ApplyButtonOutline(resetBtn.gameObject, ModernUITheme.BtnSlateBorder);
                var txt = resetBtn.GetComponentInChildren<TextMeshProUGUI>();
                if (txt != null) { txt.color = ModernUITheme.TextPrimary; txt.fontStyle = FontStyles.Bold; }
            }
            Button actualSaveBtn = saveButton != null ? saveButton : saveTraineeButton;
            if (actualSaveBtn != null)
            {
                var img = actualSaveBtn.GetComponent<Image>();
                if (img != null) img.color = ModernUITheme.BtnSave;
                ModernUITheme.ApplyButtonOutline(actualSaveBtn.gameObject, new Color(0.15f, 0.38f, 0.85f, 0.45f));
                
                var labelImg = actualSaveBtn.transform.Find("FloppyDisk/Label")?.GetComponent<Image>();
                if (labelImg != null) labelImg.color = ModernUITheme.BtnSave;
                var sliderImg = actualSaveBtn.transform.Find("FloppyDisk/Slider")?.GetComponent<Image>();
                if (sliderImg != null) sliderImg.color = ModernUITheme.BtnSave;
            }
            Button actualLoadBtn = loadButton != null ? loadButton : loadTraineeButton;
            if (actualLoadBtn != null)
            {
                var img = actualLoadBtn.GetComponent<Image>();
                if (img != null) img.color = ModernUITheme.BtnLoad;
                ModernUITheme.ApplyButtonOutline(actualLoadBtn.gameObject, new Color(0.85f, 0.50f, 0.05f, 0.45f));
            }
            if (folderButton != null)
            {
                var img = folderButton.GetComponent<Image>();
                if (img != null) img.color = ModernUITheme.BtnFolder;
                ModernUITheme.ApplyButtonOutline(folderButton.gameObject, ModernUITheme.BtnSlateBorder);
            }
            if (titleInput != null) ModernUITheme.ApplyInputStyling(titleInput);
            if (athleteInput != null) ModernUITheme.ApplyInputStyling(athleteInput);

            if (loadDropdown != null)
            {
                var ddImg = loadDropdown.GetComponent<Image>();
                if (ddImg != null) ddImg.color = ModernUITheme.InputBg;
                ModernUITheme.ApplyCardOutline(loadDropdown.gameObject, ModernUITheme.InputBorder);
                if (loadDropdown.captionText != null) loadDropdown.captionText.color = ModernUITheme.TextPrimary;
            }

            Transform jvcTag = transform.Find("JVC_Slideout_Tag");
            if (jvcTag != null)
            {
                var jvcImg = jvcTag.GetComponent<Image>();
                if (jvcImg != null) jvcImg.color = new Color(0.09f, 0.12f, 0.18f, 0.95f);
                ModernUITheme.ApplyButtonOutline(jvcTag.gameObject, new Color(0.01f, 0.52f, 0.78f, 0.5f));
            }

            EnsureRecordingGlowUI();
            UpdateRecordingGlowVisuals();
        }

        /// <summary>
        /// Resolves the root GameObject of the Recording Dashboard UI panel.
        /// </summary>
        public GameObject ResolveDashboardPanelObject()
        {
            if (dashboardPanelRoot != null) return dashboardPanelRoot;

            var autoPanel = GameObject.Find("RecordingDashboard_AutoBuilt");
            if (autoPanel != null)
            {
                dashboardPanelRoot = autoPanel;
                return dashboardPanelRoot;
            }

            var dock = GetComponent<DockablePanel>() ?? GetComponentInParent<DockablePanel>();
            if (dock != null)
            {
                dashboardPanelRoot = dock.gameObject;
                return dashboardPanelRoot;
            }

            if (GetComponent<RectTransform>() != null)
            {
                dashboardPanelRoot = gameObject;
                return dashboardPanelRoot;
            }

            return null;
        }

        /// <summary>
        /// Ensures the recording glow exists exclusively on the top-left Recording Dashboard icon picture
        /// (Top_Header_Bar/IconFrame) so only the recording icon picture glows while a session is being recorded.
        /// </summary>
        public void EnsureRecordingGlowUI()
        {
            GameObject panelGO = ResolveDashboardPanelObject();
            if (panelGO == null) return;

            // Clean up any legacy full-panel or record-button glow objects if present
            Transform legacyPanelGlow = panelGO.transform.Find("Recording_Glow_Frame");
            if (legacyPanelGlow != null)
            {
                if (recordingGlowFrame == legacyPanelGlow.gameObject) recordingGlowFrame = null;
                if (Application.isPlaying) Destroy(legacyPanelGlow.gameObject);
                else DestroyImmediate(legacyPanelGlow.gameObject);
            }

            if (recordButton != null)
            {
                Transform legacyBtnGlow = recordButton.transform.Find("Record_Button_Glow");
                if (legacyBtnGlow != null)
                {
                    if (Application.isPlaying) Destroy(legacyBtnGlow.gameObject);
                    else DestroyImmediate(legacyBtnGlow.gameObject);
                }
            }

            Transform headerT = panelGO.transform.Find("Top_Header_Bar");
            Transform iconFrameT = headerT != null ? headerT.Find("IconFrame") : panelGO.transform.Find("IconFrame");
            if (iconFrameT == null) return;

            dashboardIconFrameImage = iconFrameT.GetComponent<Image>();
            dashboardIconFrameOutline = iconFrameT.GetComponent<Outline>();
            if (dashboardIconFrameOutline == null)
            {
                dashboardIconFrameOutline = iconFrameT.gameObject.AddComponent<Outline>();
                dashboardIconFrameOutline.effectColor = new Color(1f, 0.25f, 0.25f, 0.90f);
                dashboardIconFrameOutline.effectDistance = new Vector2(2f, -2f);
                dashboardIconFrameOutline.enabled = false;
            }

            if (recordingGlowFrame == null || recordingGlowFrame.transform.parent != iconFrameT)
            {
                Transform existingGlow = iconFrameT.Find("Recording_Glow_Frame");
                if (existingGlow != null)
                {
                    recordingGlowFrame = existingGlow.gameObject;
                    BindRecordingGlowFrameImages(recordingGlowFrame.transform);
                }
                else
                {
                    recordingGlowFrame = BuildIconPictureGlowFrame(iconFrameT);
                }
            }
            else if (glowBorderImages.Count == 0 && iconRadialGlowImage == null)
            {
                BindRecordingGlowFrameImages(recordingGlowFrame.transform);
            }
        }

        private GameObject BuildIconPictureGlowFrame(Transform iconFrameParent)
        {
            GameObject frameGO = new GameObject("Recording_Glow_Frame", typeof(RectTransform), typeof(CanvasGroup), typeof(LayoutElement));
            frameGO.transform.SetParent(iconFrameParent, false);
            frameGO.transform.SetAsLastSibling();

            RectTransform rt = frameGO.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;

            CanvasGroup cg = frameGO.GetComponent<CanvasGroup>();
            cg.blocksRaycasts = false;
            cg.interactable = false;

            LayoutElement le = frameGO.GetComponent<LayoutElement>();
            le.ignoreLayout = true;

            glowHaloImages.Clear();
            glowInnerRimImages.Clear();
            glowBorderImages.Clear();

            // 1. Radial LED bloom directly over the circular recording icon picture
            GameObject radialGO = new GameObject("Icon_Radial_Glow", typeof(RectTransform), typeof(Image));
            radialGO.transform.SetParent(frameGO.transform, false);
            RectTransform radialRT = radialGO.GetComponent<RectTransform>();
            radialRT.anchorMin = Vector2.zero;
            radialRT.anchorMax = Vector2.one;
            radialRT.offsetMin = new Vector2(-4f, -4f);
            radialRT.offsetMax = new Vector2(4f, 4f);
            iconRadialGlowImage = radialGO.GetComponent<Image>();
            iconRadialGlowImage.sprite = GetRecordingIconRadialGlowSprite();
            iconRadialGlowImage.color = new Color(1f, 0.22f, 0.22f, 0.85f);
            iconRadialGlowImage.raycastTarget = false;
            iconRadialGlowImage.maskable = false;

            // 2. Soft outer halo around the 45x45 picture frame (maskable = false so IconFrame's Mask does not clip it)
            Color haloCol = new Color(1.00f, 0.18f, 0.18f, 0.45f);
            glowHaloImages.Add(CreateGlowEdge("Halo_Top", frameGO.transform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 0f), new Vector2(10f, 5f), Vector2.zero, haloCol));
            glowHaloImages.Add(CreateGlowEdge("Halo_Bottom", frameGO.transform, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 1f), new Vector2(10f, 5f), Vector2.zero, haloCol));
            glowHaloImages.Add(CreateGlowEdge("Halo_Left", frameGO.transform, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(1f, 0.5f), new Vector2(5f, 10f), Vector2.zero, haloCol));
            glowHaloImages.Add(CreateGlowEdge("Halo_Right", frameGO.transform, new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 0.5f), new Vector2(5f, 10f), Vector2.zero, haloCol));

            // 3. Soft inner rim glow inside the 45x45 picture frame
            Color innerCol = new Color(1.00f, 0.22f, 0.22f, 0.32f);
            glowInnerRimImages.Add(CreateGlowEdge("InnerGlow_Top", frameGO.transform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(-4f, 4f), new Vector2(0f, -2f), innerCol));
            glowInnerRimImages.Add(CreateGlowEdge("InnerGlow_Bottom", frameGO.transform, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(-4f, 4f), new Vector2(0f, 2f), innerCol));
            glowInnerRimImages.Add(CreateGlowEdge("InnerGlow_Left", frameGO.transform, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), new Vector2(4f, -4f), new Vector2(2f, 0f), innerCol));
            glowInnerRimImages.Add(CreateGlowEdge("InnerGlow_Right", frameGO.transform, new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(1f, 0.5f), new Vector2(4f, -4f), new Vector2(-2f, 0f), innerCol));

            // 4. Crisp glowing border right around the 45x45 picture frame
            Color borderCol = new Color(1.00f, 0.28f, 0.28f, 0.95f);
            glowBorderImages.Add(CreateGlowEdge("Border_Top", frameGO.transform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, 2f), Vector2.zero, borderCol));
            glowBorderImages.Add(CreateGlowEdge("Border_Bottom", frameGO.transform, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 2f), Vector2.zero, borderCol));
            glowBorderImages.Add(CreateGlowEdge("Border_Left", frameGO.transform, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), new Vector2(2f, 0f), Vector2.zero, borderCol));
            glowBorderImages.Add(CreateGlowEdge("Border_Right", frameGO.transform, new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(1f, 0.5f), new Vector2(2f, 0f), Vector2.zero, borderCol));

            frameGO.SetActive(false);
            return frameGO;
        }

        private void BindRecordingGlowFrameImages(Transform frameT)
        {
            if (frameT == null) return;
            glowHaloImages.Clear();
            glowInnerRimImages.Clear();
            glowBorderImages.Clear();
            iconRadialGlowImage = null;

            foreach (Transform child in frameT)
            {
                Image img = child.GetComponent<Image>();
                if (img == null) continue;
                img.raycastTarget = false;
                img.maskable = false;
                if (child.name == "Icon_Radial_Glow")
                {
                    iconRadialGlowImage = img;
                    if (iconRadialGlowImage.sprite == null)
                        iconRadialGlowImage.sprite = GetRecordingIconRadialGlowSprite();
                }
                else if (child.name.StartsWith("Halo_", System.StringComparison.Ordinal))
                    glowHaloImages.Add(img);
                else if (child.name.StartsWith("InnerGlow_", System.StringComparison.Ordinal))
                    glowInnerRimImages.Add(img);
                else if (child.name.StartsWith("Border_", System.StringComparison.Ordinal))
                    glowBorderImages.Add(img);
            }
        }

        private static Sprite GetRecordingIconRadialGlowSprite()
        {
            if (s_RecordingIconRadialGlowSprite != null) return s_RecordingIconRadialGlowSprite;

            const int size = 128;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "LeSoCo_RecordingIcon_RadialGlow",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.DontSaveInBuild | HideFlags.DontSaveInEditor
            };

            Color32[] pixels = new Color32[size * size];
            float center = size * 0.5f;

            for (int y = 0; y < size; y++)
            {
                float dy = ((y + 0.5f) - center) / center;
                for (int x = 0; x < size; x++)
                {
                    float dx = ((x + 0.5f) - center) / center;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);

                    // Core bloom over the center red dot (d <= 0.28) + ring glow over the outer ring (d ~ 0.43) + soft radial halo
                    float coreGlow = Mathf.Exp(-d * d * 9.5f);
                    float ringDist = d - 0.43f;
                    float ringGlow = Mathf.Exp(-ringDist * ringDist * 85f) * 0.65f;
                    float radialFalloff = Mathf.Clamp01(1f - d);
                    float ambientHalo = radialFalloff * radialFalloff * 0.40f;

                    float alpha = Mathf.Clamp01(coreGlow * 0.72f + ringGlow + ambientHalo);
                    byte r = 255;
                    byte g = (byte)Mathf.Clamp(Mathf.RoundToInt(40f + coreGlow * 70f), 0, 255);
                    byte b = (byte)Mathf.Clamp(Mathf.RoundToInt(40f + coreGlow * 70f), 0, 255);
                    byte a = (byte)Mathf.RoundToInt(alpha * 255f);
                    pixels[y * size + x] = new Color32(r, g, b, a);
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, false);

            s_RecordingIconRadialGlowSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
            s_RecordingIconRadialGlowSprite.name = "LeSoCo_RecordingIcon_RadialGlow";
            return s_RecordingIconRadialGlowSprite;
        }

        private static Image CreateGlowEdge(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 sizeDelta, Vector2 pos, Color color)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = pivot;
            rt.sizeDelta = sizeDelta;
            rt.anchoredPosition = pos;
            Image img = go.GetComponent<Image>();
            img.color = color;
            img.raycastTarget = false;
            img.maskable = false;
            return img;
        }

        /// <summary>
        /// Returns true if a motion capture session is currently being recorded.
        /// </summary>
        public bool IsSessionRecording()
        {
            var ringBuffer = GetRingBuffer();
            if (ringBuffer != null && ringBuffer.isManualRecording)
            {
                return true;
            }
            return false;
        }

        /// <summary>
        /// Updates the Recording Dashboard's top-left icon picture glow effect to indicate
        /// whether the session is currently being recorded.
        /// </summary>
        public void UpdateRecordingGlowVisuals(bool? isRecordingOverride = null)
        {
            EnsureRecordingGlowUI();

            bool isRec = isRecordingOverride ?? IsSessionRecording();
            float pulse = (Mathf.Sin(Time.unscaledTime * 5f) + 1f) * 0.5f;

            if (recordingGlowFrame != null)
            {
                if (recordingGlowFrame.activeSelf != isRec)
                {
                    recordingGlowFrame.SetActive(isRec);
                }

                if (isRec)
                {
                    recordingGlowFrame.transform.SetAsLastSibling();

                    if (iconRadialGlowImage != null)
                    {
                        iconRadialGlowImage.color = new Color(1f, 0.25f, 0.25f, Mathf.Lerp(0.45f, 0.90f, pulse));
                    }

                    Color borderCol = Color.Lerp(
                        new Color(0.94f, 0.18f, 0.18f, 0.85f),
                        new Color(1.00f, 0.40f, 0.40f, 1.00f),
                        pulse);
                    Color innerCol = new Color(1.00f, 0.22f, 0.22f, Mathf.Lerp(0.18f, 0.38f, pulse));
                    Color haloCol = new Color(1.00f, 0.18f, 0.18f, Mathf.Lerp(0.25f, 0.52f, pulse));

                    for (int i = 0; i < glowBorderImages.Count; i++)
                    {
                        if (glowBorderImages[i] != null) glowBorderImages[i].color = borderCol;
                    }
                    for (int i = 0; i < glowInnerRimImages.Count; i++)
                    {
                        if (glowInnerRimImages[i] != null) glowInnerRimImages[i].color = innerCol;
                    }
                    for (int i = 0; i < glowHaloImages.Count; i++)
                    {
                        if (glowHaloImages[i] != null) glowHaloImages[i].color = haloCol;
                    }
                }
            }

            if (dashboardIconFrameImage != null)
            {
                if (isRec)
                {
                    dashboardIconFrameImage.color = Color.Lerp(
                        new Color(0.45f, 0.10f, 0.12f, 1f),
                        ModernUITheme.BtnRecord,
                        pulse);
                }
                else
                {
                    dashboardIconFrameImage.color = new Color(0.12f, 0.12f, 0.12f, 1f);
                }
            }

            if (dashboardIconFrameOutline != null)
            {
                dashboardIconFrameOutline.enabled = isRec;
                if (isRec)
                {
                    dashboardIconFrameOutline.effectColor = new Color(1f, 0.30f, 0.30f, Mathf.Lerp(0.60f, 1.00f, pulse));
                    dashboardIconFrameOutline.effectDistance = new Vector2(2f, -2f);
                }
            }

            if (recordingIndicator != null)
            {
                recordingIndicator.color = isRec
                    ? Color.Lerp(new Color(0.65f, 0.12f, 0.12f, 1f), ModernUITheme.AppleRed, pulse)
                    : ModernUITheme.AppleGreen;
            }

            if (IsAppleStudioLayout() && recordButton != null)
            {
                var recOutline = recordButton.GetComponent<Outline>();
                if (recOutline != null)
                {
                    recOutline.effectColor = isRec
                        ? new Color(1f, 0.35f, 0.32f, Mathf.Lerp(0.45f, 0.95f, pulse))
                        : new Color(1f, 0.27f, 0.23f, 0.25f);
                    recOutline.effectDistance = isRec ? new Vector2(2.5f, -2.5f) : new Vector2(1f, -1f);
                }
            }
        }

        private void ResolveUIReferences()
        {
            if (saveButton == null) saveButton = saveTraineeButton;
            if (loadButton == null) loadButton = loadTraineeButton;

            if (IsAppleStudioLayout())
            {
                ResolveAppleStudioFpsSelectorUI();
                return;
            }

            var panelGO = GameObject.Find("RecordingDashboard_AutoBuilt");
            if (panelGO != null)
            {
                var contentContainer = panelGO.transform.Find("Content_Container");
                if (contentContainer != null)
                {
                    var vlg = contentContainer.GetComponent<VerticalLayoutGroup>();
                    if (vlg != null)
                    {
                        vlg.padding = new RectOffset(50, 50, 10, 10);
                        vlg.spacing = 8;
                    }

                    var actionSpacer = contentContainer.Find("ActionSpacer");
                    if (actionSpacer != null)
                    {
                        var le = actionSpacer.GetComponent<LayoutElement>();
                        if (le != null) { le.minHeight = 0; le.preferredHeight = 0; }
                    }

                    var recordRow = contentContainer.Find("Record_Row");
                    if (recordRow != null)
                    {
                        var rowLe = recordRow.GetComponent<LayoutElement>();
                        if (rowLe != null) { rowLe.minHeight = 52; rowLe.preferredHeight = 52; }
                        foreach (Transform child in recordRow)
                        {
                            var le = child.GetComponent<LayoutElement>();
                            if (le != null) { le.minHeight = 52; le.preferredHeight = 52; }
                        }
                    }

                    var actionRow = contentContainer.Find("Action_Row");
                    if (actionRow != null)
                    {
                        var rowLe = actionRow.GetComponent<LayoutElement>();
                        if (rowLe != null) { rowLe.minHeight = 44; rowLe.preferredHeight = 44; }
                        foreach (Transform child in actionRow)
                        {
                            var le = child.GetComponent<LayoutElement>();
                            if (le != null) { le.minHeight = 44; le.preferredHeight = 44; }
                        }
                    }

                    var saveLoadRow = contentContainer.Find("SaveLoad_Row");
                    if (saveLoadRow != null)
                    {
                        var rowLe = saveLoadRow.GetComponent<LayoutElement>();
                        if (rowLe != null) { rowLe.minHeight = 40; rowLe.preferredHeight = 40; }
                        foreach (Transform child in saveLoadRow)
                        {
                            var le = child.GetComponent<LayoutElement>();
                            if (le != null) { le.minHeight = 40; le.preferredHeight = 40; }
                        }
                    }

                    var statusTxt = contentContainer.Find("Status_Text");
                    if (statusTxt != null)
                    {
                        var le = statusTxt.GetComponent<LayoutElement>();
                        if (le != null) { le.minHeight = 24; le.preferredHeight = 24; }
                    }

                    var titleInp = contentContainer.Find("Title_Input");
                    if (titleInp != null)
                    {
                        var le = titleInp.GetComponent<LayoutElement>();
                        if (le != null) { le.minHeight = 32; le.preferredHeight = 32; }
                    }

                    var athleteInp = contentContainer.Find("Athlete_Input");
                    if (athleteInp != null)
                    {
                        var le = athleteInp.GetComponent<LayoutElement>();
                        if (le != null) { le.minHeight = 32; le.preferredHeight = 32; }
                    }

                    var loadDrop = contentContainer.Find("Load_Dropdown");
                    if (loadDrop != null)
                    {
                        var le = loadDrop.GetComponent<LayoutElement>();
                        if (le != null) { le.minHeight = 32; le.preferredHeight = 32; }
                    }

                    var loadedTxt = contentContainer.Find("CurrentlyLoaded_Text");
                    if (loadedTxt != null)
                    {
                        var le = loadedTxt.GetComponent<LayoutElement>();
                        if (le != null) { le.minHeight = 28; le.preferredHeight = 28; }
                    }

                    var modeRow = contentContainer.Find("Mode_Selector_Row");
                    if (modeRow == null)
                    {
                        modeRow = CreateModeSelectorRow(contentContainer);
                    }
                    else
                    {
                        var le = modeRow.GetComponent<LayoutElement>();
                        if (le != null) { le.minHeight = 32; le.preferredHeight = 32; }
                        foreach (Transform child in modeRow)
                        {
                            var childLe = child.GetComponent<LayoutElement>();
                            if (childLe != null) { childLe.minHeight = 32; childLe.preferredHeight = 32; }
                        }
                    }

                    if (modeRow != null)
                    {
                        if (traineeModeButton == null)
                            traineeModeButton = modeRow.Find("Trainee_Mode_Button")?.GetComponent<Button>();
                        if (coachModeButton == null)
                            coachModeButton = modeRow.Find("Coach_Mode_Button")?.GetComponent<Button>();
                    }

                    var fpsRow = contentContainer.Find("FPS_Selector_Row");
                    if (fpsRow == null)
                    {
                        fpsRow = CreateFpsSelectorRow(contentContainer);
                    }
                    else
                    {
                        var le = fpsRow.GetComponent<LayoutElement>();
                        if (le != null) { le.minHeight = 28; le.preferredHeight = 28; }
                        foreach (Transform child in fpsRow)
                        {
                            var childLe = child.GetComponent<LayoutElement>();
                            if (childLe != null) { childLe.minHeight = 28; childLe.preferredHeight = 28; }
                        }
                    }

                    if (fpsRow != null)
                    {
                        if (fps60Button == null)
                            fps60Button = fpsRow.Find("FPS_60_Button")?.GetComponent<Button>();
                        if (fps120Button == null)
                            fps120Button = fpsRow.Find("FPS_120_Button")?.GetComponent<Button>();
                    }
                }

                if (saveButton == null)
                {
                    var btn = panelGO.transform.Find("Content_Container/SaveLoad_Row/Save_Button")?.GetComponent<Button>();
                    if (btn != null) { saveButton = btn; saveTraineeButton = btn; }
                }
                if (loadButton == null)
                {
                    var btn = panelGO.transform.Find("Content_Container/SaveLoad_Row/Load_Button")?.GetComponent<Button>();
                    if (btn != null) { loadButton = btn; loadTraineeButton = btn; }
                }
                if (folderButton == null)
                {
                    var btn = panelGO.transform.Find("Content_Container/SaveLoad_Row/Folder_Button")?.GetComponent<Button>();
                    if (btn != null) folderButton = btn;
                }
                if (currentlyLoadedText == null)
                {
                    var txt = panelGO.transform.Find("Content_Container/CurrentlyLoaded_Text")?.GetComponent<TextMeshProUGUI>();
                    if (txt != null) currentlyLoadedText = txt;
                }
                if (loadDropdown == null)
                {
                    var dd = panelGO.transform.Find("Content_Container/Load_Dropdown")?.GetComponent<Dropdown>();
                    if (dd != null) loadDropdown = dd;
                }
                if (titleInput == null)
                {
                    var ti = panelGO.transform.Find("Content_Container/Title_Input")?.GetComponent<TMP_InputField>();
                    if (ti != null) titleInput = ti;
                }
                if (athleteInput == null)
                {
                    var ai = panelGO.transform.Find("Content_Container/Athlete_Input")?.GetComponent<TMP_InputField>();
                    if (ai != null) athleteInput = ai;
                }
                if (recordButton == null)
                {
                    var rb = panelGO.transform.Find("Content_Container/Record_Row/Record_Button")?.GetComponent<Button>();
                    if (rb != null) recordButton = rb;
                }
                if (stopButton == null)
                {
                    var sb = panelGO.transform.Find("Content_Container/Record_Row/Stop_Button")?.GetComponent<Button>();
                    if (sb != null) stopButton = sb;
                }
                if (playButton == null)
                {
                    var pb = panelGO.transform.Find("Content_Container/Record_Row/Play_Button")?.GetComponent<Button>();
                    if (pb != null) playButton = pb;
                }
                if (polishButton == null)
                {
                    var btn = panelGO.transform.Find("Content_Container/Action_Row/Polish_Button")?.GetComponent<Button>();
                    if (btn != null) polishButton = btn;
                }
                if (compareButton == null)
                {
                    var btn = panelGO.transform.Find("Content_Container/Action_Row/Compare_Button")?.GetComponent<Button>();
                    if (btn != null) compareButton = btn;
                }
                // If an old SplitScreen_Row existed in Content_Container, clean it up (moved to Global Toolbar)
                if (contentContainer != null)
                {
                    var oldRow = contentContainer.Find("SplitScreen_Row");
                    if (oldRow != null)
                    {
                        if (Application.isPlaying) Destroy(oldRow.gameObject);
                        else DestroyImmediate(oldRow.gameObject);
                    }
                }
                if (splitScreenButton == null)
                {
                    var tbBtn = GameObject.Find("Btn_SplitScreen")?.GetComponent<Button>();
                    if (tbBtn != null) splitScreenButton = tbBtn;
                }
                if (resetButton == null)
                {
                    var btn = panelGO.transform.Find("Content_Container/Action_Row/Reset_Button")?.GetComponent<Button>();
                    if (btn != null) resetButton = btn;
                }
                if (alignButton == null)
                {
                    var btn = panelGO.transform.Find("Content_Container/Action_Row/Align_Button")?.GetComponent<Button>();
                    if (btn != null) alignButton = btn;
                }
                if (resetButton == null && alignButton != null)
                {
                    resetButton = alignButton;
                }
                if (alignButton == null && resetButton != null)
                {
                    alignButton = resetButton;
                }
                if (statusText == null)
                {
                    var st = panelGO.transform.Find("Content_Container/Status_Text")?.GetComponent<TextMeshProUGUI>();
                    if (st != null) statusText = st;
                }
            }

            if (currentTargetMode == RecordTargetMode.Coach)
            {
                if (athleteInput != null && (string.IsNullOrWhiteSpace(athleteInput.text) || athleteInput.text == "Athlete"))
                {
                    athleteInput.text = "Coach";
                }
                if (titleInput != null && (string.IsNullOrWhiteSpace(titleInput.text) || titleInput.text == "Kick_Attempt"))
                {
                    titleInput.text = "Coach_Benchmark";
                }
            }
        }

        private Transform CreateModeSelectorRow(Transform contentContainer)
        {
            GameObject rowGO = new GameObject("Mode_Selector_Row", typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
            rowGO.transform.SetParent(contentContainer, false);

            Transform recRow = contentContainer.Find("Record_Row");
            if (recRow != null)
            {
                rowGO.transform.SetSiblingIndex(recRow.GetSiblingIndex());
            }

            HorizontalLayoutGroup hlg = rowGO.GetComponent<HorizontalLayoutGroup>();
            hlg.spacing = 10;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = true;
            hlg.childForceExpandHeight = false;
            hlg.padding = new RectOffset(10, 10, 0, 0);

            LayoutElement le = rowGO.GetComponent<LayoutElement>();
            le.minHeight = 32;
            le.preferredHeight = 32;

            traineeModeButton = CreateModeButton("Trainee_Mode_Button", "👤 TRAINEE", rowGO.transform, () => SetRecordTargetMode(RecordTargetMode.Trainee));
            coachModeButton = CreateModeButton("Coach_Mode_Button", "🏆 COACH", rowGO.transform, () => SetRecordTargetMode(RecordTargetMode.Coach));

            return rowGO.transform;
        }

        private Button CreateModeButton(string name, string label, Transform parent, UnityEngine.Events.UnityAction onClick)
        {
            GameObject btnGO = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button), typeof(LayoutElement));
            btnGO.transform.SetParent(parent, false);

            LayoutElement le = btnGO.GetComponent<LayoutElement>();
            le.minHeight = 32;
            le.preferredHeight = 32;

            Button btn = btnGO.GetComponent<Button>();
            Image img = btnGO.GetComponent<Image>();
            img.color = new Color(0.25f, 0.25f, 0.28f);

            GameObject textGO = new GameObject("Text", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
            textGO.transform.SetParent(btnGO.transform, false);
            TextMeshProUGUI tmp = textGO.GetComponent<TextMeshProUGUI>();
            tmp.text = label;
            tmp.fontSize = 15;
            tmp.fontStyle = FontStyles.Bold;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = Color.white;

            RectTransform rect = textGO.GetComponent<RectTransform>();
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.sizeDelta = Vector2.zero;

            btn.onClick.AddListener(onClick);
            return btn;
        }

        private void ResolveAppleStudioFpsSelectorUI()
        {
            Transform tabRoot = dashboardPanelRoot != null
                ? dashboardPanelRoot.transform
                : (traineeModeButton != null && traineeModeButton.transform.parent != null ? traineeModeButton.transform.parent.parent : null);
            if (tabRoot == null) return;

            Transform existingTrack = tabRoot.Find("FPS_Segmented_Track");
            if (existingTrack != null)
            {
                if (fps60Button == null) fps60Button = existingTrack.Find("FPS_60_Button")?.GetComponent<Button>();
                if (fps120Button == null) fps120Button = existingTrack.Find("FPS_120_Button")?.GetComponent<Button>();
                return;
            }

            if (fps60Button != null && fps120Button != null) return;

            GameObject segCard = new GameObject("FPS_Segmented_Track", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
            segCard.transform.SetParent(tabRoot, false);

            Transform modeTrack = tabRoot.Find("Mode_Segmented_Track");
            if (modeTrack != null)
            {
                segCard.transform.SetSiblingIndex(modeTrack.GetSiblingIndex() + 1);
            }

            LayoutElement trackLe = segCard.GetComponent<LayoutElement>();
            trackLe.preferredHeight = 36f;
            trackLe.minHeight = 36f;
            ModernUITheme.ApplyApplePill(segCard, ModernUITheme.ApplePillTrack, ModernUITheme.AppleDivider);

            HorizontalLayoutGroup segHlg = segCard.GetComponent<HorizontalLayoutGroup>();
            segHlg.padding = new RectOffset(4, 4, 4, 4);
            segHlg.spacing = 4f;
            segHlg.childControlWidth = true;
            segHlg.childControlHeight = true;
            segHlg.childForceExpandWidth = true;
            segHlg.childForceExpandHeight = true;

            fps60Button = CreateAppleFpsPillButton("FPS_60_Button", "60 FPS", segCard.transform, 28f);
            fps120Button = CreateAppleFpsPillButton("FPS_120_Button", "120 FPS", segCard.transform, 28f);
            TooltipTrigger.SetTooltip(fps60Button.gameObject, "<b>60 FPS Recording</b>\nStandard 60 frames per second capture session.");
            TooltipTrigger.SetTooltip(fps120Button.gameObject, "<b>120 FPS Recording</b>\nHigh-speed 120 FPS capture for smoother JVC speed tuning and Motion Editor slow-motion playback.");
        }

        private Button CreateAppleFpsPillButton(string name, string label, Transform parent, float height)
        {
            GameObject btnGO = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button), typeof(LayoutElement));
            btnGO.transform.SetParent(parent, false);

            LayoutElement le = btnGO.GetComponent<LayoutElement>();
            le.minHeight = height;
            le.preferredHeight = height;
            le.flexibleWidth = 1f;

            Button btn = btnGO.GetComponent<Button>();
            ModernUITheme.ApplyApplePill(btnGO, ModernUITheme.ApplePillInactive, ModernUITheme.AppleDivider);

            GameObject textGO = new GameObject("Text", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
            textGO.transform.SetParent(btnGO.transform, false);
            TextMeshProUGUI tmp = textGO.GetComponent<TextMeshProUGUI>();
            tmp.text = label;
            tmp.fontSize = 12.5f;
            tmp.fontStyle = FontStyles.Normal;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = ModernUITheme.AppleTextSecondary;
            tmp.raycastTarget = false;

            RectTransform rect = textGO.GetComponent<RectTransform>();
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.sizeDelta = Vector2.zero;

            return btn;
        }

        private Transform CreateFpsSelectorRow(Transform contentContainer)
        {
            GameObject rowGO = new GameObject("FPS_Selector_Row", typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
            rowGO.transform.SetParent(contentContainer, false);

            Transform recRow = contentContainer.Find("Record_Row");
            if (recRow != null)
            {
                rowGO.transform.SetSiblingIndex(recRow.GetSiblingIndex());
            }

            HorizontalLayoutGroup hlg = rowGO.GetComponent<HorizontalLayoutGroup>();
            hlg.spacing = 10;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = true;
            hlg.childForceExpandHeight = false;
            hlg.padding = new RectOffset(10, 10, 0, 0);

            LayoutElement le = rowGO.GetComponent<LayoutElement>();
            le.minHeight = 28;
            le.preferredHeight = 28;

            fps60Button = CreateModeButton("FPS_60_Button", "60 FPS", rowGO.transform, () => SetRecordingFPS(60f));
            fps120Button = CreateModeButton("FPS_120_Button", "120 FPS", rowGO.transform, () => SetRecordingFPS(120f));

            foreach (Transform child in rowGO.transform)
            {
                var childLe = child.GetComponent<LayoutElement>();
                if (childLe != null) { childLe.minHeight = 28; childLe.preferredHeight = 28; }
                var tmp = child.GetComponentInChildren<TextMeshProUGUI>();
                if (tmp != null) tmp.fontSize = 13;
            }

            TooltipTrigger.SetTooltip(fps60Button.gameObject, "<b>60 FPS Recording</b>\nStandard 60 frames per second capture session.");
            TooltipTrigger.SetTooltip(fps120Button.gameObject, "<b>120 FPS Recording</b>\nHigh-speed 120 FPS capture for smoother JVC speed tuning and Motion Editor slow-motion playback.");

            return rowGO.transform;
        }

        public void SetRecordingFPS(float fps)
        {
            float normalizedFps = fps >= 90f ? 120f : 60f;
            var ringBuffer = GetRingBuffer();
            if (ringBuffer != null && ringBuffer.isManualRecording)
            {
                ShowStatus("Stop recording before changing frame rate.", Color.yellow);
                return;
            }

            selectedRecordingFPS = normalizedFps;
            PlayerPrefs.SetFloat(PREF_KEY_RECORDING_FPS, selectedRecordingFPS);
            PlayerPrefs.Save();

            if (ringBuffer != null)
            {
                ringBuffer.SetTargetFPS(selectedRecordingFPS);
            }

            UpdateFpsButtonVisuals();
            ShowStatus($"Recording frame rate: {selectedRecordingFPS:F0} FPS{(selectedRecordingFPS > 60f ? " (Smooth Slow-Mo)" : "")}.", Color.cyan);
        }

        public void UpdateFpsButtonVisuals()
        {
            bool is120 = selectedRecordingFPS >= 90f;
            bool isApple = IsAppleStudioLayout();

            if (fps60Button != null)
            {
                var img = fps60Button.GetComponent<Image>();
                if (img != null)
                {
                    img.color = !is120
                        ? ModernUITheme.BtnTraineeActive
                        : (isApple ? ModernUITheme.ApplePillInactive : ModernUITheme.BtnInactiveMode);
                }
                var txt = fps60Button.GetComponentInChildren<TextMeshProUGUI>();
                if (txt != null)
                {
                    txt.color = !is120 ? ModernUITheme.TextPrimary : ModernUITheme.TextSecondary;
                    if (isApple) txt.fontStyle = !is120 ? FontStyles.Bold : FontStyles.Normal;
                }
                if (!isApple)
                {
                    ModernUITheme.ApplyButtonOutline(fps60Button.gameObject, !is120 ? new Color(0.01f, 0.52f, 0.78f, 0.6f) : ModernUITheme.BtnSlateBorder);
                }
            }

            if (fps120Button != null)
            {
                var img = fps120Button.GetComponent<Image>();
                if (img != null)
                {
                    img.color = is120
                        ? ModernUITheme.BtnTraineeActive
                        : (isApple ? ModernUITheme.ApplePillInactive : ModernUITheme.BtnInactiveMode);
                }
                var txt = fps120Button.GetComponentInChildren<TextMeshProUGUI>();
                if (txt != null)
                {
                    txt.color = is120 ? ModernUITheme.TextPrimary : ModernUITheme.TextSecondary;
                    if (isApple) txt.fontStyle = is120 ? FontStyles.Bold : FontStyles.Normal;
                }
                if (!isApple)
                {
                    ModernUITheme.ApplyButtonOutline(fps120Button.gameObject, is120 ? new Color(0.01f, 0.52f, 0.78f, 0.6f) : ModernUITheme.BtnSlateBorder);
                }
            }
        }

        public bool HasCoachMotionData()
        {
            var fileMgr = MotionFileManager.Instance ?? FindFirstObjectByType<MotionFileManager>(FindObjectsInactive.Include);
            if (fileMgr != null && fileMgr.CurrentCoachStandard != null && fileMgr.CurrentCoachStandard.HasMotionFrames(0))
            {
                return true;
            }
            var rm = GetReplayManager();
            if (rm != null && rm.HasCoachData())
            {
                return true;
            }
            return false;
        }

        public bool HasTraineeMotionData()
        {
            var fileMgr = MotionFileManager.Instance ?? FindFirstObjectByType<MotionFileManager>(FindObjectsInactive.Include);
            if (fileMgr != null && fileMgr.CurrentTraineeAttempt != null && fileMgr.CurrentTraineeAttempt.HasMotionFrames(0))
            {
                return true;
            }
            var rm = GetReplayManager();
            if (rm != null && rm.HasTraineeData())
            {
                return true;
            }
            return false;
        }

        public bool HasMotionForCurrentMode()
        {
            return (currentTargetMode == RecordTargetMode.Coach) ? HasCoachMotionData() : HasTraineeMotionData();
        }

        public void SetRecordTargetMode(RecordTargetMode mode)
        {
            currentTargetMode = mode;
            UpdateModeButtonVisuals();
            var initialRm = GetReplayManager();
            if (initialRm != null)
            {
                initialRm.SetCoachMode(currentTargetMode == RecordTargetMode.Coach);
            }

            bool isCoach = currentTargetMode == RecordTargetMode.Coach;
            bool hasData = isCoach ? HasCoachMotionData() : HasTraineeMotionData();

            if (!hasData)
            {
                string errorMsg = isCoach
                    ? "ERROR: No Coach motion data loaded. Please import Coach motion data."
                    : "ERROR: No Trainee motion data loaded. Please import Trainee motion data.";
                ShowStatus(errorMsg, Color.red);

                var annoMgr = AnnotationManager.Instance ?? FindFirstObjectByType<AnnotationManager>();
                var placementCtrl = annoMgr != null ? annoMgr.GetComponent<AnnotationPlacementController>() : FindFirstObjectByType<AnnotationPlacementController>();
                if (placementCtrl != null)
                {
                    placementCtrl.ShowWarningBanner(
                        isCoach ? "No Coach Data" : "No Trainee Data",
                        isCoach ? "Please import Coach motion data to view this tab." : "Please import Trainee motion data to view this tab.",
                        3.5f
                    );
                }
            }
            else
            {
                string clipTitle = "";
                if (isCoach && MotionFileManager.Instance != null && MotionFileManager.Instance.CurrentCoachStandard != null)
                {
                    clipTitle = MotionFileManager.Instance.CurrentCoachStandard.metadata?.title;
                }
                else if (!isCoach && MotionFileManager.Instance != null && MotionFileManager.Instance.CurrentTraineeAttempt != null)
                {
                    clipTitle = MotionFileManager.Instance.CurrentTraineeAttempt.metadata?.title;
                }

                if (!string.IsNullOrEmpty(clipTitle))
                {
                    ShowStatus(isCoach ? $"TARGET: COACH BENCHMARK ({clipTitle})" : $"TARGET: TRAINEE ATTEMPT ({clipTitle})", isCoach ? ModernUITheme.TextAccentGold : ModernUITheme.TextAccentCyan);
                }
                else
                {
                    ShowStatus(isCoach ? "TARGET: COACH BENCHMARK" : "TARGET: TRAINEE ATTEMPT", isCoach ? ModernUITheme.TextAccentGold : ModernUITheme.TextAccentCyan);
                }
            }

            var activeAnnoMgr = FindFirstObjectByType<AnnotationManager>(FindObjectsInactive.Include);
            if (activeAnnoMgr != null)
            {
                activeAnnoMgr.RefreshMarkersForActiveMode();
            }

            UpdateCurrentlyLoadedText();
            var replayCtrl = FindFirstObjectByType<ReplayControllerPanel>(FindObjectsInactive.Include);
            if (replayCtrl != null)
            {
                replayCtrl.RefreshAnnotationNavigation();
                replayCtrl.RebuildTimelineMarkers();
                replayCtrl.UpdateLoadedStatusBar();
            }

            if (athleteInput != null)
            {
                if (string.IsNullOrWhiteSpace(athleteInput.text) || athleteInput.text == "Athlete" || athleteInput.text == "Coach")
                {
                    athleteInput.text = isCoach ? "Coach" : "Athlete";
                }
            }

            if (titleInput != null)
            {
                if (string.IsNullOrWhiteSpace(titleInput.text) || titleInput.text.StartsWith("Coach_") || titleInput.text.StartsWith("Kick_"))
                {
                    titleInput.text = isCoach ? "Coach_Benchmark" : "Kick_Attempt";
                }
            }
        }

        public void UpdateModeButtonVisuals()
        {
            bool isCoach = currentTargetMode == RecordTargetMode.Coach;
            bool isApple = IsAppleStudioLayout();

            if (traineeModeButton != null)
            {
                var img = traineeModeButton.GetComponent<Image>();
                if (img != null)
                {
                    img.color = !isCoach
                        ? ModernUITheme.BtnTraineeActive
                        : (isApple ? ModernUITheme.ApplePillInactive : ModernUITheme.BtnInactiveMode);
                }
                var txt = traineeModeButton.GetComponentInChildren<TextMeshProUGUI>();
                if (txt != null)
                {
                    txt.color = !isCoach ? ModernUITheme.TextPrimary : ModernUITheme.TextSecondary;
                    if (isApple) txt.fontStyle = !isCoach ? FontStyles.Bold : FontStyles.Normal;
                }
                if (!isApple)
                {
                    ModernUITheme.ApplyButtonOutline(traineeModeButton.gameObject, !isCoach ? new Color(0.01f, 0.52f, 0.78f, 0.6f) : ModernUITheme.BtnSlateBorder);
                }
            }

            if (coachModeButton != null)
            {
                var img = coachModeButton.GetComponent<Image>();
                if (img != null)
                {
                    img.color = isCoach
                        ? ModernUITheme.BtnCoachActive
                        : (isApple ? ModernUITheme.ApplePillInactive : ModernUITheme.BtnInactiveMode);
                }
                var txt = coachModeButton.GetComponentInChildren<TextMeshProUGUI>();
                if (txt != null)
                {
                    txt.color = isCoach ? ModernUITheme.TextPrimary : ModernUITheme.TextSecondary;
                    if (isApple) txt.fontStyle = isCoach ? FontStyles.Bold : FontStyles.Normal;
                }
                if (!isApple)
                {
                    ModernUITheme.ApplyButtonOutline(coachModeButton.gameObject, isCoach ? new Color(0.85f, 0.47f, 0.02f, 0.6f) : ModernUITheme.BtnSlateBorder);
                }
            }

            if (compareButton != null)
            {
                compareButton.interactable = !isCoach;
                var img = compareButton.GetComponent<Image>();
                var txt = compareButton.GetComponentInChildren<TextMeshProUGUI>();
                var initialRm = GetReplayManager();
                if (isCoach)
                {
                    if (img != null) img.color = ModernUITheme.BtnInactiveMode;
                    if (txt != null) txt.color = new Color(1f, 1f, 1f, 0.30f);
                }
                else
                {
                    bool sideOn = (initialRm != null && initialRm.isSideBySide);
                    if (img != null) img.color = sideOn ? ModernUITheme.BtnTraineeActive : ModernUITheme.BtnSlateDark;
                    if (txt != null) txt.color = ModernUITheme.TextAccentCyan;
                }
                TooltipTrigger.SetTooltip(compareButton, !isCoach
                    ? "<b>Compare to Standard</b>\nToggle Side-by-Side (Ghost Trainee + Solid Coach)"
                    : "<b>Ghost Hidden in Coach Mode</b>\nSwitch to TRAINEE mode to compare");
            }

            if (splitScreenButton != null)
            {
                var img = splitScreenButton.GetComponent<Image>();
                var txt = splitScreenButton.GetComponentInChildren<TextMeshProUGUI>();
                if (splitScreenButton.name == "Btn_SplitScreen")
                {
                    if (img != null) img.color = ModernUITheme.BtnCoachActive;
                    ModernUITheme.ApplyButtonOutline(splitScreenButton.gameObject, ModernUITheme.TextAccentGold);
                    if (txt != null)
                    {
                        txt.text = "SPLIT";
                        txt.color = ModernUITheme.TextPrimary;
                        txt.fontStyle = FontStyles.Bold;
                    }
                    TooltipTrigger.SetTooltip(splitScreenButton, "<b>Coach & Trainee Split Screen</b>\nOpen dual side-by-side motion comparison view.");
                }
                else
                {
                    if (isCoach)
                    {
                        if (img != null) img.color = ModernUITheme.BtnCoachActive;
                        ModernUITheme.ApplyButtonOutline(splitScreenButton.gameObject, ModernUITheme.TextAccentGold);
                        if (txt != null)
                        {
                            txt.text = "👥 COACH & TRAINEE SPLIT SCREEN";
                            txt.color = ModernUITheme.TextPrimary;
                            txt.fontStyle = FontStyles.Bold;
                        }
                        TooltipTrigger.SetTooltip(splitScreenButton, "<b>Coach & Trainee Split Screen</b>\nLaunch dual side-by-side viewport from Coach Screen to analyze and compare motion.");
                    }
                    else
                    {
                        if (img != null) img.color = ModernUITheme.BtnSlateDark;
                        ModernUITheme.ApplyButtonOutline(splitScreenButton.gameObject, ModernUITheme.BtnSlateBorder);
                        if (txt != null)
                        {
                            txt.text = "👥 COACH & TRAINEE SPLIT SCREEN";
                            txt.color = ModernUITheme.TextPrimary;
                            txt.fontStyle = FontStyles.Normal;
                        }
                        TooltipTrigger.SetTooltip(splitScreenButton, "<b>Coach & Trainee Split Screen</b>\nLaunch dual side-by-side viewport to compare trainee and coach motion.");
                    }
                }
            }
        }

        public void OnSaveWithFileManagerClicked()
        {
            if (MotionFileManager.Instance == null)
            {
                ShowStatus("Error: MotionFileManager not found!", Color.red);
                return;
            }

            // Verify if there is motion data to save
            bool isCoach = (currentTargetMode == RecordTargetMode.Coach);
            var ringBuffer = GetRingBuffer();
            if (ringBuffer != null && ringBuffer.isManualRecording && ringBuffer.IsRecording)
            {
                ringBuffer.StopRecordingUI(isCoach);
                UpdateRecordingGlowVisuals(false);
            }

            if (!HasRecordedMotion())
            {
                ShowStatus("No motion data to save! Record motion first.", Color.yellow);
                return;
            }

            string defaultAthlete = isCoach ? "Coach" : "Athlete";
            string defaultTitle = isCoach ? "Coach_Benchmark" : "Kick_Attempt";
            string initialTitle = (titleInput != null && !string.IsNullOrWhiteSpace(titleInput.text)) ? titleInput.text.Trim() : defaultTitle;
            string initialAthlete = (athleteInput != null && !string.IsNullOrWhiteSpace(athleteInput.text)) ? athleteInput.text.Trim() : defaultAthlete;

            LeSoCoClip currentClip = isCoach
                ? MotionFileManager.Instance.CurrentCoachStandard
                : MotionFileManager.Instance.CurrentTraineeAttempt;

            ShowStatus("Enter motion trial metadata to save...", Color.yellow);

            MotionSaveInfoDialog.Show(
                currentClip,
                isCoach,
                initialTitle,
                initialAthlete,
                onConfirm: (TrialSaveMetadata trialMeta) =>
                {
                    ExecuteSaveAfterDialog(trialMeta, isCoach);
                },
                onCancel: () =>
                {
                    ShowStatus("Save cancelled.", Color.white);
                });
        }

        private void ExecuteSaveAfterDialog(TrialSaveMetadata trialMeta, bool isCoach)
        {
            if (MotionFileManager.Instance == null)
            {
                ShowStatus("Error: MotionFileManager not found!", Color.red);
                return;
            }

            string defaultDir = MotionSerializer.GetDefaultDirectory();
            if (!Directory.Exists(defaultDir)) Directory.CreateDirectory(defaultDir);

            string resolvedTrialName = (trialMeta != null && !string.IsNullOrWhiteSpace(trialMeta.trialName))
                ? trialMeta.trialName.Trim()
                : (trialMeta != null ? trialMeta.BuildFormattedTrialName() : $"{System.DateTime.Now:yyyy-MM-dd}_{(isCoach ? "Coach" : "Athlete")}_Target-TopRight_Goal_01");

            string resolvedAthlete = (trialMeta != null && !string.IsNullOrWhiteSpace(trialMeta.participantPseudonym))
                ? trialMeta.participantPseudonym.Trim()
                : (isCoach ? "Coach" : "Athlete");

            if (titleInput != null) titleInput.SetTextWithoutNotify(resolvedTrialName);
            if (athleteInput != null) athleteInput.SetTextWithoutNotify(resolvedAthlete);

            string defaultFileName = resolvedTrialName.EndsWith(".lsc", System.StringComparison.OrdinalIgnoreCase)
                ? resolvedTrialName
                : $"{resolvedTrialName}.lsc";

            foreach (char c in Path.GetInvalidFileNameChars())
            {
                defaultFileName = defaultFileName.Replace(c, '_');
            }

            ShowStatus("Opening File Manager to save...", Color.yellow);

            string savePath = FileDialogHelper.SaveFile("Save LeSoCo Motion Clip", defaultDir, defaultFileName, "lsc", "LeSoCo Clip (*.lsc)");

            if (string.IsNullOrEmpty(savePath))
            {
                ShowStatus("Save cancelled.", Color.white);
                return;
            }

            if (!savePath.EndsWith(".lsc", System.StringComparison.OrdinalIgnoreCase))
            {
                savePath += ".lsc";
            }

            bool success = MotionFileManager.Instance.ExportClipToPath(savePath, resolvedTrialName, resolvedAthlete, isCoach, trialMeta);

            if (success)
            {
                SaveReminderPrompt.Dismiss();
                MotionSaveInfoDialog.Dismiss();
                string savedName = Path.GetFileName(savePath);
                ShowStatus(isCoach ? $"SAVED COACH BENCHMARK: {savedName}" : $"SAVED TRAINEE ATTEMPT: {savedName}", Color.green);
                UpdateCurrentlyLoadedText(savedName);
                RefreshDropdown(savePath);
                var ctrl = FindFirstObjectByType<ReplayControllerPanel>(FindObjectsInactive.Include);
                if (ctrl != null) ctrl.UpdateLoadedStatusBar();

                // Retrieve saved clip metadata to populate prompt confirmation
                int frameCount = 0;
                float durationSec = 0f;
                var clip = isCoach ? MotionFileManager.Instance.CurrentCoachStandard : MotionFileManager.Instance.CurrentTraineeAttempt;
                if (clip != null && clip.metadata != null)
                {
                    frameCount = clip.metadata.frameCount;
                    durationSec = clip.metadata.durationSeconds;
                }
                if (frameCount <= 0)
                {
                    var rb = GetRingBuffer();
                    if (rb != null && rb.GetCurrentBuffer() != null)
                    {
                        frameCount = rb.GetCurrentBuffer().Count;
                        durationSec = frameCount / Mathf.Max(1f, rb.targetFPS);
                    }
                }

                MotionSavedPrompt.Show(savePath, isCoach, frameCount, durationSec);
            }
            else
            {
                ShowStatus("Save failed.", Color.red);
            }
        }

        public void OnLoadWithFileManagerClicked()
        {
            var annoMgr = AnnotationManager.Instance ?? FindFirstObjectByType<AnnotationManager>();
            if (annoMgr != null && annoMgr.IsAddingOrEditingAnnotation(out string busyReason))
            {
                ShowStatus($"ERROR: Cannot load clip while adding/editing an annotation to prevent overwriting the current scene.", Color.red);
                Debug.LogError($"[RecordingDashboard] Load clip blocked: {busyReason}");
                var placementCtrl = annoMgr.GetComponent<AnnotationPlacementController>() ?? FindFirstObjectByType<AnnotationPlacementController>();
                if (placementCtrl != null)
                {
                    placementCtrl.ShowWarningBanner("Action Blocked", busyReason, 4.0f);
                }
                return;
            }

            if (MotionFileManager.Instance == null)
            {
                ShowStatus("Error: MotionFileManager not found!", Color.red);
                return;
            }

            string defaultDir = MotionSerializer.GetDefaultDirectory();
            if (!Directory.Exists(defaultDir)) Directory.CreateDirectory(defaultDir);

            ShowStatus("Opening File Manager to load...", Color.yellow);

            string loadPath = FileDialogHelper.OpenFile("Load LeSoCo Motion Clip", defaultDir, "lsc", "LeSoCo Clip (*.lsc)");

            if (string.IsNullOrEmpty(loadPath))
            {
                ShowStatus("Load cancelled.", Color.white);
                return;
            }

            if (!File.Exists(loadPath))
            {
                ShowStatus("Selected file does not exist!", Color.red);
                return;
            }

            bool isCoachTab = (currentTargetMode == RecordTargetMode.Coach);

            bool success = MotionFileManager.Instance.ImportClip(loadPath, isCoachTab);

            if (success)
            {
                SaveReminderPrompt.Dismiss();
                MotionSavedPrompt.Dismiss();
                MotionStagesPrompt.Dismiss();
                string loadedName = Path.GetFileName(loadPath);

                bool loadedAsCoach = (MotionFileManager.Instance.CurrentCoachStandard != null &&
                                     MotionFileManager.Instance.LoadedCoachFilePath == loadPath);

                if (loadedAsCoach)
                {
                    CoachTraineeSplitScreenController.ClearCoachAutoDetectHandoff();
                    if (isCoachTab)
                    {
                        ShowStatus($"LOADED COACH: {loadedName}", ModernUITheme.TextAccentGold);
                    }
                    else
                    {
                        ShowStatus($"LOADED COACH BENCHMARK: {loadedName} (Placed on Coach Tab). Trainee tab requires Trainee data.", Color.yellow);
                        if (!HasTraineeMotionData())
                        {
                            var annoMgr2 = AnnotationManager.Instance ?? FindFirstObjectByType<AnnotationManager>();
                            var placementCtrl2 = annoMgr2 != null ? annoMgr2.GetComponent<AnnotationPlacementController>() : FindFirstObjectByType<AnnotationPlacementController>();
                            if (placementCtrl2 != null)
                            {
                                placementCtrl2.ShowWarningBanner("Trainee Tab Empty", "Coach data loaded to Coach tab. Please import Trainee data for this tab.", 4f);
                            }
                        }
                    }
                }
                else
                {
                    CoachTraineeSplitScreenController.ClearTraineeAutoDetectHandoff();
                    if (!isCoachTab)
                    {
                        ShowStatus($"LOADED TRAINEE: {loadedName}", ModernUITheme.TextAccentCyan);
                    }
                    else
                    {
                        ShowStatus($"LOADED TRAINEE ATTEMPT: {loadedName} (Placed on Trainee Tab). Coach tab requires Coach data.", Color.red);
                        var annoMgr2 = AnnotationManager.Instance ?? FindFirstObjectByType<AnnotationManager>();
                        var placementCtrl2 = annoMgr2 != null ? annoMgr2.GetComponent<AnnotationPlacementController>() : FindFirstObjectByType<AnnotationPlacementController>();
                        if (placementCtrl2 != null)
                        {
                            placementCtrl2.ShowWarningBanner("No Coach Data", "Trainee data loaded to Trainee tab. Please import Coach data for this tab.", 4f);
                        }
                    }
                }

                UpdateCurrentlyLoadedText(loadedName);

                var clip = loadedAsCoach ? MotionFileManager.Instance.CurrentCoachStandard : MotionFileManager.Instance.CurrentTraineeAttempt;
                if (clip != null && clip.metadata != null)
                {
                    if (titleInput != null && !string.IsNullOrEmpty(clip.metadata.title))
                        titleInput.text = clip.metadata.title;
                    if (athleteInput != null && !string.IsNullOrEmpty(clip.metadata.athleteName))
                        athleteInput.text = clip.metadata.athleteName;
                }

                RefreshDropdown(loadPath);
                var replayCtrl = FindFirstObjectByType<ReplayControllerPanel>(FindObjectsInactive.Include);
                if (replayCtrl != null) replayCtrl.UpdateLoadedStatusBar();
            }
            else
            {
                ShowStatus("Failed to load clip.", Color.red);
            }
        }

        // Backward compatibility wrappers
        public void OnSmartSaveClicked() => OnSaveWithFileManagerClicked();
        public void OnSmartLoadClicked() => OnLoadWithFileManagerClicked();
        public void OnSaveClicked(bool isCoachStandard) => OnSaveWithFileManagerClicked();
        public void OnLoadClicked(bool asCoachStandard) => OnLoadWithFileManagerClicked();
        public void OnSearchWiderClicked() => OnLoadWithFileManagerClicked();

        /// <summary>
        /// Opens the recordings folder directly in Windows Explorer.
        /// </summary>
        public void OpenRecordingsFolder()
        {
            FileDialogHelper.OpenFolder(MotionSerializer.GetDefaultDirectory());
        }

        public void OnExportPdfClicked()
        {
            bool ok = Reporting.SessionPdfReportGenerator.ExportActiveSessionWithDialog(out string status);
            if (statusText != null)
            {
                statusText.text = status;
                statusText.color = ok ? ModernUITheme.AppleGreen : ModernUITheme.AppleAmber;
            }
        }

        private KinematicRingBuffer GetRingBuffer()
        {
            KinematicRingBuffer buf = null;
            if (MotionFileManager.Instance != null && MotionFileManager.Instance.ringBuffer != null)
            {
                buf = MotionFileManager.Instance.ringBuffer;
            }
            else
            {
                buf = FindFirstObjectByType<KinematicRingBuffer>(FindObjectsInactive.Include);
                if (buf != null && MotionFileManager.Instance != null && MotionFileManager.Instance.ringBuffer == null)
                {
                    MotionFileManager.Instance.ringBuffer = buf;
                }
            }

            if (buf != null)
            {
                if (!buf.gameObject.activeSelf) buf.gameObject.SetActive(true);
                if (!buf.enabled) buf.enabled = true;
            }
            return buf;
        }

        private ReplayManager GetReplayManager()
        {
            ReplayManager rm = null;
            if (MotionFileManager.Instance != null && MotionFileManager.Instance.replayManager != null)
            {
                rm = MotionFileManager.Instance.replayManager;
            }
            else
            {
                rm = FindFirstObjectByType<ReplayManager>(FindObjectsInactive.Include);
                if (rm != null && MotionFileManager.Instance != null && MotionFileManager.Instance.replayManager == null)
                {
                    MotionFileManager.Instance.replayManager = rm;
                }
            }

            if (rm != null)
            {
                if (!rm.gameObject.activeSelf) rm.gameObject.SetActive(true);
                if (!rm.enabled) rm.enabled = true;
            }
            return rm;
        }

        public bool HasRecordedMotion()
        {
            return HasMotionForCurrentMode();
        }

        private bool IsUserTyping()
        {
            if (titleInput != null && titleInput.isFocused) return true;
            if (athleteInput != null && athleteInput.isFocused) return true;
            return ModernUITheme.IsAnyInputFieldFocused();
        }

        private void Update()
        {
            var ringBuffer = GetRingBuffer();
            var replayMgr = GetReplayManager();

            // Hotkeys: Press 'R' to Toggle Record/Stop, 'Space' to Play/Pause, 'P' to Toggle Polish/Raw
            // Only process hotkeys when user is NOT actively typing into an input field, editing a camera view, or interacting with a modal
            bool isEditingCamView = AnnotationManager.Instance != null && AnnotationManager.Instance.IsEditingCameraView;
            if (!IsUserTyping() && !SaveReminderPrompt.IsOpen && !MotionSavedPrompt.IsOpen && !MotionStagesPrompt.IsOpen && !MotionSaveInfoDialog.IsOpen && !isEditingCamView)
            {
                if (Input.GetKeyDown(KeyCode.R))
                {
                    if (ringBuffer != null && ringBuffer.isManualRecording)
                    {
                        OnStopClicked();
                    }
                    else
                    {
                        OnRecordClicked();
                    }
                }
                if (Input.GetKeyDown(KeyCode.Space))
                {
                    OnPlayClicked();
                }
                if (Input.GetKeyDown(KeyCode.P))
                {
                    OnPolishClicked();
                }
            }

            // Live recording visual feedback & Recording Dashboard glow
            bool isCurrentlyRec = ringBuffer != null && ringBuffer.isManualRecording;
            UpdateRecordingGlowVisuals(isCurrentlyRec);

            if (isCurrentlyRec)
            {
                int frameCount = ringBuffer.GetCurrentBuffer().Count;
                float elapsed = frameCount / Mathf.Max(1f, ringBuffer.targetFPS);
                if (statusText != null)
                {
                    string targetName = (ringBuffer.isRecordingCoach || currentTargetMode == RecordTargetMode.Coach) ? "COACH BENCHMARK" : "TRAINEE ATTEMPT";
                    statusText.text = $"RECORDING {targetName}: {elapsed:F1}s ({frameCount} frames) - Press Stop (■) to Finish";
                    statusText.color = Color.red;
                }

                if (recordingIndicator != null)
                {
                    float alpha = (Mathf.Sin(Time.time * 8f) + 1f) / 2f;
                    recordingIndicator.color = new Color(1f, 0f, 0f, alpha);
                }
            }
            else
            {
                if (recordingIndicator != null)
                {
                    recordingIndicator.color = new Color(0.3f, 0.3f, 0.3f, 1f);
                }
            }

            // Sync record button icon, interactability, and session state
            if (recordButton != null)
            {
                var txt = recordButton.GetComponentInChildren<TextMeshProUGUI>();
                var img = recordButton.GetComponent<Image>();
                var tt = recordButton.GetComponent<TooltipTrigger>();
                bool isRec = isCurrentlyRec;

                if (isRec)
                {
                    hasRecordedThisSession = true;
                }

                // The record button only works once per session. Once pressed (during recording or after stopping),
                // it remains disabled until the session is reset via the RESET button (Start New Session).
                bool canRecord = !hasRecordedThisSession && !isRec;
                recordButton.interactable = canRecord;

                if (txt != null)
                {
                    if (IsAppleStudioLayout())
                    {
                        txt.text = isRec ? "\u25CF  Rec..." : "\u25CF  Record";
                    }
                    else
                    {
                        txt.text = "<size=200%>\u25CF</size>";
                    }
                    txt.color = canRecord ? ModernUITheme.TextPrimary : new Color(1f, 1f, 1f, 0.40f);
                }
                if (img != null)
                {
                    if (isRec)
                    {
                        img.color = new Color(0.55f, 0.18f, 0.2f, 0.6f);
                    }
                    else if (hasRecordedThisSession)
                    {
                        img.color = new Color(0.40f, 0.18f, 0.20f, 0.5f);
                    }
                    else
                    {
                        img.color = ModernUITheme.BtnRecord;
                    }
                }
                if (isRec)
                {
                    TooltipTrigger.SetTooltip(recordButton, "<b>Recording in Progress</b>\nPress Stop (■) to Finish");
                }
                else if (hasRecordedThisSession)
                {
                    TooltipTrigger.SetTooltip(recordButton, "<b>Record Used for this Session</b>\nClick RESET to start a new session");
                }
                else
                {
                    TooltipTrigger.SetTooltip(recordButton, "<b>Start Recording Stream (R)</b>");
                }
            }

            if (stopButton != null)
            {
                bool isRec = ringBuffer != null && ringBuffer.isManualRecording;
                stopButton.interactable = isRec;
                TooltipTrigger.SetTooltip(stopButton, "<b>Stop Recording (R)</b>\nCaptures motion in memory — click SAVE to save file");
            }

            Button activeSaveBtn = saveButton != null ? saveButton : saveTraineeButton;
            if (activeSaveBtn != null)
            {
                var fm = MotionFileManager.Instance;
                bool hasUnsaved = fm != null && (fm.HasUnsavedCoachClip || fm.HasUnsavedTraineeClip);

                TooltipTrigger.SetTooltip(activeSaveBtn, hasUnsaved
                    ? "<b>Save Captured Motion (.lsc)</b>\nUnsaved recording in memory — click to choose save location"
                    : "<b>Save .lsc File</b> (Opens File Manager)");

                var saveOutline = activeSaveBtn.GetComponent<Outline>();
                if (saveOutline != null)
                {
                    if (hasUnsaved)
                    {
                        float pulse = (Mathf.Sin(Time.unscaledTime * 4f) + 1f) * 0.5f;
                        saveOutline.effectColor = Color.Lerp(new Color(0.20f, 0.50f, 0.98f, 0.65f), ModernUITheme.TextAccentGold, pulse * 0.85f);
                    }
                    else
                    {
                        saveOutline.effectColor = new Color(0.15f, 0.38f, 0.85f, 0.45f);
                    }
                }
            }

            // Sync play button icon and visual state
            if (playButton != null)
            {
                bool hasMotion = HasRecordedMotion();
                bool isApple = IsAppleStudioLayout();
                var txt = playButton.GetComponentInChildren<TextMeshProUGUI>();
                var img = playButton.GetComponent<Image>();

                if (replayMgr != null && replayMgr.isPlaying)
                {
                    if (txt != null)
                    {
                        txt.text = isApple ? "||  Pause" : "<size=150%><b>||</b></size>";
                        txt.color = ModernUITheme.TextPrimary;
                    }
                    if (img != null)
                    {
                        img.color = ModernUITheme.BtnPause;
                    }
                    TooltipTrigger.SetTooltip(playButton, "<b>Pause Playback (Space)</b>");
                }
                else if (hasMotion)
                {
                    if (txt != null)
                    {
                        txt.text = isApple ? "\u25B6  Play" : "<size=200%>\u25B6</size>";
                        txt.color = ModernUITheme.TextPrimary;
                    }
                    if (img != null)
                    {
                        img.color = ModernUITheme.BtnPlay;
                    }
                    TooltipTrigger.SetTooltip(playButton, "<b>Play Recording (Space)</b>");
                }
                else
                {
                    if (txt != null)
                    {
                        txt.text = isApple ? "\u25B6  Play" : "<size=200%>\u25B6</size>";
                        txt.color = new Color(1f, 1f, 1f, 0.35f);
                    }
                    if (img != null)
                    {
                        img.color = ModernUITheme.BtnDisabled;
                    }
                    TooltipTrigger.SetTooltip(playButton, "<b>No Motion Recorded</b>\nRecord athlete motion or load an .lsc clip to play");
                }
            }

            // Sync polish button icon, styling, and tooltip
            if (polishButton != null)
            {
                bool isApple = IsAppleStudioLayout();
                var txt = polishButton.GetComponentInChildren<TextMeshProUGUI>();
                var img = polishButton.GetComponent<Image>();

                if (replayMgr != null && replayMgr.isReviewMode)
                {
                    bool isShowingRaw = replayMgr.showingRawData;
                    if (img != null)
                    {
                        img.color = isShowingRaw 
                            ? ModernUITheme.BtnRawActive
                            : ModernUITheme.BtnPolishedActive;
                    }
                    if (txt != null)
                    {
                        if (isApple)
                        {
                            txt.text = isShowingRaw ? "Raw IMU" : "Smoothed";
                            txt.color = ModernUITheme.TextPrimary;
                        }
                        else
                        {
                            txt.text = isShowingRaw 
                                ? "<line-height=55%><size=130%><color=#FDE68A><b>~</b></color></size>\n<size=130%><color=#FFFFFF55>_</color></size></line-height>" 
                                : "<line-height=55%><size=130%><color=#FFFFFF55>~</color></size>\n<size=130%><color=#CFFAFE><b>_</b></color></size></line-height>";
                        }
                    }
                    TooltipTrigger.SetTooltip(polishButton, isShowingRaw 
                        ? "<b>Active: Raw Sensor Data</b>\nClick or press 'P' to switch to Smoothed" 
                        : "<b>Active: Smoothed Motion</b>\nClick or press 'P' to switch to Raw IMU");
                }
                else
                {
                    if (img != null)
                    {
                        img.color = ModernUITheme.BtnSlateDark;
                    }
                    if (txt != null)
                    {
                        txt.text = isApple ? "Smooth" : "<line-height=55%><size=130%>~</size>\n<size=130%>_</size></line-height>";
                        txt.color = isApple ? ModernUITheme.TextPrimary : ModernUITheme.TextSecondary;
                    }
                    TooltipTrigger.SetTooltip(polishButton, "<b>Smooth Motion (P)</b>\nFilter IMU jitter and impact spikes");
                }
            }
        }

        public void UpdateCurrentlyLoadedText(string fileName = null)
        {
            if (currentlyLoadedText == null) return;

            string coachName = null;
            string traineeName = null;

            if (MotionFileManager.Instance != null)
            {
                if (!string.IsNullOrEmpty(MotionFileManager.Instance.LoadedCoachFilePath) && !MotionFileManager.Instance.LoadedCoachFilePath.EndsWith(".tmp", System.StringComparison.OrdinalIgnoreCase))
                {
                    coachName = Path.GetFileNameWithoutExtension(MotionFileManager.Instance.LoadedCoachFilePath);
                }
                else if (MotionFileManager.Instance.CurrentCoachStandard != null &&
                         MotionFileManager.Instance.CurrentCoachStandard.HasMotionFrames(0) &&
                         MotionFileManager.Instance.CurrentCoachStandard.metadata != null)
                {
                    string rawCoachTitle = MotionFileManager.Instance.CurrentCoachStandard.metadata.title;
                    coachName = string.IsNullOrEmpty(rawCoachTitle) ? "Captured (Unsaved)" : $"{rawCoachTitle} (Unsaved)";
                }

                if (!string.IsNullOrEmpty(MotionFileManager.Instance.LoadedTraineeFilePath) && !MotionFileManager.Instance.LoadedTraineeFilePath.EndsWith(".tmp", System.StringComparison.OrdinalIgnoreCase))
                {
                    traineeName = Path.GetFileNameWithoutExtension(MotionFileManager.Instance.LoadedTraineeFilePath);
                }
                else if (MotionFileManager.Instance.CurrentTraineeAttempt != null &&
                         MotionFileManager.Instance.CurrentTraineeAttempt.HasMotionFrames(0) &&
                         MotionFileManager.Instance.CurrentTraineeAttempt.metadata != null)
                {
                    string rawTraineeTitle = MotionFileManager.Instance.CurrentTraineeAttempt.metadata.title;
                    traineeName = string.IsNullOrEmpty(rawTraineeTitle) ? "Captured (Unsaved)" : $"{rawTraineeTitle} (Unsaved)";
                }
            }

            if (string.IsNullOrEmpty(coachName)) coachName = "None";
            if (string.IsNullOrEmpty(traineeName)) traineeName = "None";

            currentlyLoadedText.text = $"<color=#FBBF24><b>COACH:</b></color> <color=#F8FAFC>{coachName}</color>   |   <color=#38BDF8><b>TRAINEE:</b></color> <color=#F8FAFC>{traineeName}</color>";
        }

        public void RefreshDropdown(string pathToSelect = null)
        {
            if (loadDropdown == null || MotionFileManager.Instance == null) return;
            
            isUpdatingDropdown = true;
            loadDropdown.ClearOptions();
            availableFiles = MotionFileManager.Instance.GetAvailableRecordingPaths();

            if (!string.IsNullOrEmpty(pathToSelect) &&
                !pathToSelect.EndsWith(".tmp", System.StringComparison.OrdinalIgnoreCase) &&
                File.Exists(pathToSelect))
            {
                bool found = false;
                for (int i = 0; i < availableFiles.Count; i++)
                {
                    if (string.Equals(availableFiles[i], pathToSelect, System.StringComparison.OrdinalIgnoreCase))
                    {
                        found = true;
                        break;
                    }
                }
                if (!found)
                {
                    availableFiles.Insert(0, pathToSelect);
                }
            }

            List<string> options = new List<string>();

            if (availableFiles.Count == 0)
            {
                options.Add("No .lsc files found...");
                loadDropdown.AddOptions(options);
                loadDropdown.SetValueWithoutNotify(0);
            }
            else
            {
                options.Add("-- Select Recording --");
                int selectedIndex = 0;
                for (int i = 0; i < availableFiles.Count; i++)
                {
                    string path = availableFiles[i];
                    options.Add(Path.GetFileNameWithoutExtension(path));
                    if (!string.IsNullOrEmpty(pathToSelect) && string.Equals(path, pathToSelect, System.StringComparison.OrdinalIgnoreCase))
                    {
                        selectedIndex = i + 1;
                    }
                }
                loadDropdown.AddOptions(options);
                loadDropdown.SetValueWithoutNotify(selectedIndex);
            }
            loadDropdown.RefreshShownValue();

            isUpdatingDropdown = false;
        }

        private void OnDropdownValueChanged(int index)
        {
            if (isUpdatingDropdown) return;
            if (availableFiles == null || availableFiles.Count == 0) return;

            // Index 0 is "-- Select Recording --" placeholder
            int fileIndex = index - 1;
            if (fileIndex < 0 || fileIndex >= availableFiles.Count) return;

            var annoMgr = AnnotationManager.Instance ?? FindFirstObjectByType<AnnotationManager>();
            if (annoMgr != null && annoMgr.IsAddingOrEditingAnnotation(out string busyReason))
            {
                isUpdatingDropdown = true;
                loadDropdown.value = 0;
                loadDropdown.RefreshShownValue();
                isUpdatingDropdown = false;

                ShowStatus($"ERROR: Cannot load clip while adding/editing an annotation to prevent overwriting the current scene.", Color.red);
                Debug.LogError($"[RecordingDashboard] Dropdown selection blocked: {busyReason}");
                var placementCtrl = annoMgr.GetComponent<AnnotationPlacementController>() ?? FindFirstObjectByType<AnnotationPlacementController>();
                if (placementCtrl != null)
                {
                    placementCtrl.ShowWarningBanner("Action Blocked", busyReason, 4.0f);
                }
                return;
            }

            string filePath = availableFiles[fileIndex];
            if (!File.Exists(filePath)) return;

            bool isCoachTab = (currentTargetMode == RecordTargetMode.Coach);

            bool success = MotionFileManager.Instance != null && MotionFileManager.Instance.ImportClip(filePath, isCoachTab);

            if (success)
            {
                SaveReminderPrompt.Dismiss();
                MotionSavedPrompt.Dismiss();
                MotionStagesPrompt.Dismiss();
                string fileName = Path.GetFileName(filePath);

                bool loadedAsCoach = (MotionFileManager.Instance.CurrentCoachStandard != null &&
                                     MotionFileManager.Instance.LoadedCoachFilePath == filePath);

                if (loadedAsCoach)
                {
                    CoachTraineeSplitScreenController.ClearCoachAutoDetectHandoff();
                    if (isCoachTab)
                    {
                        ShowStatus($"LOADED COACH: {fileName}", ModernUITheme.TextAccentGold);
                    }
                    else
                    {
                        ShowStatus($"LOADED COACH BENCHMARK: {fileName} (Placed on Coach Tab). Trainee tab requires Trainee data.", Color.yellow);
                        if (!HasTraineeMotionData())
                        {
                            var annoMgr2 = AnnotationManager.Instance ?? FindFirstObjectByType<AnnotationManager>();
                            var placementCtrl2 = annoMgr2 != null ? annoMgr2.GetComponent<AnnotationPlacementController>() : FindFirstObjectByType<AnnotationPlacementController>();
                            if (placementCtrl2 != null)
                            {
                                placementCtrl2.ShowWarningBanner("Trainee Tab Empty", "Coach data loaded to Coach tab. Please import Trainee data for this tab.", 4f);
                            }
                        }
                    }
                }
                else
                {
                    CoachTraineeSplitScreenController.ClearTraineeAutoDetectHandoff();
                    if (!isCoachTab)
                    {
                        ShowStatus($"LOADED TRAINEE: {fileName}", ModernUITheme.TextAccentCyan);
                    }
                    else
                    {
                        ShowStatus($"LOADED TRAINEE ATTEMPT: {fileName} (Placed on Trainee Tab). Coach tab requires Coach data.", Color.red);
                        var annoMgr2 = AnnotationManager.Instance ?? FindFirstObjectByType<AnnotationManager>();
                        var placementCtrl2 = annoMgr2 != null ? annoMgr2.GetComponent<AnnotationPlacementController>() : FindFirstObjectByType<AnnotationPlacementController>();
                        if (placementCtrl2 != null)
                        {
                            placementCtrl2.ShowWarningBanner("No Coach Data", "Trainee data loaded to Trainee tab. Please import Coach data for this tab.", 4f);
                        }
                    }
                }

                UpdateCurrentlyLoadedText(fileName);

                var replayCtrl = FindFirstObjectByType<ReplayControllerPanel>(FindObjectsInactive.Include);
                if (replayCtrl != null) replayCtrl.UpdateLoadedStatusBar();

                var clip = loadedAsCoach ? MotionFileManager.Instance.CurrentCoachStandard : MotionFileManager.Instance.CurrentTraineeAttempt;
                if (clip != null && clip.metadata != null)
                {
                    if (titleInput != null && !string.IsNullOrEmpty(clip.metadata.title))
                        titleInput.text = clip.metadata.title;
                    if (athleteInput != null && !string.IsNullOrEmpty(clip.metadata.athleteName))
                        athleteInput.text = clip.metadata.athleteName;
                }
            }
        }

        public void OnPlayClicked()
        {
            var ringBuffer = GetRingBuffer();
            if (ringBuffer != null && ringBuffer.isManualRecording && ringBuffer.IsRecording)
            {
                OnStopClicked();
            }

            bool isCoach = currentTargetMode == RecordTargetMode.Coach;
            if (!HasMotionForCurrentMode())
            {
                string errorMsg = isCoach
                    ? "ERROR: No Coach motion data loaded. Please import Coach motion data."
                    : "ERROR: No Trainee motion data loaded. Please import Trainee motion data.";
                ShowStatus(errorMsg, Color.red);
                var annoMgr = AnnotationManager.Instance ?? FindFirstObjectByType<AnnotationManager>();
                var placementCtrl = annoMgr != null ? annoMgr.GetComponent<AnnotationPlacementController>() : FindFirstObjectByType<AnnotationPlacementController>();
                if (placementCtrl != null)
                {
                    placementCtrl.ShowWarningBanner(
                        isCoach ? "No Coach Data" : "No Trainee Data",
                        isCoach ? "Please import Coach motion data to play." : "Please import Trainee motion data to play.",
                        3.5f
                    );
                }
                Debug.LogWarning($"[RecordingDashboard] Cannot play: No motion frames loaded for {(isCoach ? "Coach" : "Trainee")} mode.");
                return;
            }

            var rm = GetReplayManager();
            if (rm != null)
            {
                if (!rm.isReviewMode)
                {
                    rm.StartManualReview();
                }

                if (rm.isPlaying)
                {
                    rm.Pause();
                }
                else
                {
                    rm.Play();
                }
                ShowStatus(rm.isPlaying ? "PLAYING..." : "PAUSED", rm.isPlaying ? Color.green : Color.yellow);
            }
        }

        public void OnPolishClicked()
        {
            var ringBuf = GetRingBuffer();
            if (ringBuf != null && ringBuf.isManualRecording && ringBuf.IsRecording)
            {
                OnStopClicked();
            }

            if (!HasRecordedMotion())
            {
                ShowStatus("NO MOTION DATA TO POLISH - Record or load a clip first!", Color.yellow);
                return;
            }

            var rm = GetReplayManager();
            if (rm != null)
            {
                if (!rm.isReviewMode)
                {
                    rm.StartManualReview();
                }

                bool isPolished = rm.TogglePolishRawView();

                if (isPolished)
                {
                    ShowStatus("SHOWING POLISHED MOTION (_) - Ground clipping fixed & smooth kinematics (Click or press 'P' for Raw ~)", Color.cyan);
                }
                else
                {
                    ShowStatus("SHOWING RAW SENSOR DATA (~) - Original recording (shows raw sensor drift & clipping) (Click or press 'P' for Polished _)", new Color(1f, 0.65f, 0.2f));
                }

                Debug.Log($"[RecordingDashboard] Polish button toggled. ShowingPolished={isPolished}");
            }
            else if (ringBuf != null)
            {
                int count = ringBuf.PolishLastSnapshot();
                ShowStatus($"POLISHED BUFFER ({count} spikes/jitters smoothed)", Color.cyan);
            }
            else
            {
                ShowStatus("NO MOTION DATA TO POLISH", Color.yellow);
            }
        }

        public void OnCompareClicked()
        {
            var rm = GetReplayManager();
            if (currentTargetMode == RecordTargetMode.Coach)
            {
                if (rm != null) rm.SetCoachMode(true);
                ShowStatus("SIDE-BY-SIDE COMPARE IS FOR TRAINEE MODE - Switch to TRAINEE mode to compare", Color.yellow);
                return;
            }

            if (!HasCoachMotionData())
            {
                ShowStatus("ERROR: No Coach benchmark motion loaded. Please import Coach data to compare side-by-side.", Color.red);
                var annoMgr = AnnotationManager.Instance ?? FindFirstObjectByType<AnnotationManager>();
                var placementCtrl = annoMgr != null ? annoMgr.GetComponent<AnnotationPlacementController>() : FindFirstObjectByType<AnnotationPlacementController>();
                if (placementCtrl != null)
                {
                    placementCtrl.ShowWarningBanner("Missing Coach Benchmark", "Please import Coach motion data to enable side-by-side comparison.", 3.5f);
                }
                return;
            }

            if (!HasTraineeMotionData())
            {
                ShowStatus("ERROR: No Trainee motion loaded. Please import Trainee data first to compare side-by-side.", Color.red);
                var annoMgr = AnnotationManager.Instance ?? FindFirstObjectByType<AnnotationManager>();
                var placementCtrl = annoMgr != null ? annoMgr.GetComponent<AnnotationPlacementController>() : FindFirstObjectByType<AnnotationPlacementController>();
                if (placementCtrl != null)
                {
                    placementCtrl.ShowWarningBanner("Missing Trainee Data", "Please import Trainee motion data to compare side-by-side.", 3.5f);
                }
                return;
            }

            if (rm != null)
            {
                if (!rm.isReviewMode)
                {
                    rm.StartManualReview();
                }
                rm.ToggleSideBySideView();
                ShowStatus($"SIDE-BY-SIDE COMPARE: {(rm.isSideBySide ? "ON (Ghost Trainee + Solid Coach)" : "OFF (Ghost Trainee Only)")}", Color.yellow);
                UpdateModeButtonVisuals();
            }
        }

        public void OnSplitScreenClicked()
        {
            ShowStatus("Launching Coach & Trainee Split Screen...", ModernUITheme.TextAccentGold);
            CoachTraineeSplitScreenController.OpenSplitScreen();
        }

        public void OnResetSessionClicked()
        {
            var annoMgr = AnnotationManager.Instance ?? FindFirstObjectByType<AnnotationManager>();
            string errorReason = null;
            bool isBusy = false;

            if (annoMgr != null)
            {
                isBusy = annoMgr.IsAddingOrEditingAnnotation(out errorReason);
            }
            else
            {
                var placement = FindFirstObjectByType<AnnotationPlacementController>();
                if (placement != null && placement.isPlacing)
                {
                    isBusy = true;
                    errorReason = "Cannot reset scene while placing an annotation pin on the character model to prevent overwriting the current scene. Please place the note pin or press Cancel / Escape first.";
                }
                else
                {
                    var noteCards = FindObjectsByType<AnnotationNoteCard>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
                    foreach (var card in noteCards)
                    {
                        if (card != null && card.IsEditingInline)
                        {
                            isBusy = true;
                            int tag = card.annotationData != null ? card.annotationData.tagID : 0;
                            errorReason = tag > 0
                                ? $"Cannot reset scene while editing Note #{tag} to prevent overwriting the current scene. Please save or cancel changes first."
                                : "Cannot reset scene while editing an annotation to prevent overwriting the current scene. Please save or cancel changes first.";
                            break;
                        }
                    }
                }
            }

            if (isBusy)
            {
                ShowStatus($"ERROR: {errorReason}", Color.red);
                Debug.LogError($"[RecordingDashboard] Reset scene blocked: {errorReason}");

                var placementCtrl = (annoMgr != null)
                    ? (annoMgr.GetComponent<AnnotationPlacementController>() ?? FindFirstObjectByType<AnnotationPlacementController>())
                    : FindFirstObjectByType<AnnotationPlacementController>();
                if (placementCtrl != null)
                {
                    placementCtrl.ShowWarningBanner("Reset Blocked", errorReason, 4.0f);
                }

                var ctrl = FindFirstObjectByType<ReplayControllerPanel>();
                if (ctrl != null && ctrl.helpText != null)
                {
                    ctrl.helpText.text = $"[!] {errorReason}";
                    ctrl.helpText.color = ModernUITheme.TextAccentRuby;
                }

                return;
            }

            Debug.Log("[RecordingDashboard] Starting a brand-new coaching session...");
            SaveReminderPrompt.Dismiss();
            MotionSavedPrompt.Dismiss();
            MotionStagesPrompt.Dismiss();
            CoachTraineeSplitScreenController.ClearAllAutoDetectHandoff();

            // 1. Unlock Record button for the new session
            hasRecordedThisSession = false;

            // 2. Abort any active capture & clear all KinematicRingBuffer snapshots/key poses (do NOT call StopRecordingUI!)
            var ringBuffer = GetRingBuffer();
            if (ringBuffer != null)
            {
                ringBuffer.ResetBuffer();
                var liveAnim = ringBuffer.ResolveLivePlayerAnimator();
                if (liveAnim != null)
                {
                    Transform t = liveAnim.transform;
                    while (t != null)
                    {
                        if (!t.gameObject.activeSelf) t.gameObject.SetActive(true);
                        t = t.parent;
                    }
                    if (!liveAnim.enabled) liveAnim.enabled = true;
                    liveAnim.speed = 1f;
                }
            }

            // Abort any secondary CSV recorder if present
            var recorders = FindObjectsByType<UnityMocopiRecorder>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (var rec in recorders)
            {
                if (rec != null) rec.ResetRecorder();
            }

            // 3. Reset ReplayManager (exit review mode, unlock Mocopi live stream, wipe review/filtered/raw/coach buffers)
            var rm = GetReplayManager();
            if (rm != null)
            {
                rm.ResetReplaySession();
                rm.SetCoachMode(currentTargetMode == RecordTargetMode.Coach);
            }

            // 4. Reset MotionFileManager BEFORE resetting annotation & timeline UI so prefixes reset to Tre_Clip_Anno_01_
            var fileMgr = MotionFileManager.Instance ?? FindFirstObjectByType<MotionFileManager>();
            if (fileMgr != null)
            {
                fileMgr.ResetSession();
            }

            // Clear VideoEditor and SplitScreen motion handoffs so motion editor and split screen reset for the new session
            LeSoCo.VideoEditor.VideoEditorController.ClearActiveSessionHandoff();
            LeSoCo.SplitScreen.CoachTraineeSplitScreenController.ClearSessionHandoff();

            // 5. Clear all 3D annotations, active note cards, placement preview, drawings, tools, and cursors
            if (annoMgr == null) annoMgr = FindFirstObjectByType<AnnotationManager>();
            if (annoMgr != null)
            {
                annoMgr.ResetForNewSession(force: true);
            }

            var telestrator = FindFirstObjectByType<Telestrator>();
            if (telestrator != null && telestrator.isDrawModeActive)
            {
                telestrator.ToggleDrawMode();
            }

            // 6. Reset Timeline / JVC Jog-Shuttle / Speed Dial UI
            var replayPanel = FindFirstObjectByType<ReplayControllerPanel>();
            if (replayPanel != null)
            {
                replayPanel.ResetTimelineForNewSession();
            }

            var speedDials = FindObjectsByType<SpeedRingDial>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (var dial in speedDials)
            {
                if (dial != null) dial.ResetDial();
            }

            var jogWheels = FindObjectsByType<JogWheelDial>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (var wheel in jogWheels)
            {
                if (wheel != null) wheel.ResetWheel();
            }

            // 7. Smoothly re-frame the live character model in the 3D viewport
            var orbitCam = Camera.main != null
                ? Camera.main.GetComponent<CoachOrbitCamera>()
                : FindFirstObjectByType<CoachOrbitCamera>();
            if (orbitCam != null)
            {
                orbitCam.FrameCharacterModel(smooth: true);
            }

            // 8. Reset Dashboard Inputs & Dropdown safely without triggering auto-import
            bool isCoach = currentTargetMode == RecordTargetMode.Coach;
            if (athleteInput != null)
            {
                athleteInput.SetTextWithoutNotify(isCoach ? "Coach" : "Athlete");
            }
            if (titleInput != null)
            {
                titleInput.SetTextWithoutNotify(isCoach ? "Coach_Benchmark" : "Kick_Attempt");
            }

            RefreshDropdown(null);

            if (UnityEngine.EventSystems.EventSystem.current != null)
            {
                UnityEngine.EventSystems.EventSystem.current.SetSelectedGameObject(null);
            }

            // 9. Immediately sync button states, metrics, and status banner
            if (recordButton != null)
            {
                recordButton.interactable = true;
                var img = recordButton.GetComponent<Image>();
                if (img != null) img.color = ModernUITheme.BtnRecord;
                var txt = recordButton.GetComponentInChildren<TextMeshProUGUI>();
                if (txt != null) txt.color = ModernUITheme.TextPrimary;
            }
            if (stopButton != null)
            {
                stopButton.interactable = false;
            }
            if (playButton != null)
            {
                var img = playButton.GetComponent<Image>();
                if (img != null) img.color = ModernUITheme.BtnDisabled;
                var txt = playButton.GetComponentInChildren<TextMeshProUGUI>();
                if (txt != null)
                {
                    txt.text = IsAppleStudioLayout() ? "\u25B6  Play" : "<size=200%>\u25B6</size>";
                    txt.color = new Color(1f, 1f, 1f, 0.35f);
                }
            }
            if (recordingIndicator != null)
            {
                recordingIndicator.color = new Color(0.3f, 0.3f, 0.3f, 1f);
            }

            UpdateRecordingGlowVisuals(false);

            if (LeSoCo.PoseAssess.CoachMetricsAnalyzer.Instance != null)
            {
                LeSoCo.PoseAssess.CoachMetricsAnalyzer.Instance.CalculateMetrics();
            }

            UpdateCurrentlyLoadedText(null);
            ShowStatus("NEW SESSION READY - Press Record (\u25CF) to capture", Color.green);
        }

        // Backward compatibility alias for any existing bindings
        public void OnAlignClicked()
        {
            OnResetSessionClicked();
        }

        public void OnRecordClicked()
        {
            var annoMgr = AnnotationManager.Instance ?? FindFirstObjectByType<AnnotationManager>();
            if (annoMgr != null && annoMgr.IsAddingOrEditingAnnotation(out string busyReason))
            {
                ShowStatus($"ERROR: Cannot start recording while adding/editing an annotation to prevent overwriting the current scene.", Color.red);
                Debug.LogError($"[RecordingDashboard] Recording blocked: {busyReason}");
                var placementCtrl = annoMgr.GetComponent<AnnotationPlacementController>() ?? FindFirstObjectByType<AnnotationPlacementController>();
                if (placementCtrl != null)
                {
                    placementCtrl.ShowWarningBanner("Action Blocked", busyReason, 4.0f);
                }
                return;
            }

            // Record button only works once until the next session is started
            if (hasRecordedThisSession)
            {
                ShowStatus("RECORD LOCKED FOR CURRENT SESSION - Click RESET to start a new session.", Color.yellow);
                Debug.LogWarning("[RecordingDashboard] Cannot record: Record has already been used for this session. Reset session first.");
                return;
            }

            var ringBuffer = GetRingBuffer();
            if (ringBuffer != null)
            {
                // If currently recording, do nothing when pressed again
                if (ringBuffer.isManualRecording)
                {
                    return;
                }

                SaveReminderPrompt.Dismiss();
                MotionSavedPrompt.Dismiss();
                MotionStagesPrompt.Dismiss();
                hasRecordedThisSession = true;
                bool isCoach = currentTargetMode == RecordTargetMode.Coach;
                if (isCoach) CoachTraineeSplitScreenController.ClearCoachAutoDetectHandoff();
                else CoachTraineeSplitScreenController.ClearTraineeAutoDetectHandoff();
                ringBuffer.SetTargetFPS(selectedRecordingFPS);
                ringBuffer.StartRecordingUI(isCoach);
                UpdateRecordingGlowVisuals(true);
                ShowStatus(isCoach ? $"RECORDING COACH BENCHMARK @ {selectedRecordingFPS:F0} FPS... Click Stop (■) when finished." : $"RECORDING TRAINEE ATTEMPT @ {selectedRecordingFPS:F0} FPS... Click Stop (■) when finished.", Color.red);
                Debug.Log($"[RecordingDashboard] Started recording stream @ {selectedRecordingFPS:F0} FPS. Target: {(isCoach ? "Coach Standard" : "Trainee Attempt")}.");
            }
            else
            {
                ShowStatus("Error: KinematicRingBuffer not found!", Color.red);
                Debug.LogError("[RecordingDashboard] KinematicRingBuffer not found in scene!");
            }
        }

        public void OnStopClicked()
        {
            var ringBuffer = GetRingBuffer();
            if (ringBuffer != null)
            {
                bool wasRecording = ringBuffer.isManualRecording;
                int rawCapturedFrames = ringBuffer.GetCurrentBuffer().Count;
                bool isCoach = currentTargetMode == RecordTargetMode.Coach;

                ringBuffer.StopRecordingUI(isCoach);
                UpdateRecordingGlowVisuals(false);

                int capturedFrames = (ringBuffer.LastPolishedSnapshot != null && ringBuffer.LastPolishedSnapshot.Count > 0)
                    ? ringBuffer.LastPolishedSnapshot.Count
                    : Mathf.Max(rawCapturedFrames, ringBuffer.GetCurrentBuffer().Count);

                if (wasRecording && capturedFrames > 0)
                {
                    // Keep captured motion strictly in memory — user must click SAVE manually to write a .lsc file to disk
                    string defaultAthlete = isCoach ? "Coach" : "Athlete";
                    string defaultTitle = isCoach ? "Coach_Benchmark" : "Kick_Attempt";
                    string title = (titleInput != null && !string.IsNullOrWhiteSpace(titleInput.text)) ? titleInput.text.Trim() : defaultTitle;
                    string athlete = (athleteInput != null && !string.IsNullOrWhiteSpace(athleteInput.text)) ? athleteInput.text.Trim() : defaultAthlete;

                    var fileMgr = MotionFileManager.Instance ?? FindFirstObjectByType<MotionFileManager>(FindObjectsInactive.Include);
                    if (fileMgr != null)
                    {
                        var activeClip = isCoach ? fileMgr.CurrentCoachStandard : fileMgr.CurrentTraineeAttempt;
                        if (activeClip != null && activeClip.metadata != null)
                        {
                            activeClip.metadata.title = title;
                            activeClip.metadata.athleteName = athlete;
                        }
                    }

                    float fps = ringBuffer.targetFPS > 0f ? ringBuffer.targetFPS : 60f;
                    ShowStatus(
                        isCoach
                            ? $"COACH CAPTURED ({capturedFrames} frames @ {fps:F0} FPS, Unsaved) - Press ▶ to Play or SAVE to save"
                            : $"TRAINEE CAPTURED ({capturedFrames} frames @ {fps:F0} FPS, Unsaved) - Press ▶ to Play or SAVE to save",
                        Color.cyan);

                    float durationSec = capturedFrames / fps;
                    SaveReminderPrompt.Show(isCoach, capturedFrames, durationSec, OnSaveWithFileManagerClicked);
                }
                else if (wasRecording)
                {
                    ShowStatus("Recording stopped (0 frames captured). Make sure scene is in Play Mode.", Color.yellow);
                }
                else
                {
                    ShowStatus("Recording stopped.", Color.white);
                }

                var rm = GetReplayManager();
                if (rm != null && rm.isPlaying)
                {
                    rm.Pause();
                }

                UpdateCurrentlyLoadedText(null);
                var replayCtrl = FindFirstObjectByType<ReplayControllerPanel>(FindObjectsInactive.Include);
                if (replayCtrl != null) replayCtrl.UpdateLoadedStatusBar();
            }
            else
            {
                ShowStatus("Error: KinematicRingBuffer not found!", Color.red);
            }
        }

        private void ShowStatus(string message, Color color)
        {
            if (statusText != null)
            {
                if (IsAppleStudioLayout())
                {
                    statusText.alignment = TextAlignmentOptions.Center;
                }
                statusText.text = message;
                Color modernColor = color;
                if (color == Color.green) modernColor = ModernUITheme.TextAccentMint;
                else if (color == Color.yellow) modernColor = ModernUITheme.TextAccentGold;
                else if (color == Color.red) modernColor = ModernUITheme.TextAccentRuby;
                else if (color == Color.cyan) modernColor = ModernUITheme.TextAccentCyan;
                statusText.color = modernColor;
            }
            Debug.Log($"[RecordingDashboard] {message}");
        }
    }
}
