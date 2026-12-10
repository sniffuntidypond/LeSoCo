using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

namespace LeSoCo.UI
{
    /// <summary>
    /// Modern sports-tech design tokens, 4K Ultra-HD vector surface generators, and SDF typography utilities.
    /// Modernizes visual styling (colors, micro-borders, ambient shadows, 4K procedural 9-slice geometry,
    /// and crisp SDF text rendering) while strictly preserving layout coordinates, dimensions, and hierarchies.
    /// </summary>
    public static class ModernUITheme
    {
        // --- 4K Ultra-HD Canvas Scaler Constants ---
        public static readonly Vector2 ReferenceResolution4K = new Vector2(3840f, 2160f);
        public static readonly Vector2 BaselineDesignResolution = new Vector2(1920f, 1080f);
        public const float DefaultMatchWidthOrHeight = 0.5f;
        public const float DefaultDynamicPixelsPerUnit = 4f;
        public const float DefaultReferencePixelsPerUnit = 100f;
        public const float HiDpi4KDensityFactor = 2.0f; // Maps 1920x1080 logical layout coordinates to 3840x2160 4K reference space

        // --- Apple Liquid Glass / iOS 26 Dark Pro Surface & Accent Design Tokens ---
        public static readonly Color AppleGlassBg = new Color(0.082f, 0.082f, 0.090f, 0.88f);       // #151517 Liquid Glass Dark Sheet
        public static readonly Color AppleGlassElevated = new Color(0.118f, 0.118f, 0.130f, 0.94f); // #1E1E21 Elevated Popover Glass
        public static readonly Color AppleCardSurface = new Color(0.110f, 0.110f, 0.122f, 0.86f);   // #1C1C1F Grouped Dark List Box
        public static readonly Color AppleControlBg = new Color(1f, 1f, 1f, 0.12f);                 // Soft Translucent Neutral Pill
        public static readonly Color AppleInputBg = new Color(1f, 1f, 1f, 0.07f);                   // Soft Recessed Pill Input
        public static readonly Color AppleGlassBorder = new Color(1f, 1f, 1f, 0.22f);               // Liquid Glass Specular Rim
        public static readonly Color AppleDivider = new Color(1f, 1f, 1f, 0.10f);                   // Hairline Grouped Divider
        public static readonly Color ApplePillTrack = new Color(1f, 1f, 1f, 0.08f);                 // Segmented / Status Pill Track
        public static readonly Color ApplePillInactive = new Color(0f, 0f, 0f, 0f);                 // Transparent Inactive Pill

        public static readonly Color AppleBlue = new Color(0.000f, 0.478f, 1.000f, 1f);             // #007AFF Apple System Blue (Primary Pill)
        public static readonly Color AppleBlueSoft = new Color(0.161f, 0.592f, 1.000f, 1f);         // #2997FF Apple Link Blue
        public static readonly Color AppleGreen = new Color(0.204f, 0.780f, 0.349f, 1f);            // #34C759 Apple System Green
        public static readonly Color AppleRed = new Color(1.000f, 0.271f, 0.227f, 1f);              // #FF453A Apple System Red
        public static readonly Color AppleRedTint = new Color(1.000f, 0.271f, 0.227f, 0.22f);       // Soft Tinted Destructive Pill ("Don't Save")
        public static readonly Color AppleAmber = new Color(1.000f, 0.624f, 0.039f, 1f);            // #FF9F0A Apple System Orange/Amber
        public static readonly Color AppleCyan = new Color(0.196f, 0.678f, 0.902f, 1f);             // #32ADE6 Apple System Cyan
        public static readonly Color AppleIndigo = new Color(0.369f, 0.361f, 0.902f, 1f);           // #5E5CE6 Apple System Indigo

        public static readonly Color AppleTextPrimary = new Color(0.961f, 0.961f, 0.969f, 1f);      // #F5F5F7 Apple Primary Text
        public static readonly Color AppleTextSecondary = new Color(0.596f, 0.596f, 0.616f, 1f);    // #98989D Apple Secondary Text
        public static readonly Color AppleTextMuted = new Color(0.450f, 0.450f, 0.475f, 1f);        // #737379 Apple Tertiary/Muted

        // --- Surface Colors (Semantic Aliases aligned with Apple Dark Pro) ---
        public static readonly Color PanelBg = AppleGlassBg;
        public static readonly Color PanelHeader = AppleGlassElevated;
        public static readonly Color PanelBorder = AppleGlassBorder;
        public static readonly Color DropShadow = new Color(0f, 0f, 0f, 0.42f);

        public static readonly Color CardBg = AppleCardSurface;
        public static readonly Color CardBorder = AppleDivider;

        // --- Typography ---
        public static readonly Color TextPrimary = AppleTextPrimary;
        public static readonly Color TextSecondary = AppleTextSecondary;
        public static readonly Color TextMuted = AppleTextMuted;
        public static readonly Color TextAccentCyan = AppleCyan;
        public static readonly Color TextAccentGold = AppleAmber;
        public static readonly Color TextAccentMint = AppleGreen;
        public static readonly Color TextAccentRuby = AppleRed;

        // --- Action Buttons ---
        public static readonly Color BtnRecord = AppleRed;
        public static readonly Color BtnPlay = AppleGreen;
        public static readonly Color BtnPause = AppleAmber;
        public static readonly Color BtnStop = AppleControlBg;
        public static readonly Color BtnSlateDark = AppleControlBg;
        public static readonly Color BtnBackgroundDark = AppleControlBg;
        public static readonly Color BtnSlateBorder = AppleGlassBorder;
        public static readonly Color BtnSave = AppleBlue;
        public static readonly Color BtnLoad = new Color(0.220f, 0.220f, 0.243f, 0.95f);
        public static readonly Color BtnFolder = AppleControlBg;
        public static readonly Color BtnSnapshot = AppleIndigo;
        public static readonly Color BtnTraineeActive = AppleCyan;
        public static readonly Color BtnCoachActive = AppleAmber;
        public static readonly Color BtnInactiveMode = AppleCardSurface;
        public static readonly Color BtnPolishedActive = AppleCyan;
        public static readonly Color BtnRawActive = AppleAmber;
        public static readonly Color BtnDisabled = new Color(0.18f, 0.18f, 0.20f, 0.45f);

        // --- Inputs & Controls ---
        public static readonly Color InputBg = AppleInputBg;
        public static readonly Color InputBorder = AppleGlassBorder;

        // --- Timeline (Apple Control Center Thick Pill Slider) ---
        public static readonly Color TimelineTrackBg = new Color(1f, 1f, 1f, 0.16f);
        public static readonly Color TimelineFill = new Color(0.95f, 0.96f, 0.98f, 0.94f);
        public static readonly Color TimelineHandle = new Color(1f, 1f, 1f, 0f);
        public static readonly Color MarkerAnno = AppleCyan;
        public static readonly Color MarkerAnnoActive = new Color(0.39f, 0.82f, 1f, 1f);
        public static readonly Color MarkerPose = AppleAmber;
        public static readonly Color MarkerPoseActive = new Color(1f, 0.84f, 0.25f, 1f);

        // --- DaVinci Resolve Minimalist Design Tokens ---
        public static readonly Color ResolveDarkest = new Color(0.067f, 0.071f, 0.082f, 1f);     // #111215 Deepest matte background
        public static readonly Color ResolvePanelBg = new Color(0.094f, 0.098f, 0.118f, 1f);     // #18191E Sleek DaVinci panel slate
        public static readonly Color ResolveCardBg = new Color(0.125f, 0.129f, 0.153f, 1f);      // #202127 Inset bin & property card
        public static readonly Color ResolveHeaderBg = new Color(0.141f, 0.149f, 0.180f, 1f);    // #24262E Header bar & track strip
        public static readonly Color ResolveBorder = new Color(0.180f, 0.188f, 0.224f, 0.85f);   // #2E3039 Crisp 1px DaVinci boundary
        public static readonly Color ResolveBorderSubtle = new Color(0.137f, 0.145f, 0.169f, 0.6f); // Subtle divider

        // DaVinci Resolve Signature Accents
        public static readonly Color ResolveRedPlayhead = new Color(0.92f, 0.22f, 0.21f, 1f);    // #EB3835 Iconic Resolve Red
        public static readonly Color ResolveBlueTrack = new Color(0.15f, 0.38f, 0.58f, 1f);      // #266194 Video Track V1
        public static readonly Color ResolveAmberTrack = new Color(0.83f, 0.43f, 0.12f, 1f);     // #D46E1E Kinematic/Audio Track K1
        public static readonly Color ResolveTealTrack = new Color(0.11f, 0.51f, 0.47f, 1f);      // #1B8377 Telemetry Track A1
        public static readonly Color ResolveTrimHighlight = new Color(0.14f, 0.59f, 0.95f, 0.25f); // Soft Cyan In/Out range
        public static readonly Color ResolveTrimDimmed = new Color(0.04f, 0.05f, 0.08f, 0.78f);    // Dimmed head/tail masks
        public static readonly Color ResolveLevelGreen = new Color(0.10f, 0.76f, 0.39f, 1f);     // Fairlight VU Meter Green
        public static readonly Color ResolveLevelYellow = new Color(0.96f, 0.72f, 0.15f, 1f);    // Fairlight VU Meter Yellow
        public static readonly Color ResolveLevelRed = new Color(0.93f, 0.25f, 0.22f, 1f);       // Fairlight VU Meter Peak Red
        public static readonly Color ResolveDockActive = new Color(0.88f, 0.45f, 0.15f, 1f);     // Resolve Edit dock active indicator

