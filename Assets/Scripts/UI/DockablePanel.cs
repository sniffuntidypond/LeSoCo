using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using TMPro;

namespace LeSoCo.UI
{
    public enum DockState { Floating, Pinned, Unpinned, Minimized }
    public enum SnapSide { None, Right, Left, Bottom, Top }

    public class DockablePanel : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler, UnityEngine.EventSystems.IPointerDownHandler
    {
        public string panelID = "Panel_01";
        public string panelTitle = "PANEL";
        public Sprite panelIcon; 

        public RectTransform panelRect;
        public GameObject contentContainer;
        public GameObject headerContainer;

        public DockState CurrentState { get; private set; } = DockState.Floating;
        public bool IsFolded { get; private set; } = false;
        public bool IsRightSnapped => SnappedSide == SnapSide.Right;
        public SnapSide SnappedSide { get; private set; } = SnapSide.None;
        
        public float expandedHeight = 500f;
        
        public float expandedWidth = 400f;
        public float foldedHeight = 45f;
        
        [Header("Snapping & Attachment")]
        public bool allowSnapping = true;

        public bool IsTimeline()
        {
            if (panelID == "Timeline_01") return true;
            if (!string.IsNullOrEmpty(panelTitle) && panelTitle.Equals("TIMELINE", System.StringComparison.OrdinalIgnoreCase)) return true;
            if (gameObject != null && gameObject.name.Contains("Timeline")) return true;
            return false;
        }

        public bool CanSnapOrAttach => allowSnapping && !IsTimeline();
        
        private Canvas canvas;
        private Image backgroundImage;

        // Group Management
        public DockablePanel parentPanel;
        public List<DockablePanel> childPanels = new List<DockablePanel>();
        private UnityEngine.UI.Outline leaderOutline;
        private TextMeshProUGUI toggleText;
        private bool isInitialized = false;

        private void Awake()
        {
            if (panelRect == null) panelRect = GetComponent<RectTransform>();
            canvas = GetComponentInParent<Canvas>();
            backgroundImage = GetComponent<Image>();
            
            if (panelRect != null && expandedHeight > 0)
            {
                if (panelRect.anchorMin.x == panelRect.anchorMax.x)
                {
                    panelRect.sizeDelta = new Vector2(expandedWidth, panelRect.sizeDelta.y);
                }
                if (panelRect.anchorMin.y == panelRect.anchorMax.y)
                {
                    panelRect.sizeDelta = new Vector2(panelRect.sizeDelta.x, expandedHeight);
                }
            }
        }

        private void Start()
        {
            bool wasAlreadyInitialized = isInitialized;
            EnsureInitialized();

            if (!wasAlreadyInitialized && parentPanel == null && CurrentState != DockState.Minimized)
            {
                ClampToScreen();
            }
        }

        public void EnsureInitialized()
        {
            if (isInitialized) return;

            if (panelRect == null) panelRect = GetComponent<RectTransform>();
            if (canvas == null) canvas = GetComponentInParent<Canvas>();
            if (backgroundImage == null) backgroundImage = GetComponent<Image>();

            DockingManager.Instance?.RegisterPanel(this);
            WorkspaceManager.Instance?.RegisterDockablePanel(panelID, this);

            // Ensure Timeline is unpinned/floating and cannot be attached to other panels
            if (IsTimeline())
            {
                allowSnapping = false;
                if (parentPanel != null)
                {
                    DetachFromParent(false);
                }
                if (childPanels != null && childPanels.Count > 0)
                {
                    for (int i = childPanels.Count - 1; i >= 0; i--)
                    {
                        if (childPanels[i] != null) childPanels[i].DetachFromParent(false);
                    }
                    childPanels.Clear();
                }
                if (CurrentState == DockState.Pinned)
                {
                    ChangeState(DockState.Floating);
                }
            }

            SetupHeaderControls();
            ApplyModernPanelStyling();
            isInitialized = true;
        }

        private void LateUpdate()
        {
            if (parentPanel == null && CurrentState != DockState.Minimized && gameObject.activeInHierarchy)
            {
                ClampToScreen();
            }
        }

        public void ApplyModernPanelStyling()
        {
            ModernUITheme.ApplyPanelStyling(gameObject, backgroundImage, headerContainer);

            if (contentContainer != null)
            {
                Image cImg = contentContainer.GetComponent<Image>();
                if (cImg != null)
                {
                    cImg.color = ModernUITheme.CardBg;
                }
            }
        }

        private void OnDestroy()
        {
            DockingManager.Instance?.UnregisterPanel(this);
        }

