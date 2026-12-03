using UnityEngine;
using UnityEngine.UI;
using TMPro;

namespace LeSoCo.UI
{
    public class SubPanelSlider : MonoBehaviour
    {
        public RectTransform panelRect;
        public CanvasGroup canvasGroup;
        public float hiddenX = -100f; // Slid slightly inside parent
        public float visibleX = 0f;    // Slid out flush with parent's right edge
        public float slideSpeed = 12f;

        [SerializeField] private bool isVisible = true;

        public bool IsFolded { get; private set; } = false;
        public float expandedHeight = 480f;
        public float foldedHeight = 40f;

        public System.Action<bool> onVisibilityChanged;

        private GameObject contentContainer;
        private Image backgroundImage;
        private TextMeshProUGUI collapseArrowText;
        private RectTransform collapseArrowRect;
        private Button collapseBtn;

        public bool IsVisible
        {
            get => isVisible;
            set
            {
                if (isVisible != value)
                {
                    isVisible = value;
                    NotifyVisibilityChanged();
                }
            }
        }

        private void Awake()
        {
            ResolvePanelReferences();

            // Auto-correct legacy/misconfigured inspector values
            if ((visibleX == 420f || visibleX == 400f) && hiddenX == 0f)
            {
                hiddenX = -100f;
                visibleX = 0f;
            }

            SetupHeaderControls();

            // Set initial position & alpha
            float startX = isVisible ? visibleX : hiddenX;
            panelRect.anchoredPosition = new Vector2(startX, panelRect.anchoredPosition.y);
            canvasGroup.alpha = isVisible ? 1f : 0f;
            canvasGroup.blocksRaycasts = isVisible;
            canvasGroup.interactable = isVisible;
            UpdateArrowVisual();
        }

        private void Start()
        {
            SetupHeaderControls();
        }

        private void ResolvePanelReferences()
        {
            if (panelRect == null) panelRect = GetComponent<RectTransform>();
            if (canvasGroup == null) canvasGroup = GetComponent<CanvasGroup>();
            if (canvasGroup == null) canvasGroup = gameObject.AddComponent<CanvasGroup>();
            if (backgroundImage == null) backgroundImage = GetComponent<Image>();

            if (contentContainer == null)
            {
                Transform contentT = transform.Find("Content_Container");
                if (contentT != null) contentContainer = contentT.gameObject;
            }

            Transform header = transform.Find("Top_Header_Bar");
            if (header != null)
            {
                RectTransform headerRect = header.GetComponent<RectTransform>();
                if (headerRect != null && headerRect.sizeDelta.y > 0f)
                {
                    foldedHeight = headerRect.sizeDelta.y;
                }
            }

            if (!IsFolded && panelRect != null && panelRect.sizeDelta.y > foldedHeight)
            {
                expandedHeight = panelRect.sizeDelta.y;
            }
        }

