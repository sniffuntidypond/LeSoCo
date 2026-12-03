using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

namespace LeSoCo.UI
{
    /// <summary>
    /// Displays a confirmation dialog before quitting the application,
    /// and handles quitting cleanly across standalone builds and the Unity editor.
    /// Also listens for Esc key when triggered or hotkeys (Alt+F4 is handled by OS,
    /// but within the app a dedicated Quit button and shortcut provide a reliable exit).
    /// </summary>
    public class QuitConfirmationPrompt : MonoBehaviour
    {
        public static QuitConfirmationPrompt Instance { get; private set; }

        public static bool IsOpen => Instance != null && Instance.overlayRoot != null && Instance.overlayRoot.activeSelf;

        private GameObject overlayRoot;
        private CanvasGroup overlayCanvasGroup;
        private Button confirmQuitButton;
        private Button cancelButton;
        private Button closeButton;

        private Coroutine fadeCoroutine;

        /// <summary>
        /// Show the Quit confirmation modal.
        /// </summary>
        public static void Show()
        {
            Canvas rootCanvas = FindActiveRootCanvas();
            if (rootCanvas == null)
            {
                Debug.LogWarning("[QuitConfirmationPrompt] No active Canvas found. Calling QuitNow() directly.");
                QuitNow();
                return;
            }

            if (Instance == null)
            {
                GameObject hostGO = new GameObject("QuitConfirmationPrompt_Manager");
                hostGO.transform.SetParent(rootCanvas.transform, false);
                Instance = hostGO.AddComponent<QuitConfirmationPrompt>();
            }
            else if (Instance.transform.parent != rootCanvas.transform)
            {
                Instance.transform.SetParent(rootCanvas.transform, false);
            }

            Instance.Present(rootCanvas);
        }

        /// <summary>
        /// Dismisses the prompt immediately without quitting.
        /// </summary>
        public static void Dismiss()
        {
            if (Instance != null)
            {
                Instance.HideImmediate();
            }
        }

        /// <summary>
        /// Exits the application cleanly. Works in Standalone EXE and stops Play Mode in Unity Editor.
        /// </summary>
        public static void QuitNow()
        {
            Debug.Log("[LeSoCo] Application quitting...");
            WorkspaceManager.SavePersistedCoachUILayout();
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        private static Canvas FindActiveRootCanvas()
        {
            var wsCanvasGO = GameObject.Find("WorkspaceCanvas") ?? GameObject.Find("Canvas");
            if (wsCanvasGO != null)
            {
                var c = wsCanvasGO.GetComponent<Canvas>();
                if (c != null) return c.rootCanvas;
            }

            var anyCanvas = FindFirstObjectByType<Canvas>();
            return anyCanvas != null ? anyCanvas.rootCanvas : null;
        }

        private static TMP_FontAsset ResolveSceneFont(Canvas canvas)
        {
            if (canvas != null)
            {
                var existingTmp = canvas.GetComponentInChildren<TextMeshProUGUI>(true);
                if (existingTmp != null && existingTmp.font != null)
                {
                    return existingTmp.font;
                }
            }
            return TMP_Settings.defaultFontAsset;
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        private void Update()
        {
            if (!IsOpen) return;

            if (Input.GetKeyDown(KeyCode.Escape))
            {
                OnCancelClicked();
            }
            else if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter))
            {
                OnConfirmQuitClicked();
            }
        }

        private void Present(Canvas rootCanvas)
        {
            EnsureUIBuilt(rootCanvas);

            transform.SetAsLastSibling();
            overlayRoot.SetActive(true);
            overlayRoot.transform.SetAsLastSibling();

            if (fadeCoroutine != null) StopCoroutine(fadeCoroutine);
            fadeCoroutine = StartCoroutine(AnimateFadeIn());
        }

        private IEnumerator AnimateFadeIn()
        {
            if (overlayCanvasGroup == null) yield break;
            overlayCanvasGroup.alpha = 0f;
            float duration = 0.16f;
            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                overlayCanvasGroup.alpha = Mathf.Clamp01(elapsed / duration);
                yield return null;
            }
            overlayCanvasGroup.alpha = 1f;
        }

