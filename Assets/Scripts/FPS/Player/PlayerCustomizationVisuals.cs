using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;

namespace FPS.Systems
{
    /// <summary>
    /// Buduje i nakłada ściśle przylegające elementy 3D customizacji (Czapki, Tułów, Spodnie, Buty)
    /// na kości modelu gracza (Head, Torso, Pelvis, LeftLeg, RightLeg) z użyciem materiałów URP/Lit.
    /// Działa identycznie w podglądzie 3D w MainMenu oraz na arenie SampleScene (TPS, FPP i cień).
    /// </summary>
    public class PlayerCustomizationVisuals : MonoBehaviour
    {
        private const string CustomPrefix = "CustomVisual_";

        private Transform _head;
        private Transform _torso;
        private Transform _pelvis;
        private Transform _leftLeg;
        private Transform _rightLeg;
        private Transform _leftArm;
        private Transform _rightArm;
        private readonly List<GameObject> _spawnedParts = new List<GameObject>();

        private void Awake()
        {
            CacheBones();
        }

        private void OnEnable()
        {
            CharacterCustomizationProgression.OnCustomizationChanged += ApplyFromProgression;
        }

        private void OnDisable()
        {
            CharacterCustomizationProgression.OnCustomizationChanged -= ApplyFromProgression;
        }

        private void CacheBones()
        {
            foreach (Transform t in GetComponentsInChildren<Transform>(true))
            {
                switch (t.name)
                {
                    case "Head":     _head = t; break;
                    case "Torso":    _torso = t; break;
                    case "Pelvis":   _pelvis = t; break;
                    case "LeftLeg":  _leftLeg = t; break;
                    case "RightLeg": _rightLeg = t; break;
                    case "LeftArm":  _leftArm = t; break;
                    case "RightArm": _rightArm = t; break;
                }
            }
        }

        public void ApplyFromProgression()
        {
            if (_head == null || _torso == null)
                CacheBones();

            ClearSpawned();

            string hatId = CharacterCustomizationProgression.GetEquippedId(CustomizationSlot.Hat);
            string torsoId = CharacterCustomizationProgression.GetEquippedId(CustomizationSlot.Torso);
            string pantsId = CharacterCustomizationProgression.GetEquippedId(CustomizationSlot.Pants);
            string bootsId = CharacterCustomizationProgression.GetEquippedId(CustomizationSlot.Boots);
            string glovesId = CharacterCustomizationProgression.GetEquippedId(CustomizationSlot.Gloves);

            BuildHat(hatId);
            BuildTorso(torsoId);
            BuildPants(pantsId);
            BuildBoots(bootsId);
            BuildGloves(glovesId);

            // Synchronizujemy tryb cieni FPP/TPS po przebudowie dodatków
            PlayerThirdPersonAnimator tpp = GetComponent<PlayerThirdPersonAnimator>();
            if (tpp != null)
                tpp.SetLocalShadowOnly(tpp.isLocalFirstPersonShadowOnly);
        }

        private void ClearSpawned()
        {
            for (int i = 0; i < _spawnedParts.Count; i++)
            {
                if (_spawnedParts[i] != null)
                    Destroy(_spawnedParts[i]);
            }
            _spawnedParts.Clear();
        }

