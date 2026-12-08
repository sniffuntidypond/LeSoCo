using UnityEngine;
using UnityEngine.UI;

namespace LeSoCo.UI
{
    /// <summary>
    /// iOS 26-style animated pill switch wrapping a standard Unity UI Toggle.
    /// Features a sleek capsule track (#007AFF Apple System Blue ON / #38383D OFF) and
    /// an elongated white pill thumb that glides smoothly on toggle.
    /// </summary>
    [RequireComponent(typeof(Toggle))]
    public class AppleSwitchToggle : MonoBehaviour
    {
        public Toggle targetToggle;
        public Image trackImage;
        public RectTransform thumbRect;

        public Color onTrackColor = new Color(0.000f, 0.478f, 1.000f, 1f);  // #007AFF Apple System Blue
        public Color offTrackColor = new Color(0.220f, 0.220f, 0.239f, 1f); // #38383D Dark Switch Track

        public float offThumbX = -9f;
        public float onThumbX = 9f;
        public float animationSpeed = 14f;

        private float currentProgress;

        private void Awake()
        {
            if (targetToggle == null) targetToggle = GetComponent<Toggle>();
            if (targetToggle != null)
            {
                currentProgress = targetToggle.isOn ? 1f : 0f;
                targetToggle.onValueChanged.AddListener(OnToggleChanged);
            }
            ApplyVisualsImmediate();
        }

        private void OnEnable()
        {
            if (targetToggle == null) targetToggle = GetComponent<Toggle>();
            if (targetToggle != null)
            {
                currentProgress = targetToggle.isOn ? 1f : 0f;
            }
            ApplyVisualsImmediate();
        }

        private void OnDestroy()
        {
            if (targetToggle != null)
            {
                targetToggle.onValueChanged.RemoveListener(OnToggleChanged);
            }
        }

        private void OnToggleChanged(bool isOn)
        {
            if (!Application.isPlaying)
            {
                currentProgress = isOn ? 1f : 0f;
                ApplyVisualsImmediate();
            }
        }

        private void Update()
        {
            if (targetToggle == null) return;
            float target = targetToggle.isOn ? 1f : 0f;
            if (!Mathf.Approximately(currentProgress, target))
            {
                currentProgress = Mathf.MoveTowards(currentProgress, target, Time.unscaledDeltaTime * animationSpeed);
                ApplyVisualsImmediate();
            }
        }

        private void OnRectTransformDimensionsChange()
        {
            ApplyVisualsImmediate();
        }

        public void ApplyVisualsImmediate()
        {
            if (trackImage != null)
            {
                trackImage.color = Color.Lerp(offTrackColor, onTrackColor, currentProgress);
            }
            if (thumbRect != null)
            {
                float resolvedOffX = offThumbX;
                float resolvedOnX = onThumbX;

                RectTransform trackRect = trackImage != null ? trackImage.rectTransform : GetComponent<RectTransform>();
                if (trackRect != null)
                {
                    float trackWidth = trackRect.rect.width > 1f ? trackRect.rect.width : trackRect.sizeDelta.x;
                    float thumbWidth = thumbRect.rect.width > 1f ? thumbRect.rect.width : thumbRect.sizeDelta.x;
                    if (trackWidth > thumbWidth + 4f && thumbWidth > 1f)
                    {
                        float halfTravel = Mathf.Max(2f, (trackWidth - thumbWidth) * 0.5f - 2f);
                        resolvedOffX = -halfTravel;
                        resolvedOnX = halfTravel;
                    }
                }

                Vector2 pos = thumbRect.anchoredPosition;
                pos.x = Mathf.Lerp(resolvedOffX, resolvedOnX, currentProgress);
                thumbRect.anchoredPosition = pos;
            }
        }
    }
}
