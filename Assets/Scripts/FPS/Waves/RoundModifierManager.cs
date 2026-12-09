using System;
using System.Collections.Generic;
using UnityEngine;

namespace FPS.Systems.Waves
{
    public enum RoundModifierType
    {
        ArmoredVestsAndHelmets,
        HealingDeathNova,
        AdrenalineRush,
        SavageClaws
    }

    [Serializable]
    public class RoundModifierInfo
    {
        public RoundModifierType type;
        public string badgeTag;
        public string title;
        public string description;
        public Color accentColor;
    }

    /// <summary>
    /// Menedżer modyfikatorów rund/fal — aktywuje się od 5. fali wzwyż (roundNumber >= 5).
    /// W rundach 5–7 losuje 1 modyfikator, a od rundy 8+ może wylosować 2 modyfikatory jednocześnie.
    /// </summary>
    [DisallowMultipleComponent]
    public class RoundModifierManager : MonoBehaviour
    {
        public static RoundModifierManager Instance { get; private set; }

        public static event Action<IReadOnlyList<RoundModifierInfo>> OnModifiersActivated;
        public static event Action OnModifiersCleared;

        [Header("Harmonogram aktywacji")]
        [Tooltip("Minimalny numer fali, od której aktywują się modyfikatory rund (domyślnie 5).")]
        public int minRoundForModifiers = 5;
        [Tooltip("Od tej fali mogą wylosować się 2 modyfikatory jednocześnie.")]
        public int twoModifiersMinRound = 8;

        [Header("Parametry: Kamizelki i Hełmy")]
        [Range(0.15f, 1.2f)]
        [Tooltip("Rozmiar puli pancerza jako ułamek maks. HP zombie (0.35 = 35% max HP).")]
        public float armorPoolRatio = 0.35f;
        [Range(0.2f, 0.9f)]
        [Tooltip("Część obrażeń przejmowana przez kamizelkę/pancerz przed przebiciem do HP.")]
        public float armorAbsorption = 0.55f;

        [Header("Parametry: Lecznicza Eksplozja po śmierci")]
        [Min(1f)]
        public float healingNovaRadius = 5.0f;
        [Range(0.1f, 1f)]
        [Tooltip("Procent maks. HP przywracany pobliskim zombie po wybuchu leczącym (wyważone 22%).")]
        public float healingNovaPercent = 0.22f;
        [Range(1, 10)]
        [Tooltip("Maksymalna liczba zombie uleczonych pojedynczą eksplozją (zapobiega leczeniu całej hordy).")]
        public int healingNovaMaxTargets = 4;

        [Header("Parametry: Adrenalina / Dzikie Szpony")]
        [Range(1.05f, 1.6f)]
        public float adrenalineSpeedMultiplier = 1.18f;
        [Range(1.05f, 1.8f)]
        public float savageClawsDamageMultiplier = 1.20f;

        private readonly List<RoundModifierInfo> _activeModifiers = new List<RoundModifierInfo>();
        private readonly Dictionary<RoundModifierType, RoundModifierInfo> _catalog = new Dictionary<RoundModifierType, RoundModifierInfo>();

        public IReadOnlyList<RoundModifierInfo> ActiveModifiers => _activeModifiers;

        private void Awake()
        {
            Instance = this;
            BuildCatalog();
        }

        private void Start()
        {
            EnsureModifierUIOnCanvas();
        }

        private void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
        }

        private void BuildCatalog()
        {
            _catalog[RoundModifierType.ArmoredVestsAndHelmets] = new RoundModifierInfo
            {
                type = RoundModifierType.ArmoredVestsAndHelmets,
                badgeTag = "ARMOR",
                title = "PANCERZ I HEŁMY",
                description = "Zombie mają kamizelki i hełmy blokujące headshoty.",
                accentColor = new Color(0.32f, 0.68f, 1.0f, 1f)
            };
            _catalog[RoundModifierType.HealingDeathNova] = new RoundModifierInfo
            {
                type = RoundModifierType.HealingDeathNova,
                badgeTag = "HEAL",
                title = "LECZNICZA EKSPLOZJA",
                description = "Śmierć zombie uwalnia zieloną falę leczącą pobliskich wrogów.",
                accentColor = new Color(0.24f, 0.90f, 0.42f, 1f)
            };
            _catalog[RoundModifierType.AdrenalineRush] = new RoundModifierInfo
            {
                type = RoundModifierType.AdrenalineRush,
                badgeTag = "SPEED",
                title = "ADRENALINA",
                description = "Zombie poruszają się o +18% szybciej w tej rundzie.",
                accentColor = new Color(1.0f, 0.72f, 0.18f, 1f)
            };
            _catalog[RoundModifierType.SavageClaws] = new RoundModifierInfo
            {
                type = RoundModifierType.SavageClaws,
                badgeTag = "FURY",
                title = "DZIKIE SZPONY",
                description = "Ataki zombie zadają +20% więcej obrażeń w tej rundzie.",
                accentColor = new Color(0.95f, 0.28f, 0.28f, 1f)
            };
        }

