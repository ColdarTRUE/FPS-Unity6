using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace FPS.Systems.UI
{
    /// <summary>
    /// Kompletny interfejs Rusznikarza (Gunsmith / Workshop) w scenie MainMenu:
    /// - Zakładki broni: Pałka, Pistolet, Karabin,
    /// - Obracalny podgląd 3D broni (RenderTexture + przeciąganie myszą + płynny auto-obrót),
    /// - Kategorie slotów i karty dodatków (Zablokowany / Odblokuj za PKT UM. / Zamontuj / Aktywny),
    /// - Pasek porównania statystyk (zielony = poprawa, czerwony = pogorszenie),
    /// - Natychmiastowa synchronizacja z PlayerProgression.SkillPoints i GunsmithProgression.
    /// </summary>
    public class GunsmithWorkshopUI : MonoBehaviour
    {
        [Header("Prefabrykaty modeli broni do podglądu 3D")]
        public GameObject batPreviewPrefab;
        public GameObject katanaPreviewPrefab;
        public GameObject pistolPreviewPrefab;
        public GameObject riflePreviewPrefab;
        public GameObject novaPreviewPrefab;
        public GameObject sawedOffPreviewPrefab;
        public GameObject revolverPreviewPrefab;

        [Header("Dźwięki mechaniczne Rusznikarza")]
        public AudioClip attachClip;
        public AudioClip unlockClip;

        [Header("Referencja do MainMenuUI (przycisk Powrót)")]
        public MainMenuUI mainMenuUI;

        private GunsmithWeaponId _selectedWeapon = GunsmithWeaponId.Bat;
        private AttachmentSlotType _selectedSlot = AttachmentSlotType.BatHead;
        private string _hoveredAttachmentId;

        private AudioSource _audioSource;
        private RenderTexture _previewRT;
        private GameObject _previewStageRoot;
        private Transform _previewPivot;
        private GameObject _previewWeaponObj;
        private WeaponAttachmentVisuals _previewAttachments;
        private Camera _previewCam;

        private TMP_Text _skillPointsLabel;
        private TMP_Text _weaponTitleLabel;
        private TMP_Text _statsComparisonText;
        private Button _setStartingWeaponButton;
        private TMP_Text _setStartingWeaponLabel;
        private RawImage _previewRawImage;
        private Transform _slotTabsContainer;
        private Transform _attachmentCardsContainer;
        private static readonly Color ActiveTabColor = new Color(0.15f, 0.62f, 0.32f, 1f);
        private static readonly Color ActiveTabOutline = new Color(0.38f, 0.96f, 0.56f, 0.95f);
        private static readonly Color InactiveTabColor = new Color(0.14f, 0.18f, 0.24f, 1f);
        private static readonly Color InactiveTabOutline = new Color(1f, 1f, 1f, 0.18f);

        private readonly Dictionary<GunsmithWeaponId, Button> _weaponTabButtons = new Dictionary<GunsmithWeaponId, Button>();
        private readonly Dictionary<AttachmentSlotType, Button> _slotTabButtons = new Dictionary<AttachmentSlotType, Button>();
        private readonly List<GameObject> _dynamicSlotButtons = new List<GameObject>();
        private readonly List<GameObject> _dynamicAttachmentCards = new List<GameObject>();

        private bool _uiBuilt;
        private bool _isDraggingPreview;
        private float _previewYaw = -32f;
        private float _previewPitch = 10f;
        private float _displayedSkillPoints;
        private bool _skillPointsInitialized;

        private void Awake()
        {
            _audioSource = gameObject.AddComponent<AudioSource>();
            _audioSource.playOnAwake = false;
            _audioSource.spatialBlend = 0f;
        }

        private void OnEnable()
        {
            EnsureBuilt();
            if (_previewStageRoot != null) _previewStageRoot.SetActive(true);
            PlayerProgression.OnProgressionChanged += RefreshAll;
            GunsmithProgression.OnGunsmithChanged += RefreshAll;
            _displayedSkillPoints = PlayerProgression.SkillPoints;
            _skillPointsInitialized = true;
            SelectWeapon(_selectedWeapon, forceRebuild: true);
        }

        private void OnDisable()
        {
            PlayerProgression.OnProgressionChanged -= RefreshAll;
            GunsmithProgression.OnGunsmithChanged -= RefreshAll;
            if (_previewStageRoot != null) _previewStageRoot.SetActive(false);
        }

        private void OnDestroy()
        {
            if (_previewStageRoot != null)
                Destroy(_previewStageRoot);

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
                if (!_isDraggingPreview)
                    _previewYaw += dt * 16f;

                _previewPivot.localRotation = Quaternion.Euler(_previewPitch, _previewYaw, 0f);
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

        public void OnPreviewDrag(Vector2 delta)
        {
            _previewYaw -= delta.x * 0.45f;
            _previewPitch = Mathf.Clamp(_previewPitch + delta.y * 0.25f, -35f, 35f);
        }

        public void SetDraggingPreview(bool dragging)
        {
            _isDraggingPreview = dragging;
        }

        private void EnsureBuilt()
        {
            if (_uiBuilt)
                return;

            _uiBuilt = true;
            Build3DPreviewStage();
            BuildWorkshopLayout();
        }

        private void Build3DPreviewStage()
        {
            _previewRT = new RenderTexture(1024, 640, 24, RenderTextureFormat.ARGB32);
            _previewRT.antiAliasing = 4;
            _previewRT.Create();

            _previewStageRoot = new GameObject("Gunsmith_3D_PreviewStage");
            _previewStageRoot.transform.position = new Vector3(0f, -120f, 0f);

            GameObject pivotGo = new GameObject("WeaponPreviewPivot");
            pivotGo.transform.SetParent(_previewStageRoot.transform, false);
            _previewPivot = pivotGo.transform;

            GameObject camGo = new GameObject("GunsmithPreviewCamera");
            camGo.transform.SetParent(_previewStageRoot.transform, false);
            camGo.transform.localPosition = new Vector3(0f, 0.14f, -0.92f);
            camGo.transform.LookAt(_previewPivot.position + new Vector3(0f, 0.05f, 0f));
            _previewCam = camGo.AddComponent<Camera>();
            _previewCam.targetTexture = _previewRT;
            _previewCam.clearFlags = CameraClearFlags.SolidColor;
            _previewCam.backgroundColor = new Color(0.06f, 0.08f, 0.11f, 1f);
            _previewCam.fieldOfView = 34f;
            _previewCam.nearClipPlane = 0.05f;
            _previewCam.farClipPlane = 20f;

            // Ciepłe światło główne + chłodne światło konturowe warsztatu
            CreatePreviewLight("KeyLight", new Vector3(1.2f, 1.8f, -1.4f), new Color(1f, 0.92f, 0.80f), 4.5f, 8f);
            CreatePreviewLight("RimLight", new Vector3(-1.4f, 0.8f, 1.2f), new Color(0.45f, 0.72f, 1f), 3.2f, 8f);
            CreatePreviewLight("FillLight", new Vector3(0f, -0.9f, -1.0f), new Color(0.75f, 0.80f, 0.90f), 1.8f, 6f);
        }

        private void CreatePreviewLight(string lightName, Vector3 localPos, Color color, float intensity, float range)
        {
            GameObject go = new GameObject(lightName);
            go.transform.SetParent(_previewStageRoot.transform, false);
            go.transform.localPosition = localPos;
            Light l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = color;
            l.intensity = intensity;
            l.range = range;
        }

        private void BuildWorkshopLayout()
        {
            // Pełnoekranowe ciemne tło panelu Rusznikarza
            RectTransform rootRt = GetComponent<RectTransform>();
            if (rootRt == null) rootRt = gameObject.AddComponent<RectTransform>();
            rootRt.anchorMin = Vector2.zero;
            rootRt.anchorMax = Vector2.one;
            rootRt.offsetMin = Vector2.zero;
            rootRt.offsetMax = Vector2.zero;

            Image bg = GetComponent<Image>();
            if (bg == null) bg = gameObject.AddComponent<Image>();
            bg.color = new Color(0.05f, 0.06f, 0.09f, 0.98f);

            // === GÓRNY PASEK (Tytuł + Zakładki broni + Punkty Umiejętności + Powrót) ===
            GameObject topBar = CreateRect("TopBar", transform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, 0f), new Vector2(0f, 84f));
            AddPanelStyle(topBar, new Color(0.08f, 0.10f, 0.14f, 0.96f), new Color(0.95f, 0.68f, 0.22f, 0.35f));

            CreateText("WorkshopTitle", topBar.transform, "<b>RUSZNIKARZ</b>  <size=68%><color=#94A3B8>WARSZTAT BRONI</color></size>", 30, TextAlignmentOptions.Left,
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(28f, 0f), new Vector2(440f, 60f));

            // Zakładki broni w czystym pasku HorizontalLayoutGroup (zero nakładania między zakładkami a nagłówkiem)
            GameObject weaponTabsBar = CreateRect("WeaponTabsBar", topBar.transform,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(-10f, 0f), new Vector2(860f, 48f));
            HorizontalLayoutGroup wtHlg = weaponTabsBar.AddComponent<HorizontalLayoutGroup>();
            wtHlg.spacing = 6f;
            wtHlg.childControlWidth = true;
            wtHlg.childControlHeight = true;
            wtHlg.childForceExpandWidth = true;
            wtHlg.childForceExpandHeight = true;

            CreateWeaponTab(weaponTabsBar.transform, GunsmithWeaponId.Bat, "PAŁKA");
            CreateWeaponTab(weaponTabsBar.transform, GunsmithWeaponId.Katana, "KATANA");
            CreateWeaponTab(weaponTabsBar.transform, GunsmithWeaponId.Pistol, "PISTOLET");
            CreateWeaponTab(weaponTabsBar.transform, GunsmithWeaponId.Revolver, "REWOLWER");
            CreateWeaponTab(weaponTabsBar.transform, GunsmithWeaponId.Rifle, "KARABIN");
            CreateWeaponTab(weaponTabsBar.transform, GunsmithWeaponId.NovaShotgun, "NOVA");
            CreateWeaponTab(weaponTabsBar.transform, GunsmithWeaponId.SawedOff, "OBRZYN");

            // Licznik Punktów Umiejętności
            _skillPointsLabel = CreateText("SkillPointsLabel", topBar.transform, "PKT UMIEJĘTNOŚCI: 0", 20, TextAlignmentOptions.Right,
                new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-210f, 0f), new Vector2(320f, 50f));
            _skillPointsLabel.color = new Color(1f, 0.85f, 0.30f);

            // Przycisk Powrót
            Button backBtn = CreateStyledButton("BackButton", topBar.transform, "POWRÓT", new Color(0.32f, 0.16f, 0.16f, 1f),
                new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-24f, 0f), new Vector2(160f, 48f));
            backBtn.onClick.AddListener(() =>
            {
                if (mainMenuUI != null) mainMenuUI.ShowMainPanel();
                else gameObject.SetActive(false);
            });

            // === LEWA STRONA: OBRACALNY PODGLĄD 3D + PASEK PORÓWNANIA STATYSTYK ===
            GameObject leftCol = CreateRect("LeftPreviewColumn", transform, new Vector2(0f, 0f), new Vector2(0.56f, 1f), new Vector2(0f, 0.5f), Vector2.zero, Vector2.zero);
            RectTransform leftRt = leftCol.GetComponent<RectTransform>();
            leftRt.offsetMin = new Vector2(24f, 24f);
            leftRt.offsetMax = new Vector2(-12f, -104f);

            // Karta podglądu 3D (górne 68% lewej kolumny)
            GameObject previewFrame = CreateRect("Preview3DFrame", leftCol.transform, new Vector2(0f, 0.32f), new Vector2(1f, 1f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            previewFrame.GetComponent<RectTransform>().offsetMin = new Vector2(0f, 10f);
            previewFrame.GetComponent<RectTransform>().offsetMax = Vector2.zero;
            AddPanelStyle(previewFrame, new Color(0.06f, 0.08f, 0.11f, 1f), new Color(0.35f, 0.68f, 0.96f, 0.40f));

            GameObject rawGo = CreateRect("PreviewRawImage", previewFrame.transform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            rawGo.GetComponent<RectTransform>().offsetMin = new Vector2(4f, 4f);
            rawGo.GetComponent<RectTransform>().offsetMax = new Vector2(-4f, -4f);
            _previewRawImage = rawGo.AddComponent<RawImage>();
            _previewRawImage.texture = _previewRT;

            PreviewDragHandler drag = rawGo.AddComponent<PreviewDragHandler>();
            drag.owner = this;

            _weaponTitleLabel = CreateText("WeaponTitle", previewFrame.transform, "PAŁKA", 24, TextAlignmentOptions.Left,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(18f, -14f), new Vector2(360f, 40f));
            _weaponTitleLabel.color = new Color(1f, 0.88f, 0.45f);

            // Przycisk wyboru broni początkowej w prawym górnym rogu podglądu 3D
            _setStartingWeaponButton = CreateStyledButton("SetStartingWeaponBtn", previewFrame.transform, "USTAW JAKO STARTOWĄ",
                new Color(0.18f, 0.42f, 0.68f, 1f),
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-14f, -12f), new Vector2(246f, 40f));
            _setStartingWeaponLabel = _setStartingWeaponButton.GetComponentInChildren<TMP_Text>(true);
            _setStartingWeaponButton.onClick.AddListener(() =>
            {
                GunsmithProgression.SetStartingWeapon(_selectedWeapon);
                PlaySound(attachClip);
                RefreshAll();
            });

            TMP_Text hint = CreateText("RotateHint", previewFrame.transform, "Przeciągnij LPM, aby obrócić model 3D", 14, TextAlignmentOptions.Right,
                new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-16f, 12f), new Vector2(340f, 28f));
            hint.color = new Color(0.68f, 0.76f, 0.86f, 0.85f);

            // Karta porównania statystyk (dolne 32% lewej kolumny)
            GameObject statsFrame = CreateRect("StatsComparisonFrame", leftCol.transform, new Vector2(0f, 0f), new Vector2(1f, 0.32f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            statsFrame.GetComponent<RectTransform>().offsetMin = Vector2.zero;
            statsFrame.GetComponent<RectTransform>().offsetMax = new Vector2(0f, -6f);
            AddPanelStyle(statsFrame, new Color(0.08f, 0.10f, 0.14f, 0.96f), new Color(0.95f, 0.68f, 0.22f, 0.35f));

            _statsComparisonText = CreateText("StatsText", statsFrame.transform, "", 18, TextAlignmentOptions.TopLeft,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            _statsComparisonText.margin = new Vector4(20f, 16f, 20f, 16f);
            _statsComparisonText.textWrappingMode = TextWrappingModes.Normal;

            // === PRAWA STRONA: KATEGORIE SLOTÓW + KARTY DODATKÓW ===
            GameObject rightCol = CreateRect("RightAttachmentsColumn", transform, new Vector2(0.56f, 0f), new Vector2(1f, 1f), new Vector2(1f, 0.5f), Vector2.zero, Vector2.zero);
            RectTransform rightRt = rightCol.GetComponent<RectTransform>();
            rightRt.offsetMin = new Vector2(12f, 24f);
            rightRt.offsetMax = new Vector2(-24f, -104f);
            AddPanelStyle(rightCol, new Color(0.08f, 0.10f, 0.14f, 0.96f), new Color(0.35f, 0.68f, 0.96f, 0.32f));

            // Pasek kategorii slotów u góry prawej kolumny
            GameObject slotBar = CreateRect("SlotTabsBar", rightCol.transform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -14f), new Vector2(-28f, 52f));
            HorizontalLayoutGroup hlg = slotBar.AddComponent<HorizontalLayoutGroup>();
            hlg.spacing = 10f;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = true;
            hlg.childForceExpandHeight = true;
            _slotTabsContainer = slotBar.transform;

            // Kontener kart dodatków
            GameObject cardsBox = CreateRect("AttachmentCardsContainer", rightCol.transform, new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            RectTransform cbRt = cardsBox.GetComponent<RectTransform>();
            cbRt.offsetMin = new Vector2(16f, 16f);
            cbRt.offsetMax = new Vector2(-16f, -80f);
            VerticalLayoutGroup vlg = cardsBox.AddComponent<VerticalLayoutGroup>();
            vlg.spacing = 14f;
            vlg.childControlWidth = true;
            vlg.childControlHeight = false;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;
            _attachmentCardsContainer = cardsBox.transform;
        }

        private void CreateWeaponTab(Transform parent, GunsmithWeaponId weaponId, string label)
        {
            Button btn = CreateStyledButton("Tab_" + weaponId, parent, label, new Color(0.15f, 0.19f, 0.25f, 1f),
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            btn.onClick.AddListener(() => SelectWeapon(weaponId));
            _weaponTabButtons[weaponId] = btn;
        }

        public void SelectWeapon(GunsmithWeaponId weaponId)
        {
            SelectWeapon(weaponId, forceRebuild: false);
        }

        private void SelectWeapon(GunsmithWeaponId weaponId, bool forceRebuild)
        {
            ClearUiSelection();

            // Ponowne kliknięcie aktywnej zakładki broni: bezpiecznie utrzymujemy bieżący stan, podzakładkę i odświeżamy podświetlenie
            if (!forceRebuild && _selectedWeapon == weaponId && _previewWeaponObj != null && _dynamicSlotButtons.Count > 0)
            {
                _hoveredAttachmentId = null;
                RefreshTabVisuals();
                RefreshPreviewAndStats();
                return;
            }

            _selectedWeapon = weaponId;
            _hoveredAttachmentId = null;

            AttachmentSlotType[] slots = GunsmithProgression.GetSlotsForWeapon(weaponId);
            _selectedSlot = slots.Length > 0 ? slots[0] : AttachmentSlotType.BatHead;

            SpawnPreviewModel(weaponId);
            RefreshAll();
        }

        private void SelectSlot(AttachmentSlotType slot)
        {
            ClearUiSelection();

            // Ponowne kliknięcie aktywnej podzakładki: bezpieczne utrzymanie widoku bez niszczenia/duplikowania przycisków
            if (_selectedSlot == slot && _dynamicAttachmentCards.Count > 0)
            {
                _hoveredAttachmentId = null;
                RefreshTabVisuals();
                RefreshPreviewAndStats();
                return;
            }

            _selectedSlot = slot;
            _hoveredAttachmentId = null;
            RefreshTabVisuals();
            RebuildAttachmentCards();
            RefreshPreviewAndStats();
        }

        private static void ClearUiSelection()
        {
            if (EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(null);
        }

        private static void ApplyTabButtonState(Button btn, bool active)
        {
            if (btn == null) return;
            Color baseCol = active ? ActiveTabColor : InactiveTabColor;
            Image img = btn.GetComponent<Image>();
            if (img != null) img.color = baseCol;

            Outline ol = btn.GetComponent<Outline>();
            if (ol != null) ol.effectColor = active ? ActiveTabOutline : InactiveTabOutline;

            // Reset ColorBlock, aby nieaktywny przycisk nigdy nie zostawał w stanie Selected/Highlighted po kliknięciu
            ColorBlock cb = btn.colors;
            cb.normalColor = Color.white;
            cb.highlightedColor = active ? new Color(1.08f, 1.08f, 1.08f, 1f) : new Color(1.16f, 1.16f, 1.16f, 1f);
            cb.pressedColor = new Color(0.88f, 0.88f, 0.88f, 1f);
            cb.selectedColor = Color.white;
            cb.disabledColor = new Color(0.6f, 0.6f, 0.6f, 0.7f);
            btn.colors = cb;
        }

        private void RefreshTabVisuals()
        {
            foreach (var kv in _weaponTabButtons)
                ApplyTabButtonState(kv.Value, kv.Key == _selectedWeapon);

            foreach (var kv in _slotTabButtons)
                ApplyTabButtonState(kv.Value, kv.Key == _selectedSlot);
        }

        private void SpawnPreviewModel(GunsmithWeaponId weaponId)
        {
            if (_previewWeaponObj != null)
            {
                Destroy(_previewWeaponObj);
                _previewWeaponObj = null;
                _previewAttachments = null;
            }

            if (_previewPivot == null)
                return;

            GameObject prefab = weaponId == GunsmithWeaponId.Bat ? batPreviewPrefab
                : (weaponId == GunsmithWeaponId.Katana ? katanaPreviewPrefab
                : (weaponId == GunsmithWeaponId.Pistol ? pistolPreviewPrefab
                : (weaponId == GunsmithWeaponId.Revolver ? revolverPreviewPrefab
                : (weaponId == GunsmithWeaponId.NovaShotgun ? novaPreviewPrefab
                : (weaponId == GunsmithWeaponId.SawedOff ? sawedOffPreviewPrefab : riflePreviewPrefab)))));

            if (prefab == null)
                return;

            _previewWeaponObj = Instantiate(prefab, _previewPivot);
            _previewWeaponObj.name = "PreviewWeapon_" + weaponId;

            if (weaponId == GunsmithWeaponId.Bat || weaponId == GunsmithWeaponId.Katana)
            {
                _previewWeaponObj.transform.localPosition = new Vector3(0f, -0.26f, 0f);
                _previewWeaponObj.transform.localRotation = Quaternion.Euler(0f, 35f, -35f);
                _previewWeaponObj.transform.localScale = Vector3.one * (weaponId == GunsmithWeaponId.Katana ? 0.78f : 0.85f);
            }
            else if (weaponId == GunsmithWeaponId.Pistol || weaponId == GunsmithWeaponId.Revolver)
            {
                _previewWeaponObj.transform.localPosition = new Vector3(-0.08f, -0.04f, 0f);
                _previewWeaponObj.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);
                _previewWeaponObj.transform.localScale = Vector3.one * (weaponId == GunsmithWeaponId.Revolver ? 1.65f : 1.45f);
            }
            else if (weaponId == GunsmithWeaponId.NovaShotgun)
            {
                _previewWeaponObj.transform.localPosition = new Vector3(-0.14f, -0.02f, 0f);
                _previewWeaponObj.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);
                _previewWeaponObj.transform.localScale = Vector3.one * 0.95f;
            }
            else if (weaponId == GunsmithWeaponId.SawedOff)
            {
                _previewWeaponObj.transform.localPosition = new Vector3(-0.08f, -0.02f, 0f);
                _previewWeaponObj.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);
                _previewWeaponObj.transform.localScale = Vector3.one * 1.25f;
            }
            else
            {
                _previewWeaponObj.transform.localPosition = new Vector3(0f, -0.04f, -0.14f);
                _previewWeaponObj.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);
                _previewWeaponObj.transform.localScale = Vector3.one * 0.92f;
            }

            foreach (Collider col in _previewWeaponObj.GetComponentsInChildren<Collider>(true))
                Destroy(col);

            _previewAttachments = _previewWeaponObj.GetComponent<WeaponAttachmentVisuals>();
            if (_previewAttachments == null)
                _previewAttachments = _previewWeaponObj.AddComponent<WeaponAttachmentVisuals>();

            _previewAttachments.weaponId = weaponId;
            _previewAttachments.ApplyFromProgression();
        }

        private void RefreshAll()
        {
            if (!_uiBuilt)
                return;

            if (_skillPointsLabel != null && !_skillPointsInitialized)
            {
                _displayedSkillPoints = PlayerProgression.SkillPoints;
                _skillPointsInitialized = true;
                _skillPointsLabel.text = $"PKT UMIEJĘTNOŚCI: <b>{Mathf.RoundToInt(_displayedSkillPoints)}</b>";
            }

            if (_weaponTitleLabel != null)
            {
                switch (_selectedWeapon)
                {
                    case GunsmithWeaponId.Bat:         _weaponTitleLabel.text = "PAŁKA (WALKA WRĘCZ)"; break;
                    case GunsmithWeaponId.Katana:      _weaponTitleLabel.text = "KATANA (BROŃ BIAŁA)"; break;
                    case GunsmithWeaponId.Pistol:      _weaponTitleLabel.text = "PISTOLET"; break;
                    case GunsmithWeaponId.Revolver:    _weaponTitleLabel.text = "REWOLWER (.357 / 6 NAB.)"; break;
                    case GunsmithWeaponId.NovaShotgun: _weaponTitleLabel.text = "STRZELBA NOVA (POMPKA)"; break;
                    case GunsmithWeaponId.SawedOff:    _weaponTitleLabel.text = "OBRZYN (SAWED-OFF)"; break;
                    default:                           _weaponTitleLabel.text = "KARABIN SZTURMOWY"; break;
                }
            }

            if (_setStartingWeaponButton != null)
            {
                bool isStart = GunsmithProgression.StartingWeapon == _selectedWeapon;
                Image sbImg = _setStartingWeaponButton.GetComponent<Image>();
                if (sbImg != null)
                    sbImg.color = isStart ? ActiveTabColor : new Color(0.18f, 0.42f, 0.68f, 1f);
                if (_setStartingWeaponLabel != null)
                    _setStartingWeaponLabel.text = isStart ? "<b>[X] BROŃ POCZĄTKOWA</b>" : "<b>USTAW JAKO STARTOWĄ</b>";
            }

            RebuildSlotButtons();
            RefreshTabVisuals();
            RebuildAttachmentCards();
            RefreshPreviewAndStats();
        }

        private void RebuildSlotButtons()
        {
            for (int i = 0; i < _dynamicSlotButtons.Count; i++)
                Destroy(_dynamicSlotButtons[i]);
            _dynamicSlotButtons.Clear();
            _slotTabButtons.Clear();

            AttachmentSlotType[] slots = GunsmithProgression.GetSlotsForWeapon(_selectedWeapon);
            for (int i = 0; i < slots.Length; i++)
            {
                AttachmentSlotType slot = slots[i];
                bool isSel = slot == _selectedSlot;
                Color col = isSel ? ActiveTabColor : InactiveTabColor;

                Button btn = CreateStyledButton("Slot_" + slot, _slotTabsContainer, GunsmithProgression.GetSlotDisplayName(slot), col,
                    Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
                ApplyTabButtonState(btn, isSel);
                btn.onClick.AddListener(() => SelectSlot(slot));
                _dynamicSlotButtons.Add(btn.gameObject);
                _slotTabButtons[slot] = btn;
            }
        }

        private void RebuildAttachmentCards()
        {
            for (int i = 0; i < _dynamicAttachmentCards.Count; i++)
                Destroy(_dynamicAttachmentCards[i]);
            _dynamicAttachmentCards.Clear();

            List<GunsmithAttachmentDef> items = GunsmithProgression.GetAttachments(_selectedWeapon, _selectedSlot);
            int availablePoints = PlayerProgression.SkillPoints;

            for (int i = 0; i < items.Count; i++)
            {
                GunsmithAttachmentDef def = items[i];
                bool unlocked = GunsmithProgression.IsUnlocked(def.id);
                bool equipped = GunsmithProgression.IsEquipped(def.id);

                GameObject card = new GameObject("AttCard_" + def.id, typeof(RectTransform));
                card.transform.SetParent(_attachmentCardsContainer, false);
                LayoutElement le = card.AddComponent<LayoutElement>();
                le.preferredHeight = 112f;

                Color bgCol = equipped
                    ? new Color(0.10f, 0.24f, 0.16f, 0.98f)
                    : (unlocked ? new Color(0.12f, 0.15f, 0.21f, 0.98f) : new Color(0.10f, 0.11f, 0.14f, 0.95f));
                Color borderCol = equipped
                    ? new Color(0.28f, 0.88f, 0.48f, 0.95f)
                    : (unlocked ? new Color(0.32f, 0.62f, 0.90f, 0.60f) : new Color(0.45f, 0.48f, 0.55f, 0.45f));
                AddPanelStyle(card, bgCol, borderCol);

                // Hover podgląd 3D i porównanie statystyk
                AttachmentCardHover hover = card.AddComponent<AttachmentCardHover>();
                hover.owner = this;
                hover.attachmentId = def.id;

                string statusBadge = equipped
                    ? "<color=#4ADE80><b>[AKTYWNY]</b></color>"
                    : (unlocked ? "<color=#38BDF8><b>[ODBLOKOWANY]</b></color>" : $"<color=#FBBF24><b>[ZABLOKOWANY — {def.skillPointCost} PKT]</b></color>");

                TMP_Text titleTxt = CreateText("Title", card.transform, $"{statusBadge}\n<b>{def.displayName}</b>\n<size=80%><color=#CBD5E1>{def.shortBonusText}</color></size>",
                    17, TextAlignmentOptions.Left, new Vector2(0f, 0f), new Vector2(0.68f, 1f), new Vector2(0f, 0.5f), Vector2.zero, Vector2.zero);
                titleTxt.margin = new Vector4(16f, 10f, 8f, 10f);
                titleTxt.textWrappingMode = TextWrappingModes.Normal;

                // Przycisk akcji po prawej stronie karty
                string btnLabel = equipped ? "AKTYWNY" : (unlocked ? "ZAMONTUJ" : $"ODBLOKUJ ({def.skillPointCost})");
                Color btnColor = equipped
                    ? new Color(0.16f, 0.48f, 0.26f, 1f)
                    : (unlocked ? new Color(0.18f, 0.46f, 0.72f, 1f) : (availablePoints >= def.skillPointCost ? new Color(0.80f, 0.52f, 0.12f, 1f) : new Color(0.24f, 0.24f, 0.28f, 0.85f)));

                Button actionBtn = CreateStyledButton("ActionBtn", card.transform, btnLabel, btnColor,
                    new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-16f, 0f), new Vector2(162f, 48f));
                actionBtn.interactable = !equipped && (unlocked || availablePoints >= def.skillPointCost);

                string capturedId = def.id;
                actionBtn.onClick.AddListener(() => OnAttachmentActionClicked(capturedId));

                _dynamicAttachmentCards.Add(card);
            }
        }

        private void OnAttachmentActionClicked(string attachmentId)
        {
            if (GunsmithProgression.IsUnlocked(attachmentId))
            {
                if (GunsmithProgression.TryEquipAttachment(attachmentId))
                    PlaySound(attachClip);
            }
            else
            {
                if (GunsmithProgression.TryUnlockAttachment(attachmentId))
                    PlaySound(unlockClip != null ? unlockClip : attachClip);
            }

            _hoveredAttachmentId = null;
            RefreshAll();
        }

        public void SetHoveredAttachment(string attachmentId)
        {
            if (_hoveredAttachmentId == attachmentId)
                return;

            _hoveredAttachmentId = attachmentId;
            RefreshPreviewAndStats();
        }

        private void RefreshPreviewAndStats()
        {
            if (_previewAttachments != null)
                _previewAttachments.ApplyFromProgression(_hoveredAttachmentId);

            if (_statsComparisonText == null)
                return;

            GunsmithWeaponComputedStats current = GunsmithProgression.ComputeWeaponStats(_selectedWeapon, null, includeSkillTree: true);
            GunsmithWeaponComputedStats preview = GunsmithProgression.ComputeWeaponStats(_selectedWeapon, _hoveredAttachmentId, includeSkillTree: true);

            if (_selectedWeapon == GunsmithWeaponId.Bat || _selectedWeapon == GunsmithWeaponId.Katana)
            {
                string dmgLine = FormatStatLine("Obrażenia", current.damage, preview.damage, "0", higherIsBetter: true);
                string spdLine = FormatStatLine("Szybkość zamachu", current.attackSpeedOrFireRate, preview.attackSpeedOrFireRate, "0.00", higherIsBetter: true, suffix: " /s");
                string kbLine = FormatStatLine("Siła odrzutu", current.knockbackMultiplier * 100f, preview.knockbackMultiplier * 100f, "0", higherIsBetter: true, suffix: "%");
                string stunLine = FormatStatLine("Bonus ogłuszenia", current.meleeStunBonus * 100f, preview.meleeStunBonus * 100f, "0", higherIsBetter: true, suffix: "%");

                _statsComparisonText.text =
                    $"<color=#FBBF24><b>STATYSTYKI BRONI (PORÓWNANIE)</b></color>\n\n" +
                    $"{dmgLine}\n{spdLine}\n{kbLine}\n{stunLine}";
            }
            else
            {
                bool isShotgun = _selectedWeapon == GunsmithWeaponId.NovaShotgun || _selectedWeapon == GunsmithWeaponId.SawedOff;
                string relSuffix = isShotgun ? " s/nab." : " s";
                string dmgLine = isShotgun
                    ? FormatStatLine($"Obrażenia ({current.pelletCount}×{current.damage:0})", current.TotalCloseRangeDamage, preview.TotalCloseRangeDamage, "0", higherIsBetter: true, suffix: " DMG")
                    : FormatStatLine("Obrażenia", current.damage, preview.damage, "0", higherIsBetter: true, suffix: " DMG");
                string rofLine = FormatStatLine("Szybkostrzelność", current.attackSpeedOrFireRate, preview.attackSpeedOrFireRate, "0.0", higherIsBetter: true, suffix: " /s");
                string magLine = FormatStatLine("Magazynek", current.magazineCapacity, preview.magazineCapacity, "0", higherIsBetter: true, suffix: " nab.");
                string relLine = FormatStatLine("Przeładowanie", current.reloadTime, preview.reloadTime, "0.00", higherIsBetter: false, suffix: relSuffix);
                string recLine = FormatStatLine("Odrzut", current.recoilMultiplier * 100f, preview.recoilMultiplier * 100f, "0", higherIsBetter: false, suffix: "%");
                string sprLine = FormatStatLine("Rozrzut", current.effectiveSpreadDegrees, preview.effectiveSpreadDegrees, "0.00", higherIsBetter: false, suffix: "°");
                string supTag = preview.isSuppressed ? "   <color=#4ADE80>[TŁUMIK AKTYWNY]</color>" : "";

                _statsComparisonText.text =
                    $"<color=#FBBF24><b>STATYSTYKI BRONI (Z DRZEWKIEM I RUSZNIKARZEM)</b></color>{supTag}\n" +
                    $"{dmgLine}   |   {rofLine}\n" +
                    $"{magLine}   |   {relLine}\n" +
                    $"{recLine}   |   {sprLine}";
            }
        }

        private static string FormatStatLine(string label, float cur, float next, string fmt, bool higherIsBetter, string suffix = "")
        {
            float diff = next - cur;
            string curStr = cur.ToString(fmt) + suffix;
            if (Mathf.Abs(diff) < 0.005f)
                return $"<b>{label}:</b> <color=#F8FAFC>{curStr}</color>";

            bool isBetter = higherIsBetter ? diff > 0f : diff < 0f;
            string col = isBetter ? "#4ADE80" : "#F87171";
            string sign = diff > 0f ? "+" : "";
            return $"<b>{label}:</b> {curStr} → <color={col}><b>{next.ToString(fmt)}{suffix} ({sign}{diff.ToString(fmt)})</b></color>";
        }

        private void PlaySound(AudioClip clip)
        {
            if (clip != null && _audioSource != null)
            {
                _audioSource.pitch = Random.Range(0.96f, 1.05f);
                _audioSource.PlayOneShot(clip, 0.85f);
            }
        }

        private static GameObject CreateRect(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 pos, Vector2 size)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = pivot;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            return go;
        }

        private static void AddPanelStyle(GameObject go, Color bgCol, Color outlineCol)
        {
            Image img = go.GetComponent<Image>() ?? go.AddComponent<Image>();
            img.color = bgCol;
            Outline ol = go.GetComponent<Outline>() ?? go.AddComponent<Outline>();
            ol.effectColor = outlineCol;
            ol.effectDistance = new Vector2(1.5f, -1.5f);
            ol.useGraphicAlpha = false;
        }

        private static TMP_Text CreateText(string name, Transform parent, string text, float size, TextAlignmentOptions align,
            Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 pos, Vector2 sizeDelta)
        {
            GameObject go = CreateRect(name, parent, anchorMin, anchorMax, pivot, pos, sizeDelta);
            TextMeshProUGUI tmp = go.AddComponent<TextMeshProUGUI>();
            tmp.text = text;
            tmp.fontSize = size;
            tmp.alignment = align;
            tmp.color = Color.white;
            tmp.richText = true;
            tmp.raycastTarget = false;
            return tmp;
        }

        private static Button CreateStyledButton(string name, Transform parent, string label, Color bgCol,
            Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 pos, Vector2 size)
        {
            GameObject go = CreateRect(name, parent, anchorMin, anchorMax, pivot, pos, size);
            Image img = go.AddComponent<Image>();
            img.color = bgCol;
            Outline ol = go.AddComponent<Outline>();
            ol.effectColor = new Color(1f, 1f, 1f, 0.18f);
            ol.effectDistance = new Vector2(1.2f, -1.2f);
            Button btn = go.AddComponent<Button>();

            TMP_Text txt = CreateText("Label", go.transform, $"<b>{label}</b>", 16, TextAlignmentOptions.Center,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            txt.color = Color.white;
            return btn;
        }
    }

    public class PreviewDragHandler : MonoBehaviour, IDragHandler, IBeginDragHandler, IEndDragHandler
    {
        public GunsmithWorkshopUI owner;

        public void OnBeginDrag(PointerEventData eventData)
        {
            if (owner != null) owner.SetDraggingPreview(true);
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (owner != null) owner.OnPreviewDrag(eventData.delta);
        }

        public void OnEndDrag(PointerEventData eventData)
        {
            if (owner != null) owner.SetDraggingPreview(false);
        }
    }

    public class AttachmentCardHover : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        public GunsmithWorkshopUI owner;
        public string attachmentId;

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (owner != null) owner.SetHoveredAttachment(attachmentId);
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            if (owner != null) owner.SetHoveredAttachment(null);
        }
    }
}
