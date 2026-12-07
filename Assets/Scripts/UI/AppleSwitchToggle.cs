using UnityEngine;
using UnityEngine.UI;

namespace LeSoCo.UI
{
    /// <summary>
    /// iOS 26-style animated pill switch wrapping a standard Unity UI Toggle.
    /// Features a sleek capsule track (#34C759 Apple Green ON / #38383D OFF) and
    /// an elongated white pill thumb that glides smoothly on toggle.
    /// </summary>
    [RequireComponent(typeof(Toggle))]
    public class AppleSwitchToggle : MonoBehaviour
    {
        public Toggle targetToggle;
        public Image trackImage;
        public RectTransform thumbRect;

        public Color onTrackColor = new Color(0.204f, 0.780f, 0.349f, 1f);  // #34C759 Apple System Green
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

        public void ApplyVisualsImmediate()
        {
            if (trackImage != null)
            {
                trackImage.color = Color.Lerp(offTrackColor, onTrackColor, currentProgress);
            }
            if (thumbRect != null)
            {
                Vector2 pos = thumbRect.anchoredPosition;
                pos.x = Mathf.Lerp(offThumbX, onThumbX, currentProgress);
                thumbRect.anchoredPosition = pos;
            }
        }
    }
}
