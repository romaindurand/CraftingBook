using System;
using System.Collections.Generic;
using System.Reflection;
using BepInEx;
using HarmonyLib;
using UnityEngine;

namespace CraftingBook
{
    [BepInPlugin(Guid, "CraftingBook", Version)]
    public sealed class Plugin : BaseUnityPlugin
    {
        private const string Guid = "fr.romaindurand.craftingbook";
        private const string Version = "1.2.3";

        private static readonly FieldInfo SelectedRecipeField = AccessTools.Field(typeof(InventoryGui), "m_selectedRecipe");
        private static readonly PropertyInfo SelectedRecipeProperty = SelectedRecipeField == null
            ? null : AccessTools.Property(SelectedRecipeField.FieldType, "Recipe");

        private static Plugin instance;
        private Harmony harmony;
        private InventoryGui inventoryGui;
        private ObjectDB database;
        private Player player;
        private long characterId;
        private readonly List<BookRecipe> pinned = new List<BookRecipe>();
        private BookView view;
        private bool triedAttach;
        private Func<InventoryGui, RectTransform, (Action<bool> SetVisible, Func<bool> HandleBack, Action Dispose)> createCompendiumTab;

        // Optional integration with MonsterCompendium through types shared by both plugins.
        public bool RegisterMonsterCompendium(
            Func<InventoryGui, RectTransform, (Action<bool> SetVisible, Func<bool> HandleBack, Action Dispose)> create)
        {
            if (triedAttach || createCompendiumTab != null || create == null)
                return false;

            createCompendiumTab = create;
            return true;
        }

        private void Awake()
        {
            instance = this;
            harmony = new Harmony(Guid);
            harmony.PatchAll(typeof(Plugin).Assembly);
            Logger.LogInfo($"CraftingBook {Version} loaded ({Guid}).");
        }

        private void LateUpdate()
        {
            var gui = InventoryGui.instance;
            var currentPlayer = Player.m_localPlayer;
            if (!ReferenceEquals(inventoryGui, gui) || (view != null && !view.IsAlive))
            {
                var previousView = view;
                view = null;
                inventoryGui = gui;
                triedAttach = false;
                previousView?.Dispose();
            }

            if (database != ObjectDB.instance)
            {
                database = ObjectDB.instance;
                pinned.Clear();
                view?.Close();
                view?.SetPins(pinned);
            }

            if (currentPlayer != player || (!currentPlayer && view?.IsOpen == true))
            {
                player = currentPlayer;
                view?.Close();
                if (player && player.GetPlayerID() != characterId)
                {
                    characterId = player.GetPlayerID();
                    pinned.Clear();
                    view?.SetPins(pinned);
                }
            }

            bool active = player && database && gui && Localization.instance != null && !player.IsDead()
                && !player.InCutscene() && !player.IsTeleporting();
            if (active && !triedAttach)
            {
                triedAttach = true;
                view = BookView.Create(gui, ToggleBook, TogglePin);
                if (view == null)
                {
                    // A missing host panel lets the bestiary fall back to its own inventory button.
                    createCompendiumTab?.Invoke(gui, null);
                    Logger.LogWarning("CraftingBook could not find the inventory toolbar or Skills panel templates.");
                }
                else
                {
                    if (createCompendiumTab != null)
                        view.AttachCompendium(gui, createCompendiumTab);
                    view.SetPins(pinned);
                    RefreshCraftingPin();
                }
            }

            if (view != null)
            {
                bool inventoryVisible = InventoryGui.IsVisible();
                bool blocked = !active || Menu.IsVisible() || Minimap.IsOpen() || global::Console.IsVisible();
                if (blocked || !inventoryVisible)
                    view.Close();

                bool showPins = !blocked && !Hud.IsUserHidden() && (!inventoryVisible || view.IsCraftingPageOpen);
                view.UpdatePins(showPins, showPins ? player.GetInventory() : null);
            }
        }

        private void ToggleBook()
        {
            if (view.IsOpen)
                view.Close();
            else if (player && database && InventoryGui.IsVisible())
                view.Open(RecipeCatalog.GetStations(player, database), player.GetInventory());
        }

        private void TogglePin(BookRecipe recipe)
        {
            int index = pinned.FindIndex(pin => pin.Id == recipe.Id);
            if (index < 0)
                pinned.Insert(0, recipe);
            else
                pinned.RemoveAt(index);
            view.SetPins(pinned);
        }

        private void RefreshCraftingPin()
        {
            var currentPlayer = Player.m_localPlayer;
            // SetRecipe has already applied the game's selection, including list filters.
            var recipe = currentPlayer && inventoryGui.InCraftTab()
                ? SelectedRecipeProperty?.GetValue(SelectedRecipeField.GetValue(inventoryGui)) as Recipe
                : null;
            view.SetCraftingRecipe(recipe);
        }

        private void OnDestroy()
        {
            harmony?.UnpatchSelf();
            view?.Dispose();
            createCompendiumTab?.Invoke(inventoryGui, null);
            instance = null;
        }

        [HarmonyPatch(typeof(InventoryGui), nameof(InventoryGui.Hide))]
        private static class InventoryClosed
        {
            private static void Postfix(InventoryGui __instance)
            {
                if (instance && instance.inventoryGui == __instance && instance.view != null)
                {
                    instance.view.Close();
                    instance.view.SetCraftingRecipe(null);
                }
            }
        }

        [HarmonyPatch(typeof(InventoryGui), "SetRecipe")]
        private static class CraftingRecipeSelected
        {
            private static void Postfix(InventoryGui __instance)
            {
                if (instance && instance.inventoryGui == __instance && instance.view != null)
                    instance.RefreshCraftingPin();
            }
        }

        [HarmonyPatch(typeof(InventoryGui), "Update")]
        private static class CancelBook
        {
            private static bool Prefix(InventoryGui __instance)
            {
                if (!instance || instance.inventoryGui != __instance || instance.view?.IsOpen != true
                    || !InventoryGui.IsVisible() || Menu.IsVisible() || global::Console.IsVisible()
                    || !Player.m_localPlayer || Player.m_localPlayer.IsDead())
                    return true;

                // Match the Skills dialog: Back closes the dialog and leaves the inventory open.
                if (!ZInput.GetKeyDown(KeyCode.Escape, true) && !ZInput.GetButtonDown("JoyButtonB"))
                    return true;

                ZInput.ResetButtonStatus("JoyButtonB");
                instance.view.Back();
                return false;
            }
        }
    }
}
