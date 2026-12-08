using System;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace FPS.Systems.UI
{
    /// <summary>
    /// Pojedynczy wiersz przepisu w podzakładce CRAFTING (amunicja lub pułapka).
    /// Dla przepisów amunicji pokazuje bieżącą wydajność po uwzględnieniu ulepszeń Level Up.
    /// </summary>
    public class CraftingRecipeRowUI : MonoBehaviour
    {
        [SerializeField] private Image iconImage;
        [SerializeField] private TMP_Text recipeNameText;
        [SerializeField] private TMP_Text requirementsText;
        [SerializeField] private Button craftButton;

        private CraftingRecipeData _recipe;
        private Action<CraftingRecipeData> _onCraftClicked;

        private void Awake()
        {
            if (craftButton != null)
                craftButton.onClick.AddListener(() => _onCraftClicked?.Invoke(_recipe));
        }

        public void Bind(CraftingRecipeData recipe, ResourceInventory inventory, AmmoPool ammoPool, bool canCraft, Action<CraftingRecipeData> onCraftClicked)
        {
            _recipe = recipe;
            _onCraftClicked = onCraftClicked;

            if (iconImage != null)
            {
                bool hasIcon = recipe != null && recipe.icon != null;
                iconImage.enabled = hasIcon;
                iconImage.sprite = hasIcon ? recipe.icon : null;
            }

            if (recipeNameText != null)
            {
                if (recipe == null)
                {
                    recipeNameText.text = "-";
                }
                else if (recipe.outputType == CraftOutputType.Ammo && ammoPool != null)
                {
                    int yieldAmount = ammoPool.GetAdjustedCraftAmount(recipe.resultAmmoAmount);
                    recipeNameText.text = $"{recipe.recipeName} (+{yieldAmount})";
                }
                else
                {
                    recipeNameText.text = recipe.recipeName;
                }
            }

            if (requirementsText != null)
                requirementsText.text = BuildRequirementsText(recipe, inventory);

            if (craftButton != null)
                craftButton.interactable = canCraft;
        }

        private static string BuildRequirementsText(CraftingRecipeData recipe, ResourceInventory inventory)
        {
            if (recipe == null || recipe.ingredients == null || recipe.ingredients.Count == 0)
                return "Brak wymagań";

            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < recipe.ingredients.Count; i++)
            {
                CraftIngredient ing = recipe.ingredients[i];
                if (ing.item == null)
                    continue;

                if (sb.Length > 0)
                    sb.Append(", ");

                int owned = inventory != null ? inventory.GetItemCount(ing.item) : 0;
                sb.Append($"{ing.item.displayName}: {owned}/{ing.amount}");
            }

            return sb.ToString();
        }
    }
}
