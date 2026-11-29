namespace CraftingBook
{
    internal static class RecipeAvailability
    {
        public static bool CanBrowse(bool enabled, bool inSeason, bool upgradeOnly, bool learned, bool unlocked)
        {
            return (enabled || inSeason) && !upgradeOnly && (learned || unlocked);
        }
    }
}
