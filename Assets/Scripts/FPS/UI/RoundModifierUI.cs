using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using FPS.Systems.Waves;

namespace FPS.Systems.UI
{
    /// <summary>
    /// Wyświetla aktywne modyfikatory rundy:
    /// 1) Przez 2.5s na środku ekranu jako pełna karta (wyraźna ikona graficzna + nazwa + opis),
    /// 2) Po 2.5s płynnie przenosi i zwija kartę bezpośrednio pod radar w lewym górnym rogu,
    ///    całkowicie ukrywając tekst i pozostawiając wyłącznie samą czytelną ikonę w kolorowej ramce.
    /// </summary>
    public class RoundModifierUI : MonoBehaviour
    {
        [Header("Timing i pozycje animacji")]
        [SerializeField] private float centerHoldDuration = 2.5f;
        [SerializeField] private float dockTransitionDuration = 0.65f;
        [SerializeField] private Vector2 dockedUnderRadarTopLeft = new Vector2(20f, -316f);
        [SerializeField] private float dockedIconSize = 54f;
        [SerializeField] private float dockedIconSpacing = 10f;

        private static readonly Vector2 FullCardSize = new Vector2(460f, 92f);

        private class BannerSlot
        {
            public GameObject root;
            public RectTransform rt;
            public CanvasGroup cg;
            public GameObject textGroupObj;
            public CanvasGroup textCg;
            public RectTransform iconBoxRt;
            public GameObject accentBarObj;
            public Vector2 centerTargetPos;
            public Vector2 dockedTargetPos;
            public float elapsed;
            public bool isDocked;
        }

        private RectTransform _layerRoot;
        private readonly List<BannerSlot> _slots = new List<BannerSlot>();
        private readonly Dictionary<RoundModifierType, Sprite> _iconSprites = new Dictionary<RoundModifierType, Sprite>();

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

