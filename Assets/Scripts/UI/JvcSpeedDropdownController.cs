using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

namespace LeSoCo.UI
{
    /// <summary>
    /// Controls the JVC Playback Speed dropdown dialog anchored above the Speed button
    /// in the Bottom Playback Dock. Replaces the legacy circular Jog-Shuttle Dial.
    /// </summary>
    public class JvcSpeedDropdownController : MonoBehaviour
    {
        [System.Serializable]
        public struct SpeedEntry
        {
            public string label;
            public float speedMultiplier;
        }

        public static readonly SpeedEntry[] DefaultEntries = new SpeedEntry[]
        {
            new SpeedEntry { label = "5x  (Fast Forward)", speedMultiplier = 5f },
            new SpeedEntry { label = "2x", speedMultiplier = 2f },
            new SpeedEntry { label = "1x  (Normal)", speedMultiplier = 1f },
            new SpeedEntry { label = "0.5x  (Slow-Mo)", speedMultiplier = 0.5f },
            new SpeedEntry { label = "0.2x  (Ultra Slow)", speedMultiplier = 0.2f },
            new SpeedEntry { label = "0.1x  (Precision)", speedMultiplier = 0.1f },
            new SpeedEntry { label = "Pause  (0x)", speedMultiplier = 0f },
            new SpeedEntry { label = "-0.1x  (Rev Precision)", speedMultiplier = -0.1f },
            new SpeedEntry { label = "-0.2x", speedMultiplier = -0.2f },
            new SpeedEntry { label = "-0.5x", speedMultiplier = -0.5f },
            new SpeedEntry { label = "-1x  (Reverse)", speedMultiplier = -1f },
            new SpeedEntry { label = "-2x", speedMultiplier = -2f },
            new SpeedEntry { label = "-5x  (Fast Rewind)", speedMultiplier = -5f }
        };

        public ReplayManager replayManager;
        public List<Button> optionButtons = new List<Button>();
        public List<Image> optionBackgrounds = new List<Image>();
        public List<TextMeshProUGUI> optionLabels = new List<TextMeshProUGUI>();
        public List<TextMeshProUGUI> optionCheckmarks = new List<TextMeshProUGUI>();
        public List<float> optionSpeeds = new List<float>();

        private void OnEnable()
        {
            WireOptions();
            RefreshSelectionVisuals();
        }

        public void WireOptions()
        {
            for (int i = 0; i < optionButtons.Count && i < optionSpeeds.Count; i++)
            {
                Button btn = optionButtons[i];
                if (btn == null) continue;
                float speed = optionSpeeds[i];
                btn.onClick.RemoveAllListeners();
                btn.onClick.AddListener(() => SelectSpeed(speed));
            }
        }

        public void SelectSpeed(float speed)
        {
            if (replayManager == null)
            {
                replayManager = FindFirstObjectByType<ReplayManager>(FindObjectsInactive.Include);
            }

            if (replayManager != null)
            {
                replayManager.playbackSpeedMultiplier = speed;
                replayManager.isPlaying = !Mathf.Approximately(speed, 0f);
            }

            RefreshSelectionVisuals();

            var nav = StudioNavigationController.Instance ?? FindFirstObjectByType<StudioNavigationController>(FindObjectsInactive.Include);
            if (nav != null)
            {
                nav.SetJogPopoverOpen(false);
            }
        }

        public void RefreshSelectionVisuals()
        {
            if (replayManager == null)
            {
                replayManager = FindFirstObjectByType<ReplayManager>(FindObjectsInactive.Include);
            }

            float activeSpeed = 1f;
            if (replayManager != null)
            {
                activeSpeed = replayManager.isPlaying ? replayManager.playbackSpeedMultiplier : 0f;
            }

            for (int i = 0; i < optionSpeeds.Count; i++)
            {
                bool selected = Mathf.Approximately(optionSpeeds[i], activeSpeed);

                if (i < optionBackgrounds.Count && optionBackgrounds[i] != null)
                {
                    optionBackgrounds[i].color = selected
                        ? new Color(ModernUITheme.AppleBlue.r, ModernUITheme.AppleBlue.g, ModernUITheme.AppleBlue.b, 0.28f)
                        : new Color(1f, 1f, 1f, 0.03f);
                }

                if (i < optionLabels.Count && optionLabels[i] != null)
                {
                    optionLabels[i].color = selected ? ModernUITheme.AppleTextPrimary : ModernUITheme.AppleTextSecondary;
                    optionLabels[i].fontStyle = selected ? FontStyles.Bold : FontStyles.Normal;
                }

                if (i < optionCheckmarks.Count && optionCheckmarks[i] != null)
                {
                    optionCheckmarks[i].text = selected ? "\u2713" : "";
                    optionCheckmarks[i].color = ModernUITheme.AppleBlue;
                }
            }
        }
    }
}
