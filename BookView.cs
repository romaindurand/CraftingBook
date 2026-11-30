using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace CraftingBook
{
    internal sealed class BookView : IDisposable
    {
        private static readonly Color Gold = new Color(1f, 0.75f, 0.38f);
        private static readonly Color PinCardColor = new Color(0.035f, 0.03f, 0.025f, 0.52f);
        private static readonly Color ColumnColor = new Color(0.15f, 0.09f, 0.055f, 0.81f);
        private static readonly Color RowColor = new Color(0.36f, 0.25f, 0.16f, 0.88f);
        private static readonly Color SelectedColor = new Color(0.67f, 0.40f, 0.16f);
        private static readonly Color EnoughColor = new Color(0.78f, 0.94f, 0.61f);
        private static readonly Color MissingColor = new Color(1f, 0.62f, 0.43f);

        private const float PinWidth = 304;
        private const float PinMaxHeight = 648;
        private const float RowHeight = 44;
        private const float RowGap = 3;
        private const float DefaultScrollSensitivity = 3000f;

        private readonly Image frameStyle;
        private readonly Image buttonStyle;
        private readonly TMP_Text titleStyle;
        private readonly TMP_Text bodyStyle;
        private readonly float scrollSensitivity;
        private readonly Action<BookRecipe> togglePin;
        private readonly RectTransform[] toolbar;
        private readonly Vector2[] originalPositions;
        private readonly RectTransform bookButton;
        private readonly Texture2D bookTexture;
        private readonly Sprite bookSprite;
        private readonly Canvas canvas;
        private readonly GraphicRaycaster raycaster;
        private readonly RectTransform modal;
        private readonly RectTransform panel;
        private readonly RectTransform craftingPage;
        private readonly Image panelBackground;
        private readonly TMP_Text bookTitle;
        private readonly RectTransform closeButton;
        private readonly UITooltip bookTooltip;
        private readonly BookScroll stations;
        private readonly BookScroll recipes;
        private readonly BookScroll details;
        private readonly BookScroll pins;
        private readonly RectTransform pinButton;
        private readonly TMP_Text pinLabel;
        private readonly RectTransform craftingPinButton;
        private readonly TMP_Text craftingPinLabel;

        private readonly List<MaterialCount> detailCounts = new List<MaterialCount>();
        private readonly List<MaterialCount> pinCounts = new List<MaterialCount>();
        private readonly HashSet<string> pinnedIds = new HashSet<string>();
        private BookRecipe selectedRecipe;
        private Recipe craftingSelection;
        private BookRecipe craftingRecipe;
        private Image selectedStationRow;
        private Image selectedRecipeRow;
        private float nextCountUpdate;
        private (Action<bool> SetVisible, Func<bool> HandleBack, Action Dispose) compendium;
        private (Button Button, RectTransform Border, TMP_Text Label) craftingTab;
        private (Button Button, RectTransform Border, TMP_Text Label) compendiumTab;
        private bool compendiumSelected;

        public bool IsAlive => modal && bookButton && craftingPinButton;
        public bool IsOpen => modal && modal.gameObject.activeSelf;
        public bool IsCraftingPageOpen => IsOpen && !compendiumSelected;

        public static BookView Create(InventoryGui gui, Action toggleBook, Action<BookRecipe> togglePin)
        {
            var bar = gui.m_info;
            var inventoryCanvas = bar ? bar.GetComponentInParent<Canvas>(true) : null;
            var skills = gui.m_skillsDialog ? gui.m_skillsDialog.transform.Find("SkillsFrame") : null;
            var frame = skills ? skills.Find("bkg")?.GetComponent<Image>() : null;
            var close = skills ? skills.Find("Closebutton")?.GetComponent<Image>() : null;
            var title = skills ? skills.Find("topic")?.GetComponent<TMP_Text>() : null;
            if (!inventoryCanvas || !gui.m_crafting || !frame || !close || !title || !gui.m_recipeDecription)
                return null;

            var toolbar = new RectTransform[5];
            string[] names = { "Texts", "Skills", "Trophies", "Achievements", "PVP" };
            for (int i = 0; i < names.Length; i++)
            {
                toolbar[i] = bar.Find(names[i]) as RectTransform;
                if (!toolbar[i])
                    return null;
            }

            var skillGroup = gui.m_skillsDialog.GetComponent<UIGroupHandler>();
            return new BookView(bar, toolbar, frame, close, title, gui.m_recipeDecription, inventoryCanvas, gui,
                skillGroup ? skillGroup.m_groupPriority : 2, toggleBook, togglePin);
        }

        private BookView(RectTransform bar, RectTransform[] toolbar, Image frame, Image button, TMP_Text title, TMP_Text body,
            Canvas inventoryCanvas, InventoryGui gui, int groupPriority, Action toggleBook, Action<BookRecipe> togglePin)
        {
            this.toolbar = toolbar;
            this.togglePin = togglePin;
            frameStyle = frame;
            buttonStyle = button;
            titleStyle = title;
            bodyStyle = body;
            var recipeScroll = gui.m_recipeListRoot ? gui.m_recipeListRoot.GetComponentInParent<ScrollRect>(true) : null;
            scrollSensitivity = recipeScroll ? recipeScroll.scrollSensitivity : DefaultScrollSensitivity;

            originalPositions = new Vector2[toolbar.Length];
            float rowY = toolbar[0].anchoredPosition.y;
            for (int index = 0; index < toolbar.Length; index++)
            {
                originalPositions[index] = toolbar[index].anchoredPosition;
                toolbar[index].anchoredPosition = new Vector2(-210 + index * 84, rowY);
            }

            bookButton = BookUi.Rect("CraftingBook", bar);
            bookButton.anchorMin = bookButton.anchorMax = bookButton.pivot = new Vector2(0.5f, 0.5f);
            bookButton.anchoredPosition = new Vector2(210, rowY);
            bookButton.sizeDelta = new Vector2(64, 64);
            bookTexture = BookUi.LoadBookTexture();
            bookSprite = Sprite.Create(bookTexture, new Rect(0, 0, bookTexture.width, bookTexture.height), new Vector2(0.5f, 0.5f));
            var bookImage = BookUi.Image(bookButton, Color.white);
            bookImage.sprite = bookSprite;
            bookImage.preserveAspect = true;
            BookUi.Button(bookButton, bookImage, toggleBook);
            var nativeTooltip = toolbar[1].GetComponent<UITooltip>();
            if (nativeTooltip && nativeTooltip.m_tooltipPrefab)
            {
                bookTooltip = bookButton.gameObject.AddComponent<UITooltip>();
                bookTooltip.m_tooltipPrefab = nativeTooltip.m_tooltipPrefab;
                bookTooltip.m_text = Text.Label("Crafting book", "Livre de recettes");
            }

            var canvasObject = new GameObject("CraftingBook Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            // The GraphicRaycaster also uses the Canvas sorting order to prioritize overlay clicks.
            canvas.sortingLayerID = inventoryCanvas.sortingLayerID;
            canvas.sortingOrder = inventoryCanvas.sortingOrder + 1;
            canvas.targetDisplay = inventoryCanvas.targetDisplay;
            raycaster = canvasObject.GetComponent<GraphicRaycaster>();
            var scaler = canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;

            modal = BookUi.Rect("Recipe book", canvas.transform);
            BookUi.Fill(modal);
            modal.gameObject.AddComponent<CanvasGroup>();
            // Use the same input priority as Skills so the inventory behind the book loses focus.
            var modalGroup = modal.gameObject.AddComponent<UIGroupHandler>();
            modalGroup.m_groupPriority = groupPriority;
            var shade = BookUi.Rect("Backdrop", modal);
            BookUi.Fill(shade);
            BookUi.Button(shade, BookUi.Image(shade, new Color(0.035f, 0.022f, 0.012f, 0.74f)), Back);

            panel = BookUi.Rect("Book frame", modal);
            panel.anchorMin = panel.anchorMax = panel.pivot = new Vector2(0.5f, 0.5f);
            panel.sizeDelta = new Vector2(1120, 704);
            panelBackground = BookUi.Image(panel, frameStyle.color, frameStyle, raycast: true);
            bookTitle = BookUi.Label(BookUi.Place("Title", panel, 218, 13, 684, 49), titleStyle,
                Text.Label("Crafting book", "Livre de recettes"), 32, TextAlignmentOptions.Center);
            bookTitle.color = Gold;
            closeButton = BookUi.Place("Close", panel, 957, 16, 140, 40);
            BookUi.Button(closeButton, BookUi.Image(closeButton, buttonStyle.color, buttonStyle), Close);
            BookUi.Label(ChildLabel(closeButton, "Close label"), bodyStyle,
                Text.Label("Close", "Fermer"), 20, TextAlignmentOptions.Center);

            craftingPage = BookUi.Rect("Crafting book page", panel);
            BookUi.Fill(craftingPage);
            stations = Column(craftingPage, Text.Label("Stations", "Stations"), 22, 206, 581);
            recipes = Column(craftingPage, Text.Label("Recipes", "Recettes"), 240, 305, 581);
            details = Column(craftingPage, Text.Label("Details", "Détails"), 557, 541, 531);
            pinButton = BookUi.Place("Pin recipe", craftingPage, 854, 630, 244, 41);
            BookUi.Button(pinButton, BookUi.Image(pinButton, buttonStyle.color, buttonStyle), () => togglePin(selectedRecipe));
            pinLabel = BookUi.Label(ChildLabel(pinButton, "Pin label"), bodyStyle, "", 20, TextAlignmentOptions.Center);

            craftingPinButton = BookUi.Rect("CraftingBook Pin Recipe", gui.m_crafting);
            craftingPinButton.anchorMin = craftingPinButton.anchorMax = new Vector2(1, 1);
            craftingPinButton.pivot = new Vector2(1, 0.5f);
            craftingPinButton.anchoredPosition = new Vector2(-12, -84);
            craftingPinButton.sizeDelta = new Vector2(210, 30);
            BookUi.Button(craftingPinButton, BookUi.Image(craftingPinButton, buttonStyle.color, buttonStyle), () => togglePin(craftingRecipe));
            craftingPinLabel = BookUi.Label(ChildLabel(craftingPinButton, "Pin label"), bodyStyle, "", 18, TextAlignmentOptions.Center);
            craftingPinButton.gameObject.SetActive(false);

            var pinRoot = BookUi.Rect("Pinned recipes", canvas.transform);
            pinRoot.anchorMin = pinRoot.anchorMax = pinRoot.pivot = new Vector2(1, 0.5f);
            pinRoot.anchoredPosition = new Vector2(-25, 0);
            pinRoot.sizeDelta = new Vector2(PinWidth, 0);
            pins = new BookScroll(pinRoot, PinWidth, true, scrollSensitivity);
            pinRoot.gameObject.SetActive(false);
            Close();
        }

        public void Open(StationRecipes[] catalog, Inventory inventory)
        {
            if (EventSystem.current)
                EventSystem.current.SetSelectedGameObject(null);
            modal.gameObject.SetActive(true);
            BookUi.Clear(stations.Content);
            selectedStationRow = null;
            for (int index = 0; index < catalog.Length; index++)
            {
                var station = catalog[index];
                Image row = null;
                row = AddRow(stations, index, station.Name, station.Icon, () => SelectStation(station, row));
                if (index == 0)
                    SelectStation(station, row);
            }

            stations.SetHeight(catalog.Length * (RowHeight + RowGap));
            if (catalog.Length == 0)
            {
                ClearSelection();
                stations.SetHeight(AddParagraph(stations, 4,
                    Text.Label("No learned recipes yet.", "Aucune recette apprise."), 18));
            }

            RefreshCounts(inventory);
        }

        public void AttachCompendium(InventoryGui gui,
            Func<InventoryGui, RectTransform, (Action<bool> SetVisible, Func<bool> HandleBack, Action Dispose)> create)
        {
            var page = BookUi.Rect("Monster compendium tab", panel);
            BookUi.Fill(page);
            compendium = create(gui, page);
            if (compendium.SetVisible == null)
            {
                Object.Destroy(page.gameObject);
                return;
            }

            bookTitle.gameObject.SetActive(false);
            if (bookTooltip)
                bookTooltip.m_text = "Crafting Book & Monster Compendium";

            UseCraftingFrame(gui);
            var template = gui.m_tabCraft;
            var rule = template ? template.transform.parent.Find("TabBorder")?.GetComponent<Image>() : null;
            BookUi.Image(BookUi.Place("Tab border", panel, 22, 56, 1076, 2), rule ? rule.color : Gold, rule);

            const float tabsLeft = 28f;
            const float craftingWidth = 272f;
            craftingTab = AddTab(template, Text.Label("Crafting Book", "Livre de recettes"), tabsLeft, craftingWidth,
                () => SelectTab(false));
            compendiumTab = AddTab(template, Text.Label("Monster Compendium", "Bestiaire"),
                tabsLeft + craftingWidth + 8f, 320f, () => SelectTab(true));
            closeButton.SetAsLastSibling();
            StyleTab(craftingTab, true);
            StyleTab(compendiumTab, false);
        }

        private void UseCraftingFrame(InventoryGui gui)
        {
            var source = gui.m_crafting.Find("Bkg")?.GetComponent<Image>();
            if (!source)
                return;

            panelBackground.sprite = source.sprite;
            panelBackground.type = source.type;
            panelBackground.pixelsPerUnitMultiplier = source.pixelsPerUnitMultiplier;
            panelBackground.color = source.color;
        }

        private (Button Button, RectTransform Border, TMP_Text Label) AddTab(
            Button template, string name, float x, float width, Action select)
        {
            const float height = 32f;
            const float edge = 2f;
            var rect = BookUi.Place(name, panel, x, 25, width, height);
            var source = template ? template.image : null;
            var background = BookUi.Image(rect, source ? source.color : buttonStyle.color, source ? source : buttonStyle);
            var button = BookUi.Button(rect, background, select);
            if (source)
            {
                button.transition = template.transition;
                var sprites = template.spriteState;
                sprites.disabledSprite = null;
                button.spriteState = sprites;
                button.colors = template.colors;
            }

            var colors = button.colors;
            colors.disabledColor = colors.normalColor;
            button.colors = colors;

            var border = BookUi.Rect("Active tab border", rect);
            BookUi.Fill(border);
            BookUi.Image(BookUi.Place("Top edge", border, 0, 0, width, edge), Gold);
            BookUi.Image(BookUi.Place("Bottom edge", border, 0, height - edge, width, edge), Gold);
            BookUi.Image(BookUi.Place("Left edge", border, 0, edge, edge, height - 2 * edge), Gold);
            BookUi.Image(BookUi.Place("Right edge", border, width - edge, edge, edge, height - 2 * edge), Gold);

            var textStyle = template ? template.transform.Find("Text")?.GetComponent<TMP_Text>() : null;
            var label = BookUi.Label(ChildLabel(rect, "Label", 12), textStyle ? textStyle : bodyStyle,
                name.ToUpperInvariant(), 19, TextAlignmentOptions.Center);
            label.overflowMode = TextOverflowModes.Overflow;
            return (button, border, label);
        }

        private void StyleTab((Button Button, RectTransform Border, TMP_Text Label) tab, bool active)
        {
            tab.Button.interactable = !active;
            tab.Border.gameObject.SetActive(active);
            tab.Label.color = active ? Gold : bodyStyle.color;
        }

        private void SelectTab(bool showCompendium)
        {
            if (compendiumSelected == showCompendium)
                return;

            if (compendiumSelected)
                compendium.SetVisible(false);

            compendiumSelected = showCompendium;
            craftingPage.gameObject.SetActive(!showCompendium);

            if (showCompendium)
                compendium.SetVisible(true);

            StyleTab(craftingTab, !showCompendium);
            StyleTab(compendiumTab, showCompendium);
        }

        public void Back()
        {
            if (!compendiumSelected || compendium.HandleBack?.Invoke() != true)
                Close();
        }

        public void Close()
        {
            if (!IsOpen)
                return;

            SelectTab(false);
            modal.gameObject.SetActive(false);
        }

        public void SetCraftingRecipe(Recipe recipe)
        {
            if (ReferenceEquals(craftingSelection, recipe))
                return;

            craftingSelection = recipe;
            craftingRecipe = recipe && recipe.m_item ? BookRecipe.FromCraftingRecipe(recipe) : null;
            UpdatePinButton(craftingPinButton, craftingPinLabel, craftingRecipe);
        }

        public void SetPins(List<BookRecipe> entries)
        {
            pinnedIds.Clear();
            pinCounts.Clear();
            BookUi.Clear(pins.Content);
            float y = 0;
            foreach (var entry in entries)
            {
                pinnedIds.Add(entry.Id);
                float cardHeight = (entry.OneIngredient ? 59 : 39) + entry.Ingredients.Length * 29 + 10;
                cardHeight = Mathf.Max(54, cardHeight);
                var card = BookUi.Place("Pinned recipe", pins.Content, 0, y, pins.Width, cardHeight);
                BookUi.Image(card, PinCardColor);
                BookUi.Icon(BookUi.Place("Item icon", card, 9, 7, 25, 25), entry.Item.GetIcon());
                BookUi.Label(BookUi.Place("Recipe name", card, 41, 5, pins.Width - 50, 32),
                    bodyStyle, entry.Name, 17, wrap: true).color = Gold;
                if (entry.OneIngredient)
                {
                    BookUi.Label(BookUi.Place("Alternatives", card, 11, 36, pins.Width - 22, 21),
                        bodyStyle, Text.Label("Any one of these", "Un ingrédient au choix"), 14);
                }
                if (entry.Ingredients.Length == 0)
                {
                    BookUi.Label(BookUi.Place("No ingredients", card, 11, 32, pins.Width - 22, 19),
                        bodyStyle, Text.Label("No ingredients", "Aucun ingrédient"), 14);
                }

                for (int index = 0; index < entry.Ingredients.Length; index++)
                {
                    float rowY = (entry.OneIngredient ? 57 : 37) + index * 29;
                    AddMaterial(card, rowY, pins.Width, 28, entry.Ingredients[index], pinCounts);
                }

                y += cardHeight + 8;
            }

            float height = entries.Count > 0 ? y - 8 : 0;
            pins.Root.sizeDelta = new Vector2(PinWidth, Mathf.Min(PinMaxHeight, height + 12));
            pins.SetHeight(height);
            nextCountUpdate = 0;
            UpdatePinButton(pinButton, pinLabel, selectedRecipe);
            UpdatePinButton(craftingPinButton, craftingPinLabel, craftingRecipe);
        }

        public void UpdatePins(bool show, Inventory inventory)
        {
            pins.Root.gameObject.SetActive(show && pinnedIds.Count != 0);
            raycaster.enabled = IsOpen;
            pins.EnableInput(IsOpen);
            if (inventory != null && (IsOpen || pins.Root.gameObject.activeSelf) && Time.unscaledTime >= nextCountUpdate)
                RefreshCounts(inventory);
        }

        public void Dispose()
        {
            Close();
            compendium.Dispose?.Invoke();
            for (int index = 0; index < toolbar.Length; index++)
            {
                if (toolbar[index])
                    toolbar[index].anchoredPosition = originalPositions[index];
            }
            if (bookButton)
                Object.Destroy(bookButton.gameObject);
            if (craftingPinButton)
                Object.Destroy(craftingPinButton.gameObject);
            if (canvas)
                Object.Destroy(canvas.gameObject);
            Object.Destroy(bookSprite);
            Object.Destroy(bookTexture);
        }

        private BookScroll Column(RectTransform panel, string name, float x, float width, float height)
        {
            BookUi.Label(BookUi.Place(name, panel, x + 6, 62, width - 12, 27), bodyStyle, name, 21).color = Gold;
            var root = BookUi.Place(name + " column", panel, x, 90, width, height);
            BookUi.Image(root, ColumnColor);
            return new BookScroll(root, width, true, scrollSensitivity);
        }

        private Image AddRow(BookScroll column, int index, string name, Sprite icon, Action click)
        {
            var rect = BookUi.Place("Entry", column.Content, 0, index * (RowHeight + RowGap), column.Width, RowHeight);
            var background = BookUi.Image(rect, RowColor);
            BookUi.Button(rect, background, click);

            float inset = icon ? 43 : 10;
            if (icon)
                BookUi.Icon(BookUi.Place("Icon", rect, 6, 5, 33, 33), icon);
            BookUi.Label(BookUi.Place("Name", rect, inset, 2, column.Width - inset - 8, RowHeight - 4),
                bodyStyle, name, 19, wrap: true);
            return background;
        }

        private void SelectStation(StationRecipes station, Image row)
        {
            SelectRow(ref selectedStationRow, row);
            BookUi.Clear(recipes.Content);
            selectedRecipeRow = null;
            for (int index = 0; index < station.Recipes.Count; index++)
            {
                var recipe = station.Recipes[index];
                Image recipeRow = null;
                recipeRow = AddRow(recipes, index, recipe.Name, recipe.Item.GetIcon(), () => SelectRecipe(recipe, recipeRow));
                if (index == 0)
                    SelectRecipe(recipe, recipeRow);
            }

            recipes.SetHeight(station.Recipes.Count * (RowHeight + RowGap));
        }

        private void SelectRecipe(BookRecipe recipe, Image row)
        {
            SelectRow(ref selectedRecipeRow, row);
            selectedRecipe = recipe;
            detailCounts.Clear();
            BookUi.Clear(details.Content);

            BookUi.Icon(BookUi.Place("Item icon", details.Content, 9, 9, 56, 56), recipe.Item.GetIcon());
            string name = recipe.Amount > 1 ? $"{recipe.Name} x{recipe.Amount}" : recipe.Name;
            BookUi.Label(BookUi.Place("Item name", details.Content, 76, 5, details.Width - 89, 62),
                bodyStyle, name, 26, wrap: true).color = Gold;
            float y = 76;
            if (recipe.StationLevel > 0)
            {
                y = AddParagraph(details, y, Text.Label($"Station level {recipe.StationLevel}",
                    $"Station de niveau {recipe.StationLevel}"), 19);
            }

            string description = ItemDrop.ItemData.GetTooltip(recipe.Item, 1, true, Game.m_worldLevel, recipe.Amount, false);
            y = AddParagraph(details, y, Text.Localize(description), 19) + 15;
            string heading = recipe.OneIngredient
                ? Text.Label("Ingredients · choose one", "Ingrédients · un au choix")
                : Text.Label("Ingredients", "Ingrédients");
            BookUi.Label(BookUi.Place("Ingredients", details.Content, 10, y, details.Width - 20, 28),
                bodyStyle, heading, 21).color = Gold;
            y += 32;
            foreach (var ingredient in recipe.Ingredients)
            {
                AddMaterial(details.Content, y, details.Width, 38, ingredient, detailCounts);
                y += 39;
            }
            if (recipe.Ingredients.Length == 0)
                y = AddParagraph(details, y, Text.Label("No ingredients", "Aucun ingrédient"), 18);
            details.SetHeight(y + 6);
            nextCountUpdate = 0;
            UpdatePinButton(pinButton, pinLabel, selectedRecipe);
        }

        private void ClearSelection()
        {
            selectedRecipe = null;
            detailCounts.Clear();
            BookUi.Clear(recipes.Content);
            BookUi.Clear(details.Content);
            recipes.SetHeight(0);
            details.SetHeight(0);
            UpdatePinButton(pinButton, pinLabel, selectedRecipe);
        }

        private void UpdatePinButton(RectTransform button, TMP_Text label, BookRecipe recipe)
        {
            button.gameObject.SetActive(recipe != null);
            if (recipe != null)
            {
                label.text = pinnedIds.Contains(recipe.Id)
                    ? Text.Label("Unpin recipe", "Désépingler la recette")
                    : Text.Label("Pin recipe", "Épingler la recette");
            }
        }

        private float AddParagraph(BookScroll column, float y, string text, float size)
        {
            float width = column.Width - 20;
            var rect = BookUi.Place("Text", column.Content, 10, y, width, 0);
            var label = BookUi.Label(rect, bodyStyle, text, size, TextAlignmentOptions.TopLeft, wrap: true);
            label.overflowMode = TextOverflowModes.Overflow;
            float height = Mathf.Ceil(label.GetPreferredValues(text, width, 0).y);
            rect.sizeDelta = new Vector2(width, height);
            return y + height + 6;
        }

        private void AddMaterial(RectTransform parent, float y, float width, float height, Ingredient ingredient,
            List<MaterialCount> counts)
        {
            float iconSize = height - 5;
            BookUi.Icon(BookUi.Place("Ingredient icon", parent, 10, y + 2, iconSize, iconSize), ingredient.Item.GetIcon());
            float start = 16 + iconSize;
            string name = ingredient.Item.m_shared.m_name;
            float fontSize = height > 30 ? 19 : 15;
            BookUi.Label(BookUi.Place("Ingredient name", parent, start, y, width - start - 83, height),
                bodyStyle, Text.Localize(name), fontSize, wrap: true);
            var count = BookUi.Label(BookUi.Place("Owned and required", parent, width - 81, y, 71, height),
                bodyStyle, $"…/{ingredient.Amount}", fontSize, TextAlignmentOptions.Right);
            counts.Add(new MaterialCount(name, ingredient.Amount, count));
        }

        private void RefreshCounts(Inventory inventory)
        {
            if (IsOpen)
                RefreshCounts(inventory, detailCounts);
            RefreshCounts(inventory, pinCounts);
            nextCountUpdate = Time.unscaledTime + 0.25f;
        }

        private static void RefreshCounts(Inventory inventory, List<MaterialCount> counts)
        {
            foreach (var count in counts)
            {
                int owned = inventory.CountItems(count.ItemName, -1, true);
                if (owned == count.Owned)
                    continue;

                count.Owned = owned;
                count.Label.text = $"{owned}/{count.Required}";
                count.Label.color = owned >= count.Required ? EnoughColor : MissingColor;
            }
        }

        private static void SelectRow(ref Image selected, Image row)
        {
            if (selected)
                selected.color = RowColor;
            selected = row;
            row.color = SelectedColor;
        }

        private static RectTransform ChildLabel(RectTransform parent, string name, float inset = 7f)
        {
            var label = BookUi.Rect(name, parent);
            BookUi.Fill(label, inset, 0, inset, 0);
            return label;
        }

        private sealed class MaterialCount
        {
            public readonly string ItemName;
            public readonly int Required;
            public readonly TMP_Text Label;
            public int Owned = -1;

            public MaterialCount(string itemName, int required, TMP_Text label)
            {
                ItemName = itemName;
                Required = required;
                Label = label;
            }
        }
    }
}
