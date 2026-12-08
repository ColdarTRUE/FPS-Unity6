using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace FPS.Systems.UI
{
    /// <summary>
    /// Pojedyncza kieszeń w zakładce Ekwipunek (pod TAB).
    /// Wyświetla konkretny podniesiony przedmiot (np. Deska), ilość oraz przyciski Wyrzuć / Postaw.
    /// </summary>
    public class InventorySlotUI : MonoBehaviour
    {
        [SerializeField] private Image iconImage;
        [SerializeField] private TMP_Text nameText;
        [SerializeField] private TMP_Text amountText;
        [SerializeField] private Button dropButton;
        [SerializeField] private Button placeTrapButton;

        private int _slotIndex;
        private Action<int> _onDropClicked;
        private Action<int> _onPlaceClicked;

        private void Awake()
        {
            if (dropButton != null)
                dropButton.onClick.AddListener(() => _onDropClicked?.Invoke(_slotIndex));

            if (placeTrapButton != null)
                placeTrapButton.onClick.AddListener(() => _onPlaceClicked?.Invoke(_slotIndex));
        }

        public void Bind(int slotIndex, InventorySlot slot, Action<int> onDropClicked, Action<int> onPlaceClicked)
        {
            _slotIndex = slotIndex;
            _onDropClicked = onDropClicked;
            _onPlaceClicked = onPlaceClicked;

            bool isEmpty = slot == null || slot.IsEmpty;

            if (iconImage != null)
            {
                bool hasIcon = !isEmpty && slot.item.icon != null;
                iconImage.enabled = hasIcon;
                iconImage.sprite = hasIcon ? slot.item.icon : null;
            }

            if (nameText != null)
                nameText.text = isEmpty ? "Pusty" : slot.item.displayName;

            if (amountText != null)
                amountText.text = isEmpty ? string.Empty : $"x{slot.amount}";

            if (dropButton != null)
                dropButton.gameObject.SetActive(!isEmpty);

            if (placeTrapButton != null)
                placeTrapButton.gameObject.SetActive(!isEmpty && slot.item.isPlaceableTrap);
        }
    }
}
