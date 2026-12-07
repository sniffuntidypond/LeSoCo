using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using TMPro;
using System.Collections.Generic;
using System.IO;

namespace LeSoCo.UI
{
    public class WorkspaceManager : MonoBehaviour
    {
        public static WorkspaceManager Instance { get; private set; }

        private static CoachUISessionSnapshot s_CapturedCoachUISnapshot;
        private static bool s_HasPendingCoachUIRestore;
        private static bool s_PersistedLayoutDirty;
        private static bool s_IsApplyingCoachUISnapshot;

        private const string StandaloneUILayoutFileName = "LeSoCo_StandaloneUILayout.json";

        /// <summary>
        /// Optional test override for standalone disk persistence.
        /// When null (default), persistence is enabled strictly for built .exe players (!Application.isEditor).
        /// </summary>
        public static bool? PersistLayoutOnDiskOverrideForTests { get; set; }
        public static string PersistedLayoutPathOverrideForTests { get; set; }

        public static CoachUISessionSnapshot CapturedCoachUISnapshot => s_CapturedCoachUISnapshot;
        public static bool HasPendingCoachUIRestore => s_HasPendingCoachUIRestore;

        public static bool ShouldPersistLayoutToDisk()
        {
            if (PersistLayoutOnDiskOverrideForTests.HasValue)
            {
                return PersistLayoutOnDiskOverrideForTests.Value;
            }
            return !Application.isEditor;
        }

        public static string GetPersistedUILayoutFilePath()
        {
            if (!string.IsNullOrEmpty(PersistedLayoutPathOverrideForTests))
            {
                return PersistedLayoutPathOverrideForTests;
            }
            return Path.Combine(Application.persistentDataPath, StandaloneUILayoutFileName);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticSessionSnapshotOnBoot()
        {
            s_CapturedCoachUISnapshot = null;
            s_HasPendingCoachUIRestore = false;
            s_PersistedLayoutDirty = false;
            s_IsApplyingCoachUISnapshot = false;
        }

        public static void ClearCapturedCoachUISnapshot()
        {
            s_CapturedCoachUISnapshot = null;
            s_HasPendingCoachUIRestore = false;
        }

        public static void ScheduleSavePersistedUILayout()
        {
            if (!ShouldPersistLayoutToDisk() || s_IsApplyingCoachUISnapshot || s_HasPendingCoachUIRestore)
            {
                return;
            }
            s_PersistedLayoutDirty = true;
        }

        public WorkspaceSettings Settings = new WorkspaceSettings();
        
        [Header("Parking Lot (Thumbnails)")]
        public RectTransform parkingLotContainer;

        [Header("Zen Mode")]
        public GameObject zenModeOverlay;
        public Button unhideButton;
        public bool IsZenMode { get; private set; } = false;

        private Canvas mainCanvas;
        private Dictionary<string, DockablePanel> registeredPanels = new Dictionary<string, DockablePanel>();
        private Dictionary<string, Button> parkingLotButtons = new Dictionary<string, Button>();
        
        private UIPreset defaultPreset = new UIPreset { presetName = "Factory Default" };

        private readonly string[] CorePanelIDs = new string[] {
            "AnnotationToolbox", "RecordingDashboard", "AnalyticsDashboard", "WorkspaceMenu"
        };

        private void Awake()
        {
            if (Instance == null)
            {
                Instance = this;
                ResolveMainCanvas();
                // Clean up any rogue floating buttons on the Canvas or WorkspaceManager
                Transform rogue = transform.Find("SplitScreen_Btn");
                if (rogue != null)
                {
                    if (Application.isPlaying) Destroy(rogue.gameObject);
                    else DestroyImmediate(rogue.gameObject);
                }
                if (mainCanvas != null)
                {
                    float targetScale = IsAppleStudioLayoutActive() ? 0.88f : 0.82f;
                    ModernUITheme.ConfigureCanvasFor4K(mainCanvas, targetScale);

                    Transform canvasRogue = mainCanvas.transform.Find("SplitScreen_Btn");
                    if (canvasRogue != null)
                    {
                        if (Application.isPlaying) Destroy(canvasRogue.gameObject);
                        else DestroyImmediate(canvasRogue.gameObject);
                    }
                }
                EnsureParkingLotExists();
                EnsureZenModeOverlay();
                if (GetComponent<OnboardingTutorialController>() == null)
                {
                    gameObject.AddComponent<OnboardingTutorialController>();
                }

                bool isReturningFromSubScene =
                    LeSoCo.VideoEditor.VideoEditorController.IsReturningFromEditor ||
                    PlayerPrefs.GetInt(LeSoCo.VideoEditor.VideoEditorController.PREF_KEY_RETURNING_FROM_EDITOR, 0) == 1 ||
                    LeSoCo.SplitScreen.CoachTraineeSplitScreenController.IsReturningFromSplitScreen ||
                    PlayerPrefs.GetInt(LeSoCo.SplitScreen.CoachTraineeSplitScreenController.PREF_KEY_RETURNING_FROM_SPLITSCREEN, 0) == 1;

                if (isReturningFromSubScene && s_CapturedCoachUISnapshot != null)
                {
                    s_HasPendingCoachUIRestore = true;
                }
                else if (!s_HasPendingCoachUIRestore &&
                         ShouldPersistLayoutToDisk() &&
                         TryLoadPersistedCoachUILayout(out CoachUISessionSnapshot persistedLayout))
                {
                    s_CapturedCoachUISnapshot = persistedLayout;
                    s_HasPendingCoachUIRestore = true;
                }

                if (s_HasPendingCoachUIRestore && s_CapturedCoachUISnapshot != null)
                {
                    if (GetComponent<CoachUISessionRestorer>() == null)
                    {
                        gameObject.AddComponent<CoachUISessionRestorer>();
                    }
                }
            }
            else
            {
                Destroy(gameObject);
            }
        }

        private void Start()
        {
            EnsureParkingLotExists();
            EnsureDynamicScreenAdapter();
        }

        private void EnsureDynamicScreenAdapter()
        {
            ResolveMainCanvas();
            if (mainCanvas != null && mainCanvas.GetComponent<DynamicScreenAdapter>() == null)
            {
                mainCanvas.gameObject.AddComponent<DynamicScreenAdapter>();
            }
        }

        private void ResolveMainCanvas()
        {
            if (mainCanvas != null) return;
            mainCanvas = GetComponentInParent<Canvas>(true);
            if (mainCanvas == null)
            {
                mainCanvas = UnityEngine.Object.FindFirstObjectByType<Canvas>(FindObjectsInactive.Include);
            }
        }

        private void Update()
        {
            if (IsZenMode && Input.GetKeyDown(KeyCode.Escape))
            {
                ToggleZenMode(false);
                return;
            }

            // Global shortcut to prompt quit (Ctrl+Q)
            if ((Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl)) && Input.GetKeyDown(KeyCode.Q))
            {
                QuitConfirmationPrompt.Show();
            }
        }

        private void LateUpdate()
        {
            if (s_PersistedLayoutDirty && !s_HasPendingCoachUIRestore && !s_IsApplyingCoachUISnapshot)
            {
                SavePersistedCoachUILayout();
            }
        }

        private void OnApplicationFocus(bool hasFocus)
        {
            if (!hasFocus && ShouldPersistLayoutToDisk() && !s_HasPendingCoachUIRestore && !s_IsApplyingCoachUISnapshot)
            {
                SavePersistedCoachUILayout();
            }
        }