        private void BuildHat(string hatId)
        {
            if (_head == null || hatId == "hat_default")
                return;

            if (hatId == "hat_cap")
            {
                Material capOlive = MakeUrpMat(new Color(0.22f, 0.28f, 0.19f, 1f), 0.75f);
                Material capTrim = MakeUrpMat(new Color(0.14f, 0.16f, 0.14f, 1f), 0.65f);
                // Czasza czapki ściśle osadzona na górze głowy (Head top ~ y=0.35)
                AddPart(_head, "CapDome", new Vector3(0f, 0.305f, 0.035f), new Vector3(0.245f, 0.125f, 0.285f), Vector3.zero, capOlive);
                AddPart(_head, "CapBand", new Vector3(0f, 0.255f, 0.035f), new Vector3(0.252f, 0.032f, 0.292f), Vector3.zero, capTrim);
                // Daszek skierowany w +Z
                AddPart(_head, "CapVisor", new Vector3(0f, 0.248f, 0.205f), new Vector3(0.230f, 0.020f, 0.140f), new Vector3(9f, 0f, 0f), capTrim);
            }
            else if (hatId == "hat_helmet")
            {
                Material steel = MakeUrpMat(new Color(0.20f, 0.24f, 0.28f, 1f), 0.38f, 0.65f);
                Material rail = MakeUrpMat(new Color(0.11f, 0.12f, 0.14f, 1f), 0.45f, 0.75f);
                Material goggle = MakeUrpMat(new Color(0.18f, 0.68f, 0.92f, 1f), 0.20f, 0.35f);
                // Hełm bojowy ściśle obejmujący głowę
                AddPart(_head, "HelmetTop", new Vector3(0f, 0.315f, 0.03f), new Vector3(0.275f, 0.155f, 0.335f), Vector3.zero, steel);
                AddPart(_head, "HelmetRim", new Vector3(0f, 0.235f, 0.015f), new Vector3(0.285f, 0.055f, 0.345f), Vector3.zero, rail);
                // Taktyczne gogle spoczywające na czole hełmu
                AddPart(_head, "HelmetGoggles", new Vector3(0f, 0.275f, 0.195f), new Vector3(0.215f, 0.068f, 0.040f), Vector3.zero, goggle);
            }
        }