        private void SetupHeaderControls()
        {
            if (headerContainer != null)
            {
                // Thicker top bar (45px)
                RectTransform headerRect = headerContainer.GetComponent<RectTransform>();
                if (headerRect != null) headerRect.sizeDelta = new Vector2(headerRect.sizeDelta.x, 45f);

                // Dynamically ensure Pin_Btn and TearOff_Btn exist if missing
                EnsureHeaderControls(headerContainer.transform);

                // Ensure non-button text labels in the header do not block drag events
                var headerTexts = headerContainer.GetComponentsInChildren<TextMeshProUGUI>(true);
                for (int i = 0; i < headerTexts.Length; i++)
                {
                    if (headerTexts[i].GetComponentInParent<Button>() == null)
                    {
                        headerTexts[i].raycastTarget = false;
                    }
                }

                // Setup drag listeners
                EventTrigger trigger = headerContainer.GetComponent<EventTrigger>();
                if (trigger == null) trigger = headerContainer.AddComponent<EventTrigger>();
                trigger.triggers.Clear();
                
                var beginDrag = new EventTrigger.Entry { eventID = EventTriggerType.BeginDrag };
                beginDrag.callback.AddListener((data) => OnBeginDrag((PointerEventData)data));
                trigger.triggers.Add(beginDrag);

                var drag = new EventTrigger.Entry { eventID = EventTriggerType.Drag };
                drag.callback.AddListener((data) => OnDrag((PointerEventData)data));
                trigger.triggers.Add(drag);

                var endDrag = new EventTrigger.Entry { eventID = EventTriggerType.EndDrag };
                endDrag.callback.AddListener((data) => OnEndDrag((PointerEventData)data));
                trigger.triggers.Add(endDrag);

                // Find buttons
                foreach (Transform t in headerContainer.GetComponentsInChildren<Transform>(true))
                {
                    if (t.name == "Collapse_Arrow_Btn")
                    {
                        Button btn = t.GetComponent<Button>();
                        if (btn != null)
                        {
                            btn.onClick.RemoveAllListeners();
                            btn.onClick.AddListener(ToggleFold);
                            AddTooltip(t.gameObject, "Fold / Unfold Panel");
                        }
                    }
                    else if (t.name == "Pin_Btn")
                    {
                        Button btn = t.GetComponent<Button>();
                        if (btn != null)
                        {
                            btn.onClick.RemoveAllListeners();
                            btn.onClick.AddListener(() => {
                                if (CurrentState == DockState.Pinned) ChangeState(DockState.Unpinned);
                                else ChangeState(DockState.Pinned);
                            });
                            toggleText = t.GetComponentInChildren<TextMeshProUGUI>();
                            UpdateToggleVisual();
                            AddTooltip(t.gameObject, "Pin / Unpin");
                        }
                    }
                    else if (t.name == "TearOff_Btn")
                    {
                        Button btn = t.GetComponent<Button>();
                        if (btn != null)
                        {
                            btn.onClick.RemoveAllListeners();
                            btn.onClick.AddListener(() => {
                                DetachFromParent(true);
                                ChangeState(DockState.Floating);
                            });
                            AddTooltip(t.gameObject, "Tear Off");
                        }
                        // Only show if we have a parent
                        t.gameObject.SetActive(parentPanel != null);
                    }
                    else if (t.name == "Icon")
                    {
                        if (leaderOutline == null)
                        {
                            leaderOutline = t.gameObject.AddComponent<UnityEngine.UI.Outline>();
                            leaderOutline.effectColor = new Color(1f, 0.9f, 0.1f, 1f); // Gold glow
                            leaderOutline.effectDistance = new Vector2(2, -2);
                            leaderOutline.enabled = false;
                        }
                    }
                }
            }
        }

