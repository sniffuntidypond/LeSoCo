using UnityEngine;
using UnityEngine.UI;
using TMPro;

namespace LeSoCo.UI
{
    public class AnnotationToolboxPanel : MonoBehaviour
    {
        public static AnnotationToolboxPanel Instance { get; private set; }

        [Header("Tools")]
        public Button penButton;
        public Button eraserButton;
        public Button arrowButton;
        public Button circleButton;
        public Button starButton;
        public Button dotLineButton;
        public Button dashLineButton;
        public Button rectangleButton;
        public Button triangleButton;
        public Button cautionButton;
        public Button lineButton; // keep in case
        public Button snapshotButton;
        
        [Header("Colors (Colorblind Friendly)")]
        public Button redColorButton;
        public Button blueColorButton;
        public Button greenColorButton;
        public Button yellowColorButton;
        public Button orangeColorButton;

        [Header("Actions")]
        public Button saveButton;
        public Button clearButton;
        public Button movePinButton;
        public Button deleteButton;
        public Button cancelEditButton;
        public TMP_InputField titleInput;
        public TMP_InputField commentInput;
        public TextMeshProUGUI prefixText;
        private RectTransform prefixViewportRect;
        private ScrollRect prefixScrollRect;
        private LayoutElement prefixViewportLE;
        public TextMeshProUGUI sectionHeaderLabel;
        public TextMeshProUGUI saveButtonText;
        public TextMeshProUGUI snapshotButtonText;

        [Header("Cursor Settings")]
        public Texture2D penCursorTexture;
        public Vector2 penCursorHotspot = new Vector2(3f, 62f);
        public Texture2D eraserCursorTexture;
        public Vector2 eraserCursorHotspot = new Vector2(16f, 61f);
        public Texture2D arrowCursorTexture;
        public Vector2 arrowCursorHotspot = new Vector2(59f, 5f);
        public Texture2D circleCursorTexture;
        public Vector2 circleCursorHotspot = new Vector2(32f, 32f);
        public Texture2D starCursorTexture;
        public Vector2 starCursorHotspot = new Vector2(32f, 32f);

        private void Awake()
        {
            if (Instance == null) Instance = this;
            else if (Instance != this) Instance = this;
            if (prefixText == null && titleInput != null && titleInput.transform.parent != null)
            {
                Transform pt = titleInput.transform.parent.Find("Prefix_Text");
                if (pt != null) prefixText = pt.GetComponent<TextMeshProUGUI>();
            }

            if (prefixText == null)
            {
                var allTMPs = GetComponentsInChildren<TextMeshProUGUI>(true);
                foreach (var t in allTMPs)
                {
                    if (t != null && t.gameObject.name == "Prefix_Text")
                    {
                        prefixText = t;
                        break;
                    }
                }
            }

            // Hide legacy Tools and Colors sections if present in the scene
            var allTransforms = GetComponentsInChildren<Transform>(true);
            foreach (var t in allTransforms)
            {
                if (t != null && (t.gameObject.name == "Tools_Section" || t.gameObject.name == "Colors_Section" || t.gameObject.name == "Tool_Row_2"))
                {
                    t.gameObject.SetActive(false);
                }
            }

            // Ensure contextual Edit Mode controls exist even on pre-built scene UI
            EnsurePrefixScrollable();
            EnsureEditControlsBuilt();

            // Ensure AnnotationManager is present in the scene
            if (FindFirstObjectByType<AnnotationManager>() == null && GetComponent<AnnotationManager>() == null)
            {
                gameObject.AddComponent<AnnotationManager>();
            }

            ApplyModernToolboxStyling();
        }