        private void BuildTorso(string torsoId)
        {
            if (_torso == null || torsoId == "torso_default")
                return;

            if (torsoId == "torso_vest")
            {
                Material vestMat = MakeUrpMat(new Color(0.24f, 0.29f, 0.20f, 1f), 0.72f);
                Material pouchMat = MakeUrpMat(new Color(0.16f, 0.18f, 0.15f, 1f), 0.65f);
                // Kamizelka taktyczna ściśle przylegająca do klatki (Torso center=(0,0.27,-0.05), size=(0.45,0.53,0.37))
                AddPart(_torso, "VestCore", new Vector3(0f, 0.26f, -0.02f), new Vector3(0.475f, 0.42f, 0.355f), Vector3.zero, vestMat);
                // 3 ładownice z przodu klatki (+Z)
                AddPart(_torso, "PouchL", new Vector3(-0.12f, 0.18f, 0.165f), new Vector3(0.095f, 0.14f, 0.055f), Vector3.zero, pouchMat);
                AddPart(_torso, "PouchC", new Vector3(0.00f, 0.18f, 0.165f), new Vector3(0.095f, 0.14f, 0.055f), Vector3.zero, pouchMat);
                AddPart(_torso, "PouchR", new Vector3(0.12f, 0.18f, 0.165f), new Vector3(0.095f, 0.14f, 0.055f), Vector3.zero, pouchMat);
                // Szelki naramienne
                AddPart(_torso, "StrapL", new Vector3(-0.14f, 0.48f, -0.02f), new Vector3(0.075f, 0.065f, 0.24f), Vector3.zero, pouchMat);
                AddPart(_torso, "StrapR", new Vector3(0.14f, 0.48f, -0.02f), new Vector3(0.075f, 0.065f, 0.24f), Vector3.zero, pouchMat);
            }
            else if (torsoId == "torso_armor")
            {
                Material plateMat = MakeUrpMat(new Color(0.19f, 0.22f, 0.27f, 1f), 0.34f, 0.80f);
                Material trimMat = MakeUrpMat(new Color(0.86f, 0.62f, 0.20f, 1f), 0.30f, 0.85f);
                // Ciężki pancerz płytowy przylegający do tułowia
                AddPart(_torso, "ArmorChest", new Vector3(0f, 0.28f, -0.01f), new Vector3(0.495f, 0.44f, 0.375f), Vector3.zero, plateMat);
                AddPart(_torso, "ArmorTrim", new Vector3(0f, 0.36f, 0.182f), new Vector3(0.32f, 0.045f, 0.022f), Vector3.zero, trimMat);
                // Naramienniki ochronne
                AddPart(_torso, "PauldronL", new Vector3(-0.275f, 0.43f, -0.01f), new Vector3(0.12f, 0.14f, 0.24f), new Vector3(0f, 0f, 14f), plateMat);
                AddPart(_torso, "PauldronR", new Vector3(0.275f, 0.43f, -0.01f), new Vector3(0.12f, 0.14f, 0.24f), new Vector3(0f, 0f, -14f), plateMat);
            }
            else if (torsoId == "torso_premium_hoodie")
            {
                // Biała bluza z kapturem (Bluza Premium) — URP Lit, matowa bawełna (Smoothness ~0.22)
                Material hoodieWhite = MakeUrpMat(new Color(0.95f, 0.96f, 0.97f, 1f), 0.78f, 0f);
                Material hoodieTrim = MakeUrpMat(new Color(0.84f, 0.86f, 0.89f, 1f), 0.82f, 0f);
                Material boxLogoRed = MakeUrpMat(new Color(0.88f, 0.08f, 0.12f, 1f), 0.65f, 0f);

                // Fazowany korpus białej bluzy + ściągacz + kieszeń kangurka + złożony kaptur + sznurki
                AddChamferedPart(_torso, "PremiumHoodieCore", new Vector3(0f, 0.265f, -0.015f), new Vector3(0.478f, 0.515f, 0.365f), Vector3.zero, hoodieWhite);
                AddChamferedPart(_torso, "PremiumHoodieHem", new Vector3(0f, 0.022f, -0.015f), new Vector3(0.468f, 0.068f, 0.355f), Vector3.zero, hoodieTrim);
                AddChamferedPart(_torso, "PremiumHoodiePocket", new Vector3(0f, 0.135f, 0.172f), new Vector3(0.295f, 0.145f, 0.036f), Vector3.zero, hoodieTrim);
                AddChamferedPart(_torso, "PremiumHoodieCollar", new Vector3(0f, 0.515f, -0.055f), new Vector3(0.320f, 0.115f, 0.245f), new Vector3(-12f, 0f, 0f), hoodieWhite);
                AddChamferedPart(_torso, "PremiumHoodieCordL", new Vector3(-0.048f, 0.435f, 0.172f), new Vector3(0.014f, 0.115f, 0.014f), Vector3.zero, hoodieTrim);
                AddChamferedPart(_torso, "PremiumHoodieCordR", new Vector3(0.048f, 0.435f, 0.172f), new Vector3(0.014f, 0.115f, 0.014f), Vector3.zero, hoodieTrim);

                // Białe rękawy bluzy na obu ramionach
                foreach (Transform arm in new[] { _leftArm, _rightArm })
                {
                    if (arm == null) continue;
                    AddChamferedPart(arm, "PremiumHoodieSleeve", new Vector3(0f, -0.21f, 0.005f), new Vector3(0.148f, 0.46f, 0.148f), Vector3.zero, hoodieWhite);
                    AddChamferedPart(arm, "PremiumHoodieCuff", new Vector3(0f, -0.445f, 0.005f), new Vector3(0.142f, 0.055f, 0.142f), Vector3.zero, hoodieTrim);
                }

                // Charakterystyczny czerwony prostokąt (box logo) na klatce piersiowej (+Z) z białym pochyłym napisem "Super"
                GameObject boxLogo = AddChamferedPart(_torso, "PremiumBoxLogo", new Vector3(0f, 0.345f, 0.180f), new Vector3(0.245f, 0.088f, 0.016f), Vector3.zero, boxLogoRed);
                if (boxLogo != null)
                {
                    GameObject txtGo = new GameObject(CustomPrefix + "SuperLogoText");
                    txtGo.layer = _torso.gameObject.layer;
                    txtGo.transform.SetParent(boxLogo.transform, false);
                    // TextMeshPro domyślnie skierowany w -Z -> obrót 180° wokół Y ustawia napis przodem do +Z
                    txtGo.transform.localPosition = new Vector3(0f, 0f, 0.56f);
                    txtGo.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
                    // Kompensacja skali rodzica, by litery zachowały proporcje 1:1
                    txtGo.transform.localScale = new Vector3(1f / 0.245f, 1f / 0.088f, 1f / 0.016f);

                    TextMeshPro tmp = txtGo.AddComponent<TextMeshPro>();
                    tmp.text = "Super";
                    tmp.fontStyle = FontStyles.Bold | FontStyles.Italic;
                    tmp.fontSize = 0.62f;
                    tmp.alignment = TextAlignmentOptions.Center;
                    tmp.color = Color.white;
                    tmp.textWrappingMode = TextWrappingModes.NoWrap;
                    tmp.rectTransform.sizeDelta = new Vector2(0.24f, 0.086f);
                    MeshRenderer txtMr = txtGo.GetComponent<MeshRenderer>();
                    if (txtMr != null)
                    {
                        txtMr.shadowCastingMode = ShadowCastingMode.Off;
                        txtMr.receiveShadows = false;
                    }
                    _spawnedParts.Add(txtGo);
                }
            }
        }

