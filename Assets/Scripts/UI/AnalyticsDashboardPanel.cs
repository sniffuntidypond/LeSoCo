using UnityEngine;
using UnityEngine.UI;
using TMPro;

namespace LeSoCo.UI
{
    public class AnalyticsDashboardPanel : MonoBehaviour
    {
        public PoseAssess.CoachMetricsAnalyzer analyzer;

        [Header("UI Elements - Shoulder")]
        public TextMeshProUGUI coachShoulderText;
        public TextMeshProUGUI traineeShoulderText;
        public Slider coachShoulderSlider;
        public Slider traineeShoulderSlider;
        public Image coachShoulderBarFill;
        public Image traineeShoulderBarFill;
        public TextMeshProUGUI shoulderDeltaText;

        [Header("UI Elements - Arm Elevation")]
        public TextMeshProUGUI coachArmText;
        public TextMeshProUGUI traineeArmText;
        public Slider coachArmSlider;
        public Slider traineeArmSlider;
        public Image coachArmBarFill;
        public Image traineeArmBarFill;
        public TextMeshProUGUI armDeltaText;
        
        [Header("UI Elements - Feedback")]
        public TextMeshProUGUI feedbackText;

        [Header("UI Elements - Coaching Report")]
        public Button exportPdfButton;
        public TextMeshProUGUI pdfStatusText;

        private void Awake()
        {
            EnsureAnalyzer();
            HideSliders();
            EnsureCleanLayout();
        }

        private void Start()
        {
            EnsureAnalyzer();
            HideSliders();
            EnsureCleanLayout();
            WirePdfButton();
        }

        public void WirePdfButton()
        {
            if (exportPdfButton != null)
            {
                exportPdfButton.onClick.RemoveAllListeners();
                exportPdfButton.onClick.AddListener(ExportSessionPdf);
            }
        }

        public void ExportSessionPdf()
        {
            bool ok = Reporting.SessionPdfReportGenerator.ExportActiveSessionWithDialog(out string status);
            if (pdfStatusText != null)
            {
                pdfStatusText.text = status;
                pdfStatusText.color = ok ? ModernUITheme.AppleGreen : ModernUITheme.AppleAmber;
            }
        }

        public void EnsureAnalyzer()
        {
            if (analyzer == null)
            {
                analyzer = PoseAssess.CoachMetricsAnalyzer.Instance ?? FindFirstObjectByType<PoseAssess.CoachMetricsAnalyzer>();
                if (analyzer == null)
                {
                    analyzer = gameObject.AddComponent<PoseAssess.CoachMetricsAnalyzer>();
                }
            }
        }

        public void HideSliders()
        {
            if (coachShoulderSlider != null) coachShoulderSlider.gameObject.SetActive(false);
            if (traineeShoulderSlider != null) traineeShoulderSlider.gameObject.SetActive(false);
            if (coachArmSlider != null) coachArmSlider.gameObject.SetActive(false);
            if (traineeArmSlider != null) traineeArmSlider.gameObject.SetActive(false);

            // Also search all child sliders in the panel to guarantee all black lines are removed
            Slider[] allSliders = GetComponentsInChildren<Slider>(true);
            foreach (var s in allSliders)
            {
                if (s != null) s.gameObject.SetActive(false);
            }

            if (coachShoulderText != null && coachShoulderText.transform.parent != null && coachShoulderText.transform.parent.parent != null)
            {
                Slider[] panelSliders = coachShoulderText.transform.parent.parent.GetComponentsInChildren<Slider>(true);
                foreach (var s in panelSliders)
                {
                    if (s != null) s.gameObject.SetActive(false);
                }
            }
        }