        public void EnsurePrefixScrollable()
        {
            if (prefixText == null || prefixScrollRect != null) return;

            Transform rowParent = prefixText.transform.parent;
            if (rowParent == null) return;

            int siblingIndex = prefixText.transform.GetSiblingIndex();

            GameObject vpGO = new GameObject("Prefix_Scroll_Viewport", typeof(RectTransform), typeof(Image), typeof(ScrollRect), typeof(RectMask2D), typeof(LayoutElement));
            vpGO.transform.SetParent(rowParent, false);
            vpGO.transform.SetSiblingIndex(siblingIndex);

            Image vpImg = vpGO.GetComponent<Image>();
            vpImg.color = Color.clear;
            vpImg.raycastTarget = true;

            prefixViewportLE = vpGO.GetComponent<LayoutElement>();
            prefixViewportLE.minWidth = 120f;
            prefixViewportLE.preferredWidth = 135f;
            prefixViewportLE.flexibleWidth = 0f;
            prefixViewportLE.preferredHeight = 38f;

            prefixViewportRect = vpGO.GetComponent<RectTransform>();

            prefixText.transform.SetParent(vpGO.transform, false);
            var oldLE = prefixText.GetComponent<LayoutElement>();
            if (oldLE != null) Destroy(oldLE);

            prefixText.enableWordWrapping = false;
            prefixText.overflowMode = TextOverflowModes.Overflow;
            prefixText.alignment = TextAlignmentOptions.MidlineLeft;

            RectTransform textRect = prefixText.rectTransform;
            textRect.anchorMin = new Vector2(0f, 0f);
            textRect.anchorMax = new Vector2(0f, 1f);
            textRect.pivot = new Vector2(0f, 0.5f);
            textRect.anchoredPosition = Vector2.zero;
            textRect.sizeDelta = new Vector2(135f, 0f);

            prefixScrollRect = vpGO.GetComponent<ScrollRect>();
            prefixScrollRect.viewport = prefixViewportRect;
            prefixScrollRect.content = textRect;
            prefixScrollRect.horizontal = true;
            prefixScrollRect.vertical = false;
            prefixScrollRect.movementType = ScrollRect.MovementType.Clamped;
            prefixScrollRect.scrollSensitivity = 24f;

            RefreshPrefixScroll();
        }

        public void RefreshPrefixScroll()
        {
            if (prefixText == null) return;
            EnsurePrefixScrollable();
            if (prefixViewportRect == null) return;

            prefixText.ForceMeshUpdate();
            float vpWidth = prefixViewportRect.rect.width;
            if (vpWidth <= 0f) vpWidth = prefixViewportLE != null ? prefixViewportLE.preferredWidth : 135f;

            float preferredWidth = prefixText.preferredWidth;
            RectTransform textRect = prefixText.rectTransform;
            textRect.anchorMin = new Vector2(0f, 0f);
            textRect.anchorMax = new Vector2(0f, 1f);
            textRect.pivot = new Vector2(0f, 0.5f);
            textRect.sizeDelta = new Vector2(Mathf.Max(vpWidth, preferredWidth + 4f), 0f);

            if (prefixScrollRect != null)
            {
                Canvas.ForceUpdateCanvases();
                prefixScrollRect.horizontalNormalizedPosition = preferredWidth > vpWidth ? 1f : 0f;
            }
        }

