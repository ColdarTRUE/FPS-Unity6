using System.Collections.Generic;
using UnityEngine;

namespace FPS.Systems
{
    /// <summary>
    /// Przełącza widoczność modułowych dodatków 3D (sub-obiektów Att_*) na instancji broni
    /// zgodnie z aktualnym stanem GunsmithProgression (zarówno w podglądzie 3D Rusznikarza,
    /// jak i w widoku FPP oraz na modelu TPP / cieniu na arenie).
    /// </summary>
    public class WeaponAttachmentVisuals : MonoBehaviour
    {
        public GunsmithWeaponId weaponId = GunsmithWeaponId.Bat;

        private Transform _muzzlePoint;
        private Vector3 _baseMuzzleLocalPos;
        private bool _muzzleCached;

        public void ApplyFromProgression(string previewOverrideAttachmentId = null)
        {
            HashSet<string> activeIds = GunsmithProgression.GetEquippedIdsForWeapon(weaponId, previewOverrideAttachmentId);
            ApplyActiveAttachmentIds(activeIds);
        }

        public void ApplyActiveAttachmentIds(HashSet<string> activeIds)
        {
            bool hasExtendedMuzzle = false;

            // Dodatki rozszerzone (+2 na zakładkę): tworzymy brakujące obiekty Att_<id> z siatek low-poly przy pierwszym użyciu
            if (activeIds != null)
            {
                foreach (string id in activeIds)
                    AttachmentProceduralVisuals.EnsureVisual(transform, id);
            }

            foreach (Transform t in GetComponentsInChildren<Transform>(true))
            {
                if (t.name == "MuzzlePoint" && !_muzzleCached)
                {
                    _muzzlePoint = t;
                    _baseMuzzleLocalPos = t.localPosition;
                    _muzzleCached = true;
                }

                if (!t.name.StartsWith("Att_"))
                    continue;

                string attId = t.name.Substring(4);
                bool shouldEnable = activeIds != null && activeIds.Contains(attId);
                t.gameObject.SetActive(shouldEnable);

                if (shouldEnable && (attId.Contains("suppressor") || attId.Contains("comp") || attId.Contains("brake") || attId.Contains("choke") || attId.Contains("breacher") || attId.Contains("longbarrel")))
                    hasExtendedMuzzle = true;
            }

            // Przesuwamy MuzzlePoint na koniec tłumika / kompensatora / hamulca wylotowego
            if (_muzzlePoint != null)
            {
                _muzzlePoint.localPosition = hasExtendedMuzzle
                    ? _baseMuzzleLocalPos + new Vector3(0f, 0f, 0.14f)
                    : _baseMuzzleLocalPos;
            }
        }
    }
}