        private void BuildPants(string pantsId)
        {
            if (pantsId == "pants_default")
                return;

            if (pantsId == "pants_cargo")
            {
                Material cargoMat = MakeUrpMat(new Color(0.34f, 0.31f, 0.21f, 1f), 0.78f);
                Material beltMat = MakeUrpMat(new Color(0.16f, 0.14f, 0.12f, 1f), 0.60f);
                if (_pelvis != null)
                {
                    AddPart(_pelvis, "CargoBelt", new Vector3(0f, 0.04f, 0f), new Vector3(0.435f, 0.075f, 0.275f), Vector3.zero, beltMat);
                }
                if (_leftLeg != null)
                {
                    AddPart(_leftLeg, "CargoThighL", new Vector3(0f, -0.22f, 0.01f), new Vector3(0.175f, 0.34f, 0.195f), Vector3.zero, cargoMat);
                    AddPart(_leftLeg, "CargoPocketL", new Vector3(-0.095f, -0.24f, 0.01f), new Vector3(0.042f, 0.16f, 0.135f), Vector3.zero, beltMat);
                }
                if (_rightLeg != null)
                {
                    AddPart(_rightLeg, "CargoThighR", new Vector3(0f, -0.22f, 0.01f), new Vector3(0.175f, 0.34f, 0.195f), Vector3.zero, cargoMat);
                    AddPart(_rightLeg, "CargoPocketR", new Vector3(0.095f, -0.24f, 0.01f), new Vector3(0.042f, 0.16f, 0.135f), Vector3.zero, beltMat);
                }
            }
            else if (pantsId == "pants_runner")
            {
                Material darkMat = MakeUrpMat(new Color(0.12f, 0.15f, 0.22f, 1f), 0.62f);
                Material stripeMat = MakeUrpMat(new Color(0.20f, 0.80f, 0.96f, 1f), 0.35f);
                if (_pelvis != null)
                    AddPart(_pelvis, "RunnerWaist", new Vector3(0f, 0.02f, 0f), new Vector3(0.425f, 0.12f, 0.265f), Vector3.zero, darkMat);
                if (_leftLeg != null)
                {
                    AddPart(_leftLeg, "RunnerLegL", new Vector3(0f, -0.34f, 0.01f), new Vector3(0.168f, 0.60f, 0.185f), Vector3.zero, darkMat);
                    AddPart(_leftLeg, "RunnerStripeL", new Vector3(-0.088f, -0.34f, 0.01f), new Vector3(0.016f, 0.56f, 0.048f), Vector3.zero, stripeMat);
                }
                if (_rightLeg != null)
                {
                    AddPart(_rightLeg, "RunnerLegR", new Vector3(0f, -0.34f, 0.01f), new Vector3(0.168f, 0.60f, 0.185f), Vector3.zero, darkMat);
                    AddPart(_rightLeg, "RunnerStripeR", new Vector3(0.088f, -0.34f, 0.01f), new Vector3(0.016f, 0.56f, 0.048f), Vector3.zero, stripeMat);
                }
            }
            else if (pantsId == "pants_premium")
            {
                // Spodnie Premium: białe joggery streetwear spójne z Bluzą Premium + czerwone lampasy i naszywka box-logo
                Material joggerWhite = MakeUrpMat(new Color(0.95f, 0.96f, 0.97f, 1f), 0.78f, 0f);
                Material joggerTrim = MakeUrpMat(new Color(0.84f, 0.86f, 0.89f, 1f), 0.82f, 0f);
                Material boxRed = MakeUrpMat(new Color(0.88f, 0.08f, 0.12f, 1f), 0.65f, 0f);

                if (_pelvis != null)
                {
                    AddChamferedPart(_pelvis, "PremiumWaist", new Vector3(0f, 0.02f, 0f), new Vector3(0.435f, 0.14f, 0.275f), Vector3.zero, joggerWhite);
                    AddChamferedPart(_pelvis, "PremiumWaistBand", new Vector3(0f, 0.07f, 0f), new Vector3(0.440f, 0.045f, 0.280f), Vector3.zero, joggerTrim);
                }
                if (_leftLeg != null)
                {
                    AddChamferedPart(_leftLeg, "PremiumLegL", new Vector3(0f, -0.33f, 0.01f), new Vector3(0.174f, 0.61f, 0.192f), Vector3.zero, joggerWhite);
                    AddChamferedPart(_leftLeg, "PremiumCuffL", new Vector3(0f, -0.63f, 0.01f), new Vector3(0.162f, 0.065f, 0.178f), Vector3.zero, joggerTrim);
                    AddChamferedPart(_leftLeg, "PremiumStripeL", new Vector3(-0.090f, -0.33f, 0.01f), new Vector3(0.016f, 0.56f, 0.042f), Vector3.zero, boxRed);
                    // Mała czerwona naszywka box-logo na lewym udzie (+Z)
                    AddChamferedPart(_leftLeg, "PremiumThighPatch", new Vector3(0f, -0.22f, 0.106f), new Vector3(0.095f, 0.036f, 0.012f), Vector3.zero, boxRed);
                }
                if (_rightLeg != null)
                {
                    AddChamferedPart(_rightLeg, "PremiumLegR", new Vector3(0f, -0.33f, 0.01f), new Vector3(0.174f, 0.61f, 0.192f), Vector3.zero, joggerWhite);
                    AddChamferedPart(_rightLeg, "PremiumCuffR", new Vector3(0f, -0.63f, 0.01f), new Vector3(0.162f, 0.065f, 0.178f), Vector3.zero, joggerTrim);
                    AddChamferedPart(_rightLeg, "PremiumStripeR", new Vector3(0.090f, -0.33f, 0.01f), new Vector3(0.016f, 0.56f, 0.042f), Vector3.zero, boxRed);
                }
            }
        }

