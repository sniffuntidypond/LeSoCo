using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using UnityEditor;
using TMPro;

namespace LeSoCo.EditorScripts
{
    public class RecordingDashboardBuilder
    {
        public static void BuildDashboard()
        {
            Canvas canvas = Object.FindFirstObjectByType<Canvas>();
            if (canvas == null) return;

            GameObject wmGO = GameObject.Find("WorkspaceManager");
            if (wmGO == null)
            {
                wmGO = new GameObject("WorkspaceManager");
                wmGO.transform.SetParent(canvas.transform, false);
            }
            LeSoCo.UI.RecordingDashboardPanel dashboard = wmGO.GetComponent<LeSoCo.UI.RecordingDashboardPanel>();
            if (dashboard == null) dashboard = wmGO.AddComponent<LeSoCo.UI.RecordingDashboardPanel>();

            // 1. DOCKABLE PANEL SETUP
            GameObject panelGO = new GameObject("RecordingDashboard_AutoBuilt", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(LeSoCo.UI.DockablePanel));
            dashboard.dashboardPanelRoot = panelGO;
            panelGO.transform.SetParent(canvas.transform, false);
            RectTransform panelRect = panelGO.GetComponent<RectTransform>();
            panelRect.anchorMin = new Vector2(0, 1);
            panelRect.anchorMax = new Vector2(0, 1);
            panelRect.pivot = new Vector2(0, 1);
            panelRect.sizeDelta = new Vector2(400, 480); 
            panelGO.GetComponent<Image>().color = LeSoCo.UI.ModernUITheme.PanelBg;

            LeSoCo.UI.DockablePanel dockable = panelGO.GetComponent<LeSoCo.UI.DockablePanel>();
            dockable.panelRect = panelRect; dockable.expandedHeight = 480f;
            dockable.panelID = "RecordingDashboard";
            LayoutElement le = dockable.gameObject.AddComponent<LayoutElement>();
            le.preferredHeight = dockable.expandedHeight;
            le.minHeight = 40;

            // Header Bar
            GameObject headerGO = new GameObject("Top_Header_Bar", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            headerGO.transform.SetParent(panelGO.transform, false);
            RectTransform headerRect = headerGO.GetComponent<RectTransform>();
            headerRect.anchorMin = new Vector2(0, 1);
            headerRect.anchorMax = new Vector2(1, 1);
            headerRect.pivot = new Vector2(0.5f, 1);
            headerRect.anchoredPosition = Vector2.zero;
            headerRect.sizeDelta = new Vector2(0, 45); // Thicker Header
            headerGO.GetComponent<Image>().color = LeSoCo.UI.ModernUITheme.PanelHeader;

            LeSoCo.UI.ModernUITheme.ApplyPanelStyling(panelGO, panelGO.GetComponent<Image>(), headerGO);

            // Drag Triggers
            EventTrigger trigger = headerGO.AddComponent<EventTrigger>();
            var beginDrag = new EventTrigger.Entry { eventID = EventTriggerType.BeginDrag };
            beginDrag.callback.AddListener((data) => dockable.OnBeginDrag((PointerEventData)data));
            trigger.triggers.Add(beginDrag);
            var drag = new EventTrigger.Entry { eventID = EventTriggerType.Drag };
            drag.callback.AddListener((data) => dockable.OnDrag((PointerEventData)data));
            trigger.triggers.Add(drag);
            var endDrag = new EventTrigger.Entry { eventID = EventTriggerType.EndDrag };
            endDrag.callback.AddListener((data) => dockable.OnEndDrag((PointerEventData)data));
            trigger.triggers.Add(endDrag);

                        // Icon Frame
            GameObject iconFrameGO = new GameObject("IconFrame", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(UnityEngine.UI.Mask));
            iconFrameGO.transform.SetParent(headerGO.transform, false);
            RectTransform frameRect = iconFrameGO.GetComponent<RectTransform>();
            frameRect.anchorMin = new Vector2(0, 0.5f);
            frameRect.anchorMax = new Vector2(0, 0.5f);
            frameRect.pivot = new Vector2(0, 0.5f);
            frameRect.anchoredPosition = new Vector2(0, 0); // No gap to left border
            frameRect.sizeDelta = new Vector2(45, 45); // Square frame
            iconFrameGO.GetComponent<Image>().color = new Color(0.12f, 0.12f, 0.12f);
            iconFrameGO.GetComponent<UnityEngine.UI.Mask>().showMaskGraphic = true;

            // Icon Graphic
            GameObject iconGO = new GameObject("Icon", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            iconGO.transform.SetParent(iconFrameGO.transform, false);
            RectTransform iconRect = iconGO.GetComponent<RectTransform>();
            iconRect.anchorMin = new Vector2(0.5f, 0.5f);
            iconRect.anchorMax = new Vector2(0.5f, 0.5f);
            iconRect.pivot = new Vector2(0.5f, 0.5f);
            iconRect.anchoredPosition = Vector2.zero;
            iconRect.sizeDelta = new Vector2(38.4f, 38.4f); // 20% larger (32 * 1.2)

            Sprite recSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/UI Images/icon_recording_1785596757220.jpg");
            if (recSprite == null)
            {
                Texture2D tex = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/UI Images/icon_recording_1785596757220.jpg");
                if (tex != null) recSprite = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f));
            }
            if (recSprite != null)
            {
                iconGO.GetComponent<Image>().sprite = recSprite;
                dockable.panelIcon = recSprite;
            }

            // Title
            TextMeshProUGUI titleTMP = CreateText("Header_Title", "RECORDING DASHBOARD", headerGO.transform, 16);
            titleTMP.fontStyle = FontStyles.Bold;
            RectTransform titleRect = titleTMP.GetComponent<RectTransform>();
            titleRect.anchorMin = new Vector2(0, 0);
            titleRect.anchorMax = new Vector2(1, 1);
            titleRect.offsetMin = new Vector2(60, 0);
            titleRect.offsetMax = new Vector2(-100, 0);
            titleTMP.alignment = TextAlignmentOptions.Left;
            
            // Collapse Button
            GameObject collapseBtnGO = new GameObject("Collapse_Arrow_Btn", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
            collapseBtnGO.transform.SetParent(headerGO.transform, false);
            RectTransform btnRect = collapseBtnGO.GetComponent<RectTransform>();
            btnRect.anchorMin = new Vector2(1, 0.5f);
            btnRect.anchorMax = new Vector2(1, 0.5f);
            btnRect.pivot = new Vector2(1, 0.5f);
            btnRect.anchoredPosition = new Vector2(-15, 0);
            btnRect.sizeDelta = new Vector2(30, 30);
            collapseBtnGO.GetComponent<Image>().color = new Color(0.4f, 0.4f, 0.5f);
            TextMeshProUGUI tmpText = CreateText("Text", "▼", collapseBtnGO.transform, 16);
            
            
                                    // 2. Pin/Unpin Button
            GameObject pinBtnGO = new GameObject("Pin_Btn", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
            pinBtnGO.transform.SetParent(headerGO.transform, false);
            RectTransform pinRect = pinBtnGO.GetComponent<RectTransform>();
            pinRect.anchorMin = new Vector2(1, 0.5f);
            pinRect.anchorMax = new Vector2(1, 0.5f);
            pinRect.pivot = new Vector2(1, 0.5f);
            pinRect.anchoredPosition = new Vector2(-45f, 0); 
            pinRect.sizeDelta = new Vector2(40, 30);
            pinBtnGO.GetComponent<Image>().color = new Color(0.2f, 0.6f, 0.8f);
            
            // Pin Graphic Container
            GameObject pinIconGO = new GameObject("PinGraphic", typeof(RectTransform));
            pinIconGO.transform.SetParent(pinBtnGO.transform, false);
            RectTransform pIconRect = pinIconGO.GetComponent<RectTransform>();
            pIconRect.anchorMin = new Vector2(0.5f, 0.5f); pIconRect.anchorMax = new Vector2(0.5f, 0.5f);
            pIconRect.anchoredPosition = Vector2.zero;
            
            // Pin Needle
            GameObject pinNeedleGO = new GameObject("PinNeedle", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            pinNeedleGO.transform.SetParent(pinIconGO.transform, false);
            RectTransform nRect = pinNeedleGO.GetComponent<RectTransform>();
            nRect.sizeDelta = new Vector2(12, 3);
            nRect.anchoredPosition = new Vector2(2, 0); // Stick out to right
            pinNeedleGO.GetComponent<Image>().color = Color.white;
            
            // Pin Head
            GameObject pinHeadGO = new GameObject("PinHead", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            pinHeadGO.transform.SetParent(pinIconGO.transform, false);
            RectTransform hRect = pinHeadGO.GetComponent<RectTransform>();
            hRect.sizeDelta = new Vector2(8, 8);
            hRect.anchoredPosition = new Vector2(-5, 0);
            pinHeadGO.GetComponent<Image>().sprite = UnityEditor.AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd");
            pinHeadGO.GetComponent<Image>().color = Color.red;
            
                        // 3. TearOff Button (Peeling Pages)
            GameObject tearBtnGO = new GameObject("TearOff_Btn", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
            tearBtnGO.transform.SetParent(headerGO.transform, false);
            RectTransform tearRect = tearBtnGO.GetComponent<RectTransform>();
            tearRect.anchorMin = new Vector2(1, 0.5f);
            tearRect.anchorMax = new Vector2(1, 0.5f);
            tearRect.pivot = new Vector2(1, 0.5f);
            tearRect.anchoredPosition = new Vector2(-82.5f, 0); 
            tearRect.sizeDelta = new Vector2(30, 30);
            tearBtnGO.GetComponent<Image>().color = new Color(0, 0, 0, 0); // Transparent background
            
            // Base Page (Gray)
            GameObject basePage = new GameObject("BasePage", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            basePage.transform.SetParent(tearBtnGO.transform, false);
            RectTransform bpRect = basePage.GetComponent<RectTransform>();
            bpRect.anchoredPosition = new Vector2(-3, -3);
            bpRect.sizeDelta = new Vector2(14, 14);
            basePage.GetComponent<Image>().color = new Color(0.7f, 0.7f, 0.7f); // Light gray
            
            // Top Page (Yellow, peeling up-right)
            GameObject topPage = new GameObject("TopPage", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            topPage.transform.SetParent(tearBtnGO.transform, false);
            RectTransform tpRect = topPage.GetComponent<RectTransform>();
            tpRect.anchoredPosition = new Vector2(3, 3);
            tpRect.sizeDelta = new Vector2(14, 14);
            topPage.GetComponent<Image>().color = new Color(1f, 0.9f, 0.1f); // Bright yellow
            
            // Corner fold for the peeling effect (bottom-left)
            GameObject cornerGO = new GameObject("CornerFold", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            cornerGO.transform.SetParent(topPage.transform, false);
            RectTransform crRect = cornerGO.GetComponent<RectTransform>();
            crRect.anchorMin = new Vector2(0, 0);
            crRect.anchorMax = new Vector2(0, 0);
            crRect.pivot = new Vector2(0, 0);
            crRect.anchoredPosition = new Vector2(0, 0);
            crRect.sizeDelta = new Vector2(6, 6);
            crRect.localRotation = Quaternion.Euler(0, 0, 45); // Diamond shape overlapping the corner
            cornerGO.GetComponent<Image>().color = new Color(0.8f, 0.7f, 0.1f); // Darker yellow for shadow
            

            dockable.headerContainer = headerGO;

            // 2. MAIN CONTENT CONTAINER
            GameObject contentGO = new GameObject("Content_Container", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
            contentGO.transform.SetParent(panelGO.transform, false);
            RectTransform contentRect = contentGO.GetComponent<RectTransform>();
            contentRect.anchorMin = new Vector2(0, 1);
            contentRect.anchorMax = new Vector2(1, 1);
            contentRect.pivot = new Vector2(0.5f, 1);
            contentRect.anchoredPosition = new Vector2(0, -45);
            
            VerticalLayoutGroup vlg = contentGO.GetComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(50, 50, 10, 10);
            vlg.spacing = 8;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            ContentSizeFitter csf = contentGO.GetComponent<ContentSizeFitter>();
            csf.verticalFit = ContentSizeFitter.FitMode.MinSize;

            dockable.contentContainer = contentGO;

            // Currently Loaded Clip Status
            TextMeshProUGUI loadedText = CreateText("CurrentlyLoaded_Text", "Currently Loaded: None", contentGO.transform, 16, new Color(0.3f, 0.8f, 0.3f));
            loadedText.alignment = TextAlignmentOptions.Center;
            loadedText.fontStyle = FontStyles.Bold;
            loadedText.GetComponent<LayoutElement>().minHeight = 28;
            dashboard.currentlyLoadedText = loadedText;

            // 2.5 TARGET MODE SELECTOR ROW (Trainee vs Coach)
            GameObject modeRow = CreateHorizontalGroup("Mode_Selector_Row", contentGO.transform);
            modeRow.GetComponent<HorizontalLayoutGroup>().padding = new RectOffset(10, 10, 0, 0);
            Button traineeBtn = CreateButton("Trainee_Mode_Button", "👤 TRAINEE", modeRow.transform, 32, LeSoCo.UI.ModernUITheme.BtnTraineeActive);
            AddTooltip(traineeBtn.gameObject, "Record or Load Trainee Attempt");
            Button coachBtn = CreateButton("Coach_Mode_Button", "🏆 COACH", modeRow.transform, 32, LeSoCo.UI.ModernUITheme.BtnInactiveMode);
            AddTooltip(coachBtn.gameObject, "Record or Load Coach Benchmark Standard");
            dashboard.traineeModeButton = traineeBtn;
            dashboard.coachModeButton = coachBtn;

            // 2.6 FRAME RATE SELECTOR ROW (60 FPS vs 120 FPS)
            GameObject fpsRow = CreateHorizontalGroup("FPS_Selector_Row", contentGO.transform);
            fpsRow.GetComponent<HorizontalLayoutGroup>().padding = new RectOffset(10, 10, 0, 0);
            Button fps60Btn = CreateButton("FPS_60_Button", "60 FPS", fpsRow.transform, 28, LeSoCo.UI.ModernUITheme.BtnTraineeActive);
            AddTooltip(fps60Btn.gameObject, "Standard 60 FPS recording session");
            Button fps120Btn = CreateButton("FPS_120_Button", "120 FPS", fpsRow.transform, 28, LeSoCo.UI.ModernUITheme.BtnInactiveMode);
            AddTooltip(fps120Btn.gameObject, "High-speed 120 FPS recording for smoother JVC speed tuning and Motion Editor slow-motion");
            dashboard.fps60Button = fps60Btn;
            dashboard.fps120Button = fps120Btn;

            // 3. RECORDING CONTROLS (Minimalist)
            GameObject recRow = CreateHorizontalGroup("Record_Row", contentGO.transform);
            recRow.GetComponent<HorizontalLayoutGroup>().padding = new RectOffset(30, 30, 0, 0);
            Button recordBtn = CreateButton("Record_Button", "<size=200%>●</size>", recRow.transform, 52, LeSoCo.UI.ModernUITheme.BtnRecord);
            AddTooltip(recordBtn.gameObject, "Start Recording Stream");
            dashboard.recordButton = recordBtn;
            recordBtn.GetComponent<Image>().sprite = UnityEditor.AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Background.psd");
            recordBtn.GetComponent<Image>().type = Image.Type.Sliced;

            Button stopBtn = CreateButton("Stop_Button", "<size=200%>■</size>", recRow.transform, 52, LeSoCo.UI.ModernUITheme.BtnStop);
            AddTooltip(stopBtn.gameObject, "Stop Recording & Freeze");
            dashboard.stopButton = stopBtn;
            
            Button playBtn = CreateButton("Play_Button", "<size=200%>\u25B6</size>", recRow.transform, 52, LeSoCo.UI.ModernUITheme.BtnPlay);
            AddTooltip(playBtn.gameObject, "Play Recording");
            playBtn.GetComponent<Image>().sprite = UnityEditor.AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Background.psd");
            playBtn.GetComponent<Image>().type = Image.Type.Sliced;
            dashboard.playButton = playBtn;
            
            // Spacer above action row
            GameObject actionSpacerGO = new GameObject("ActionSpacer", typeof(RectTransform), typeof(LayoutElement));
            actionSpacerGO.transform.SetParent(contentGO.transform, false);
            actionSpacerGO.GetComponent<LayoutElement>().minHeight = 0;

            // 4. ACTION CONTROLS (Polish, Compare, Reset)
            GameObject actionRow = CreateHorizontalGroup("Action_Row", contentGO.transform);
            Button polishBtn = CreateButton("Polish_Button", "<line-height=55%><size=130%>~</size>\n<size=130%>_</size></line-height>", actionRow.transform, 44, LeSoCo.UI.ModernUITheme.BtnSlateDark);
            AddTooltip(polishBtn.gameObject, "Polish Data");
            dashboard.polishButton = polishBtn;

            Button compareBtn = CreateButton("Compare_Button", "¡¡", actionRow.transform, 44, LeSoCo.UI.ModernUITheme.BtnSlateDark);
            AddTooltip(compareBtn.gameObject, "Compare to Standard");
            dashboard.compareButton = compareBtn;

            Button resetBtn = CreateButton("Reset_Button", "RESET", actionRow.transform, 44, LeSoCo.UI.ModernUITheme.BtnSlateDark);
            AddTooltip(resetBtn.gameObject, "Reset Session / Start New Session");
            dashboard.resetButton = resetBtn;
            dashboard.alignButton = resetBtn;

            // 5. DATA ENTRY
            TMP_InputField titleInputTmp = CreateInputField("Title_Input", "Enter Clip Title...", contentGO.transform);
            dashboard.titleInput = titleInputTmp;

            TMP_InputField athleteTMP = CreateInputField("Athlete_Input", "Enter Athlete Name...", contentGO.transform);
            dashboard.athleteInput = athleteTMP;

            // Load Dropdown
            DefaultControls.Resources dropRes = new DefaultControls.Resources();
            dropRes.dropdown = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/DropdownArrow.psd");
            dropRes.background = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
            dropRes.checkmark = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Checkmark.psd");
            GameObject dropdownGO = DefaultControls.CreateDropdown(dropRes);
            dropdownGO.name = "Load_Dropdown";
            dropdownGO.transform.SetParent(contentGO.transform, false);
            LayoutElement dropLE = dropdownGO.AddComponent<LayoutElement>();
            dropLE.minHeight = 32;
            dashboard.loadDropdown = dropdownGO.GetComponent<Dropdown>();
            dropdownGO.GetComponent<Image>().color = LeSoCo.UI.ModernUITheme.InputBg;
            LeSoCo.UI.ModernUITheme.ApplyCardOutline(dropdownGO, LeSoCo.UI.ModernUITheme.InputBorder);

            // 6. SAVE/LOAD
            GameObject saveLoadRow = CreateHorizontalGroup("SaveLoad_Row", contentGO.transform);
            saveLoadRow.GetComponent<HorizontalLayoutGroup>().padding = new RectOffset(20, 20, 0, 0);
            Button saveBtn = CreateButton("Save_Button", "  SAVE", saveLoadRow.transform, 40, LeSoCo.UI.ModernUITheme.BtnSave);
            // Build custom floppy disk icon
            GameObject floppyGO = new GameObject("FloppyDisk", typeof(RectTransform));
            floppyGO.transform.SetParent(saveBtn.transform, false);
            RectTransform floppyRect = floppyGO.GetComponent<RectTransform>();
            floppyRect.anchorMin = new Vector2(0, 0.5f); floppyRect.anchorMax = new Vector2(0, 0.5f);
            floppyRect.anchoredPosition = new Vector2(30, 0); // inset from left
            floppyRect.sizeDelta = new Vector2(24, 24);
            
            GameObject fBody = new GameObject("Body", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            fBody.transform.SetParent(floppyGO.transform, false);
            RectTransform fbRect = fBody.GetComponent<RectTransform>();
            fbRect.sizeDelta = new Vector2(24, 24);
            fbRect.anchoredPosition = Vector2.zero;
            fBody.GetComponent<Image>().color = Color.white;
            
            GameObject fLabel = new GameObject("Label", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            fLabel.transform.SetParent(floppyGO.transform, false);
            RectTransform flRect = fLabel.GetComponent<RectTransform>();
            flRect.anchorMin = new Vector2(0.5f, 0); flRect.anchorMax = new Vector2(0.5f, 0);
            flRect.pivot = new Vector2(0.5f, 0);
            flRect.sizeDelta = new Vector2(14, 10);
            flRect.anchoredPosition = new Vector2(0, 2);
            fLabel.GetComponent<Image>().color = LeSoCo.UI.ModernUITheme.BtnSave; // Match button background

            GameObject fSlider = new GameObject("Slider", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            fSlider.transform.SetParent(floppyGO.transform, false);
            RectTransform fsRect = fSlider.GetComponent<RectTransform>();
            fsRect.anchorMin = new Vector2(0.5f, 1); fsRect.anchorMax = new Vector2(0.5f, 1);
            fsRect.pivot = new Vector2(0.5f, 1);
            fsRect.sizeDelta = new Vector2(10, 8);
            fsRect.anchoredPosition = new Vector2(2, -2);
            fSlider.GetComponent<Image>().color = LeSoCo.UI.ModernUITheme.BtnSave;
            AddTooltip(saveBtn.gameObject, "Save .lsc File (Opens File Manager)");
            Button loadBtn = CreateButton("Load_Button", "  LOAD", saveLoadRow.transform, 40, LeSoCo.UI.ModernUITheme.BtnLoad);
            // Build custom open folder icon
            GameObject folderGO = new GameObject("OpenFolder", typeof(RectTransform));
            folderGO.transform.SetParent(loadBtn.transform, false);
            RectTransform fldRect = folderGO.GetComponent<RectTransform>();
            fldRect.anchorMin = new Vector2(0, 0.5f); fldRect.anchorMax = new Vector2(0, 0.5f);
            fldRect.anchoredPosition = new Vector2(30, 0); // inset from left
            fldRect.sizeDelta = new Vector2(26, 20);
            
            GameObject fldBack = new GameObject("Back", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            fldBack.transform.SetParent(folderGO.transform, false);
            RectTransform fldBRect = fldBack.GetComponent<RectTransform>();
            fldBRect.sizeDelta = new Vector2(26, 18);
            fldBRect.anchoredPosition = new Vector2(0, 2);
            fldBack.GetComponent<Image>().color = new Color(1f, 0.8f, 0.2f); // Darker yellow
            
            GameObject fldFront = new GameObject("Front", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            fldFront.transform.SetParent(folderGO.transform, false);
            RectTransform fldFRect = fldFront.GetComponent<RectTransform>();
            fldFRect.anchorMin = new Vector2(0.5f, 0); fldFRect.anchorMax = new Vector2(0.5f, 0);
            fldFRect.pivot = new Vector2(0.5f, 0);
            fldFRect.sizeDelta = new Vector2(28, 14);
            fldFRect.anchoredPosition = new Vector2(2, 0);
            fldFRect.localRotation = Quaternion.Euler(0, 0, -15);
            fldFront.GetComponent<Image>().color = new Color(1f, 0.9f, 0.4f); // Brighter yellow
            AddTooltip(loadBtn.gameObject, "Load .lsc File (Opens File Manager)");

            Button folderBtn = CreateButton("Folder_Button", "📁 FOLDER", saveLoadRow.transform, 40, LeSoCo.UI.ModernUITheme.BtnFolder);
            AddTooltip(folderBtn.gameObject, "Open Recordings Folder in Windows Explorer");

            dashboard.saveButton = saveBtn;
            dashboard.loadButton = loadBtn;
            dashboard.folderButton = folderBtn;
            dashboard.saveTraineeButton = saveBtn; 
            dashboard.loadTraineeButton = loadBtn;

            TextMeshProUGUI statusText = CreateText("Status_Text", "Hint: Hit RECORD to capture.", contentGO.transform, 14, LeSoCo.UI.ModernUITheme.TextAccentGold);
            statusText.alignment = TextAlignmentOptions.Center;
            statusText.GetComponent<LayoutElement>().minHeight = 24;
            dashboard.statusText = statusText;

            // JVC Slide-out Tag Button (Anchored to Right Edge)
            GameObject jvcTagGO = new GameObject("JVC_Slideout_Tag", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
            jvcTagGO.transform.SetParent(panelGO.transform, false);
            RectTransform jvcRect = jvcTagGO.GetComponent<RectTransform>();
            jvcRect.anchorMin = new Vector2(1, 1);
            jvcRect.anchorMax = new Vector2(1, 1);
            jvcRect.pivot = new Vector2(0, 0.5f); // Pivot on left edge of the tag
            jvcRect.anchoredPosition = new Vector2(0, -135); // Flush with right edge
            jvcRect.sizeDelta = new Vector2(60, 30);
            jvcTagGO.AddComponent<LeSoCo.UI.JVCTabToggle>();
            jvcTagGO.GetComponent<Image>().color = new Color(0.2f, 0.2f, 0.2f, 0.9f);
            
            TextMeshProUGUI jvcText = CreateText("Text", "JVC", jvcTagGO.transform, 14, Color.white);
            jvcText.alignment = TextAlignmentOptions.Center;
            jvcText.GetComponent<RectTransform>().sizeDelta = new Vector2(42, 112);
            AddTooltip(jvcTagGO, "Toggle JVC Jog Wheel Remote");

            dashboard.EnsureRecordingGlowUI();
            dashboard.UpdateRecordingGlowVisuals(false);

            Debug.Log("[LeSoCo] Recording Dashboard Rebuilt!");

            Undo.RegisterCreatedObjectUndo(panelGO, "Build Recording Dashboard UI");
            Selection.activeGameObject = panelGO;
        }

        private static TMP_InputField CreateInputField(string name, string placeholder, Transform parent)
        {
            GameObject inputGO = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(LayoutElement));
            inputGO.transform.SetParent(parent, false);
            inputGO.GetComponent<LayoutElement>().minHeight = 32;
            inputGO.GetComponent<Image>().color = LeSoCo.UI.ModernUITheme.InputBg;
            LeSoCo.UI.ModernUITheme.ApplyCardOutline(inputGO, LeSoCo.UI.ModernUITheme.InputBorder);
            
            TMP_InputField tmpInput = inputGO.AddComponent<TMP_InputField>();
            tmpInput.textComponent = CreateText("TMP_Text", "", inputGO.transform, 16, LeSoCo.UI.ModernUITheme.TextPrimary);
            tmpInput.textComponent.GetComponent<RectTransform>().offsetMin = new Vector2(10, 0);
            tmpInput.textComponent.alignment = TextAlignmentOptions.Left;
            
            tmpInput.placeholder = CreateText("TMP_Placeholder", placeholder, inputGO.transform, 16, LeSoCo.UI.ModernUITheme.TextMuted);
            tmpInput.placeholder.GetComponent<RectTransform>().offsetMin = new Vector2(10, 0);
            tmpInput.placeholder.GetComponent<TextMeshProUGUI>().alignment = TextAlignmentOptions.Left;
            
            return tmpInput;
        }

        private static GameObject CreateHorizontalGroup(string name, Transform parent)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
            go.transform.SetParent(parent, false);
            
            HorizontalLayoutGroup hlg = go.GetComponent<HorizontalLayoutGroup>();
            hlg.spacing = 10;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = true;
            hlg.childForceExpandHeight = false;

            go.GetComponent<LayoutElement>().minHeight = 32;
            return go;
        }

        private static Button CreateButton(string name, string text, Transform parent, float height, Color color)
        {
            GameObject btnGO = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button), typeof(LayoutElement));
            btnGO.transform.SetParent(parent, false);
            
            btnGO.GetComponent<Image>().color = color;
            btnGO.GetComponent<LayoutElement>().minHeight = height;
            LeSoCo.UI.ModernUITheme.ApplyButtonOutline(btnGO);

            TextMeshProUGUI tmp = CreateText("Text", text, btnGO.transform, text.Length > 2 ? 16 : 28, Color.white);
            tmp.alignment = TextAlignmentOptions.Center;

            return btnGO.GetComponent<Button>();
        }

        private static TextMeshProUGUI CreateText(string name, string text, Transform parent, int fontSize, Color? color = null)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI), typeof(LayoutElement));
            go.transform.SetParent(parent, false);
            
            TextMeshProUGUI tmp = go.GetComponent<TextMeshProUGUI>();
            tmp.text = text;
            tmp.fontSize = fontSize;
            tmp.color = color ?? Color.white;
            
            RectTransform rect = go.GetComponent<RectTransform>();
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.sizeDelta = Vector2.zero;
            
            return tmp;
        }
        private static void AddTooltip(GameObject go, string tip)
        {
            var tt = go.AddComponent<LeSoCo.UI.TooltipTrigger>();
            tt.tooltipText = tip;
        }
    }
}





