        // --- Cached High-DPI Procedural Vector Sprites ---
        private static Sprite s_VectorCardSprite;
        private static Sprite s_VectorRoundedCardSprite;
        private static Sprite s_VectorInnerCardSprite;
        private static Sprite s_VectorCapsuleSprite;
        private static Sprite s_VectorGlassCardRimSprite;
        private static Sprite s_VectorGroupedCardRimSprite;
        private static Sprite s_VectorCapsuleRimSprite;
        private static Sprite s_VectorCircleSprite;
        private static Sprite s_VectorCheckmarkSprite;
        private static Sprite s_VectorDropdownArrowSprite;
        private static Sprite s_VectorMotionStagePrevSprite;
        private static Sprite s_VectorMotionStageNextSprite;
        private static Sprite s_VectorPlaySprite;
        private static Sprite s_VectorPauseSprite;
        private static Sprite s_VectorLoopSprite;
        private static Sprite s_VectorSlidersSprite;
        private static Sprite s_VectorFilmClipSprite;
        private static Sprite s_VectorSaveSprite;
        private static Sprite s_VectorScissorsSprite;
        private static Sprite s_VectorImportSprite;
        private static Sprite s_VectorBackArrowSprite;
        private static Sprite s_VectorHelpSprite;
        private static readonly HashSet<int> s_TunedFontMaterialIds = new HashSet<int>();

        private static Sprite CreateProceduralRoundedRectSprite(string spriteName, float radiusPx, float slicePx)
        {
            const int size = 256;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = spriteName,
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                anisoLevel = 8,
                hideFlags = HideFlags.DontSaveInBuild | HideFlags.DontSaveInEditor
            };

            Color32[] pixels = new Color32[size * size];
            float half = size * 0.5f;
            float clampedRadius = Mathf.Clamp(radiusPx, 2f, half - 2f);
            Vector2 halfSize = new Vector2(half - clampedRadius - 1f, half - clampedRadius - 1f);

            for (int y = 0; y < size; y++)
            {
                float py = Mathf.Abs((y + 0.5f) - half);
                for (int x = 0; x < size; x++)
                {
                    float px = Mathf.Abs((x + 0.5f) - half);
                    float qx = px - halfSize.x;
                    float qy = py - halfSize.y;
                    float ox = Mathf.Max(qx, 0f);
                    float oy = Mathf.Max(qy, 0f);
                    float outsideDist = Mathf.Sqrt(ox * ox + oy * oy);
                    float insideDist = Mathf.Min(Mathf.Max(qx, qy), 0f);
                    float sdf = outsideDist + insideDist - clampedRadius;

                    float alpha = Mathf.Clamp01(0.5f - sdf);
                    byte a = (byte)Mathf.RoundToInt(alpha * 255f);
                    pixels[y * size + x] = new Color32(255, 255, 255, a);
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, false);

            Sprite sp = Sprite.Create(
                tex,
                new Rect(0, 0, size, size),
                new Vector2(0.5f, 0.5f),
                400f,
                0,
                SpriteMeshType.FullRect,
                new Vector4(slicePx, slicePx, slicePx, slicePx));
            sp.name = spriteName;
            return sp;
        }

        private static Sprite CreateProceduralGlassRimSprite(string spriteName, float radiusPx, float slicePx, float strokePx)
        {
            const int size = 256;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = spriteName,
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                anisoLevel = 8,
                hideFlags = HideFlags.DontSaveInBuild | HideFlags.DontSaveInEditor
            };

            Color32[] pixels = new Color32[size * size];
            float half = size * 0.5f;
            float clampedRadius = Mathf.Clamp(radiusPx, 2f, half - 2f);
            Vector2 halfSize = new Vector2(half - clampedRadius - 1f, half - clampedRadius - 1f);

            for (int y = 0; y < size; y++)
            {
                float py = Mathf.Abs((y + 0.5f) - half);
                // Top-lit Liquid Glass specular falloff: bright top edge, soft sides, subtle bottom
                float verticalSheen = Mathf.Lerp(0.45f, 1.0f, (y + 0.5f) / size);
                for (int x = 0; x < size; x++)
                {
                    float px = Mathf.Abs((x + 0.5f) - half);
                    float qx = px - halfSize.x;
                    float qy = py - halfSize.y;
                    float ox = Mathf.Max(qx, 0f);
                    float oy = Mathf.Max(qy, 0f);
                    float outsideDist = Mathf.Sqrt(ox * ox + oy * oy);
                    float insideDist = Mathf.Min(Mathf.Max(qx, qy), 0f);
                    float sdf = outsideDist + insideDist - clampedRadius;

                    float outerMask = Mathf.Clamp01(0.5f - sdf);
                    float innerMask = Mathf.Clamp01(0.5f - (-sdf - strokePx));
                    float ringAlpha = outerMask * innerMask * verticalSheen;
                    byte a = (byte)Mathf.RoundToInt(Mathf.Clamp01(ringAlpha) * 255f);
                    pixels[y * size + x] = new Color32(255, 255, 255, a);
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, false);

            Sprite sp = Sprite.Create(
                tex,
                new Rect(0, 0, size, size),
                new Vector2(0.5f, 0.5f),
                400f,
                0,
                SpriteMeshType.FullRect,
                new Vector4(slicePx, slicePx, slicePx, slicePx));
            sp.name = spriteName;
            return sp;
        }

        /// <summary>
        /// Generates a 4K-crisp procedural 9-slice rounded rectangle Sprite (256x256, 400 PPU)
        /// using analytical Signed Distance Field (SDF) evaluation so edges stay razor-sharp at any zoom.
        /// Replaces Unity's legacy 16x16 UISprite.psd and Background.psd.
        /// </summary>
        public static Sprite GetVectorCardSprite()
        {
            if (s_VectorCardSprite != null && s_VectorCardSprite.texture != null) return s_VectorCardSprite;
            s_VectorCardSprite = CreateProceduralRoundedRectSprite("LeSoCo_4K_Vector9Slice_Card", 16f, 32f);
            return s_VectorCardSprite;
        }

        /// <summary>
        /// Generates a generous Apple Liquid Glass card 9-slice Sprite (~26pt visual corner radius at 100 RPU).
        /// </summary>
        public static Sprite GetVectorRoundedCardSprite()
        {
            if (s_VectorRoundedCardSprite != null && s_VectorRoundedCardSprite.texture != null) return s_VectorRoundedCardSprite;
            s_VectorRoundedCardSprite = CreateProceduralRoundedRectSprite("LeSoCo_4K_Apple_RoundedCard", 104f, 112f);
            return s_VectorRoundedCardSprite;
        }

        /// <summary>
        /// Generates an Apple grouped dark card 9-slice Sprite (~20pt visual corner radius).
        /// </summary>
        public static Sprite GetVectorInnerCardSprite()
        {
            if (s_VectorInnerCardSprite != null && s_VectorInnerCardSprite.texture != null) return s_VectorInnerCardSprite;
            s_VectorInnerCardSprite = CreateProceduralRoundedRectSprite("LeSoCo_4K_Apple_InnerCard", 80f, 88f);
            return s_VectorInnerCardSprite;
        }

        /// <summary>
        /// Generates a full stadium pill/capsule 9-slice Sprite with full semicircle end caps.
        /// </summary>
        public static Sprite GetVectorCapsuleSprite()
        {
            if (s_VectorCapsuleSprite != null && s_VectorCapsuleSprite.texture != null) return s_VectorCapsuleSprite;
            s_VectorCapsuleSprite = CreateProceduralRoundedRectSprite("LeSoCo_4K_Apple_Capsule", 124f, 126f);
            return s_VectorCapsuleSprite;
        }

        public static Sprite GetVectorGlassCardRimSprite()
        {
            if (s_VectorGlassCardRimSprite != null && s_VectorGlassCardRimSprite.texture != null) return s_VectorGlassCardRimSprite;
            s_VectorGlassCardRimSprite = CreateProceduralGlassRimSprite("LeSoCo_4K_Apple_GlassCardRim", 104f, 112f, 4.5f);
            return s_VectorGlassCardRimSprite;
        }

        public static Sprite GetVectorGroupedCardRimSprite()
        {
            if (s_VectorGroupedCardRimSprite != null && s_VectorGroupedCardRimSprite.texture != null) return s_VectorGroupedCardRimSprite;
            s_VectorGroupedCardRimSprite = CreateProceduralGlassRimSprite("LeSoCo_4K_Apple_GroupedCardRim", 80f, 88f, 3.5f);
            return s_VectorGroupedCardRimSprite;
        }

        public static Sprite GetVectorCapsuleRimSprite()
        {
            if (s_VectorCapsuleRimSprite != null && s_VectorCapsuleRimSprite.texture != null) return s_VectorCapsuleRimSprite;
            s_VectorCapsuleRimSprite = CreateProceduralGlassRimSprite("LeSoCo_4K_Apple_CapsuleRim", 124f, 126f, 4.0f);
            return s_VectorCapsuleRimSprite;
        }