        private void BuildBoots(string bootsId)
        {
            if (bootsId == "boots_default")
                return;

            if (bootsId == "boots_tactical")
            {
                Material bootBlack = MakeUrpMat(new Color(0.11f, 0.11f, 0.13f, 1f), 0.52f, 0.25f);
                Material buckle = MakeUrpMat(new Color(0.55f, 0.58f, 0.62f, 1f), 0.32f, 0.80f);
                foreach (Transform leg in new[] { _leftLeg, _rightLeg })
                {
                    if (leg == null) continue;
                    // Cholewka i wzmocniona podeszwa na dole nogi (y = -0.68 .. -0.88)
                    AddPart(leg, "TacBootCuff", new Vector3(0f, -0.72f, 0.015f), new Vector3(0.178f, 0.22f, 0.195f), Vector3.zero, bootBlack);
                    AddPart(leg, "TacBootFoot", new Vector3(0f, -0.835f, 0.055f), new Vector3(0.182f, 0.115f, 0.295f), Vector3.zero, bootBlack);
                    AddPart(leg, "TacBootStrap", new Vector3(0f, -0.66f, 0.02f), new Vector3(0.186f, 0.028f, 0.205f), Vector3.zero, buckle);
                }
            }
            else if (bootsId == "boots_spring")
            {
                Material frameMat = MakeUrpMat(new Color(0.22f, 0.24f, 0.28f, 1f), 0.36f, 0.72f);
                Material springAccent = MakeUrpMat(new Color(0.98f, 0.52f, 0.12f, 1f), 0.28f, 0.45f);
                foreach (Transform leg in new[] { _leftLeg, _rightLeg })
                {
                    if (leg == null) continue;
                    AddPart(leg, "SpringBootCuff", new Vector3(0f, -0.71f, 0.015f), new Vector3(0.175f, 0.20f, 0.195f), Vector3.zero, frameMat);
                    AddPart(leg, "SpringBootFoot", new Vector3(0f, -0.83f, 0.055f), new Vector3(0.180f, 0.105f, 0.290f), Vector3.zero, frameMat);
                    // Pomarańczowy amortyzator sprężynowy przy pięcie i podeszwie
                    AddPart(leg, "SpringCoilBack", new Vector3(0f, -0.77f, -0.095f), new Vector3(0.115f, 0.14f, 0.055f), Vector3.zero, springAccent);
                    AddPart(leg, "SpringSole", new Vector3(0f, -0.872f, 0.055f), new Vector3(0.186f, 0.032f, 0.296f), Vector3.zero, springAccent);
                }
            }
            else if (bootsId == "boots_premium")
            {
                // Buty Premium: białe sneakersy high-top z czerwoną podeszwą, językiem i akcentem pięty
                Material sneakerWhite = MakeUrpMat(new Color(0.96f, 0.97f, 0.98f, 1f), 0.70f, 0f);
                Material sneakerGrey = MakeUrpMat(new Color(0.84f, 0.86f, 0.89f, 1f), 0.75f, 0f);
                Material boxRed = MakeUrpMat(new Color(0.88f, 0.08f, 0.12f, 1f), 0.58f, 0f);

                foreach (Transform leg in new[] { _leftLeg, _rightLeg })
                {
                    if (leg == null) continue;
                    AddChamferedPart(leg, "PremiumSneakerCollar", new Vector3(0f, -0.71f, 0.015f), new Vector3(0.178f, 0.195f, 0.196f), Vector3.zero, sneakerWhite);
                    AddChamferedPart(leg, "PremiumSneakerUpper", new Vector3(0f, -0.825f, 0.055f), new Vector3(0.184f, 0.112f, 0.298f), Vector3.zero, sneakerWhite);
                    AddChamferedPart(leg, "PremiumSneakerToeCap", new Vector3(0f, -0.835f, 0.175f), new Vector3(0.176f, 0.082f, 0.072f), Vector3.zero, sneakerGrey);
                    AddChamferedPart(leg, "PremiumSneakerSole", new Vector3(0f, -0.878f, 0.055f), new Vector3(0.190f, 0.036f, 0.306f), Vector3.zero, boxRed);
                    AddChamferedPart(leg, "PremiumSneakerTongue", new Vector3(0f, -0.715f, 0.116f), new Vector3(0.105f, 0.145f, 0.026f), new Vector3(-10f, 0f, 0f), boxRed);
                    AddChamferedPart(leg, "PremiumSneakerHeelTab", new Vector3(0f, -0.745f, -0.090f), new Vector3(0.112f, 0.105f, 0.026f), Vector3.zero, boxRed);
                }
            }
        }

