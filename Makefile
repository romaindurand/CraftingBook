MOD_NAME := CraftingBook
PROJECT := $(MOD_NAME).csproj
PLUGIN_SOURCE := Plugin.cs
TEST_PROJECT := tests/CraftingBook.Tests.csproj
DLL := bin/Release/net48/$(MOD_NAME).dll
DESTINATION_DIR := $(BEPINEX_DIR)/plugins/$(MOD_NAME)

.DEFAULT_GOAL := deploy
.PHONY: build deploy test package publish check-env

build: check-env
	dotnet build "$(PROJECT)" -c Release

deploy: build
	mkdir -p "$(DESTINATION_DIR)"
	cp "$(DLL)" "$(DESTINATION_DIR)/$(MOD_NAME).dll"

test:
ifneq ($(strip $(TEST_PROJECT)),)
	dotnet run --project "$(TEST_PROJECT)" -c Release
else
	@echo "No test project configured."
endif

package: build test
	python3 thunderstore/package.py "$(DLL)" "$(PLUGIN_SOURCE)"

publish: package
	@version=$$(python3 -c 'import json; print(json.load(open("thunderstore/manifest.json"))["version_number"])') && \
		tcli publish --config-path thunderstore.toml --file "dist/$(MOD_NAME)-$$version.zip"

check-env:
	@test -f "$(VALHEIM_DIR)/valheim_Data/Managed/assembly_valheim.dll" || (echo "Set VALHEIM_DIR to the Valheim game folder."; exit 2)
	@test -f "$(BEPINEX_DIR)/core/BepInEx.dll" || (echo "Set BEPINEX_DIR to a BepInEx 5 installation."; exit 2)
	@test -f "$(BEPINEX_DIR)/core/0Harmony.dll" || (echo "The BepInEx 5 profile must provide Harmony."; exit 2)
