# HUD Manager — Kaldigo fork

A small fork of [HUD Manager](https://github.com/zacharied/FFXIV-Plugin-HudManager), by nebel (previously ascclemens and Necoji). The install identity is HUDManagerFork so Dalamud can list the custom repository version alongside the official catalog. The visible HUD Manager name, /hudman commands, public namespaces, configuration format and existing swapping behaviour are retained. Additions are optional import conversion, Expanded Hotbars Plus sharing, the icon and upstream maintenance.

## Existing settings

Disable the official HUD Manager copy before enabling this fork, since both use the same commands and IPC contracts. On first load, the fork reads the existing HUDManager.json, migrates it through upstream's normal loader, and saves its own HUDManagerFork.json. The original file is never modified. Layout GUIDs, inherited parent links, elements, windows, custom conditions, role switching and preferences are preserved. Once the fork file exists, it is used exclusively; official settings never overwrite it. Invalid or future-schema settings fail visibly without being reset.

Configuration compatibility tests cover legacy assembly-qualified metadata without loading the official plugin assembly. The migration was also verified against the owner's actual complete Main, Tank and Healer configuration before copying it locally. Personal settings are not committed.

## Export and import

Clipboard export now resolves inherited elements and adds a versioned Sharing field recording the current game viewport and actual global UI scale. Export while using the screen settings the layout was authored for. The ordinary saved-layout format is retained, so other HUD Manager builds can ignore the added metadata.

On the receiving computer, open the normal Import dialog, enter a name, enable **Convert clipboard layout to this screen**, and choose Clipboard. The conversion preview reproduces the sender's proportions using both viewport size and actual global UI scale. **Keep imported positions** starts enabled: adjust sizes to reduce overlap without rearranging the shared layout. Older exports need the sender's original resolution and in-game scale entered manually.

Conversion creates a separate saved layout, preserving existing configurations. Apply it through HUD Manager as usual. Visibility, options, normal window positions, Browsingway and CrossUp data are retained; this first version converts HUD element geometry. Window/external-overlay geometry and automatic role conditions are not converted or assigned. No native HUD slot is written by conversion. Existing unconverted imports and slot workflows are retained.

## Expanded Hotbars Plus

If its sharing bridge is loaded, export can **Include Expanded Hotbars Plus bars**. Conversion adjusts those bars with their separate overlay scaling: KamiToolKit cancels game global UI scale for these overlays. Copies retain actions, conditions, extras, anchors and keybinds, start disabled for review and never replace existing bars. Plugins, Encore presets/images and character-specific macros themselves are not transferred. Required unknown extras/conditions fail visibly.

The companion API uses ExpandedHotbarsPlus.Sharing.Version (1), Export.v1, Validate.v1 and Import.v1. It uses bounded string/primitive payloads on the game main thread. HUD Manager calls it directly; Aetherworks is not involved.

## Upstream maintenance

The daily sync workflow follows upstream master using the existing ExpandedHotbars exact-merge preparation, protected-boundary syntax review, branch-tip checks, immutable release actions and missed-dispatch recovery. Configuration, conversion, native activation, dependencies, publishing changes, conflicts and unknown edits require review. Only checked routine changes qualify for automatic merge and release. Actual DLL releases use independent four-part revisions while upstream project versions remain untouched. Releases are development previews. The central DalamudPlugins feed must be registered and verified as part of the same release task; source pushes alone are not installation updates.

Build: `dotnet build HUDManager/HUDManager.csproj -c Release`.
Checks: `dotnet run --project tests/GeometryChecks -c Release`; `python -m unittest discover -s tests -p 'test_*.py' -v`; `dotnet run --project tests/ConfigurationChecks -c Release`; `python tools/check_package.py` after building.

In-game acceptance still needs to cover different resolutions/global scales, inherited layouts, size-only changes, legacy and unconverted imports, and extra-bar copies. A passing build cannot prove native UI appearance.

## Icon

Generated with the imagegen skill, using Aetherworks' icon only as a style reference: charcoal background, rounded border and horizontal #11D197 to #FF00FF gradient. The symbol depicts a status bar, two side panels and three hotbar tiles around an open HUD viewing area. No text or corner insignia. images/hud-manager-original.png retains the generated source; HUDManager/images/icon.png is the 512x512 plugin export. Upstream code credits remain intact.