        private void OnApplicationQuit()
        {
            if (ShouldPersistLayoutToDisk() && !s_HasPendingCoachUIRestore && !s_IsApplyingCoachUISnapshot)
            {
                SavePersistedCoachUILayout();
            }
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
            if (zenModeOverlay != null)
            {
                if (Application.isPlaying) Destroy(zenModeOverlay);
                else DestroyImmediate(zenModeOverlay);
            }
        }

        public bool IsAppleStudioLayoutActive()
        {
            if (StudioNavigationController.Instance != null) return true;
            return UnityEngine.Object.FindFirstObjectByType<StudioNavigationController>(FindObjectsInactive.Include) != null;
        }

        public void EnsureParkingLotExists()
        {
            ResolveMainCanvas();
            if (mainCanvas == null) return;
            Canvas canvas = mainCanvas;

            if (IsAppleStudioLayoutActive())
            {
                Transform strayLot = canvas.transform.Find("ParkingLot_2x2");
                if (strayLot != null)
                {
                    if (Application.isPlaying) Destroy(strayLot.gameObject);
                    else DestroyImmediate(strayLot.gameObject);
                }
                Transform strayBar = canvas.transform.Find("Global_Toolbar");
                if (strayBar != null)
                {
                    if (Application.isPlaying) Destroy(strayBar.gameObject);
                    else DestroyImmediate(strayBar.gameObject);
                }
                return;
            }

            if (parkingLotContainer == null)
            {
                Transform existingLot = canvas.transform.Find("ParkingLot_2x2");
                if (existingLot != null)
                {
                    parkingLotContainer = existingLot.GetComponent<RectTransform>();
                    foreach (string id in CorePanelIDs)
                    {
                        if (!parkingLotButtons.ContainsKey(id))
                        {
                            string slotId = id;
                            Button existingBtn = existingLot.Find($"Slot_{slotId}")?.GetComponent<Button>();
                            if (existingBtn != null)
                            {
                                existingBtn.onClick.RemoveAllListeners();
                                existingBtn.onClick.AddListener(() => OnParkingSlotClicked(slotId));
                                parkingLotButtons[slotId] = existingBtn;
                            }
                        }
                    }
                }
                else
                {
                    GameObject lotGO = new GameObject("ParkingLot_2x2", typeof(RectTransform), typeof(GridLayoutGroup));
                    lotGO.transform.SetParent(canvas.transform, false);
                    parkingLotContainer = lotGO.GetComponent<RectTransform>();
                    
                    parkingLotContainer.anchorMin = new Vector2(1, 1);
                    parkingLotContainer.anchorMax = new Vector2(1, 1);
                    parkingLotContainer.pivot = new Vector2(1, 1);
                    parkingLotContainer.anchoredPosition = new Vector2(-20, -20);
                    parkingLotContainer.sizeDelta = new Vector2(110, 110); // 50x50 buttons + 10 spacing

                    GridLayoutGroup grid = lotGO.GetComponent<GridLayoutGroup>();
                    grid.cellSize = new Vector2(50, 50);
                    grid.spacing = new Vector2(10, 10);
                    grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
                    grid.constraintCount = 2;

                    foreach (string id in CorePanelIDs)
                    {
                        CreateParkingSlot(id, lotGO.transform);
                    }
                }
            }

            // Always ensure Global Action Toolbar below parking lot is spawned with up-to-date vertical alignment
            SpawnGlobalToolbar(canvas.transform);
        }

                private void CreateParkingSlot(string panelID, Transform parent)
        {
            GameObject slotGO = new GameObject($"Slot_{panelID}", typeof(RectTransform), typeof(Image), typeof(Button));
            slotGO.transform.SetParent(parent, false);
            
            Image img = slotGO.GetComponent<Image>();
            img.color = ModernUITheme.BtnSlateDark;
            ModernUITheme.ApplyCardOutline(slotGO, ModernUITheme.BtnSlateBorder);
            
            string shortName = "UI";
            if (panelID.Contains("Analytics")) shortName = "MA";
            else if (panelID.Contains("Annotation")) shortName = "AT";
            else if (panelID.Contains("Recording")) shortName = "RD";

            GameObject textGO = new GameObject("Text", typeof(RectTransform), typeof(CanvasRenderer), typeof(TMPro.TextMeshProUGUI));
            textGO.transform.SetParent(slotGO.transform, false);
            TMPro.TextMeshProUGUI txt = textGO.GetComponent<TMPro.TextMeshProUGUI>();
            txt.text = shortName;
            txt.color = new Color(0.8f, 0.8f, 0.8f, 0.5f); // subtle text
            txt.alignment = TMPro.TextAlignmentOptions.Center;
            txt.fontSize = 18;
            txt.fontStyle = TMPro.FontStyles.Bold;
            
            RectTransform txtRect = textGO.GetComponent<RectTransform>();
            txtRect.anchorMin = Vector2.zero; txtRect.anchorMax = Vector2.one;
            txtRect.sizeDelta = Vector2.zero;

            Button btn = slotGO.GetComponent<Button>();
            btn.onClick.AddListener(() => OnParkingSlotClicked(panelID));

            // Optional: Icon child for when filled
            GameObject iconGO = new GameObject("Icon", typeof(RectTransform), typeof(Image));
            iconGO.transform.SetParent(slotGO.transform, false);
            RectTransform iconRect = iconGO.GetComponent<RectTransform>();
            iconRect.anchorMin = Vector2.zero; iconRect.anchorMax = Vector2.one;
            iconRect.offsetMin = new Vector2(10,10); iconRect.offsetMax = new Vector2(-10,-10);
            
            Image iconImg = iconGO.GetComponent<Image>();
            iconImg.color = new Color(1,1,1,0); // invisible by default

            parkingLotButtons[panelID] = btn;
        }

