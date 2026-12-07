using UnityEngine;
using UnityEngine.UI;

namespace LeSoCo.UI
{
    public enum AppleSurfaceShape
    {
        RoundedCard,
        InnerCard,
        Capsule,
        Circle,
        StandardCard,
        GlassCardRim,
        GroupedCardRim,
        CapsuleRim
    }

    /// <summary>
    /// Ensures procedural 4K SDF vector sprites and Liquid Glass specular rims are automatically bound
    /// on scene load, in Edit Mode, and in standalone builds.
    /// Dynamically tunes pixelsPerUnitMultiplier on Capsule / CapsuleRim shapes so end caps are always
    /// mathematically exact semicircles (radius = height / 2) like iOS stadium pill buttons.
    /// </summary>
    [ExecuteAlways]
    [RequireComponent(typeof(Image))]
    public class AppleRoundedSurface : MonoBehaviour
    {
        public AppleSurfaceShape shape = AppleSurfaceShape.RoundedCard;

        private Image cachedImage;
        private RectTransform cachedRect;

        private void Awake()
        {
            ApplySprite();
        }

        private void OnEnable()
        {
            ApplySprite();
        }

        private void OnRectTransformDimensionsChange()
        {
            if (shape == AppleSurfaceShape.Capsule || shape == AppleSurfaceShape.CapsuleRim)
            {
                ApplyCapsulePpuMultiplier();
            }
        }

        public void ApplySprite()
        {
            if (cachedImage == null) cachedImage = GetComponent<Image>();
            if (cachedRect == null) cachedRect = GetComponent<RectTransform>();
            if (cachedImage == null) return;

            switch (shape)
            {
                case AppleSurfaceShape.RoundedCard:
                    cachedImage.sprite = ModernUITheme.GetVectorRoundedCardSprite();
                    cachedImage.type = Image.Type.Sliced;
                    cachedImage.pixelsPerUnitMultiplier = 1f;
                    break;
                case AppleSurfaceShape.InnerCard:
                    cachedImage.sprite = ModernUITheme.GetVectorInnerCardSprite();
                    cachedImage.type = Image.Type.Sliced;
                    cachedImage.pixelsPerUnitMultiplier = 1f;
                    break;
                case AppleSurfaceShape.Capsule:
                    cachedImage.sprite = ModernUITheme.GetVectorCapsuleSprite();
                    cachedImage.type = Image.Type.Sliced;
                    ApplyCapsulePpuMultiplier();
                    break;
                case AppleSurfaceShape.Circle:
                    cachedImage.sprite = ModernUITheme.GetVectorCircleSprite();
                    cachedImage.type = Image.Type.Simple;
                    break;
                case AppleSurfaceShape.StandardCard:
                    cachedImage.sprite = ModernUITheme.GetVectorCardSprite();
                    cachedImage.type = Image.Type.Sliced;
                    cachedImage.pixelsPerUnitMultiplier = 1f;
                    break;
                case AppleSurfaceShape.GlassCardRim:
                    cachedImage.sprite = ModernUITheme.GetVectorGlassCardRimSprite();
                    cachedImage.type = Image.Type.Sliced;
                    cachedImage.pixelsPerUnitMultiplier = 1f;
                    break;
                case AppleSurfaceShape.GroupedCardRim:
                    cachedImage.sprite = ModernUITheme.GetVectorGroupedCardRimSprite();
                    cachedImage.type = Image.Type.Sliced;
                    cachedImage.pixelsPerUnitMultiplier = 1f;
                    break;
                case AppleSurfaceShape.CapsuleRim:
                    cachedImage.sprite = ModernUITheme.GetVectorCapsuleRimSprite();
                    cachedImage.type = Image.Type.Sliced;
                    ApplyCapsulePpuMultiplier();
                    break;
            }
        }

        private void ApplyCapsulePpuMultiplier()
        {
            if (cachedImage == null) cachedImage = GetComponent<Image>();
            if (cachedRect == null) cachedRect = GetComponent<RectTransform>();
            if (cachedImage == null || cachedRect == null) return;

            float h = cachedRect.rect.height;
            if (h <= 1f)
            {
                h = cachedRect.sizeDelta.y;
            }
            if (h <= 1f)
            {
                var le = GetComponent<LayoutElement>();
                if (le != null && le.preferredHeight > 1f) h = le.preferredHeight;
            }
            if (h <= 1f) h = 38f;

            // Capsule sprite is 256x256 at 400 PPU with 126px slice border -> 31.5 UI units unscaled.
            // Setting pixelsPerUnitMultiplier = 63f / h scales the border to exactly h * 0.5f (true semicircle caps).
            cachedImage.pixelsPerUnitMultiplier = Mathf.Clamp(63f / h, 0.25f, 12f);
        }
    }
}
