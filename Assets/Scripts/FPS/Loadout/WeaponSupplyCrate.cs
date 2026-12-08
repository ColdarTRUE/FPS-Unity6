using System;
using UnityEngine;

namespace FPS.Systems
{
    /// <summary>
    /// Skrzynka z bronią pojawiająca się na środku areny podczas 30-sekundowej przerwy przed 5. falą.
    /// Po otwarciu (E) losuje 50/50 Pistolet (slot 2) lub Karabin (slot 1), odblokowuje broń i dodaje zapas amunicji.
    /// </summary>
    [RequireComponent(typeof(Collider))]
    public class WeaponSupplyCrate : MonoBehaviour
    {
        [Header("Amunicja startowa po otwarciu skrzynki")]
        [SerializeField] private int pistolStarterAmmo = 21;
        [SerializeField] private int rifleStarterAmmo = 60;

        [Header("Opcjonalny dźwięk otwarcia")]
        public AudioClip openClip;

        private bool _isOpened;

        public string GetPromptText()
        {
            return _isOpened ? string.Empty : "[E] Otwórz skrzynię z bronią";
        }

        public string OpenCrate(WeaponHotbarController hotbar, AmmoPool ammoPool)
        {
            if (_isOpened || hotbar == null)
                return string.Empty;

            _isOpened = true;

            int rifleSlot = (int)HotbarSlotType.PrimaryWeapon;
            int pistolSlot = (int)HotbarSlotType.SecondaryWeapon;

            bool rifleUnlocked = hotbar.IsSlotUnlocked(rifleSlot);
            bool pistolUnlocked = hotbar.IsSlotUnlocked(pistolSlot);

            int chosenSlot;
            if (!rifleUnlocked && !pistolUnlocked)
            {
                // 50/50 między Pistoletem a Karabinem
                chosenSlot = UnityEngine.Random.value < 0.5f ? pistolSlot : rifleSlot;
            }
            else if (!pistolUnlocked)
            {
                chosenSlot = pistolSlot;
            }
            else if (!rifleUnlocked)
            {
                chosenSlot = rifleSlot;
            }
            else
            {
                chosenSlot = UnityEngine.Random.value < 0.5f ? pistolSlot : rifleSlot;
            }

            hotbar.UnlockSlot(chosenSlot, equipImmediately: true);

            string weaponName = chosenSlot == rifleSlot ? "KARABIN" : "PISTOLET";
            if (ammoPool != null)
            {
                if (chosenSlot == rifleSlot)
                    ammoPool.AddAmmo(AmmoType.Rifle, rifleStarterAmmo);
                else
                    ammoPool.AddAmmo(AmmoType.Pistol, pistolStarterAmmo);
            }

            // Drop apteczki razem z bronią palną (zawsze 1 + szansa na dodatkową z Drzewka Umiejętności)
            PlayerMedkitController medkitCtrl = hotbar.GetComponent<PlayerMedkitController>();
            if (medkitCtrl == null)
                medkitCtrl = FindAnyObjectByType<PlayerMedkitController>();

            int medkitsToDrop = 1;
            float bonusChance = PlayerProgression.GetMedkitBonusDropChance();
            if (bonusChance > 0f && UnityEngine.Random.value < bonusChance)
                medkitsToDrop++;

            int addedMedkits = medkitCtrl != null ? medkitCtrl.AddMedkits(medkitsToDrop) : 0;

            if (openClip != null)
            {
                AudioSource.PlayClipAtPoint(openClip, transform.position, 0.9f);
            }

            Destroy(gameObject);

            if (addedMedkits > 0)
                return $"ZDOBYTO BROŃ: {weaponName} + APTECZKA x{addedMedkits}! ([5] lub [H] aby użyć)";
            return $"ZDOBYTO BROŃ: {weaponName}! (Limit apteczek pełny)";
        }
    }
}
