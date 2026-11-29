using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace CraftingBook
{
    internal sealed class StationRecipes
    {
        public string Name { get; }
        public Sprite Icon { get; }
        public List<BookRecipe> Recipes { get; } = new List<BookRecipe>();

        public StationRecipes(string name, Sprite icon)
        {
            Name = name;
            Icon = icon;
        }
    }

    internal sealed class BookRecipe
    {
        public string Id { get; }
        public ItemDrop.ItemData Item { get; }
        public int Amount { get; }
        public int StationLevel { get; }
        public bool OneIngredient { get; }
        public Ingredient[] Ingredients { get; }
        public string Name => Text.Localize(Item.m_shared.m_name);

        public BookRecipe(string id, ItemDrop.ItemData item, int amount, int stationLevel, bool oneIngredient,
            Ingredient[] ingredients)
        {
            Id = id;
            Item = item;
            Amount = amount;
            StationLevel = stationLevel;
            OneIngredient = oneIngredient;
            Ingredients = ingredients;
        }

        public static BookRecipe FromCraftingRecipe(Recipe recipe)
        {
            var ingredients = (recipe.m_resources ?? System.Array.Empty<Piece.Requirement>())
                .Where(requirement => requirement != null && requirement.m_resItem && !requirement.m_upgraderResource
                    && requirement.GetAmount(1) > 0)
                .Select(requirement => new Ingredient(requirement.m_resItem.m_itemData, requirement.GetAmount(1)))
                .ToArray();

            return new BookRecipe($"craft/{recipe.GetInstanceID()}", recipe.m_item.m_itemData, recipe.m_amount,
                recipe.m_craftingStation ? recipe.GetRequiredStationLevel(1) : 0, recipe.m_requireOnlyOneIngredient, ingredients);
        }
    }

    internal readonly struct Ingredient
    {
        public readonly ItemDrop.ItemData Item;
        public readonly int Amount;

        public Ingredient(ItemDrop.ItemData item, int amount)
        {
            Item = item;
            Amount = amount;
        }
    }

    internal static class RecipeCatalog
    {
        public static StationRecipes[] GetStations(Player player, ObjectDB database)
        {
            var stations = new Dictionary<string, StationRecipes>();
            var season = player.CurrentSeason;
            bool unlocked = player.NoCostCheat() || (ZoneSystem.instance && ZoneSystem.instance.GetGlobalKey(GlobalKeys.AllRecipesUnlocked));
            bool french = Text.French;

            foreach (var recipe in database.m_recipes)
            {
                if (!recipe || !recipe.m_item)
                    continue;

                var item = recipe.m_item.m_itemData;
                if (!RecipeAvailability.CanBrowse(recipe.m_enabled, season && season.Recipes.Contains(recipe),
                    recipe.m_noCraftOnlyUpgrade, player.IsRecipeKnown(item.m_shared.m_name), unlocked))
                    continue;

                string dlc = item.m_shared.m_dlc;
                if (!string.IsNullOrEmpty(dlc) && (!DLCMan.instance || !DLCMan.instance.IsDLCInstalled(dlc)))
                    continue;

                var station = recipe.m_craftingStation;
                string key = station ? station.m_name : "";
                string title = station ? Text.Localize(station.m_name) : french ? "Fabrication à la main" : "Hand crafting";
                GetStation(stations, key, title, station ? station.m_icon : null).Recipes.Add(
                    BookRecipe.FromCraftingRecipe(recipe));
            }

            AddCookingStations(database, player, unlocked, stations);
            foreach (var station in stations.Values)
                station.Recipes.Sort((a, b) => string.Compare(a.Name, b.Name, System.StringComparison.CurrentCultureIgnoreCase));

            return stations.Values.OrderBy(station => station.Name, System.StringComparer.CurrentCultureIgnoreCase).ToArray();
        }

        private static void AddCookingStations(ObjectDB database, Player player, bool unlocked,
            Dictionary<string, StationRecipes> stations)
        {
            // Build tables include cooking racks and ovens even when none are placed nearby.
            var visited = new HashSet<GameObject>();
            foreach (var prefab in database.m_items)
            {
                if (!prefab || !prefab.TryGetComponent(out ItemDrop item) || !item.m_itemData.m_shared.m_buildPieces)
                    continue;

                foreach (var entry in item.m_itemData.m_shared.m_buildPieces.m_pieces)
                {
                    if (!entry || !visited.Add(entry) || !entry.TryGetComponent(out CookingStation cooking)
                        || !entry.TryGetComponent(out Piece piece) || !piece.m_enabled
                        || (!unlocked && !player.IsRecipeKnown(piece.m_name)))
                        continue;

                    string key = $"cooking/{entry.GetInstanceID()}";
                    for (int index = 0; index < cooking.m_conversion.Count; index++)
                    {
                        var conversion = cooking.m_conversion[index];
                        if (conversion == null || !conversion.m_from || !conversion.m_to
                            || (!unlocked && !player.IsKnownMaterial(conversion.m_from.m_itemData.m_shared.m_name)))
                            continue;

                        GetStation(stations, key, Text.Localize(piece.m_name), piece.m_icon).Recipes.Add(
                            new BookRecipe($"{key}/{index}", conversion.m_to.m_itemData, 1, 0, false,
                                new[] { new Ingredient(conversion.m_from.m_itemData, 1) }));
                    }
                }
            }
        }

        private static StationRecipes GetStation(Dictionary<string, StationRecipes> stations, string key, string name, Sprite icon)
        {
            if (!stations.TryGetValue(key, out var station))
            {
                station = new StationRecipes(name, icon);
                stations.Add(key, station);
            }

            return station;
        }
    }

    internal static class Text
    {
        public static string Localize(string text) => Localization.instance.Localize(text);
        public static bool French => Localization.instance.GetSelectedLanguage() == "French";
        public static string Label(string english, string french) => French ? french : english;
    }
}