        public void SpawnGlobalToolbar(Transform canvasTransform = null)
        {
            if (IsAppleStudioLayoutActive()) return;

            if (canvasTransform == null)
            {
                ResolveMainCanvas();
                if (mainCanvas == null) return;
                canvasTransform = mainCanvas.transform;
            }

            Transform existing = canvasTransform.Find("Global_Toolbar");
            if (existing != null)
            {
                if (Application.isPlaying) Destroy(existing.gameObject);
                else DestroyImmediate(existing.gameObject);
            }

            // Global Action Toolbar aligned vertically into a sleek column directly below the parking lot
            GameObject toolbarGO = new GameObject("Global_Toolbar", typeof(RectTransform), typeof(VerticalLayoutGroup));
            toolbarGO.transform.SetParent(canvasTransform, false);
            RectTransform rect = toolbarGO.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(1, 1); rect.anchorMax = new Vector2(1, 1);
            rect.pivot = new Vector2(1, 1);
            rect.anchoredPosition = new Vector2(-20, -140); // Below parking lot
            rect.sizeDelta = new Vector2(110, 174); // 5 buttons * 30 + 4 * 6 spacing = 174
            
            VerticalLayoutGroup vlg = toolbarGO.GetComponent<VerticalLayoutGroup>();
            vlg.childControlWidth = true;
            vlg.childForceExpandWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandHeight = false;
            vlg.spacing = 6;

            // Fold All Button (HIDE ALL)
            GameObject foldBtnGO = new GameObject("Btn_FoldAll", typeof(RectTransform), typeof(Image), typeof(Button), typeof(LayoutElement));
            foldBtnGO.transform.SetParent(toolbarGO.transform, false);
            var le1 = foldBtnGO.GetComponent<LayoutElement>();
            le1.preferredHeight = 30; le1.minHeight = 26; le1.preferredWidth = 110;
            foldBtnGO.GetComponent<Image>().color = ModernUITheme.BtnSlateDark;
            ModernUITheme.ApplyButtonOutline(foldBtnGO, ModernUITheme.BtnSlateBorder);
            
            GameObject t1 = new GameObject("T", typeof(RectTransform), typeof(TMPro.TextMeshProUGUI));
            t1.transform.SetParent(foldBtnGO.transform, false);
            t1.GetComponent<RectTransform>().anchorMin = Vector2.zero; t1.GetComponent<RectTransform>().anchorMax = Vector2.one;
            t1.GetComponent<RectTransform>().offsetMin = t1.GetComponent<RectTransform>().offsetMax = Vector2.zero;
            var tmp1 = t1.GetComponent<TMPro.TextMeshProUGUI>();
            tmp1.text = "HIDE ALL"; tmp1.color = ModernUITheme.TextPrimary; tmp1.alignment = TMPro.TextAlignmentOptions.Center; tmp1.fontSize = 11; tmp1.fontStyle = TMPro.FontStyles.Bold;
            foldBtnGO.GetComponent<Button>().onClick.AddListener(CollapseAll);

            // Unfold All Button (SHOW ALL)
            GameObject unfoldBtnGO = new GameObject("Btn_UnfoldAll", typeof(RectTransform), typeof(Image), typeof(Button), typeof(LayoutElement));
            unfoldBtnGO.transform.SetParent(toolbarGO.transform, false);
            var le2 = unfoldBtnGO.GetComponent<LayoutElement>();
            le2.preferredHeight = 30; le2.minHeight = 26; le2.preferredWidth = 110;
            unfoldBtnGO.GetComponent<Image>().color = new Color(0.12f, 0.38f, 0.65f, 1f);
            ModernUITheme.ApplyButtonOutline(unfoldBtnGO, new Color(0.2f, 0.5f, 0.8f, 0.45f));
            
            GameObject t2 = new GameObject("T", typeof(RectTransform), typeof(TMPro.TextMeshProUGUI));
            t2.transform.SetParent(unfoldBtnGO.transform, false);
            t2.GetComponent<RectTransform>().anchorMin = Vector2.zero; t2.GetComponent<RectTransform>().anchorMax = Vector2.one;
            t2.GetComponent<RectTransform>().offsetMin = t2.GetComponent<RectTransform>().offsetMax = Vector2.zero;
            var tmp2 = t2.GetComponent<TMPro.TextMeshProUGUI>();
            tmp2.text = "SHOW ALL"; tmp2.color = ModernUITheme.TextPrimary; tmp2.alignment = TMPro.TextAlignmentOptions.Center; tmp2.fontSize = 11; tmp2.fontStyle = TMPro.FontStyles.Bold;
            unfoldBtnGO.GetComponent<Button>().onClick.AddListener(ExpandAll);

            // Tutorial Button (Re-opens the tutorial walkthrough at any time)
            GameObject tutBtnGO = new GameObject("Btn_Tutorial", typeof(RectTransform), typeof(Image), typeof(Button), typeof(LayoutElement));
            tutBtnGO.transform.SetParent(toolbarGO.transform, false);
            var le3 = tutBtnGO.GetComponent<LayoutElement>();
            le3.preferredHeight = 30; le3.minHeight = 26; le3.preferredWidth = 110;
            tutBtnGO.GetComponent<Image>().color = ModernUITheme.BtnSave;
            ModernUITheme.ApplyButtonOutline(tutBtnGO, new Color(0.15f, 0.38f, 0.85f, 0.45f));
            
            GameObject t3 = new GameObject("T", typeof(RectTransform), typeof(TMPro.TextMeshProUGUI));
            t3.transform.SetParent(tutBtnGO.transform, false);
            t3.GetComponent<RectTransform>().anchorMin = Vector2.zero; t3.GetComponent<RectTransform>().anchorMax = Vector2.one;
            t3.GetComponent<RectTransform>().offsetMin = t3.GetComponent<RectTransform>().offsetMax = Vector2.zero;
            var tmp3 = t3.GetComponent<TMPro.TextMeshProUGUI>();
            tmp3.text = "? GUIDE"; tmp3.color = ModernUITheme.TextPrimary; tmp3.alignment = TMPro.TextAlignmentOptions.Center; tmp3.fontSize = 11; tmp3.fontStyle = TMPro.FontStyles.Bold;
            tutBtnGO.GetComponent<Button>().onClick.AddListener(() => {
                if (OnboardingTutorialController.Instance != null)
                {
                    OnboardingTutorialController.Instance.LaunchTutorial(true);
                }
            });

            // Video Editor Scene Button (Navigates directly to Video Editor scene)
            GameObject videoBtnGO = new GameObject("Btn_VideoEditor", typeof(RectTransform), typeof(Image), typeof(Button), typeof(LayoutElement));
            videoBtnGO.transform.SetParent(toolbarGO.transform, false);
            var le4 = videoBtnGO.GetComponent<LayoutElement>();
            le4.preferredHeight = 30; le4.minHeight = 26; le4.preferredWidth = 110;
            videoBtnGO.GetComponent<Image>().color = ModernUITheme.BtnSnapshot;
            ModernUITheme.ApplyButtonOutline(videoBtnGO, new Color(0.39f, 0.28f, 0.75f, 0.5f));

            GameObject t4 = new GameObject("T", typeof(RectTransform), typeof(TMPro.TextMeshProUGUI));
            t4.transform.SetParent(videoBtnGO.transform, false);
            t4.GetComponent<RectTransform>().anchorMin = Vector2.zero; t4.GetComponent<RectTransform>().anchorMax = Vector2.one;
            t4.GetComponent<RectTransform>().offsetMin = t4.GetComponent<RectTransform>().offsetMax = Vector2.zero;
            var tmp4 = t4.GetComponent<TMPro.TextMeshProUGUI>();
            tmp4.text = "VIDEO"; tmp4.color = ModernUITheme.TextPrimary; tmp4.alignment = TMPro.TextAlignmentOptions.Center; tmp4.fontSize = 11; tmp4.fontStyle = TMPro.FontStyles.Bold;
            videoBtnGO.GetComponent<Button>().onClick.AddListener(() => {
                LeSoCo.VideoEditor.VideoEditorController.OpenVideoEditor();
            });

            // Split Screen Button (Navigates directly to Coach & Trainee Split Screen scene)
            GameObject splitBtnGO = new GameObject("Btn_SplitScreen", typeof(RectTransform), typeof(Image), typeof(Button), typeof(LayoutElement));
            splitBtnGO.transform.SetParent(toolbarGO.transform, false);
            var le5 = splitBtnGO.GetComponent<LayoutElement>();
            le5.preferredHeight = 30; le5.minHeight = 26; le5.preferredWidth = 110;
            splitBtnGO.GetComponent<Image>().color = ModernUITheme.BtnCoachActive;
            ModernUITheme.ApplyButtonOutline(splitBtnGO, ModernUITheme.TextAccentGold);

            GameObject t5 = new GameObject("T", typeof(RectTransform), typeof(TMPro.TextMeshProUGUI));
            t5.transform.SetParent(splitBtnGO.transform, false);
            t5.GetComponent<RectTransform>().anchorMin = Vector2.zero; t5.GetComponent<RectTransform>().anchorMax = Vector2.one;
            t5.GetComponent<RectTransform>().offsetMin = t5.GetComponent<RectTransform>().offsetMax = Vector2.zero;
            var tmp5 = t5.GetComponent<TMPro.TextMeshProUGUI>();
            tmp5.text = "SPLIT"; tmp5.color = ModernUITheme.TextPrimary; tmp5.alignment = TMPro.TextAlignmentOptions.Center; tmp5.fontSize = 11; tmp5.fontStyle = TMPro.FontStyles.Bold;
            splitBtnGO.GetComponent<Button>().onClick.AddListener(() => {
                LeSoCo.SplitScreen.CoachTraineeSplitScreenController.OpenSplitScreen();
            });
            TooltipTrigger.SetTooltip(splitBtnGO, "<b>Coach & Trainee Split Screen</b>\nOpen dual side-by-side motion comparison view.");
        }