        private void EnsureModifierUIOnCanvas()
        {
            if (FindAnyObjectByType<FPS.Systems.UI.RoundModifierUI>() != null)
                return;

            GameObject canvasObj = GameObject.Find("GameCanvas");
            if (canvasObj == null)
            {
                Canvas anyCanvas = FindAnyObjectByType<Canvas>();
                if (anyCanvas != null) canvasObj = anyCanvas.gameObject;
            }
            if (canvasObj != null)
                canvasObj.AddComponent<FPS.Systems.UI.RoundModifierUI>();
        }

        public void OnRoundStarted(int roundNumber)
        {
            EnsureModifierUIOnCanvas();
            _activeModifiers.Clear();

            if (roundNumber < minRoundForModifiers)
            {
                OnModifiersCleared?.Invoke();
                return;
            }

            List<RoundModifierType> pool = new List<RoundModifierType>
            {
                RoundModifierType.ArmoredVestsAndHelmets,
                RoundModifierType.HealingDeathNova,
                RoundModifierType.AdrenalineRush,
                RoundModifierType.SavageClaws
            };

            int desiredCount = (roundNumber >= twoModifiersMinRound && UnityEngine.Random.value < 0.65f) ? 2 : 1;
            for (int i = 0; i < desiredCount && pool.Count > 0; i++)
            {
                int idx = UnityEngine.Random.Range(0, pool.Count);
                RoundModifierType chosen = pool[idx];
                pool.RemoveAt(idx);
                if (_catalog.TryGetValue(chosen, out RoundModifierInfo info))
                    _activeModifiers.Add(info);
            }

            if (_activeModifiers.Count > 0)
                OnModifiersActivated?.Invoke(_activeModifiers);
            else
                OnModifiersCleared?.Invoke();
        }

        /// <summary>
        /// Pomocnicza metoda (m.in. do testów Play Mode) wymuszająca konkretne modyfikatory w bieżącej rundzie.
        /// </summary>
        public void ForceActivateModifiers(params RoundModifierType[] types)
        {
            EnsureModifierUIOnCanvas();
            _activeModifiers.Clear();
            if (types != null)
            {
                for (int i = 0; i < types.Length; i++)
                {
                    if (_catalog.TryGetValue(types[i], out RoundModifierInfo info) && !_activeModifiers.Contains(info))
                        _activeModifiers.Add(info);
                }
            }

            if (_activeModifiers.Count > 0)
                OnModifiersActivated?.Invoke(_activeModifiers);
            else
                OnModifiersCleared?.Invoke();
        }

        public void ClearModifiers()
        {
            _activeModifiers.Clear();
            OnModifiersCleared?.Invoke();
        }

        public static bool IsModifierActive(RoundModifierType type)
        {
            if (Instance == null) return false;
            for (int i = 0; i < Instance._activeModifiers.Count; i++)
            {
                if (Instance._activeModifiers[i].type == type)
                    return true;
            }
            return false;
        }

        public static float GetCurrentSpeedMultiplier()
        {
            return IsModifierActive(RoundModifierType.AdrenalineRush) && Instance != null
                ? Instance.adrenalineSpeedMultiplier
                : 1f;
        }

        public static float GetCurrentDamageMultiplier()
        {
            return IsModifierActive(RoundModifierType.SavageClaws) && Instance != null
                ? Instance.savageClawsDamageMultiplier
                : 1f;
        }
    }
}
