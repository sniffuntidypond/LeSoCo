using UnityEngine;
using UnityEngine.UI;

namespace LeSoCo.UI
{
    /// <summary>
    /// Animates a Unity UI Dropdown's chevron arrow rotation (0° <-> 180°)
    /// and smoothly expands/collapses the spawned "Dropdown List" popup.
    /// </summary>
    public class AppleDropdownAnimator : MonoBehaviour
    {
        public RectTransform arrowRect;
        public float duration = 0.16f;

        private bool isOpen;
        private float animElapsed = 1f;
        private float startAngle;
        private float targetAngle;
        private float startScaleY = 1f;
        private float targetScaleY = 1f;
        private Transform trackedList;

        private void Awake()
        {
            if (arrowRect == null)
            {
                Transform t = transform.Find("Arrow_Badge/Arrow") ?? transform.Find("Arrow");
                if (t != null) arrowRect = t as RectTransform;
            }
        }

        private void OnDisable()
        {
            isOpen = false;
            animElapsed = duration;
            trackedList = null;
            if (arrowRect != null)
            {
                arrowRect.localEulerAngles = Vector3.zero;
            }
        }

        private void Update()
        {
            Transform listT = transform.Find("Dropdown List");
            bool listActive = false;
            if (listT != null && listT.gameObject.activeInHierarchy)
            {
                CanvasGroup cg = listT.GetComponent<CanvasGroup>();
                listActive = (cg == null || cg.blocksRaycasts);
            }

            if (listActive != isOpen || (listActive && listT != trackedList))
            {
                isOpen = listActive;
                trackedList = listT;
                animElapsed = 0f;

                if (arrowRect != null)
                {
                    float cur = arrowRect.localEulerAngles.z;
                    if (cur > 180f) cur -= 360f;
                    startAngle = cur;
                }
                else
                {
                    startAngle = isOpen ? 0f : 180f;
                }
                targetAngle = isOpen ? 180f : 0f;

                if (isOpen)
                {
                    startScaleY = 0.05f;
                    targetScaleY = 1f;
                    if (trackedList != null)
                    {
                        trackedList.localScale = new Vector3(1f, startScaleY, 1f);
                    }
                }
                else
                {
                    startScaleY = trackedList != null ? trackedList.localScale.y : 1f;
                    targetScaleY = 0.05f;
                }
            }

            if (animElapsed < duration)
            {
                animElapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(animElapsed / Mathf.Max(0.01f, duration));
                float eased = 1f - Mathf.Pow(1f - t, 3f);

                if (arrowRect != null)
                {
                    float angle = Mathf.Lerp(startAngle, targetAngle, eased);
                    arrowRect.localEulerAngles = new Vector3(0f, 0f, angle);
                }

                if (trackedList != null)
                {
                    float sy = Mathf.Lerp(startScaleY, targetScaleY, eased);
                    trackedList.localScale = new Vector3(1f, sy, 1f);
                }
            }
        }
    }
}