        public void EnsureEditControlsBuilt()
        {
            TMP_FontAsset sharedFont = null;
            var existingTmp = GetComponentInChildren<TextMeshProUGUI>(true);
            if (existingTmp != null && existingTmp.font != null) sharedFont = existingTmp.font;

            if (snapshotButton != null)
            {
                if (snapshotButtonText == null)
                    snapshotButtonText = snapshotButton.GetComponentInChildren<TextMeshProUGUI>(true);

                Transform actionRow = snapshotButton.transform.parent;
                if (actionRow != null)
                {
                    var hlg = actionRow.GetComponent<HorizontalLayoutGroup>();
                    if (hlg != null) hlg.spacing = 8f;

                    var snapLE = snapshotButton.GetComponent<LayoutElement>();
                    if (snapLE == null) snapLE = snapshotButton.gameObject.AddComponent<LayoutElement>();
                    snapLE.flexibleWidth = 1.25f;
                    snapLE.minHeight = 40f;

                    if (movePinButton == null)
                    {
                        Transform existingMove = actionRow.Find("MovePin_Btn");
                        if (existingMove != null) movePinButton = existingMove.GetComponent<Button>();
                    }
                    if (movePinButton == null)
                    {
                        movePinButton = CreateRuntimeCapsuleButton(
                            "MovePin_Btn",
                            "MOVE PIN",
                            actionRow,
                            sharedFont,
                            new Color(0.05f, 0.45f, 0.78f, 1f),
                            new Color(0.22f, 0.74f, 0.97f, 0.55f),
                            1.05f,
                            "Move 3D Pin on Character Model");
                        movePinButton.gameObject.SetActive(false);
                    }

                    if (deleteButton == null)
                    {
                        Transform existingDel = actionRow.Find("Delete_Btn");
                        if (existingDel != null) deleteButton = existingDel.GetComponent<Button>();
                    }
                    if (deleteButton == null)
                    {
                        deleteButton = CreateRuntimeCapsuleButton(
                            "Delete_Btn",
                            "DELETE",
                            actionRow,
                            sharedFont,
                            ModernUITheme.BtnRecord,
                            new Color(0.95f, 0.28f, 0.38f, 0.55f),
                            0.90f,
                            "Delete This Published Annotation");
                        deleteButton.gameObject.SetActive(false);
                    }
                }
            }

            if (saveButton != null)
            {
                if (saveButtonText == null)
                    saveButtonText = saveButton.GetComponentInChildren<TextMeshProUGUI>(true);

                Transform saveRow = saveButton.transform.parent;
                if (saveRow != null)
                {
                    var saveLE = saveButton.GetComponent<LayoutElement>();
                    if (saveLE == null) saveLE = saveButton.gameObject.AddComponent<LayoutElement>();
                    saveLE.flexibleWidth = 1.45f;
                    saveLE.minHeight = 40f;

                    if (cancelEditButton == null)
                    {
                        Transform existingCancel = saveRow.Find("CancelEdit_Btn");
                        if (existingCancel != null) cancelEditButton = existingCancel.GetComponent<Button>();
                    }
                    if (cancelEditButton == null)
                    {
                        cancelEditButton = CreateRuntimeCapsuleButton(
                            "CancelEdit_Btn",
                            "CANCEL",
                            saveRow,
                            sharedFont,
                            ModernUITheme.BtnSlateDark,
                            ModernUITheme.BtnSlateBorder,
                            0.85f,
                            "Cancel Editing & Switch Back to New Note");
                        cancelEditButton.transform.SetSiblingIndex(0);
                        cancelEditButton.gameObject.SetActive(false);
                    }
                }
            }

            Transform infoSec = transform.Find("Content_Container/Info_Section") ?? transform.Find("Info_Section");
            if (infoSec != null && sectionHeaderLabel == null)
            {
                sectionHeaderLabel = infoSec.Find("Label")?.GetComponent<TextMeshProUGUI>();
            }
        }

        private static Button CreateRuntimeCapsuleButton(
            string name,
            string text,
            Transform parent,
            TMP_FontAsset font,
            Color bgColor,
            Color borderColor,
            float flexibleWidth,
            string tooltip)
        {
            GameObject btnGO = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button), typeof(LayoutElement), typeof(TooltipTrigger));
            btnGO.transform.SetParent(parent, false);

            var img = btnGO.GetComponent<Image>();
            img.color = bgColor;
            ModernUITheme.ApplyButtonOutline(btnGO, borderColor);

            var le = btnGO.GetComponent<LayoutElement>();
            le.minHeight = 40f;
            le.flexibleWidth = flexibleWidth;

            var tt = btnGO.GetComponent<TooltipTrigger>();
            tt.tooltipText = tooltip;

            GameObject txtGO = new GameObject("Text", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
            txtGO.transform.SetParent(btnGO.transform, false);
            var rt = txtGO.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(4f, 0f);
            rt.offsetMax = new Vector2(-4f, 0f);

            var tmp = txtGO.GetComponent<TextMeshProUGUI>();
            if (font != null) tmp.font = font;
            tmp.text = text;
            tmp.fontSize = 12f;
            tmp.enableAutoSizing = true;
            tmp.fontSizeMin = 9.5f;
            tmp.fontSizeMax = 12.5f;
            tmp.fontStyle = FontStyles.Bold;
            tmp.color = ModernUITheme.TextPrimary;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.raycastTarget = false;

            return btnGO.GetComponent<Button>();
        }