        private void EnsureHeaderControls(Transform header)
        {
            if (header == null) return;

            Transform pinT = header.Find("Pin_Btn");
            if (pinT == null)
            {
                GameObject pinBtnGO = new GameObject("Pin_Btn", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
                pinBtnGO.transform.SetParent(header, false);
                RectTransform pinRect = pinBtnGO.GetComponent<RectTransform>();
                pinRect.anchorMin = new Vector2(1, 0.5f);
                pinRect.anchorMax = new Vector2(1, 0.5f);
                pinRect.pivot = new Vector2(1, 0.5f);
                pinRect.anchoredPosition = new Vector2(-45f, 0); 
                pinRect.sizeDelta = new Vector2(40, 30);
                pinBtnGO.GetComponent<Image>().color = ModernUITheme.BtnSlateDark;
                
                GameObject pinIconGO = new GameObject("PinGraphic", typeof(RectTransform));
                pinIconGO.transform.SetParent(pinBtnGO.transform, false);
                RectTransform pIconRect = pinIconGO.GetComponent<RectTransform>();
                pIconRect.anchorMin = new Vector2(0.5f, 0.5f);
                pIconRect.anchorMax = new Vector2(0.5f, 0.5f);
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
                pinHeadGO.GetComponent<Image>().sprite = ModernUITheme.GetVectorCircleSprite();
                pinHeadGO.GetComponent<Image>().color = Color.red;
            }

            Transform tearT = header.Find("TearOff_Btn");
            if (tearT == null)
            {
                GameObject tearBtnGO = new GameObject("TearOff_Btn", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
                tearBtnGO.transform.SetParent(header, false);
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

                Button btn = tearBtnGO.GetComponent<Button>();
                if (btn != null)
                {
                    btn.onClick.RemoveAllListeners();
                    btn.onClick.AddListener(() => {
                        DetachFromParent(true);
                        ChangeState(DockState.Floating);
                    });
                    AddTooltip(tearBtnGO, "Tear Off");
                }
                tearBtnGO.SetActive(parentPanel != null);
            }

            Transform loadedClip = header.Find("Loaded_Clip_Text");
            if (loadedClip != null)
            {
                RectTransform clipRect = loadedClip.GetComponent<RectTransform>();
                if (clipRect != null && clipRect.offsetMax.x > -120f)
                {
                    clipRect.offsetMax = new Vector2(-120f, clipRect.offsetMax.y);
                }
            }
        }

        private void AddTooltip(GameObject go, string tip)
        {
            // Dummy tooltip script placeholder.
            // A real TooltipSystem would wait 2 seconds.
            var tt = go.AddComponent<TooltipTrigger>();
            tt.tooltipText = tip;
        }

        public void ChangeState(DockState newState)
        {
            CurrentState = newState;
            UpdateToggleVisual();
            UpdateLeaderOutline();
            WorkspaceManager.ScheduleSavePersistedUILayout();
        }

        private void CycleState()
        {
            if (CurrentState == DockState.Pinned)
            {
                ChangeState(DockState.Unpinned); // Or Floating if no parent
            }
            else if (CurrentState == DockState.Unpinned || CurrentState == DockState.Floating)
            {
                DetachFromParent();
                ChangeState(DockState.Floating); // Detached
            }
            else
            {
                ChangeState(DockState.Pinned);
            }
        }

                                        private void UpdateToggleVisual()
        {
            if (headerContainer != null)
            {
                foreach (Transform t in headerContainer.GetComponentsInChildren<Transform>(true))
                {
                    if (t.name == "Pin_Btn")
                    {
                        UnityEngine.UI.Image bgImg = t.GetComponent<UnityEngine.UI.Image>();
                        Transform pinIcon = t.Find("PinGraphic");
                        
                        if (CurrentState == DockState.Pinned)
                        {
                            bgImg.color = ModernUITheme.BtnPause; // Vibrant amber/gold
                            ModernUITheme.ApplyButtonOutline(t.gameObject, new Color(0.96f, 0.65f, 0.10f, 0.5f));
                            if (pinIcon != null)
                            {
                                Transform head = pinIcon.Find("PinHead");
                                Transform needle = pinIcon.Find("PinNeedle");
                                if (head != null)
                                {
                                    head.GetComponent<RectTransform>().anchoredPosition = new Vector2(-2, 2);
                                    head.GetComponent<RectTransform>().sizeDelta = new Vector2(10, 10);
                                }
                                if (needle != null) 
                                {
                                    needle.gameObject.SetActive(true);
                                    RectTransform nRect = needle.GetComponent<RectTransform>();
                                    nRect.sizeDelta = new Vector2(6, 3);
                                    nRect.anchoredPosition = new Vector2(3, -3);
                                    nRect.localRotation = Quaternion.Euler(0, 0, -45);
                                }
                            }
                        }
                        else
                        {
                            bgImg.color = ModernUITheme.BtnSlateDark; // Modern dark slate
                            ModernUITheme.ApplyButtonOutline(t.gameObject, ModernUITheme.BtnSlateBorder);
                            if (pinIcon != null)
                            {
                                Transform head = pinIcon.Find("PinHead");
                                Transform needle = pinIcon.Find("PinNeedle");
                                if (head != null)
                                {
                                    head.GetComponent<RectTransform>().anchoredPosition = new Vector2(-5, 0);
                                    head.GetComponent<RectTransform>().sizeDelta = new Vector2(8, 8);
                                }
                                if (needle != null) 
                                {
                                    needle.gameObject.SetActive(true);
                                    RectTransform nRect = needle.GetComponent<RectTransform>();
                                    nRect.sizeDelta = new Vector2(12, 3);
                                    nRect.anchoredPosition = new Vector2(2, 0);
                                    nRect.localRotation = Quaternion.Euler(0, 0, 0);
                                }
                            }
                        }
                    }
                    else if (t.name == "TearOff_Btn")
                    {
                        t.gameObject.SetActive(parentPanel != null);
                        Button btn = t.GetComponent<Button>();
                        if (btn != null)
                        {
                            btn.onClick.RemoveAllListeners();
                            btn.onClick.AddListener(() => {
                                DetachFromParent(true);
                                ChangeState(DockState.Floating);
                            });
                        }
                    }
                }
            }
        }

        // --- HIERARCHY / SNAPPING ---

        public void DetachFromParent(bool applyVisualOffset = true)
        {
            if (parentPanel != null)
            {
                DockablePanel oldParent = parentPanel;
                parentPanel.childPanels.Remove(this);
                parentPanel = null;
                oldParent.UpdateLeaderOutline();
                
                if (applyVisualOffset)
                {
                    // +50x, -50y offset to prove separation
                    Vector2 separationOffset = new Vector2(50f, -50f);
                    panelRect.anchoredPosition += separationOffset;
                    foreach (var child in childPanels)
                    {
                        if (child != null)
                        {
                            if (child.panelRect != null) child.panelRect.anchoredPosition += separationOffset;
                            child.ShiftEntireTree(separationOffset);
                        }
                    }
                }
            }
            SnappedSide = SnapSide.None;
            UpdateLeaderOutline();
            ClampToScreen();
            WorkspaceManager.ScheduleSavePersistedUILayout();
        }

        public void SnapTo(DockablePanel target, SnapSide side, Vector2 desiredCanvasTopLeft)
        {
            if (target == null || target == this) return;
            if (!CanSnapOrAttach || !target.CanSnapOrAttach) return;
            
            DetachFromParent(false); // Clear old parent without separation jump
            parentPanel = target;
            if (!target.childPanels.Contains(this))
            {
                target.childPanels.Add(this);
            }

            SnappedSide = side;
            ChangeState(DockState.Unpinned);

            Canvas canvas = GetComponentInParent<Canvas>();
            if (canvas == null) canvas = target.GetComponentInParent<Canvas>();
            RectTransform canvasRect = canvas != null ? canvas.GetComponent<RectTransform>() : null;
            if (canvasRect != null && panelRect != null)
            {
                Rect currentRect = GetCanvasLocalRect(panelRect, canvasRect);
                Vector2 currentTopLeft = new Vector2(currentRect.xMin, currentRect.yMax);
                Vector2 canvasDelta = desiredCanvasTopLeft - currentTopLeft;

                Vector3 worldDelta = canvasRect.TransformVector(canvasDelta);
                Vector3 localDelta = panelRect.parent != null ? panelRect.parent.InverseTransformVector(worldDelta) : worldDelta;
                panelRect.anchoredPosition += (Vector2)localDelta;

                foreach (var child in childPanels)
                {
                    if (child != null)
                    {
                        if (child.panelRect != null) child.panelRect.anchoredPosition += (Vector2)localDelta;
                        child.ShiftEntireTree((Vector2)localDelta);
                    }
                }
            }

            target.UpdateLeaderOutline();
            UpdateLeaderOutline();

            DockablePanel root = target;
            while (root.parentPanel != null) root = root.parentPanel;
            root.ClampToScreen();
        }

        public void SnapTo(DockablePanel target, bool rightSide, Vector2 offset)
        {
            if (target == null || target == this) return;
            if (!CanSnapOrAttach || !target.CanSnapOrAttach) return;
            SnapSide side = rightSide ? SnapSide.Right : SnapSide.Bottom;
            Canvas canvas = GetComponentInParent<Canvas>();
            if (canvas == null && target != null) canvas = target.GetComponentInParent<Canvas>();
            RectTransform canvasRect = canvas != null ? canvas.GetComponent<RectTransform>() : null;
            if (canvasRect != null && target != null && target.panelRect != null && panelRect != null)
            {
                Rect targetRect = GetEffectiveBoundsWithSubPanels(target, canvasRect);
                Vector2 desiredTopLeft = rightSide 
                    ? new Vector2(targetRect.xMax + 10f, targetRect.yMax)
                    : new Vector2(targetRect.xMin, targetRect.yMin - 10f);
                SnapTo(target, side, desiredTopLeft);
            }
            else if (target != null)
            {
                DetachFromParent(false);
                parentPanel = target;
                if (!target.childPanels.Contains(this)) target.childPanels.Add(this);
                panelRect.anchoredPosition = target.panelRect.anchoredPosition + offset;
                SnappedSide = side;
                ChangeState(DockState.Unpinned);
                target.UpdateLeaderOutline();
                target.ClampToScreen();
            }
        }

        public bool IsChildOf(DockablePanel potentialParent)
        {
            DockablePanel curr = parentPanel;
            while (curr != null)
            {
                if (curr == potentialParent) return true;
                curr = curr.parentPanel;
            }
            return false;
        }

        public void MoveWithChildren(Vector2 delta)
        {
            if (canvas == null) canvas = GetComponentInParent<Canvas>();
            if (canvas == null) return;
            Vector2 scaledDelta = delta / canvas.scaleFactor;
            panelRect.anchoredPosition += scaledDelta;

            foreach (var child in childPanels)
            {
                if (child != null)
                {
                    child.MoveWithChildren(delta);
                }
            }

            if (parentPanel == null)
            {
                ClampToScreen();
            }
        }

                                        public void UpdateLeaderOutline()
        {
            if (headerContainer == null) return;
            Transform targetT = headerContainer.transform.Find("IconFrame");
            if (targetT == null) targetT = headerContainer.transform.Find("Icon");
            if (targetT == null) targetT = headerContainer.transform.Find("Header_Icon");
            
            if (targetT != null)
            {
                Transform highlightT = headerContainer.transform.Find("ParentHighlight");
                if (highlightT == null)
                {
                    GameObject highlightGO = new GameObject("ParentHighlight", typeof(RectTransform), typeof(CanvasRenderer), typeof(UnityEngine.UI.Image));
                    highlightGO.transform.SetParent(headerContainer.transform, false);
                    highlightGO.transform.SetSiblingIndex(targetT.GetSiblingIndex()); // Render behind the icon frame
                    
                    RectTransform hRect = highlightGO.GetComponent<RectTransform>();
                    RectTransform tRect = targetT.GetComponent<RectTransform>();
                    
                    hRect.anchorMin = tRect.anchorMin;
                    hRect.anchorMax = tRect.anchorMax;
                    hRect.pivot = new Vector2(0.5f, 0.5f);
                    
                    // Center it perfectly behind the icon
                    Vector2 tCenter = tRect.anchoredPosition + new Vector2(tRect.sizeDelta.x * (0.5f - tRect.pivot.x), tRect.sizeDelta.y * (0.5f - tRect.pivot.y));
                    hRect.anchoredPosition = tCenter;
                    hRect.sizeDelta = tRect.sizeDelta + new Vector2(6f, 6f);
                    
                    UnityEngine.UI.Image img = highlightGO.GetComponent<UnityEngine.UI.Image>();
                    img.color = new Color(1f, 0.9f, 0.1f, 1f); // Bright yellow
                    
                    highlightT = highlightGO.transform;
                }
                
                if (childPanels.Count > 0)
                {
                    highlightT.gameObject.SetActive(true);
                }
                else
                {
                    highlightT.gameObject.SetActive(false);
                }
                
                UnityEngine.UI.Outline outline = targetT.GetComponent<UnityEngine.UI.Outline>();
                if (outline != null) Destroy(outline);
            }
        }

        // --- DRAG ---

                        public void BringChainToFront()
        {
            panelRect.SetAsLastSibling();
            foreach (var child in childPanels)
            {
                child.BringChainToFront();
            }
        }
        public void OnPointerDown(UnityEngine.EventSystems.PointerEventData eventData)
        {
            DockablePanel root = this;
            while (root.parentPanel != null) root = root.parentPanel;
            root.BringChainToFront();
        }

        public void OnBeginDrag(PointerEventData eventData)
        {
            if (CurrentState == DockState.Pinned) return;

            DockablePanel root = this;
            while (root.parentPanel != null) root = root.parentPanel;
            if (root.CurrentState == DockState.Pinned) return;

            root.BringChainToFront();
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (CurrentState == DockState.Pinned) return;

            DockablePanel root = this;
            while (root.parentPanel != null) root = root.parentPanel;
            if (root.CurrentState == DockState.Pinned) return;

            if (DockingManager.Instance != null)
            {
                DockingManager.Instance.ProcessDrag(root, eventData.delta);
            }
            else
            {
                root.MoveWithChildren(eventData.delta);
            }
        }

        public void OnEndDrag(PointerEventData eventData)
        {
            if (CurrentState == DockState.Pinned) return;

            DockablePanel root = this;
            while (root.parentPanel != null) root = root.parentPanel;
            if (root.CurrentState == DockState.Pinned) return;

            if (DockingManager.Instance != null)
            {
                DockingManager.Instance.ProcessEndDrag(root);
            }
            else
            {
                root.ClampToScreen();
            }
            WorkspaceManager.ScheduleSavePersistedUILayout();
        }

        // --- FOLDING ---

        private void ShiftBottomChildren(float yShift)
        {
            ShiftPanelsBelow(yShift);
        }

        private void ShiftPanelsBelow(float yShift)
        {
            var visited = new HashSet<DockablePanel> { this };
            Vector2 shiftDelta = new Vector2(0, yShift);

            // 1. Shift children snapped directly below us (or legacy unaligned bottom children)
            foreach (var child in childPanels)
            {
                if (child == null || visited.Contains(child)) continue;
                if (child.SnappedSide == SnapSide.Bottom || (!child.IsRightSnapped && child.SnappedSide == SnapSide.None))
                {
                    ShiftSubtree(child, shiftDelta, visited);
                }
            }

            // 2. If we were snapped to the TOP of our parent, our parent is below us!
            if (SnappedSide == SnapSide.Top && parentPanel != null)
            {
                DockablePanel curr = parentPanel;
                while (curr != null && !visited.Contains(curr))
                {
                    // Shift curr and all its attached branches (excluding nodes already visited/shifted)
                    ShiftNodeAndBranches(curr, shiftDelta, visited);

                    // If curr is also snapped to the top of its parent, continue down
                    if (curr.SnappedSide == SnapSide.Top && curr.parentPanel != null)
                    {
                        curr = curr.parentPanel;
                    }
                    else
                    {
                        break;
                    }
                }
            }
        }

        private static void ShiftSubtree(DockablePanel panel, Vector2 shift, HashSet<DockablePanel> visited)
        {
            if (panel == null || visited.Contains(panel)) return;
            visited.Add(panel);

            if (panel.panelRect != null)
            {
                panel.panelRect.anchoredPosition += shift;
            }

            foreach (var child in panel.childPanels)
            {
                ShiftSubtree(child, shift, visited);
            }
        }

        private static void ShiftNodeAndBranches(DockablePanel node, Vector2 shift, HashSet<DockablePanel> visited)
        {
            if (node == null || visited.Contains(node)) return;
            visited.Add(node);

            if (node.panelRect != null)
            {
                node.panelRect.anchoredPosition += shift;
            }

            foreach (var child in node.childPanels)
            {
                ShiftSubtree(child, shift, visited);
            }
        }

        private void ShiftEntireTree(Vector2 shift)
        {
            foreach (var child in childPanels)
            {
                child.panelRect.anchoredPosition += shift;
                child.ShiftEntireTree(shift);
            }
        }

        // --- JVC / SUBPANEL SLIDER SHIFTING ---

        public float GetSubPanelPushDistance(SubPanelSlider slider)
        {
            float sliderWidth = 600f;
            if (slider != null && slider.panelRect != null)
            {
                if (slider.panelRect.rect.width > 0f) sliderWidth = slider.panelRect.rect.width;
                else if (slider.panelRect.sizeDelta.x > 0f) sliderWidth = slider.panelRect.sizeDelta.x;
            }

            float tagWidth = 60f;
            Transform jvcTag = transform.Find("JVC_Slideout_Tag");
            if (jvcTag != null)
            {
                RectTransform tagRect = jvcTag.GetComponent<RectTransform>();
                if (tagRect != null)
                {
                    if (tagRect.rect.width > 0f) tagWidth = tagRect.rect.width;
                    else if (tagRect.sizeDelta.x > 0f) tagWidth = tagRect.sizeDelta.x;
                }
            }

            return Mathf.Max(0f, sliderWidth - tagWidth);
        }

        public void ShiftRightAttachedPanels(float xShift)
        {
            if (Mathf.Abs(xShift) < 0.01f) return;

            var visited = new HashSet<DockablePanel> { this };
            Vector2 shiftDelta = new Vector2(xShift, 0f);

            // 1. Shift children snapped directly to our right
            foreach (var child in childPanels)
            {
                if (child == null || visited.Contains(child)) continue;
                if (child.SnappedSide == SnapSide.Right)
                {
                    ShiftSubtree(child, shiftDelta, visited);
                }
            }

            // 2. If we were snapped to the LEFT of our parent, our parent is to our right!
            if (SnappedSide == SnapSide.Left && parentPanel != null)
            {
                DockablePanel curr = parentPanel;
                while (curr != null && !visited.Contains(curr))
                {
                    ShiftNodeAndBranches(curr, shiftDelta, visited);

                    if (curr.SnappedSide == SnapSide.Left && curr.parentPanel != null)
                    {
                        curr = curr.parentPanel;
                    }
                    else
                    {
                        break;
                    }
                }
            }
        }

        public void OnSubPanelVisibilityChanged(SubPanelSlider slider, bool isVisible)
        {
            float pushDist = GetSubPanelPushDistance(slider);
            float xShift = isVisible ? pushDist : -pushDist;
            ShiftRightAttachedPanels(xShift);

            DockablePanel root = this;
            while (root.parentPanel != null) root = root.parentPanel;
            root.ClampToScreen();
        }

        public void ToggleFold()
        {
            IsFolded = !IsFolded;
            
            if (contentContainer != null) contentContainer.SetActive(!IsFolded);
            if (backgroundImage != null) backgroundImage.enabled = !IsFolded;

            float oldHeight = panelRect.sizeDelta.y;
            float newHeight = IsFolded ? foldedHeight : expandedHeight; // Top bar is 45px
            panelRect.sizeDelta = new Vector2(panelRect.sizeDelta.x, newHeight);

            LayoutElement le = GetComponent<LayoutElement>();
            if (le != null)
            {
                le.preferredHeight = newHeight;
            }
            
            float yShift = oldHeight - newHeight;
            ShiftBottomChildren(yShift);

            if (headerContainer != null)
            {
                var texts = headerContainer.GetComponentsInChildren<TextMeshProUGUI>();
                foreach (var t in texts)
                {
                    if (t.name == "Text" && (t.text == "\u25BC" || t.text == "\u25C0" || t.text == "v" || t.text == "<" || t.text == " " || t.text == "?" || t.text == " ? "))
                    {
                        t.text = "\u25BC"; // Always use down triangle
                        t.fontSize = 24;
                        t.rectTransform.localRotation = IsFolded ? Quaternion.Euler(0, 0, -90) : Quaternion.identity;
                    }
                }
            }

                                    if (panelID == "RecordingDashboard")
            {
                Transform jvcTab = transform.Find("JVC_Slideout_Tag");
                if (jvcTab != null)
                {
                    RectTransform jvcRect = jvcTab.GetComponent<RectTransform>();
                    if (jvcRect != null)
                    {
                        // -22.5 is vertically centered in the 45px header. -135 is next to Play buttons.
                        jvcRect.anchoredPosition = new Vector2(0, IsFolded ? -22.5f : -135f);
                    }
                    jvcTab.gameObject.SetActive(true); // Always show it!
                }

                // If dashboard is folded, collapse JVC panel so it doesn't float next to folded header
                if (IsFolded)
                {
                    var slider = GetComponentInChildren<SubPanelSlider>(true);
                    if (slider != null && slider.IsVisible)
                    {
                        slider.Collapse();
                    }
                }
            }

            DockablePanel root = this;
            while (root.parentPanel != null) root = root.parentPanel;
            root.ClampToScreen();
            WorkspaceManager.ScheduleSavePersistedUILayout();
        }

        public void MinimizeToCornerTab()
        {
            if (CurrentState == DockState.Minimized) return;
            DetachFromParent();
            ChangeState(DockState.Minimized);
            gameObject.SetActive(false);
            WorkspaceManager.ScheduleSavePersistedUILayout();
        }

        public void RestoreFromCornerTab()
        {
            if (CurrentState != DockState.Minimized) return;
            ChangeState(DockState.Floating);
            gameObject.SetActive(true);
            ClampToScreen();
            WorkspaceManager.ScheduleSavePersistedUILayout();
        }

        public void ClearSnapLinksForRestore()
        {
            parentPanel = null;
            if (childPanels != null)
            {
                childPanels.Clear();
            }
            SnappedSide = SnapSide.None;
        }

        public void SetSnapLinkForRestore(DockablePanel parent, SnapSide side)
        {
            parentPanel = parent;
            SnappedSide = (parent != null) ? side : SnapSide.None;
            if (parent != null && !parent.childPanels.Contains(this))
            {
                parent.childPanels.Add(this);
            }
        }

        public void RestoreLayoutStateImmediate(DockablePanelSnapshot snap)
        {
            if (snap == null) return;

            EnsureInitialized();

            if (snap.expandedWidth > 0f) expandedWidth = snap.expandedWidth;
            if (snap.expandedHeight > 0f) expandedHeight = snap.expandedHeight;
            if (snap.foldedHeight > 0f) foldedHeight = snap.foldedHeight;

            IsFolded = snap.isFolded;

            if (contentContainer != null)
            {
                contentContainer.SetActive(!IsFolded);
            }
            if (backgroundImage == null)
            {
                backgroundImage = GetComponent<Image>();
            }
            if (backgroundImage != null)
            {
                backgroundImage.enabled = !IsFolded;
            }

            if (panelRect != null)
            {
                float targetWidth = (panelRect.anchorMin.x == panelRect.anchorMax.x && snap.sizeDelta.x > 0f)
                    ? snap.sizeDelta.x
                    : panelRect.sizeDelta.x;
                float targetHeight = IsFolded
                    ? foldedHeight
                    : (snap.sizeDelta.y > foldedHeight ? snap.sizeDelta.y : expandedHeight);

                panelRect.sizeDelta = new Vector2(targetWidth, targetHeight);
                panelRect.anchoredPosition = snap.anchoredPosition;

                LayoutElement le = GetComponent<LayoutElement>();
                if (le != null)
                {
                    le.preferredHeight = targetHeight;
                }
            }

            if (headerContainer != null)
            {
                var texts = headerContainer.GetComponentsInChildren<TextMeshProUGUI>(true);
                foreach (var t in texts)
                {
                    if (t.name == "Text" && (t.text == "\u25BC" || t.text == "\u25C0" || t.text == "v" || t.text == "<" || t.text == " " || t.text == "?" || t.text == " ? "))
                    {
                        t.text = "\u25BC";
                        t.fontSize = 24;
                        t.rectTransform.localRotation = IsFolded ? Quaternion.Euler(0, 0, -90) : Quaternion.identity;
                    }
                }
            }

            if (panelID == "RecordingDashboard")
            {
                Transform jvcTab = transform.Find("JVC_Slideout_Tag");
                if (jvcTab != null)
                {
                    RectTransform jvcRect = jvcTab.GetComponent<RectTransform>();
                    if (jvcRect != null)
                    {
                        jvcRect.anchoredPosition = new Vector2(0, IsFolded ? -22.5f : -135f);
                    }
                    jvcTab.gameObject.SetActive(true);
                }
            }

            ChangeState(snap.dockState);
            UpdateLeaderOutline();

            bool isMinimized = (snap.dockState == DockState.Minimized);
            gameObject.SetActive(!isMinimized);
        }

        // --- SCREEN BOUNDARY CLAMPING ---

        private static readonly Vector3[] s_Corners = new Vector3[4];
        private SubPanelSlider cachedSlider;

        public static Rect GetCanvasLocalRect(RectTransform targetRect, RectTransform canvasRect)
        {
            if (targetRect == null || canvasRect == null) return Rect.zero;
            targetRect.GetWorldCorners(s_Corners);
            Vector3 c0 = canvasRect.InverseTransformPoint(s_Corners[0]);
            float minX = c0.x;
            float maxX = c0.x;
            float minY = c0.y;
            float maxY = c0.y;

            for (int i = 1; i < 4; i++)
            {
                Vector3 c = canvasRect.InverseTransformPoint(s_Corners[i]);
                if (c.x < minX) minX = c.x;
                if (c.x > maxX) maxX = c.x;
                if (c.y < minY) minY = c.y;
                if (c.y > maxY) maxY = c.y;
            }
            return new Rect(minX, minY, maxX - minX, maxY - minY);
        }

        public static Rect GetEffectiveBoundsWithSubPanels(DockablePanel panel, RectTransform canvasRect)
        {
            if (panel == null || panel.panelRect == null || canvasRect == null) return Rect.zero;

            Rect bounds = GetCanvasLocalRect(panel.panelRect, canvasRect);

            // Include SubPanelSlider (e.g. JVC remote subpanel) if active and visible
            var slider = panel.GetComponentInChildren<SubPanelSlider>(true);
            if (slider != null && slider.gameObject.activeInHierarchy && slider.IsVisible && slider.panelRect != null)
            {
                Rect sliderRect = GetCanvasLocalRect(slider.panelRect, canvasRect);
                bounds.xMin = Mathf.Min(bounds.xMin, sliderRect.xMin);
                bounds.xMax = Mathf.Max(bounds.xMax, sliderRect.xMax);
                bounds.yMin = Mathf.Min(bounds.yMin, sliderRect.yMin);
                bounds.yMax = Mathf.Max(bounds.yMax, sliderRect.yMax);
            }

            // Include JVC_Slideout_Tag if present and active
            Transform tagT = panel.transform.Find("JVC_Slideout_Tag");
            if (tagT != null && tagT.gameObject.activeInHierarchy)
            {
                Rect tagR = GetCanvasLocalRect(tagT.GetComponent<RectTransform>(), canvasRect);
                bounds.xMin = Mathf.Min(bounds.xMin, tagR.xMin);
                bounds.xMax = Mathf.Max(bounds.xMax, tagR.xMax);
                bounds.yMin = Mathf.Min(bounds.yMin, tagR.yMin);
                bounds.yMax = Mathf.Max(bounds.yMax, tagR.yMax);
            }

            return bounds;
        }

        public void CollectGroupBounds(RectTransform canvasRect, ref float minX, ref float maxX, ref float minY, ref float maxY, ref bool hasAny)
        {
            if (!gameObject.activeInHierarchy || CurrentState == DockState.Minimized || panelRect == null) return;

            Rect r = GetCanvasLocalRect(panelRect, canvasRect);
            if (!hasAny)
            {
                minX = r.xMin;
                maxX = r.xMax;
                minY = r.yMin;
                maxY = r.yMax;
                hasAny = true;
            }
            else
            {
                if (r.xMin < minX) minX = r.xMin;
                if (r.xMax > maxX) maxX = r.xMax;
                if (r.yMin < minY) minY = r.yMin;
                if (r.yMax > maxY) maxY = r.yMax;
            }

            // Include JVC_Slideout_Tag if present and active
            Transform tagT = transform.Find("JVC_Slideout_Tag");
            if (tagT != null && tagT.gameObject.activeInHierarchy)
            {
                Rect tagR = GetCanvasLocalRect(tagT.GetComponent<RectTransform>(), canvasRect);
                if (tagR.xMin < minX) minX = tagR.xMin;
                if (tagR.xMax > maxX) maxX = tagR.xMax;
                if (tagR.yMin < minY) minY = tagR.yMin;
                if (tagR.yMax > maxY) maxY = tagR.yMax;
            }

            // Include SubPanelSlider (e.g. JVC remote subpanel) if active and visible
            if (cachedSlider == null) cachedSlider = GetComponentInChildren<SubPanelSlider>(true);
            if (cachedSlider != null && cachedSlider.gameObject.activeInHierarchy && cachedSlider.IsVisible && cachedSlider.panelRect != null)
            {
                Rect sr = GetCanvasLocalRect(cachedSlider.panelRect, canvasRect);
                if (sr.xMin < minX) minX = sr.xMin;
                if (sr.xMax > maxX) maxX = sr.xMax;
                if (sr.yMin < minY) minY = sr.yMin;
                if (sr.yMax > maxY) maxY = sr.yMax;
            }

            // Include child panels recursively
            for (int i = 0; i < childPanels.Count; i++)
            {
                var child = childPanels[i];
                if (child != null && child.gameObject.activeInHierarchy && child.CurrentState != DockState.Minimized)
                {
                    child.CollectGroupBounds(canvasRect, ref minX, ref maxX, ref minY, ref maxY, ref hasAny);
                }
            }
        }

        public void ShiftEntireGroup(Vector3 worldShift)
        {
            if (panelRect == null) return;
            Vector3 localShift = panelRect.parent != null ? panelRect.parent.InverseTransformVector(worldShift) : worldShift;
            panelRect.anchoredPosition += (Vector2)localShift;

            for (int i = 0; i < childPanels.Count; i++)
            {
                var child = childPanels[i];
                if (child != null)
                {
                    child.ShiftEntireGroup(worldShift);
                }
            }
        }

        public void ClampToScreen()
        {
            // If we are a child panel, delegate clamping to our root parent so relative snaps are preserved
            if (parentPanel != null)
            {
                DockablePanel root = parentPanel;
                while (root.parentPanel != null) root = root.parentPanel;
                root.ClampToScreen();
                return;
            }

            if (CurrentState == DockState.Minimized || !gameObject.activeInHierarchy || panelRect == null) return;

            if (canvas == null) canvas = GetComponentInParent<Canvas>();
            if (canvas == null) return;
            RectTransform canvasRect = canvas.GetComponent<RectTransform>();
            if (canvasRect == null || canvasRect.rect.width <= 0 || canvasRect.rect.height <= 0) return;

            Rect screenRect = canvasRect.rect;
            float clampMinX = screenRect.xMin;
            float clampMaxX = screenRect.xMax;
            float clampMinY = screenRect.yMin;
            float clampMaxY = screenRect.yMax;

            float minX = 0f, maxX = 0f, minY = 0f, maxY = 0f;
            bool hasAny = false;
            CollectGroupBounds(canvasRect, ref minX, ref maxX, ref minY, ref maxY, ref hasAny);
            if (!hasAny) return;

            Rect mainRect = GetCanvasLocalRect(panelRect, canvasRect);

            float shiftX = 0f;
            float groupWidth = maxX - minX;
            float screenWidth = clampMaxX - clampMinX;

            if (groupWidth <= screenWidth)
            {
                if (minX < clampMinX)
                {
                    shiftX = clampMinX - minX;
                }
                else if (maxX > clampMaxX)
                {
                    shiftX = clampMaxX - maxX;
                }
            }
            else
            {
                // If compound group is wider than screen, guarantee the root panel stays inside
                if (mainRect.xMin < clampMinX)
                {
                    shiftX = clampMinX - mainRect.xMin;
                }
                else if (mainRect.xMax > clampMaxX)
                {
                    shiftX = clampMaxX - mainRect.xMax;
                }
            }

            float shiftY = 0f;
            float groupHeight = maxY - minY;
            float screenHeight = clampMaxY - clampMinY;

            if (groupHeight <= screenHeight)
            {
                if (minY < clampMinY)
                {
                    shiftY = clampMinY - minY;
                }
                else if (maxY > clampMaxY)
                {
                    shiftY = clampMaxY - maxY;
                }
            }
            else
            {
                // If compound group is taller than screen, guarantee the root panel stays inside
                if (mainRect.yMin < clampMinY)
                {
                    shiftY = clampMinY - mainRect.yMin;
                }
                else if (mainRect.yMax > clampMaxY)
                {
                    shiftY = clampMaxY - mainRect.yMax;
                }
            }

            if (Mathf.Abs(shiftX) > 0.01f || Mathf.Abs(shiftY) > 0.01f)
            {
                Vector3 canvasShift = new Vector3(shiftX, shiftY, 0f);
                Vector3 worldShift = canvasRect.TransformVector(canvasShift);
                ShiftEntireGroup(worldShift);
            }
        }
    }




















}


















