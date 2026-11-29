# KeybindAtlas 0.3.0

KeybindAtlas is a **native MaximumUI plugin** for Koikatsu / BepInEx 5. The entire interactive window is now constructed from MaximumUI `Window`, `HStack`, `VStack`, `ScrollView`, `SearchBox`, `ComboBox`, `Button` and `VirtualList` widgets. The former custom Unity `OnGUI` overlay has been removed. KeybindAtlas does not draw a competing skin, install an extra input handler, or modify MaximumUI's public SDK.

## Usage

Press **F10** (configurable) to open. The map depicts a physical QWERTY keyboard with a separate extended-keys/numpad page, native clickable keycaps, occupancy and exact-conflict indicators, a searchable action list, and a details panel. Select a key to see its assignments, or search for a plugin/action and select the matching row. On narrow screens the detail panel moves beneath the keyboard; both areas use MaximumUI's native scroll system.

The layout follows the host's Metro Light theme and focus behavior. An exact duplicate is marked with the built-in danger button state, while occupied keys use the primary button state. Possible conflicts and shared main keys appear in the textual details. There is no custom per-key painting or separate Unity IMGUI controls.

## Sources and conflict detection

- Loaded plugins: inspect the actual BepInEx `ConfigEntry<KeyboardShortcut>` and `ConfigEntry<KeyCode>` values, retaining their original owning `ConfigFile`.
- Offline configuration: read only `BepInEx/config/**/*.cfg` entries that explicitly declare `Setting type: KeyboardShortcut` or `KeyCode`, and mark them noneditable.
- Exact duplicates are identical combos on loaded plugins. A bare `KeyCode` may trigger alongside shortcuts sharing its main key. Two regular shortcuts with differing modifiers are not automatically considered definite conflicts.
- Configuration-based scanning does not discover hardcoded `Input.GetKeyDown`, native game controls, scene-specific activation rules, or private hotkey fields.

## Explicit editing

Choose an editable loaded binding, select **手动修改此绑定**, click a keycap to stage a new main key, optionally toggle Ctrl/Shift/Alt, then press **确认保存**. Only this confirmation writes to the original BepInEx setting and saves its configuration file. Offline bindings stay read-only. Unknown or right-side modifier keys are preserved unless the player explicitly clears them.

There is **no automatic conflict resolution, rebind migration, profile override, swapping, or interception of third-party input**. A duplicate can be dangerous if the original key triggers a destructive action; resolve it manually using this tool or the source plugin.

## Example

If JuiceControl's menu shortcut and SkinEffects' “Clear all effects in H scene” are both bound to `Alpha0`, the atlas reports an exact conflict. Neither key is changed automatically.

MaximumUI remains the shared runtime (currently 0.5.3). The Gallery is an independent optional developer plugin, currently opened with **Insert** by default.

## Validation

The repository CI compiles the production assembly, runs managed rule tests, checks source-level MaximumUI integration (including the absence of plugin `OnGUI`), and packages the result. Real Koikatsu mouse focus, window sizing and input routing still require in-game confirmation; a managed test cannot establish that those runtime interactions are perfect.
