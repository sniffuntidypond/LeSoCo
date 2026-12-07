using UnityEngine;
using UnityEngine.UI;

namespace LeSoCo.UI
{
    /// <summary>
    /// iOS / macOS-style animated pill switch wrapping a standard Unity UI Toggle.
    /// Smoothly animates track fill color and circular white thumb offset when toggled.
    /// </summary>
    [RequireComponent(typeof(Toggle))]
    public class AppleSwitchToggle : MonoBehaviour
    {
        public Toggle targetToggle;
        public Image trackImage;
        public RectTransform thumbRect;

        public Color onTrackColor = new Color(0.188f, 0.820f, 0.345f, 1f);
        public Color offTrackColor = new Color(0.24f, 0.24f, 0.27f, 1f);

        public float offThumbX = -10f;
        public float onThumbX = 10f;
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