        public void SetEditModeUI(bool isEditing, int tagID = 0, bool isEditingCameraView = false)
        {
            EnsureEditControlsBuilt();

            if (sectionHeaderLabel != null)
            {
                if (isEditing && isEditingCameraView)
                {
                    sectionHeaderLabel.text = $"Editing Camera View #{tagID}";
                    sectionHeaderLabel.color = ModernUITheme.AppleCyan;
                }
                else
                {
                    sectionHeaderLabel.text = isEditing ? $"Editing Note #{tagID}" : "Note Details";
                    sectionHeaderLabel.color = isEditing ? ModernUITheme.AppleAmber : ModernUITheme.AppleTextSecondary;
                }
            }

            if (prefixText != null)
            {
                EnsurePrefixScrollable();
                if (isEditing)
                {
                    prefixText.text = $"Note #{tagID}:";
                    prefixText.color = ModernUITheme.AppleCyan;
                    prefixText.fontStyle = FontStyles.Bold;
                    if (prefixViewportLE != null)
                    {
                        prefixViewportLE.minWidth = 68f;
                        prefixViewportLE.preferredWidth = 68f;
                    }
                }
                else
                {
                    prefixText.text = "Title";
                    prefixText.color = ModernUITheme.AppleTextSecondary;
                    prefixText.fontStyle = FontStyles.Normal;
                    if (prefixViewportLE != null)
                    {
                        prefixViewportLE.minWidth = 120f;
                        prefixViewportLE.preferredWidth = 135f;
                    }
                }
                RefreshPrefixScroll();
            }

            if (snapshotButton != null)
            {
                if (snapshotButtonText == null) snapshotButtonText = snapshotButton.GetComponentInChildren<TextMeshProUGUI>(true);
                var snapImg = snapshotButton.GetComponent<Image>();

                if (isEditing && isEditingCameraView)
                {
                    if (snapImg != null) snapImg.color = ModernUITheme.AppleGreen;
                    ModernUITheme.ApplyButtonOutline(snapshotButton.gameObject, new Color(0.19f, 0.82f, 0.35f, 0.55f));
                    if (snapshotButtonText != null)
                    {
                        snapshotButtonText.text = "Save View";
                        snapshotButtonText.enableAutoSizing = true;
                        snapshotButtonText.fontSizeMin = 10f;
                        snapshotButtonText.fontSizeMax = 14f;
                    }
                    var snapTt = snapshotButton.GetComponent<TooltipTrigger>() ?? snapshotButton.gameObject.AddComponent<TooltipTrigger>();
                    snapTt.tooltipText = $"Save Current 3D Camera View to Note #{tagID}";
                }
                else if (isEditing)
                {
                    if (snapImg != null) snapImg.color = ModernUITheme.AppleIndigo;
                    ModernUITheme.ApplyButtonOutline(snapshotButton.gameObject, new Color(0.37f, 0.36f, 0.90f, 0.45f));
                    if (snapshotButtonText != null)
                    {
                        snapshotButtonText.text = "Edit View";
                        snapshotButtonText.enableAutoSizing = true;
                        snapshotButtonText.fontSizeMin = 10f;
                        snapshotButtonText.fontSizeMax = 14f;
                    }
                    var snapTt = snapshotButton.GetComponent<TooltipTrigger>() ?? snapshotButton.gameObject.AddComponent<TooltipTrigger>();
                    snapTt.tooltipText = $"Edit Published Camera View for Note #{tagID} (Orbit, Pan & Zoom)";
                }
                else
                {
                    if (snapImg != null) snapImg.color = ModernUITheme.AppleIndigo;
                    ModernUITheme.ApplyButtonOutline(snapshotButton.gameObject, new Color(0.37f, 0.36f, 0.90f, 0.45f));
                    if (snapshotButtonText != null)
                    {
                        snapshotButtonText.text = "Capture 3D Pin  (O)";
                        snapshotButtonText.enableAutoSizing = true;
                        snapshotButtonText.fontSizeMin = 10f;
                        snapshotButtonText.fontSizeMax = 14f;
                    }
                    var snapTt = snapshotButton.GetComponent<TooltipTrigger>() ?? snapshotButton.gameObject.AddComponent<TooltipTrigger>();
                    snapTt.tooltipText = "Freeze Key Pose & Click Athlete Model to Place a 3D Pin";
                }
            }

            if (movePinButton != null) movePinButton.gameObject.SetActive(isEditing);
            if (deleteButton != null) deleteButton.gameObject.SetActive(isEditing);
            if (cancelEditButton != null)
            {
                cancelEditButton.gameObject.SetActive(isEditing);
                var cancelTt = cancelEditButton.GetComponent<TooltipTrigger>() ?? cancelEditButton.gameObject.AddComponent<TooltipTrigger>();
                cancelTt.tooltipText = (isEditing && isEditingCameraView)
                    ? $"Cancel Camera View Edit & Restore Note #{tagID}'s Saved View"
                    : "Cancel Editing & Switch Back to New Note";
            }

            if (saveButton != null)
            {
                if (saveButtonText == null) saveButtonText = saveButton.GetComponentInChildren<TextMeshProUGUI>(true);
                if (saveButtonText != null)
                {
                    saveButtonText.text = isEditing ? "Save Changes" : "Save Note  (V)";
                    saveButtonText.enableAutoSizing = true;
                    saveButtonText.fontSizeMin = 10.5f;
                    saveButtonText.fontSizeMax = 14f;
                }
                var saveTt = saveButton.GetComponent<TooltipTrigger>() ?? saveButton.gameObject.AddComponent<TooltipTrigger>();
                saveTt.tooltipText = isEditing
                    ? $"Save Updated Title, Description & Drawings to Note #{tagID}"
                    : "Publish New 3D Annotation on Athlete Model";
            }
        }

