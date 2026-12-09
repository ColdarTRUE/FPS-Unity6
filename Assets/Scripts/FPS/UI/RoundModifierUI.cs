using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using FPS.Systems.Waves;

namespace FPS.Systems.UI
{
    /// <summary>
    /// Wyświetla aktywne modyfikatory rundy:
    /// 1) Przez 2.5s na środku ekranu w pełnym rozmiarze (ikona/odznaka + nazwa + opis),
    /// 2) Następnie płynnie przesuwa i zmniejsza baner(y) bezpośrednio pod radar w lewym górnym rogu,
    ///    gdzie pozostają widoczne do końca rundy (obsługa wielu modyfikatorów naraz).
    /// </summary>
    public class RoundModifierUI : MonoBehaviour
    {
        [Header("Timing i pozycje animacji")]
        [SerializeField] private float centerHoldDuration = 2.5f;
        [SerializeField] private float dockTransitionDuration = 0.65f;
        [SerializeField] private Vector2 dockedUnderRadarTopLeft = new Vector2(20f, -316f);
        [SerializeField] private float dockedVerticalSpacing = 58f;
        [SerializeField] private float dockedScale = 0.56f;

        private class BannerSlot
        {
            public GameObject root;
            public RectTransform rt;
            public CanvasGroup cg;
            public TMP_Text descText;
            public Vector2 centerTargetPos;
            public Vector2 dockedTargetPos;
            public float elapsed;
            public bool isDocked;
        }

        private RectTransform _layerRoot;
        private readonly List<BannerSlot> _slots = new List<BannerSlot>();

        public int ActiveBannerCount => _slots.Count;
        public bool AllBannersDocked
        {
            get
            {
                if (_slots.Count == 0) return false;
                for (int i = 0; i < _slots.Count; i++)
                    if (!_slots[i].isDocked) return false;
                return true;
            }
        }

        private void Awake()
        {
            EnsureLayerRoot();
        }

        private void OnEnable()
        {
            RoundModifierManager.OnModifiersActivated += HandleModifiersActivated;
            RoundModifierManager.OnModifiersCleared += HandleModifiersCleared;
        }

        private void OnDisable()
        {
            RoundModifierManager.OnModifiersActivated -= HandleModifiersActivated;
            RoundModifierManager.OnModifiersCleared -= HandleModifiersCleared;
        }

        private void Update()
        {
            if (_layerRoot == null)
                return;

            bool hide = UpgradeManager.IsUpgradeScreenOpen;
            if (_layerRoot.gameObject.activeSelf == hide)
                _layerRoot.gameObject.SetActive(!hide);

            if (hide || _slots.Count == 0)
                return;

            float dt = Time.unscaledDeltaTime;
            for (int i = 0; i < _slots.Count; i++)
            {
                BannerSlot slot = _slots[i];
                slot.elapsed += dt;

                // Faza 0: wejście alpha (0..0.22s)
                if (slot.cg != null)
                    slot.cg.alpha = Mathf.Clamp01(slot.elapsed / 0.22f);

                if (slot.elapsed <= centerHoldDuration)
                {
                    // Faza 1: środek ekranu przez 2.5s
                    slot.rt.anchorMin = new Vector2(0.5f, 0.5f);
                    slot.rt.anchorMax = new Vector2(0.5f, 0.5f);
                    slot.rt.pivot = new Vector2(0.5f, 0.5f);
                    slot.rt.anchoredPosition = slot.centerTargetPos;
                    slot.rt.localScale = Vector3.one;
                    slot.isDocked = false;
                }
                else
                {
                    // Faza 2: płynne przeniesienie i zmniejszenie pod radar (lewy górny róg)
                    float t = Mathf.Clamp01((slot.elapsed - centerHoldDuration) / Mathf.Max(0.05f, dockTransitionDuration));
                    float ease = t * t * (3f - 2f * t);

                    Vector2 anchor = Vector2.Lerp(new Vector2(0.5f, 0.5f), new Vector2(0f, 1f), ease);
                    Vector2 pivot = Vector2.Lerp(new Vector2(0.5f, 0.5f), new Vector2(0f, 1f), ease);
                    slot.rt.anchorMin = anchor;
                    slot.rt.anchorMax = anchor;
                    slot.rt.pivot = pivot;
                    slot.rt.anchoredPosition = Vector2.Lerp(slot.centerTargetPos, slot.dockedTargetPos, ease);
                    float s = Mathf.Lerp(1f, dockedScale, ease);
                    slot.rt.localScale = new Vector3(s, s, 1f);
                    slot.isDocked = t >= 0.999f;
                }
            }
        }