        private void BuildGloves(string glovesId)
        {
            if (glovesId == "gloves_default")
                return;

            if (glovesId == "gloves_tactical")
            {
                Material kevlar = MakeUrpMat(new Color(0.18f, 0.22f, 0.16f, 1f), 0.65f, 0.15f);
                Material strap = MakeUrpMat(new Color(0.11f, 0.12f, 0.13f, 1f), 0.50f, 0.45f);
                foreach (Transform arm in new[] { _leftArm, _rightArm })
                {
                    if (arm == null) continue;
                    // Rękawica taktyczna ściśle obejmująca dłoń i nadgarstek (koniec ramienia y ~ -0.52..-0.68)
                    AddPart(arm, "TacGloveHand", new Vector3(0f, -0.58f, 0.01f), new Vector3(0.132f, 0.17f, 0.132f), Vector3.zero, kevlar);
                    AddPart(arm, "TacGloveCuff", new Vector3(0f, -0.47f, 0.01f), new Vector3(0.138f, 0.055f, 0.138f), Vector3.zero, strap);
                }
            }
            else if (glovesId == "gloves_reinforced")
            {
                Material steelGlove = MakeUrpMat(new Color(0.16f, 0.18f, 0.23f, 1f), 0.34f, 0.80f);
                Material knuckleGold = MakeUrpMat(new Color(0.92f, 0.66f, 0.18f, 1f), 0.26f, 0.88f);
                foreach (Transform arm in new[] { _leftArm, _rightArm })
                {
                    if (arm == null) continue;
                    AddPart(arm, "CombatGloveHand", new Vector3(0f, -0.58f, 0.01f), new Vector3(0.136f, 0.18f, 0.136f), Vector3.zero, steelGlove);
                    AddPart(arm, "CombatKnuckles", new Vector3(0f, -0.60f, 0.072f), new Vector3(0.126f, 0.055f, 0.025f), Vector3.zero, knuckleGold);
                    AddPart(arm, "CombatWristGuard", new Vector3(0f, -0.46f, 0.01f), new Vector3(0.142f, 0.068f, 0.142f), Vector3.zero, steelGlove);
                }
            }
        }