        public bool AreDockedTextsHidden
        {
            get
            {
                if (_slots.Count == 0) return false;
                for (int i = 0; i < _slots.Count; i++)
                {
                    if (_slots[i].textGroupObj != null && _slots[i].textGroupObj.activeSelf)
                        return false;
                }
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

        private void OnDestroy()
        {
            foreach (var kv in _iconSprites)
            {
                if (kv.Value != null)
                {
                    if (kv.Value.texture != null) Destroy(kv.Value.texture);
                    Destroy(kv.Value);
                }
            }
            _iconSprites.Clear();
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

                if (slot.cg != null)
                    slot.cg.alpha = Mathf.Clamp01(slot.elapsed / 0.22f);

                if (slot.elapsed <= centerHoldDuration)
                {
                    // Faza 1 (0..2.5s): pełna karta na środku ekranu (ikona + nazwa + opis)
                    slot.rt.anchorMin = new Vector2(0.5f, 0.5f);
                    slot.rt.anchorMax = new Vector2(0.5f, 0.5f);
                    slot.rt.pivot = new Vector2(0.5f, 0.5f);
                    slot.rt.anchoredPosition = slot.centerTargetPos;
                    slot.rt.sizeDelta = FullCardSize;
                    slot.rt.localScale = Vector3.one;
                    if (slot.textGroupObj != null) slot.textGroupObj.SetActive(true);
                    if (slot.textCg != null) slot.textCg.alpha = 1f;
                    if (slot.accentBarObj != null) slot.accentBarObj.SetActive(true);
                    if (slot.iconBoxRt != null)
                    {
                        slot.iconBoxRt.anchoredPosition = new Vector2(20f, 0f);
                        slot.iconBoxRt.sizeDelta = new Vector2(60f, 60f);
                    }
                    slot.isDocked = false;
                }
                else
                {
                    // Faza 2 (po 2.5s): płynne przeniesienie pod radar i zwinięcie do SAMEJ IKONY (bez tekstu!)
                    float t = Mathf.Clamp01((slot.elapsed - centerHoldDuration) / Mathf.Max(0.05f, dockTransitionDuration));
                    float ease = t * t * (3f - 2f * t);

                    Vector2 anchor = Vector2.Lerp(new Vector2(0.5f, 0.5f), new Vector2(0f, 1f), ease);
                    Vector2 pivot = Vector2.Lerp(new Vector2(0.5f, 0.5f), new Vector2(0f, 1f), ease);
                    slot.rt.anchorMin = anchor;
                    slot.rt.anchorMax = anchor;
                    slot.rt.pivot = pivot;
                    slot.rt.anchoredPosition = Vector2.Lerp(slot.centerTargetPos, slot.dockedTargetPos, ease);
                    slot.rt.sizeDelta = Vector2.Lerp(FullCardSize, new Vector2(dockedIconSize, dockedIconSize), ease);
                    slot.rt.localScale = Vector3.one;

                    // Szybkie wygaszenie tekstu w pierwszej połowie przejścia
                    float textAlpha = Mathf.Clamp01(1f - t * 2.4f);
                    if (slot.textCg != null) slot.textCg.alpha = textAlpha;
                    if (slot.textGroupObj != null && textAlpha <= 0.01f && slot.textGroupObj.activeSelf)
                        slot.textGroupObj.SetActive(false);

                    if (slot.accentBarObj != null && t > 0.35f && slot.accentBarObj.activeSelf)
                        slot.accentBarObj.SetActive(false);

                    // Wycentrowanie ikony w zwiniętym kafelku 54x54
                    if (slot.iconBoxRt != null)
                    {
                        float iconInset = Mathf.Lerp(20f, 4f, ease);
                        float iconDim = Mathf.Lerp(60f, dockedIconSize - 8f, ease);
                        slot.iconBoxRt.anchoredPosition = new Vector2(iconInset, 0f);
                        slot.iconBoxRt.sizeDelta = new Vector2(iconDim, iconDim);
                    }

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
                // Pod radarem układamy same kompaktowe ikony w rzędzie obok siebie (zero tekstu)
                Vector2 dockedPos = dockedUnderRadarTopLeft + new Vector2(i * (dockedIconSize + dockedIconSpacing), 0f);

                BannerSlot slot = CreateBanner(mod, centerPos, dockedPos, font);
                _slots.Add(slot);
            }
        }

        private BannerSlot CreateBanner(RoundModifierInfo mod, Vector2 centerPos, Vector2 dockedPos, TMP_FontAsset font)
        {
            GameObject card = new GameObject("ModifierBanner_" + mod.type, typeof(RectTransform), typeof(CanvasGroup), typeof(Image), typeof(Outline));
            card.transform.SetParent(_layerRoot, false);

            RectTransform rt = card.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = FullCardSize;
            rt.anchoredPosition = centerPos;

            Image bg = card.GetComponent<Image>();
            bg.color = new Color(0.06f, 0.08f, 0.12f, 0.90f);
            bg.raycastTarget = false;

            Outline border = card.GetComponent<Outline>();
            border.effectColor = new Color(mod.accentColor.r, mod.accentColor.g, mod.accentColor.b, 0.92f);
            border.effectDistance = new Vector2(2f, -2f);

            CanvasGroup cg = card.GetComponent<CanvasGroup>();
            cg.alpha = 0f;
            cg.interactable = false;
            cg.blocksRaycasts = false;

            // Lewy pasek akcentu (widoczny na pełnej karcie na środku)
            GameObject bar = new GameObject("AccentBar", typeof(RectTransform), typeof(Image));
            bar.transform.SetParent(card.transform, false);
            RectTransform barRt = bar.GetComponent<RectTransform>();
            barRt.anchorMin = new Vector2(0f, 0f);
            barRt.anchorMax = new Vector2(0f, 1f);
            barRt.pivot = new Vector2(0f, 0.5f);
            barRt.sizeDelta = new Vector2(7f, 0f);
            barRt.anchoredPosition = Vector2.zero;
            bar.GetComponent<Image>().color = mod.accentColor;

            // Kontener ikony graficznej (pozostaje jako jedyny widoczny element po zadokowaniu pod radarem!)
            GameObject iconBox = new GameObject("IconBox", typeof(RectTransform), typeof(Image));
            iconBox.transform.SetParent(card.transform, false);
            RectTransform iconBoxRt = iconBox.GetComponent<RectTransform>();
            iconBoxRt.anchorMin = new Vector2(0f, 0.5f);
            iconBoxRt.anchorMax = new Vector2(0f, 0.5f);
            iconBoxRt.pivot = new Vector2(0f, 0.5f);
            iconBoxRt.sizeDelta = new Vector2(60f, 60f);
            iconBoxRt.anchoredPosition = new Vector2(20f, 0f);
            Image iconBoxBg = iconBox.GetComponent<Image>();
            iconBoxBg.color = new Color(mod.accentColor.r, mod.accentColor.g, mod.accentColor.b, 0.18f);
            iconBoxBg.raycastTarget = false;

            GameObject iconImgObj = new GameObject("Symbol", typeof(RectTransform), typeof(Image));
            iconImgObj.transform.SetParent(iconBox.transform, false);
            RectTransform symRt = iconImgObj.GetComponent<RectTransform>();
            symRt.anchorMin = Vector2.zero;
            symRt.anchorMax = Vector2.one;
            symRt.offsetMin = new Vector2(6f, 6f);
            symRt.offsetMax = new Vector2(-6f, -6f);
            Image symImg = iconImgObj.GetComponent<Image>();
            symImg.sprite = GetOrCreateIconSprite(mod.type, mod.accentColor);
            symImg.preserveAspect = true;
            symImg.raycastTarget = false;

            // Grupa tekstowa (tytuł + opis — ukrywana całkowicie po przeniesieniu pod radar!)
            GameObject textGroup = new GameObject("TextGroup", typeof(RectTransform), typeof(CanvasGroup));
            textGroup.transform.SetParent(card.transform, false);
            RectTransform tgRt = textGroup.GetComponent<RectTransform>();
            tgRt.anchorMin = Vector2.zero;
            tgRt.anchorMax = Vector2.one;
            tgRt.offsetMin = Vector2.zero;
            tgRt.offsetMax = Vector2.zero;
            CanvasGroup textCg = textGroup.GetComponent<CanvasGroup>();

            GameObject titleObj = new GameObject("Title", typeof(RectTransform), typeof(TextMeshProUGUI));
            titleObj.transform.SetParent(textGroup.transform, false);
            RectTransform tRt = titleObj.GetComponent<RectTransform>();
            tRt.anchorMin = new Vector2(0f, 1f);
            tRt.anchorMax = new Vector2(1f, 1f);
            tRt.pivot = new Vector2(0f, 1f);
            tRt.offsetMin = new Vector2(96f, -40f);
            tRt.offsetMax = new Vector2(-14f, -10f);
            TMP_Text tTxt = titleObj.GetComponent<TextMeshProUGUI>();
            tTxt.font = font;
            tTxt.text = "MODYFIKATOR: " + mod.title;
            tTxt.fontSize = 19.5f;
            tTxt.fontStyle = FontStyles.Bold;
            tTxt.color = mod.accentColor;
            tTxt.alignment = TextAlignmentOptions.Left;
            tTxt.raycastTarget = false;

            GameObject descObj = new GameObject("Description", typeof(RectTransform), typeof(TextMeshProUGUI));
            descObj.transform.SetParent(textGroup.transform, false);
            RectTransform dRt = descObj.GetComponent<RectTransform>();
            dRt.anchorMin = new Vector2(0f, 0f);
            dRt.anchorMax = new Vector2(1f, 0f);
            dRt.pivot = new Vector2(0f, 0f);
            dRt.offsetMin = new Vector2(96f, 10f);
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
                textGroupObj = textGroup,
                textCg = textCg,
                iconBoxRt = iconBoxRt,
                accentBarObj = bar,
                centerTargetPos = centerPos,
                dockedTargetPos = dockedPos,
                elapsed = 0f,
                isDocked = false
            };
        }

        private Sprite GetOrCreateIconSprite(RoundModifierType type, Color accent)
        {
            if (_iconSprites.TryGetValue(type, out Sprite cached) && cached != null)
                return cached;

            const int s = 64;
            Texture2D tex = new Texture2D(s, s, TextureFormat.RGBA32, false);
            Color clear = new Color(0f, 0f, 0f, 0f);
            Color hi = Color.Lerp(accent, Color.white, 0.35f);

            for (int y = 0; y < s; y++)
            {
                for (int x = 0; x < s; x++)
                {
                    float nx = (x - 31.5f) / 28f;
                    float ny = (y - 31.5f) / 28f;
                    bool fill = false;

                    switch (type)
                    {
                        case RoundModifierType.ArmoredVestsAndHelmets:
                            // Sylwetka hełmu / tarczy taktycznej
                            float dHelmet = Mathf.Sqrt(nx * nx + (ny - 0.1f) * (ny - 0.1f));
                            fill = (dHelmet <= 0.82f && ny >= -0.20f)
                                || (Mathf.Abs(nx) <= 0.88f && ny >= -0.32f && ny <= -0.10f)
                                || (Mathf.Abs(nx) <= 0.45f && ny >= -0.78f && ny <= -0.35f);
                            break;

                        case RoundModifierType.HealingDeathNova:
                            // Wyraźny krzyż leczniczy + zewnętrzny pierścień fali
                            float r = Mathf.Sqrt(nx * nx + ny * ny);
                            bool cross = (Mathf.Abs(nx) <= 0.22f && Mathf.Abs(ny) <= 0.62f)
                                      || (Mathf.Abs(ny) <= 0.22f && Mathf.Abs(nx) <= 0.62f);
                            bool ring = r >= 0.80f && r <= 0.94f;
                            fill = cross || ring;
                            break;

                        case RoundModifierType.AdrenalineRush:
                            // Błyskawica (speed)
                            bool upper = ny >= 0f && nx >= (-0.30f + ny * 0.55f) && nx <= (0.28f + ny * 0.40f);
                            bool lower = ny < 0f && nx >= (-0.25f + ny * 0.40f) && nx <= (0.32f + ny * 0.55f);
                            fill = upper || lower;
                            break;

                        case RoundModifierType.SavageClaws:
                            // 3 ukośne ślady pazurów
                            float d1 = Mathf.Abs((nx - ny) + 0.45f);
                            float d2 = Mathf.Abs((nx - ny));
                            float d3 = Mathf.Abs((nx - ny) - 0.45f);
                            fill = (Mathf.Abs(nx) < 0.82f && Mathf.Abs(ny) < 0.82f) && (d1 < 0.11f || d2 < 0.11f || d3 < 0.11f);
                            break;
                    }

                    tex.SetPixel(x, y, fill ? hi : clear);
                }
            }
            tex.Apply();
            Sprite sp = Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f));
            _iconSprites[type] = sp;
            return sp;
        }

        public void FastForwardElapsedForTest(float seconds)
        {
            for (int i = 0; i < _slots.Count; i++)
                _slots[i].elapsed += seconds;
        }
    }
}