        public void RegisterDockablePanel(string panelID, DockablePanel panel)
        {
            if (!registeredPanels.ContainsKey(panelID))
            {
                registeredPanels.Add(panelID, panel);
                
                // Assign icon to parking lot if it's a core panel
                if (parkingLotButtons.ContainsKey(panelID))
                {
                    Transform iconT = parkingLotButtons[panelID].transform.Find("Icon");
                    if (iconT != null && panel.panelIcon != null)
                    {
                        Image iconImg = iconT.GetComponent<Image>();
                        iconImg.sprite = panel.panelIcon;
                    }
                }

                defaultPreset.panels.Add(new PanelLayoutData
                {
                    panelID = panelID,
                    position = panel.panelRect.anchoredPosition,
                    isCollapsed = (panel.CurrentState == DockState.Minimized)
                });
            }
        }

        private void OnParkingSlotClicked(string panelID)
        {
            if (registeredPanels.TryGetValue(panelID, out DockablePanel panel))
            {
                if (panel.CurrentState == DockState.Minimized)
                {
                    panel.RestoreFromCornerTab();
                    UpdateParkingSlotVisual(panelID, false);
                }
                else
                {
                    panel.MinimizeToCornerTab();
                    UpdateParkingSlotVisual(panelID, true);
                }
                ScheduleSavePersistedUILayout();
            }
        }

        public void UpdateParkingSlotVisual(string panelID, bool isMinimized)
        {
            if (parkingLotButtons.TryGetValue(panelID, out Button btn))
            {
                Image bg = btn.GetComponent<Image>();
                Image icon = btn.transform.Find("Icon")?.GetComponent<Image>();
                
                if (isMinimized)
                {
                    bg.color = new Color(0.2f, 0.6f, 1f, 1f); // Filled/Active state
                    if (icon != null) icon.color = Color.white;
                }
                else
                {
                    bg.color = new Color(0.2f, 0.2f, 0.2f, 0.5f); // Empty translucent
                    if (icon != null) icon.color = new Color(1,1,1,0); // Hidden
                }
            }
        }

        public void CollapseAll()
        {
            var studioNav = StudioNavigationController.Instance ?? UnityEngine.Object.FindFirstObjectByType<StudioNavigationController>(FindObjectsInactive.Include);
            if (studioNav != null)
            {
                studioNav.SetSideSheetOpen(false);
                studioNav.SetJogPopoverOpen(false);
                ScheduleSavePersistedUILayout();
                return;
            }

            foreach (var kvp in registeredPanels)
            {
                if (System.Array.IndexOf(CorePanelIDs, kvp.Key) >= 0)
                {
                    kvp.Value.MinimizeToCornerTab();
                    UpdateParkingSlotVisual(kvp.Key, true);
                }
            }
            ScheduleSavePersistedUILayout();
        }

        public void ExpandAll()
        {
            var studioNav = StudioNavigationController.Instance ?? UnityEngine.Object.FindFirstObjectByType<StudioNavigationController>(FindObjectsInactive.Include);
            if (studioNav != null)
            {
                studioNav.SetSideSheetOpen(true);
                ScheduleSavePersistedUILayout();
                return;
            }

            foreach (var kvp in registeredPanels)
            {
                if (System.Array.IndexOf(CorePanelIDs, kvp.Key) >= 0)
                {
                    kvp.Value.RestoreFromCornerTab();
                    UpdateParkingSlotVisual(kvp.Key, false);
                }
            }
            ScheduleSavePersistedUILayout();
        }

        public void ToggleZenMode(bool hide)
        {
            IsZenMode = hide;
            ResolveMainCanvas();
            if (mainCanvas != null)
            {
                mainCanvas.enabled = !hide;
            }

            EnsureZenModeOverlay();
            if (zenModeOverlay != null)
            {
                zenModeOverlay.SetActive(hide);
                if (hide)
                {
                    zenModeOverlay.transform.SetAsLastSibling();
                }
            }
            ScheduleSavePersistedUILayout();
        }

        public void ToggleZenMode()
        {
            ToggleZenMode(!IsZenMode);
        }

