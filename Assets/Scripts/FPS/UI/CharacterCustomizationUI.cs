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
        private float _previewYaw = 160f;
        private float _idleTime;
        private Transform _prevPelvis;
        private Vector3 _prevPelvisBasePos;
        private Transform _prevTorso;
        private Quaternion _prevTorsoBaseRot;
        private Transform _prevHead;
        private Quaternion _prevHeadBaseRot;
        private Transform _prevLeftArm;
        private Quaternion _prevLeftArmBaseRot;
        private Transform _prevRightArm;
        private Quaternion _prevRightArmBaseRot;

        private static readonly Color ActiveTabColor = new Color(0.15f, 0.62f, 0.32f, 1f);
        private static readonly Color ActiveTabOutline = new Color(0.38f, 0.96f, 0.56f, 0.95f);
        private static readonly Color InactiveTabColor = new Color(0.14f, 0.18f, 0.24f, 1f);
        private static readonly Color InactiveTabOutline = new Color(1f, 1f, 1f, 0.18f);

        private readonly Dictionary<CustomizationSlot, Button> _slotButtons = new Dictionary<CustomizationSlot, Button>();
        private readonly List<GameObject> _itemCards = new List<GameObject>();
        private Transform _cardsContainer;
        private TMP_Text _skillPointsLabel;
        private TMP_Text _activeBonusesText;
        private TMP_Text _categoryHeaderText;
        private float _displayedSkillPoints;
        private bool _skillPointsInitialized;

        private void OnEnable()
        {
            EnsureBuilt();
            if (_previewStageRoot != null) _previewStageRoot.SetActive(true);
            CharacterCustomizationProgression.OnCustomizationChanged += RefreshAll;
            PlayerProgression.OnProgressionChanged += RefreshAll;
            _displayedSkillPoints = PlayerProgression.SkillPoints;
            _skillPointsInitialized = true;
            RefreshAll();
        }

        private void OnDisable()
        {
            CharacterCustomizationProgression.OnCustomizationChanged -= RefreshAll;
            PlayerProgression.OnProgressionChanged -= RefreshAll;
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
            float dt = Time.unscaledDeltaTime;
            if (_previewPivot != null)
            {
                if (!_isDragging)
                    _previewYaw += dt * 14f;
                _previewPivot.localRotation = Quaternion.Euler(0f, _previewYaw, 0f);

                UpdatePreviewIdleAnimation(dt);
            }

            if (_uiBuilt && _skillPointsLabel != null)
            {
                float targetPts = PlayerProgression.SkillPoints;
                if (!_skillPointsInitialized)
                {
                    _displayedSkillPoints = targetPts;
                    _skillPointsInitialized = true;
                }
                else if (Mathf.Abs(_displayedSkillPoints - targetPts) > 0.01f)
                {
                    _displayedSkillPoints = Mathf.MoveTowards(
                        Mathf.Lerp(_displayedSkillPoints, targetPts, 1f - Mathf.Exp(-10f * dt)),
                        targetPts,
                        12f * dt);
                }
                else
                {
                    _displayedSkillPoints = targetPts;
                }
                _skillPointsLabel.text = $"PKT UMIEJĘTNOŚCI: <b>{Mathf.RoundToInt(_displayedSkillPoints)}</b>";
            }
        }

        private void UpdatePreviewIdleAnimation(float dt)
        {
            _idleTime += dt;
            float breath = Mathf.Sin(_idleTime * 2.1f);
            float sway = Mathf.Sin(_idleTime * 1.05f);

            if (_prevPelvis != null)
                _prevPelvis.localPosition = _prevPelvisBasePos + new Vector3(sway * 0.008f, breath * 0.012f, 0f);

            if (_prevTorso != null)
                _prevTorso.localRotation = _prevTorsoBaseRot * Quaternion.Euler(breath * 1.4f, sway * 2.2f, sway * 1.4f);

            // Spokojne, naturalne rozglądanie się postaci na boki w podglądzie
            if (_prevHead != null)
            {
                float lookYaw = Mathf.Sin(_idleTime * 0.65f) * 18f + Mathf.Sin(_idleTime * 1.35f) * 5f;
                float lookPitch = Mathf.Sin(_idleTime * 0.90f) * 4.0f - 1.0f;
                float lookRoll = Mathf.Sin(_idleTime * 0.50f) * 2.5f;
                _prevHead.localRotation = _prevHeadBaseRot * Quaternion.Euler(lookPitch, lookYaw, lookRoll);
            }

            if (_prevLeftArm != null)
                _prevLeftArm.localRotation = _prevLeftArmBaseRot * Quaternion.Euler(breath * 2.2f, 0f, 3.5f + breath * 1.2f);

            if (_prevRightArm != null)
                _prevRightArm.localRotation = _prevRightArmBaseRot * Quaternion.Euler(-breath * 2.0f, 0f, -3.5f - breath * 1.2f);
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
            // Oddalona kamera obejmująca całą sylwetkę od czapki po buty z zapasem marginesu
            camGo.transform.localPosition = new Vector3(0f, 1.00f, -3.65f);
            camGo.transform.LookAt(_previewPivot.position + new Vector3(0f, 0.94f, 0f));

            Camera cam = camGo.AddComponent<Camera>();
            cam.targetTexture = _previewRT;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.06f, 0.08f, 0.12f, 1f);
            cam.fieldOfView = 34f;
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 20f;

            CreateLight("Key", new Vector3(1.8f, 2.6f, -2.4f), new Color(1f, 0.94f, 0.84f), 5.4f);
            CreateLight("Rim", new Vector3(-2.0f, 1.8f, 2.0f), new Color(0.42f, 0.74f, 1f), 3.8f);
            CreateLight("Fill", new Vector3(0f, 0.4f, -2.0f), new Color(0.75f, 0.82f, 0.92f), 2.2f);

            if (playerPreviewPrefab != null)
            {
                _previewCharacterObj = Instantiate(playerPreviewPrefab, _previewPivot);
                _previewCharacterObj.name = "PreviewCharacter_Survivor";
                _previewCharacterObj.transform.localPosition = Vector3.zero;
                _previewCharacterObj.transform.localRotation = Quaternion.identity;
                _previewCharacterObj.transform.localScale = Vector3.one;

                foreach (Collider c in _previewCharacterObj.GetComponentsInChildren<Collider>(true))
                    Destroy(c);

                foreach (Transform t in _previewCharacterObj.GetComponentsInChildren<Transform>(true))
                {
                    switch (t.name)
                    {
                        case "Pelvis":   _prevPelvis = t; _prevPelvisBasePos = t.localPosition; break;
                        case "Torso":    _prevTorso = t; _prevTorsoBaseRot = t.localRotation; break;
                        case "Head":     _prevHead = t; _prevHeadBaseRot = t.localRotation; break;
                        case "LeftArm":  _prevLeftArm = t; _prevLeftArmBaseRot = t.localRotation; break;
                        case "RightArm": _prevRightArm = t; _prevRightArmBaseRot = t.localRotation; break;
                    }
                }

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

            _skillPointsLabel = CreateText("SkillPointsLabel", topBar.transform, "PKT UMIEJĘTNOŚCI: 0", 20, TextAlignmentOptions.Right,
                new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-210f, 0f), new Vector2(320f, 50f));
            _skillPointsLabel.color = new Color(1f, 0.85f, 0.30f);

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

            foreach (CustomizationSlot slot in new[] { CustomizationSlot.Hat, CustomizationSlot.Torso, CustomizationSlot.Pants, CustomizationSlot.Boots, CustomizationSlot.Gloves })
            {
                CustomizationSlot captured = slot;
                Button btn = CreateButton("Cat_" + slot, tabsBar.transform, CharacterCustomizationProgression.GetSlotDisplayName(slot),
                    new Color(0.14f, 0.18f, 0.25f, 1f), Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
                TMP_Text btnTxt = btn.GetComponentInChildren<TMP_Text>(true);
                if (btnTxt != null) btnTxt.fontSize = 14f;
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
            if (EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(null);

            // Ponowne kliknięcie aktywnej zakładki kategorii: bezpiecznie utrzymujemy widok i odświeżamy podświetlenie
            if (_selectedSlot == slot && _itemCards.Count > 0)
            {
                RefreshCategoryTabColors();
                RefreshActiveBonusesSummary();
                return;
            }

            _selectedSlot = slot;
            RefreshAll();
        }

        private static void ApplyTabButtonState(Button btn, bool active)
        {
            if (btn == null) return;
            Image img = btn.GetComponent<Image>();
            if (img != null) img.color = active ? ActiveTabColor : InactiveTabColor;

            Outline ol = btn.GetComponent<Outline>();
            if (ol != null) ol.effectColor = active ? ActiveTabOutline : InactiveTabOutline;

            ColorBlock cb = btn.colors;
            cb.normalColor = Color.white;
            cb.highlightedColor = active ? new Color(1.08f, 1.08f, 1.08f, 1f) : new Color(1.16f, 1.16f, 1.16f, 1f);
            cb.pressedColor = new Color(0.88f, 0.88f, 0.88f, 1f);
            cb.selectedColor = Color.white;
            btn.colors = cb;
        }

        private void RefreshCategoryTabColors()
        {
            foreach (var kv in _slotButtons)
                ApplyTabButtonState(kv.Value, kv.Key == _selectedSlot);
        }

        private void RefreshAll()
        {
            if (!_uiBuilt) return;

            if (_skillPointsLabel != null && !_skillPointsInitialized)
            {
                _displayedSkillPoints = PlayerProgression.SkillPoints;
                _skillPointsInitialized = true;
                _skillPointsLabel.text = $"PKT UMIEJĘTNOŚCI: <b>{Mathf.RoundToInt(_displayedSkillPoints)}</b>";
            }

            if (_previewVisuals != null)
                _previewVisuals.ApplyFromProgression();

            RefreshCategoryTabColors();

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

            int points = PlayerProgression.SkillPoints;
            for (int i = 0; i < items.Count; i++)
            {
                CustomizationItemDef item = items[i];
                bool isUnlocked = CharacterCustomizationProgression.IsUnlocked(item.id);
                bool isEquipped = isUnlocked && item.id == equippedId;
                bool canAfford = points >= item.skillPointCost;

                GameObject card = new GameObject("Card_" + item.id, typeof(RectTransform));
                card.transform.SetParent(_cardsContainer, false);
                LayoutElement le = card.AddComponent<LayoutElement>();
                le.preferredHeight = 122f;
                StylePanel(card,
                    isEquipped ? new Color(0.11f, 0.24f, 0.18f, 0.98f) : new Color(0.11f, 0.13f, 0.18f, 0.96f),
                    isEquipped ? new Color(0.28f, 0.86f, 0.48f, 0.85f) : (isUnlocked ? new Color(0.30f, 0.45f, 0.65f, 0.42f) : new Color(0.85f, 0.60f, 0.18f, 0.35f)));

                TMP_Text nameTxt = CreateText("Name", card.transform, $"<b>{item.displayName}</b>", 21, TextAlignmentOptions.Left,
                    new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -14f), new Vector2(-230f, 34f));
                nameTxt.color = isEquipped ? new Color(0.55f, 1f, 0.68f) : Color.white;
                nameTxt.rectTransform.anchoredPosition = new Vector2(-98f, -14f);

                TMP_Text descTxt = CreateText("Desc", card.transform, item.bonusDescription, 16, TextAlignmentOptions.TopLeft,
                    new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
                descTxt.color = new Color(0.84f, 0.90f, 0.96f);
                descTxt.margin = new Vector4(18f, 52f, 220f, 12f);
                descTxt.textWrappingMode = TextWrappingModes.Normal;

                string itemId = item.id;
                string btnLabel = isEquipped ? "[X] ZAŁOŻONO" : (isUnlocked ? "ZAŁÓŻ" : $"ODBLOKUJ ({item.skillPointCost} PKT)");
                Color btnCol = isEquipped
                    ? new Color(0.16f, 0.56f, 0.30f, 1f)
                    : (isUnlocked
                        ? new Color(0.18f, 0.44f, 0.72f, 1f)
                        : (canAfford ? new Color(0.82f, 0.52f, 0.12f, 1f) : new Color(0.24f, 0.26f, 0.32f, 0.85f)));

                Button actionBtn = CreateButton("ActionBtn", card.transform, btnLabel, btnCol,
                    new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-18f, 0f), new Vector2(182f, 48f));
                actionBtn.interactable = !isEquipped && (isUnlocked || canAfford);
                actionBtn.onClick.AddListener(() =>
                {
                    if (EventSystem.current != null)
                        EventSystem.current.SetSelectedGameObject(null);
                    if (isUnlocked)
                        CharacterCustomizationProgression.EquipItem(itemId);
                    else
                        CharacterCustomizationProgression.TryUnlockItem(itemId);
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
            if (b.reloadTimeMultiplier < 0.999f) { sb.Append($"• <color=#C084FC>-{Mathf.RoundToInt((1f - b.reloadTimeMultiplier) * 100f)}% przeładowania</color>   "); any = true; }
            if (b.meleeDamageBonus > 0f) { sb.Append($"• <color=#FB923C>+{b.meleeDamageBonus:0} DMG wręcz</color>   "); any = true; }
            if (b.meleeSpeedMultiplier > 1.001f) { sb.Append($"• <color=#FB923C>+{Mathf.RoundToInt((b.meleeSpeedMultiplier - 1f) * 100f)}% szybkości wręcz</color>   "); any = true; }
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
            btn.navigation = new Navigation { mode = Navigation.Mode.None };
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
