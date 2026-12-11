using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace FPS.Systems.UI
{
    /// <summary>
    /// Czytelne okno podglądu statystyk (HUD Tooltip) dla leżącej na ziemi wylosowanej broni Roguelike.
    /// Wyświetla nazwę w kolorze rzadkości, obrażenia, szybkostrzelność, magazynek, losowe dodatki,
    /// unikalne modyfikatory oraz podpowiedź [E] Podnieś / Zamień broń.
    /// </summary>
    public class RoguelikeLootTooltipUI : MonoBehaviour
    {
        public static RoguelikeLootTooltipUI Instance { get; private set; }

        private GameObject _cardRoot;
        private Image _bgImage;
        private Outline _borderOutline;
        private TMP_Text _bodyText;
        private RoguelikeWeaponInstance _lastShown;

        private void Awake()
        {
            Instance = this;
            BuildTooltipUI();
            Hide();
        }

        private void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
        }

        public static void ShowForLoot(RoguelikeWeaponInstance inst)
        {
            if (Instance == null) return;
            if (inst == null)
            {
                Instance.Hide();
                return;
            }
            Instance.Show(inst);
        }

        public static void HideTooltip()
        {
            if (Instance != null)
                Instance.Hide();
        }

        public void Show(RoguelikeWeaponInstance inst)
        {
            if (_cardRoot == null) return;
            _cardRoot.SetActive(true);
            if (_lastShown == inst) return;
            _lastShown = inst;

            Color rCol = RoguelikeWeaponInstance.GetRarityColor(inst.rarity);
            if (_borderOutline != null) _borderOutline.effectColor = rCol;
            if (_bgImage != null) _bgImage.color = new Color(0.05f, 0.07f, 0.11f, 0.92f);
            if (_bodyText != null) _bodyText.text = inst.BuildTooltipRichText();
        }

        public void Hide()
        {
            _lastShown = null;
            if (_cardRoot != null && _cardRoot.activeSelf)
                _cardRoot.SetActive(false);
        }

        public bool IsVisible => _cardRoot != null && _cardRoot.activeSelf;

        private void BuildTooltipUI()
        {
            TMP_FontAsset font = TMP_Settings.defaultFontAsset;
            _cardRoot = new GameObject("RoguelikeWeaponTooltip", typeof(RectTransform), typeof(Image), typeof(Outline), typeof(ContentSizeFitter), typeof(VerticalLayoutGroup));
            _cardRoot.transform.SetParent(transform, false);

            RectTransform rt = _cardRoot.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0f, 0.5f);
            rt.anchoredPosition = new Vector2(56f, -20f);
            rt.sizeDelta = new Vector2(400f, 220f);

            _bgImage = _cardRoot.GetComponent<Image>();
            _bgImage.color = new Color(0.05f, 0.07f, 0.11f, 0.92f);
            _bgImage.raycastTarget = false;

            _borderOutline = _cardRoot.GetComponent<Outline>();
            _borderOutline.effectColor = new Color(0.78f, 0.82f, 0.88f, 1f);
            _borderOutline.effectDistance = new Vector2(2.4f, -2.4f);
            _borderOutline.useGraphicAlpha = false;

            VerticalLayoutGroup vlg = _cardRoot.GetComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(16, 16, 14, 14);
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            ContentSizeFitter fitter = _cardRoot.GetComponent<ContentSizeFitter>();
            fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            GameObject txtGo = new GameObject("TooltipText", typeof(RectTransform), typeof(TextMeshProUGUI));
            txtGo.transform.SetParent(_cardRoot.transform, false);
            _bodyText = txtGo.GetComponent<TextMeshProUGUI>();
            _bodyText.font = font;
            _bodyText.fontSize = 15f;
            _bodyText.color = Color.white;
            _bodyText.richText = true;
            _bodyText.textWrappingMode = TextWrappingModes.Normal;
            _bodyText.alignment = TextAlignmentOptions.TopLeft;
            _bodyText.raycastTarget = false;
        }
    }
}
