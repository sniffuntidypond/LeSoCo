using UnityEngine;
using UnityEditor;
using UnityEngine.UI;
using TMPro;
using LeSoCo.UI;
using UnityEngine.EventSystems;

namespace LeSoCo.EditorScripts
{
    public class ReplayUIBuilder
    {
        [MenuItem("LeSoCo/Build Replay Controller UI", false, 41)]
        public static void BuildReplayUI()
        {
            Canvas canvas = Object.FindFirstObjectByType<Canvas>();
            if (canvas == null)
            {
                GameObject canvasGO = new GameObject("Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
                canvas = canvasGO.GetComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            }

            // Ensure CanvasScaler is responsive
            CanvasScaler canvasScaler = canvas.GetComponent<CanvasScaler>();
            if (canvasScaler == null) canvasScaler = canvas.gameObject.AddComponent<CanvasScaler>();
            canvasScaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            canvasScaler.referenceResolution = new Vector2(1920f, 1080f);
            canvasScaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            canvasScaler.matchWidthOrHeight = 0.5f;

            if (canvas.GetComponent<LeSoCo.UI.DynamicScreenAdapter>() == null)
            {
                canvas.gameObject.AddComponent<LeSoCo.UI.DynamicScreenAdapter>();
            }

            // --- 1. TIMELINE PANEL (Bottom Center) ---
            // Destroy ANY existing Timeline_Collapsible first to prevent duplicate stacking
            for (int i = canvas.transform.childCount - 1; i >= 0; i--)
            {
                Transform c = canvas.transform.GetChild(i);
                if (c.name == "Timeline_Collapsible")
                {
                    Undo.DestroyObjectImmediate(c.gameObject);
                }
            }

            GameObject timelineContainerGO = new GameObject("Timeline_Collapsible", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(ReplayControllerPanel), typeof(DockablePanel));
            timelineContainerGO.transform.SetParent(canvas.transform, false);
            RectTransform tlRect = timelineContainerGO.GetComponent<RectTransform>();
            tlRect.anchorMin = new Vector2(0.5f, 0); // Center anchored!
            tlRect.anchorMax = new Vector2(0.5f, 0);
            tlRect.pivot = new Vector2(0.5f, 0);
            tlRect.anchoredPosition = new Vector2(0, 20); // 20px gap at bottom
            tlRect.sizeDelta = new Vector2(1000f, 250f); 
            timelineContainerGO.GetComponent<Image>().color = LeSoCo.UI.ModernUITheme.PanelBg;

            ReplayControllerPanel controller = timelineContainerGO.GetComponent<ReplayControllerPanel>();
            controller.replayManager = Object.FindFirstObjectByType<ReplayManager>();
            controller.timelinePanel = tlRect;
            
            DockablePanel tldock = timelineContainerGO.GetComponent<DockablePanel>();
            tldock.expandedWidth = 1000f;
            tldock.expandedHeight = 250f;
            tldock.foldedHeight = 75f;
            tldock.panelRect = tlRect;
            tldock.panelID = "Timeline_01";
            tldock.panelTitle = "TIMELINE";
            tldock.allowSnapping = false;
            tldock.ChangeState(LeSoCo.UI.DockState.Floating);

            // Left Resizer
            GameObject leftHandle = new GameObject("Left_Resizer", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(LeSoCo.UI.HorizontalResizer));
            leftHandle.transform.SetParent(timelineContainerGO.transform, false);
            RectTransform lRect = leftHandle.GetComponent<RectTransform>();
            lRect.anchorMin = new Vector2(0, 0); lRect.anchorMax = new Vector2(0, 1);
            lRect.pivot = new Vector2(0, 0.5f);
            lRect.sizeDelta = new Vector2(10, 0); // 10px wide, stretches full height
            lRect.anchoredPosition = Vector2.zero;
            leftHandle.GetComponent<Image>().color = new Color(0,0,0,0); // invisible
            var lResizer = leftHandle.GetComponent<LeSoCo.UI.HorizontalResizer>();
            lResizer.targetRect = tlRect;
            lResizer.isLeftEdge = true;

            // Right Resizer
            GameObject rightHandle = new GameObject("Right_Resizer", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(LeSoCo.UI.HorizontalResizer));
            rightHandle.transform.SetParent(timelineContainerGO.transform, false);
            RectTransform rRect = rightHandle.GetComponent<RectTransform>();
            rRect.anchorMin = new Vector2(1, 0); rRect.anchorMax = new Vector2(1, 1);
            rRect.pivot = new Vector2(1, 0.5f);
            rRect.sizeDelta = new Vector2(10, 0); // 10px wide, stretches full height
            rRect.anchoredPosition = Vector2.zero;
            rightHandle.GetComponent<Image>().color = new Color(0,0,0,0); // invisible
            var rResizer = rightHandle.GetComponent<LeSoCo.UI.HorizontalResizer>();
            rResizer.targetRect = tlRect;
            rResizer.isLeftEdge = false;

            // Header for Timeline (for drag & minimize)
            GameObject tlheaderGO = new GameObject("Top_Header_Bar", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            tlheaderGO.transform.SetParent(timelineContainerGO.transform, false);
            RectTransform tlheaderRect = tlheaderGO.GetComponent<RectTransform>();
            tlheaderRect.anchorMin = new Vector2(0, 1);
            tlheaderRect.anchorMax = new Vector2(1, 1);
            tlheaderRect.pivot = new Vector2(0.5f, 1);
            tlheaderRect.anchoredPosition = Vector2.zero;
            tlheaderRect.sizeDelta = new Vector2(0, 45);
            tlheaderGO.GetComponent<Image>().color = LeSoCo.UI.ModernUITheme.PanelHeader;

            LeSoCo.UI.ModernUITheme.ApplyPanelStyling(timelineContainerGO, timelineContainerGO.GetComponent<Image>(), tlheaderGO);

            // Forward drags
            EventTrigger tltrigger = tlheaderGO.AddComponent<EventTrigger>();
            var tlbeginDrag = new EventTrigger.Entry { eventID = EventTriggerType.BeginDrag };
            tlbeginDrag.callback.AddListener((data) => tldock.OnBeginDrag((PointerEventData)data));
            tltrigger.triggers.Add(tlbeginDrag);
            var tldrag = new EventTrigger.Entry { eventID = EventTriggerType.Drag };
            tldrag.callback.AddListener((data) => tldock.OnDrag((PointerEventData)data));
            tltrigger.triggers.Add(tldrag);
            var tlendDrag = new EventTrigger.Entry { eventID = EventTriggerType.EndDrag };
            tlendDrag.callback.AddListener((data) => tldock.OnEndDrag((PointerEventData)data));
            tltrigger.triggers.Add(tlendDrag);
            
            // Header Icon
            GameObject iconGO = new GameObject("Header_Icon", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            iconGO.transform.SetParent(tlheaderGO.transform, false);
            RectTransform iconRect = iconGO.GetComponent<RectTransform>();
            iconRect.anchorMin = new Vector2(0, 0.5f);
            iconRect.anchorMax = new Vector2(0, 0.5f);
            iconRect.pivot = new Vector2(0, 0.5f);
            iconRect.anchoredPosition = new Vector2(15, 0);
            iconRect.sizeDelta = new Vector2(32, 32);
            
            Sprite tlSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/UI Images/timeline_icon.jpg");
            if (tlSprite == null)
            {
                Texture2D tex = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/UI Images/timeline_icon.jpg");
                if (tex != null)
                    tlSprite = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
            }
            if (tlSprite != null)
            {
                iconGO.GetComponent<Image>().sprite = tlSprite;
                tldock.panelIcon = tlSprite;
            }
            else iconGO.GetComponent<Image>().color = Color.white;

            // Main Timeline Title (Placed beside the timeline logo)
            TextMeshProUGUI titleTMP = CreateText("Header_Title", "TIMELINE", tlheaderGO.transform, Vector2.zero, Vector2.zero, Color.white, 16);
            titleTMP.fontStyle = FontStyles.Bold;
            RectTransform titleRect = titleTMP.GetComponent<RectTransform>();
            titleRect.anchorMin = new Vector2(0, 0.5f);
            titleRect.anchorMax = new Vector2(0, 0.5f);
            titleRect.pivot = new Vector2(0, 0.5f);
            titleRect.anchoredPosition = new Vector2(55, 0);
            titleRect.sizeDelta = new Vector2(120, 32);
            titleTMP.alignment = TextAlignmentOptions.MidlineLeft;
            
            // Loaded Clip Text (Right Aligned)
            TextMeshProUGUI clipTMP = CreateText("Loaded_Clip_Text", "Currently Loaded: None", tlheaderGO.transform, Vector2.zero, Vector2.zero, LeSoCo.UI.ModernUITheme.TextAccentMint, 14);
            clipTMP.fontStyle = FontStyles.Bold;
            RectTransform clipRect = clipTMP.GetComponent<RectTransform>();
            clipRect.anchorMin = new Vector2(0.5f, 0);
            clipRect.anchorMax = new Vector2(1, 1);
            clipRect.offsetMin = new Vector2(0, 0);
            clipRect.offsetMax = new Vector2(-120, 0); // Leave space for Pin & TearOff buttons
            clipTMP.alignment = TextAlignmentOptions.Right;
            
            // Minimize icon text
            GameObject collapseBtnGO = CreateButton("Collapse_Arrow_Btn", "▼", tlheaderGO.transform, Vector2.zero, new Vector2(30, 30), LeSoCo.UI.ModernUITheme.BtnSlateDark);
            RectTransform btnRect = collapseBtnGO.GetComponent<RectTransform>();
            btnRect.anchorMin = new Vector2(1, 0.5f);
            btnRect.anchorMax = new Vector2(1, 0.5f);
            btnRect.pivot = new Vector2(1, 0.5f);
            btnRect.anchoredPosition = new Vector2(-15, 0);

            Button colBtn = collapseBtnGO.GetComponent<Button>();
            colBtn.onClick.AddListener(tldock.ToggleFold);

            // Pin/Unpin Button
            GameObject pinBtnGO = new GameObject("Pin_Btn", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
            pinBtnGO.transform.SetParent(tlheaderGO.transform, false);
            RectTransform pinRect = pinBtnGO.GetComponent<RectTransform>();
            pinRect.anchorMin = new Vector2(1, 0.5f);
            pinRect.anchorMax = new Vector2(1, 0.5f);
            pinRect.pivot = new Vector2(1, 0.5f);
            pinRect.anchoredPosition = new Vector2(-45f, 0); 
            pinRect.sizeDelta = new Vector2(40, 30);
            pinBtnGO.GetComponent<Image>().color = LeSoCo.UI.ModernUITheme.BtnSlateDark;
            
            GameObject pinIconGO = new GameObject("PinGraphic", typeof(RectTransform));
            pinIconGO.transform.SetParent(pinBtnGO.transform, false);
            RectTransform pIconRect = pinIconGO.GetComponent<RectTransform>();
            pIconRect.anchorMin = new Vector2(0.5f, 0.5f); pIconRect.anchorMax = new Vector2(0.5f, 0.5f);
            pIconRect.anchoredPosition = Vector2.zero;
            
            GameObject pinNeedleGO = new GameObject("PinNeedle", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            pinNeedleGO.transform.SetParent(pinIconGO.transform, false);
            RectTransform nRect = pinNeedleGO.GetComponent<RectTransform>();
            nRect.sizeDelta = new Vector2(12, 3);
            nRect.anchoredPosition = new Vector2(2, 0);
            pinNeedleGO.GetComponent<Image>().color = Color.white;
            
            GameObject pinHeadGO = new GameObject("PinHead", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            pinHeadGO.transform.SetParent(pinIconGO.transform, false);
            RectTransform hRect = pinHeadGO.GetComponent<RectTransform>();
            hRect.sizeDelta = new Vector2(8, 8);
            hRect.anchoredPosition = new Vector2(-5, 0);
            pinHeadGO.GetComponent<Image>().sprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd");
            pinHeadGO.GetComponent<Image>().color = Color.red;

            // TearOff Button
            GameObject tearBtnGO = new GameObject("TearOff_Btn", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
            tearBtnGO.transform.SetParent(tlheaderGO.transform, false);
            RectTransform tearRect = tearBtnGO.GetComponent<RectTransform>();
            tearRect.anchorMin = new Vector2(1, 0.5f);
            tearRect.anchorMax = new Vector2(1, 0.5f);
            tearRect.pivot = new Vector2(1, 0.5f);
            tearRect.anchoredPosition = new Vector2(-82.5f, 0); 
            tearRect.sizeDelta = new Vector2(30, 30);
            tearBtnGO.GetComponent<Image>().color = new Color(0, 0, 0, 0);
            
            GameObject basePage = new GameObject("BasePage", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            basePage.transform.SetParent(tearBtnGO.transform, false);
            RectTransform bpRect = basePage.GetComponent<RectTransform>();
            bpRect.anchoredPosition = new Vector2(-3, -3);
            bpRect.sizeDelta = new Vector2(14, 14);
            basePage.GetComponent<Image>().color = new Color(0.7f, 0.7f, 0.7f);
            
            GameObject topPage = new GameObject("TopPage", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            topPage.transform.SetParent(tearBtnGO.transform, false);
            RectTransform tpRect = topPage.GetComponent<RectTransform>();
            tpRect.anchoredPosition = new Vector2(3, 3);
            tpRect.sizeDelta = new Vector2(14, 14);
            topPage.GetComponent<Image>().color = new Color(1f, 0.9f, 0.1f);
            
            GameObject cornerGO = new GameObject("CornerFold", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            cornerGO.transform.SetParent(topPage.transform, false);
            RectTransform crRect = cornerGO.GetComponent<RectTransform>();
            crRect.anchorMin = new Vector2(0, 0); crRect.anchorMax = new Vector2(0, 0);
            crRect.pivot = new Vector2(0, 0);
            crRect.anchoredPosition = Vector2.zero;
            crRect.sizeDelta = new Vector2(6, 6);
            cornerGO.GetComponent<Image>().color = new Color(0.2f, 0.2f, 0.2f);

            tldock.headerContainer = tlheaderGO;

            // Content container
            GameObject contentGO = new GameObject("Content_Container", typeof(RectTransform));
            contentGO.transform.SetParent(timelineContainerGO.transform, false);
            RectTransform contentRect = contentGO.GetComponent<RectTransform>();
            contentRect.anchorMin = Vector2.zero; contentRect.anchorMax = Vector2.one;
            contentRect.offsetMin = new Vector2(0, 30); contentRect.offsetMax = new Vector2(0, -30); // Make room for help line at bottom
            tldock.contentContainer = contentGO;

            // --- 1.2 HELP LINE (Read-Only Message Bar) ---
            GameObject helpLineGO = new GameObject("Help_Line_Bar", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            helpLineGO.transform.SetParent(timelineContainerGO.transform, false);
            RectTransform hlRect = helpLineGO.GetComponent<RectTransform>();
            hlRect.anchorMin = new Vector2(0, 0);
            hlRect.anchorMax = new Vector2(1, 0);
            hlRect.pivot = new Vector2(0.5f, 0);
            hlRect.anchoredPosition = Vector2.zero;
            hlRect.sizeDelta = new Vector2(0, 30);
            helpLineGO.GetComponent<Image>().color = new Color(0.08f, 0.11f, 0.16f, 0.98f); // Sleek slate bar

            TextMeshProUGUI helpTextTMP = CreateText("Help_Text", "Help Line: Ready", helpLineGO.transform, Vector2.zero, Vector2.zero, LeSoCo.UI.ModernUITheme.TextSecondary, 14);
            RectTransform htRect = helpTextTMP.GetComponent<RectTransform>();
            htRect.anchorMin = Vector2.zero; htRect.anchorMax = Vector2.one;
            htRect.offsetMin = new Vector2(20, 0); htRect.offsetMax = new Vector2(-20, 0);
            helpTextTMP.alignment = TextAlignmentOptions.Left;

            // Timeline Slider
            GameObject sliderGO = DefaultControls.CreateSlider(new DefaultControls.Resources());
            sliderGO.name = "Timeline_Slider";
            sliderGO.transform.SetParent(contentGO.transform, false);
            RectTransform sliderRect = sliderGO.GetComponent<RectTransform>();
            sliderRect.anchorMin = new Vector2(0, 0.5f);
            sliderRect.anchorMax = new Vector2(1, 0.5f);
            sliderRect.pivot = new Vector2(0.5f, 0.5f);
            sliderRect.anchoredPosition = new Vector2(0, -30);
            sliderRect.sizeDelta = new Vector2(-40, 20); // 20 margin on each side
            
            controller.timelineSlider = sliderGO.GetComponent<Slider>();
            controller.timelineSlider.wholeNumbers = true;
            controller.frameText = CreateText("Frame_Text", "Frame: 0", sliderGO.transform, new Vector2(0, 35), new Vector2(200, 30), LeSoCo.UI.ModernUITheme.TextAccentCyan, 14);

            Transform bgT = sliderGO.transform.Find("Background");
            if (bgT != null)
            {
                var bgImg = bgT.GetComponent<Image>();
                if (bgImg != null) bgImg.color = LeSoCo.UI.ModernUITheme.TimelineTrackBg;
                LeSoCo.UI.ModernUITheme.ApplyCardOutline(bgT.gameObject, new Color(0.20f, 0.26f, 0.36f, 0.45f));
            }
            Transform fillT = sliderGO.transform.Find("Fill Area/Fill");
            if (fillT != null)
            {
                var fillImg = fillT.GetComponent<Image>();
                if (fillImg != null) fillImg.color = LeSoCo.UI.ModernUITheme.TimelineFill;
            }
            Transform handleT = sliderGO.transform.Find("Handle Slide Area/Handle");
            if (handleT != null)
            {
                var hImg = handleT.GetComponent<Image>();
                if (hImg != null) hImg.color = LeSoCo.UI.ModernUITheme.TimelineHandle;
            }

            // --- 1.5 ANNOTATION NAVIGATION BAR (Above Slider) ---
            GameObject navBarGO = new GameObject("AnnotationNav_Bar", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            navBarGO.transform.SetParent(contentGO.transform, false);
            RectTransform navRect = navBarGO.GetComponent<RectTransform>();
            navRect.anchorMin = new Vector2(0.5f, 1);
            navRect.anchorMax = new Vector2(0.5f, 1);
            navRect.pivot = new Vector2(0.5f, 1);
            navRect.anchoredPosition = new Vector2(0, -30); // Moved up to clear space for markers
            navRect.sizeDelta = new Vector2(300, 30);
            navBarGO.GetComponent<Image>().color = LeSoCo.UI.ModernUITheme.CardBg;
            LeSoCo.UI.ModernUITheme.ApplyCardOutline(navBarGO, LeSoCo.UI.ModernUITheme.CardBorder);

            GameObject prevBtnGO = new GameObject("Prev_Btn", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
            prevBtnGO.transform.SetParent(navBarGO.transform, false);
            prevBtnGO.GetComponent<RectTransform>().anchoredPosition = new Vector2(-130, 0);
            prevBtnGO.GetComponent<RectTransform>().sizeDelta = new Vector2(30, 30);
            prevBtnGO.GetComponent<Image>().color = LeSoCo.UI.ModernUITheme.BtnSlateDark;
            LeSoCo.UI.ModernUITheme.ApplyButtonOutline(prevBtnGO);
            CreateText("Text", "<", prevBtnGO.transform, Vector2.zero, new Vector2(30, 30), LeSoCo.UI.ModernUITheme.TextPrimary, 16);
            controller.prevAnnotationBtn = prevBtnGO.GetComponent<Button>();

            GameObject nextBtnGO = new GameObject("Next_Btn", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
            nextBtnGO.transform.SetParent(navBarGO.transform, false);
            nextBtnGO.GetComponent<RectTransform>().anchoredPosition = new Vector2(130, 0);
            nextBtnGO.GetComponent<RectTransform>().sizeDelta = new Vector2(30, 30);
            nextBtnGO.GetComponent<Image>().color = LeSoCo.UI.ModernUITheme.BtnSlateDark;
            LeSoCo.UI.ModernUITheme.ApplyButtonOutline(nextBtnGO);
            CreateText("Text", ">", nextBtnGO.transform, Vector2.zero, new Vector2(30, 30), LeSoCo.UI.ModernUITheme.TextPrimary, 16);
            controller.nextAnnotationBtn = nextBtnGO.GetComponent<Button>();

            controller.annotationTitleText = CreateText("Annotation_Title", "No Annotations", navBarGO.transform, Vector2.zero, new Vector2(230, 30), LeSoCo.UI.ModernUITheme.TextPrimary, 14);

            // [+ Tag Pose] Button on Timeline Nav Bar
            GameObject tagBtnGO = CreateButton("Tag_Pose_Btn", "[+ Tag Pose]", contentGO.transform, Vector2.zero, new Vector2(105, 30), LeSoCo.UI.ModernUITheme.BtnPause);
            RectTransform tbRect = tagBtnGO.GetComponent<RectTransform>();
            tbRect.anchorMin = new Vector2(0.5f, 1);
            tbRect.anchorMax = new Vector2(0.5f, 1);
            tbRect.pivot = new Vector2(0, 1);
            tbRect.anchoredPosition = new Vector2(165, -30); // Next to nav bar
            tbRect.sizeDelta = new Vector2(105, 30);
            Button tagBtn = tagBtnGO.GetComponent<Button>();
            tagBtn.onClick.AddListener(controller.TagCurrentPose);
            controller.tagPoseBtn = tagBtn;

            // [Play / Pause] Button on Timeline Nav Bar (left of nav bar)
            GameObject playPauseBtnGO = CreateButton("PlayPause_Btn", "▶ PLAY", contentGO.transform, Vector2.zero, new Vector2(95, 30), LeSoCo.UI.ModernUITheme.BtnPlay);
            RectTransform ppbRect = playPauseBtnGO.GetComponent<RectTransform>();
            ppbRect.anchorMin = new Vector2(0.5f, 1);
            ppbRect.anchorMax = new Vector2(0.5f, 1);
            ppbRect.pivot = new Vector2(1, 1);
            ppbRect.anchoredPosition = new Vector2(-165, -30);
            ppbRect.sizeDelta = new Vector2(95, 30);
            Button ppBtn = playPauseBtnGO.GetComponent<Button>();
            ppBtn.onClick.AddListener(controller.TogglePlayPause);
            controller.playPauseButton = ppBtn;
            controller.playPauseText = playPauseBtnGO.GetComponentInChildren<TextMeshProUGUI>();

            controller.SetupAnnotationNavigation();

            // --- 1.6 RAW DATA TOGGLE (Next to Nav Bar) ---
            GameObject rawToggleGO = DefaultControls.CreateToggle(new DefaultControls.Resources());
            rawToggleGO.name = "RawData_Toggle";
            rawToggleGO.transform.SetParent(contentGO.transform, false);
            RectTransform rawRect = rawToggleGO.GetComponent<RectTransform>();
            rawRect.anchorMin = new Vector2(0.5f, 0);
            rawRect.anchorMax = new Vector2(0.5f, 0);
            rawRect.pivot = new Vector2(0, 0.5f);
            rawRect.anchoredPosition = new Vector2(160, 45); // To the right of the nav bar
            rawRect.sizeDelta = new Vector2(100, 20);
            
            Toggle rawToggle = rawToggleGO.GetComponent<Toggle>();
            rawToggle.isOn = false;
            Text toggleText = rawToggleGO.GetComponentInChildren<Text>();
            if (toggleText != null) {
                toggleText.text = "Raw IMU Data";
                toggleText.color = LeSoCo.UI.ModernUITheme.TextPrimary;
            }
            controller.rawDataToggle = rawToggle;

            // --- 2. JVC REMOTE PANEL (Sub-panel of Recording Dashboard) ---
            GameObject jogPanelGO = BuildJVCPanel(canvas, controller);

            Undo.RegisterCreatedObjectUndo(timelineContainerGO, "Build Replay Controller UI");
            Selection.activeGameObject = jogPanelGO;
            Debug.Log("[LeSoCo] Timeline & JVC Replay Remote UI Generated!");
        }

        [MenuItem("LeSoCo/Rebuild JVC Remote (Jog Wheel)", false, 42)]
        public static void BuildJVCRemoteMenu()
        {
            Canvas canvas = Object.FindFirstObjectByType<Canvas>();
            if (canvas == null)
            {
                GameObject canvasGO = new GameObject("Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
                canvas = canvasGO.GetComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            }

            // Ensure CanvasScaler is responsive
            CanvasScaler canvasScaler = canvas.GetComponent<CanvasScaler>();
            if (canvasScaler == null) canvasScaler = canvas.gameObject.AddComponent<CanvasScaler>();
            canvasScaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            canvasScaler.referenceResolution = new Vector2(1920f, 1080f);
            canvasScaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            canvasScaler.matchWidthOrHeight = 0.5f;

            if (canvas.GetComponent<LeSoCo.UI.DynamicScreenAdapter>() == null)
            {
                canvas.gameObject.AddComponent<LeSoCo.UI.DynamicScreenAdapter>();
            }

            ReplayControllerPanel controller = Object.FindFirstObjectByType<ReplayControllerPanel>();
            GameObject jogPanelGO = BuildJVCPanel(canvas, controller);
            if (jogPanelGO != null)
            {
                Selection.activeGameObject = jogPanelGO;
            }
        }

        public static GameObject BuildJVCPanel(Canvas canvas, ReplayControllerPanel controller = null)
        {
            if (controller == null)
            {
                controller = Object.FindFirstObjectByType<ReplayControllerPanel>();
            }

            ReplayManager replayManager = controller != null ? controller.replayManager : Object.FindFirstObjectByType<ReplayManager>();

            // 1. Destroy ANY existing JVC_SubPanel (active or inactive) across the scene to eliminate ghosts
            GameObject[] allObjects = Resources.FindObjectsOfTypeAll<GameObject>();
            foreach (GameObject go in allObjects)
            {
                if (go != null && go.name == "JVC_SubPanel" && !EditorUtility.IsPersistent(go) && go.scene.IsValid())
                {
                    Undo.DestroyObjectImmediate(go);
                }
            }

            // 2. Find parent container
            GameObject recDash = GameObject.Find("RecordingDashboard_AutoBuilt");
            Transform jvcParent = recDash != null ? recDash.transform : canvas.transform;

            // 3. Ensure Sprite is imported properly
            string speedRingPath = "Assets/UI Images/Speed_Arc_Background.png";
            TextureImporter ti = AssetImporter.GetAtPath(speedRingPath) as TextureImporter;
            if (ti != null && (ti.textureType != TextureImporterType.Sprite || ti.spriteImportMode != SpriteImportMode.Single))
            {
                ti.textureType = TextureImporterType.Sprite;
                ti.spriteImportMode = SpriteImportMode.Single;
                ti.alphaIsTransparency = true;
                ti.SaveAndReimport();
            }
            Sprite ringSprite = AssetDatabase.LoadAssetAtPath<Sprite>(speedRingPath);
            if (ringSprite == null)
            {
                Texture2D tex = AssetDatabase.LoadAssetAtPath<Texture2D>(speedRingPath);
                if (tex != null)
                {
                    ringSprite = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
                }
            }

            // 4. Create JVC_SubPanel
            GameObject jogPanelGO = new GameObject("JVC_SubPanel", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(CanvasGroup), typeof(LeSoCo.UI.SubPanelSlider));
            jogPanelGO.transform.SetParent(jvcParent, false);
            jogPanelGO.transform.SetAsFirstSibling();

            RectTransform jRect = jogPanelGO.GetComponent<RectTransform>();
            jRect.anchorMin = new Vector2(1, 1);
            jRect.anchorMax = new Vector2(1, 1);
            jRect.pivot = new Vector2(0, 1);
            jRect.anchoredPosition = new Vector2(0, 0);
            jRect.sizeDelta = new Vector2(600, 480);
            jogPanelGO.GetComponent<Image>().color = LeSoCo.UI.ModernUITheme.PanelBg;

            // Setup Slider
            LeSoCo.UI.SubPanelSlider slider = jogPanelGO.GetComponent<LeSoCo.UI.SubPanelSlider>();
            slider.panelRect = jRect;
            slider.canvasGroup = jogPanelGO.GetComponent<CanvasGroup>();
            slider.hiddenX = -100f;
            slider.visibleX = 0f;
            slider.slideSpeed = 12f;
            slider.IsVisible = true;

            // 5. Connect or create JVC_Slideout_Tag with dynamic cyan outline
            GameObject jvcTag = GameObject.Find("JVC_Slideout_Tag");
            if (jvcTag == null && recDash != null)
            {
                jvcTag = new GameObject("JVC_Slideout_Tag", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
                jvcTag.transform.SetParent(recDash.transform, false);
                RectTransform jvcRect = jvcTag.GetComponent<RectTransform>();
                jvcRect.anchorMin = new Vector2(1, 1);
                jvcRect.anchorMax = new Vector2(1, 1);
                jvcRect.pivot = new Vector2(0, 0.5f);
                jvcRect.anchoredPosition = new Vector2(0, -135);
                jvcRect.sizeDelta = new Vector2(60, 30);
                jvcTag.GetComponent<Image>().color = new Color(0.09f, 0.12f, 0.18f, 0.95f);

                TextMeshProUGUI jvcText = CreateText("Text", "JVC", jvcTag.transform, Vector2.zero, new Vector2(60, 30), Color.white, 14);
                jvcText.alignment = TextAlignmentOptions.Center;
            }

            if (jvcTag != null)
            {
                var tabToggle = jvcTag.GetComponent<LeSoCo.UI.JVCTabToggle>();
                if (tabToggle == null) tabToggle = jvcTag.AddComponent<LeSoCo.UI.JVCTabToggle>();
                tabToggle.slider = slider;

                Outline outline = jvcTag.GetComponent<Outline>();
                if (outline == null) outline = jvcTag.AddComponent<Outline>();
                outline.effectColor = LeSoCo.UI.ModernUITheme.BtnPolishedActive;
                outline.effectDistance = new Vector2(2, -2);
                outline.enabled = true;
                tabToggle.outline = outline;

                Button jvcTagBtnComp = jvcTag.GetComponent<Button>();
                if (jvcTagBtnComp != null)
                {
                    jvcTagBtnComp.onClick.RemoveAllListeners();
                    jvcTagBtnComp.onClick.AddListener(tabToggle.ToggleJVC);
                }
            }

            // 6. Top Header Bar
            GameObject jheaderGO = new GameObject("Top_Header_Bar", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            jheaderGO.transform.SetParent(jogPanelGO.transform, false);
            RectTransform jheaderRect = jheaderGO.GetComponent<RectTransform>();
            jheaderRect.anchorMin = new Vector2(0, 1);
            jheaderRect.anchorMax = new Vector2(1, 1);
            jheaderRect.pivot = new Vector2(0.5f, 1);
            jheaderRect.anchoredPosition = Vector2.zero;
            jheaderRect.sizeDelta = new Vector2(0, 40);
            jheaderGO.GetComponent<Image>().color = LeSoCo.UI.ModernUITheme.PanelHeader;

            LeSoCo.UI.ModernUITheme.ApplyPanelStyling(jogPanelGO, jogPanelGO.GetComponent<Image>(), jheaderGO);

            // Header Icon
            GameObject jIconGO = new GameObject("Header_Icon", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            jIconGO.transform.SetParent(jheaderGO.transform, false);
            RectTransform jIconRect = jIconGO.GetComponent<RectTransform>();
            jIconRect.anchorMin = new Vector2(0, 0.5f);
            jIconRect.anchorMax = new Vector2(0, 0.5f);
            jIconRect.pivot = new Vector2(0, 0.5f);
            jIconRect.anchoredPosition = new Vector2(15, 0);
            jIconRect.sizeDelta = new Vector2(32, 32);

            Sprite playSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/UI Images/icon_playback_1785596784886.jpg");
            if (playSprite == null)
            {
                Texture2D tex = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/UI Images/icon_playback_1785596784886.jpg");
                if (tex != null)
                {
                    playSprite = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
                }
            }
            if (playSprite != null)
            {
                jIconGO.GetComponent<Image>().sprite = playSprite;
            }
            else
            {
                jIconGO.GetComponent<Image>().color = new Color(0.8f, 0.5f, 0.1f);
            }

            TextMeshProUGUI jTitleTMP = CreateText("Header_Title", "Now Play: None", jheaderGO.transform, Vector2.zero, Vector2.zero, LeSoCo.UI.ModernUITheme.TextAccentMint, 16);
            jTitleTMP.fontStyle = FontStyles.Bold;
            RectTransform jTitleRect = jTitleTMP.GetComponent<RectTransform>();
            jTitleRect.anchorMin = new Vector2(0, 0);
            jTitleRect.anchorMax = new Vector2(1, 1);
            jTitleRect.offsetMin = new Vector2(50, 0);
            jTitleRect.offsetMax = new Vector2(-160, 0);
            jTitleTMP.alignment = TextAlignmentOptions.Center;

            // Collapse Button on JVC Header
            GameObject jvcColBtnGO = CreateButton("Collapse_Arrow_Btn", "\u25BC", jheaderGO.transform, Vector2.zero, new Vector2(30, 30), LeSoCo.UI.ModernUITheme.BtnSlateDark);
            RectTransform jvcColRect = jvcColBtnGO.GetComponent<RectTransform>();
            jvcColRect.anchorMin = new Vector2(1, 0.5f);
            jvcColRect.anchorMax = new Vector2(1, 0.5f);
            jvcColRect.pivot = new Vector2(1, 0.5f);
            jvcColRect.anchoredPosition = new Vector2(-10, 0);
            jvcColRect.sizeDelta = new Vector2(30, 30);
            Button jvcColBtn = jvcColBtnGO.GetComponent<Button>();
            jvcColBtn.onClick.AddListener(slider.ToggleFold);

            // [+ Tag Pose] Button on JVC Header
            GameObject jvcTagBtnGO = CreateButton("Tag_Pose_Btn", "[+ Tag Pose]", jheaderGO.transform, Vector2.zero, new Vector2(105, 28), LeSoCo.UI.ModernUITheme.BtnPause);
            RectTransform jtbRect = jvcTagBtnGO.GetComponent<RectTransform>();
            jtbRect.anchorMin = new Vector2(1, 0.5f);
            jtbRect.anchorMax = new Vector2(1, 0.5f);
            jtbRect.pivot = new Vector2(1, 0.5f);
            jtbRect.anchoredPosition = new Vector2(-46, 0);
            jtbRect.sizeDelta = new Vector2(105, 28);
            Button jvcTagBtn = jvcTagBtnGO.GetComponent<Button>();
            if (controller != null)
            {
                jvcTagBtn.onClick.AddListener(controller.TagCurrentPose);
                controller.jvcTagPoseBtn = jvcTagBtn;
            }

            // 7. MAIN CONTENT CONTAINER
            GameObject jcontentGO = new GameObject("Content_Container", typeof(RectTransform));
            jcontentGO.transform.SetParent(jogPanelGO.transform, false);
            RectTransform jcontentRect = jcontentGO.GetComponent<RectTransform>();
            jcontentRect.anchorMin = Vector2.zero;
            jcontentRect.anchorMax = Vector2.one;
            jcontentRect.offsetMin = new Vector2(0, 0);
            jcontentRect.offsetMax = new Vector2(0, -40);
            jcontentGO.AddComponent<RectMask2D>();

            // Shuttle Container
            GameObject shuttleContainerGO = new GameObject("Shuttle_Container", typeof(RectTransform), typeof(CanvasRenderer));
            shuttleContainerGO.transform.SetParent(jcontentGO.transform, false);
            RectTransform scRect = shuttleContainerGO.GetComponent<RectTransform>();
            scRect.anchoredPosition = new Vector2(0, -90);
            scRect.sizeDelta = new Vector2(600, 600);

            // Shuttle Ring Graphic (Speed Dial with notches)
            GameObject speedRingGO = new GameObject("Shuttle_Ring_Graphic", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(SpeedRingDial));
            speedRingGO.transform.SetParent(shuttleContainerGO.transform, false);
            RectTransform ringRect = speedRingGO.GetComponent<RectTransform>();
            ringRect.anchoredPosition = Vector2.zero;
            ringRect.sizeDelta = new Vector2(600, 600);

            Image ringImg = speedRingGO.GetComponent<Image>();
            if (ringSprite != null)
            {
                ringImg.sprite = ringSprite;
                ringImg.color = Color.white;
            }
            else
            {
                ringImg.color = new Color(0.3f, 0.3f, 0.3f);
            }

            SpeedRingDial dial = speedRingGO.GetComponent<SpeedRingDial>();
            dial.replayManager = replayManager;
            dial.speedLabel = CreateText("Speed_Text", "PAUSE", shuttleContainerGO.transform, new Vector2(0, -320), new Vector2(150, 40), Color.cyan, 24);

            // Pointer Needle
            GameObject speedPointerGO = new GameObject("ShuttlePointer", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            speedPointerGO.transform.SetParent(speedRingGO.transform, false);
            RectTransform ptrRect = speedPointerGO.GetComponent<RectTransform>();
            ptrRect.anchoredPosition = Vector2.zero;
            ptrRect.pivot = new Vector2(0.5f, 0f);
            ptrRect.sizeDelta = new Vector2(25, 260);
            speedPointerGO.GetComponent<Image>().color = new Color(1f, 0.2f, 0.2f, 0.45f);
            dial.dialHandle = ptrRect;

            // Needle Arrow Head
            float stemWidth = 25f;
            float stemLength = 260f;
            float triWidth = stemWidth * 1.3f;
            float triHeight = 50f;

            GameObject arrowHeadGO = new GameObject("ArrowHead_Container", typeof(RectTransform), typeof(CanvasRenderer), typeof(UnityEngine.UI.Image), typeof(UnityEngine.UI.Mask));
            arrowHeadGO.transform.SetParent(speedPointerGO.transform, false);
            arrowHeadGO.GetComponent<UnityEngine.UI.Mask>().showMaskGraphic = false;
            RectTransform ahRect = arrowHeadGO.GetComponent<RectTransform>();
            ahRect.pivot = new Vector2(0.5f, 0f);
            ahRect.anchorMin = new Vector2(0.5f, 0f);
            ahRect.anchorMax = new Vector2(0.5f, 0f);
            ahRect.anchoredPosition = new Vector2(0, stemLength);
            ahRect.sizeDelta = new Vector2(triWidth, triWidth / 2f);
            ahRect.localScale = new Vector3(1f, triHeight / (triWidth / 2f), 1f);

            GameObject diamondGO = new GameObject("Diamond", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            diamondGO.transform.SetParent(arrowHeadGO.transform, false);
            RectTransform dRect = diamondGO.GetComponent<RectTransform>();
            dRect.pivot = new Vector2(0.5f, 0.5f);
            dRect.anchorMin = new Vector2(0.5f, 0f);
            dRect.anchorMax = new Vector2(0.5f, 0f);
            dRect.anchoredPosition = new Vector2(0, 0);
            float squareSize = triWidth / Mathf.Sqrt(2f);
            dRect.sizeDelta = new Vector2(squareSize, squareSize);
            dRect.localRotation = Quaternion.Euler(0, 0, 45);
            diamondGO.GetComponent<Image>().color = new Color(1f, 0.2f, 0.2f, 0.45f);

            // Inner Jog Wheel
            GameObject jogWheelGO = new GameObject("Jog_Wheel", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(JogWheelDial));
            jogWheelGO.transform.SetParent(shuttleContainerGO.transform, false);
            RectTransform jogRect = jogWheelGO.GetComponent<RectTransform>();
            jogRect.anchoredPosition = Vector2.zero;
            jogRect.sizeDelta = new Vector2(420, 420);
            jogWheelGO.GetComponent<Image>().color = new Color(0, 0, 0, 0);

            // Jog Visual (dark round knob)
            GameObject jogVisualGO = new GameObject("Jog_Visual", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            jogVisualGO.transform.SetParent(jogWheelGO.transform, false);
            RectTransform jvRect = jogVisualGO.GetComponent<RectTransform>();
            jvRect.anchoredPosition = Vector2.zero;
            jvRect.sizeDelta = new Vector2(370, 370);

            Sprite knobSprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd");
            jogVisualGO.GetComponent<Image>().sprite = knobSprite;
            jogVisualGO.GetComponent<Image>().color = new Color(0.12f, 0.12f, 0.12f);

            JogWheelDial jogDial = jogWheelGO.GetComponent<JogWheelDial>();
            jogDial.replayManager = replayManager;
            jogDial.dialHandle = jogRect;

            // Finger Dimple
            GameObject dimpleGO = new GameObject("Dimple", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            dimpleGO.transform.SetParent(jogWheelGO.transform, false);
            RectTransform dimpleRect = dimpleGO.GetComponent<RectTransform>();
            dimpleRect.anchoredPosition = new Vector2(0, 120);
            dimpleRect.sizeDelta = new Vector2(90, 90);
            dimpleGO.GetComponent<Image>().sprite = knobSprite;
            dimpleGO.GetComponent<Image>().color = new Color(0.4f, 0.4f, 0.4f);

            Undo.RegisterCreatedObjectUndo(jogPanelGO, "Build JVC Jog Wheel Remote");
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(jogPanelGO.scene);
            Debug.Log("[LeSoCo] JVC Jog Wheel Remote Rebuilt successfully!");

            return jogPanelGO;
        }

        private static TextMeshProUGUI CreateText(string name, string text, Transform parent, Vector2 pos, Vector2 size, Color color, int fontSize = 16, TextAlignmentOptions alignment = TextAlignmentOptions.Center)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            RectTransform rect = go.GetComponent<RectTransform>();
            rect.anchoredPosition = pos;
            rect.sizeDelta = size;
            TextMeshProUGUI tmp = go.GetComponent<TextMeshProUGUI>();
            tmp.text = text;
            tmp.fontSize = fontSize;
            tmp.color = color;
            tmp.alignment = alignment;
            return tmp;
        }

        private static GameObject CreateButton(string name, string text, Transform parent, Vector2 pos, Vector2 size, Color color)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            RectTransform rect = go.GetComponent<RectTransform>();
            rect.anchoredPosition = pos;
            rect.sizeDelta = size;
            go.GetComponent<Image>().color = color;
            LeSoCo.UI.ModernUITheme.ApplyButtonOutline(go);
            if (!string.IsNullOrEmpty(text))
            {
                CreateText("Text", text, go.transform, Vector2.zero, size, Color.white, 16);
            }
            return go;
        }
    }
}