        /// <summary>
        /// Nakłada wybrane rękawiczki bezpośrednio na dłoń/przedramię FPP (broń, pałka, katana) — zero lewitacji i zero podwójnych cieni.
        /// </summary>
        public static void ApplyGlovesToFppArm(GameObject fppArmRoot)
        {
            if (fppArmRoot == null)
                return;

            string glovesId = CharacterCustomizationProgression.GetEquippedId(CustomizationSlot.Gloves);
            if (glovesId == "gloves_default")
                return;

            bool isReinforced = glovesId == "gloves_reinforced";
            Color gloveMainCol = isReinforced ? new Color(0.16f, 0.18f, 0.23f, 1f) : new Color(0.20f, 0.25f, 0.18f, 1f);
            Color gloveTrimCol = isReinforced ? new Color(0.92f, 0.66f, 0.18f, 1f) : new Color(0.11f, 0.12f, 0.13f, 1f);

            Material mainMat = MakeUrpMat(gloveMainCol, isReinforced ? 0.34f : 0.65f, isReinforced ? 0.78f : 0.15f);
            Material trimMat = MakeUrpMat(gloveTrimCol, isReinforced ? 0.26f : 0.50f, isReinforced ? 0.85f : 0.45f);

            foreach (Renderer r in fppArmRoot.GetComponentsInChildren<Renderer>(true))
            {
                if (r == null || r.sharedMaterials == null) continue;
                Material[] mats = r.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < mats.Length; i++)
                {
                    if (mats[i] == null) continue;
                    string n = mats[i].name;
                    if (n.Contains("PlayerSkin"))
                    {
                        mats[i] = mainMat;
                        changed = true;
                    }
                    else if (n.Contains("PlayerGear"))
                    {
                        mats[i] = trimMat;
                        changed = true;
                    }
                }
                if (changed)
                    r.materials = mats;
            }
        }

        /// <summary>
        /// Zwraca kolor dłoni FPP dla proceduralnej ręki podczas bandażowania (apteczka).
        /// </summary>
        public static Color GetFppHandGloveColor()
        {
            string glovesId = CharacterCustomizationProgression.GetEquippedId(CustomizationSlot.Gloves);
            if (glovesId == "gloves_tactical") return new Color(0.20f, 0.25f, 0.18f, 1f);
            if (glovesId == "gloves_reinforced") return new Color(0.16f, 0.18f, 0.23f, 1f);
            return new Color(0.84f, 0.68f, 0.56f, 1f);
        }

        private static Mesh s_chamferedLowPolyMesh;

