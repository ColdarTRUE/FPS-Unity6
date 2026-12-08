using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace FPS.Systems.UI
{
    /// <summary>
    /// Wizualizacja pojedynczego slotu 1–5 na pasku broni w HUD.
    /// Obsługuje stan odblokowany / zablokowany (np. Karabin na slocie 1 zablokowany na start).
    /// </summary>
    public class HotbarWeaponSlotUI : MonoBehaviour
    {
        [SerializeField] private TMP_Text keyNumberText;
        [SerializeField] private TMP_Text weaponNameText;
        [SerializeField] private Image iconImage;
        [SerializeField] private Image backgroundImage;

        [Header("Kolory podświetlenia")]
        [SerializeField] private Color normalColor = new Color(0.15f, 0.15f, 0.15f, 0.8f);
        [SerializeField] private Color activeColor = new Color(0.9f, 0.65f, 0.15f, 0.95f);
        [SerializeField] private Color lockedColor = new Color(0.08f, 0.08f, 0.09f, 0.55f);
        [SerializeField] private Color medkitNormalColor = new Color(0.12f, 0.36f, 0.22f, 0.88f);
        [SerializeField] private Color medkitActiveColor = new Color(0.22f, 0.72f, 0.38f, 0.96f);

        public void Bind(int slotIndex, WeaponSlotData data, bool isActive, bool isUnlocked = true, string displayNameOverride = null)
        {
            if (keyNumberText != null)
            {
                keyNumberText.text = (slotIndex + 1).ToString();
                keyNumberText.color = isUnlocked ? new Color(1f, 0.85f, 0.25f) : new Color(0.45f, 0.45f, 0.45f);
            }

            if (weaponNameText != null)
            {
                string label = !string.IsNullOrEmpty(displayNameOverride)
                    ? displayNameOverride
                    : (data != null ? data.displayName : "-");
                if (data == null && string.IsNullOrEmpty(displayNameOverride))
                    weaponNameText.text = "-";
                else if (!isUnlocked)
                    weaponNameText.text = $"[{label}]";
                else
                    weaponNameText.text = label;

                weaponNameText.color = isUnlocked ? Color.white : new Color(0.5f, 0.5f, 0.5f);
            }

            if (iconImage != null)
            {
                bool hasIcon = data != null && data.icon != null;
                iconImage.enabled = hasIcon;
                iconImage.sprite = hasIcon ? data.icon : null;
                iconImage.color = isUnlocked ? Color.white : new Color(0.4f, 0.4f, 0.4f, 0.5f);
            }

            if (backgroundImage != null)
            {
                if (!isUnlocked)
                    backgroundImage.color = lockedColor;
                else
                    backgroundImage.color = isActive ? activeColor : normalColor;
            }
        }

        public void BindMedkit(int count, int maxCount, bool isUsing, float progress)
        {
            if (keyNumberText != null)
            {
                keyNumberText.text = "5/H";
                keyNumberText.color = new Color(0.55f, 1f, 0.65f);
            }

            if (weaponNameText != null)
            {
                if (isUsing)
                    weaponNameText.text = $"LECZE... {Mathf.RoundToInt(progress * 100f)}%";
                else
                    weaponNameText.text = $"APTECZKA x{count}";
                weaponNameText.color = Color.white;
            }

            if (iconImage != null)
            {
                iconImage.enabled = false;
            }

            if (backgroundImage != null)
            {
                backgroundImage.color = isUsing ? medkitActiveColor : medkitNormalColor;
            }
        }
    }
}
