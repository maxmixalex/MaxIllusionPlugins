# KeybindAtlas 0.2.1

A full-screen visual keyboard and shortcut inspection overlay for Koikatsu/BepInEx 5. The plugin continues to ship with MaximumUI 0.5.3 but draws the keyboard itself in Unity IMGUI instead of squeezing approximately 80 native MaximumUI button widgets into a half-width scroll pane. The shared MaximumUI SDK and its performance optimizations remain untouched.

## Open and inspect

Press **F10** (a single configurable key) to open the atlas. The dark, centered keyboard now uses separate full-size keycaps, blue active keys, red exact conflicts, amber possible conflicts, and muted outlines for configuration-only inactive keys. Up to eight **readable labeled connectors** are displayed above and below the map; use the previous/next controls to page through more, or filter by plugin to narrow it to a useful group. Hover a key for a compact tooltip; click to show all its assigned actions in the right-hand detail rail. Click a key to list its uses. Search by plugin, action, section or file name; filter by plugin and risk category. The list at the bottom includes unbound entries.

Sources:
- Running plugins: discover their actual BepInEx \`ConfigEntry<KeyboardShortcut>\` and \`ConfigEntry<KeyCode>\` and retain the real owning ConfigFile.
- Installed \`BepInEx/config/**/*.cfg\` whose plugin is not loaded: parse only entries that explicitly declare \`Setting type: KeyboardShortcut\` or \`KeyCode\`. They are **read-only and marked "仅配置"**; their presence is not evidence that the plugin is active.
- Does not detect hardcoded \`Input.GetKeyDown\`, private configuration fields, game-native inputs, or shortcuts not expressed in BepInEx configuration. Cannot prevent other plugins from receiving hotkeys.

Risk labels: \`确定重复\` when the full combo is identical; \`可能同时触发\` when one plugin uses a bare \`KeyCode\` and another uses the same main key; \`主键相同但修饰键不同\` is **not** automatically a conflict for two ordinary BepInEx \`KeyboardShortcut\` settings. Runtime context/scene can also prevent simultaneous activation.

## Editing — explicit only

Choose a running, editable action, click **手动修改**, choose a new main key on the keyboard, optionally choose no modifiers or a simple Ctrl/Shift/Alt combination, and click **确认保存（会修改原插件配置）**. For \`KeyCode\`-only bindings no modifiers are allowed. All changes stay staged until this click, and cancellation does not save. Changes are made through the original BepInEx ConfigEntry and saved to the original ConfigFile.

Changing the binding in Atlas does not itself suppress that key in other plugins, so do not use potentially destructive keys while they are still configured elsewhere. For unsupported or offline entries use their original config interface.

**No automatic shortcut migration, conflict resolution, swapping, priority rewriting, profile import/export or global input interception.**

## First test case

\`JuiceControl / General / Show menu = Alpha0\` and \`Additional Skin Effects / Effects / Clear all effects in H scene = Alpha0\` should be displayed as a **definite duplicate** when both plugins are active. The user may choose either action and rebind it manually; the atlas never changes it without confirmation.

## 0.2.0 visual redesign (reference comparison)

The original 0.1.0 layout was unusable at the reported 1098 × 745 viewport: a 2/3-width HStack tried to fit more than 13 keys per row, overflow-clipping the left edge and labels, while an unbounded 217-item list competed for vertical space. This is a **layout defect**, not a font problem.

0.2.0 uses a single fixed virtual 1280×720 canvas uniformly scaled to the current viewport, so both labels and key geometry scale consistently. The keys have minimum virtual widths of 45px and cannot overlap. The list is replaced by labeled leader lines (8 per page) and an action detail rail. Main keyboard and extra keys/numpad/mouse are separate views. Search supports plugin, action, and shortcut text. Visual sorting is informational; only clicking the **confirm save** button can write another plugin's original ConfigEntry.

Gallery is a separate optional plugin, now **0.5.1**. Its previous F10 default moves one time to **Insert** on upgrade to avoid KeybindAtlas's F10. This is a user-requested one-time Gallery shortcut migration, not automatic conflict resolution.

## 0.2.1 interaction and repaint corrections

The right detail pane now follows the same search/plugin/conflict filter as the keyboard: an action excluded from the current filter can no longer be edited accidentally through a stale selection. Keycap captions, tooltips, occupied-key membership and paged leader contents are cached per data snapshot rather than rebuilt for every IMGUI event, limiting allocations during high refresh. Unfamiliar or right-side modifiers are shown as preserved until the player explicitly chooses to clear them; no automatic remapping occurs.