        public void EnsureZenModeOverlay()
        {
            if (zenModeOverlay != null && unhideButton != null) return;

            ResolveMainCanvas();

            GameObject existingGO = GameObject.Find("ZenMode_Overlay");
            if (existingGO != null)
            {
                zenModeOverlay = existingGO;
                unhideButton = existingGO.GetComponentInChildren<Button>(true);
                if (unhideButton != null)
                {
                    unhideButton.onClick.RemoveAllListeners();
                    unhideButton.onClick.AddListener(() => ToggleZenMode(false));
                }
                zenModeOverlay.SetActive(IsZenMode);
                return;
            }

            // Create ZenMode_Overlay root canvas (independent of mainCanvas so mainCanvas.enabled=false won't disable it)
            zenModeOverlay = new GameObject("ZenMode_Overlay", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            zenModeOverlay.transform.SetParent(null, false);

            Canvas zenCanvas = zenModeOverlay.GetComponent<Canvas>();
            zenCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            zenCanvas.sortingOrder = 999;

            ModernUITheme.ConfigureCanvasFor4K(zenCanvas, 0.82f);

            // Create Unhide Button (Apple Dark Pro floating glass pill)
            GameObject btnGO = new GameObject("Unhide_Btn", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
            btnGO.transform.SetParent(zenModeOverlay.transform, false);

            RectTransform btnRect = btnGO.GetComponent<RectTransform>();
            btnRect.anchorMin = new Vector2(1, 1);
            btnRect.anchorMax = new Vector2(1, 1);
            btnRect.pivot = new Vector2(1, 1);
            btnRect.anchoredPosition = new Vector2(-24, -18);
            btnRect.sizeDelta = new Vector2(210, 40);

            ModernUITheme.ApplyApplePill(btnGO, ModernUITheme.AppleGlassElevated, ModernUITheme.AppleGlassBorder);

            var shadow = btnGO.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.45f);
            shadow.effectDistance = new Vector2(0, -4);

            unhideButton = btnGO.GetComponent<Button>();
            ColorBlock cb = unhideButton.colors;
            cb.normalColor = Color.white;
            cb.highlightedColor = new Color(1.12f, 1.12f, 1.15f, 1f);
            cb.pressedColor = new Color(0.85f, 0.85f, 0.90f, 1f);
            cb.selectedColor = Color.white;
            unhideButton.colors = cb;
            unhideButton.onClick.AddListener(() => ToggleZenMode(false));

            // Create Text inside button
            GameObject textGO = new GameObject("Text", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
            textGO.transform.SetParent(btnGO.transform, false);
            RectTransform txtRect = textGO.GetComponent<RectTransform>();
            txtRect.anchorMin = Vector2.zero;
            txtRect.anchorMax = Vector2.one;
            txtRect.offsetMin = Vector2.zero;
            txtRect.offsetMax = Vector2.zero;

            TextMeshProUGUI tmp = textGO.GetComponent<TextMeshProUGUI>();
            if (mainCanvas != null)
            {
                var sampleTmp = mainCanvas.GetComponentInChildren<TextMeshProUGUI>(true);
                if (sampleTmp != null && sampleTmp.font != null)
                {
                    tmp.font = sampleTmp.font;
                }
            }
            tmp.text = "Show Controls  \u00B7  Esc";
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.fontSize = 13;
            tmp.fontStyle = FontStyles.Bold;
            tmp.color = ModernUITheme.AppleTextPrimary;
            ModernUITheme.ApplyCrispSDFText(tmp);

            // Start deactivated unless already in Zen Mode
            zenModeOverlay.SetActive(IsZenMode);
        }

        // --- SAVING & LOADING ---

        public void SavePreset(string presetName)
        {
            UIPreset newPreset = new UIPreset { presetName = presetName };
            foreach (var kvp in registeredPanels)
            {
                newPreset.panels.Add(new PanelLayoutData
                {
                    panelID = kvp.Key,
                    position = kvp.Value.panelRect.anchoredPosition,
                    isCollapsed = (kvp.Value.CurrentState == DockState.Minimized)
                });
            }

            string json = JsonUtility.ToJson(newPreset, true);
            string path = Path.Combine(Application.persistentDataPath, $"UIPreset_{presetName}.json");
            File.WriteAllText(path, json);
        }

        public void LoadPreset(string presetName)
        {
            string path = Path.Combine(Application.persistentDataPath, $"UIPreset_{presetName}.json");
            if (File.Exists(path))
            {
                string json = File.ReadAllText(path);
                UIPreset preset = JsonUtility.FromJson<UIPreset>(json);
                ApplyPreset(preset);
            }
        }

        public void DeletePreset(string presetName)
        {
            string path = Path.Combine(Application.persistentDataPath, $"UIPreset_{presetName}.json");
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }

        public void ResetToDefault()
        {
            if (IsZenMode) ToggleZenMode(false);
            ApplyPreset(defaultPreset);
            ClearPersistedCoachUILayout();
        }

        private void ApplyPreset(UIPreset preset)
        {
            if (IsZenMode) ToggleZenMode(false);
            foreach (var data in preset.panels)
            {
                if (registeredPanels.TryGetValue(data.panelID, out DockablePanel panel))
                {
                    if (data.isCollapsed && panel.CurrentState != DockState.Minimized)
                    {
                        panel.MinimizeToCornerTab();
                        UpdateParkingSlotVisual(data.panelID, true);
                    }
                    else if (!data.isCollapsed && panel.CurrentState == DockState.Minimized)
                    {
                        panel.RestoreFromCornerTab();
                        UpdateParkingSlotVisual(data.panelID, false);
                    }

                    if (panel.CurrentState == DockState.Floating)
                    {
                        panel.panelRect.anchoredPosition = data.position;
                        panel.ClampToScreen();
                    }
                }
            }
            ScheduleSavePersistedUILayout();
        }

        // --- STANDALONE (.EXE ONLY) PERSISTENT UI PREFERENCES ---

        public static bool SavePersistedCoachUILayout()
        {
            if (!ShouldPersistLayoutToDisk()) return false;
            if (s_IsApplyingCoachUISnapshot || s_HasPendingCoachUIRestore) return false;

            CoachUISessionSnapshot layoutSnapshot = CaptureCoachUISnapshotInternal(includeSessionState: false, out bool blockedBySubScene);
            if (blockedBySubScene || layoutSnapshot == null || ((layoutSnapshot.panels == null || layoutSnapshot.panels.Count == 0) && !layoutSnapshot.hasStudioNavState))
            {
                return false;
            }

            try
            {
                string path = GetPersistedUILayoutFilePath();
                string dir = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                {
                    Directory.CreateDirectory(dir);
                }

                string json = JsonUtility.ToJson(layoutSnapshot, true);
                File.WriteAllText(path, json);
                s_PersistedLayoutDirty = false;
                return true;
            }
            catch (System.Exception ex)
            {
                Debug.LogWarning($"[WorkspaceManager] Failed to save standalone UI layout: {ex.Message}");
                return false;
            }
        }

        public static bool TryLoadPersistedCoachUILayout(out CoachUISessionSnapshot snapshot)
        {
            snapshot = null;
            if (!ShouldPersistLayoutToDisk()) return false;

            try
            {
                string path = GetPersistedUILayoutFilePath();
                if (string.IsNullOrEmpty(path) || !File.Exists(path)) return false;

                string json = File.ReadAllText(path);
                if (string.IsNullOrWhiteSpace(json)) return false;

                CoachUISessionSnapshot loaded = JsonUtility.FromJson<CoachUISessionSnapshot>(json);
                if (loaded == null || ((loaded.panels == null || loaded.panels.Count == 0) && !loaded.hasStudioNavState)) return false;

                // Strip any transient session fields so fresh .exe launches only restore fixed UI preferences
                loaded.hasDashboardState = false;
                loaded.hasAnnotationToolboxDraft = false;
                loaded.hasCameraState = false;
                loaded.newPresetDraft = string.Empty;

                snapshot = loaded;
                return true;
            }
            catch (System.Exception ex)
            {
                Debug.LogWarning($"[WorkspaceManager] Failed to load standalone UI layout: {ex.Message}");
                return false;
            }
        }

        public static void ClearPersistedCoachUILayout()
        {
            s_PersistedLayoutDirty = false;
            if (!ShouldPersistLayoutToDisk()) return;

            try
            {
                string path = GetPersistedUILayoutFilePath();
                if (!string.IsNullOrEmpty(path) && File.Exists(path))
                {
                    File.Delete(path);
                }
            }
            catch (System.Exception ex)
            {
                Debug.LogWarning($"[WorkspaceManager] Failed to delete standalone UI layout: {ex.Message}");
            }
        }

        // --- COACH UI SESSION SNAPSHOT & RESTORE (ACROSS SPLIT VIEW / MOTION EDITOR) ---

        public static string GetPanelSnapshotKey(DockablePanel panel)
        {
            if (panel == null) return string.Empty;
            string id = panel.panelID ?? string.Empty;
            string name = panel.gameObject != null ? panel.gameObject.name : string.Empty;
            return $"{id}::{name}";
        }

        public static CoachUISessionSnapshot CaptureCoachUISnapshot(bool markPendingRestore = true)
        {
            CoachUISessionSnapshot snapshot = CaptureCoachUISnapshotInternal(includeSessionState: true, out bool blockedBySubScene);
            if (blockedBySubScene)
            {
                if (markPendingRestore && s_CapturedCoachUISnapshot != null)
                {
                    s_HasPendingCoachUIRestore = true;
                }
                return s_CapturedCoachUISnapshot;
            }

            if (snapshot == null)
            {
                return s_CapturedCoachUISnapshot;
            }

            s_CapturedCoachUISnapshot = snapshot;
            if (markPendingRestore)
            {
                s_HasPendingCoachUIRestore = true;
            }

            if (ShouldPersistLayoutToDisk() && !s_IsApplyingCoachUISnapshot)
            {
                SavePersistedCoachUILayout();
            }

            return snapshot;
        }

        private static CoachUISessionSnapshot CaptureCoachUISnapshotInternal(bool includeSessionState, out bool blockedBySubScene)
        {
            blockedBySubScene = false;
            Scene activeScene = SceneManager.GetActiveScene();
            string sceneName = activeScene.name ?? string.Empty;

            // Never overwrite the Coach UI snapshot if already inside VideoEditor or SplitScreen
            if (sceneName == "VideoEditor" ||
                sceneName == LeSoCo.SplitScreen.CoachTraineeSplitScreenController.SPLIT_SCREEN_SCENE_NAME)
            {
                blockedBySubScene = true;
                return null;
            }

            var allPanels = UnityEngine.Object.FindObjectsByType<DockablePanel>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            var dash = UnityEngine.Object.FindFirstObjectByType<RecordingDashboardPanel>(FindObjectsInactive.Include);
            var studioNav = StudioNavigationController.Instance ?? UnityEngine.Object.FindFirstObjectByType<StudioNavigationController>(FindObjectsInactive.Include);

            if ((allPanels == null || allPanels.Length == 0) && Instance == null && dash == null && studioNav == null)
            {
                return null;
            }

            var snapshot = new CoachUISessionSnapshot
            {
                sceneName = sceneName,
                isZenMode = Instance != null && Instance.IsZenMode
            };

            if (studioNav != null)
            {
                snapshot.hasStudioNavState = true;
                snapshot.activeStudioTabIndex = (int)studioNav.ActiveTab;
                snapshot.isSideSheetOpen = studioNav.IsSideSheetOpen;
                snapshot.isJogPopoverOpen = studioNav.IsJogPopoverOpen;
            }

            if (allPanels != null)
            {
                for (int i = 0; i < allPanels.Length; i++)
                {
                    DockablePanel panel = allPanels[i];
                    if (panel == null) continue;
                    if (panel.panelRect == null) panel.panelRect = panel.GetComponent<RectTransform>();
                    if (panel.panelRect == null) continue;

                    float capturedExpandedWidth = panel.expandedWidth;
                    if (panel.panelRect.anchorMin.x == panel.panelRect.anchorMax.x && panel.panelRect.sizeDelta.x > 0f)
                    {
                        capturedExpandedWidth = panel.panelRect.sizeDelta.x;
                    }

                    float capturedExpandedHeight = panel.expandedHeight;
                    if (!panel.IsFolded &&
                        panel.panelRect.anchorMin.y == panel.panelRect.anchorMax.y &&
                        panel.panelRect.sizeDelta.y > panel.foldedHeight)
                    {
                        capturedExpandedHeight = panel.panelRect.sizeDelta.y;
                    }

                    snapshot.panels.Add(new DockablePanelSnapshot
                    {
                        panelKey = GetPanelSnapshotKey(panel),
                        panelID = panel.panelID ?? string.Empty,
                        objectName = panel.gameObject.name,
                        anchoredPosition = panel.panelRect.anchoredPosition,
                        sizeDelta = panel.panelRect.sizeDelta,
                        expandedWidth = capturedExpandedWidth,
                        expandedHeight = capturedExpandedHeight,
                        foldedHeight = panel.foldedHeight,
                        dockState = panel.CurrentState,
                        isFolded = panel.IsFolded,
                        snappedSide = panel.SnappedSide,
                        parentPanelKey = panel.parentPanel != null ? GetPanelSnapshotKey(panel.parentPanel) : string.Empty,
                        siblingIndex = panel.transform.GetSiblingIndex()
                    });
                }
            }

            var allSubPanels = UnityEngine.Object.FindObjectsByType<SubPanelSlider>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            if (allSubPanels != null)
            {
                for (int i = 0; i < allSubPanels.Length; i++)
                {
                    SubPanelSlider slider = allSubPanels[i];
                    if (slider == null) continue;
                    if (slider.panelRect == null) slider.panelRect = slider.GetComponent<RectTransform>();

                    float subExpHeight = slider.expandedHeight;
                    if (!slider.IsFolded && slider.panelRect != null && slider.panelRect.sizeDelta.y > slider.foldedHeight)
                    {
                        subExpHeight = slider.panelRect.sizeDelta.y;
                    }

                    snapshot.subPanels.Add(new SubPanelSliderSnapshot
                    {
                        objectName = slider.gameObject.name,
                        isVisible = slider.IsVisible,
                        isFolded = slider.IsFolded,
                        expandedHeight = subExpHeight,
                        foldedHeight = slider.foldedHeight,
                        anchoredPosY = slider.panelRect != null ? slider.panelRect.anchoredPosition.y : 0f
                    });
                }
            }

            var wsMenu = UnityEngine.Object.FindFirstObjectByType<WorkspaceMenuController>(FindObjectsInactive.Include);
            if (wsMenu != null)
            {
                snapshot.hasWorkspaceMenuState = true;
                if (wsMenu.presetDropdown != null &&
                    wsMenu.presetDropdown.options != null &&
                    wsMenu.presetDropdown.value >= 0 &&
                    wsMenu.presetDropdown.value < wsMenu.presetDropdown.options.Count)
                {
                    snapshot.selectedPresetName = wsMenu.presetDropdown.options[wsMenu.presetDropdown.value].text;
                }
                snapshot.newPresetDraft = includeSessionState && wsMenu.newPresetInput != null
                    ? wsMenu.newPresetInput.text
                    : string.Empty;
            }

            if (!includeSessionState)
            {
                return snapshot;
            }

            var replayMgr = UnityEngine.Object.FindFirstObjectByType<ReplayManager>(FindObjectsInactive.Include);
            if (dash != null || replayMgr != null)
            {
                snapshot.hasDashboardState = true;
                if (dash != null)
                {
                    snapshot.targetMode = dash.currentTargetMode;
                    snapshot.hadAnyMotionOnDeparture = dash.HasCoachMotionData() || dash.HasTraineeMotionData();
                    snapshot.titleInputDraft = dash.titleInput != null ? dash.titleInput.text : string.Empty;
                    snapshot.athleteInputDraft = dash.athleteInput != null ? dash.athleteInput.text : string.Empty;
                }
                if (replayMgr != null)
                {
                    snapshot.isSideBySide = replayMgr.isSideBySide;
                    snapshot.showingRawData = replayMgr.showingRawData;
                    snapshot.playbackSpeedMultiplier = replayMgr.playbackSpeedMultiplier;
                }
            }

            var toolbox = UnityEngine.Object.FindFirstObjectByType<AnnotationToolboxPanel>(FindObjectsInactive.Include);
            var annoMgr = UnityEngine.Object.FindFirstObjectByType<AnnotationManager>(FindObjectsInactive.Include);
            if (toolbox != null && (annoMgr == null || !annoMgr.IsEditingAnnotation))
            {
                snapshot.hasAnnotationToolboxDraft = true;
                snapshot.annotationTitleDraft = toolbox.titleInput != null ? toolbox.titleInput.text : string.Empty;
                snapshot.annotationCommentDraft = toolbox.commentInput != null ? toolbox.commentInput.text : string.Empty;
            }

            var orbitCam = UnityEngine.Object.FindFirstObjectByType<CoachOrbitCamera>(FindObjectsInactive.Include);
            if (orbitCam != null)
            {
                orbitCam.CaptureCameraState(out float yaw, out float pitch, out float dist, out Vector3 focusOffset);
                snapshot.hasCameraState = true;
                snapshot.cameraYaw = yaw;
                snapshot.cameraPitch = pitch;
                snapshot.cameraDistance = dist;
                snapshot.cameraFocusOffset = focusOffset;
            }

            return snapshot;
        }

        public static bool ApplyCapturedCoachUISnapshotIfPending(bool consumePendingFlag = false, bool applyCameraState = true)
        {
            if (!s_HasPendingCoachUIRestore || s_CapturedCoachUISnapshot == null)
            {
                return false;
            }

            ApplyCapturedCoachUISnapshot(s_CapturedCoachUISnapshot, applyCameraState);

            if (consumePendingFlag)
            {
                s_HasPendingCoachUIRestore = false;
            }

            return true;
        }

        public static void ApplyCapturedCoachUISnapshot(CoachUISessionSnapshot snapshot, bool applyCameraState = true)
        {
            if (snapshot == null) return;

            bool prevApplying = s_IsApplyingCoachUISnapshot;
            s_IsApplyingCoachUISnapshot = true;
            try
            {
            if (Instance == null)
            {
                Instance = UnityEngine.Object.FindFirstObjectByType<WorkspaceManager>(FindObjectsInactive.Include);
            }
            if (Instance != null)
            {
                Instance.EnsureParkingLotExists();
            }

            // 1. Restore SubPanelSliders (e.g. JVC_SubPanel) BEFORE DockablePanels so JVC bounds/visibility are exact without double-pushing right-snapped panels
            if (snapshot.subPanels != null && snapshot.subPanels.Count > 0)
            {
                var liveSubPanels = UnityEngine.Object.FindObjectsByType<SubPanelSlider>(FindObjectsInactive.Include, FindObjectsSortMode.None);
                for (int i = 0; i < snapshot.subPanels.Count; i++)
                {
                    SubPanelSliderSnapshot subSnap = snapshot.subPanels[i];
                    if (subSnap == null) continue;

                    SubPanelSlider matchedSlider = null;
                    for (int j = 0; j < liveSubPanels.Length; j++)
                    {
                        if (liveSubPanels[j] != null && liveSubPanels[j].gameObject.name == subSnap.objectName)
                        {
                            matchedSlider = liveSubPanels[j];
                            break;
                        }
                    }
                    if (matchedSlider == null && snapshot.subPanels.Count == 1 && liveSubPanels.Length == 1)
                    {
                        matchedSlider = liveSubPanels[0];
                    }

                    if (matchedSlider != null)
                    {
                        matchedSlider.RestoreStateImmediate(
                            subSnap.isVisible,
                            subSnap.isFolded,
                            subSnap.expandedHeight,
                            subSnap.foldedHeight,
                            subSnap.anchoredPosY);
                    }
                }

                var jvcToggles = UnityEngine.Object.FindObjectsByType<JVCTabToggle>(FindObjectsInactive.Include, FindObjectsSortMode.None);
                for (int i = 0; i < jvcToggles.Length; i++)
                {
                    if (jvcToggles[i] != null)
                    {
                        jvcToggles[i].FindSlider();
                        jvcToggles[i].UpdateVisual();
                    }
                }
            }

            // 2. Restore DockablePanels (positions, dimensions, fold states, pin/minimized states, snap hierarchy, parking lot, Z-order)
            if (snapshot.panels != null && snapshot.panels.Count > 0)
            {
                var livePanels = UnityEngine.Object.FindObjectsByType<DockablePanel>(FindObjectsInactive.Include, FindObjectsSortMode.None);
                var keyToPanel = new Dictionary<string, DockablePanel>();
                var snapMatches = new List<(DockablePanel panel, DockablePanelSnapshot snap)>();
                var usedPanels = new HashSet<DockablePanel>();

                // Initialize all live panels first so Factory Default preset captures original scene positions
                for (int i = 0; i < livePanels.Length; i++)
                {
                    if (livePanels[i] != null)
                    {
                        livePanels[i].EnsureInitialized();
                    }
                }

                for (int i = 0; i < snapshot.panels.Count; i++)
                {
                    DockablePanelSnapshot pSnap = snapshot.panels[i];
                    if (pSnap == null) continue;

                    DockablePanel match = FindMatchingDockablePanel(pSnap, livePanels, usedPanels);
                    if (match != null)
                    {
                        usedPanels.Add(match);
                        if (!string.IsNullOrEmpty(pSnap.panelKey))
                        {
                            keyToPanel[pSnap.panelKey] = match;
                        }
                        snapMatches.Add((match, pSnap));
                    }
                }

                // Clear snap links cleanly without separation offsets
                for (int i = 0; i < snapMatches.Count; i++)
                {
                    snapMatches[i].panel.ClearSnapLinksForRestore();
                }

                // Reconstruct parent/child snap hierarchy
                for (int i = 0; i < snapMatches.Count; i++)
                {
                    var (panel, pSnap) = snapMatches[i];
                    if (!string.IsNullOrEmpty(pSnap.parentPanelKey) &&
                        keyToPanel.TryGetValue(pSnap.parentPanelKey, out DockablePanel parentPanel) &&
                        parentPanel != panel)
                    {
                        panel.SetSnapLinkForRestore(parentPanel, pSnap.snappedSide);
                    }
                }

                // Apply layout, fold, dock state, active state, leader highlights, and parking lot slot visuals
                for (int i = 0; i < snapMatches.Count; i++)
                {
                    var (panel, pSnap) = snapMatches[i];
                    panel.RestoreLayoutStateImmediate(pSnap);
                    if (Instance != null && !string.IsNullOrEmpty(panel.panelID))
                    {
                        Instance.UpdateParkingSlotVisual(panel.panelID, pSnap.dockState == DockState.Minimized);
                    }
                }

                for (int i = 0; i < snapMatches.Count; i++)
                {
                    snapMatches[i].panel.UpdateLeaderOutline();
                }

                // Restore relative sibling Z-order per parent transform without shifting non-panel siblings
                RestoreSiblingOrder(snapMatches);
            }

            // 2.5 Restore Apple Studio Navigation State (Active Tab, Side Sheet Open, Jog Popover)
            if (snapshot.hasStudioNavState)
            {
                var studioNav = StudioNavigationController.Instance ?? UnityEngine.Object.FindFirstObjectByType<StudioNavigationController>(FindObjectsInactive.Include);
                if (studioNav != null)
                {
                    studioNav.RestoreStateImmediate(
                        snapshot.activeStudioTabIndex,
                        snapshot.isSideSheetOpen,
                        snapshot.isJogPopoverOpen);
                }
            }

            // 3. Restore Zen Mode
            if (Instance != null && Instance.IsZenMode != snapshot.isZenMode)
            {
                Instance.ToggleZenMode(snapshot.isZenMode);
            }

            // 4. Restore WorkspaceMenuController preset selection & draft input
            if (snapshot.hasWorkspaceMenuState)
            {
                var wsMenu = UnityEngine.Object.FindFirstObjectByType<WorkspaceMenuController>(FindObjectsInactive.Include);
                if (wsMenu != null)
                {
                    if (wsMenu.newPresetInput != null && !string.IsNullOrEmpty(snapshot.newPresetDraft))
                    {
                        wsMenu.newPresetInput.SetTextWithoutNotify(snapshot.newPresetDraft);
                    }
                    if (wsMenu.presetDropdown != null &&
                        wsMenu.presetDropdown.options != null &&
                        !string.IsNullOrEmpty(snapshot.selectedPresetName))
                    {
                        for (int i = 0; i < wsMenu.presetDropdown.options.Count; i++)
                        {
                            if (wsMenu.presetDropdown.options[i].text == snapshot.selectedPresetName)
                            {
                                wsMenu.presetDropdown.SetValueWithoutNotify(i);
                                wsMenu.presetDropdown.RefreshShownValue();
                                break;
                            }
                        }
                    }
                }
            }

            // 5. Restore RecordingDashboardPanel / ReplayManager / ReplayControllerPanel UI toggles & drafts
            if (snapshot.hasDashboardState)
            {
                var dash = UnityEngine.Object.FindFirstObjectByType<RecordingDashboardPanel>(FindObjectsInactive.Include);
                var replayMgr = UnityEngine.Object.FindFirstObjectByType<ReplayManager>(FindObjectsInactive.Include);
                var replayCtrl = UnityEngine.Object.FindFirstObjectByType<ReplayControllerPanel>(FindObjectsInactive.Include);

                if (replayMgr != null)
                {
                    if (!Mathf.Approximately(snapshot.playbackSpeedMultiplier, 0f))
                    {
                        replayMgr.playbackSpeedMultiplier = snapshot.playbackSpeedMultiplier;
                    }

                    if (replayMgr.showingRawData != snapshot.showingRawData)
                    {
                        replayMgr.ToggleRawDataView(snapshot.showingRawData);
                    }

                    if (replayCtrl != null && replayCtrl.rawDataToggle != null)
                    {
                        replayCtrl.rawDataToggle.SetIsOnWithoutNotify(snapshot.showingRawData);
                    }
                }

                if (dash != null)
                {
                    bool hasAnyMotionNow = dash.HasCoachMotionData() || dash.HasTraineeMotionData();
                    if (!hasAnyMotionNow && !snapshot.hadAnyMotionOnDeparture)
                    {
                        if (dash.titleInput != null && !string.IsNullOrEmpty(snapshot.titleInputDraft))
                        {
                            dash.titleInput.SetTextWithoutNotify(snapshot.titleInputDraft);
                        }
                        if (dash.athleteInput != null && !string.IsNullOrEmpty(snapshot.athleteInputDraft))
                        {
                            dash.athleteInput.SetTextWithoutNotify(snapshot.athleteInputDraft);
                        }
                    }

                    if (replayMgr != null &&
                        dash.currentTargetMode == RecordingDashboardPanel.RecordTargetMode.Trainee &&
                        dash.HasCoachMotionData() &&
                        dash.HasTraineeMotionData())
                    {
                        if (replayMgr.isSideBySide != snapshot.isSideBySide)
                        {
                            replayMgr.ToggleSideBySideView();
                        }
                    }
                    dash.UpdateModeButtonVisuals();
                }
            }

            // 6. Restore AnnotationToolboxPanel draft text if user was not editing an existing published note
            if (snapshot.hasAnnotationToolboxDraft)
            {
                var toolbox = UnityEngine.Object.FindFirstObjectByType<AnnotationToolboxPanel>(FindObjectsInactive.Include);
                var annoMgr = UnityEngine.Object.FindFirstObjectByType<AnnotationManager>(FindObjectsInactive.Include);
                if (toolbox != null && (annoMgr == null || !annoMgr.IsEditingAnnotation))
                {
                    if (toolbox.titleInput != null && !string.IsNullOrEmpty(snapshot.annotationTitleDraft))
                    {
                        toolbox.titleInput.SetTextWithoutNotify(snapshot.annotationTitleDraft);
                    }
                    if (toolbox.commentInput != null && !string.IsNullOrEmpty(snapshot.annotationCommentDraft))
                    {
                        toolbox.commentInput.SetTextWithoutNotify(snapshot.annotationCommentDraft);
                    }
                }
            }

            // 7. Restore CoachOrbitCamera viewport angle, zoom distance, and pan focus offset
            if (applyCameraState && snapshot.hasCameraState)
            {
                var orbitCam = UnityEngine.Object.FindFirstObjectByType<CoachOrbitCamera>(FindObjectsInactive.Include);
                if (orbitCam != null)
                {
                    orbitCam.RestoreCameraState(
                        snapshot.cameraYaw,
                        snapshot.cameraPitch,
                        snapshot.cameraDistance,
                        snapshot.cameraFocusOffset);
                }
            }
            }
            finally
            {
                s_IsApplyingCoachUISnapshot = prevApplying;
            }
        }

        private static DockablePanel FindMatchingDockablePanel(
            DockablePanelSnapshot pSnap,
            DockablePanel[] livePanels,
            HashSet<DockablePanel> usedPanels)
        {
            if (pSnap == null || livePanels == null) return null;

            // 1. Exact composite key match (panelID::objectName)
            for (int i = 0; i < livePanels.Length; i++)
            {
                var candidate = livePanels[i];
                if (candidate == null || usedPanels.Contains(candidate)) continue;
                if (GetPanelSnapshotKey(candidate) == pSnap.panelKey)
                {
                    return candidate;
                }
            }

            // 2. Exact objectName match
            if (!string.IsNullOrEmpty(pSnap.objectName))
            {
                for (int i = 0; i < livePanels.Length; i++)
                {
                    var candidate = livePanels[i];
                    if (candidate == null || usedPanels.Contains(candidate)) continue;
                    if (candidate.gameObject.name == pSnap.objectName)
                    {
                        return candidate;
                    }
                }
            }

            // 3. Unique panelID fallback
            if (!string.IsNullOrEmpty(pSnap.panelID))
            {
                for (int i = 0; i < livePanels.Length; i++)
                {
                    var candidate = livePanels[i];
                    if (candidate == null || usedPanels.Contains(candidate)) continue;
                    if (candidate.panelID == pSnap.panelID)
                    {
                        return candidate;
                    }
                }
            }

            return null;
        }

        private static void RestoreSiblingOrder(List<(DockablePanel panel, DockablePanelSnapshot snap)> snapMatches)
        {
            if (snapMatches == null || snapMatches.Count <= 1) return;

            var byParent = new Dictionary<Transform, List<(DockablePanel panel, DockablePanelSnapshot snap)>>();
            for (int i = 0; i < snapMatches.Count; i++)
            {
                Transform parent = snapMatches[i].panel != null ? snapMatches[i].panel.transform.parent : null;
                if (parent == null) continue;

                if (!byParent.TryGetValue(parent, out var group))
                {
                    group = new List<(DockablePanel panel, DockablePanelSnapshot snap)>();
                    byParent[parent] = group;
                }
                group.Add(snapMatches[i]);
            }

            foreach (var kvp in byParent)
            {
                Transform parent = kvp.Key;
                var group = kvp.Value;
                if (group.Count <= 1) continue;

                group.Sort((a, b) => a.snap.siblingIndex.CompareTo(b.snap.siblingIndex));

                var matchedSet = new HashSet<Transform>();
                for (int i = 0; i < group.Count; i++)
                {
                    matchedSet.Add(group[i].panel.transform);
                }

                int childCount = parent.childCount;
                var orderedChildren = new List<Transform>(childCount);
                int groupIdx = 0;

                for (int i = 0; i < childCount; i++)
                {
                    Transform child = parent.GetChild(i);
                    if (matchedSet.Contains(child))
                    {
                        orderedChildren.Add(group[groupIdx++].panel.transform);
                    }
                    else
                    {
                        orderedChildren.Add(child);
                    }
                }

                for (int i = 0; i < orderedChildren.Count; i++)
                {
                    if (orderedChildren[i].GetSiblingIndex() != i)
                    {
                        orderedChildren[i].SetSiblingIndex(i);
                    }
                }
            }
        }
    }

    [DefaultExecutionOrder(900)]
    internal sealed class CoachUISessionRestorer : MonoBehaviour
    {
        private void Start()
        {
            if (WorkspaceManager.HasPendingCoachUIRestore && WorkspaceManager.CapturedCoachUISnapshot != null)
            {
                WorkspaceManager.ApplyCapturedCoachUISnapshotIfPending(consumePendingFlag: false, applyCameraState: true);
                StartCoroutine(DeferredFinalizeRestore());
            }
            else
            {
                Destroy(this);
            }
        }

        private System.Collections.IEnumerator DeferredFinalizeRestore()
        {
            yield return null;
            WorkspaceManager.ApplyCapturedCoachUISnapshotIfPending(consumePendingFlag: true, applyCameraState: false);
            Destroy(this);
        }
    }
}

