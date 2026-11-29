using System;
using CraftingBook;

static void Expect(bool expected, bool actual, string scenario)
{
    if (expected != actual)
        throw new InvalidOperationException($"{scenario}: expected {expected}, got {actual}.");
}

Expect(true, RecipeAvailability.CanBrowse(true, false, false, true, false), "Known recipe away from its station");
Expect(false, RecipeAvailability.CanBrowse(true, false, false, false, false), "Undiscovered recipe");
Expect(false, RecipeAvailability.CanBrowse(false, false, false, true, true), "Disabled recipe");
Expect(true, RecipeAvailability.CanBrowse(false, true, false, true, false), "Active seasonal recipe");
Expect(false, RecipeAvailability.CanBrowse(true, false, true, true, true), "Upgrade-only recipe");
Expect(true, RecipeAvailability.CanBrowse(true, false, false, false, true), "All recipes unlocked");
Console.WriteLine("6 recipe availability checks passed.");
