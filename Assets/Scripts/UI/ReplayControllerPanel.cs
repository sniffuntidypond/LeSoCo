using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System.Collections;
using System.Collections.Generic;
using LeSoCo.Serialization;

namespace LeSoCo.UI
{
    public class ReplayControllerPanel : MonoBehaviour
    {
        public ReplayManager replayManager;

        [Header("Timeline (Jog Wheel)")]
        public RectTransform timelinePanel;
        public RectTransform timelineTab;
        public Slider timelineSlider;
        public TextMeshProUGUI frameText;
        public TextMeshProUGUI tabText;
        public Button tabButton;
        public TextMeshProUGUI loadedClipText;
        public TextMeshProUGUI helpText;

        [Header("Playback Controls")]
        public Button playPauseButton;
        public TextMeshProUGUI playPauseText;
        public Button stepBackButton;
        public Button stepForwardButton;
        public UnityEngine.UI.Toggle rawDataToggle;
        
        [Header("Annotation Navigation")]
        public Button prevAnnotationBtn;
        public Button nextAnnotationBtn;
        public Button editCameraViewBtn;
        public TextMeshProUGUI annotationTitleText;
        private TextMeshProUGUI editCameraViewBtnText;

        [Header("Key Pose Controls")]
        public Button tagPoseBtn;
        public Button jvcTagPoseBtn;

        [Header("Animation Settings")]
        public float slideDuration = 0.3f;
        public Vector2 expandedPosition;
        public Vector2 collapsedPosition;

        private int currentAnnotationIndex = -1;
        private int lastKnownAnnotationCount = -1;
        private int lastKnownPoseCount = -1;
        private bool lastKnownAutoDetectState = false;
        public bool isUserScrubbing = false;
        public bool IsUserScrubbing => isUserScrubbing;

        private GameObject annoMarkersContainer;
        private GameObject poseMarkersContainer;
        private List<GameObject> activeAnnoMarkers = new List<GameObject>();
        private List<GameObject> activePoseMarkers = new List<GameObject>();
        private List<GameObject> activeMarkers => activeAnnoMarkers;
        private TextMeshProUGUI jvcHeaderTitleText;

        private void Awake()
        {
            FindReferencesIfMissing();
        }

        private void Start()
        {
            FindReferencesIfMissing();

            if (playPauseButton != null)
            {
                playPauseButton.onClick.RemoveAllListeners();
                playPauseButton.onClick.AddListener(TogglePlayPause);
            }

            if (stepBackButton != null)
            {
                stepBackButton.onClick.RemoveAllListeners();
                stepBackButton.onClick.AddListener(() => StepFrame(-1));
            }

            if (stepForwardButton != null)
            {
                stepForwardButton.onClick.RemoveAllListeners();
                stepForwardButton.onClick.AddListener(() => StepFrame(1));
            }

            if (rawDataToggle != null)
            {
                rawDataToggle.onValueChanged.RemoveAllListeners();
                rawDataToggle.onValueChanged.AddListener(OnRawDataToggleChanged);
            }

            if (tagPoseBtn != null)
            {
                tagPoseBtn.onClick.RemoveAllListeners();
                tagPoseBtn.onClick.AddListener(TagCurrentPose);
            }

            if (jvcTagPoseBtn != null)
            {
                jvcTagPoseBtn.onClick.RemoveAllListeners();
                jvcTagPoseBtn.onClick.AddListener(TagCurrentPose);
            }

            if (timelineSlider != null)
            {
                // Hook up dragging events to pause playback while the user scrubs
                UnityEngine.EventSystems.EventTrigger trigger = timelineSlider.gameObject.GetComponent<UnityEngine.EventSystems.EventTrigger>();
                if (trigger == null) trigger = timelineSlider.gameObject.AddComponent<UnityEngine.EventSystems.EventTrigger>();
                trigger.triggers.Clear();
                
                var entryDown = new UnityEngine.EventSystems.EventTrigger.Entry { eventID = UnityEngine.EventSystems.EventTriggerType.PointerDown };
                entryDown.callback.AddListener((data) => { isUserScrubbing = true; if (replayManager != null) replayManager.isPlaying = false; });
                trigger.triggers.Add(entryDown);

                var entryUp = new UnityEngine.EventSystems.EventTrigger.Entry { eventID = UnityEngine.EventSystems.EventTriggerType.PointerUp };
                entryUp.callback.AddListener((data) => { isUserScrubbing = false; OnSliderDragReleased(); });
                trigger.triggers.Add(entryUp);

                timelineSlider.onValueChanged.RemoveAllListeners();
                timelineSlider.onValueChanged.AddListener(OnTimelineScrubbed);
            }

            SetupAnnotationNavigation();
            ApplyModernTimelineStyling();
            SetupTooltips();
            MotionStagePlayingPopup.EnsureInstance();
        }

        /// <summary>
        /// Registers comprehensive tooltips for all interactive controls in the Replay Panel.
        /// </summary>
        public void SetupTooltips()
        {
            TooltipTrigger.SetTooltip(playPauseButton, "<b>Play / Pause (Space)</b>\nToggle motion replay playback.");
            TooltipTrigger.SetTooltip(stepBackButton, "<b>Previous Frame (←)</b>\nStep backward by exactly 1 frame.");
            TooltipTrigger.SetTooltip(stepForwardButton, "<b>Next Frame (→)</b>\nStep forward by exactly 1 frame.");
            TooltipTrigger.SetTooltip(tagPoseBtn, "<b>Tag Key Pose</b>\nBookmark key kinematic pose (Impact, Windup, Follow-through).");
            TooltipTrigger.SetTooltip(jvcTagPoseBtn, "<b>Tag Key Pose</b>\nBookmark key kinematic pose from JVC remote.");
            TooltipTrigger.SetTooltip(prevAnnotationBtn, "<b>Previous Annotation (Page Up)</b>\nNavigate to previous coaching note or pose marker.");
            TooltipTrigger.SetTooltip(nextAnnotationBtn, "<b>Next Annotation (Page Down)</b>\nNavigate to next coaching note or pose marker.");
            TooltipTrigger.SetTooltip(editCameraViewBtn, "<b>Focus Camera View</b>\nFly orbit camera to focus on this annotation's saved viewpoint.");
            TooltipTrigger.SetTooltip(rawDataToggle, "<b>Raw IMU Mode</b>\nToggle between raw sensor stream and filtered kinematics.");
            TooltipTrigger.SetTooltip(timelineSlider, "<b>Replay Scrubber</b>\nClick or drag to scrub playback through motion frames.");
        }

