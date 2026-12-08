using System;
using System.Collections.Generic;
using UnityEngine;

namespace FPS.Systems
{
    public enum CraftOutputType
    {
        Item,
        Ammo
    }

    [Serializable]
    public struct CraftIngredient
    {
        public ItemData item;
        [Min(1)]
        public int amount;
    }

    /// <summary>
    /// Przepis w podzakładce CRAFTING: zamienia surowce z ekwipunku na amunicję lub przedmioty (np. pułapkę).
    /// </summary>
    [CreateAssetMenu(fileName = "NewCraftingRecipe", menuName = "FPS/Crafting/Crafting Recipe")]
    public class CraftingRecipeData : ScriptableObject
    {
        [Header("Opis przepisu")]
        public string recipeName = "Drewniana Pułapka Podłogowa";
        public Sprite icon;

        [Header("Wymagane materiały")]
        public List<CraftIngredient> ingredients = new List<CraftIngredient>();

        [Header("Wynik craftingu")]
        public CraftOutputType outputType = CraftOutputType.Item;

        [Tooltip("Używane gdy outputType == Item (np. przedmiot Drewniana Pułapka).")]
        public ItemData resultItem;
        [Min(1)]
        public int resultItemAmount = 1;

        [Tooltip("Używane gdy outputType == Ammo.")]
        public AmmoType resultAmmoType = AmmoType.Rifle;
        [Min(1)]
        public int resultAmmoAmount = 15;
    }
}