        public void EnsureCleanLayout()
        {
            if (StudioNavigationController.Instance != null ||
                FindFirstObjectByType<StudioNavigationController>(FindObjectsInactive.Include) != null)
            {
                return;
            }

            SetTextLayout(coachShoulderText, 22f);
            SetTextLayout(traineeShoulderText, 22f);
            SetTextLayout(coachArmText, 22f);
            SetTextLayout(traineeArmText, 22f);
            if (feedbackText != null)
            {
                SetTextLayout(feedbackText, 40f);
            }

            Transform contentArea = null;

            FixSection(coachShoulderText != null ? coachShoulderText.transform.parent : null, ref contentArea);
            FixSection(coachArmText != null ? coachArmText.transform.parent : null, ref contentArea);
            FixSection(feedbackText != null ? feedbackText.transform.parent : null, ref contentArea);

            if (contentArea != null)
            {
                Image contentImg = contentArea.GetComponent<Image>();
                if (contentImg != null)
                {
                    contentImg.color = ModernUITheme.CardBg;
                }

                VerticalLayoutGroup contentVlg = contentArea.GetComponent<VerticalLayoutGroup>();
                if (contentVlg != null)
                {
                    contentVlg.padding = new RectOffset(15, 15, 15, 15);
                    contentVlg.spacing = 12f;
                    contentVlg.childControlWidth = true;
                    contentVlg.childControlHeight = true;
                    contentVlg.childForceExpandWidth = true;
                    contentVlg.childForceExpandHeight = false;
                }

                DockablePanel dockable = contentArea.GetComponentInParent<DockablePanel>();
                if (dockable != null && dockable.panelRect != null)
                {
                    dockable.expandedHeight = 390f;
                    if (!dockable.IsFolded)
                    {
                        dockable.panelRect.sizeDelta = new Vector2(dockable.panelRect.sizeDelta.x, 390f);
                    }
                    LayoutRebuilder.ForceRebuildLayoutImmediate(dockable.panelRect);
                }
                else
                {
                    RectTransform cRect = contentArea.GetComponent<RectTransform>();
                    if (cRect != null) LayoutRebuilder.ForceRebuildLayoutImmediate(cRect);
                }
            }
        }

        private void FixSection(Transform sectionT, ref Transform contentArea)
        {
            if (sectionT == null) return;
            if (contentArea == null) contentArea = sectionT.parent;

            Image sImg = sectionT.GetComponent<Image>();
            if (sImg != null) sImg.color = new Color(0.06f, 0.08f, 0.12f, 0.75f);
            ModernUITheme.ApplyCardOutline(sectionT.gameObject, ModernUITheme.CardBorder);

            Transform labelT = sectionT.Find("Label");
            if (labelT != null)
            {
                TextMeshProUGUI labelTmp = labelT.GetComponent<TextMeshProUGUI>();
                if (labelTmp != null)
                {
                    SetTextLayout(labelTmp, 20f);
                    labelTmp.color = ModernUITheme.TextSecondary;
                    labelTmp.fontStyle = FontStyles.Bold;
                }
            }

            VerticalLayoutGroup vlg = sectionT.GetComponent<VerticalLayoutGroup>();
            if (vlg != null)
            {
                vlg.padding = new RectOffset(15, 15, 10, 10);
                vlg.spacing = 5f;
                vlg.childControlWidth = true;
                vlg.childControlHeight = true;
                vlg.childForceExpandWidth = true;
                vlg.childForceExpandHeight = false;
            }
        }

        private void SetTextLayout(TextMeshProUGUI tmp, float minHeight)
        {
            if (tmp == null) return;
            LayoutElement le = tmp.GetComponent<LayoutElement>();
            if (le == null) le = tmp.gameObject.AddComponent<LayoutElement>();
            le.minHeight = minHeight;
            le.preferredHeight = minHeight;
            le.flexibleHeight = 0;
        }

