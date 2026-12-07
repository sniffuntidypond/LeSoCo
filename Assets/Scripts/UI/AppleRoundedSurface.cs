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
        StandardCard
    }

    /// <summary>
    /// Ensures procedural 4K SDF vector sprites are automatically bound on scene load,
    /// in Edit Mode, and in standalone builds (since procedural Texture2D assets are not serialized into .unity scenes).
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
            }
        }
    }
}