        public void ApplyModernToolboxStyling()
        {
            EnsureEditControlsBuilt();
            bool isApple = StudioNavigationController.Instance != null ||
                           FindFirstObjectByType<StudioNavigationController>(FindObjectsInactive.Include) != null;

            if (snapshotButton != null)
            {
                if (isApple)
                {
                    ModernUITheme.ApplyApplePill(snapshotButton.gameObject, ModernUITheme.AppleIndigo);
                }
                else
                {
                    var img = snapshotButton.GetComponent<Image>();
                    if (img != null) img.color = ModernUITheme.BtnSnapshot;
                    ModernUITheme.ApplyButtonOutline(snapshotButton.gameObject, new Color(0.39f, 0.28f, 0.75f, 0.45f));
                }
                var txt = snapshotButton.GetComponentInChildren<TextMeshProUGUI>();
                if (txt != null) { txt.color = ModernUITheme.TextPrimary; txt.fontStyle = FontStyles.Bold; }
            }

            if (saveButton != null)
            {
                if (isApple)
                {
                    ModernUITheme.ApplyApplePill(saveButton.gameObject, ModernUITheme.AppleGreen);
                }
                else
                {
                    var img = saveButton.GetComponent<Image>();
                    if (img != null) img.color = ModernUITheme.BtnPlay;
                    ModernUITheme.ApplyButtonOutline(saveButton.gameObject, new Color(0.06f, 0.72f, 0.51f, 0.45f));
                }
                var txt = saveButton.GetComponentInChildren<TextMeshProUGUI>();
                if (txt != null) { txt.color = ModernUITheme.TextPrimary; txt.fontStyle = FontStyles.Bold; }
            }

            if (titleInput != null)
            {
                if (isApple) ModernUITheme.ApplyAppleInputStyling(titleInput);
                else ModernUITheme.ApplyInputStyling(titleInput);
            }
            if (commentInput != null)
            {
                if (isApple) ModernUITheme.ApplyAppleInputStyling(commentInput);
                else ModernUITheme.ApplyInputStyling(commentInput);
                commentInput.lineType = TMP_InputField.LineType.MultiLineNewline;
                if (commentInput.textComponent != null)
                {
                    commentInput.textComponent.enableWordWrapping = true;
                }
            }

            if (prefixText != null) prefixText.color = ModernUITheme.TextSecondary;

            if (!isApple)
            {
                Transform infoSec = transform.Find("Content_Container/Info_Section");
                if (infoSec == null) infoSec = transform.Find("Info_Section");
                if (infoSec != null)
                {
                    var sImg = infoSec.GetComponent<Image>();
                    if (sImg != null) sImg.color = new Color(0.06f, 0.08f, 0.12f, 0.75f);
                    ModernUITheme.ApplyCardOutline(infoSec.gameObject, ModernUITheme.CardBorder);

                    var lbl = infoSec.Find("Label")?.GetComponent<TextMeshProUGUI>();
                    if (lbl != null)
                    {
                        sectionHeaderLabel = lbl;
                        lbl.color = ModernUITheme.TextSecondary;
                        lbl.fontStyle = FontStyles.Bold;
                    }
                }
            }
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }
    }
}

