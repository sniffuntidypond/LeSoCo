using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System.Collections.Generic;
using System.IO;
using LeSoCo.SplitScreen;

namespace LeSoCo.UI
{
    public class WorkspaceMenuController : MonoBehaviour
    {
        public Button foldAllBtn;
        public Button unfoldAllBtn;
        public Button zenModeBtn;
        public Button tutorialBtn;
        public Button videoEditorBtn;
        public Button splitScreenBtn;
        public Button quitAppBtn;
        public Toggle rawImuToggle;

        private ReplayManager cachedReplayManager;
        private ReplayControllerPanel cachedReplayPanel;
        
        public Dropdown presetDropdown;
        public Button loadBtn;
        
        public TMP_InputField newPresetInput;
        public Button saveBtn;
        public Button deleteBtn;

        private void Start()
        {
            if (WorkspaceManager.Instance == null) return;

            if (foldAllBtn != null) foldAllBtn.onClick.AddListener(WorkspaceManager.Instance.CollapseAll);
            if (unfoldAllBtn != null) unfoldAllBtn.onClick.AddListener(WorkspaceManager.Instance.ExpandAll);
            if (zenModeBtn != null) zenModeBtn.onClick.AddListener(() => WorkspaceManager.Instance.ToggleZenMode(true));
            if (tutorialBtn != null) tutorialBtn.onClick.AddListener(() => OnboardingTutorialController.Instance?.LaunchTutorial(true));
            if (videoEditorBtn != null) videoEditorBtn.onClick.AddListener(() => LeSoCo.VideoEditor.VideoEditorController.OpenVideoEditor());
            
            // Clean up any rogue floating buttons if present
            Transform rogueBtn = transform.Find("SplitScreen_Btn");
            if (rogueBtn != null)
            {
                if (Application.isPlaying) Destroy(rogueBtn.gameObject);
                else DestroyImmediate(rogueBtn.gameObject);
            }

            if (splitScreenBtn == null)
            {
                splitScreenBtn = transform.Find("Content_Container/SplitScreen_Btn")?.GetComponent<Button>();
            }
            if (splitScreenBtn != null) splitScreenBtn.onClick.AddListener(() => CoachTraineeSplitScreenController.OpenSplitScreen());

            if (quitAppBtn == null)
            {
                quitAppBtn = transform.Find("Content_Container/QuitApp_Btn")?.GetComponent<Button>();
            }
            if (quitAppBtn != null) quitAppBtn.onClick.AddListener(QuitConfirmationPrompt.Show);

            if (loadBtn != null && presetDropdown != null)
            {
                loadBtn.onClick.AddListener(() => {
                    string selected = presetDropdown.options[presetDropdown.value].text;
                    if (!selected.StartsWith("---"))
                    {
                        if (selected == "Factory Default") WorkspaceManager.Instance.ResetToDefault();
                        else WorkspaceManager.Instance.LoadPreset(selected);
                    }
                });
            }

            if (saveBtn != null && newPresetInput != null)
            {
                saveBtn.onClick.AddListener(() => {
                    if (!string.IsNullOrEmpty(newPresetInput.text))
                    {
                        WorkspaceManager.Instance.SavePreset(newPresetInput.text);
                        RefreshDropdown();
                        newPresetInput.text = ""; // clear input
                    }
                });
            }

            if (deleteBtn != null && presetDropdown != null)
            {
                deleteBtn.onClick.AddListener(() => {
                    string selected = presetDropdown.options[presetDropdown.value].text;
                    if (!selected.StartsWith("---") && selected != "Factory Default")
                    {
                        WorkspaceManager.Instance.DeletePreset(selected);
                        RefreshDropdown();
                    }
                });
            }

            RefreshDropdown();
            ApplyModernWorkspaceStyling();
            SetupTooltips();

            if (rawImuToggle != null)
            {
                cachedReplayManager = FindFirstObjectByType<ReplayManager>(FindObjectsInactive.Include);
                if (cachedReplayManager != null)
                {
                    rawImuToggle.SetIsOnWithoutNotify(cachedReplayManager.showingRawData);
                }
                rawImuToggle.onValueChanged.RemoveAllListeners();
                rawImuToggle.onValueChanged.AddListener(OnRawImuToggleChanged);
            }
        }

        private void Update()
        {
            if (rawImuToggle == null) return;
            if (cachedReplayManager == null)
            {
                cachedReplayManager = FindFirstObjectByType<ReplayManager>(FindObjectsInactive.Include);
            }
            if (cachedReplayManager != null && rawImuToggle.isOn != cachedReplayManager.showingRawData)
            {
                rawImuToggle.SetIsOnWithoutNotify(cachedReplayManager.showingRawData);
            }
        }