        /// <summary>
        /// Generates a 4K-crisp procedural SDF Circle / Disc Sprite (256x256, 400 PPU)
        /// with analytical sub-pixel anti-aliasing. Replaces Unity's blurry 16x16 Knob.psd.
        /// </summary>
        public static Sprite GetVectorCircleSprite()
        {
            if (s_VectorCircleSprite != null && s_VectorCircleSprite.texture != null) return s_VectorCircleSprite;

            const int size = 256;
            float center = size * 0.5f;
            float radius = center - 2f;

            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "LeSoCo_4K_Vector_Circle",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                anisoLevel = 8,
                hideFlags = HideFlags.DontSaveInBuild | HideFlags.DontSaveInEditor
            };

            Color32[] pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                float dy = (y + 0.5f) - center;
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + 0.5f) - center;
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);
                    float alpha = Mathf.Clamp01(radius - dist + 0.5f);
                    byte a = (byte)Mathf.RoundToInt(alpha * 255f);
                    pixels[y * size + x] = new Color32(255, 255, 255, a);
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, false);

            s_VectorCircleSprite = Sprite.Create(
                tex,
                new Rect(0, 0, size, size),
                new Vector2(0.5f, 0.5f),
                400f,
                0,
                SpriteMeshType.FullRect);
            s_VectorCircleSprite.name = "LeSoCo_4K_Vector_Circle";
            return s_VectorCircleSprite;
        }

        /// <summary>
        /// Generates a 4K-crisp procedural SDF Checkmark Sprite (128x128, 400 PPU).
        /// Replaces Unity's legacy 16x16 Checkmark.psd.
        /// </summary>
        public static Sprite GetVectorCheckmarkSprite()
        {
            if (s_VectorCheckmarkSprite != null && s_VectorCheckmarkSprite.texture != null) return s_VectorCheckmarkSprite;

            const int size = 128;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "LeSoCo_4K_Vector_Checkmark",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                anisoLevel = 8,
                hideFlags = HideFlags.DontSaveInBuild | HideFlags.DontSaveInEditor
            };

            Color32[] pixels = new Color32[size * size];
            Vector2 p1 = new Vector2(size * 0.22f, size * 0.50f);
            Vector2 p2 = new Vector2(size * 0.43f, size * 0.28f);
            Vector2 p3 = new Vector2(size * 0.80f, size * 0.72f);
            float thickness = size * 0.065f;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    Vector2 pt = new Vector2(x + 0.5f, y + 0.5f);
                    float d1 = DistanceToSegment(pt, p1, p2);
                    float d2 = DistanceToSegment(pt, p2, p3);
                    float d = Mathf.Min(d1, d2);
                    float alpha = Mathf.Clamp01(thickness - d + 0.5f);
                    byte a = (byte)Mathf.RoundToInt(alpha * 255f);
                    pixels[y * size + x] = new Color32(255, 255, 255, a);
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, false);

            s_VectorCheckmarkSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 400f);
            s_VectorCheckmarkSprite.name = "LeSoCo_4K_Vector_Checkmark";
            return s_VectorCheckmarkSprite;
        }

        /// <summary>
        /// Generates a 4K-crisp procedural SDF Dropdown Chevron Arrow Sprite (128x128, 400 PPU).
        /// Replaces Unity's legacy 16x16 DropdownArrow.psd.
        /// </summary>
        public static Sprite GetVectorDropdownArrowSprite()
        {
            if (s_VectorDropdownArrowSprite != null && s_VectorDropdownArrowSprite.texture != null) return s_VectorDropdownArrowSprite;

            const int size = 128;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "LeSoCo_4K_Vector_DropdownArrow",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                anisoLevel = 8,
                hideFlags = HideFlags.DontSaveInBuild | HideFlags.DontSaveInEditor
            };

            Color32[] pixels = new Color32[size * size];
            Vector2 p1 = new Vector2(size * 0.24f, size * 0.62f);
            Vector2 p2 = new Vector2(size * 0.50f, size * 0.36f);
            Vector2 p3 = new Vector2(size * 0.76f, size * 0.62f);
            float thickness = size * 0.06f;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    Vector2 pt = new Vector2(x + 0.5f, y + 0.5f);
                    float d1 = DistanceToSegment(pt, p1, p2);
                    float d2 = DistanceToSegment(pt, p2, p3);
                    float d = Mathf.Min(d1, d2);
                    float alpha = Mathf.Clamp01(thickness - d + 0.5f);
                    byte a = (byte)Mathf.RoundToInt(alpha * 255f);
                    pixels[y * size + x] = new Color32(255, 255, 255, a);
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, false);

            s_VectorDropdownArrowSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 400f);
            s_VectorDropdownArrowSprite.name = "LeSoCo_4K_Vector_DropdownArrow";
            return s_VectorDropdownArrowSprite;
        }

        /// <summary>
        /// Generates or loads the Stage Motion Backward button Sprite (Picture 2: Orange vertical cylinder keyframe marker with left-pointing triangle).
        /// </summary>
        public static Sprite GetVectorMotionStagePrevSprite()
        {
            if (s_VectorMotionStagePrevSprite != null) return s_VectorMotionStagePrevSprite;

            Sprite s = Resources.Load<Sprite>("Icons/icon_stage_prev");
            if (s != null) { s_VectorMotionStagePrevSprite = s; return s; }

#if UNITY_EDITOR
            s = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Resources/Icons/icon_stage_prev.png");
            if (s != null) { s_VectorMotionStagePrevSprite = s; return s; }
            s = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>("Assets/UI Images/icon_stage_prev.png");
            if (s != null) { s_VectorMotionStagePrevSprite = s; return s; }
#endif

            s_VectorMotionStagePrevSprite = GenerateProceduralStageSprite(isForward: false);
            return s_VectorMotionStagePrevSprite;
        }

        /// <summary>
        /// Generates or loads the Stage Motion Forward button Sprite (Symmetric counterpart: Right-pointing triangle with orange vertical cylinder keyframe marker).
        /// </summary>
        public static Sprite GetVectorMotionStageNextSprite()
        {
            if (s_VectorMotionStageNextSprite != null) return s_VectorMotionStageNextSprite;

            Sprite s = Resources.Load<Sprite>("Icons/icon_stage_next");
            if (s != null) { s_VectorMotionStageNextSprite = s; return s; }

#if UNITY_EDITOR
            s = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Resources/Icons/icon_stage_next.png");
            if (s != null) { s_VectorMotionStageNextSprite = s; return s; }
            s = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>("Assets/UI Images/icon_stage_next.png");
            if (s != null) { s_VectorMotionStageNextSprite = s; return s; }
#endif

            s_VectorMotionStageNextSprite = GenerateProceduralStageSprite(isForward: true);
            return s_VectorMotionStageNextSprite;
        }

        private static Sprite GenerateProceduralStageSprite(bool isForward)
        {
            const int size = 128;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = isForward ? "LeSoCo_Vector_MotionStage_Next" : "LeSoCo_Vector_MotionStage_Prev",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.DontSaveInBuild | HideFlags.DontSaveInEditor
            };

            Color32[] pixels = new Color32[size * size];
            for (int i = 0; i < pixels.Length; i++) pixels[i] = new Color32(0, 0, 0, 0);

            float centerMarkerX = isForward ? size * 0.74f : size * 0.26f;
            float halfMarkerW = size * 0.07f;
            float bodyYMin = size * 0.22f;
            float bodyYMax = size * 0.78f;
            float pinHalfW = size * 0.032f;
            float pinYMin = size * 0.10f;
            float pinYMax = size * 0.90f;

            Vector2 apex = isForward ? new Vector2(size * 0.59f, size * 0.50f) : new Vector2(size * 0.41f, size * 0.50f);
            Vector2 baseTop = isForward ? new Vector2(size * 0.20f, size * 0.75f) : new Vector2(size * 0.80f, size * 0.75f);
            Vector2 baseBtm = isForward ? new Vector2(size * 0.20f, size * 0.25f) : new Vector2(size * 0.80f, size * 0.25f);

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    Vector2 pt = new Vector2(x + 0.5f, y + 0.5f);
                    Color32 pixelColor = new Color32(0, 0, 0, 0);

                    // 1. Metallic silver pins
                    bool inPinX = Mathf.Abs(pt.x - centerMarkerX) <= pinHalfW;
                    bool inTopPinY = (pt.y >= bodyYMax && pt.y <= pinYMax);
                    bool inBtmPinY = (pt.y >= pinYMin && pt.y <= bodyYMin);
                    if (inPinX && (inTopPinY || inBtmPinY))
                    {
                        pixelColor = new Color32(210, 210, 210, 255);
                    }

                    // 2. Orange cylindrical marker body
                    if (Mathf.Abs(pt.x - centerMarkerX) <= halfMarkerW && pt.y >= bodyYMin && pt.y <= bodyYMax)
                    {
                        float normX = (pt.x - (centerMarkerX - halfMarkerW)) / (2f * halfMarkerW);
                        float highlight = 1f - Mathf.Abs(normX - 0.45f) * 1.5f;
                        highlight = Mathf.Clamp01(highlight);
                        byte r = (byte)Mathf.Clamp(Mathf.RoundToInt(220 + highlight * 35), 0, 255);
                        byte g = (byte)Mathf.Clamp(Mathf.RoundToInt(120 + highlight * 45), 0, 255);
                        byte b = (byte)Mathf.Clamp(Mathf.RoundToInt(40 + highlight * 40), 0, 255);
                        pixelColor = new Color32(r, g, b, 255);
                    }

                    // 3. Triangle
                    if (PointInTriangle(pt, apex, baseTop, baseBtm))
                    {
                        pixelColor = new Color32(195, 195, 195, 255);
                    }

                    pixels[y * size + x] = pixelColor;
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, false);

            Sprite sp = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
            sp.name = isForward ? "LeSoCo_Vector_MotionStage_Next" : "LeSoCo_Vector_MotionStage_Prev";
            return sp;
        }

        private static bool PointInTriangle(Vector2 pt, Vector2 v1, Vector2 v2, Vector2 v3)
        {
            float d1 = Sign(pt, v1, v2);
            float d2 = Sign(pt, v2, v3);
            float d3 = Sign(pt, v3, v1);

            bool hasNeg = (d1 < 0) || (d2 < 0) || (d3 < 0);
            bool hasPos = (d1 > 0) || (d2 > 0) || (d3 > 0);

            return !(hasNeg && hasPos);
        }

        private static float Sign(Vector2 p1, Vector2 p2, Vector2 p3)
        {
            return (p1.x - p3.x) * (p2.y - p3.y) - (p2.x - p3.x) * (p1.y - p3.y);
        }

        private static float DistanceToSegment(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 pa = p - a;
            Vector2 ba = b - a;
            float h = Mathf.Clamp01(Vector2.Dot(pa, ba) / Mathf.Max(0.0001f, Vector2.Dot(ba, ba)));
            return (pa - ba * h).magnitude;
        }

        private static float SdfRoundedBox(Vector2 p, Vector2 center, Vector2 halfSize, float radius)
        {
            Vector2 q = new Vector2(Mathf.Abs(p.x - center.x), Mathf.Abs(p.y - center.y)) - (halfSize - new Vector2(radius, radius));
            Vector2 qMax = new Vector2(Mathf.Max(q.x, 0f), Mathf.Max(q.y, 0f));
            return qMax.magnitude + Mathf.Min(Mathf.Max(q.x, q.y), 0f) - radius;
        }

        private static Sprite CreateProceduralIconSprite(string spriteName, System.Func<Vector2, float> signedDistanceNormalized)
        {
            const int size = 128;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = spriteName,
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                anisoLevel = 8,
                hideFlags = HideFlags.DontSaveInBuild | HideFlags.DontSaveInEditor
            };

            Color32[] pixels = new Color32[size * size];
            float aa = 1.5f / size;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    Vector2 uv = new Vector2((x + 0.5f) / size, (y + 0.5f) / size);
                    float sd = signedDistanceNormalized(uv);
                    float alpha = Mathf.Clamp01(0.5f - sd / aa);
                    byte a = (byte)Mathf.RoundToInt(alpha * 255f);
                    pixels[y * size + x] = new Color32(255, 255, 255, a);
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, false);

            Sprite sp = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 400f);
            sp.name = spriteName;
            return sp;
        }

        private static float SdfTriangle(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
        {
            float d = Mathf.Min(
                Mathf.Min(DistanceToSegment(p, a, b), DistanceToSegment(p, b, c)),
                DistanceToSegment(p, c, a));
            return PointInTriangle(p, a, b, c) ? -d : d;
        }

        public static Sprite GetVectorPlaySprite()
        {
            if (s_VectorPlaySprite != null) return s_VectorPlaySprite;
            Vector2 a = new Vector2(0.28f, 0.18f);
            Vector2 b = new Vector2(0.28f, 0.82f);
            Vector2 c = new Vector2(0.84f, 0.50f);
            s_VectorPlaySprite = CreateProceduralIconSprite("LeSoCo_Vector_Play", uv => SdfTriangle(uv, a, b, c) - 0.025f);
            return s_VectorPlaySprite;
        }

        public static Sprite GetVectorPauseSprite()
        {
            if (s_VectorPauseSprite != null) return s_VectorPauseSprite;
            s_VectorPauseSprite = CreateProceduralIconSprite("LeSoCo_Vector_Pause", uv =>
            {
                float left = SdfRoundedBox(uv, new Vector2(0.35f, 0.50f), new Vector2(0.10f, 0.30f), 0.03f);
                float right = SdfRoundedBox(uv, new Vector2(0.65f, 0.50f), new Vector2(0.10f, 0.30f), 0.03f);
                return Mathf.Min(left, right);
            });
            return s_VectorPauseSprite;
        }

        public static Sprite GetVectorLoopSprite()
        {
            if (s_VectorLoopSprite != null) return s_VectorLoopSprite;
            s_VectorLoopSprite = CreateProceduralIconSprite("LeSoCo_Vector_Loop", uv =>
            {
                Vector2 c = new Vector2(0.50f, 0.50f);
                Vector2 d = uv - c;
                float r = d.magnitude;
                float ang = Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg; // -180..180
                float ring = Mathf.Abs(r - 0.30f) - 0.055f;

                // Two open gaps (around -10..30 deg and 170..-150 deg)
                bool inTopArc = ang >= 25f && ang <= 170f;
                bool inBotArc = ang <= -15f && ang >= -155f;
                float arcDist = (inTopArc || inBotArc) ? ring : 0.2f;

                // Arrowheads at right-top (pointing down-right) and left-bottom (pointing up-left)
                float arrow1 = SdfTriangle(uv, new Vector2(0.83f, 0.54f), new Vector2(0.70f, 0.68f), new Vector2(0.89f, 0.68f)) - 0.01f;
                float arrow2 = SdfTriangle(uv, new Vector2(0.17f, 0.46f), new Vector2(0.30f, 0.32f), new Vector2(0.11f, 0.32f)) - 0.01f;
                return Mathf.Min(arcDist, Mathf.Min(arrow1, arrow2));
            });
            return s_VectorLoopSprite;
        }

        public static Sprite GetVectorSlidersSprite()
        {
            if (s_VectorSlidersSprite != null) return s_VectorSlidersSprite;
            s_VectorSlidersSprite = CreateProceduralIconSprite("LeSoCo_Vector_Sliders", uv =>
            {
                float l1 = DistanceToSegment(uv, new Vector2(0.16f, 0.74f), new Vector2(0.84f, 0.74f)) - 0.035f;
                float l2 = DistanceToSegment(uv, new Vector2(0.16f, 0.50f), new Vector2(0.84f, 0.50f)) - 0.035f;
                float l3 = DistanceToSegment(uv, new Vector2(0.16f, 0.26f), new Vector2(0.84f, 0.26f)) - 0.035f;
                float k1 = (uv - new Vector2(0.34f, 0.74f)).magnitude - 0.09f;
                float k2 = (uv - new Vector2(0.66f, 0.50f)).magnitude - 0.09f;
                float k3 = (uv - new Vector2(0.42f, 0.26f)).magnitude - 0.09f;
                return Mathf.Min(Mathf.Min(l1, Mathf.Min(l2, l3)), Mathf.Min(k1, Mathf.Min(k2, k3)));
            });
            return s_VectorSlidersSprite;
        }

        public static Sprite GetVectorFilmClipSprite()
        {
            if (s_VectorFilmClipSprite != null) return s_VectorFilmClipSprite;
            s_VectorFilmClipSprite = CreateProceduralIconSprite("LeSoCo_Vector_FilmClip", uv =>
            {
                float outer = SdfRoundedBox(uv, new Vector2(0.50f, 0.50f), new Vector2(0.38f, 0.32f), 0.06f);
                float inner = SdfRoundedBox(uv, new Vector2(0.50f, 0.50f), new Vector2(0.31f, 0.25f), 0.03f);
                float frame = Mathf.Max(outer, -inner);
                float barTop = DistanceToSegment(uv, new Vector2(0.18f, 0.67f), new Vector2(0.82f, 0.67f)) - 0.025f;
                float play = SdfTriangle(uv, new Vector2(0.42f, 0.34f), new Vector2(0.42f, 0.58f), new Vector2(0.64f, 0.46f)) - 0.01f;
                return Mathf.Min(frame, Mathf.Min(barTop, play));
            });
            return s_VectorFilmClipSprite;
        }

        public static Sprite GetVectorSaveSprite()
        {
            if (s_VectorSaveSprite != null) return s_VectorSaveSprite;
            s_VectorSaveSprite = CreateProceduralIconSprite("LeSoCo_Vector_Save", uv =>
            {
                float body = SdfRoundedBox(uv, new Vector2(0.50f, 0.50f), new Vector2(0.34f, 0.34f), 0.05f);
                float topSlot = SdfRoundedBox(uv, new Vector2(0.46f, 0.72f), new Vector2(0.16f, 0.09f), 0.015f);
                float label = SdfRoundedBox(uv, new Vector2(0.50f, 0.32f), new Vector2(0.20f, 0.12f), 0.02f);
                return Mathf.Max(body, -Mathf.Min(topSlot, label));
            });
            return s_VectorSaveSprite;
        }

        public static Sprite GetVectorScissorsSprite()
        {
            if (s_VectorScissorsSprite != null) return s_VectorScissorsSprite;
            s_VectorScissorsSprite = CreateProceduralIconSprite("LeSoCo_Vector_Scissors", uv =>
            {
                float b1 = DistanceToSegment(uv, new Vector2(0.34f, 0.34f), new Vector2(0.82f, 0.72f)) - 0.038f;
                float b2 = DistanceToSegment(uv, new Vector2(0.34f, 0.66f), new Vector2(0.82f, 0.28f)) - 0.038f;
                float r1 = Mathf.Abs((uv - new Vector2(0.26f, 0.28f)).magnitude - 0.11f) - 0.035f;
                float r2 = Mathf.Abs((uv - new Vector2(0.26f, 0.72f)).magnitude - 0.11f) - 0.035f;
                return Mathf.Min(Mathf.Min(b1, b2), Mathf.Min(r1, r2));
            });
            return s_VectorScissorsSprite;
        }

        public static Sprite GetVectorImportSprite()
        {
            if (s_VectorImportSprite != null) return s_VectorImportSprite;
            s_VectorImportSprite = CreateProceduralIconSprite("LeSoCo_Vector_Import", uv =>
            {
                float stem = DistanceToSegment(uv, new Vector2(0.50f, 0.82f), new Vector2(0.50f, 0.42f)) - 0.048f;
                float head = SdfTriangle(uv, new Vector2(0.32f, 0.46f), new Vector2(0.68f, 0.46f), new Vector2(0.50f, 0.26f)) - 0.01f;
                float trayBot = DistanceToSegment(uv, new Vector2(0.18f, 0.20f), new Vector2(0.82f, 0.20f)) - 0.042f;
                float trayL = DistanceToSegment(uv, new Vector2(0.18f, 0.20f), new Vector2(0.18f, 0.38f)) - 0.042f;
                float trayR = DistanceToSegment(uv, new Vector2(0.82f, 0.20f), new Vector2(0.82f, 0.38f)) - 0.042f;
                return Mathf.Min(Mathf.Min(stem, head), Mathf.Min(trayBot, Mathf.Min(trayL, trayR)));
            });
            return s_VectorImportSprite;
        }

        public static Sprite GetVectorBackArrowSprite()
        {
            if (s_VectorBackArrowSprite != null) return s_VectorBackArrowSprite;
            s_VectorBackArrowSprite = CreateProceduralIconSprite("LeSoCo_Vector_BackArrow", uv =>
            {
                float top = DistanceToSegment(uv, new Vector2(0.66f, 0.78f), new Vector2(0.34f, 0.50f)) - 0.06f;
                float bot = DistanceToSegment(uv, new Vector2(0.34f, 0.50f), new Vector2(0.66f, 0.22f)) - 0.06f;
                return Mathf.Min(top, bot);
            });
            return s_VectorBackArrowSprite;
        }

        public static Sprite GetVectorHelpSprite()
        {
            if (s_VectorHelpSprite != null) return s_VectorHelpSprite;
            s_VectorHelpSprite = CreateProceduralIconSprite("LeSoCo_Vector_Help", uv =>
            {
                float ring = Mathf.Abs((uv - new Vector2(0.50f, 0.50f)).magnitude - 0.36f) - 0.04f;
                float qArc = Mathf.Abs((uv - new Vector2(0.50f, 0.62f)).magnitude - 0.11f) - 0.038f;
                bool inArc = uv.y >= 0.58f || uv.x >= 0.50f;
                float qTop = inArc ? qArc : 0.2f;
                float qStem = DistanceToSegment(uv, new Vector2(0.50f, 0.52f), new Vector2(0.50f, 0.42f)) - 0.038f;
                float qDot = (uv - new Vector2(0.50f, 0.30f)).magnitude - 0.045f;
                return Mathf.Min(ring, Mathf.Min(qTop, Mathf.Min(qStem, qDot)));
            });
            return s_VectorHelpSprite;
        }

        /// <summary>
        /// Upgrades an Image component to use procedural 4K 9-slice or SDF vector geometry
        /// if it currently uses Unity's legacy low-resolution 16x16 built-in sprites.
        /// </summary>
        public static void UpgradeImageToVectorSurface(Image img)
        {
            if (img == null) return;

            var surf = img.GetComponent<AppleRoundedSurface>();
            if (surf != null)
            {
                surf.ApplySprite();
                return;
            }

            Sprite sp = img.sprite;
            if (sp != null)
            {
                string spName = sp.name;
                if (spName == "UISprite" || spName == "Background" || spName == "InputFieldBackground" ||
                    (spName == "LeSoCo_4K_Vector9Slice_Card" && sp.texture == null))
                {
                    img.sprite = GetVectorCardSprite();
                    img.type = Image.Type.Sliced;
                    img.pixelsPerUnitMultiplier = 1f;
                }
                else if (spName == "LeSoCo_4K_Apple_RoundedCard" && sp.texture == null)
                {
                    img.sprite = GetVectorRoundedCardSprite();
                    img.type = Image.Type.Sliced;
                    img.pixelsPerUnitMultiplier = 1f;
                }
                else if (spName == "LeSoCo_4K_Apple_InnerCard" && sp.texture == null)
                {
                    img.sprite = GetVectorInnerCardSprite();
                    img.type = Image.Type.Sliced;
                    img.pixelsPerUnitMultiplier = 1f;
                }
                else if (spName == "LeSoCo_4K_Apple_Capsule" && sp.texture == null)
                {
                    img.sprite = GetVectorCapsuleSprite();
                    img.type = Image.Type.Sliced;
                    img.pixelsPerUnitMultiplier = 1f;
                }
                else if (spName == "Knob" || (spName == "LeSoCo_4K_Vector_Circle" && sp.texture == null))
                {
                    img.sprite = GetVectorCircleSprite();
                    img.type = Image.Type.Simple;
                }
                else if (spName == "Checkmark" || (spName == "LeSoCo_4K_Vector_Checkmark" && sp.texture == null))
                {
                    img.sprite = GetVectorCheckmarkSprite();
                    img.type = Image.Type.Simple;
                }
                else if (spName == "DropdownArrow" || (spName == "LeSoCo_4K_Vector_DropdownArrow" && sp.texture == null))
                {
                    img.sprite = GetVectorDropdownArrowSprite();
                    img.type = Image.Type.Simple;
                }
            }
        }

        /// <summary>
        /// Tunes a TextMeshPro component and its SDF font material for ultra-crisp 4K vector edges
        /// (extraPadding = true, Softness = 0, PerspectiveFilter = 0, Sharpness = 0.25, FaceDilate = 0.03).
        /// </summary>
        public static void ApplyCrispSDFText(TMP_Text tmp)
        {
            if (tmp == null) return;

            tmp.extraPadding = true;

            TMP_FontAsset font = tmp.font != null ? tmp.font : TMP_Settings.defaultFontAsset;
            if (font != null)
            {
                TuneFontAssetFor4K(font);
            }

            Material mat = tmp.fontSharedMaterial;
            if (mat != null)
            {
                TuneSDFMaterial(mat);
            }
        }

        public static void TuneFontAssetFor4K(TMP_FontAsset font)
        {
            if (font == null) return;

            if (font.atlasTextures != null)
            {
                for (int i = 0; i < font.atlasTextures.Length; i++)
                {
                    Texture2D atlas = font.atlasTextures[i];
                    if (atlas != null)
                    {
                        atlas.filterMode = FilterMode.Bilinear;
                        atlas.anisoLevel = 8;
                        atlas.mipMapBias = -0.5f;
                    }
                }
            }

            if (font.material != null)
            {
                TuneSDFMaterial(font.material);
            }
        }

        public static void TuneSDFMaterial(Material mat)
        {
            if (mat == null) return;
            int id = mat.GetInstanceID();
            if (s_TunedFontMaterialIds.Contains(id)) return;
            s_TunedFontMaterialIds.Add(id);

            // Remove unwanted default outline keyword that chokes small UI glyphs
            if (mat.IsKeywordEnabled("OUTLINE_ON") && mat.name.Contains("LiberationSans SDF Material"))
            {
                mat.DisableKeyword("OUTLINE_ON");
            }

            if (mat.HasProperty(ShaderUtilities.ID_OutlineWidth) && mat.name.Contains("LiberationSans SDF Material"))
            {
                mat.SetFloat(ShaderUtilities.ID_OutlineWidth, 0f);
            }

            if (mat.HasProperty(ShaderUtilities.ID_OutlineSoftness))
            {
                mat.SetFloat(ShaderUtilities.ID_OutlineSoftness, 0f);
            }

            if (mat.HasProperty(ShaderUtilities.ID_FaceDilate))
            {
                float currentDilate = mat.GetFloat(ShaderUtilities.ID_FaceDilate);
                if (Mathf.Abs(currentDilate) < 0.001f)
                {
                    mat.SetFloat(ShaderUtilities.ID_FaceDilate, 0.03f);
                }
            }

            if (mat.HasProperty("_PerspectiveFilter"))
            {
                mat.SetFloat("_PerspectiveFilter", 0f);
            }

            if (mat.HasProperty(ShaderUtilities.ID_Sharpness))
            {
                mat.SetFloat(ShaderUtilities.ID_Sharpness, 0.25f);
            }

            if (mat.HasProperty(ShaderUtilities.ID_UnderlaySoftness))
            {
                float uSoft = mat.GetFloat(ShaderUtilities.ID_UnderlaySoftness);
                if (uSoft > 0.1f) mat.SetFloat(ShaderUtilities.ID_UnderlaySoftness, 0.05f);
            }

            if (mat.mainTexture != null)
            {
                mat.mainTexture.filterMode = FilterMode.Bilinear;
                mat.mainTexture.anisoLevel = 8;
                mat.mainTexture.mipMapBias = -0.5f;
            }
        }

        /// <summary>
        /// Upgrades an entire UI transform hierarchy to 4K vector surfaces and crisp SDF typography.
        /// </summary>
        public static void UpgradeHierarchyToVectorFidelity(Transform root)
        {
            if (root == null) return;

            var images = root.GetComponentsInChildren<Image>(true);
            for (int i = 0; i < images.Length; i++)
            {
                UpgradeImageToVectorSurface(images[i]);
            }

            var texts = root.GetComponentsInChildren<TMP_Text>(true);
            for (int i = 0; i < texts.Length; i++)
            {
                ApplyCrispSDFText(texts[i]);
            }
        }

        /// <summary>
        /// Configures a Canvas and its CanvasScaler for 4K Ultra-HD (3840x2160) with Match = 0.5
        /// and Dynamic Pixels Per Unit = 4, while attaching DynamicScreenAdapter to preserve visual proportions.
        /// </summary>
        public static void ConfigureCanvasFor4K(Canvas canvas, float uiScale = 1.0f)
        {
            if (canvas == null) return;

            canvas.pixelPerfect = false; // Sub-pixel SDF rendering for smooth zoom & scaling

            CanvasScaler scaler = canvas.GetComponent<CanvasScaler>();
            if (scaler == null) scaler = canvas.gameObject.AddComponent<CanvasScaler>();

            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = ReferenceResolution4K;
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = DefaultMatchWidthOrHeight;
            scaler.dynamicPixelsPerUnit = DefaultDynamicPixelsPerUnit;
            scaler.referencePixelsPerUnit = DefaultReferencePixelsPerUnit;

            DynamicScreenAdapter adapter = canvas.GetComponent<DynamicScreenAdapter>();
            if (adapter == null)
            {
                adapter = canvas.gameObject.AddComponent<DynamicScreenAdapter>();
                adapter.uiScale = uiScale;
            }
            adapter.referenceResolution = ReferenceResolution4K;
            adapter.dynamicPixelsPerUnit = DefaultDynamicPixelsPerUnit;
            adapter.defaultMatch = DefaultMatchWidthOrHeight;
            adapter.ConfigureCanvasScaler();

            UpgradeHierarchyToVectorFidelity(canvas.transform);
        }

        // --- Helpers ---
        public static void ApplyPanelStyling(GameObject panelGO, Image bgImage, GameObject headerGO)
        {
            if (bgImage != null)
            {
                bgImage.color = PanelBg;
                UpgradeImageToVectorSurface(bgImage);
            }
            if (panelGO != null)
            {
                var outline = panelGO.GetComponent<Outline>();
                if (outline == null) outline = panelGO.AddComponent<Outline>();
                outline.effectColor = PanelBorder;
                outline.effectDistance = new Vector2(1, -1);
                outline.enabled = true;

                var shadow = panelGO.GetComponent<Shadow>();
                if (shadow == null) shadow = panelGO.AddComponent<Shadow>();
                shadow.effectColor = DropShadow;
                shadow.effectDistance = new Vector2(0, -4);
                shadow.enabled = true;

                UpgradeHierarchyToVectorFidelity(panelGO.transform);
            }
            if (headerGO != null)
            {
                Image hImg = headerGO.GetComponent<Image>();
                if (hImg != null)
                {
                    hImg.color = PanelHeader;
                    UpgradeImageToVectorSurface(hImg);
                }

                var titleTMP = headerGO.transform.Find("Header_Title")?.GetComponent<TextMeshProUGUI>();
                if (titleTMP != null)
                {
                    titleTMP.color = TextPrimary;
                    titleTMP.fontStyle = FontStyles.Bold;
                    ApplyCrispSDFText(titleTMP);
                }

                var colBtn = headerGO.transform.Find("Collapse_Arrow_Btn")?.GetComponent<Image>();
                if (colBtn != null)
                {
                    colBtn.color = BtnSlateDark;
                    UpgradeImageToVectorSurface(colBtn);
                }

                var pinBtn = headerGO.transform.Find("Pin_Btn")?.GetComponent<Image>();
                if (pinBtn != null)
                {
                    pinBtn.color = BtnSlateDark;
                    UpgradeImageToVectorSurface(pinBtn);
                }
            }
        }

        public static void ApplyButtonOutline(GameObject btnGO, Color? customBorder = null)
        {
            if (btnGO == null) return;
            var img = btnGO.GetComponent<Image>();
            if (img != null) UpgradeImageToVectorSurface(img);

            var tmp = btnGO.GetComponentInChildren<TMP_Text>(true);
            if (tmp != null) ApplyCrispSDFText(tmp);

            var outline = btnGO.GetComponent<Outline>();
            if (outline == null) outline = btnGO.AddComponent<Outline>();
            outline.effectColor = customBorder ?? BtnSlateBorder;
            outline.effectDistance = new Vector2(1, -1);
            outline.enabled = true;
        }

        public static void ApplyCardOutline(GameObject cardGO, Color? customBorder = null)
        {
            if (cardGO == null) return;
            var img = cardGO.GetComponent<Image>();
            if (img != null) UpgradeImageToVectorSurface(img);

            var outline = cardGO.GetComponent<Outline>();
            if (outline == null) outline = cardGO.AddComponent<Outline>();
            outline.effectColor = customBorder ?? CardBorder;
            outline.effectDistance = new Vector2(1, -1);
            outline.enabled = true;
        }

        public static void ApplyInputStyling(TMP_InputField input)
        {
            if (input == null) return;
            Image img = input.GetComponent<Image>();
            if (img != null)
            {
                img.color = InputBg;
                UpgradeImageToVectorSurface(img);
            }
            ApplyCardOutline(input.gameObject, InputBorder);

            if (input.textComponent != null)
            {
                input.textComponent.color = TextPrimary;
                ApplyCrispSDFText(input.textComponent);
            }
            if (input.placeholder != null)
            {
                var pTmp = input.placeholder.GetComponent<TextMeshProUGUI>();
                if (pTmp != null)
                {
                    pTmp.color = TextMuted;
                    ApplyCrispSDFText(pTmp);
                }
            }
        }

        // --- Apple Liquid Glass Surface Helpers ---

        private static void RemoveLegacyOutline(GameObject go)
        {
            var outline = go.GetComponent<Outline>();
            if (outline != null)
            {
                if (Application.isPlaying) Object.Destroy(outline);
                else Object.DestroyImmediate(outline);
            }
        }

        private static void RemoveAppleSurfaceAndRim(GameObject go)
        {
            if (go == null) return;
            var surf = go.GetComponent<AppleRoundedSurface>();
            if (surf != null)
            {
                if (Application.isPlaying) Object.Destroy(surf);
                else Object.DestroyImmediate(surf);
            }
            Transform rim = go.transform.Find("Glass_Rim");
            if (rim != null)
            {
                if (Application.isPlaying) Object.Destroy(rim.gameObject);
                else Object.DestroyImmediate(rim.gameObject);
            }
        }

        private static void EnsureGlassRimOverlay(GameObject parent, AppleSurfaceShape rimShape, Color rimColor)
        {
            if (parent == null) return;
            Transform existing = parent.transform.Find("Glass_Rim");
            GameObject rimGO;
            if (existing != null)
            {
                rimGO = existing.gameObject;
            }
            else
            {
                rimGO = new GameObject("Glass_Rim", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(LayoutElement));
                rimGO.transform.SetParent(parent.transform, false);
            }

            RectTransform rt = rimGO.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;

            var le = rimGO.GetComponent<LayoutElement>() ?? rimGO.AddComponent<LayoutElement>();
            le.ignoreLayout = true;

            var img = rimGO.GetComponent<Image>();
            img.color = rimColor;
            img.raycastTarget = false;

            var surf = rimGO.GetComponent<AppleRoundedSurface>() ?? rimGO.AddComponent<AppleRoundedSurface>();
            surf.shape = rimShape;
            surf.ApplySprite();
            rimGO.transform.SetAsLastSibling();
        }

        public static void ApplyAppleGlassCard(GameObject go, Color? bgColor = null, Color? borderColor = null, bool addShadow = true)
        {
            if (go == null) return;
            var img = go.GetComponent<Image>();
            if (img != null)
            {
                img.sprite = GetVectorRoundedCardSprite();
                img.type = Image.Type.Sliced;
                img.pixelsPerUnitMultiplier = 1f;
                img.color = bgColor ?? AppleGlassBg;
            }

            var surf = go.GetComponent<AppleRoundedSurface>() ?? go.AddComponent<AppleRoundedSurface>();
            surf.shape = AppleSurfaceShape.RoundedCard;

            RemoveLegacyOutline(go);
            EnsureGlassRimOverlay(go, AppleSurfaceShape.GlassCardRim, borderColor ?? AppleGlassBorder);

            if (addShadow)
            {
                var shadow = go.GetComponent<Shadow>() ?? go.AddComponent<Shadow>();
                shadow.effectColor = DropShadow;
                shadow.effectDistance = new Vector2(0f, -8f);
                shadow.enabled = true;
            }
        }

        public static void ApplyAppleInnerCard(GameObject go, Color? bgColor = null, Color? borderColor = null)
        {
            if (go == null) return;
            var img = go.GetComponent<Image>();
            if (img != null)
            {
                img.sprite = GetVectorInnerCardSprite();
                img.type = Image.Type.Sliced;
                img.pixelsPerUnitMultiplier = 1f;
                img.color = bgColor ?? AppleCardSurface;
            }

            var surf = go.GetComponent<AppleRoundedSurface>() ?? go.AddComponent<AppleRoundedSurface>();
            surf.shape = AppleSurfaceShape.InnerCard;

            RemoveLegacyOutline(go);
            EnsureGlassRimOverlay(go, AppleSurfaceShape.GroupedCardRim, borderColor ?? new Color(1f, 1f, 1f, 0.12f));
        }

        public static void ApplyApplePill(GameObject go, Color bgColor, Color? borderColor = null)
        {
            if (go == null) return;
            var img = go.GetComponent<Image>();
            if (img != null)
            {
                img.sprite = GetVectorCapsuleSprite();
                img.type = Image.Type.Sliced;
                img.color = bgColor;
            }

            var surf = go.GetComponent<AppleRoundedSurface>() ?? go.AddComponent<AppleRoundedSurface>();
            surf.shape = AppleSurfaceShape.Capsule;
            surf.ApplySprite();

            RemoveLegacyOutline(go);
            if (borderColor.HasValue)
            {
                EnsureGlassRimOverlay(go, AppleSurfaceShape.CapsuleRim, borderColor.Value);
            }

            var tmp = go.GetComponentInChildren<TMP_Text>(true);
            if (tmp != null) ApplyCrispSDFText(tmp);
        }

        public static void ApplyAppleCircle(GameObject go, Color bgColor, Color? borderColor = null)
        {
            if (go == null) return;
            var img = go.GetComponent<Image>();
            if (img != null)
            {
                img.sprite = GetVectorCircleSprite();
                img.type = Image.Type.Simple;
                img.color = bgColor;
            }

            var surf = go.GetComponent<AppleRoundedSurface>() ?? go.AddComponent<AppleRoundedSurface>();
            surf.shape = AppleSurfaceShape.Circle;

            RemoveLegacyOutline(go);
        }

        public static void ApplyAppleInputStyling(TMP_InputField input)
        {
            if (input == null) return;
            bool isMultiline = input.lineType == TMP_InputField.LineType.MultiLineNewline;
            Color defaultRimColor = new Color(1f, 1f, 1f, 0.14f);
            ApplyAppleInnerCard(input.gameObject, AppleInputBg, defaultRimColor);

            if (input.textComponent != null)
            {
                input.textComponent.color = AppleTextPrimary;
                ApplyCrispSDFText(input.textComponent);
            }
            if (input.placeholder != null)
            {
                var pTmp = input.placeholder.GetComponent<TextMeshProUGUI>();
                if (pTmp != null)
                {
                    pTmp.color = AppleTextMuted;
                    ApplyCrispSDFText(pTmp);
                }
            }

            input.customCaretColor = true;
            input.caretColor = AppleBlue;
            input.caretWidth = 2;
            input.selectionColor = new Color(AppleBlue.r, AppleBlue.g, AppleBlue.b, 0.28f);

            if (input.textViewport != null)
            {
                Vector2 oMin = input.textViewport.offsetMin;
                Vector2 oMax = input.textViewport.offsetMax;
                if (oMin.x < 12f) oMin.x = 12f;
                if (oMax.x > -34f) oMax.x = -34f;
                input.textViewport.offsetMin = oMin;
                input.textViewport.offsetMax = oMax;
            }

            // Circular Clear ('×') button inside right edge (Apple HIG text field style)
            Transform existingClear = input.transform.Find("Clear_Btn");
            bool isNewClear = existingClear == null;
            GameObject clearGO;
            if (isNewClear)
            {
                clearGO = new GameObject("Clear_Btn", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button), typeof(LayoutElement));
                clearGO.transform.SetParent(input.transform, false);
            }
            else
            {
                clearGO = existingClear.gameObject;
            }

            var clearLE = clearGO.GetComponent<LayoutElement>() ?? clearGO.AddComponent<LayoutElement>();
            clearLE.ignoreLayout = true;

            RectTransform clearRect = clearGO.GetComponent<RectTransform>();
            if (isMultiline)
            {
                clearRect.anchorMin = new Vector2(1f, 1f);
                clearRect.anchorMax = new Vector2(1f, 1f);
                clearRect.pivot = new Vector2(1f, 1f);
                clearRect.anchoredPosition = new Vector2(-10f, -10f);
            }
            else
            {
                clearRect.anchorMin = new Vector2(1f, 0.5f);
                clearRect.anchorMax = new Vector2(1f, 0.5f);
                clearRect.pivot = new Vector2(1f, 0.5f);
                clearRect.anchoredPosition = new Vector2(-10f, 0f);
            }
            clearRect.sizeDelta = new Vector2(18f, 18f);

            Image clearImg = clearGO.GetComponent<Image>();
            clearImg.sprite = GetVectorCircleSprite();
            clearImg.type = Image.Type.Simple;
            clearImg.color = new Color(0.68f, 0.72f, 0.78f, 0.85f);

            Transform clearTxtT = clearGO.transform.Find("Text");
            TextMeshProUGUI clearTmp = clearTxtT != null
                ? clearTxtT.GetComponent<TextMeshProUGUI>()
                : new GameObject("Text", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
            if (clearTxtT == null)
            {
                clearTmp.transform.SetParent(clearGO.transform, false);
            }
            RectTransform clearTxtRect = clearTmp.rectTransform;
            clearTxtRect.anchorMin = Vector2.zero;
            clearTxtRect.anchorMax = Vector2.one;
            clearTxtRect.offsetMin = Vector2.zero;
            clearTxtRect.offsetMax = Vector2.zero;
            clearTmp.text = "\u00D7";
            clearTmp.fontSize = 13f;
            clearTmp.fontStyle = FontStyles.Bold;
            clearTmp.color = new Color(0.10f, 0.12f, 0.16f, 1f);
            clearTmp.alignment = TextAlignmentOptions.Center;
            clearTmp.raycastTarget = false;

            Button clearBtn = clearGO.GetComponent<Button>();
            clearBtn.onClick.RemoveAllListeners();
            clearBtn.onClick.AddListener(() =>
            {
                input.text = string.Empty;
                input.ActivateInputField();
            });

            clearGO.SetActive(!string.IsNullOrEmpty(input.text));
            if (isNewClear)
            {
                input.onValueChanged.AddListener(val =>
                {
                    if (clearGO != null) clearGO.SetActive(!string.IsNullOrEmpty(val));
                });

                Image rimImg = input.transform.Find("Glass_Rim")?.GetComponent<Image>();
                if (rimImg != null)
                {
                    Color focusColor = new Color(AppleBlue.r, AppleBlue.g, AppleBlue.b, 0.85f);
                    input.onSelect.AddListener(_ => { if (rimImg != null) rimImg.color = focusColor; });
                    input.onDeselect.AddListener(_ => { if (rimImg != null) rimImg.color = defaultRimColor; });
                }
            }
        }

        /// <summary>
        /// Styles a Unity UI Dropdown with a clean rounded-rectangle bar, an inner rounded-square arrow badge,
        /// and a matching dark elevated dropdown menu without checkmarks or oversized scrollbar artifacts.
        /// </summary>
        public static void ApplyAppleDropdownStyling(Dropdown dd, bool pillShape = true)
        {
            if (dd == null) return;

            Color bgColor = new Color(1f, 1f, 1f, 0.10f);
            Color borderColor = new Color(1f, 1f, 1f, 0.16f);
            if (pillShape)
            {
                ApplyApplePill(dd.gameObject, bgColor, borderColor);
            }
            else
            {
                RemoveAppleSurfaceAndRim(dd.gameObject);
                Image ddImg = dd.GetComponent<Image>();
                if (ddImg != null)
                {
                    ddImg.sprite = GetVectorCardSprite();
                    ddImg.type = Image.Type.Sliced;
                    ddImg.pixelsPerUnitMultiplier = 0.5f;
                    ddImg.color = bgColor;
                }
                Outline ddOutline = dd.GetComponent<Outline>() ?? dd.gameObject.AddComponent<Outline>();
                ddOutline.effectColor = borderColor;
                ddOutline.effectDistance = new Vector2(1f, -1f);
                ddOutline.enabled = true;
            }

            if (dd.captionText != null)
            {
                dd.captionText.color = AppleTextPrimary;
                dd.captionText.fontSize = 13;
                dd.captionText.alignment = TextAnchor.MiddleLeft;
                RectTransform capRect = dd.captionText.rectTransform;
                capRect.offsetMin = new Vector2(14f, 6f);
                capRect.offsetMax = new Vector2(-40f, -6f);
            }

            // Rounded-square arrow badge on the right
            Transform arrowT = dd.transform.Find("Arrow_Badge/Arrow") ?? dd.transform.Find("Arrow");
            Transform existingBadge = dd.transform.Find("Arrow_Badge");
            GameObject badgeGO;
            if (existingBadge != null)
            {
                badgeGO = existingBadge.gameObject;
            }
            else
            {
                badgeGO = new GameObject("Arrow_Badge", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(LayoutElement));
                badgeGO.transform.SetParent(dd.transform, false);
            }

            RectTransform badgeRect = badgeGO.GetComponent<RectTransform>();
            badgeRect.anchorMin = new Vector2(1f, 0.5f);
            badgeRect.anchorMax = new Vector2(1f, 0.5f);
            badgeRect.pivot = new Vector2(1f, 0.5f);
            badgeRect.anchoredPosition = new Vector2(-8f, 0f);
            badgeRect.sizeDelta = new Vector2(24f, 24f);

            var badgeLE = badgeGO.GetComponent<LayoutElement>() ?? badgeGO.AddComponent<LayoutElement>();
            badgeLE.ignoreLayout = true;

            RemoveAppleSurfaceAndRim(badgeGO);
            RemoveLegacyOutline(badgeGO);
            Image badgeImg = badgeGO.GetComponent<Image>();
            if (badgeImg != null)
            {
                badgeImg.sprite = GetVectorCardSprite();
                badgeImg.type = Image.Type.Sliced;
                badgeImg.pixelsPerUnitMultiplier = 0.7f;
                badgeImg.color = new Color(0f, 0f, 0f, 0.24f);
                badgeImg.raycastTarget = false;
            }

            if (arrowT != null)
            {
                if (arrowT.parent != badgeGO.transform)
                {
                    arrowT.SetParent(badgeGO.transform, false);
                }
                RectTransform arrowRect = arrowT as RectTransform;
                if (arrowRect != null)
                {
                    arrowRect.anchorMin = new Vector2(0.5f, 0.5f);
                    arrowRect.anchorMax = new Vector2(0.5f, 0.5f);
                    arrowRect.pivot = new Vector2(0.5f, 0.5f);
                    arrowRect.anchoredPosition = Vector2.zero;
                    arrowRect.sizeDelta = new Vector2(12f, 12f);
                }
                Image arrowImg = arrowT.GetComponent<Image>();
                if (arrowImg != null)
                {
                    arrowImg.sprite = GetVectorDropdownArrowSprite();
                    arrowImg.color = AppleTextPrimary;
                    arrowImg.raycastTarget = false;
                }
            }

            dd.alphaFadeSpeed = 0.14f;
            AppleDropdownAnimator anim = dd.GetComponent<AppleDropdownAnimator>() ?? dd.gameObject.AddComponent<AppleDropdownAnimator>();
            anim.arrowRect = arrowT as RectTransform;

            // Style Template popup list to match the top bar cleanly
            Transform templateT = dd.template != null ? dd.template : dd.transform.Find("Template");
            if (templateT != null)
            {
                RectTransform templateRect = templateT as RectTransform;
                if (templateRect != null)
                {
                    templateRect.anchorMin = new Vector2(0f, 0f);
                    templateRect.anchorMax = new Vector2(1f, 0f);
                    templateRect.pivot = new Vector2(0.5f, 1f);
                    templateRect.anchoredPosition = new Vector2(0f, -4f);
                    templateRect.sizeDelta = new Vector2(0f, templateRect.sizeDelta.y);
                }

                RemoveAppleSurfaceAndRim(templateT.gameObject);
                Image templateImg = templateT.GetComponent<Image>();
                if (templateImg != null)
                {
                    templateImg.sprite = GetVectorCardSprite();
                    templateImg.type = Image.Type.Sliced;
                    templateImg.pixelsPerUnitMultiplier = 0.5f;
                    templateImg.color = new Color(0.13f, 0.15f, 0.19f, 0.98f);
                }
                Outline templateOutline = templateT.GetComponent<Outline>() ?? templateT.gameObject.AddComponent<Outline>();
                templateOutline.effectColor = new Color(1f, 1f, 1f, 0.14f);
                templateOutline.effectDistance = new Vector2(1f, -1f);
                templateOutline.enabled = true;

                Shadow templateShadow = templateT.GetComponent<Shadow>() ?? templateT.gameObject.AddComponent<Shadow>();
                templateShadow.effectColor = DropShadow;
                templateShadow.effectDistance = new Vector2(0f, -6f);
                templateShadow.enabled = true;

                RectTransform viewportRect = templateT.Find("Viewport") as RectTransform;
                if (viewportRect != null)
                {
                    viewportRect.offsetMin = new Vector2(4f, 4f);
                    viewportRect.offsetMax = new Vector2(-16f, -4f);
                }

                ScrollRect scrollRect = templateT.GetComponent<ScrollRect>();
                if (scrollRect != null)
                {
                    scrollRect.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHideAndExpandViewport;
                    scrollRect.verticalScrollbarSpacing = 8f;
                }

                Transform itemT = templateT.Find("Viewport/Content/Item");
                if (itemT != null)
                {
                    RectTransform itemRect = itemT as RectTransform;
                    if (itemRect != null)
                    {
                        itemRect.sizeDelta = new Vector2(itemRect.sizeDelta.x, 30f);
                    }

                    Toggle itemToggle = itemT.GetComponent<Toggle>();
                    Image itemBg = itemT.Find("Item Background")?.GetComponent<Image>();
                    if (itemBg != null)
                    {
                        itemBg.sprite = GetVectorCardSprite();
                        itemBg.type = Image.Type.Sliced;
                        itemBg.pixelsPerUnitMultiplier = 0.8f;
                        itemBg.color = Color.white;
                    }
                    if (itemToggle != null)
                    {
                        ColorBlock cb = itemToggle.colors;
                        cb.normalColor = new Color(1f, 1f, 1f, 0.0f);
                        cb.highlightedColor = new Color(1f, 1f, 1f, 0.10f);
                        cb.pressedColor = new Color(1f, 1f, 1f, 0.16f);
                        cb.selectedColor = new Color(1f, 1f, 1f, 0.06f);
                        cb.disabledColor = new Color(1f, 1f, 1f, 0.02f);
                        cb.colorMultiplier = 1f;
                        cb.fadeDuration = 0.08f;
                        itemToggle.colors = cb;
                        itemToggle.graphic = null;
                    }

                    Transform checkmarkT = itemT.Find("Item Checkmark");
                    if (checkmarkT != null) checkmarkT.gameObject.SetActive(false);

                    Text itemLbl = itemT.Find("Item Label")?.GetComponent<Text>();
                    if (itemLbl != null)
                    {
                        itemLbl.rectTransform.offsetMin = new Vector2(10f, 2f);
                        itemLbl.rectTransform.offsetMax = new Vector2(-8f, -2f);
                        itemLbl.color = AppleTextPrimary;
                        itemLbl.fontSize = 13;
                        itemLbl.alignment = TextAnchor.MiddleLeft;
                        itemLbl.horizontalOverflow = HorizontalWrapMode.Overflow;
                    }
                }

                Transform sbT = templateT.Find("Scrollbar");
                if (sbT != null)
                {
                    RectTransform sbRect = sbT as RectTransform;
                    if (sbRect != null)
                    {
                        sbRect.anchorMin = new Vector2(1f, 0f);
                        sbRect.anchorMax = new Vector2(1f, 1f);
                        sbRect.pivot = new Vector2(1f, 0.5f);
                        sbRect.anchoredPosition = new Vector2(-6f, 0f);
                        sbRect.sizeDelta = new Vector2(6f, -16f);
                    }
                    Image sbImg = sbT.GetComponent<Image>();
                    if (sbImg != null)
                    {
                        sbImg.color = Color.clear;
                    }

                    RectTransform slidingRect = sbT.Find("Sliding Area") as RectTransform;
                    if (slidingRect != null)
                    {
                        slidingRect.offsetMin = Vector2.zero;
                        slidingRect.offsetMax = Vector2.zero;
                    }

                    Transform handleT = sbT.Find("Sliding Area/Handle");
                    if (handleT != null)
                    {
                        RectTransform handleRect = handleT as RectTransform;
                        if (handleRect != null) handleRect.sizeDelta = Vector2.zero;
                        Image handleImg = handleT.GetComponent<Image>();
                        if (handleImg != null)
                        {
                            handleImg.sprite = GetVectorCapsuleSprite();
                            handleImg.type = Image.Type.Sliced;
                            handleImg.pixelsPerUnitMultiplier = 10.5f;
                            handleImg.color = new Color(1f, 1f, 1f, 0.72f);
                        }
                    }
                }
            }
        }

        /// <summary>
        /// Returns true if any input field (TMP_InputField or legacy InputField) currently has focus
        /// or is the selected UI element, meaning keyboard strokes should be directed to text input
        /// rather than triggering application hotkeys.
        /// </summary>
        public static bool IsAnyInputFieldFocused()
        {
            if (UnityEngine.EventSystems.EventSystem.current != null)
            {
                GameObject selected = UnityEngine.EventSystems.EventSystem.current.currentSelectedGameObject;
                if (selected != null)
                {
                    var tmp = selected.GetComponentInParent<TMP_InputField>();
                    if (tmp != null && tmp.isFocused) return true;

                    var legacy = selected.GetComponentInParent<UnityEngine.UI.InputField>();
                    if (legacy != null && legacy.isFocused) return true;
                }
            }

            if (AnnotationToolboxPanel.Instance != null)
            {
                if (AnnotationToolboxPanel.Instance.commentInput != null && AnnotationToolboxPanel.Instance.commentInput.isFocused) return true;
                if (AnnotationToolboxPanel.Instance.titleInput != null && AnnotationToolboxPanel.Instance.titleInput.isFocused) return true;
            }

            if (Annotation3DMarker.ActiveMarker != null &&
                Annotation3DMarker.ActiveMarker.noteCard != null &&
                Annotation3DMarker.ActiveMarker.noteCard.IsAnyInputFocused())
            {
                return true;
            }

            return false;
        }
    }
}