        private void EnsureLayerRoot()
        {
            if (_layerRoot != null) return;
            GameObject go = new GameObject("RoundModifiersLayer", typeof(RectTransform));
            go.transform.SetParent(transform, false);
            _layerRoot = go.GetComponent<RectTransform>();
            _layerRoot.anchorMin = Vector2.zero;
            _layerRoot.anchorMax = Vector2.one;
            _layerRoot.offsetMin = Vector2.zero;
            _layerRoot.offsetMax = Vector2.zero;
        }

        private void HandleModifiersCleared()
        {
            for (int i = 0; i < _slots.Count; i++)
            {
                if (_slots[i].root != null)
                    Destroy(_slots[i].root);
            }
            _slots.Clear();
        }

        private void HandleModifiersActivated(IReadOnlyList<RoundModifierInfo> modifiers)
        {
            EnsureLayerRoot();
            HandleModifiersCleared();
            if (modifiers == null || modifiers.Count == 0)
                return;

            TMP_FontAsset font = TMP_Settings.defaultFontAsset;
            int count = modifiers.Count;

            for (int i = 0; i < count; i++)
            {
                RoundModifierInfo mod = modifiers[i];
                float centerOffsetY = ((count - 1) * 0.5f - i) * 112f + 40f;
                Vector2 centerPos = new Vector2(0f, centerOffsetY);
                Vector2 dockedPos = dockedUnderRadarTopLeft + new Vector2(0f, -i * dockedVerticalSpacing);

                BannerSlot slot = CreateBanner(mod, centerPos, dockedPos, font);
                _slots.Add(slot);
            }
        }

