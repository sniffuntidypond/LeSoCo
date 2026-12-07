using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using LeSoCo.Serialization;
using LeSoCo.UI;
using LeSoCo.PoseAssess;

namespace LeSoCo.SplitScreen
{
    /// <summary>
    /// Dedicated DaVinci Resolve-style read-only timeline bar for one Split Screen viewport
    /// (Trainee or Coach). Displays a time ruler, segmented filmstrip track, clip title badge,
    /// 4-stage biomechanical highlights, and a synchronized red playhead without trim handles.
    /// </summary>
    public class SplitScreenTimelineBar : MonoBehaviour
    {
        public const int ThumbnailCount = 14;
        private const float RulerHeight = 20f;

        [SerializeField] private bool isCoach;
        [SerializeField] private Slider slider;
        [SerializeField] private RectTransform playheadLine;
        [SerializeField] private RectTransform playheadCursor;
        [SerializeField] private RectTransform stageHighlightsTrack;
        [SerializeField] private TextMeshProUGUI clipTitleText;
        [SerializeField] private List<TextMeshProUGUI> rulerTickTexts = new List<TextMeshProUGUI>();
        [SerializeField] private List<RawImage> filmstripImages = new List<RawImage>();

        private readonly List<Texture2D> ownedThumbnailTextures = new List<Texture2D>();
        private Action<int> onFrameScrubbed;
        private int totalFrameCount = 0;

        public bool IsCoach => isCoach;
        public Slider SliderComponent => slider;
        public IReadOnlyList<RawImage> FilmstripSlots => filmstripImages;
        public int TotalFrameCount => totalFrameCount;

        public static SplitScreenTimelineBar Create(
            string name,
            Transform parent,
            bool isCoachSide,
            Action<int> onScrubbed)
        {
            GameObject rootGO = new GameObject(name, typeof(RectTransform));
            rootGO.transform.SetParent(parent, false);

            var bar = rootGO.AddComponent<SplitScreenTimelineBar>();
            bar.isCoach = isCoachSide;
            bar.onFrameScrubbed = onScrubbed;
            bar.BuildHierarchy();
            return bar;
        }

        public void BindScrubCallback(Action<int> onScrubbed)
        {
            onFrameScrubbed = onScrubbed;
            if (slider != null)
            {
                slider.onValueChanged.RemoveAllListeners();
                slider.onValueChanged.AddListener(HandleSliderValueChanged);
            }
        }