        private static Mesh GetChamferedLowPolyMesh()
        {
            if (s_chamferedLowPolyMesh != null)
                return s_chamferedLowPolyMesh;

            // Dedykowana, płasko cieniowana siatka low-poly z fazowanymi krawędziami (bez surowego Cube)
            var verts = new List<Vector3>();
            var tris = new List<int>();
            void AddTri(Vector3 a, Vector3 b, Vector3 c)
            {
                int i = verts.Count;
                verts.Add(a); verts.Add(b); verts.Add(c);
                tris.Add(i); tris.Add(i + 1); tris.Add(i + 2);
            }
            void AddQuad(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
            {
                AddTri(a, b, c); AddTri(a, c, d);
            }

            Vector2[] oct = {
                new Vector2(-0.42f,  0.50f), new Vector2( 0.42f,  0.50f),
                new Vector2( 0.50f,  0.42f), new Vector2( 0.50f, -0.42f),
                new Vector2( 0.42f, -0.50f), new Vector2(-0.42f, -0.50f),
                new Vector2(-0.50f, -0.42f), new Vector2(-0.50f,  0.42f)
            };

            float[] yLevels = { -0.50f, -0.43f, 0.43f, 0.50f };
            float[] yScales = { 0.88f, 1.00f, 1.00f, 0.88f };
            Vector3[][] rings = new Vector3[4][];
            for (int r = 0; r < 4; r++)
            {
                rings[r] = new Vector3[8];
                for (int p = 0; p < 8; p++)
                    rings[r][p] = new Vector3(oct[p].x * yScales[r], yLevels[r], oct[p].y * yScales[r]);
            }

            // Poprawna kolejność wierzchołków (zewnętrzne normale w lewoskrętnym układzie Unity!)
            for (int r = 0; r < 3; r++)
            {
                for (int p = 0; p < 8; p++)
                {
                    int pn = (p + 1) % 8;
                    AddQuad(rings[r][p], rings[r][pn], rings[r + 1][pn], rings[r + 1][p]);
                }
            }

            Vector3 bot = new Vector3(0f, -0.50f, 0f);
            Vector3 top = new Vector3(0f, 0.50f, 0f);
            for (int p = 0; p < 8; p++)
            {
                int pn = (p + 1) % 8;
                AddTri(bot, rings[0][pn], rings[0][p]);
                AddTri(top, rings[3][p], rings[3][pn]);
            }

            var uvs = new Vector2[verts.Count];
            for (int i = 0; i < verts.Count; i++)
                uvs[i] = new Vector2(verts[i].x + 0.5f, verts[i].y + 0.5f);

            Mesh m = new Mesh { name = "LowPolyChamferedPart" };
            m.SetVertices(verts);
            m.SetTriangles(tris, 0);
            m.SetUVs(0, uvs);
            m.RecalculateNormals();
            m.RecalculateBounds();
            s_chamferedLowPolyMesh = m;
            return m;
        }

        private GameObject AddChamferedPart(Transform parent, string partName, Vector3 localPos, Vector3 localScale, Vector3 localEuler, Material mat)
        {
            GameObject go = new GameObject(CustomPrefix + partName);
            go.layer = parent.gameObject.layer;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.Euler(localEuler);
            go.transform.localScale = localScale;

            MeshFilter mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = GetChamferedLowPolyMesh();

            MeshRenderer mr = go.AddComponent<MeshRenderer>();
            if (mat != null) mr.sharedMaterial = mat;

            _spawnedParts.Add(go);
            return go;
        }

        private void AddPart(Transform parent, string partName, Vector3 localPos, Vector3 localScale, Vector3 localEuler, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = CustomPrefix + partName;
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.Euler(localEuler);
            go.transform.localScale = localScale;

            Renderer r = go.GetComponent<Renderer>();
            if (r != null && mat != null)
                r.sharedMaterial = mat;

            _spawnedParts.Add(go);
        }

        private static Material MakeUrpMat(Color color, float smoothnessOrRough = 0.5f, float metallic = 0f)
        {
            Shader sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Universal Render Pipeline/Simple Lit");
            Material mat = new Material(sh);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            else mat.color = color;
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", Mathf.Clamp01(1f - smoothnessOrRough));
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", Mathf.Clamp01(metallic));
            return mat;
        }
    }
}
