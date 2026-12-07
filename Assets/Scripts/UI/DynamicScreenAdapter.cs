using System;
using UnityEngine;
using UnityEngine.UI;

namespace LeSoCo.UI
{
    /// <summary>
    /// Dynamically monitors screen resolution, aspect ratio, and window size changes,
    /// configuring the CanvasScaler to 4K Ultra-HD (3840x2160) with Match = 0.5 and
    /// Dynamic Pixels Per Unit = 4, while preserving visual UI proportions and upgrading
    /// child UI elements to crisp SDF vector fidelity.
    /// </summary>
    [RequireComponent(typeof(Canvas))]
    [ExecuteAlways]
    public class DynamicScreenAdapter : MonoBehaviour
    {
        public static DynamicScreenAdapter Instance { get; private set; }

        public static event Action<Vector2> OnScreenSizeChanged;

        [Header("4K Ultra-HD Reference Settings")]
        [Tooltip("The 4K UHD reference resolution (3840x2160).")]
        public Vector2 referenceResolution = new Vector2(3840f, 2160f);

        [Tooltip("High-DPI dynamic pixels per unit (3 to 4) to prevent blurring when scaling or zooming.")]
        [Range(1f, 8f)]
        public float dynamicPixelsPerUnit = 4f;

        [Header("Global UI Scale")]
        [Tooltip("Overall scaling multiplier (e.g., 0.82 = compact workspace UI, 1.0 = standard, 1.2 = larger).")]
        [Range(0.5f, 1.5f)]
        public float uiScale = 0.82f;

        [Header("Aspect Ratio Adaptation")]
        [Tooltip("Match curve: 0 = match width, 1 = match height, 0.5 = balanced match.")]
        public float defaultMatch = 0.5f;

        [Tooltip("When aspect ratio is wider than 16:9 (e.g. 21:9 ultrawide), prioritize matching height (1.0) so UI doesn't blow up vertically.")]
        public bool adaptForUltrawide = true;

        [Tooltip("When aspect ratio is tall / narrow (e.g. < 16:9), prioritize matching width (0.0) so UI fits horizontally.")]
        public bool adaptForNarrowScreens = true;

        private Canvas targetCanvas;
        private CanvasScaler canvasScaler;
        private RectTransform canvasRectTransform;

        private Vector2 lastScreenDimensions = Vector2.zero;
        private Vector2 lastCanvasSize = Vector2.zero;
        private float lastUiScale = 0.82f;

        private void Awake()
        {
            if (Application.isPlaying)
            {
                if (Instance == null) Instance = this;
            }
            lastUiScale = uiScale;
            EnsureComponents();
            ConfigureCanvasScaler();
            RegisterPreWillRenderHook();
            ModernUITheme.UpgradeHierarchyToVectorFidelity(transform);
            CacheDimensions();
        }

        private void OnEnable()
        {
            lastUiScale = uiScale;
            EnsureComponents();
            ConfigureCanvasScaler();
            RegisterPreWillRenderHook();
            ModernUITheme.UpgradeHierarchyToVectorFidelity(transform);
            CacheDimensions();
        }

        private void OnDisable()
        {
            Canvas.preWillRenderCanvases -= OnPreWillRenderCanvases;
        }

        private void Start()
        {
            EnsureComponents();
            ConfigureCanvasScaler();
            RegisterPreWillRenderHook();
            ModernUITheme.UpgradeHierarchyToVectorFidelity(transform);
            NotifyScreenChanged(true);
        }

        private void Update()
        {
            CheckDimensionsChanged();
        }

        private void LateUpdate()
        {
            Apply4KDensityScaleFactor();
        }

        private void OnRectTransformDimensionsChange()
        {
            CheckDimensionsChanged();
        }

        private void RegisterPreWillRenderHook()
        {
            // Unsubscribe then subscribe so our callback always runs AFTER CanvasScaler's preWillRenderCanvases handler
            Canvas.preWillRenderCanvases -= OnPreWillRenderCanvases;
            Canvas.preWillRenderCanvases += OnPreWillRenderCanvases;
        }

        private void OnPreWillRenderCanvases()
        {
            Apply4KDensityScaleFactor();
        }

        public void EnsureComponents()
        {
            if (targetCanvas == null)
                targetCanvas = GetComponent<Canvas>();

            if (canvasRectTransform == null && targetCanvas != null)
                canvasRectTransform = targetCanvas.GetComponent<RectTransform>();

            if (canvasScaler == null)
            {
                canvasScaler = GetComponent<CanvasScaler>();
                if (canvasScaler == null)
                {
                    canvasScaler = gameObject.AddComponent<CanvasScaler>();
                }
            }
        }