        private void OnRawImuToggleChanged(bool isOn)
        {
            if (cachedReplayManager == null)
            {
                cachedReplayManager = FindFirstObjectByType<ReplayManager>(FindObjectsInactive.Include);
            }
            if (cachedReplayManager != null)
            {
                cachedReplayManager.ToggleRawDataView(isOn);
            }

            if (cachedReplayPanel == null)
            {
                cachedReplayPanel = FindFirstObjectByType<ReplayControllerPanel>(FindObjectsInactive.Include);
            }
            if (cachedReplayPanel != null && cachedReplayPanel.rawDataToggle != null && cachedReplayPanel.rawDataToggle.isOn != isOn)
            {
                cachedReplayPanel.rawDataToggle.SetIsOnWithoutNotify(isOn);
            }
        }

        /// <summary>
        /// Registers comprehensive tooltips for all interactive workspace controls.
        /// </summary>
        public void SetupTooltips()
        {
            TooltipTrigger.SetTooltip(foldAllBtn, "<b>Collapse Panels</b>\nCollapse all open workspace panels to save screen space.");
            TooltipTrigger.SetTooltip(unfoldAllBtn, "<b>Expand Panels</b>\nExpand all workspace panels.");
            TooltipTrigger.SetTooltip(zenModeBtn, "<b>Zen Mode</b>\nToggle clean full-screen view without floating panels.");
            TooltipTrigger.SetTooltip(tutorialBtn, "<b>Interactive Tutorial</b>\nLaunch the step-by-step onboarding walkthrough.");
            TooltipTrigger.SetTooltip(videoEditorBtn, "<b>Motion Editor</b>\nOpen DaVinci Resolve-styled motion editor to trim and polish .lsc clips.");
            TooltipTrigger.SetTooltip(splitScreenBtn, "<b>Split Screen Review</b>\nOpen Coach & Trainee split screen comparison view.");
            TooltipTrigger.SetTooltip(quitAppBtn, "<b>Quit LeSoCo</b>\nExit the application cleanly.");
            TooltipTrigger.SetTooltip(loadBtn, "<b>Load Preset</b>\nApply selected workspace layout preset.");
            TooltipTrigger.SetTooltip(saveBtn, "<b>Save Preset</b>\nSave current workspace layout with the custom name above.");
            TooltipTrigger.SetTooltip(deleteBtn, "<b>Delete Preset</b>\nDelete selected workspace preset.");
            TooltipTrigger.SetTooltip(newPresetInput, "<b>New Preset Name</b>\nEnter a name to save current panel layout.");
            TooltipTrigger.SetTooltip(presetDropdown, "<b>Workspace Presets</b>\nSwitch between saved workspace layouts.");
            if (rawImuToggle != null)
            {
                TooltipTrigger.SetTooltip(rawImuToggle, "<b>RAW IMU Sensor Stream</b>\nToggle between raw IMU sensor stream and smoothed kinematics.");
            }
        }