        public void SetupHeaderControls()
        {
            ResolvePanelReferences();

            Transform header = transform.Find("Top_Header_Bar");
            if (header != null)
            {
                // Ensure header bar itself can intercept pointer events
                var headerImg = header.GetComponent<Image>();
                if (headerImg != null) headerImg.raycastTarget = true;

                Transform btnTransform = header.Find("Collapse_Arrow_Btn");
                if (btnTransform == null)
                {
                    // Dynamically create Collapse_Arrow_Btn if not present
                    GameObject colBtnGO = new GameObject("Collapse_Arrow_Btn", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
                    colBtnGO.transform.SetParent(header, false);
                    btnTransform = colBtnGO.transform;

                    RectTransform btnRect = colBtnGO.GetComponent<RectTransform>();
                    btnRect.anchorMin = new Vector2(1, 0.5f);
                    btnRect.anchorMax = new Vector2(1, 0.5f);
                    btnRect.pivot = new Vector2(1, 0.5f);
                    btnRect.anchoredPosition = new Vector2(-10, 0);
                    btnRect.sizeDelta = new Vector2(30, 30);

                    colBtnGO.GetComponent<Image>().color = new Color(0.4f, 0.4f, 0.5f, 1f);

                    // Child text for arrow icon
                    GameObject textGO = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
                    textGO.transform.SetParent(colBtnGO.transform, false);
                    RectTransform tr = textGO.GetComponent<RectTransform>();
                    tr.anchorMin = Vector2.zero;
                    tr.anchorMax = Vector2.one;
                    tr.sizeDelta = Vector2.zero;

                    TextMeshProUGUI tmp = textGO.GetComponent<TextMeshProUGUI>();
                    tmp.text = "\u25BC"; // Down arrow
                    tmp.fontSize = 18;
                    tmp.alignment = TextAlignmentOptions.Center;
                    tmp.color = Color.white;

                    // Shift Tag_Pose_Btn slightly to left if present
                    Transform tagPose = header.Find("Tag_Pose_Btn");
                    if (tagPose != null)
                    {
                        RectTransform tpRect = tagPose.GetComponent<RectTransform>();
                        if (tpRect != null && tpRect.anchoredPosition.x > -40f)
                        {
                            tpRect.anchoredPosition = new Vector2(-46, 0);
                        }
                    }
                }

                if (btnTransform != null)
                {
                    collapseBtn = btnTransform.GetComponent<Button>();
                    if (collapseBtn != null)
                    {
                        collapseBtn.onClick.RemoveAllListeners();
                        collapseBtn.onClick.AddListener(ToggleFold);
                    }
                    TooltipTrigger.SetTooltip(btnTransform.gameObject, "Fold / Unfold Panel");

                    collapseArrowText = btnTransform.GetComponentInChildren<TextMeshProUGUI>();
                    if (collapseArrowText != null)
                    {
                        collapseArrowRect = collapseArrowText.rectTransform;
                    }
                }
            }

            UpdateArrowVisual();
        }

        public void ToggleFold()
        {
            SetFolded(!IsFolded);
        }

        public void SetFolded(bool folded, bool clampParent = true)
        {
            ResolvePanelReferences();

            if (folded && !IsFolded && panelRect != null && panelRect.sizeDelta.y > foldedHeight)
            {
                expandedHeight = panelRect.sizeDelta.y;
            }

            IsFolded = folded;

            if (contentContainer != null)
            {
                contentContainer.SetActive(!IsFolded);
            }
            else
            {
                for (int i = 0; i < transform.childCount; i++)
                {
                    Transform child = transform.GetChild(i);
                    if (child != null && child.name != "Top_Header_Bar")
                    {
                        child.gameObject.SetActive(!IsFolded);
                    }
                }
            }

            if (backgroundImage != null)
            {
                backgroundImage.enabled = !IsFolded;
            }

            float targetHeight = IsFolded ? foldedHeight : expandedHeight;
            if (panelRect != null)
            {
                panelRect.sizeDelta = new Vector2(panelRect.sizeDelta.x, targetHeight);
            }

            LayoutElement le = GetComponent<LayoutElement>();
            if (le != null)
            {
                le.preferredHeight = targetHeight;
            }

            UpdateArrowVisual();

            if (clampParent)
            {
                DockablePanel parentDockable = ResolveParentDockable();
                if (parentDockable != null)
                {
                    DockablePanel root = parentDockable;
                    while (root.parentPanel != null) root = root.parentPanel;
                    root.ClampToScreen();
                }
            }
            WorkspaceManager.ScheduleSavePersistedUILayout();
        }

        public void ToggleSlide()
        {
            IsVisible = !isVisible;
        }

        public void Collapse()
        {
            IsVisible = false;
        }

        public void Expand()
        {
            IsVisible = true;
        }

        public void RestoreStateImmediate(bool visible, bool folded, float savedExpandedHeight, float savedFoldedHeight, float savedPosY)
        {
            ResolvePanelReferences();

            if (savedFoldedHeight > 0f)
            {
                foldedHeight = savedFoldedHeight;
            }
            if (savedExpandedHeight > foldedHeight)
            {
                expandedHeight = savedExpandedHeight;
            }

            isVisible = visible;
            SetFolded(folded, clampParent: false);

            if (savedExpandedHeight > foldedHeight)
            {
                expandedHeight = savedExpandedHeight;
                if (!IsFolded && panelRect != null)
                {
                    panelRect.sizeDelta = new Vector2(panelRect.sizeDelta.x, expandedHeight);
                }
            }

            if (panelRect != null)
            {
                float targetX = isVisible ? visibleX : hiddenX;
                panelRect.anchoredPosition = new Vector2(targetX, savedPosY);
            }

            if (canvasGroup != null)
            {
                canvasGroup.alpha = isVisible ? 1f : 0f;
                canvasGroup.blocksRaycasts = isVisible;
                canvasGroup.interactable = isVisible;
            }

            UpdateArrowVisual();
            onVisibilityChanged?.Invoke(isVisible);
            WorkspaceManager.ScheduleSavePersistedUILayout();
        }

        private DockablePanel ResolveParentDockable()
        {
            DockablePanel parentDockable = GetComponentInParent<DockablePanel>();
            if (parentDockable == null)
            {
                var rd = GameObject.Find("RecordingDashboard_AutoBuilt");
                if (rd != null) parentDockable = rd.GetComponent<DockablePanel>();
            }
            return parentDockable;
        }

        private void NotifyVisibilityChanged()
        {
            if (isVisible && IsFolded)
            {
                SetFolded(false, clampParent: false);
            }

            if (canvasGroup != null)
            {
                if (isVisible)
                {
                    canvasGroup.blocksRaycasts = true;
                    canvasGroup.interactable = true;
                }
            }
            UpdateArrowVisual();

            DockablePanel parentDockable = ResolveParentDockable();
            if (parentDockable != null)
            {
                parentDockable.OnSubPanelVisibilityChanged(this, isVisible);
            }

            onVisibilityChanged?.Invoke(isVisible);
            WorkspaceManager.ScheduleSavePersistedUILayout();
        }

        private void UpdateArrowVisual()
        {
            if (collapseArrowText != null)
            {
                collapseArrowText.text = "\u25BC";
            }
            if (collapseArrowRect != null)
            {
                collapseArrowRect.localRotation = IsFolded ? Quaternion.Euler(0f, 0f, -90f) : Quaternion.identity;
            }
        }

        private void Update()
        {
            if (panelRect == null) return;

            float targetX = isVisible ? visibleX : hiddenX;
            float currentX = Mathf.Lerp(panelRect.anchoredPosition.x, targetX, Time.deltaTime * slideSpeed);
            panelRect.anchoredPosition = new Vector2(currentX, panelRect.anchoredPosition.y);

            if (canvasGroup != null)
            {
                float targetAlpha = isVisible ? 1f : 0f;
                canvasGroup.alpha = Mathf.Lerp(canvasGroup.alpha, targetAlpha, Time.deltaTime * slideSpeed);

                if (!isVisible && canvasGroup.alpha < 0.05f)
                {
                    canvasGroup.alpha = 0f;
                    canvasGroup.blocksRaycasts = false;
                    canvasGroup.interactable = false;
                }
            }
        }
    }
}
