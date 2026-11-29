# KeybindAtlas 0.4.0

A Koikatsu/BepInEx key-binding inspector built entirely with the shared **MaximumUI 0.5.3** widgets and runtime. It uses the existing Metro Dark theme and a compact, movable, resizable in-game window. No separate Unity `OnGUI` renderer or alternate input framework is used.

The default **keyboard** page shows the visual QWERTY map and selected key details. A separate **binding list** page provides searchable rows. Switching pages prevents the large keyboard, entire list and editor from competing for the same space. Keycaps show short physical labels, with detailed assignments available on hover or click; use the extension page for numpad and mouse keys. A narrow screen stacks the detail panel beneath the keyboard with native scrolling rather than overflowing the game viewport.

## What is active in Koikatsu?

The overlay shows the **current process and active Unity scene name**, without guessing that every installed plugin or shortcut works there. **Loaded plugins are visible by default**. An explicit `包含未加载配置` option adds inactive `.cfg` files for reference, clearly flagged as read-only; these files are not evidence that the plugin is running.

A configuration's existence, a plugin being loaded in this process, and the associated hotkey being active in the current Maker/Studio/H/Free H screen are different facts. This inspector cannot infer a third-party plugin's per-scene guards from a BepInEx `KeyboardShortcut` or `KeyCode` alone; duplicates are configuration risks, not guaranteed simultaneous events. **The game and other mods may still respond to `Input.GetKeyDown` while the atlas is open.** Do not assume an overlay suppresses game actions. In particular, Escape is left to Koikatsu rather than being used by this plugin to dismiss the overlay.

## Controls and editing

- **F10**: open/close, configurable. Existing custom bindings are preserved; no migration or automatic conflict fixes.
- **Keyboard / list**: inspect assignments and filter by plugin, action, or risk.
- **Include offline configuration**: optional, read-only inspection of uninstalled/disabled configurations.
- **Manual edit**: choose a loaded editable binding, click a keycap to stage it, optionally choose Ctrl/Shift/Alt, and explicitly confirm. External/right-side modifiers are preserved unless cleared.
- **Refresh**: rescan live BepInEx settings and offline files only when requested or when opening/saving. It no longer scans every four seconds during gameplay.

Only explicit confirmation writes to the original plugin's actual `ConfigEntry` and saves its `ConfigFile`. Offline entries are never edited. Hardcoded `Input.GetKeyDown`, native Koikatsu controls, private plugin hotkey fields and runtime action guards are not fully discoverable.

## Validation

The build checks that the production UI uses MaximumUI and has no plugin-owned `OnGUI`; managed previews exercise compact and narrow configurations with synthetic loaded/offline data. They are previews, not recorded live Koikatsu input. Windows game verification remains necessary for hotkey coexistence, mouse capture, maker/Studio/free-H switching, and window interactions.