        private IEnumerator AnimateFadeOutAndHide()
        {
            if (overlayCanvasGroup == null)
            {
                overlayRoot.SetActive(false);
                yield break;
            }
            float duration = 0.12f;
            float elapsed = 0f;
            float startAlpha = overlayCanvasGroup.alpha;
            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                overlayCanvasGroup.alpha = Mathf.Lerp(startAlpha, 0f, elapsed / duration);
                yield return null;
            }
            overlayCanvasGroup.alpha = 0f;
            overlayRoot.SetActive(false);
        }

        public void HideImmediate()
        {
            if (fadeCoroutine != null) StopCoroutine(fadeCoroutine);
            if (overlayRoot != null) overlayRoot.SetActive(false);
        }

        private void OnConfirmQuitClicked()
        {
            HideImmediate();
            QuitNow();
        }

        private void OnCancelClicked()
        {
            if (fadeCoroutine != null) StopCoroutine(fadeCoroutine);
            fadeCoroutine = StartCoroutine(AnimateFadeOutAndHide());
        }

        private void EnsureUIBuilt(Canvas rootCanvas)
        {
            if (overlayRoot != null) return;

            TMP_FontAsset font = ResolveSceneFont(rootCanvas);

            RectTransform hostRect = gameObject.GetComponent<RectTransform>();
            if (hostRect == null) hostRect = gameObject.AddComponent<RectTransform>();
            hostRect.anchorMin = Vector2.zero;
            hostRect.anchorMax = Vector2.one;
            hostRect.offsetMin = Vector2.zero;
            hostRect.offsetMax = Vector2.zero;

            // 1. Fullscreen Backdrop Scrim
            overlayRoot = new GameObject("QuitPrompt_Overlay", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(CanvasGroup));
            overlayRoot.transform.SetParent(transform, false);
            RectTransform overlayRect = overlayRoot.GetComponent<RectTransform>();
            overlayRect.anchorMin = Vector2.zero;
            overlayRect.anchorMax = Vector2.one;
            overlayRect.offsetMin = Vector2.zero;
            overlayRect.offsetMax = Vector2.zero;

            Image scrimImg = overlayRoot.GetComponent<Image>();
            scrimImg.color = new Color(0.02f, 0.04f, 0.08f, 0.75f);
            scrimImg.raycastTarget = true;

            overlayCanvasGroup = overlayRoot.GetComponent<CanvasGroup>();
            overlayCanvasGroup.interactable = true;
            overlayCanvasGroup.blocksRaycasts = true;

            // 2. Centered Modal Card
            GameObject cardGO = new GameObject("Prompt_Card", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            cardGO.transform.SetParent(overlayRoot.transform, false);
            RectTransform cardRect = cardGO.GetComponent<RectTransform>();
            cardRect.anchorMin = new Vector2(0.5f, 0.5f);
            cardRect.anchorMax = new Vector2(0.5f, 0.5f);
            cardRect.pivot = new Vector2(0.5f, 0.5f);
            cardRect.anchoredPosition = Vector2.zero;
            cardRect.sizeDelta = new Vector2(460f, 220f);
            Image cardImg = cardGO.GetComponent<Image>();
            cardImg.color = ModernUITheme.PanelBg;

            // 3. Header Bar
            GameObject headerGO = new GameObject("Prompt_Header", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            headerGO.transform.SetParent(cardGO.transform, false);
            RectTransform headerRect = headerGO.GetComponent<RectTransform>();
            headerRect.anchorMin = new Vector2(0f, 1f);
            headerRect.anchorMax = new Vector2(1f, 1f);
            headerRect.pivot = new Vector2(0.5f, 1f);
            headerRect.anchoredPosition = Vector2.zero;
            headerRect.sizeDelta = new Vector2(0f, 44f);
            headerGO.GetComponent<Image>().color = ModernUITheme.PanelHeader;

            ModernUITheme.ApplyPanelStyling(cardGO, cardImg, headerGO);

            // Header Icon Frame
            GameObject iconFrameGO = new GameObject("IconFrame", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            iconFrameGO.transform.SetParent(headerGO.transform, false);
            RectTransform iconFrameRect = iconFrameGO.GetComponent<RectTransform>();
            iconFrameRect.anchorMin = new Vector2(0f, 0.5f);
            iconFrameRect.anchorMax = new Vector2(0f, 0.5f);
            iconFrameRect.pivot = new Vector2(0f, 0.5f);
            iconFrameRect.anchoredPosition = new Vector2(12f, 0f);
            iconFrameRect.sizeDelta = new Vector2(26f, 26f);
            iconFrameGO.GetComponent<Image>().color = new Color(0.94f, 0.27f, 0.27f, 0.2f);
            ModernUITheme.ApplyButtonOutline(iconFrameGO, new Color(0.94f, 0.27f, 0.27f, 0.45f));

            var iconTmp = CreateTMP("IconSymbol", "⏻", iconFrameGO.transform, font, 16f, FontStyles.Bold, ModernUITheme.BtnRecord, TextAlignmentOptions.Center);
            StretchFull(iconTmp.GetComponent<RectTransform>());

            // Header Title
            var headerTitleText = CreateTMP("Header_Title", "QUIT LESOCO", headerGO.transform, font, 15f, FontStyles.Bold, ModernUITheme.TextPrimary, TextAlignmentOptions.Left);
            RectTransform hTitleRect = headerTitleText.GetComponent<RectTransform>();
            hTitleRect.anchorMin = new Vector2(0f, 0f);
            hTitleRect.anchorMax = new Vector2(1f, 1f);
            hTitleRect.offsetMin = new Vector2(48f, 0f);
            hTitleRect.offsetMax = new Vector2(-44f, 0f);

            // Close button ('X')
            GameObject closeGO = new GameObject("Close_Btn", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
            closeGO.transform.SetParent(headerGO.transform, false);
            RectTransform closeRect = closeGO.GetComponent<RectTransform>();
            closeRect.anchorMin = new Vector2(1f, 0.5f);
            closeRect.anchorMax = new Vector2(1f, 0.5f);
            closeRect.pivot = new Vector2(1f, 0.5f);
            closeRect.anchoredPosition = new Vector2(-10f, 0f);
            closeRect.sizeDelta = new Vector2(28f, 28f);
            closeGO.GetComponent<Image>().color = ModernUITheme.BtnSlateDark;
            ModernUITheme.ApplyButtonOutline(closeGO, ModernUITheme.BtnSlateBorder);
            closeButton = closeGO.GetComponent<Button>();
            closeButton.onClick.AddListener(OnCancelClicked);

            var closeTmp = CreateTMP("Text", "×", closeGO.transform, font, 18f, FontStyles.Bold, ModernUITheme.TextSecondary, TextAlignmentOptions.Center);
            StretchFull(closeTmp.GetComponent<RectTransform>());

            // 4. Message Body
            GameObject bodyGO = new GameObject("Message_Body", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
            bodyGO.transform.SetParent(cardGO.transform, false);
            RectTransform bodyRect = bodyGO.GetComponent<RectTransform>();
            bodyRect.anchorMin = new Vector2(0f, 1f);
            bodyRect.anchorMax = new Vector2(1f, 1f);
            bodyRect.pivot = new Vector2(0.5f, 1f);
            bodyRect.offsetMin = new Vector2(24f, -145f);
            bodyRect.offsetMax = new Vector2(-24f, -54f);

            var bodyMessageText = bodyGO.GetComponent<TextMeshProUGUI>();
            bodyMessageText.font = font;
            bodyMessageText.fontSize = 13.5f;
            bodyMessageText.fontStyle = FontStyles.Normal;
            bodyMessageText.color = ModernUITheme.TextSecondary;
            bodyMessageText.alignment = TextAlignmentOptions.TopLeft;
            bodyMessageText.lineSpacing = 6f;
            bodyMessageText.enableWordWrapping = true;
            bodyMessageText.text = "Are you sure you want to exit <b>LeSoCo</b>?\nMake sure you have saved any active motion recordings or annotations before quitting.";

            // 5. Action Row
            GameObject actionRowGO = new GameObject("Action_Row", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            actionRowGO.transform.SetParent(cardGO.transform, false);
            RectTransform actionRect = actionRowGO.GetComponent<RectTransform>();
            actionRect.anchorMin = new Vector2(0f, 0f);
            actionRect.anchorMax = new Vector2(1f, 0f);
            actionRect.pivot = new Vector2(0.5f, 0f);
            actionRect.offsetMin = new Vector2(20f, 16f);
            actionRect.offsetMax = new Vector2(-20f, 54f);

            HorizontalLayoutGroup hlg = actionRowGO.GetComponent<HorizontalLayoutGroup>();
            hlg.spacing = 14f;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = true;
            hlg.childForceExpandHeight = true;

            cancelButton = CreateActionButton(
                "Cancel_Btn",
                "CANCEL (Esc)",
                actionRowGO.transform,
                font,
                ModernUITheme.BtnSlateDark,
                ModernUITheme.BtnSlateBorder,
                OnCancelClicked);

            confirmQuitButton = CreateActionButton(
                "Confirm_Quit_Btn",
                "QUIT APPLICATION (Enter)",
                actionRowGO.transform,
                font,
                ModernUITheme.BtnRecord,
                new Color(0.94f, 0.27f, 0.27f, 0.45f),
                OnConfirmQuitClicked);
        }

        private Button CreateActionButton(string name, string label, Transform parent, TMP_FontAsset font, Color btnColor, Color outlineColor, UnityEngine.Events.UnityAction onClick)
        {
            GameObject btnGO = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button), typeof(LayoutElement));
            btnGO.transform.SetParent(parent, false);

            btnGO.GetComponent<Image>().color = btnColor;
            ModernUITheme.ApplyButtonOutline(btnGO, outlineColor);

            var le = btnGO.GetComponent<LayoutElement>();
            le.minHeight = 36f;
            le.preferredHeight = 38f;

            var tmp = CreateTMP("Text", label, btnGO.transform, font, 12f, FontStyles.Bold, ModernUITheme.TextPrimary, TextAlignmentOptions.Center);
            StretchFull(tmp.GetComponent<RectTransform>());

            Button btn = btnGO.GetComponent<Button>();
            if (onClick != null) btn.onClick.AddListener(onClick);
            return btn;
        }

        private static TextMeshProUGUI CreateTMP(string name, string text, Transform parent, TMP_FontAsset font, float fontSize, FontStyles style, Color color, TextAlignmentOptions align)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            var tmp = go.GetComponent<TextMeshProUGUI>();
            if (font != null) tmp.font = font;
            tmp.text = text;
            tmp.fontSize = fontSize;
            tmp.fontStyle = style;
            tmp.color = color;
            tmp.alignment = align;
            return tmp;
        }

        private static void StretchFull(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }
    }
}
