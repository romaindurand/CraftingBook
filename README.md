# CraftingBook

Open your inventory and click the open book beside the other character icons. The book lists stations on the left, their learned recipes in the middle, and the selected recipe on the right. You can browse away from a station. The book also includes known cooking rack and oven conversions for ingredients you have discovered.

Click **Pin recipe** in the book or beside the Craft tab to track ingredients on the right side of the HUD. The button is available when crafting by hand or at a station. Each ingredient shows the amount you carry and the amount needed for one craft. The pins stay visible when you close the inventory and last for the current world session. Select the recipe in either place and click **Unpin recipe** to remove it. For a long list of pins, open the book and scroll over the cards. The cards hide while you use other inventory panels so they leave room for those controls.

Press **Escape**, click **Close**, or click outside the book to return to the inventory.

## Compatibility

CraftingBook works on its own. With CraftingBook 1.2.1 or later and [MonsterCompendium](https://thunderstore.io/c/valheim/p/romaindurand/MonsterCompendium/) 1.2.0 or later in the same profile, the CraftingBook inventory icon opens a shared panel with **Crafting Book** and **Monster Compendium** tabs.

## Screenshots

**Open the book.** Click the book icon in the inventory.

![CraftingBook icon beside the other inventory tabs](https://raw.githubusercontent.com/romaindurand/CraftingBook/main/docs/screenshots/crafting-book-icon.png)

**Browse recipes.** Select a station and a recipe to see its requirements and ingredients.

![Black Soup selected in the CraftingBook, with station level, food stats, and ingredient counts](https://raw.githubusercontent.com/romaindurand/CraftingBook/main/docs/screenshots/recipe-details.png)

**Pin from a station.** The pin button is also available in the crafting menu.

![Pin recipe button above the Bone Tower Shield recipe at a workbench](https://raw.githubusercontent.com/romaindurand/CraftingBook/main/docs/screenshots/pin-at-workbench.png)

**Track ingredients.** The HUD shows what you have and what you still need.

![Pinned Black Soup recipe with counts for bloodbag, honey, and turnip on the HUD](https://raw.githubusercontent.com/romaindurand/CraftingBook/main/docs/screenshots/pinned-recipe-hud.png)

## Installation

Install BepInExPack Valheim in your profile. In the mod manager, choose **Settings → Import local mod** and select the CraftingBook ZIP. For a manual install, copy `CraftingBook.dll` to `BepInEx/plugins/CraftingBook/`. Restart Valheim after installation.

## Building from source

Set `VALHEIM_DIR` to the game folder and `BEPINEX_DIR` to the profile's BepInEx folder.

- `make build` compiles the Release DLL.
- `make` compiles the plugin and copies it to the configured profile.
- `make package` builds the plugin, runs the tests, and packages the Thunderstore ZIP in `dist/`.
- Run `make publish` with `tcli` installed and your Thunderstore service account token set as `TCLI_AUTH_TOKEN`. The command builds, verifies, and uploads the ZIP using the destinations in `thunderstore.toml`. [Thunderstore CLI authentication](https://github.com/thunderstore-io/thunderstore-cli/wiki#authentication)
