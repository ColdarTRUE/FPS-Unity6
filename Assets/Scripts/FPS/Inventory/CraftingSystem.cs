using System;
using System.Collections.Generic;
using UnityEngine;

namespace FPS.Systems
{
    /// <summary>
    /// Obsługuje podzakładkę CRAFTING w menu TAB:
    /// wytwarzanie amunicji (do AmmoPool) oraz przedmiotów/pułapek (do ResourceInventory).
    /// </summary>
    public class CraftingSystem : MonoBehaviour
    {
        [Header("Dostępne przepisy")]
        [SerializeField] private List<CraftingRecipeData> recipes = new List<CraftingRecipeData>();

        [Header("Referencje")]
        [SerializeField] private ResourceInventory resourceInventory;
        [SerializeField] private AmmoPool ammoPool;

        public IReadOnlyList<CraftingRecipeData> Recipes => recipes;

        public event Action<CraftingRecipeData> OnCrafted;

        private void Awake()
        {
            if (resourceInventory == null)
                resourceInventory = GetComponent<ResourceInventory>();

            if (ammoPool == null)
                ammoPool = GetComponent<AmmoPool>();
        }

        public bool CanCraft(CraftingRecipeData recipe)
        {
            if (recipe == null || resourceInventory == null)
                return false;

            if (!resourceInventory.HasIngredients(recipe.ingredients))
                return false;

            if (recipe.outputType == CraftOutputType.Ammo && ammoPool == null)
                return false;

            if (recipe.outputType == CraftOutputType.Item && recipe.resultItem == null)
                return false;

            return true;
        }

        public bool TryCraft(CraftingRecipeData recipe)
        {
            if (!CanCraft(recipe))
                return false;

            if (recipe.outputType == CraftOutputType.Item)
            {
                // Najpierw pobieramy surowce (zwalnia to też ewentualnie kieszeń na wynik)
                if (!resourceInventory.TryConsumeIngredients(recipe.ingredients))
                    return false;

                if (!resourceInventory.TryAddItem(recipe.resultItem, recipe.resultItemAmount, out int remaining))
                {
                    // Jeśli ekwipunek pełny mimo zwolnienia składników, zwracamy składniki
                    RefundIngredients(recipe.ingredients);
                    return false;
                }

                // Jeśli część nie weszła, wyrzucamy nadwyżkę na ziemię lub akceptujemy
                if (remaining > 0 && recipe.resultItem.worldPickupPrefab != null)
                {
                    GameObject extra = Instantiate(recipe.resultItem.worldPickupPrefab, transform.position + transform.forward, Quaternion.identity);
                    WorldPickup pickup = extra.GetComponent<WorldPickup>();
                    if (pickup != null)
                    {
                        pickup.itemData = recipe.resultItem;
                        pickup.amount = remaining;
                    }
                }
            }
            else if (recipe.outputType == CraftOutputType.Ammo)
            {
                if (!resourceInventory.TryConsumeIngredients(recipe.ingredients))
                    return false;

                ammoPool.AddCraftedAmmo(recipe.resultAmmoType, recipe.resultAmmoAmount);
            }

            OnCrafted?.Invoke(recipe);
            return true;
        }

        private void RefundIngredients(IReadOnlyList<CraftIngredient> ingredients)
        {
            for (int i = 0; i < ingredients.Count; i++)
            {
                resourceInventory.TryAddItem(ingredients[i].item, ingredients[i].amount);
            }
        }
    }
}
