# KeybindAtlas 0.1.0

A visual keyboard and shortcut inspection panel for Koikatsu/BepInEx 5, implemented with **MaximumUI 0.5.3**.

## Open and inspect

Press **F10** (a single configurable key) to open the atlas. The live keyboard shows assigned and free keys, definite duplicate bindings, and keys that merit inspection. Click a key to list its uses. Search by plugin, action, section or file name; filter by plugin and risk category. The list at the bottom includes unbound entries.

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