        public void ApplyModernWorkspaceStyling()
        {
            if (StudioNavigationController.Instance != null ||
                FindFirstObjectByType<StudioNavigationController>(FindObjectsInactive.Include) != null)
            {
                if (presetDropdown != null)
                {
                    ModernUITheme.ApplyAppleDropdownStyling(presetDropdown, pillShape: false);
                }
                if (newPresetInput != null) ModernUITheme.ApplyAppleInputStyling(newPresetInput);
                return;
            }

            if (foldAllBtn != null)
            {
                var img = foldAllBtn.GetComponent<Image>();
                if (img != null) img.color = ModernUITheme.BtnSlateDark;
                ModernUITheme.ApplyButtonOutline(foldAllBtn.gameObject, ModernUITheme.BtnSlateBorder);
                var txt = foldAllBtn.GetComponentInChildren<TextMeshProUGUI>();
                if (txt != null) { txt.color = ModernUITheme.TextPrimary; txt.fontStyle = FontStyles.Bold; }
            }

            if (unfoldAllBtn != null)
            {
                var img = unfoldAllBtn.GetComponent<Image>();
                if (img != null) img.color = new Color(0.12f, 0.38f, 0.65f, 1f);
                ModernUITheme.ApplyButtonOutline(unfoldAllBtn.gameObject, new Color(0.2f, 0.5f, 0.8f, 0.45f));
                var txt = unfoldAllBtn.GetComponentInChildren<TextMeshProUGUI>();
                if (txt != null) { txt.color = ModernUITheme.TextPrimary; txt.fontStyle = FontStyles.Bold; }
            }

            if (zenModeBtn != null)
            {
                var img = zenModeBtn.GetComponent<Image>();
                if (img != null) img.color = ModernUITheme.BtnSlateDark;
                ModernUITheme.ApplyButtonOutline(zenModeBtn.gameObject, ModernUITheme.BtnSlateBorder);
                var txt = zenModeBtn.GetComponentInChildren<TextMeshProUGUI>();
                if (txt != null) txt.color = ModernUITheme.TextSecondary;
            }

            if (tutorialBtn != null)
            {
                var img = tutorialBtn.GetComponent<Image>();
                if (img != null) img.color = ModernUITheme.BtnSave;
                ModernUITheme.ApplyButtonOutline(tutorialBtn.gameObject, new Color(0.15f, 0.38f, 0.85f, 0.45f));
                var txt = tutorialBtn.GetComponentInChildren<TextMeshProUGUI>();
                if (txt != null) { txt.color = ModernUITheme.TextPrimary; txt.fontStyle = FontStyles.Bold; }
            }

            if (videoEditorBtn != null)
            {
                var img = videoEditorBtn.GetComponent<Image>();
                if (img != null) img.color = ModernUITheme.BtnSnapshot;
                ModernUITheme.ApplyButtonOutline(videoEditorBtn.gameObject, new Color(0.39f, 0.28f, 0.75f, 0.5f));
                var txt = videoEditorBtn.GetComponentInChildren<TextMeshProUGUI>();
                if (txt != null) { txt.color = ModernUITheme.TextPrimary; txt.fontStyle = FontStyles.Bold; }
            }

            if (splitScreenBtn != null)
            {
                var img = splitScreenBtn.GetComponent<Image>();
                if (img != null) img.color = ModernUITheme.BtnCoachActive;
                ModernUITheme.ApplyButtonOutline(splitScreenBtn.gameObject, ModernUITheme.TextAccentGold);
                var txt = splitScreenBtn.GetComponentInChildren<TextMeshProUGUI>();
                if (txt != null) { txt.color = ModernUITheme.TextPrimary; txt.fontStyle = FontStyles.Bold; }
            }

            if (quitAppBtn != null)
            {
                var img = quitAppBtn.GetComponent<Image>();
                if (img != null) img.color = ModernUITheme.BtnSlateDark;
                ModernUITheme.ApplyButtonOutline(quitAppBtn.gameObject, new Color(0.94f, 0.27f, 0.27f, 0.5f));
                var txt = quitAppBtn.GetComponentInChildren<TextMeshProUGUI>();
                if (txt != null) { txt.color = new Color(0.98f, 0.45f, 0.45f, 1f); txt.fontStyle = FontStyles.Bold; }
            }

            if (presetDropdown != null)
            {
                var img = presetDropdown.GetComponent<Image>();
                if (img != null) img.color = ModernUITheme.InputBg;
                ModernUITheme.ApplyCardOutline(presetDropdown.gameObject, ModernUITheme.InputBorder);
                if (presetDropdown.captionText != null) presetDropdown.captionText.color = ModernUITheme.TextPrimary;
            }

            if (loadBtn != null)
            {
                var img = loadBtn.GetComponent<Image>();
                if (img != null) img.color = ModernUITheme.BtnLoad;
                ModernUITheme.ApplyButtonOutline(loadBtn.gameObject, new Color(0.85f, 0.50f, 0.05f, 0.45f));
                var txt = loadBtn.GetComponentInChildren<TextMeshProUGUI>();
                if (txt != null) { txt.color = ModernUITheme.TextPrimary; txt.fontStyle = FontStyles.Bold; }
            }

            if (newPresetInput != null) ModernUITheme.ApplyInputStyling(newPresetInput);

            if (saveBtn != null)
            {
                var img = saveBtn.GetComponent<Image>();
                if (img != null) img.color = ModernUITheme.BtnPlay;
                ModernUITheme.ApplyButtonOutline(saveBtn.gameObject, new Color(0.06f, 0.72f, 0.51f, 0.45f));
                var txt = saveBtn.GetComponentInChildren<TextMeshProUGUI>();
                if (txt != null) { txt.color = ModernUITheme.TextPrimary; txt.fontStyle = FontStyles.Bold; }
            }

            if (deleteBtn != null)
            {
                var img = deleteBtn.GetComponent<Image>();
                if (img != null) img.color = ModernUITheme.BtnRecord;
                ModernUITheme.ApplyButtonOutline(deleteBtn.gameObject, new Color(0.94f, 0.27f, 0.27f, 0.45f));
                var txt = deleteBtn.GetComponentInChildren<TextMeshProUGUI>();
                if (txt != null) { txt.color = ModernUITheme.TextPrimary; txt.fontStyle = FontStyles.Bold; }
            }
        }

        public void RefreshDropdown()
        {
            if (presetDropdown == null) return;

            List<string> options = new List<string> { "--- SYSTEM PRESETS ---", "Factory Default", "--- MY SAVED LAYOUTS ---" };
            
            string path = Application.persistentDataPath;
            string[] files = Directory.GetFiles(path, "UIPreset_*.json");
            foreach (string file in files)
            {
                string presetName = Path.GetFileNameWithoutExtension(file).Replace("UIPreset_", "");
                options.Add(presetName);
            }
            
            presetDropdown.ClearOptions();
            presetDropdown.AddOptions(options);
            presetDropdown.value = 1; // Default to Factory Default
        }
    }
}