        public void ApplyModernTimelineStyling()
        {
            bool isApple = StudioNavigationController.Instance != null ||
                           FindFirstObjectByType<StudioNavigationController>(FindObjectsInactive.Include) != null;

            if (timelineSlider != null)
            {
                var bg = timelineSlider.transform.Find("Background")?.GetComponent<Image>();
                if (bg != null)
                {
                    bg.color = ModernUITheme.TimelineTrackBg;
                    if (isApple) ModernUITheme.ApplyApplePill(bg.gameObject, ModernUITheme.TimelineTrackBg, new Color(1f, 1f, 1f, 0.22f));
                    else ModernUITheme.ApplyCardOutline(bg.gameObject, new Color(0.20f, 0.26f, 0.36f, 0.45f));
                }

                var fill = timelineSlider.transform.Find("Fill Area/Fill")?.GetComponent<Image>();
                if (fill != null)
                {
                    fill.color = ModernUITheme.TimelineFill;
                    if (isApple) ModernUITheme.ApplyApplePill(fill.gameObject, ModernUITheme.TimelineFill);
                }

                var handle = timelineSlider.transform.Find("Handle Slide Area/Handle")?.GetComponent<Image>();
                if (handle != null)
                {
                    if (isApple)
                    {
                        // Apple Control Center thick pill slider: knobless (invisible drag target, fill capsule is the indicator)
                        handle.color = new Color(1f, 1f, 1f, 0f);
                        var oldShadow = handle.gameObject.GetComponent<Shadow>();
                        if (oldShadow != null) oldShadow.enabled = false;
                    }
                    else
                    {
                        handle.color = ModernUITheme.TimelineHandle;
                        var shadow = handle.gameObject.GetComponent<Shadow>();
                        if (shadow == null) shadow = handle.gameObject.AddComponent<Shadow>();
                        shadow.effectColor = new Color(0f, 0f, 0f, 0.4f);
                        shadow.effectDistance = new Vector2(0f, -2f);
                    }
                }
            }

            if (isApple)
            {
                return;
            }

            if (playPauseButton != null)
            {
                ModernUITheme.ApplyButtonOutline(playPauseButton.gameObject, new Color(0.06f, 0.72f, 0.51f, 0.45f));
            }

            if (tagPoseBtn != null)
            {
                var img = tagPoseBtn.GetComponent<Image>();
                if (img != null) img.color = ModernUITheme.BtnPause;
                ModernUITheme.ApplyButtonOutline(tagPoseBtn.gameObject, new Color(0.96f, 0.65f, 0.10f, 0.45f));
                var txt = tagPoseBtn.GetComponentInChildren<TextMeshProUGUI>();
                if (txt != null) { txt.color = ModernUITheme.TextPrimary; txt.fontStyle = FontStyles.Bold; }
            }

            if (jvcTagPoseBtn != null)
            {
                var img = jvcTagPoseBtn.GetComponent<Image>();
                if (img != null) img.color = ModernUITheme.BtnPause;
                ModernUITheme.ApplyButtonOutline(jvcTagPoseBtn.gameObject, new Color(0.96f, 0.65f, 0.10f, 0.45f));
            }

            Transform navBar = transform.Find("Content_Container/AnnotationNav_Bar");
            if (navBar == null) navBar = transform.Find("AnnotationNav_Bar");
            if (navBar != null)
            {
                var navImg = navBar.GetComponent<Image>();
                if (navImg != null) navImg.color = ModernUITheme.CardBg;
                ModernUITheme.ApplyCardOutline(navBar.gameObject, ModernUITheme.CardBorder);

                if (prevAnnotationBtn != null)
                {
                    var pImg = prevAnnotationBtn.GetComponent<Image>();
                    if (pImg != null) pImg.color = ModernUITheme.BtnSlateDark;
                    ModernUITheme.ApplyButtonOutline(prevAnnotationBtn.gameObject, ModernUITheme.BtnSlateBorder);
                }
                if (nextAnnotationBtn != null)
                {
                    var nImg = nextAnnotationBtn.GetComponent<Image>();
                    if (nImg != null) nImg.color = ModernUITheme.BtnSlateDark;
                    ModernUITheme.ApplyButtonOutline(nextAnnotationBtn.gameObject, ModernUITheme.BtnSlateBorder);
                }
                if (annotationTitleText != null)
                {
                    annotationTitleText.color = ModernUITheme.TextPrimary;
                    annotationTitleText.fontStyle = FontStyles.Bold;
                }
            }

            if (rawDataToggle != null)
            {
                var bg = rawDataToggle.transform.Find("Background")?.GetComponent<Image>();
                if (bg != null) bg.color = ModernUITheme.InputBg;
                if (bg != null) ModernUITheme.ApplyCardOutline(bg.gameObject, ModernUITheme.InputBorder);
                var check = rawDataToggle.transform.Find("Background/Checkmark")?.GetComponent<Image>();
                if (check != null) check.color = ModernUITheme.BtnPolishedActive;
                var lbl = rawDataToggle.GetComponentInChildren<Text>();
                if (lbl != null) lbl.color = ModernUITheme.TextPrimary;
            }

            Transform helpBar = transform.Find("Help_Line_Bar");
            if (helpBar != null)
            {
                var hlImg = helpBar.GetComponent<Image>();
                if (hlImg != null) hlImg.color = new Color(0.08f, 0.11f, 0.16f, 0.98f);
                if (helpText != null) helpText.color = ModernUITheme.TextSecondary;
            }

            if (frameText != null) frameText.color = ModernUITheme.TextAccentCyan;
            if (loadedClipText != null) loadedClipText.color = ModernUITheme.TextAccentMint;

            // Shift Timeline title to be positioned beside the timeline logo icon
            Transform topHeader = transform.Find("Top_Header_Bar") ?? transform.Find("Header_Bar");
            if (topHeader != null)
            {
                Transform titleT = topHeader.Find("Header_Title");
                if (titleT != null)
                {
                    RectTransform titleRect = titleT.GetComponent<RectTransform>();
                    if (titleRect != null)
                    {
                        titleRect.anchorMin = new Vector2(0, 0.5f);
                        titleRect.anchorMax = new Vector2(0, 0.5f);
                        titleRect.pivot = new Vector2(0, 0.5f);
                        titleRect.anchoredPosition = new Vector2(55f, 0f);
                        titleRect.sizeDelta = new Vector2(120f, 32f);
                    }
                    var titleTMP = titleT.GetComponent<TextMeshProUGUI>();
                    if (titleTMP != null)
                    {
                        titleTMP.alignment = TextAlignmentOptions.MidlineLeft;
                    }
                }
            }
        }

        private void FindReferencesIfMissing()
        {
            if (replayManager == null) replayManager = FindFirstObjectByType<ReplayManager>(FindObjectsInactive.Include);

            if (timelineSlider == null) timelineSlider = GetComponentInChildren<Slider>(true);

            if (prevAnnotationBtn == null)
            {
                Transform prevT = transform.Find("Content_Container/AnnotationNav_Bar/Prev_Btn");
                if (prevT == null) prevT = transform.Find("AnnotationNav_Bar/Prev_Btn");
                if (prevT != null) prevAnnotationBtn = prevT.GetComponent<Button>();
            }

            if (nextAnnotationBtn == null)
            {
                Transform nextT = transform.Find("Content_Container/AnnotationNav_Bar/Next_Btn");
                if (nextT == null) nextT = transform.Find("AnnotationNav_Bar/Next_Btn");
                if (nextT != null) nextAnnotationBtn = nextT.GetComponent<Button>();
            }

            if (annotationTitleText == null)
            {
                Transform titleT = transform.Find("Content_Container/AnnotationNav_Bar/Annotation_Title");
                if (titleT == null) titleT = transform.Find("AnnotationNav_Bar/Annotation_Title");
                if (titleT != null) annotationTitleText = titleT.GetComponent<TextMeshProUGUI>();
            }

            if (tagPoseBtn == null)
            {
                Transform tagT = transform.Find("Content_Container/AnnotationNav_Bar/Tag_Pose_Btn");
                if (tagT == null) tagT = transform.Find("AnnotationNav_Bar/Tag_Pose_Btn");
                if (tagT == null) tagT = transform.Find("Content_Container/Tag_Pose_Btn");
                if (tagT != null) tagPoseBtn = tagT.GetComponent<Button>();
            }

            if (jvcTagPoseBtn == null || jvcHeaderTitleText == null)
            {
                GameObject jvcGO = GameObject.Find("JVC_SubPanel");
                if (jvcGO != null)
                {
                    if (jvcTagPoseBtn == null)
                    {
                        Transform jvcTagT = jvcGO.transform.Find("Top_Header_Bar/Tag_Pose_Btn");
                        if (jvcTagT != null) jvcTagPoseBtn = jvcTagT.GetComponent<Button>();
                    }
                    if (jvcHeaderTitleText == null)
                    {
                        Transform hTitle = jvcGO.transform.Find("Top_Header_Bar/Header_Title") ??
                                           jvcGO.transform.Find("Top_Header_Bar/Title_Text") ??
                                           jvcGO.transform.Find("Header_Bar/Header_Title");
                        if (hTitle != null) jvcHeaderTitleText = hTitle.GetComponent<TextMeshProUGUI>();
                    }
                }
            }

            if (frameText == null)
            {
                Transform frameT = transform.Find("Content_Container/Timeline_Slider/Frame_Text");
                if (frameT == null) frameT = transform.Find("Timeline_Slider/Frame_Text");
                if (frameT != null) frameText = frameT.GetComponent<TextMeshProUGUI>();
            }

            if (loadedClipText == null)
            {
                Transform clipT = transform.Find("Top_Header_Bar/Loaded_Clip_Text");
                if (clipT == null) clipT = transform.Find("Header_Bar/Loaded_Clip_Text");
                if (clipT != null) loadedClipText = clipT.GetComponent<TextMeshProUGUI>();
            }

            if (helpText == null)
            {
                Transform helpT = transform.Find("Help_Line_Bar/Help_Text");
                if (helpT != null) helpText = helpT.GetComponent<TextMeshProUGUI>();
            }

            if (playPauseButton == null)
            {
                Transform pp = transform.Find("Content_Container/PlayPause_Btn");
                if (pp == null) pp = transform.Find("PlayPause_Btn");
                if (pp != null)
                {
                    playPauseButton = pp.GetComponent<Button>();
                    playPauseText = pp.GetComponentInChildren<TextMeshProUGUI>();
                }
            }

            if (rawDataToggle == null)
            {
                Transform rawT = transform.Find("Content_Container/RawData_Toggle") ??
                                 transform.Find("RawData_Toggle") ??
                                 transform.Find("Header_Bar/RawData_Toggle") ??
                                 transform.Find("Top_Header_Bar/RawData_Toggle");
                if (rawT != null)
                {
                    rawDataToggle = rawT.GetComponent<UnityEngine.UI.Toggle>();
                }
            }
        }

        private void OnRawDataToggleChanged(bool isOn)
        {
            if (replayManager != null)
            {
                replayManager.ToggleRawDataView(isOn);
            }

            var wsMenu = FindFirstObjectByType<WorkspaceMenuController>(FindObjectsInactive.Include);
            if (wsMenu != null && wsMenu.rawImuToggle != null && wsMenu.rawImuToggle.isOn != isOn)
            {
                wsMenu.rawImuToggle.SetIsOnWithoutNotify(isOn);
            }

            if (helpText != null)
            {
                helpText.text = isOn 
                    ? "MODE: RAW IMU (Original sensor stream - shows raw sensor drift & clipping)" 
                    : "MODE: POLISHED (Ground clipping fixed & turbulence filtered)";
            }
        }