        private void BuildHierarchy()
        {
            RectTransform rootRect = GetComponent<RectTransform>();
            rootRect.anchorMin = Vector2.zero;
            rootRect.anchorMax = Vector2.one;
            rootRect.offsetMin = Vector2.zero;
            rootRect.offsetMax = Vector2.zero;

            Color accentColor = isCoach ? ModernUITheme.TextAccentGold : ModernUITheme.TextAccentCyan;

            // 1. Top Ruler Bar (0.0s .. 4.0s default or clip duration)
            GameObject rulerGO = new GameObject("Timeline_Ruler", typeof(RectTransform), typeof(Image));
            rulerGO.transform.SetParent(transform, false);
            RectTransform rulerRect = rulerGO.GetComponent<RectTransform>();
            rulerRect.anchorMin = new Vector2(0f, 1f);
            rulerRect.anchorMax = new Vector2(1f, 1f);
            rulerRect.pivot = new Vector2(0.5f, 1f);
            rulerRect.anchoredPosition = Vector2.zero;
            rulerRect.sizeDelta = new Vector2(0f, RulerHeight);
            Image rulerImg = rulerGO.GetComponent<Image>();
            rulerImg.color = ModernUITheme.ResolveDarkest;
            rulerImg.raycastTarget = false;
            ModernUITheme.ApplyCardOutline(rulerGO, ModernUITheme.ResolveBorder);

            rulerTickTexts.Clear();
            string[] defaultTicks = { "0.0s", "1.0s", "2.0s", "3.0s", "4.0s" };
            for (int i = 0; i < defaultTicks.Length; i++)
            {
                float tNorm = (float)i / (defaultTicks.Length - 1);
                var tmp = CreateTMP("Tick_" + i, defaultTicks[i], rulerGO.transform, 10f, FontStyles.Normal, ModernUITheme.TextMuted);
                RectTransform tkr = tmp.GetComponent<RectTransform>();
                tkr.anchorMin = new Vector2(tNorm, 0f);
                tkr.anchorMax = new Vector2(tNorm, 1f);
                tkr.pivot = new Vector2(i == 0 ? 0f : (i == defaultTicks.Length - 1 ? 1f : 0.5f), 0.5f);
                tkr.sizeDelta = new Vector2(54f, 0f);
                tkr.anchoredPosition = new Vector2(i == 0 ? 6f : (i == defaultTicks.Length - 1 ? -6f : 0f), 0f);
                tmp.alignment = i == 0
                    ? TextAlignmentOptions.MidlineLeft
                    : (i == defaultTicks.Length - 1 ? TextAlignmentOptions.MidlineRight : TextAlignmentOptions.Center);
                rulerTickTexts.Add(tmp);
            }

            // 2. Track Lane Container
            GameObject lanesGO = new GameObject("Lanes_Container", typeof(RectTransform), typeof(Image));
            lanesGO.transform.SetParent(transform, false);
            RectTransform lanesRect = lanesGO.GetComponent<RectTransform>();
            lanesRect.anchorMin = Vector2.zero;
            lanesRect.anchorMax = Vector2.one;
            lanesRect.offsetMin = Vector2.zero;
            lanesRect.offsetMax = new Vector2(0f, -RulerHeight);
            Image lanesImg = lanesGO.GetComponent<Image>();
            lanesImg.color = ModernUITheme.ResolveDarkest;
            lanesImg.raycastTarget = false;

            GameObject laneV1 = new GameObject("Lane_V1", typeof(RectTransform), typeof(Image));
            laneV1.transform.SetParent(lanesGO.transform, false);
            RectTransform lv1 = laneV1.GetComponent<RectTransform>();
            lv1.anchorMin = Vector2.zero;
            lv1.anchorMax = Vector2.one;
            lv1.offsetMin = Vector2.zero;
            lv1.offsetMax = Vector2.zero;
            Image laneImg = laneV1.GetComponent<Image>();
            laneImg.color = new Color(0.12f, 0.14f, 0.18f, 1f);
            laneImg.raycastTarget = false;
            ModernUITheme.ApplyCardOutline(laneV1, ModernUITheme.ResolveBorderSubtle);

            GameObject blockV1 = new GameObject("Block_Track_V1", typeof(RectTransform), typeof(Image), typeof(RectMask2D));
            blockV1.transform.SetParent(laneV1.transform, false);
            RectTransform bv1 = blockV1.GetComponent<RectTransform>();
            bv1.anchorMin = new Vector2(0f, 0.08f);
            bv1.anchorMax = new Vector2(1f, 0.92f);
            bv1.offsetMin = Vector2.zero;
            bv1.offsetMax = Vector2.zero;
            Image blockImg = blockV1.GetComponent<Image>();
            blockImg.color = ModernUITheme.ResolveBlueTrack;
            blockImg.raycastTarget = false;

            // Segmented filmstrip slots (matching DaVinci-style timeline look)
            GameObject stripGO = new GameObject("Filmstrip_Strip", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            stripGO.transform.SetParent(blockV1.transform, false);
            RectTransform stripRect = stripGO.GetComponent<RectTransform>();
            stripRect.anchorMin = Vector2.zero;
            stripRect.anchorMax = Vector2.one;
            stripRect.offsetMin = Vector2.zero;
            stripRect.offsetMax = Vector2.zero;

            HorizontalLayoutGroup stripHlg = stripGO.GetComponent<HorizontalLayoutGroup>();
            stripHlg.childForceExpandWidth = true;
            stripHlg.childForceExpandHeight = true;
            stripHlg.childControlWidth = true;
            stripHlg.childControlHeight = true;
            stripHlg.spacing = 1.5f;

            filmstripImages.Clear();
            for (int i = 0; i < ThumbnailCount; i++)
            {
                GameObject thumbGO = new GameObject($"Thumb_{i}", typeof(RectTransform), typeof(RawImage), typeof(LayoutElement));
                thumbGO.transform.SetParent(stripGO.transform, false);
                LayoutElement le = thumbGO.GetComponent<LayoutElement>();
                le.flexibleWidth = 1f;
                le.flexibleHeight = 1f;

                RawImage rImg = thumbGO.GetComponent<RawImage>();
                rImg.color = new Color(0.12f, 0.16f, 0.22f, 0.6f);
                rImg.raycastTarget = false;
                filmstripImages.Add(rImg);
            }

            // Stage highlights overlay container
            GameObject stageTrackGO = new GameObject("Stage_Highlights_Track", typeof(RectTransform));
            stageTrackGO.transform.SetParent(blockV1.transform, false);
            stageHighlightsTrack = stageTrackGO.GetComponent<RectTransform>();
            stageHighlightsTrack.anchorMin = Vector2.zero;
            stageHighlightsTrack.anchorMax = Vector2.one;
            stageHighlightsTrack.offsetMin = Vector2.zero;
            stageHighlightsTrack.offsetMax = Vector2.zero;

            // Clip Title Badge over filmstrip
            GameObject badgeGO = new GameObject("Badge_Title", typeof(RectTransform), typeof(Image));
            badgeGO.transform.SetParent(blockV1.transform, false);
            RectTransform badgeRect = badgeGO.GetComponent<RectTransform>();
            badgeRect.anchorMin = new Vector2(0f, 0.5f);
            badgeRect.anchorMax = new Vector2(0f, 0.5f);
            badgeRect.pivot = new Vector2(0f, 0.5f);
            badgeRect.anchoredPosition = new Vector2(8f, 0f);
            badgeRect.sizeDelta = new Vector2(220f, 22f);
            Image badgeImg = badgeGO.GetComponent<Image>();
            badgeImg.color = new Color(0.08f, 0.09f, 0.12f, 0.85f);
            badgeImg.raycastTarget = false;
            Color badgeOutline = new Color(accentColor.r, accentColor.g, accentColor.b, 0.65f);
            ModernUITheme.ApplyCardOutline(badgeGO, badgeOutline);

            clipTitleText = CreateTMP("Text_ClipTitle", "No clip loaded", badgeGO.transform, 10.5f, FontStyles.Bold, Color.white);
            RectTransform titleRect = clipTitleText.GetComponent<RectTransform>();
            titleRect.anchorMin = Vector2.zero;
            titleRect.anchorMax = Vector2.one;
            titleRect.offsetMin = new Vector2(8f, 0f);
            titleRect.offsetMax = new Vector2(-8f, 0f);
            clipTitleText.alignment = TextAlignmentOptions.MidlineLeft;
            clipTitleText.overflowMode = TextOverflowModes.Ellipsis;
            clipTitleText.enableWordWrapping = false;

            // 3. Full-Area Scrubbing Slider (no trim markers or handles)
            GameObject sliderGO = new GameObject("Slider_Timeline", typeof(RectTransform), typeof(Slider), typeof(Image));
            sliderGO.transform.SetParent(transform, false);
            RectTransform sRect = sliderGO.GetComponent<RectTransform>();
            sRect.anchorMin = Vector2.zero;
            sRect.anchorMax = Vector2.one;
            sRect.offsetMin = Vector2.zero;
            sRect.offsetMax = Vector2.zero;

            Image sliderBg = sliderGO.GetComponent<Image>();
            sliderBg.color = Color.clear;
            sliderBg.raycastTarget = true;

            slider = sliderGO.GetComponent<Slider>();
            slider.direction = Slider.Direction.LeftToRight;
            slider.minValue = 0f;
            slider.maxValue = 0f;
            slider.value = 0f;
            slider.interactable = false;
            var nav = slider.navigation;
            nav.mode = Navigation.Mode.None;
            slider.navigation = nav;

            GameObject handleAreaGO = new GameObject("Handle Slide Area", typeof(RectTransform));
            handleAreaGO.transform.SetParent(sliderGO.transform, false);
            RectTransform haRect = handleAreaGO.GetComponent<RectTransform>();
            haRect.anchorMin = Vector2.zero;
            haRect.anchorMax = Vector2.one;
            haRect.offsetMin = Vector2.zero;
            haRect.offsetMax = Vector2.zero;

            GameObject handleGO = new GameObject("Handle", typeof(RectTransform), typeof(Image));
            handleGO.transform.SetParent(handleAreaGO.transform, false);
            RectTransform hRect = handleGO.GetComponent<RectTransform>();
            hRect.sizeDelta = new Vector2(1f, 1f);
            Image hImg = handleGO.GetComponent<Image>();
            hImg.color = Color.clear;
            hImg.raycastTarget = false;

            slider.targetGraphic = hImg;
            slider.handleRect = hRect;
            slider.onValueChanged.AddListener(HandleSliderValueChanged);

            TooltipTrigger.SetTooltip(sliderGO, isCoach
                ? "<b>Coach Timeline Bar</b>\nClick or drag to scrub Coach benchmark frames (read-only view; trimming disabled)."
                : "<b>Trainee Timeline Bar</b>\nClick or drag to scrub Trainee attempt frames (read-only view; trimming disabled).");

            // 4. DaVinci Red Playhead Line & Cursor Cap
            GameObject playheadGO = new GameObject("Line_Playhead", typeof(RectTransform), typeof(Image));
            playheadGO.transform.SetParent(transform, false);
            playheadLine = playheadGO.GetComponent<RectTransform>();
            playheadLine.anchorMin = new Vector2(0f, 0f);
            playheadLine.anchorMax = new Vector2(0f, 1f);
            playheadLine.pivot = new Vector2(0.5f, 0.5f);
            playheadLine.sizeDelta = new Vector2(2f, 0f);
            playheadLine.anchoredPosition = Vector2.zero;
            Image lineImg = playheadGO.GetComponent<Image>();
            lineImg.color = ModernUITheme.ResolveRedPlayhead;
            lineImg.raycastTarget = false;

            GameObject cursorGO = new GameObject("Cursor_Playhead", typeof(RectTransform), typeof(Image));
            cursorGO.transform.SetParent(transform, false);
            playheadCursor = cursorGO.GetComponent<RectTransform>();
            playheadCursor.anchorMin = new Vector2(0f, 1f);
            playheadCursor.anchorMax = new Vector2(0f, 1f);
            playheadCursor.pivot = new Vector2(0.5f, 1f);
            playheadCursor.sizeDelta = new Vector2(12f, 16f);
            playheadCursor.anchoredPosition = Vector2.zero;
            Image cursorImg = cursorGO.GetComponent<Image>();
            cursorImg.color = ModernUITheme.ResolveRedPlayhead;
            cursorImg.raycastTarget = false;
            ModernUITheme.ApplyCardOutline(cursorGO, new Color(0f, 0f, 0f, 0.6f));
        }

        private void HandleSliderValueChanged(float value)
        {
            if (totalFrameCount <= 0) return;
            onFrameScrubbed?.Invoke(Mathf.RoundToInt(value));
        }

        public void SetClipInfo(LeSoCoClip clip, IReadOnlyList<KinematicRingBuffer.FrameData> frames)
        {
            int count = frames != null ? frames.Count : 0;
            totalFrameCount = count;

            float fps = (clip != null && clip.metadata != null && clip.metadata.fps > 0f) ? clip.metadata.fps : 60f;
            float durationSecs = count > 1 ? (float)(count - 1) / fps : 4.0f;

            // Update ruler ticks
            for (int i = 0; i < rulerTickTexts.Count; i++)
            {
                if (rulerTickTexts[i] == null) continue;
                float frac = rulerTickTexts.Count > 1 ? (float)i / (rulerTickTexts.Count - 1) : 0f;
                rulerTickTexts[i].text = $"{(durationSecs * frac):F1}s";
            }

            // Update badge title
            string rolePrefix = isCoach ? "<color=#FBBF24>COACH</color>" : "<color=#38BDF8>TRAINEE</color>";
            if (clipTitleText != null)
            {
                if (count <= 0)
                {
                    clipTitleText.text = $"{rolePrefix} · No clip loaded";
                }
                else
                {
                    string rawTitle = clip != null && clip.metadata != null && !string.IsNullOrEmpty(clip.metadata.title)
                        ? clip.metadata.title
                        : (isCoach ? "Coach Motion" : "Trainee Motion");
                    clipTitleText.text = $"{rolePrefix} · {rawTitle} ({count}f)";
                }
            }

            if (slider != null)
            {
                slider.minValue = 0f;
                slider.maxValue = Mathf.Max(0, count - 1);
                slider.interactable = count > 0;
            }
        }

        public void SetPlayheadFrame(int frameIndex)
        {
            int clamped = totalFrameCount > 0 ? Mathf.Clamp(frameIndex, 0, totalFrameCount - 1) : 0;
            if (slider != null && !Mathf.Approximately(slider.value, clamped))
            {
                slider.SetValueWithoutNotify(clamped);
            }

            float normPos = (totalFrameCount > 1) ? Mathf.Clamp01((float)clamped / (totalFrameCount - 1)) : 0f;
            if (playheadLine != null)
            {
                playheadLine.anchorMin = new Vector2(normPos, 0f);
                playheadLine.anchorMax = new Vector2(normPos, 1f);
                playheadLine.anchoredPosition = Vector2.zero;
            }
            if (playheadCursor != null)
            {
                playheadCursor.anchorMin = new Vector2(normPos, 1f);
                playheadCursor.anchorMax = new Vector2(normPos, 1f);
                playheadCursor.anchoredPosition = Vector2.zero;
            }
        }

        public void SetStageHighlights(KickStageDetectionResult detection, int frameCount)
        {
            ClearStageHighlights();
            if (stageHighlightsTrack == null || detection == null || !detection.success || frameCount <= 1)
            {
                return;
            }

            int maxF = frameCount - 1;
            if (detection.isRunDetected)
            {
                AddStageBlock("Run-Up", "RUN", detection.runStartFrame, detection.runEndFrame, maxF, MotionStagesPrompt.ColorRun, Color.white);
            }
            if (detection.isPreparationDetected)
            {
                AddStageBlock("Preparation", "PREP", detection.prepStartFrame, detection.prepEndFrame, maxF, MotionStagesPrompt.ColorPreparation, new Color(0.14f, 0.10f, 0.02f, 1f));
            }
            if (detection.isKickDetected)
            {
                AddStageBlock("Kick", "KICK", detection.kickStartFrame, detection.kickEndFrame, maxF, MotionStagesPrompt.ColorKick, Color.white);
            }
            if (detection.isFollowThroughDetected)
            {
                AddStageBlock("Follow-Through", "FOLLOW", detection.followStartFrame, detection.followEndFrame, maxF, MotionStagesPrompt.ColorFollow, Color.white);
            }
        }

        private void AddStageBlock(string stageName, string shortLabel, int startFrame, int endFrame, int maxF, Color stageColor, Color labelColor)
        {
            float startNorm = Mathf.Clamp01((float)Mathf.Clamp(startFrame, 0, maxF) / maxF);
            float endNorm = Mathf.Clamp01((float)Mathf.Clamp(endFrame, 0, maxF) / maxF);
            if (endNorm <= startNorm) endNorm = Mathf.Clamp01(startNorm + 0.015f);

            GameObject blockGO = new GameObject($"StageBlock_{stageName}", typeof(RectTransform), typeof(Image));
            blockGO.transform.SetParent(stageHighlightsTrack, false);
            RectTransform bRect = blockGO.GetComponent<RectTransform>();
            bRect.anchorMin = new Vector2(startNorm, 0f);
            bRect.anchorMax = new Vector2(endNorm, 1f);
            bRect.offsetMin = Vector2.zero;
            bRect.offsetMax = Vector2.zero;

            Image img = blockGO.GetComponent<Image>();
            Color fillColor = stageColor;
            fillColor.a = 0.48f;
            img.color = fillColor;
            img.raycastTarget = false;

            GameObject topBarGO = new GameObject("TopAccentBar", typeof(RectTransform), typeof(Image));
            topBarGO.transform.SetParent(blockGO.transform, false);
            RectTransform topRect = topBarGO.GetComponent<RectTransform>();
            topRect.anchorMin = new Vector2(0f, 1f);
            topRect.anchorMax = new Vector2(1f, 1f);
            topRect.pivot = new Vector2(0.5f, 1f);
            topRect.anchoredPosition = Vector2.zero;
            topRect.sizeDelta = new Vector2(0f, 3f);
            Image topImg = topBarGO.GetComponent<Image>();
            Color accentColor = stageColor;
            accentColor.a = 0.96f;
            topImg.color = accentColor;
            topImg.raycastTarget = false;

            var lblTmp = CreateTMP("StageLabel", shortLabel, blockGO.transform, 9.5f, FontStyles.Bold, labelColor);
            RectTransform lblRect = lblTmp.GetComponent<RectTransform>();
            lblRect.anchorMin = Vector2.zero;
            lblRect.anchorMax = Vector2.one;
            lblRect.offsetMin = new Vector2(4f, 2f);
            lblRect.offsetMax = new Vector2(-4f, -3f);
            lblTmp.alignment = TextAlignmentOptions.TopRight;
            lblTmp.enableWordWrapping = false;
            lblTmp.overflowMode = TextOverflowModes.Truncate;
        }

        public void ClearStageHighlights()
        {
            if (stageHighlightsTrack == null) return;
            for (int i = stageHighlightsTrack.childCount - 1; i >= 0; i--)
            {
                GameObject child = stageHighlightsTrack.GetChild(i).gameObject;
                child.SetActive(false);
                child.transform.SetParent(null, false);
                if (Application.isPlaying) Destroy(child);
                else DestroyImmediate(child);
            }
        }

        public void ClearThumbnails()
        {
            for (int i = 0; i < ownedThumbnailTextures.Count; i++)
            {
                if (ownedThumbnailTextures[i] != null)
                {
                    if (Application.isPlaying) Destroy(ownedThumbnailTextures[i]);
                    else DestroyImmediate(ownedThumbnailTextures[i]);
                }
            }
            ownedThumbnailTextures.Clear();

            for (int i = 0; i < filmstripImages.Count; i++)
            {
                if (filmstripImages[i] != null)
                {
                    filmstripImages[i].texture = null;
                    filmstripImages[i].color = new Color(0.12f, 0.16f, 0.22f, 0.6f);
                }
            }
        }

        public void RegisterOwnedThumbnail(int slotIndex, Texture2D tex)
        {
            if (tex != null)
            {
                ownedThumbnailTextures.Add(tex);
            }
            if (slotIndex >= 0 && slotIndex < filmstripImages.Count && filmstripImages[slotIndex] != null)
            {
                filmstripImages[slotIndex].texture = tex;
                filmstripImages[slotIndex].color = tex != null ? Color.white : new Color(0.12f, 0.16f, 0.22f, 0.6f);
            }
        }

        public void ResetToEmpty()
        {
            ClearStageHighlights();
            ClearThumbnails();
            SetClipInfo(null, null);
            SetPlayheadFrame(0);
        }

        private void OnDestroy()
        {
            ClearThumbnails();
        }

        private static TextMeshProUGUI CreateTMP(
            string name,
            string text,
            Transform parent,
            float fontSize,
            FontStyles style,
            Color color)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            TextMeshProUGUI tmp = go.GetComponent<TextMeshProUGUI>();
            TMP_FontAsset font = Resources.Load<TMP_FontAsset>("Fonts & Materials/LiberationSans SDF");
            if (font != null) tmp.font = font;
            tmp.text = text;
            tmp.fontSize = fontSize;
            tmp.fontStyle = style;
            tmp.color = color;
            tmp.raycastTarget = false;
            return tmp;
        }
    }
}