        private BannerSlot CreateBanner(RoundModifierInfo mod, Vector2 centerPos, Vector2 dockedPos, TMP_FontAsset font)
        {
            GameObject card = new GameObject("ModifierBanner_" + mod.type, typeof(RectTransform), typeof(CanvasGroup), typeof(Image));
            card.transform.SetParent(_layerRoot, false);

            RectTransform rt = card.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(460f, 92f);
            rt.anchoredPosition = centerPos;

            Image bg = card.GetComponent<Image>();
            bg.color = new Color(0.06f, 0.08f, 0.12f, 0.90f);
            bg.raycastTarget = false;

            CanvasGroup cg = card.GetComponent<CanvasGroup>();
            cg.alpha = 0f;
            cg.interactable = false;
            cg.blocksRaycasts = false;

            // Lewy pasek akcentu
            GameObject bar = new GameObject("AccentBar", typeof(RectTransform), typeof(Image));
            bar.transform.SetParent(card.transform, false);
            RectTransform barRt = bar.GetComponent<RectTransform>();
            barRt.anchorMin = new Vector2(0f, 0f);
            barRt.anchorMax = new Vector2(0f, 1f);
            barRt.pivot = new Vector2(0f, 0.5f);
            barRt.sizeDelta = new Vector2(8f, 0f);
            barRt.anchoredPosition = Vector2.zero;
            bar.GetComponent<Image>().color = mod.accentColor;

            // Ikona / odznaka kategorii
            GameObject badge = new GameObject("Badge", typeof(RectTransform), typeof(Image));
            badge.transform.SetParent(card.transform, false);
            RectTransform badgeRt = badge.GetComponent<RectTransform>();
            badgeRt.anchorMin = new Vector2(0f, 0.5f);
            badgeRt.anchorMax = new Vector2(0f, 0.5f);
            badgeRt.pivot = new Vector2(0f, 0.5f);
            badgeRt.sizeDelta = new Vector2(86f, 54f);
            badgeRt.anchoredPosition = new Vector2(18f, 0f);
            badge.GetComponent<Image>().color = new Color(mod.accentColor.r, mod.accentColor.g, mod.accentColor.b, 0.22f);

            GameObject badgeTxtObj = new GameObject("BadgeLabel", typeof(RectTransform), typeof(TextMeshProUGUI));
            badgeTxtObj.transform.SetParent(badge.transform, false);
            RectTransform btRt = badgeTxtObj.GetComponent<RectTransform>();
            btRt.anchorMin = Vector2.zero;
            btRt.anchorMax = Vector2.one;
            btRt.offsetMin = Vector2.zero;
            btRt.offsetMax = Vector2.zero;
            TMP_Text bt = badgeTxtObj.GetComponent<TextMeshProUGUI>();
            bt.font = font;
            bt.text = mod.badgeTag;
            bt.fontSize = 18f;
            bt.fontStyle = FontStyles.Bold;
            bt.color = mod.accentColor;
            bt.alignment = TextAlignmentOptions.Center;
            bt.raycastTarget = false;

            // Tytuł modyfikatora
            GameObject titleObj = new GameObject("Title", typeof(RectTransform), typeof(TextMeshProUGUI));
            titleObj.transform.SetParent(card.transform, false);
            RectTransform tRt = titleObj.GetComponent<RectTransform>();
            tRt.anchorMin = new Vector2(0f, 1f);
            tRt.anchorMax = new Vector2(1f, 1f);
            tRt.pivot = new Vector2(0f, 1f);
            tRt.offsetMin = new Vector2(116f, -40f);
            tRt.offsetMax = new Vector2(-14f, -10f);
            TMP_Text tTxt = titleObj.GetComponent<TextMeshProUGUI>();
            tTxt.font = font;
            tTxt.text = "MODYFIKATOR: " + mod.title;
            tTxt.fontSize = 20f;
            tTxt.fontStyle = FontStyles.Bold;
            tTxt.color = mod.accentColor;
            tTxt.alignment = TextAlignmentOptions.Left;
            tTxt.raycastTarget = false;

            // Krótki opis
            GameObject descObj = new GameObject("Description", typeof(RectTransform), typeof(TextMeshProUGUI));
            descObj.transform.SetParent(card.transform, false);
            RectTransform dRt = descObj.GetComponent<RectTransform>();
            dRt.anchorMin = new Vector2(0f, 0f);
            dRt.anchorMax = new Vector2(1f, 0f);
            dRt.pivot = new Vector2(0f, 0f);
            dRt.offsetMin = new Vector2(116f, 10f);
            dRt.offsetMax = new Vector2(-14f, 48f);
            TMP_Text dTxt = descObj.GetComponent<TextMeshProUGUI>();
            dTxt.font = font;
            dTxt.text = mod.description;
            dTxt.fontSize = 14.5f;
            dTxt.color = new Color(0.90f, 0.92f, 0.96f, 1f);
            dTxt.alignment = TextAlignmentOptions.TopLeft;
            dTxt.textWrappingMode = TextWrappingModes.Normal;
            dTxt.raycastTarget = false;

            return new BannerSlot
            {
                root = card,
                rt = rt,
                cg = cg,
                descText = dTxt,
                centerTargetPos = centerPos,
                dockedTargetPos = dockedPos,
                elapsed = 0f,
                isDocked = false
            };
        }

        /// <summary>Pomocnicze przyspieszenie animacji do testów Play Mode.</summary>
        public void FastForwardElapsedForTest(float seconds)
        {
            for (int i = 0; i < _slots.Count; i++)
                _slots[i].elapsed += seconds;
        }
    }
}