        private void Update()
        {
            if (replayManager == null) replayManager = FindFirstObjectByType<ReplayManager>(FindObjectsInactive.Include);

            // Detect when notes, poses, or Split Screen auto-detect state change dynamically
            var annotations = GetCurrentAnnotations();
            var poses = GetCurrentKeyPoses();
            bool autoDetectActive = IsAutoDetectActiveForCurrentMode(out _);
            if (annotations.Count != lastKnownAnnotationCount ||
                poses.Count != lastKnownPoseCount ||
                autoDetectActive != lastKnownAutoDetectState)
            {
                lastKnownAnnotationCount = annotations.Count;
                lastKnownPoseCount = poses.Count;
                lastKnownAutoDetectState = autoDetectActive;
                RefreshAnnotationNavigation();
            }

            UpdateEditCameraViewButtonVisuals(annotations.Count);

            // 1. Sync Play/Pause Text & Visuals
            if (playPauseText != null && replayManager != null)
            {
                bool hasMotion = replayManager.HasPlayableMotion();
                bool isApple = StudioNavigationController.Instance != null;
                if (isApple)
                {
                    playPauseText.text = replayManager.isPlaying ? "||  Pause" : "\u25B6  Play";
                }
                else if (playPauseText.text.Contains("\u25B6") || playPauseText.text.Contains("||") || playPauseText.text.Contains("⏸"))
                {
                    playPauseText.text = replayManager.isPlaying ? "<size=150%><b>||</b></size>" : "<size=200%>\u25B6</size>";
                }
                else
                {
                    playPauseText.text = replayManager.isPlaying ? "|| PAUSE" : "\u25B6 PLAY";
                }
                playPauseText.color = hasMotion ? ModernUITheme.TextPrimary : new Color(1f, 1f, 1f, 0.35f);

                if (playPauseButton != null)
                {
                    var img = playPauseButton.GetComponent<Image>();
                    if (img != null)
                    {
                        if (!hasMotion)
                        {
                            img.color = ModernUITheme.BtnDisabled;
                        }
                        else
                        {
                            img.color = replayManager.isPlaying ? ModernUITheme.BtnPause : ModernUITheme.BtnPlay;
                        }
                    }
                }
            }

            // 2. Playback / Frame sync
            if (replayManager != null && replayManager.isReviewMode)
            {
                if (timelineSlider != null && !isUserScrubbing)
                {
                    if (timelineSlider.minValue != replayManager.minFrame) timelineSlider.minValue = replayManager.minFrame;
                    if (timelineSlider.maxValue != replayManager.maxFrame) timelineSlider.maxValue = replayManager.maxFrame;
                    timelineSlider.wholeNumbers = true;
                    timelineSlider.interactable = replayManager.maxFrame > replayManager.minFrame;

                    timelineSlider.SetValueWithoutNotify(replayManager.currentFrame);
                }

                if (frameText != null)
                {
                    if (annotations.Count > 0 && currentAnnotationIndex >= 0 && currentAnnotationIndex < annotations.Count)
                    {
                        frameText.text = $"Note {currentAnnotationIndex + 1}/{annotations.Count} • Frame: {replayManager.currentFrame}";
                    }
                    else
                    {
                        frameText.text = $"Frame: {replayManager.currentFrame}";
                    }
                }
            }
            else
            {
                // Free-form Coach mode (no replay engine playing)
                if (annotations.Count > 0)
                {
                    if (timelineSlider != null && !isUserScrubbing)
                    {
                        if (timelineSlider.minValue != 1) timelineSlider.minValue = 1;
                        if (timelineSlider.maxValue != annotations.Count) timelineSlider.maxValue = annotations.Count;
                        timelineSlider.wholeNumbers = true;
                        timelineSlider.interactable = annotations.Count > 1;

                        if (currentAnnotationIndex >= 0)
                        {
                            timelineSlider.SetValueWithoutNotify(currentAnnotationIndex + 1);
                        }
                    }

                    if (frameText != null)
                    {
                        frameText.text = $"Note {currentAnnotationIndex + 1} of {annotations.Count}";
                    }
                }
                else
                {
                    if (timelineSlider != null && !isUserScrubbing)
                    {
                        timelineSlider.minValue = 0;
                        timelineSlider.maxValue = 1;
                        timelineSlider.SetValueWithoutNotify(0);
                        timelineSlider.interactable = false;
                    }

                    if (frameText != null)
                    {
                        frameText.text = "Frame: 0";
                    }
                }
            }
        }

        public void TogglePlayPause()
        {
            if (replayManager != null)
            {
                if (replayManager.isPlaying)
                {
                    replayManager.Pause();
                }
                else if (replayManager.HasPlayableMotion())
                {
                    replayManager.Play();
                }
                else
                {
                    Debug.LogWarning("[ReplayControllerPanel] Play ignored: No motion recorded or loaded.");
                }
            }
        }

        public void StepFrame(int delta)
        {
            if (replayManager == null) return;
            if (!replayManager.isReviewMode && !replayManager.HasPlayableMotion()) return;

            replayManager.Pause();
            int nextFrame = Mathf.Clamp(replayManager.currentFrame + delta, replayManager.minFrame, replayManager.maxFrame);
            replayManager.ForceScrub(nextFrame);
        }

        private void OnTimelineScrubbed(float value)
        {
            if (!isUserScrubbing) return;
            if (replayManager != null && replayManager.isReviewMode)
            {
                replayManager.ForceScrub(value);
            }
            else
            {
                var annotations = GetCurrentAnnotations();
                if (annotations.Count > 0)
                {
                    int targetIdx = Mathf.Clamp(Mathf.RoundToInt(value) - 1, 0, annotations.Count - 1);
                    if (targetIdx != currentAnnotationIndex)
                    {
                        GoToAnnotationIndex(targetIdx, smoothCamera: true);
                    }
                }
            }
        }

        private void OnSliderDragReleased()
        {
            var annotations = GetCurrentAnnotations();
            if (annotations.Count > 0 && (replayManager == null || !replayManager.isReviewMode))
            {
                int targetIdx = Mathf.Clamp(Mathf.RoundToInt(timelineSlider.value) - 1, 0, annotations.Count - 1);
                GoToAnnotationIndex(targetIdx, smoothCamera: true);
            }
        }

        public void SetupAnnotationNavigation()
        {
            if (prevAnnotationBtn != null)
            {
                prevAnnotationBtn.onClick.RemoveAllListeners();
                prevAnnotationBtn.onClick.AddListener(SelectPrevAnnotation);
            }

            if (nextAnnotationBtn != null)
            {
                nextAnnotationBtn.onClick.RemoveAllListeners();
                nextAnnotationBtn.onClick.AddListener(SelectNextAnnotation);
            }

            if (annotationTitleText != null)
            {
                annotationTitleText.raycastTarget = true;
                Button titleBtn = annotationTitleText.GetComponent<Button>();
                if (titleBtn == null)
                {
                    titleBtn = annotationTitleText.gameObject.AddComponent<Button>();
                    titleBtn.transition = Selectable.Transition.None;
                }
                titleBtn.onClick.RemoveAllListeners();
                titleBtn.onClick.AddListener(EditSelectedAnnotationFromTimeline);

                TooltipTrigger tt = annotationTitleText.GetComponent<TooltipTrigger>();
                if (tt == null) tt = annotationTitleText.gameObject.AddComponent<TooltipTrigger>();
                tt.tooltipText = "Click to Jump to & Edit Selected Annotation";
            }

            EnsureEditCameraViewButton();
            RefreshAnnotationNavigation();
        }