        private void Update()
        {
            if (analyzer == null)
            {
                EnsureAnalyzer();
                if (analyzer == null) return;
            }

            // Update UI elements
            bool isApple = coachShoulderBarFill != null || traineeShoulderBarFill != null || shoulderDeltaText != null;
            if (isApple)
            {
                if (coachShoulderText != null) coachShoulderText.text = $"{analyzer.coachShoulderAngle:F1}\u00B0";
                if (traineeShoulderText != null) traineeShoulderText.text = $"{analyzer.traineeShoulderAngle:F1}\u00B0";
                if (coachArmText != null) coachArmText.text = $"{analyzer.coachArmElevation:F1}\u00B0";
                if (traineeArmText != null) traineeArmText.text = $"{analyzer.traineeArmElevation:F1}\u00B0";
            }
            else
            {
                if (coachShoulderText != null) coachShoulderText.text = $"<color=#FBBF24><b>Coach:</b></color> <color=#F8FAFC>{analyzer.coachShoulderAngle:F1}\u00B0</color>";
                if (traineeShoulderText != null) traineeShoulderText.text = $"<color=#38BDF8><b>Trainee:</b></color> <color=#F8FAFC>{analyzer.traineeShoulderAngle:F1}\u00B0</color>";
                if (coachArmText != null) coachArmText.text = $"<color=#FBBF24><b>Coach:</b></color> <color=#F8FAFC>{analyzer.coachArmElevation:F1}\u00B0</color>";
                if (traineeArmText != null) traineeArmText.text = $"<color=#38BDF8><b>Trainee:</b></color> <color=#F8FAFC>{analyzer.traineeArmElevation:F1}\u00B0</color>";
            }

            if (coachShoulderSlider != null && coachShoulderSlider.gameObject.activeSelf) coachShoulderSlider.value = analyzer.coachShoulderAngle;
            if (traineeShoulderSlider != null && traineeShoulderSlider.gameObject.activeSelf) traineeShoulderSlider.value = analyzer.traineeShoulderAngle;
            if (coachArmSlider != null && coachArmSlider.gameObject.activeSelf) coachArmSlider.value = analyzer.coachArmElevation;
            if (traineeArmSlider != null && traineeArmSlider.gameObject.activeSelf) traineeArmSlider.value = analyzer.traineeArmElevation;

            UpdateBarFill(coachShoulderBarFill, analyzer.coachShoulderAngle);
            UpdateBarFill(traineeShoulderBarFill, analyzer.traineeShoulderAngle);
            UpdateBarFill(coachArmBarFill, analyzer.coachArmElevation);
            UpdateBarFill(traineeArmBarFill, analyzer.traineeArmElevation);

            float shoulderDiff = analyzer.traineeShoulderAngle - analyzer.coachShoulderAngle;
            float armDiff = analyzer.traineeArmElevation - analyzer.coachArmElevation;
            UpdateDeltaBadge(shoulderDeltaText, shoulderDiff);
            UpdateDeltaBadge(armDeltaText, armDiff);

            // Basic Feedback logic
            if (feedbackText != null)
            {
                if (Mathf.Abs(shoulderDiff) > 20f)
                {
                    feedbackText.text = "Shoulder orientation differs from coach benchmark. Adjust torso alignment.";
                    feedbackText.color = ModernUITheme.TextAccentRuby;
                }
                else if (Mathf.Abs(armDiff) > 20f)
                {
                    feedbackText.text = "Arm elevation is off target. Raise your shielding arm.";
                    feedbackText.color = ModernUITheme.TextAccentGold;
                }
                else
                {
                    feedbackText.text = "Posture aligns cleanly with the coach benchmark.";
                    feedbackText.color = ModernUITheme.TextAccentMint;
                }
            }
        }

        private static void UpdateBarFill(Image barFill, float angleDegrees)
        {
            if (barFill == null) return;
            RectTransform rt = barFill.rectTransform;
            float ratio = Mathf.Clamp01(angleDegrees / 180f);
            rt.anchorMin = new Vector2(0f, 0f);
            rt.anchorMax = new Vector2(ratio, 1f);
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        private static void UpdateDeltaBadge(TextMeshProUGUI badgeText, float delta)
        {
            if (badgeText == null) return;
            string sign = delta >= 0f ? "+" : "";
            badgeText.text = $"\u0394 {sign}{delta:F1}\u00B0";
            float abs = Mathf.Abs(delta);
            badgeText.color = abs > 20f
                ? ModernUITheme.AppleRed
                : (abs > 10f ? ModernUITheme.AppleAmber : ModernUITheme.AppleGreen);
        }
    }
}
