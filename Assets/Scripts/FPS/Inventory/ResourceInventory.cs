using System;
using System.Collections.Generic;
using UnityEngine;

namespace FPS.Systems
{
    [Serializable]
    public class InventorySlot
    {
        public ItemData item;
        public int amount;

        public bool IsEmpty => item == null || amount <= 0;

        public void Clear()
        {
            item = null;
            amount = 0;
        }
    }

    /// <summary>
    /// Ekwipunek na surowce i przedmioty użytkowe (osobny od broni na pasku 1–5).
    /// Posiada ograniczoną liczbę kieszeni/slotów widocznych w panelu TAB.
    /// </summary>
    public class ResourceInventory : MonoBehaviour
    {
        [Header("Pojemność ekwipunku (kieszenie na surowce)")]
        [Min(1)]
        [SerializeField] private int slotCount = 6;

        [Header("Parametry upuszczania na ziemię")]
        [SerializeField] private Transform dropOrigin;
        [SerializeField] private float dropForwardDistance = 1.2f;
        [SerializeField] private float dropThrowImpulse = 2.5f;

        private InventorySlot[] _slots;

        public IReadOnlyList<InventorySlot> Slots => _slots;
        public int SlotCount => _slots != null ? _slots.Length : slotCount;

        public event Action OnInventoryChanged;

        private void Awake()
        {
            _slots = new InventorySlot[Mathf.Max(1, slotCount)];
            for (int i = 0; i < _slots.Length; i++)
            {
                _slots[i] = new InventorySlot();
            }

            if (dropOrigin == null && Camera.main != null)
            {
                dropOrigin = Camera.main.transform;
            }
        }

        /// <summary>
        /// Próbuje dodać surowiec/przedmiot do istniejących stosów lub wolnej kieszeni.
        /// Zwraca true, jeśli udało się dodać co najmniej 1 sztukę (lub całość).
        /// </summary>
        public bool TryAddItem(ItemData item, int amount, out int remaining)
        {
            remaining = amount;
            if (item == null || amount <= 0)
                return false;

            int maxStack = Mathf.Max(1, item.maxStack);

            // 1. Najpierw dopełniamy istniejące stosy tego samego przedmiotu
            for (int i = 0; i < _slots.Length && remaining > 0; i++)
            {
                if (_slots[i].item == item && _slots[i].amount < maxStack)
                {
                    int space = maxStack - _slots[i].amount;
                    int toAdd = Mathf.Min(space, remaining);
                    _slots[i].amount += toAdd;
                    remaining -= toAdd;
                }
            }

            // 2. Następnie zajmujemy puste kieszenie
            for (int i = 0; i < _slots.Length && remaining > 0; i++)
            {
                if (_slots[i].IsEmpty)
                {
                    int toAdd = Mathf.Min(maxStack, remaining);
                    _slots[i].item = item;
                    _slots[i].amount = toAdd;
                    remaining -= toAdd;
                }
            }

            bool addedAnything = remaining < amount;
            if (addedAnything)
            {
                OnInventoryChanged?.Invoke();
            }

            return addedAnything;
        }

        public bool TryAddItem(ItemData item, int amount = 1)
        {
            return TryAddItem(item, amount, out _);
        }

        public int GetItemCount(ItemData item)
        {
            if (item == null)
                return 0;

            int total = 0;
            for (int i = 0; i < _slots.Length; i++)
            {
                if (_slots[i].item == item)
                    total += _slots[i].amount;
            }
            return total;
        }

        public bool HasIngredients(IReadOnlyList<CraftIngredient> ingredients)
        {
            if (ingredients == null)
                return true;

            for (int i = 0; i < ingredients.Count; i++)
            {
                CraftIngredient req = ingredients[i];
                if (req.item == null || GetItemCount(req.item) < req.amount)
                    return false;
            }
            return true;
        }

        public bool TryConsumeItem(ItemData item, int amount)
        {
            if (item == null || amount <= 0 || GetItemCount(item) < amount)
                return false;

            int toRemove = amount;
            for (int i = _slots.Length - 1; i >= 0 && toRemove > 0; i--)
            {
                if (_slots[i].item != item)
                    continue;

                int taken = Mathf.Min(_slots[i].amount, toRemove);
                _slots[i].amount -= taken;
                toRemove -= taken;

                if (_slots[i].amount <= 0)
                    _slots[i].Clear();
            }

            OnInventoryChanged?.Invoke();
            return true;
        }

        public bool TryConsumeIngredients(IReadOnlyList<CraftIngredient> ingredients)
        {
            if (!HasIngredients(ingredients))
                return false;

            for (int i = 0; i < ingredients.Count; i++)
            {
                TryConsumeItem(ingredients[i].item, ingredients[i].amount);
            }
            return true;
        }

        /// <summary>
        /// Wyrzuca 1 sztukę (lub cały stos) ze wskazanej kieszeni na ziemię przed graczem.
        /// </summary>
        public bool DropFromSlot(int slotIndex, bool dropEntireStack = false)
        {
            if (slotIndex < 0 || slotIndex >= _slots.Length)
                return false;

            InventorySlot slot = _slots[slotIndex];
            if (slot.IsEmpty)
                return false;

            ItemData itemToDrop = slot.item;
            int dropAmount = dropEntireStack ? slot.amount : 1;

            slot.amount -= dropAmount;
            if (slot.amount <= 0)
                slot.Clear();

            SpawnDroppedPrefab(itemToDrop, dropAmount);
            OnInventoryChanged?.Invoke();
            return true;
        }

        /// <summary>
        /// Zwraca pierwszy slot zawierający stawialną pułapkę (używane przy stawianiu pułapki).
        /// </summary>
        public int FindFirstPlaceableTrapSlot()
        {
            for (int i = 0; i < _slots.Length; i++)
            {
                if (!_slots[i].IsEmpty && _slots[i].item.isPlaceableTrap && _slots[i].item.trapPrefab != null)
                    return i;
            }
            return -1;
        }

        public bool ConsumeOneFromSlot(int slotIndex)
        {
            if (slotIndex < 0 || slotIndex >= _slots.Length || _slots[slotIndex].IsEmpty)
                return false;

            _slots[slotIndex].amount--;
            if (_slots[slotIndex].amount <= 0)
                _slots[slotIndex].Clear();

            OnInventoryChanged?.Invoke();
            return true;
        }

        private void SpawnDroppedPrefab(ItemData item, int amount)
        {
            if (item == null || item.worldPickupPrefab == null)
                return;

            Transform origin = dropOrigin != null ? dropOrigin : transform;
            Vector3 spawnPos = origin.position + origin.forward * dropForwardDistance;
            GameObject dropped = Instantiate(item.worldPickupPrefab, spawnPos, Quaternion.identity);

            WorldPickup pickup = dropped.GetComponent<WorldPickup>();
            if (pickup == null)
                pickup = dropped.AddComponent<WorldPickup>();

            pickup.itemData = item;
            pickup.amount = amount;

            Rigidbody rb = dropped.GetComponent<Rigidbody>();
            if (rb != null)
            {
                rb.AddForce(origin.forward * dropThrowImpulse + Vector3.up * 0.8f, ForceMode.Impulse);
            }
        }
    }
}
