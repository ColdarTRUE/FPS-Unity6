using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace FPS.Systems.UI
{
    /// <summary>
    /// Panel Customizacji Postaci w MainMenu z obracalnym podglądem 3D postaci (Player_Survivor)
    /// oraz 4 kategoriami: Czapki, Tułów, Spodnie, Buty (po 3 warianty na kategorię z opisem bonusów).
    /// </summary>
    public class CharacterCustomizationUI : MonoBehaviour
    {
        public GameObject playerPreviewPrefab;
        public MainMenuUI mainMenuUI;

        private CustomizationSlot _selectedSlot = CustomizationSlot.Hat;
        private bool _uiBuilt;

        private RenderTexture _previewRT;
        private GameObject _previewStageRoot;
        private Transform _previewPivot;
        private GameObject _previewCharacterObj;
        private PlayerCustomizationVisuals _previewVisuals;

        private bool _isDragging;
        private float _previewYaw = 155f;

        private readonly Dictionary<CustomizationSlot, Button> _slotButtons = new Dictionary<CustomizationSlot, Button>();
        private readonly List<GameObject> _itemCards = new List<GameObject>();
        private Transform _cardsContainer;
        private TMP_Text _activeBonusesText;
        private TMP_Text _categoryHeaderText;

        private void OnEnable()
        {
            EnsureBuilt();
            if (_previewStageRoot != null) _previewStageRoot.SetActive(true);
            CharacterCustomizationProgression.OnCustomizationChanged += RefreshAll;
            RefreshAll();
        }

        private void OnDisable()
        {
            CharacterCustomizationProgression.OnCustomizationChanged -= RefreshAll;
            if (_previewStageRoot != null) _previewStageRoot.SetActive(false);
        }

        private void OnDestroy()
        {
            if (_previewStageRoot != null) Destroy(_previewStageRoot);
            if (_previewRT != null)
            {
                _previewRT.Release();
                Destroy(_previewRT);
            }
        }

        private void Update()
        {
            if (_previewPivot == null) return;
            if (!_isDragging)
                _previewYaw += Time.unscaledDeltaTime * 18f;
            _previewPivot.localRotation = Quaternion.Euler(0f, _previewYaw, 0f);
        }

        public void OnPreviewDrag(Vector2 delta)
        {
            _previewYaw -= delta.x * 0.55f;
        }

        public void SetDragging(bool dragging)
        {
            _isDragging = dragging;
        }

        private void EnsureBuilt()
        {
            if (_uiBuilt) return;
            _uiBuilt = true;
            Build3DStage();
            BuildLayout();
        }

        private void Build3DStage()
        {
            _previewRT = new RenderTexture(960, 720, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            _previewRT.Create();

            _previewStageRoot = new GameObject("Customization_3D_PreviewStage");
            _previewStageRoot.transform.position = new Vector3(40f, -120f, 0f);

            GameObject pivotGo = new GameObject("CharacterPreviewPivot");
            pivotGo.transform.SetParent(_previewStageRoot.transform, false);
            _previewPivot = pivotGo.transform;

            GameObject camGo = new GameObject("CustomizationPreviewCam");
            camGo.transform.SetParent(_previewStageRoot.transform, false);
            camGo.transform.localPosition = new Vector3(0f, 1.05f, -2.55f);
            camGo.transform.LookAt(_previewPivot.position + new Vector3(0f, 0.92f, 0f));

            Camera cam = camGo.AddComponent<Camera>();
            cam.targetTexture = _previewRT;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.06f, 0.08f, 0.12f, 1f);
            cam.fieldOfView = 36f;
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 20f;

            CreateLight("Key", new Vector3(1.6f, 2.5f, -2.0f), new Color(1f, 0.94f, 0.84f), 5.0f);
            CreateLight("Rim", new Vector3(-1.8f, 1.6f, 1.8f), new Color(0.42f, 0.74f, 1f), 3.6f);
            CreateLight("Fill", new Vector3(0f, 0.5f, -1.6f), new Color(0.75f, 0.82f, 0.92f), 2.0f);

            if (playerPreviewPrefab != null)
            {
                _previewCharacterObj = Instantiate(playerPreviewPrefab, _previewPivot);
                _previewCharacterObj.name = "PreviewCharacter_Survivor";
                _previewCharacterObj.transform.localPosition = Vector3.zero;
                _previewCharacterObj.transform.localRotation = Quaternion.identity;
                _previewCharacterObj.transform.localScale = Vector3.one;

                foreach (Collider c in _previewCharacterObj.GetComponentsInChildren<Collider>(true))
                    Destroy(c);

                _previewVisuals = _previewCharacterObj.GetComponent<PlayerCustomizationVisuals>();
                if (_previewVisuals == null)
                    _previewVisuals = _previewCharacterObj.AddComponent<PlayerCustomizationVisuals>();
            }
        }

        private void CreateLight(string name, Vector3 pos, Color col, float intensity)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(_previewStageRoot.transform, false);
            go.transform.localPosition = pos;
            Light l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = col;
            l.intensity = intensity;
            l.range = 10f;
        }

        private void BuildLayout()
        {
            RectTransform rootRt = GetComponent<RectTransform>() ?? gameObject.AddComponent<RectTransform>();
            rootRt.anchorMin = Vector2.zero;
            rootRt.anchorMax = Vector2.one;
            rootRt.offsetMin = Vector2.zero;
            rootRt.offsetMax = Vector2.zero;

            Image bg = GetComponent<Image>() ?? gameObject.AddComponent<Image>();
            bg.color = new Color(0.05f, 0.06f, 0.09f, 0.98f);

            // Górny pasek
            GameObject topBar = CreateRect("TopBar", transform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(0f, 84f));
            StylePanel(topBar, new Color(0.08f, 0.10f, 0.14f, 0.96f), new Color(0.35f, 0.72f, 0.98f, 0.40f));

            CreateText("Title", topBar.transform, "<b>CUSTOMIZACJA POSTACI</b>  <size=66%><color=#94A3B8>WYGLĄD I BONUSY</color></size>", 28, TextAlignmentOptions.Left,
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(28f, 0f), new Vector2(640f, 56f));

            Button backBtn = CreateButton("BackButton", topBar.transform, "POWRÓT", new Color(0.34f, 0.16f, 0.16f, 1f),
                new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-24f, 0f), new Vector2(160f, 48f));
            backBtn.onClick.AddListener(() =>
            {
                if (mainMenuUI != null) mainMenuUI.ShowMainPanel();
                else gameObject.SetActive(false);
            });

            // Lewa kolumna: Podgląd 3D + Aktywne bonusy
            GameObject leftCol = CreateRect("LeftPreviewCol", transform, new Vector2(0f, 0f), new Vector2(0.50f, 1f), new Vector2(0f, 0.5f), Vector2.zero, Vector2.zero);
            RectTransform lRt = leftCol.GetComponent<RectTransform>();
            lRt.offsetMin = new Vector2(24f, 24f);
            lRt.offsetMax = new Vector2(-12f, -104f);

            GameObject previewFrame = CreateRect("Preview3DFrame", leftCol.transform, new Vector2(0f, 0.28f), new Vector2(1f, 1f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            previewFrame.GetComponent<RectTransform>().offsetMin = new Vector2(0f, 10f);
            previewFrame.GetComponent<RectTransform>().offsetMax = Vector2.zero;
            StylePanel(previewFrame, new Color(0.06f, 0.08f, 0.12f, 1f), new Color(0.35f, 0.72f, 0.98f, 0.42f));

            GameObject rawGo = CreateRect("PreviewRaw", previewFrame.transform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            rawGo.GetComponent<RectTransform>().offsetMin = new Vector2(4f, 4f);
            rawGo.GetComponent<RectTransform>().offsetMax = new Vector2(-4f, -4f);
            RawImage raw = rawGo.AddComponent<RawImage>();
            raw.texture = _previewRT;

            CustomPreviewDragHandler drag = rawGo.AddComponent<CustomPreviewDragHandler>();
            drag.owner = this;

            TMP_Text hint = CreateText("DragHint", previewFrame.transform, "Przeciągnij LPM, aby obrócić postać", 14, TextAlignmentOptions.Right,
                new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-14f, 10f), new Vector2(300f, 26f));
            hint.color = new Color(0.72f, 0.80f, 0.90f, 0.85f);

            GameObject bonusFrame = CreateRect("ActiveBonusesFrame", leftCol.transform, new Vector2(0f, 0f), new Vector2(1f, 0.28f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            bonusFrame.GetComponent<RectTransform>().offsetMin = Vector2.zero;
            bonusFrame.GetComponent<RectTransform>().offsetMax = new Vector2(0f, -6f);
            StylePanel(bonusFrame, new Color(0.08f, 0.10f, 0.14f, 0.96f), new Color(0.95f, 0.70f, 0.22f, 0.35f));

            _activeBonusesText = CreateText("ActiveBonusesText", bonusFrame.transform, "", 16, TextAlignmentOptions.TopLeft,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            _activeBonusesText.margin = new Vector4(18f, 14f, 18f, 14f);
            _activeBonusesText.textWrappingMode = TextWrappingModes.Normal;

            // Prawa kolumna: 4 zakładki kategorii + 3 karty przedmiotów
            GameObject rightCol = CreateRect("RightItemsCol", transform, new Vector2(0.50f, 0f), new Vector2(1f, 1f), new Vector2(1f, 0.5f), Vector2.zero, Vector2.zero);
            RectTransform rRt = rightCol.GetComponent<RectTransform>();
            rRt.offsetMin = new Vector2(12f, 24f);
            rRt.offsetMax = new Vector2(-24f, -104f);
            StylePanel(rightCol, new Color(0.08f, 0.10f, 0.14f, 0.96f), new Color(0.35f, 0.68f, 0.96f, 0.32f));

            GameObject tabsBar = CreateRect("CategoryTabsBar", rightCol.transform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -14f), new Vector2(-28f, 52f));
            HorizontalLayoutGroup hlg = tabsBar.AddComponent<HorizontalLayoutGroup>();
            hlg.spacing = 10f;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = true;
            hlg.childForceExpandHeight = true;

            foreach (CustomizationSlot slot in new[] { CustomizationSlot.Hat, CustomizationSlot.Torso, CustomizationSlot.Pants, CustomizationSlot.Boots })
            {
                CustomizationSlot captured = slot;
                Button btn = CreateButton("Cat_" + slot, tabsBar.transform, CharacterCustomizationProgression.GetSlotDisplayName(slot),
                    new Color(0.14f, 0.18f, 0.25f, 1f), Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
                btn.onClick.AddListener(() => SelectSlot(captured));
                _slotButtons[slot] = btn;
            }

            _categoryHeaderText = CreateText("CategoryHeader", rightCol.transform, "CZAPKI", 20, TextAlignmentOptions.Left,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -78f), new Vector2(-36f, 34f));
            _categoryHeaderText.color = new Color(1f, 0.86f, 0.38f);

            GameObject cardsBox = CreateRect("ItemCardsContainer", rightCol.transform, new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            RectTransform cRt = cardsBox.GetComponent<RectTransform>();
            cRt.offsetMin = new Vector2(18f, 18f);
            cRt.offsetMax = new Vector2(-18f, -120f);
            VerticalLayoutGroup vlg = cardsBox.AddComponent<VerticalLayoutGroup>();
            vlg.spacing = 14f;
            vlg.childControlWidth = true;
            vlg.childControlHeight = false;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;
            _cardsContainer = cardsBox.transform;
        }

        public void SelectSlot(CustomizationSlot slot)
        {
            _selectedSlot = slot;
            RefreshAll();
        }

        private void RefreshAll()
        {
            if (!_uiBuilt) return;

            if (_previewVisuals != null)
                _previewVisuals.ApplyFromProgression();

            foreach (var kv in _slotButtons)
            {
                Image img = kv.Value.GetComponent<Image>();
                if (img != null)
                    img.color = kv.Key == _selectedSlot ? new Color(0.86f, 0.56f, 0.14f, 1f) : new Color(0.14f, 0.18f, 0.25f, 1f);
            }

            if (_categoryHeaderText != null)
                _categoryHeaderText.text = $"<b>KATEGORIA: {CharacterCustomizationProgression.GetSlotDisplayName(_selectedSlot)}</b>";

            RebuildItemCards();
            RefreshActiveBonusesSummary();
        }

        private void RebuildItemCards()
        {
            for (int i = 0; i < _itemCards.Count; i++)
                Destroy(_itemCards[i]);
            _itemCards.Clear();

            string equippedId = CharacterCustomizationProgression.GetEquippedId(_selectedSlot);
            List<CustomizationItemDef> items = CharacterCustomizationProgression.GetItemsForSlot(_selectedSlot);

            for (int i = 0; i < items.Count; i++)
            {
                CustomizationItemDef item = items[i];
                bool isEquipped = item.id == equippedId;

                GameObject card = new GameObject("Card_" + item.id, typeof(RectTransform));
                card.transform.SetParent(_cardsContainer, false);
                LayoutElement le = card.AddComponent<LayoutElement>();
                le.preferredHeight = 122f;
                StylePanel(card,
                    isEquipped ? new Color(0.11f, 0.24f, 0.18f, 0.98f) : new Color(0.11f, 0.13f, 0.18f, 0.96f),
                    isEquipped ? new Color(0.28f, 0.86f, 0.48f, 0.85f) : new Color(0.30f, 0.45f, 0.65f, 0.35f));

                TMP_Text nameTxt = CreateText("Name", card.transform, $"<b>{item.displayName}</b>", 21, TextAlignmentOptions.Left,
                    new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -14f), new Vector2(-210f, 34f));
                nameTxt.color = isEquipped ? new Color(0.55f, 1f, 0.68f) : Color.white;
                nameTxt.rectTransform.anchoredPosition = new Vector2(-88f, -14f);

                TMP_Text descTxt = CreateText("Desc", card.transform, item.bonusDescription, 16, TextAlignmentOptions.TopLeft,
                    new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
                descTxt.color = new Color(0.84f, 0.90f, 0.96f);
                descTxt.margin = new Vector4(18f, 52f, 200f, 12f);
                descTxt.textWrappingMode = TextWrappingModes.Normal;

                string itemId = item.id;
                Button equipBtn = CreateButton("EquipBtn", card.transform, isEquipped ? "✓ ZAŁOŻONO" : "ZAŁÓŻ",
                    isEquipped ? new Color(0.16f, 0.56f, 0.30f, 1f) : new Color(0.18f, 0.44f, 0.72f, 1f),
                    new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-18f, 0f), new Vector2(158f, 48f));
                equipBtn.interactable = !isEquipped;
                equipBtn.onClick.AddListener(() =>
                {
                    CharacterCustomizationProgression.EquipItem(itemId);
                    RefreshAll();
                });

                _itemCards.Add(card);
            }
        }

        private void RefreshActiveBonusesSummary()
        {
            if (_activeBonusesText == null) return;
            CustomizationComputedBonuses b = CharacterCustomizationProgression.ComputeActiveBonuses();
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("<color=#FBBF24><b>AKTYWNE BONUSY CUSTOMIZACJI</b></color>");

            bool any = false;
            if (b.bonusMaxHp > 0f) { sb.Append($"• <color=#4ADE80>+{b.bonusMaxHp:0} Max HP</color>   "); any = true; }
            if (b.damageReductionPct > 0.001f) { sb.Append($"• <color=#4ADE80>-{Mathf.RoundToInt(b.damageReductionPct * 100f)}% otrzymywanych obrażeń</color>   "); any = true; }
            if (b.moveSpeedMultiplier > 1.001f) { sb.Append($"• <color=#38BDF8>+{Mathf.RoundToInt((b.moveSpeedMultiplier - 1f) * 100f)}% prędkości</color>   "); any = true; }
            if (b.jumpHeightMultiplier > 1.001f) { sb.Append($"• <color=#38BDF8>+{Mathf.RoundToInt((b.jumpHeightMultiplier - 1f) * 100f)}% skoku</color>   "); any = true; }
            if (b.staminaCostMultiplier < 0.999f) { sb.Append($"• <color=#38BDF8>-{Mathf.RoundToInt((1f - b.staminaCostMultiplier) * 100f)}% kosztu kondycji</color>   "); any = true; }
            if (b.xpMultiplier > 1.001f) { sb.Append($"• <color=#FDE047>+{Mathf.RoundToInt((b.xpMultiplier - 1f) * 100f)}% XP</color>   "); any = true; }
            if (b.recoilMultiplier < 0.999f) { sb.Append($"• <color=#C084FC>-{Mathf.RoundToInt((1f - b.recoilMultiplier) * 100f)}% odrzutu</color>   "); any = true; }
            if (b.spreadMultiplier < 0.999f) { sb.Append($"• <color=#C084FC>-{Mathf.RoundToInt((1f - b.spreadMultiplier) * 100f)}% rozrzutu</color>   "); any = true; }
            if (b.ammoFindMultiplier > 1.001f) { sb.Append($"• <color=#FBBF24>+{Mathf.RoundToInt((b.ammoFindMultiplier - 1f) * 100f)}% amunicji</color>   "); any = true; }
            if (b.bonusMedkitCapacity > 0) { sb.Append($"• <color=#4ADE80>+{b.bonusMedkitCapacity} maks. apteczka</color>"); any = true; }

            if (!any)
                sb.Append("<color=#94A3B8>Wszystkie sloty ustawione na wariant bazowy (brak dodatkowych bonusów).</color>");

            _activeBonusesText.text = sb.ToString();
        }

        private static GameObject CreateRect(string name, Transform parent, Vector2 aMin, Vector2 aMax, Vector2 pivot, Vector2 pos, Vector2 size)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = aMin; rt.anchorMax = aMax; rt.pivot = pivot;
            rt.anchoredPosition = pos; rt.sizeDelta = size;
            return go;
        }

        private static void StylePanel(GameObject go, Color bg, Color outline)
        {
            Image img = go.GetComponent<Image>() ?? go.AddComponent<Image>();
            img.color = bg;
            Outline ol = go.GetComponent<Outline>() ?? go.AddComponent<Outline>();
            ol.effectColor = outline;
            ol.effectDistance = new Vector2(1.4f, -1.4f);
            ol.useGraphicAlpha = false;
        }

        private static TMP_Text CreateText(string name, Transform parent, string text, float size, TextAlignmentOptions align,
            Vector2 aMin, Vector2 aMax, Vector2 pivot, Vector2 pos, Vector2 sizeDelta)
        {
            GameObject go = CreateRect(name, parent, aMin, aMax, pivot, pos, sizeDelta);
            TextMeshProUGUI tmp = go.AddComponent<TextMeshProUGUI>();
            tmp.text = text;
            tmp.fontSize = size;
            tmp.alignment = align;
            tmp.color = Color.white;
            tmp.richText = true;
            tmp.raycastTarget = false;
            return tmp;
        }

        private static Button CreateButton(string name, Transform parent, string label, Color bg,
            Vector2 aMin, Vector2 aMax, Vector2 pivot, Vector2 pos, Vector2 size)
        {
            GameObject go = CreateRect(name, parent, aMin, aMax, pivot, pos, size);
            Image img = go.AddComponent<Image>();
            img.color = bg;
            Button btn = go.AddComponent<Button>();
            CreateText("Label", go.transform, $"<b>{label}</b>", 16, TextAlignmentOptions.Center,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            return btn;
        }
    }

    public class CustomPreviewDragHandler : MonoBehaviour, IDragHandler, IBeginDragHandler, IEndDragHandler
    {
        public CharacterCustomizationUI owner;
        public void OnBeginDrag(PointerEventData e) { if (owner != null) owner.SetDragging(true); }
        public void OnDrag(PointerEventData e) { if (owner != null) owner.OnPreviewDrag(e.delta); }
        public void OnEndDrag(PointerEventData e) { if (owner != null) owner.SetDragging(false); }
    }
}