        private void EnsureEditCameraViewButton()
        {
            Transform navBar = transform.Find("Content_Container/AnnotationNav_Bar") ?? transform.Find("AnnotationNav_Bar");
            if (navBar == null || navBar.parent == null) return;

            if (editCameraViewBtn == null)
            {
                Transform existing = navBar.parent.Find("EditCameraView_Btn");
                if (existing != null) editCameraViewBtn = existing.GetComponent<Button>();
            }

            if (editCameraViewBtn == null)
            {
                GameObject btnGO = new GameObject(
                    "EditCameraView_Btn",
                    typeof(RectTransform),
                    typeof(CanvasRenderer),
                    typeof(Image),
                    typeof(Button),
                    typeof(TooltipTrigger));
                btnGO.transform.SetParent(navBar.parent, false);

                RectTransform navRect = navBar.GetComponent<RectTransform>();
                float navY = navRect != null ? navRect.anchoredPosition.y : -30f;

                RectTransform rt = btnGO.GetComponent<RectTransform>();
                rt.anchorMin = new Vector2(0.5f, 1f);
                rt.anchorMax = new Vector2(0.5f, 1f);

                bool leftOccupied = playPauseButton != null &&
                                    playPauseButton.gameObject.activeInHierarchy &&
                                    playPauseButton.transform.parent == navBar.parent;
                if (!leftOccupied)
                {
                    rt.pivot = new Vector2(1f, 1f);
                    rt.anchoredPosition = new Vector2(-162f, navY);
                }
                else
                {
                    rt.pivot = new Vector2(0f, 1f);
                    rt.anchoredPosition = new Vector2(280f, navY);
                }
                rt.sizeDelta = new Vector2(100f, 30f);

                Image img = btnGO.GetComponent<Image>();
                img.color = ModernUITheme.BtnSnapshot;
                ModernUITheme.ApplyButtonOutline(btnGO, new Color(0.39f, 0.28f, 0.75f, 0.55f));

                GameObject txtGO = new GameObject("Text", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
                txtGO.transform.SetParent(btnGO.transform, false);
                RectTransform tr = txtGO.GetComponent<RectTransform>();
                tr.anchorMin = Vector2.zero;
                tr.anchorMax = Vector2.one;
                tr.offsetMin = new Vector2(4f, 0f);
                tr.offsetMax = new Vector2(-4f, 0f);

                TextMeshProUGUI tmp = txtGO.GetComponent<TextMeshProUGUI>();
                if (annotationTitleText != null && annotationTitleText.font != null)
                {
                    tmp.font = annotationTitleText.font;
                }
                tmp.text = "EDIT VIEW";
                tmp.fontSize = 11.5f;
                tmp.enableAutoSizing = true;
                tmp.fontSizeMin = 9.5f;
                tmp.fontSizeMax = 12f;
                tmp.fontStyle = FontStyles.Bold;
                tmp.color = ModernUITheme.TextPrimary;
                tmp.alignment = TextAlignmentOptions.Center;
                tmp.raycastTarget = false;
                editCameraViewBtnText = tmp;

                TooltipTrigger tt = btnGO.GetComponent<TooltipTrigger>();
                tt.tooltipText = "Edit Published Camera View of Selected Annotation";

                editCameraViewBtn = btnGO.GetComponent<Button>();
            }
            else if (editCameraViewBtnText == null)
            {
                editCameraViewBtnText = editCameraViewBtn.GetComponentInChildren<TextMeshProUGUI>(true);
            }

            if (editCameraViewBtn != null)
            {
                editCameraViewBtn.onClick.RemoveAllListeners();
                editCameraViewBtn.onClick.AddListener(EditSelectedAnnotationCameraFromTimeline);
            }
        }

        private void UpdateEditCameraViewButtonVisuals(int annotationCount)
        {
            if (editCameraViewBtn == null) EnsureEditCameraViewButton();
            if (editCameraViewBtn == null) return;

            bool shouldShow = annotationCount > 0;
            if (editCameraViewBtn.gameObject.activeSelf != shouldShow)
            {
                editCameraViewBtn.gameObject.SetActive(shouldShow);
            }
            if (!shouldShow) return;

            bool isCamEditing = AnnotationManager.Instance != null && AnnotationManager.Instance.IsEditingCameraView;
            Image img = editCameraViewBtn.GetComponent<Image>();
            if (img != null)
            {
                img.color = isCamEditing ? ModernUITheme.BtnPlay : ModernUITheme.BtnSnapshot;
            }
            if (editCameraViewBtnText == null)
            {
                editCameraViewBtnText = editCameraViewBtn.GetComponentInChildren<TextMeshProUGUI>(true);
            }
            if (editCameraViewBtnText != null)
            {
                string desired = isCamEditing ? "SAVE VIEW" : "EDIT VIEW";
                if (editCameraViewBtnText.text != desired)
                {
                    editCameraViewBtnText.text = desired;
                }
            }
        }

        public void EditSelectedAnnotationCameraFromTimeline()
        {
            if (AnnotationManager.Instance != null && AnnotationManager.Instance.IsEditingCameraView)
            {
                AnnotationManager.Instance.ConfirmCameraViewEdit();
                return;
            }

            var annotations = GetCurrentAnnotations();
            if (annotations.Count == 0) return;

            int idx = Mathf.Clamp(currentAnnotationIndex, 0, annotations.Count - 1);
            currentAnnotationIndex = idx;
            var ann = annotations[idx];

            bool alreadyEditingThis = AnnotationManager.Instance != null && AnnotationManager.Instance.EditingAnnotation == ann;
            if (!alreadyEditingThis)
            {
                if (replayManager != null && replayManager.isReviewMode)
                {
                    replayManager.ForceScrub(ann.frameIndex);
                }
                Camera mainCam = Camera.main;
                if (mainCam != null)
                {
                    var orbitCam = mainCam.GetComponent<CoachOrbitCamera>();
                    if (orbitCam != null) orbitCam.FlyToAnnotation(ann, 0.5f);
                }
            }

            SelectAnnotation(ann);
            if (AnnotationManager.Instance != null)
            {
                AnnotationManager.Instance.BeginCameraViewEdit(ann);
            }
        }

        public void EditSelectedAnnotationFromTimeline()
        {
            var annotations = GetCurrentAnnotations();
            if (annotations.Count == 0) return;

            int idx = Mathf.Clamp(currentAnnotationIndex, 0, annotations.Count - 1);
            currentAnnotationIndex = idx;
            var ann = annotations[idx];

            JumpToAnnotation(ann, smoothCamera: true);
            if (AnnotationManager.Instance != null)
            {
                AnnotationManager.Instance.BeginEditingAnnotation(ann, openInlineOnCard: true);
            }
        }

        public List<SpatialAnnotation> GetCurrentAnnotations()
        {
            List<SpatialAnnotation> list = new List<SpatialAnnotation>();

            var fileMgr = MotionFileManager.Instance;
            LeSoCoClip activeClip = fileMgr != null ? fileMgr.GetActiveModeClip(ensureExists: false) : null;
            if (activeClip != null && activeClip.annotations != null)
            {
                foreach (var ann in activeClip.annotations)
                {
                    if (ann != null && !list.Contains(ann))
                    {
                        list.Add(ann);
                    }
                }
            }

            // Fallback: inspect active 3D markers in the scene when no clip container is bound
            if (activeClip == null)
            {
                var markers = Object.FindObjectsByType<Annotation3DMarker>(FindObjectsSortMode.None);
                foreach (var m in markers)
                {
                    if (m != null && m.annotationData != null && !list.Contains(m.annotationData))
                    {
                        list.Add(m.annotationData);
                    }
                }
            }

            // Sort neatly by tagID (1, 2, 3...)
            list.Sort((a, b) => a.tagID.CompareTo(b.tagID));
            return list;
        }

        public void RefreshAnnotationNavigation()
        {
            var annotations = GetCurrentAnnotations();
            lastKnownAnnotationCount = annotations.Count;

            if (annotations.Count == 0)
            {
                if (annotationTitleText != null) annotationTitleText.text = "No Annotations";
                currentAnnotationIndex = -1;

                if (replayManager != null && (replayManager.isReviewMode || replayManager.HasPlayableMotion()))
                {
                    int minF = replayManager.minFrame;
                    int maxF = Mathf.Max(minF + 1, replayManager.maxFrame);
                    if (timelineSlider != null && !isUserScrubbing)
                    {
                        timelineSlider.minValue = minF;
                        timelineSlider.maxValue = maxF;
                        timelineSlider.wholeNumbers = true;
                        timelineSlider.interactable = replayManager.maxFrame > replayManager.minFrame;
                        timelineSlider.SetValueWithoutNotify(Mathf.Clamp(replayManager.currentFrame, minF, maxF));
                    }
                    if (frameText != null)
                    {
                        frameText.text = $"Frame: {replayManager.currentFrame}";
                    }
                }
                else
                {
                    if (frameText != null) frameText.text = "Frame: 0";
                    if (timelineSlider != null && !isUserScrubbing)
                    {
                        timelineSlider.minValue = 0;
                        timelineSlider.maxValue = 1;
                        timelineSlider.SetValueWithoutNotify(0);
                        timelineSlider.interactable = false;
                    }
                }

                UpdateLoadedStatusBar();
                RebuildTimelineMarkers();
                return;
            }

            if (currentAnnotationIndex < 0 || currentAnnotationIndex >= annotations.Count)
            {
                currentAnnotationIndex = 0;
            }

            // Configure Slider Bounds
            if (timelineSlider != null)
            {
                if (replayManager != null && replayManager.isReviewMode)
                {
                    timelineSlider.minValue = replayManager.minFrame;
                    timelineSlider.maxValue = Mathf.Max(replayManager.minFrame + 1, replayManager.maxFrame);
                    timelineSlider.interactable = true;
                }
                else
                {
                    timelineSlider.minValue = 1;
                    timelineSlider.maxValue = Mathf.Max(1, annotations.Count);
                    timelineSlider.wholeNumbers = true;
                    timelineSlider.interactable = annotations.Count > 1;
                    timelineSlider.SetValueWithoutNotify(currentAnnotationIndex + 1);
                }
            }

            UpdateAnnotationDisplay();
            RebuildTimelineMarkers();
        }

        public void SelectPrevAnnotation()
        {
            var annotations = GetCurrentAnnotations();
            if (annotations.Count == 0) return;

            currentAnnotationIndex--;
            if (currentAnnotationIndex < 0) currentAnnotationIndex = annotations.Count - 1;
            GoToAnnotationIndex(currentAnnotationIndex, smoothCamera: true);
        }

        public void SelectNextAnnotation()
        {
            var annotations = GetCurrentAnnotations();
            if (annotations.Count == 0) return;

            currentAnnotationIndex++;
            if (currentAnnotationIndex >= annotations.Count) currentAnnotationIndex = 0;
            GoToAnnotationIndex(currentAnnotationIndex, smoothCamera: true);
        }

        public void SelectAnnotation(SpatialAnnotation annotation)
        {
            var annotations = GetCurrentAnnotations();
            int idx = annotations.IndexOf(annotation);
            if (idx < 0)
            {
                idx = annotations.FindIndex(a => a != null && (a == annotation || a.tagID == annotation.tagID));
            }

            if (idx >= 0)
            {
                currentAnnotationIndex = idx;
                UpdateAnnotationDisplay();

                if (timelineSlider != null && !isUserScrubbing)
                {
                    if (replayManager != null && replayManager.isReviewMode)
                    {
                        timelineSlider.SetValueWithoutNotify(annotation.frameIndex);
                    }
                    else
                    {
                        timelineSlider.SetValueWithoutNotify(currentAnnotationIndex + 1);
                    }
                }

                HighlightActiveTimelineMarker();
            }
        }

        public void GoToAnnotationIndex(int index, bool smoothCamera = true)
        {
            var annotations = GetCurrentAnnotations();
            if (annotations.Count == 0) return;

            currentAnnotationIndex = Mathf.Clamp(index, 0, annotations.Count - 1);
            var ann = annotations[currentAnnotationIndex];

            UpdateAnnotationDisplay();

            if (timelineSlider != null && !isUserScrubbing)
            {
                if (replayManager != null && replayManager.isReviewMode)
                {
                    timelineSlider.SetValueWithoutNotify(ann.frameIndex);
                }
                else
                {
                    timelineSlider.SetValueWithoutNotify(currentAnnotationIndex + 1);
                }
            }

            JumpToAnnotation(ann, smoothCamera);
            HighlightActiveTimelineMarker();
        }

        private void JumpToAnnotation(SpatialAnnotation ann, bool smoothCamera = true)
        {
            if (ann == null) return;

            // 1. Replay scrubber sync
            if (replayManager != null && replayManager.isReviewMode)
            {
                replayManager.ForceScrub(ann.frameIndex);
            }

            // 2. Smoothly fly camera to number on character model (Sketchfab style)
            Camera mainCam = Camera.main;
            if (mainCam != null)
            {
                var orbitCam = mainCam.GetComponent<CoachOrbitCamera>();
                if (orbitCam != null)
                {
                    orbitCam.FlyToAnnotation(ann);
                }
                else if (ann.cameraPosition != Vector3.zero)
                {
                    mainCam.transform.position = ann.cameraPosition;
                    mainCam.transform.rotation = ann.cameraRotation;
                    mainCam.fieldOfView = ann.fieldOfView;
                }
            }

            // 3. Show drawing lines on character model
            if (AnnotationManager.Instance != null)
            {
                AnnotationManager.Instance.DisplayAnnotationLines(ann);
            }

            // 4. Open 3D note card together with the drawing
            Annotation3DMarker.OpenMarkerForAnnotation(ann);
        }

        private void UpdateAnnotationDisplay()
        {
            var annotations = GetCurrentAnnotations();
            if (annotations.Count > 0 && currentAnnotationIndex >= 0 && currentAnnotationIndex < annotations.Count)
            {
                var ann = annotations[currentAnnotationIndex];
                if (annotationTitleText != null)
                {
                    annotationTitleText.text = $"[{ann.tagID}] {ann.title}";
                }

                if (frameText != null)
                {
                    if (replayManager != null && replayManager.isReviewMode)
                        frameText.text = $"Note {currentAnnotationIndex + 1} of {annotations.Count} • Frame: {ann.frameIndex}";
                    else
                        frameText.text = $"Note {currentAnnotationIndex + 1} of {annotations.Count}";
                }

                if (helpText != null)
                {
                    helpText.text = $"Viewing Note #{ann.tagID}: {ann.title}. Use < or > to cycle through notes.";
                }
            }

            UpdateLoadedStatusBar();
            HighlightActiveTimelineMarker();
        }

        public void UpdateLoadedStatusBar()
        {
            FindReferencesIfMissing();
            var annotations = GetCurrentAnnotations();
            var fileMgr = MotionFileManager.Instance;
            var rm = replayManager != null ? replayManager : FindFirstObjectByType<ReplayManager>(FindObjectsInactive.Include);
            bool isCoachMode = rm != null && rm.IsCoachModeActive();

            string activePlayTitle = "None";

            if (isCoachMode)
            {
                if (fileMgr != null && fileMgr.CurrentCoachStandard != null &&
                    fileMgr.CurrentCoachStandard.HasMotionFrames(0) &&
                    !string.IsNullOrEmpty(fileMgr.CurrentCoachStandard.metadata?.title))
                {
                    activePlayTitle = fileMgr.CurrentCoachStandard.metadata.title;
                    string suffix = fileMgr.HasUnsavedCoachClip ? " (Unsaved)" : "";
                    if (loadedClipText != null)
                    {
                        loadedClipText.text = $"Currently Loaded (Coach): {activePlayTitle}{suffix}";
                        loadedClipText.color = ModernUITheme.TextAccentGold;
                    }
                }
                else
                {
                    if (loadedClipText != null)
                    {
                        loadedClipText.text = "Currently Loaded: None (Please import Coach data)";
                        loadedClipText.color = ModernUITheme.TextAccentRuby;
                    }
                }
            }
            else
            {
                if (fileMgr != null && fileMgr.CurrentTraineeAttempt != null &&
                    fileMgr.CurrentTraineeAttempt.HasMotionFrames(0) &&
                    !string.IsNullOrEmpty(fileMgr.CurrentTraineeAttempt.metadata?.title) &&
                    fileMgr.CurrentTraineeAttempt.metadata.title != "Coach Session")
                {
                    activePlayTitle = fileMgr.CurrentTraineeAttempt.metadata.title;
                    string suffix = fileMgr.HasUnsavedTraineeClip ? " (Unsaved)" : "";
                    if (loadedClipText != null)
                    {
                        loadedClipText.text = $"Currently Loaded (Trainee): {activePlayTitle}{suffix}";
                        loadedClipText.color = ModernUITheme.TextAccentMint;
                    }
                }
                else
                {
                    if (loadedClipText != null)
                    {
                        loadedClipText.text = "Currently Loaded: None (Please import Trainee data)";
                        loadedClipText.color = ModernUITheme.TextAccentRuby;
                    }
                }
            }

            if (jvcHeaderTitleText != null &&
                (string.IsNullOrEmpty(jvcHeaderTitleText.text) ||
                 jvcHeaderTitleText.text.StartsWith("Now Play", System.StringComparison.OrdinalIgnoreCase)))
            {
                jvcHeaderTitleText.text = $"Now Play: {activePlayTitle}";
            }
        }

        private bool IsAutoDetectActiveForCurrentMode(out LeSoCo.PoseAssess.KickStageDetectionResult detectionResult)
        {
            var fileMgr = MotionFileManager.Instance ?? FindFirstObjectByType<MotionFileManager>(FindObjectsInactive.Include);
            bool isCoach;
            if (fileMgr != null)
            {
                isCoach = fileMgr.IsCoachTabActive();
            }
            else
            {
                var dash = FindFirstObjectByType<RecordingDashboardPanel>(FindObjectsInactive.Include);
                isCoach = dash != null && dash.currentTargetMode == RecordingDashboardPanel.RecordTargetMode.Coach;
            }

            if (isCoach)
            {
                bool active = LeSoCo.SplitScreen.CoachTraineeSplitScreenController.HandoffCoachAutoDetected;
                detectionResult = active ? LeSoCo.SplitScreen.CoachTraineeSplitScreenController.HandoffCoachDetectionResult : null;
                return active;
            }
            else
            {
                bool active = LeSoCo.SplitScreen.CoachTraineeSplitScreenController.HandoffTraineeAutoDetected;
                detectionResult = active ? LeSoCo.SplitScreen.CoachTraineeSplitScreenController.HandoffTraineeDetectionResult : null;
                return active;
            }
        }

        private static bool IsAutoDetectedStagePose(KeyPoseData pose)
        {
            if (pose == null) return false;
            if (pose.autoDetected) return true;
            string st = pose.stageType ?? "";
            return st == KeyPoseStageType.RunUp.ToString() ||
                   st == KeyPoseStageType.WindUp.ToString() ||
                   st == KeyPoseStageType.Preparation.ToString() ||
                   st == KeyPoseStageType.Impact.ToString() ||
                   st == KeyPoseStageType.BallContact.ToString() ||
                   st == KeyPoseStageType.FollowThrough.ToString();
        }

        private static void ClassifyStagePose(KeyPoseData pose, out bool isRun, out bool isPrep, out bool isKick, out bool isFollow)
        {
            string st = pose?.stageType ?? "";
            string pName = pose?.name ?? "";
            isRun = st == KeyPoseStageType.RunUp.ToString() ||
                    pName.IndexOf("Run", System.StringComparison.OrdinalIgnoreCase) >= 0;
            isPrep = !isRun && (st == KeyPoseStageType.WindUp.ToString() ||
                                st == KeyPoseStageType.Preparation.ToString() ||
                                pName.IndexOf("Prep", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                                pName.IndexOf("Wind", System.StringComparison.OrdinalIgnoreCase) >= 0);
            isKick = !isRun && !isPrep && (st == KeyPoseStageType.Impact.ToString() ||
                                           st == KeyPoseStageType.BallContact.ToString() ||
                                           pName.IndexOf("Kick", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                                           pName.IndexOf("Impact", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                                           pName.IndexOf("Contact", System.StringComparison.OrdinalIgnoreCase) >= 0);
            isFollow = !isRun && !isPrep && !isKick && (st == KeyPoseStageType.FollowThrough.ToString() ||
                                                        pName.IndexOf("Follow", System.StringComparison.OrdinalIgnoreCase) >= 0);
        }

        private static Color GetPoseMarkerColor(KeyPoseData pose, bool isActive)
        {
            ClassifyStagePose(pose, out bool isRun, out bool isPrep, out bool isKick, out bool isFollow);
            if (isRun) return MotionStagesPrompt.ColorRun;
            if (isPrep) return MotionStagesPrompt.ColorPreparation;
            if (isKick) return MotionStagesPrompt.ColorKick;
            if (isFollow) return MotionStagesPrompt.ColorFollow;
            return isActive ? ModernUITheme.MarkerPoseActive : ModernUITheme.MarkerPose;
        }

        public List<KeyPoseData> GetCurrentKeyPoses()
        {
            List<KeyPoseData> list = new List<KeyPoseData>();
            var fileMgr = MotionFileManager.Instance ?? FindFirstObjectByType<MotionFileManager>(FindObjectsInactive.Include);
            LeSoCoClip activeClip = fileMgr != null ? fileMgr.GetActiveModeClip(ensureExists: false) : null;
            if (activeClip != null && activeClip.keyPoses != null)
            {
                foreach (var p in activeClip.keyPoses)
                {
                    if (p != null && !list.Contains(p)) list.Add(p);
                }
            }

            var ringBuffer = fileMgr != null ? fileMgr.ringBuffer : FindFirstObjectByType<KinematicRingBuffer>();
            if (activeClip == null && ringBuffer != null && ringBuffer.autoKeyPoses != null)
            {
                foreach (var p in ringBuffer.autoKeyPoses)
                {
                    if (p != null && !list.Exists(x => x.poseID == p.poseID || x.frameIndex == p.frameIndex))
                    {
                        list.Add(p);
                    }
                }
            }

            if (!IsAutoDetectActiveForCurrentMode(out _))
            {
                list.RemoveAll(IsAutoDetectedStagePose);
            }

            list.Sort((a, b) => a.frameIndex.CompareTo(b.frameIndex));
            return list;
        }

        public void TagCurrentPose()
        {
            var fileMgr = MotionFileManager.Instance ?? FindFirstObjectByType<MotionFileManager>();
            LeSoCoClip clip = fileMgr != null ? fileMgr.GetActiveModeClip(ensureExists: true) : null;

            var ringBuffer = fileMgr != null ? fileMgr.ringBuffer : FindFirstObjectByType<KinematicRingBuffer>();
            List<KeyPoseData> poses = (clip != null && clip.keyPoses != null) 
                ? clip.keyPoses 
                : (ringBuffer != null ? ringBuffer.autoKeyPoses : null);

            int frameToTag = (replayManager != null && replayManager.isReviewMode)
                ? replayManager.currentFrame
                : (timelineSlider != null ? Mathf.RoundToInt(timelineSlider.value) : 0);

            // Check if this exact frame is already the tagged position
            if (poses != null && poses.Count > 0)
            {
                var existing = poses.Find(p => p != null && p.frameIndex == frameToTag);
                if (existing != null)
                {
                    if (helpText != null)
                    {
                        helpText.text = $"Key pose is already tagged at frame {frameToTag}.";
                        helpText.color = new Color(1f, 0.8f, 0.2f);
                    }
                    Debug.LogWarning($"[ReplayControllerPanel] Key pose is already tagged at frame {frameToTag}.");
                    return;
                }
            }

            float fps = replayManager != null
                ? replayManager.GetActivePlaybackFPS()
                : ((ringBuffer != null && ringBuffer.targetFPS > 0) ? ringBuffer.targetFPS : 60f);
            var newPose = new KeyPoseData
            {
                poseID = 1,
                name = "Key Pose",
                description = $"Tagged at frame {frameToTag}",
                stageType = "KeyPose",
                frameIndex = frameToTag,
                timeStamp = (float)frameToTag / fps,
                autoDetected = false,
                confirmedByCoach = true,
                coachReferenceFrame = frameToTag
            };

            // Single position only: clear any previous key pose and record the single active position
            if (clip != null)
            {
                if (clip.keyPoses == null) clip.keyPoses = new List<KeyPoseData>();
                clip.keyPoses.Clear();
                clip.keyPoses.Add(newPose);
            }
            if (ringBuffer != null && ringBuffer.autoKeyPoses != null)
            {
                ringBuffer.autoKeyPoses.Clear();
                ringBuffer.autoKeyPoses.Add(newPose);
            }

            if (fileMgr != null)
            {
                if (fileMgr.IsCoachTabActive() && !string.IsNullOrEmpty(fileMgr.LoadedCoachFilePath))
                {
                    fileMgr.OverwriteCurrentCoachStandard();
                }
                else if (!string.IsNullOrEmpty(fileMgr.LoadedTraineeFilePath))
                {
                    fileMgr.OverwriteCurrentTraineeAttempt();
                }
            }

            if (helpText != null)
            {
                helpText.text = $"Tagged Key Pose at frame {frameToTag} (single position).";
                helpText.color = new Color(0.3f, 1f, 0.4f);
            }
            Debug.Log($"[ReplayControllerPanel] Tagged Key Pose at frame {frameToTag} (single position)");

            RebuildTimelineMarkers();
        }

        public void HighlightActiveTimelineMarker()
        {
            for (int i = 0; i < activeAnnoMarkers.Count; i++)
            {
                if (activeAnnoMarkers[i] != null)
                {
                    bool isActive = (i == currentAnnotationIndex);
                    var badgeImg = activeAnnoMarkers[i].transform.Find("Badge")?.GetComponent<Image>();
                    var tipImg = activeAnnoMarkers[i].transform.Find("PointerTip")?.GetComponent<Image>();
                    Color c = isActive ? ModernUITheme.MarkerAnnoActive : ModernUITheme.MarkerAnno;
                    if (badgeImg != null) badgeImg.color = c;
                    if (tipImg != null) tipImg.color = c;
                    activeAnnoMarkers[i].transform.localScale = isActive ? Vector3.one * 1.15f : Vector3.one;
                }
            }

            int currentFrame = (replayManager != null && replayManager.isReviewMode) ? replayManager.currentFrame : -1;
            var poses = GetCurrentKeyPoses();
            for (int k = 0; k < activePoseMarkers.Count; k++)
            {
                if (activePoseMarkers[k] != null)
                {
                    bool isActive = (k < poses.Count && Mathf.Abs(poses[k].frameIndex - currentFrame) <= 1);
                    var badgeImg = activePoseMarkers[k].transform.Find("Badge")?.GetComponent<Image>();
                    var tipImg = activePoseMarkers[k].transform.Find("PointerTip")?.GetComponent<Image>();
                    Color c = k < poses.Count
                        ? GetPoseMarkerColor(poses[k], isActive)
                        : (isActive ? ModernUITheme.MarkerPoseActive : ModernUITheme.MarkerPose);
                    if (badgeImg != null) badgeImg.color = c;
                    if (tipImg != null) tipImg.color = c;
                    activePoseMarkers[k].transform.localScale = isActive ? Vector3.one * 1.15f : Vector3.one;
                }
            }
        }

        public void RebuildTimelineMarkers()
        {
            if (timelineSlider == null) return;

            // Ensure containers exist
            if (annoMarkersContainer == null)
            {
                Transform existing = timelineSlider.transform.Find("Annotations_Markers");
                if (existing != null)
                {
                    annoMarkersContainer = existing.gameObject;
                }
                else
                {
                    annoMarkersContainer = new GameObject("Annotations_Markers", typeof(RectTransform));
                    annoMarkersContainer.transform.SetParent(timelineSlider.transform, false);
                }

                RectTransform amRect = annoMarkersContainer.GetComponent<RectTransform>();
                amRect.anchorMin = Vector2.zero;
                amRect.anchorMax = Vector2.one;
                amRect.offsetMin = Vector2.zero;
                amRect.offsetMax = Vector2.zero;
                amRect.SetAsLastSibling();
            }

            if (poseMarkersContainer == null)
            {
                Transform existing = timelineSlider.transform.Find("KeyPoses_Markers");
                if (existing != null)
                {
                    poseMarkersContainer = existing.gameObject;
                }
                else
                {
                    poseMarkersContainer = new GameObject("KeyPoses_Markers", typeof(RectTransform));
                    poseMarkersContainer.transform.SetParent(timelineSlider.transform, false);
                }

                RectTransform pmRect = poseMarkersContainer.GetComponent<RectTransform>();
                pmRect.anchorMin = Vector2.zero;
                pmRect.anchorMax = Vector2.one;
                pmRect.offsetMin = Vector2.zero;
                pmRect.offsetMax = Vector2.zero;
                pmRect.SetAsLastSibling();
            }

            // Clear old markers
            foreach (var m in activeAnnoMarkers)
            {
                if (m != null)
                {
                    m.SetActive(false);
                    if (Application.isPlaying) Destroy(m);
                    else DestroyImmediate(m);
                }
            }
            activeAnnoMarkers.Clear();

            foreach (var m in activePoseMarkers)
            {
                if (m != null)
                {
                    m.SetActive(false);
                    if (Application.isPlaying) Destroy(m);
                    else DestroyImmediate(m);
                }
            }
            activePoseMarkers.Clear();

            bool isReview = (replayManager != null && replayManager.isReviewMode);
            int minF = isReview ? replayManager.minFrame : 0;
            int maxF = isReview ? replayManager.maxFrame : 1;
            int range = maxF - minF;
            if (range <= 0) range = 1;

            UpdateStageHighlightsOnTimeline(isReview, minF, maxF, range);

            // 1. REBUILD ANNOTATION MARKERS (ABOVE SLIDER, DOWNWARD POINTER)
            var annotations = GetCurrentAnnotations();
            Dictionary<int, int> totalPerFrame = new Dictionary<int, int>();
            Dictionary<int, int> seenPerFrame = new Dictionary<int, int>();
            for (int i = 0; i < annotations.Count; i++)
            {
                if (annotations[i] == null) continue;
                int f = annotations[i].frameIndex;
                totalPerFrame[f] = totalPerFrame.TryGetValue(f, out int c) ? c + 1 : 1;
            }

            for (int i = 0; i < annotations.Count; i++)
            {
                var ann = annotations[i];
                if (ann == null) continue;
                float percent = isReview
                    ? Mathf.Clamp01((float)(ann.frameIndex - minF) / range)
                    : (annotations.Count > 1 ? (float)i / (annotations.Count - 1) : 0.5f);

                int idxInFrame = seenPerFrame.TryGetValue(ann.frameIndex, out int s) ? s : 0;
                seenPerFrame[ann.frameIndex] = idxInFrame + 1;
                int countAtFrame = totalPerFrame.TryGetValue(ann.frameIndex, out int tot) ? tot : 1;
                float xSpread = (isReview && countAtFrame > 1)
                    ? (idxInFrame - (countAtFrame - 1) * 0.5f) * 22f
                    : 0f;

                GameObject markerGO = new GameObject($"Marker_Anno_{ann.tagID}", typeof(RectTransform), typeof(CanvasRenderer), typeof(Button), typeof(TooltipTrigger));
                markerGO.transform.SetParent(annoMarkersContainer.transform, false);

                RectTransform mRect = markerGO.GetComponent<RectTransform>();
                mRect.anchorMin = new Vector2(percent, 0.5f);
                mRect.anchorMax = new Vector2(percent, 0.5f);
                mRect.pivot = new Vector2(0.5f, 0f); // Pivot at bottom tip
                mRect.anchoredPosition = new Vector2(xSpread, 10f); // Sits above slider line, fanned out when multiple notes share a frame
                mRect.sizeDelta = new Vector2(20, 26);

                // Downward pointer tip (45 deg rotated diamond positioned at y=0)
                GameObject tipGO = new GameObject("PointerTip", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                tipGO.transform.SetParent(markerGO.transform, false);
                RectTransform tipRect = tipGO.GetComponent<RectTransform>();
                tipRect.anchorMin = new Vector2(0.5f, 0f);
                tipRect.anchorMax = new Vector2(0.5f, 0f);
                tipRect.pivot = new Vector2(0.5f, 0.5f);
                tipRect.anchoredPosition = new Vector2(0, 4f);
                tipRect.sizeDelta = new Vector2(8, 8);
                tipRect.localRotation = Quaternion.Euler(0, 0, 45f);
                Image tipImg = tipGO.GetComponent<Image>();
                tipImg.color = new Color(0.2f, 0.7f, 1f, 0.95f); // Cyan

                // Upper Badge
                GameObject badgeGO = new GameObject("Badge", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                badgeGO.transform.SetParent(markerGO.transform, false);
                RectTransform bRect = badgeGO.GetComponent<RectTransform>();
                bRect.anchorMin = new Vector2(0.5f, 1f);
                bRect.anchorMax = new Vector2(0.5f, 1f);
                bRect.pivot = new Vector2(0.5f, 1f);
                bRect.anchoredPosition = Vector2.zero;
                bRect.sizeDelta = new Vector2(20, 18);
                Image bImg = badgeGO.GetComponent<Image>();
                bImg.color = new Color(0.2f, 0.7f, 1f, 0.95f);

                // Tag Number text
                GameObject textGO = new GameObject("Text", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
                textGO.transform.SetParent(badgeGO.transform, false);
                RectTransform tRect = textGO.GetComponent<RectTransform>();
                tRect.anchorMin = Vector2.zero; tRect.anchorMax = Vector2.one;
                tRect.offsetMin = Vector2.zero; tRect.offsetMax = Vector2.zero;
                TextMeshProUGUI tmp = textGO.GetComponent<TextMeshProUGUI>();
                tmp.text = ann.tagID.ToString();
                tmp.fontSize = 10;
                tmp.fontStyle = FontStyles.Bold;
                tmp.color = Color.white;
                tmp.alignment = TextAlignmentOptions.Center;

                // Tooltip on hover
                TooltipTrigger tooltip = markerGO.GetComponent<TooltipTrigger>();
                string critique = !string.IsNullOrEmpty(ann.commentText) ? ann.commentText : "No notes";
                tooltip.tooltipText = $"<b>[{ann.tagID}] {ann.title}</b>\nFrame: {ann.frameIndex}\n<i>{critique}</i>";

                // Click listener
                int selectIdx = i;
                Button btn = markerGO.GetComponent<Button>();
                btn.onClick.AddListener(() => {
                    GoToAnnotationIndex(selectIdx, smoothCamera: true);
                });

                activeAnnoMarkers.Add(markerGO);
            }

            // 2. REBUILD KEY POSE MARKERS (BELOW SLIDER, UPWARD POINTER)
            var keyPoses = GetCurrentKeyPoses();
            for (int k = 0; k < keyPoses.Count; k++)
            {
                var pose = keyPoses[k];
                float percent = isReview
                    ? Mathf.Clamp01((float)(pose.frameIndex - minF) / range)
                    : (range > 0 ? Mathf.Clamp01((float)pose.frameIndex / 600f) : 0.5f);

                ClassifyStagePose(pose, out bool isRunPose, out bool isPrepPose, out bool isKickPose, out bool isFollowPose);
                Color markerColor = GetPoseMarkerColor(pose, isActive: false);
                float badgeWidth = isRunPose ? 34f : (isPrepPose ? 38f : (isKickPose ? 36f : (isFollowPose ? 44f : 20f)));

                GameObject poseGO = new GameObject($"Marker_Pose_{pose.poseID}", typeof(RectTransform), typeof(CanvasRenderer), typeof(Button), typeof(TooltipTrigger));
                poseGO.transform.SetParent(poseMarkersContainer.transform, false);

                RectTransform pRect = poseGO.GetComponent<RectTransform>();
                pRect.anchorMin = new Vector2(percent, 0.5f);
                pRect.anchorMax = new Vector2(percent, 0.5f);
                pRect.pivot = new Vector2(0.5f, 1f); // Pivot at top tip
                pRect.anchoredPosition = new Vector2(0, -10f); // Sits below slider line
                pRect.sizeDelta = new Vector2(badgeWidth, 26f);

                // Upward pointer tip (45 deg rotated diamond positioned at y=0)
                GameObject tipGO = new GameObject("PointerTip", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                tipGO.transform.SetParent(poseGO.transform, false);
                RectTransform tipRect = tipGO.GetComponent<RectTransform>();
                tipRect.anchorMin = new Vector2(0.5f, 1f);
                tipRect.anchorMax = new Vector2(0.5f, 1f);
                tipRect.pivot = new Vector2(0.5f, 0.5f);
                tipRect.anchoredPosition = new Vector2(0, -4f);
                tipRect.sizeDelta = new Vector2(8, 8);
                tipRect.localRotation = Quaternion.Euler(0, 0, 45f);
                Image tipImg = tipGO.GetComponent<Image>();
                tipImg.color = markerColor;

                // Lower Badge
                GameObject badgeGO = new GameObject("Badge", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                badgeGO.transform.SetParent(poseGO.transform, false);
                RectTransform bRect = badgeGO.GetComponent<RectTransform>();
                bRect.anchorMin = new Vector2(0.5f, 0f);
                bRect.anchorMax = new Vector2(0.5f, 0f);
                bRect.pivot = new Vector2(0.5f, 0f);
                bRect.anchoredPosition = Vector2.zero;
                bRect.sizeDelta = new Vector2(badgeWidth, 18);
                Image bImg = badgeGO.GetComponent<Image>();
                bImg.color = markerColor;

                // Pose label text
                string badgeLabel = pose.name.Length > 0 ? pose.name.Substring(0, 1).ToUpper() : pose.poseID.ToString();
                if (isRunPose) badgeLabel = "RUN";
                else if (isPrepPose) badgeLabel = "PREP";
                else if (isKickPose) badgeLabel = "KICK";
                else if (isFollowPose) badgeLabel = "FOLLOW";

                GameObject textGO = new GameObject("Text", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
                textGO.transform.SetParent(badgeGO.transform, false);
                RectTransform tRect = textGO.GetComponent<RectTransform>();
                tRect.anchorMin = Vector2.zero; tRect.anchorMax = Vector2.one;
                tRect.offsetMin = Vector2.zero; tRect.offsetMax = Vector2.zero;
                TextMeshProUGUI tmp = textGO.GetComponent<TextMeshProUGUI>();
                tmp.text = badgeLabel;
                tmp.fontSize = (isRunPose || isPrepPose || isKickPose || isFollowPose) ? 9.5f : 10f;
                tmp.fontStyle = FontStyles.Bold;
                tmp.color = (isRunPose || isKickPose || isFollowPose) ? Color.white : new Color(0.15f, 0.1f, 0f, 1f);
                tmp.alignment = TextAlignmentOptions.Center;

                // Tooltip on hover
                TooltipTrigger tooltip = poseGO.GetComponent<TooltipTrigger>();
                string desc = !string.IsNullOrEmpty(pose.description) ? pose.description : "Key pose frame";
                tooltip.tooltipText = $"<b>{pose.name} [{pose.stageType}]</b>\nFrame: {pose.frameIndex} (t={pose.timeStamp:F2}s)\n<i>{desc}</i>";

                // Click listener: scrubs directly to pose frame
                int poseFrame = pose.frameIndex;
                Button btn = poseGO.GetComponent<Button>();
                btn.onClick.AddListener(() => {
                    if (replayManager != null)
                    {
                        replayManager.ForceScrub(poseFrame);
                    }
                    else if (timelineSlider != null)
                    {
                        timelineSlider.value = poseFrame;
                    }
                });

                activePoseMarkers.Add(poseGO);
            }

            HighlightActiveTimelineMarker();
        }

        private void ClearStageHighlightsOnTimeline()
        {
            if (timelineSlider == null) return;
            Transform bg = timelineSlider.transform.Find("Background");
            if (bg == null) return;

            Transform trackContainer = bg.Find("Stage_Highlights_Track");
            if (trackContainer == null) return;

            for (int i = trackContainer.childCount - 1; i >= 0; i--)
            {
                GameObject child = trackContainer.GetChild(i).gameObject;
                child.SetActive(false);
                child.transform.SetParent(null, false);
                if (Application.isPlaying) Destroy(child);
                else DestroyImmediate(child);
            }
        }

        private void UpdateStageHighlightsOnTimeline(bool isReview, int minF, int maxF, int range)
        {
            ClearStageHighlightsOnTimeline();

            if (!isReview || range <= 0 || timelineSlider == null) return;
            if (!IsAutoDetectActiveForCurrentMode(out var detection) || detection == null || !detection.success) return;

            Transform bg = timelineSlider.transform.Find("Background");
            if (bg == null) return;

            Transform trackContainer = bg.Find("Stage_Highlights_Track");
            if (trackContainer == null)
            {
                GameObject tcGO = new GameObject("Stage_Highlights_Track", typeof(RectTransform));
                tcGO.transform.SetParent(bg, false);
                RectTransform tcRect = tcGO.GetComponent<RectTransform>();
                tcRect.anchorMin = Vector2.zero;
                tcRect.anchorMax = Vector2.one;
                tcRect.offsetMin = tcRect.offsetMax = Vector2.zero;
                trackContainer = tcGO.transform;
            }

            if (detection.isRunDetected)
            {
                AddReplayStageBlock(trackContainer, "Run-Up", detection.runStartFrame, detection.runEndFrame, minF, maxF, range, MotionStagesPrompt.ColorRun);
            }
            if (detection.isPreparationDetected)
            {
                AddReplayStageBlock(trackContainer, "Preparation", detection.prepStartFrame, detection.prepEndFrame, minF, maxF, range, MotionStagesPrompt.ColorPreparation);
            }
            if (detection.isKickDetected)
            {
                AddReplayStageBlock(trackContainer, "Kick", detection.kickStartFrame, detection.kickEndFrame, minF, maxF, range, MotionStagesPrompt.ColorKick);
            }
            if (detection.isFollowThroughDetected)
            {
                AddReplayStageBlock(trackContainer, "Follow-Through", detection.followStartFrame, detection.followEndFrame, minF, maxF, range, MotionStagesPrompt.ColorFollow);
            }
        }

        private static void AddReplayStageBlock(
            Transform trackContainer,
            string stageName,
            int startFrame,
            int endFrame,
            int minF,
            int maxF,
            int range,
            Color stageColor)
        {
            float startNorm = Mathf.Clamp01((float)(Mathf.Clamp(startFrame, minF, maxF) - minF) / range);
            float endNorm = Mathf.Clamp01((float)(Mathf.Clamp(endFrame, minF, maxF) - minF) / range);
            if (endNorm <= startNorm) endNorm = Mathf.Clamp01(startNorm + 0.015f);

            GameObject blockGO = new GameObject($"StageBlock_{stageName}", typeof(RectTransform), typeof(Image));
            blockGO.transform.SetParent(trackContainer, false);
            RectTransform bRect = blockGO.GetComponent<RectTransform>();
            bRect.anchorMin = new Vector2(startNorm, 0f);
            bRect.anchorMax = new Vector2(endNorm, 1f);
            bRect.offsetMin = bRect.offsetMax = Vector2.zero;

            Image bImg = blockGO.GetComponent<Image>();
            stageColor.a = 0.65f;
            bImg.color = stageColor;
            bImg.raycastTarget = false;
        }

        /// <summary>
        /// Resets the timeline slider, annotation/pose markers, raw toggle, and status readouts for a brand-new coaching session.
        /// </summary>
        public void ResetTimelineForNewSession()
        {
            isUserScrubbing = false;
            currentAnnotationIndex = -1;
            lastKnownAnnotationCount = 0;
            lastKnownPoseCount = 0;
            lastKnownAutoDetectState = false;
            ClearStageHighlightsOnTimeline();

            foreach (var m in activeAnnoMarkers)
            {
                if (m != null)
                {
                    m.SetActive(false);
                    Destroy(m);
                }
            }
            activeAnnoMarkers.Clear();

            foreach (var m in activePoseMarkers)
            {
                if (m != null)
                {
                    m.SetActive(false);
                    Destroy(m);
                }
            }
            activePoseMarkers.Clear();

            if (timelineSlider != null)
            {
                timelineSlider.minValue = 0;
                timelineSlider.maxValue = 1;
                timelineSlider.SetValueWithoutNotify(0);
                timelineSlider.interactable = false;
            }

            if (rawDataToggle != null)
            {
                rawDataToggle.SetIsOnWithoutNotify(false);
            }

            if (annotationTitleText != null)
            {
                annotationTitleText.text = "No Annotations";
            }

            if (frameText != null)
            {
                frameText.text = "Frame: 0";
            }

            UpdateLoadedStatusBar();

            if (helpText != null)
            {
                helpText.text = "New session ready. Press Record (\u25CF) to capture.";
                helpText.color = ModernUITheme.TextSecondary;
            }
        }
    }
}