        /// <summary>
        /// Configures CanvasScaler to 4K Ultra-HD (3840x2160) with Match = 0.5 and Dynamic Pixels Per Unit = 4.
        /// </summary>
        public void ConfigureCanvasScaler()
        {
            if (canvasScaler == null) return;

            referenceResolution = ModernUITheme.ReferenceResolution4K;
            dynamicPixelsPerUnit = Mathf.Max(3f, dynamicPixelsPerUnit);

            if (targetCanvas != null)
            {
                targetCanvas.pixelPerfect = false;
            }

            canvasScaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            canvasScaler.referenceResolution = ModernUITheme.ReferenceResolution4K;
            canvasScaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            canvasScaler.dynamicPixelsPerUnit = dynamicPixelsPerUnit;
            canvasScaler.referencePixelsPerUnit = ModernUITheme.DefaultReferencePixelsPerUnit;

            Vector2 displaySize = GetEffectiveDisplaySize();
            float currentWidth = displaySize.x;
            float currentHeight = displaySize.y;
            float currentAspect = currentWidth / Mathf.Max(1f, currentHeight);
            float refAspect = referenceResolution.x / Mathf.Max(1f, referenceResolution.y); // 16:9 ~ 1.7778

            float computedMatch = defaultMatch;
            if (adaptForUltrawide && currentAspect > refAspect + 0.05f)
            {
                computedMatch = 1.0f;
            }
            else if (adaptForNarrowScreens && currentAspect < refAspect - 0.05f)
            {
                computedMatch = 0.0f;
            }

            canvasScaler.matchWidthOrHeight = computedMatch;
            Apply4KDensityScaleFactor();
        }

        private Vector2 GetEffectiveDisplaySize()
        {
            if (targetCanvas != null && targetCanvas.renderingDisplaySize.x > 0f && targetCanvas.renderingDisplaySize.y > 0f)
            {
                return targetCanvas.renderingDisplaySize;
            }
            return new Vector2(
                Screen.width > 0 ? Screen.width : referenceResolution.x,
                Screen.height > 0 ? Screen.height : referenceResolution.y);
        }

        /// <summary>
        /// Applies the 4K HiDPI density multiplier (2.0x * uiScale) to the Canvas scaleFactor
        /// so that CanvasScaler stays at 3840x2160 (4K) while all 1080p-authored UI elements
        /// retain their exact intended visual size on screen.
        /// </summary>
        private void Apply4KDensityScaleFactor()
        {
            if (targetCanvas == null || canvasScaler == null) return;
            if (!targetCanvas.isRootCanvas) return;
            if (targetCanvas.renderMode == RenderMode.WorldSpace) return;

            Vector2 screenSize = GetEffectiveDisplaySize();

            Vector2 refRes = ModernUITheme.ReferenceResolution4K;
            float match = canvasScaler.matchWidthOrHeight;

            float logWidth = Mathf.Log(screenSize.x / refRes.x, 2f);
            float logHeight = Mathf.Log(screenSize.y / refRes.y, 2f);
            float logWeightedAverage = Mathf.Lerp(logWidth, logHeight, match);
            float base4KScale = Mathf.Pow(2f, logWeightedAverage);

            float safeScale = Mathf.Clamp(uiScale, 0.5f, 2.0f);
            float targetScaleFactor = Mathf.Max(0.01f, base4KScale * ModernUITheme.HiDpi4KDensityFactor * safeScale);

            if (Mathf.Abs(targetCanvas.scaleFactor - targetScaleFactor) > 0.0005f)
            {
                targetCanvas.scaleFactor = targetScaleFactor;
            }

            if (Mathf.Abs(targetCanvas.referencePixelsPerUnit - ModernUITheme.DefaultReferencePixelsPerUnit) > 0.01f)
            {
                targetCanvas.referencePixelsPerUnit = ModernUITheme.DefaultReferencePixelsPerUnit;
            }
        }

        private void CacheDimensions()
        {
            lastScreenDimensions = GetEffectiveDisplaySize();
            if (canvasRectTransform != null)
            {
                lastCanvasSize = canvasRectTransform.rect.size;
            }
        }

        private void CheckDimensionsChanged()
        {
            Vector2 currentScreen = GetEffectiveDisplaySize();
            Vector2 currentCanvasSize = canvasRectTransform != null ? canvasRectTransform.rect.size : Vector2.zero;

            bool screenChanged = (currentScreen != lastScreenDimensions && currentScreen.x > 0 && currentScreen.y > 0);
            bool canvasChanged = (canvasRectTransform != null && currentCanvasSize != lastCanvasSize && currentCanvasSize.x > 0 && currentCanvasSize.y > 0);
            bool scaleChanged = Mathf.Abs(uiScale - lastUiScale) > 0.001f;

            if (screenChanged || canvasChanged || scaleChanged)
            {
                lastScreenDimensions = currentScreen;
                lastCanvasSize = currentCanvasSize;
                lastUiScale = uiScale;

                ConfigureCanvasScaler();
                NotifyScreenChanged(false);
            }
        }

        private void NotifyScreenChanged(bool forceImmediate)
        {
            Vector2 currentSize = canvasRectTransform != null ? canvasRectTransform.rect.size : lastScreenDimensions;

            if (DockingManager.Instance != null)
            {
                DockingManager.Instance.ClampAllPanelsToScreen();
            }

            OnScreenSizeChanged?.Invoke(currentSize);
        }

        /// <summary>
        /// Sets a new UI scale programmatically and triggers an immediate update.
        /// </summary>
        public void SetUIScale(float newScale)
        {
            uiScale = Mathf.Clamp(newScale, 0.5f, 2.0f);
            ForceUpdateLayout();
        }

        /// <summary>
        /// Forces an immediate evaluation and clamp update across all panels in the active canvas.
        /// </summary>
        public void ForceUpdateLayout()
        {
            EnsureComponents();
            ConfigureCanvasScaler();
            CacheDimensions();
            NotifyScreenChanged(true);
        }
    }
}
