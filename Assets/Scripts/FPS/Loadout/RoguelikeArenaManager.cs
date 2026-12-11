using System.Collections.Generic;
using UnityEngine;

namespace FPS.Systems
{
    /// <summary>
    /// Menedżer trybu "Duża Arena / Roguelike Arena" (obecny wyłącznie w scenie RoguelikeArenaScene):
    /// - Wymusza start gracza wyłącznie z bazową Pałką (bez dodatków z Rusznikarza),
    /// - Wyłącza globalne dodatki Rusznikarza dla wszystkich broni w tym trybie,
    /// - Przechowuje wylosowane instancje broni (RoguelikeWeaponInstance) dla poszczególnych slotów hotbaru,
    /// - Współpracuje z WaveManager i WeaponSupplyCrate (skrzynia na środku areny od 2. fali wzwyż).
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public class RoguelikeArenaManager : MonoBehaviour
    {
        public static RoguelikeArenaManager Instance { get; private set; }
        public static bool IsRoguelikeMode => Instance != null;

        private readonly Dictionary<int, RoguelikeWeaponInstance> _equippedBySlot = new Dictionary<int, RoguelikeWeaponInstance>();

        private void Awake()
        {
            Instance = this;
        }

        private void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
        }

        public void SetEquippedInstance(int slotIndex, RoguelikeWeaponInstance instance)
        {
            if (instance == null)
                _equippedBySlot.Remove(slotIndex);
            else
                _equippedBySlot[slotIndex] = instance;
        }

        public RoguelikeWeaponInstance GetEquippedInstance(int slotIndex)
        {
            return _equippedBySlot.TryGetValue(slotIndex, out RoguelikeWeaponInstance inst) ? inst : null;
        }
    }
}
