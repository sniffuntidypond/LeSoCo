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
    /// </summary>
    [ExecuteAlways]
    [RequireComponent(typeof(Image))]
    public class AppleRoundedSurface : MonoBehaviour
    {
        public AppleSurfaceShape shape = AppleSurfaceShape.RoundedCard;

        private Image cachedImage;

        private void Awake()
        {
            ApplySprite();
        }

        private void OnEnable()
        {
            ApplySprite();
        }

        public void ApplySprite()
        {
            if (cachedImage == null) cachedImage = GetComponent<Image>();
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
                    cachedImage.pixelsPerUnitMultiplier = 1f;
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
                    cachedImage.pixelsPerUnitMultiplier = 1f;
                    break;
            }
        }
    }
}
