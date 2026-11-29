using System;
using System.Collections.Generic;
using System.Globalization;
using MaximumUI;
using UnityEngine;

namespace KeybindAtlas {
    /// <summary>
    /// Native MaximumUI keyboard atlas. Every visible control, keyboard key,
    /// list, scroll container and window is a MaximumUI Widget. Do not use
    /// BaseUnityPlugin.OnGUI or direct UnityEngine.GUI calls here.
    /// </summary>
    internal sealed class AtlasMaximumUIView : View {
        internal AtlasViewModel Model;
        // Deliberately compact: Koikatsu must remain visible behind the editor.
        private const float KeyUnit = 35f;
        private const float KeyGap = 3f;
        private const float KeyHeight = 29f;
        private const float KeyboardWidth = 568f;
        // Set by the Unity host. Pure .NET preview builds must not JIT any
        // Unity Screen internal-call getter inside the production View.Build.
        internal int ViewportWidth = 1200;
        internal int ViewportHeight = 800;
        private const string MountWindowKey = "keybind-atlas-window";
        private bool extraKeys;

        private static readonly string[][] MainRows = {
            new[] { "Escape:1.25", "F1", "F2", "F3", "F4", "F5", "F6",
                "F7", "F8", "F9", "F10", "F11", "F12" },
            new[] { "BackQuote", "Alpha1", "Alpha2", "Alpha3", "Alpha4",
                "Alpha5", "Alpha6", "Alpha7", "Alpha8", "Alpha9", "Alpha0",
                "Minus", "Equals", "Backspace:1.65" },
            new[] { "Tab:1.50", "Q", "W", "E", "R", "T", "Y", "U", "I",
                "O", "P", "LeftBracket", "RightBracket", "Backslash:1.30" },
            new[] { "CapsLock:1.75", "A", "S", "D", "F", "G", "H",
                "J", "K", "L", "Semicolon", "Quote", "Return:1.60" },
            new[] { "LeftShift:2.25", "Z", "X", "C", "V", "B", "N",
                "M", "Comma", "Period", "Slash", "RightShift:2.30" },
            new[] { "LeftControl:1.60", "LeftAlt:1.45", "Space:6.40",
                "RightAlt:1.45", "RightControl:1.60" }
        };

        private static readonly string[][] ExtraRows = {
            new[] { "Insert", "Home", "PageUp", "Delete", "End", "PageDown" },
            new[] { "UpArrow", "LeftArrow", "DownArrow", "RightArrow",
                "Pause", "ScrollLock", "Print" },
            new[] { "Numlock", "KeypadDivide", "KeypadMultiply", "KeypadMinus",
                "Keypad7", "Keypad8", "Keypad9", "KeypadPlus" },
            new[] { "Keypad4", "Keypad5", "Keypad6", "Keypad1", "Keypad2",
                "Keypad3", "Keypad0", "KeypadPeriod", "KeypadEnter" },
            new[] { "Mouse0", "Mouse1", "Mouse2", "Mouse3", "Mouse4", "Mouse5" }
        };

        private static readonly int[] FilterValues = { 0, 1, 2, 3, 4 };
        private static readonly int[] MaskBits = { 2, 1, 4 };
        private static readonly string[] MaskNames = { "Ctrl", "Shift", "Alt" };

        private sealed class KeyData {
            internal readonly Dictionary<int, int> Counts = new Dictionary<int, int>();
            internal readonly Dictionary<int, int> Matches = new Dictionary<int, int>();
            internal readonly Dictionary<int, AtlasRisk> Risks =
                new Dictionary<int, AtlasRisk>();
            internal readonly Dictionary<int, string> Tooltips =
                new Dictionary<int, string>();
        }

        public override Widget Build(BuildContext context) {
            AtlasViewModel m = Model ?? new AtlasViewModel();
            List<AtlasBinding> filtered = m.Visible();
            KeyData keys = BuildData(m, filtered);
            int screenWidth = ViewportWidth > 0 ? ViewportWidth : 1200;
            int screenHeight = ViewportHeight > 0 ? ViewportHeight : 800;
            // Letterboxed KK scenes need stacked native scroll containers.
            bool narrow = screenWidth < 960 || screenHeight < 650;
            bool tiny = screenWidth < 820;
            float windowWidth = Math.Min(920f, Math.Max(560f, screenWidth - 40f));
            float windowHeight = Math.Min(616f, Math.Max(420f, screenHeight - 48f));
            var window = new Window("KeybindAtlas 0.4.0",
                windowWidth, windowHeight, MountWindowKey,
                minWidth: narrow ? 560f : 900f,
                minHeight: narrow ? 420f : 580f, foldable: true,
                closable: true,
                onVisibleChange: visible => {
                    if (!visible && m.Close != null) m.Close();
                }) {
                Translucency = false
            };

            var body = new VStack(6f, "atlas-body") {
                BuildHeader(m, narrow, tiny),
                BuildContextBar(m),
                new Separator("atlas-header-separator"),
                BuildContent(m, filtered, keys, narrow).ExpandHeight().ExpandWidth(),
                new Label(string.IsNullOrEmpty(m.Status) ?
                    "不会自动修改快捷键；游戏与其他插件的 Input 输入仍可能触发。" :
                    m.Status) {
                    Role = LabelRole.Caption, WordWrap = true
                }.Height(28f).ExpandWidth()
            };
            window.Add(body.ExpandHeight().ExpandWidth());
            return window;
        }

        private static KeyData BuildData(AtlasViewModel m, List<AtlasBinding> filtered) {
            KeyData data = new KeyData();
            List<AtlasBinding> eligible = m.ShowOffline ? m.Entries :
                m.Entries.FindAll(b => b.IsLoaded);
            foreach (AtlasBinding b in eligible) {
                if (b.Main <= 0) continue;
                int previous;
                data.Counts.TryGetValue(b.Main, out previous);
                data.Counts[b.Main] = previous + 1;
                string tooltip;
                data.Tooltips.TryGetValue(b.Main, out tooltip);
                string item = (b.PluginName ?? b.PluginId ?? "") +
                    " · " + (b.Action ?? "");
                data.Tooltips[b.Main] = string.IsNullOrEmpty(tooltip) ? item :
                    tooltip.Length < 180 ? tooltip + "\n" + item : tooltip;
                AtlasRisk risk = AtlasRules.MaximumRisk(eligible, b);
                AtlasRisk prior;
                data.Risks.TryGetValue(b.Main, out prior);
                if (risk > prior) data.Risks[b.Main] = risk;
            }
            foreach (AtlasBinding b in filtered) {
                if (b.Main <= 0) continue;
                int previous;
                data.Matches.TryGetValue(b.Main, out previous);
                data.Matches[b.Main] = previous + 1;
            }
            return data;
        }

        private Widget BuildHeader(AtlasViewModel m, bool narrow, bool tiny) {
            Widget search = new SearchBox(m.Search ?? "", m.ChangeSearch, "atlas-search") {
                Placeholder = "搜索插件、操作或快捷键"
            }.Height(32f).ExpandWidth();
            Widget plugin = new ComboBox<string>("", m.Plugin ?? "",
                m.Plugins(), value => string.IsNullOrEmpty(value) ?
                    "全部插件" : value, m.ChangePlugin, "atlas-plugin") {
                MaxVisibleItems = 8
            }.Height(32f).Width(narrow ? 230f : 226f);
            Widget filter = new ComboBox<int>("", m.Filter, FilterValues,
                FilterName, m.ChangeFilter, "atlas-filter") {
                MaxVisibleItems = 5
            }.Height(32f).Width(narrow ? 180f : 184f);

            if (tiny) {
                return new VStack(6f, "atlas-toolbar") {
                    new HStack(8f) {
                        new Label("键位地图") {
                            Role = LabelRole.Subheading
                        }.Width(96f),
                        search
                    }.Height(32f).ExpandWidth(),
                    new HStack(8f) {
                        plugin.Width(220f),
                        filter.Width(170f)
                    }.Height(32f).ExpandWidth(),
                    new HStack(8f) {
                        new Button(extraKeys ? "主键盘" : "扩展键",
                            () => TogglePage(), "atlas-page").Width(88f),
                        new Button("刷新", m.Rescan, "atlas-rescan").Width(72f),
                        new Button("关闭", m.Close, "atlas-close").Width(72f)
                    }.Height(32f).ExpandWidth()
                }.ExpandWidth();
            }
            if (narrow) {
                return new VStack(6f, "atlas-toolbar") {
                    new HStack(8f) {
                        new Label("键位地图") { Role = LabelRole.Subheading }.Width(96f),
                        search
                    }.Height(32f).ExpandWidth(),
                    new HStack(8f) {
                        plugin,
                        filter,
                        new Button(extraKeys ? "主键盘" : "扩展键",
                            () => TogglePage(), "atlas-page").Width(82f).Height(32f),
                        new Button("刷新", m.Rescan, "atlas-rescan").Width(64f).Height(32f),
                        new Button("关闭", m.Close, "atlas-close").Width(64f).Height(32f)
                    }.Height(32f).ExpandWidth()
                }.ExpandWidth();
            }

            return new HStack(8f, "atlas-toolbar") {
                new Label("键位地图") { Role = LabelRole.Subheading }.Width(98f),
                search,
                plugin,
                filter,
                new Button(extraKeys ? "主键盘" : "扩展键",
                    () => TogglePage(), "atlas-page").Width(82f).Height(32f),
                new Button("刷新", m.Rescan, "atlas-rescan").Width(64f).Height(32f),
                new Button("关闭", m.Close, "atlas-close").Width(64f).Height(32f)
            }.Height(32f).ExpandWidth();
        }

        private Widget BuildContextBar(AtlasViewModel m) {
            return new HStack(8f, "atlas-context-bar") {
                new SegmentedControl<int>(m.Page, new[] { 0, 1 },
                    index => index == 0 ? "键盘" : "绑定列表",
                    m.ChangePage, "atlas-view-tabs").Width(190f).Height(30f),
                new Checkbox("包含未加载配置", m.ShowOffline, m.ChangeShowOffline,
                    "atlas-show-offline").Width(150f).Height(30f),
                new Label("当前进程/场景：" +
                    ShortText(string.IsNullOrEmpty(m.Context) ?
                        "未知" : m.Context, 38)) {
                    Role = LabelRole.Caption, WordWrap = false
                }.Height(28f).ExpandWidth()
                    .Tooltip("Unity 场景名称不能证明第三方插件快捷键在当前场景可触发")
            }.Height(32f).ExpandWidth();
        }

        private static string ShortText(string value, int units) {
            if (string.IsNullOrEmpty(value)) return "";
            int width = 0;
            for (int i = 0; i < value.Length; i++) {
                int next = value[i] >= 0x2E80 ? 2 : 1;
                if (width + next > units)
                    return value.Substring(0, i) + "…";
                width += next;
            }
            return value;
        }

        private void TogglePage() {
            extraKeys = !extraKeys;
            MaximumUIRuntime.MarkDirty(this);
        }

        private static string FilterName(int value) {
            switch (value) {
                case 1: return "确定重复";
                case 2: return "可能冲突/离线";
                case 3: return "修饰键不同";
                case 4: return "未绑定";
                default: return "全部绑定";
            }
        }

        private Widget BuildContent(AtlasViewModel m, List<AtlasBinding> filtered,
            KeyData keys, bool narrow) {
            // Do not put a full keyboard, a 200-row list and an editor into
            // the same panel. Only one primary task is visible at a time.
            if (m.Page == 1) return BuildListPage(m, filtered, keys, narrow);

            Widget keyboard = BuildKeyboardPanel(m, filtered, keys);
            Widget details = BuildDetailPanel(m, filtered, keys);
            if (narrow) {
                return new ScrollView("atlas-mobile-scroll") {
                    new VStack(10f) {
                        keyboard.ExpandWidth(),
                        details.MinHeight(220f).ExpandWidth()
                    }.ExpandWidth()
                }.ExpandHeight().ExpandWidth();
            }
            // VStack/ScrollView constructors mark their roots as expanding.
            // Clear that flag for the fixed-width split, or HStack divides
            // the space roughly 50/50 and clips the physical keyboard.
            keyboard.Layout.ExpandWidth = false;
            details.Layout.ExpandWidth = false;
            return new HStack(10f, "atlas-main-content") {
                keyboard.Width(590f).ExpandHeight(),
                details.Width(265f).ExpandHeight()
            }.ExpandHeight().ExpandWidth();
        }

        private Widget BuildListPage(AtlasViewModel m,
            List<AtlasBinding> filtered, KeyData keys, bool narrow) {
            if (narrow) return new ScrollView("atlas-list-narrow-scroll") {
                new VStack(8f) {
                    BuildResults(m, filtered).MinHeight(210f).ExpandWidth(),
                    BuildDetailPanel(m, filtered, keys).MinHeight(220f).ExpandWidth()
                }.ExpandWidth()
            }.ExpandHeight().ExpandWidth();
            Widget list = BuildResults(m, filtered);
            Widget detail = BuildDetailPanel(m, filtered, keys);
            detail.Layout.ExpandWidth = false;
            return new HStack(10f, "atlas-list-content") {
                list.ExpandWidth().ExpandHeight(),
                detail.Width(265f).ExpandHeight()
            }.ExpandHeight().ExpandWidth();
        }

        private Widget BuildKeyboardPanel(AtlasViewModel m,
            List<AtlasBinding> filtered, KeyData keys) {
            return new VStack(10f, "atlas-keyboard-panel") {
                new HStack(8f) {
                    new Label(extraKeys ? "扩展键与鼠标" : "键盘布局") {
                        Role = LabelRole.Subheading
                    }.ExpandWidth(),
                    new Label(m.ShowOffline ?
                        filtered.Count + " / " + m.Entries.Count + " 条配置" :
                        filtered.Count + " 条已加载配置") {
                        Role = LabelRole.Caption
                    }.Width(118f)
                }.Height(28f).ExpandWidth(),
                BuildKeyboard(m, keys),
                new Label("蓝色：已绑定   红色：重复配置   灰色：未绑定") {
                    Role = LabelRole.Caption
                }.Height(24f).ExpandWidth()
            }.ExpandHeight().ExpandWidth();
        }

        private Widget BuildKeyboard(AtlasViewModel m, KeyData data) {
            string[][] rows = extraKeys ? ExtraRows : MainRows;
            var board = new VStack(4f, "atlas-keys-board");
            for (int ri = 0; ri < rows.Length; ri++) {
                HStack row = new HStack(KeyGap, "atlas-row-" + ri);
                foreach (string token in rows[ri]) {
                    string name;
                    float units;
                    int code;
                    if (!ParseKey(token, out name, out units, out code)) continue;
                    int total, matched;
                    data.Counts.TryGetValue(code, out total);
                    data.Matches.TryGetValue(code, out matched);
                    AtlasRisk risk;
                    data.Risks.TryGetValue(code, out risk);
                    bool selected = m.Editing ? m.DraftKey == code : m.SelectedKey == code;
                    // Keep narrow keys legible. Counts belong in the tooltip,
                    // not on top of F1/F12 or other physical key labels.
                    string label = KeyLabel(name);
                    int selectedCode = code;
                    var button = new Button(label,
                        () => { if (m.SelectKey != null) m.SelectKey(selectedCode); },
                        "atlas-key-" + code) {
                        Variant = selected ? ButtonVariant.Primary :
                            risk == AtlasRisk.Exact ? ButtonVariant.Danger :
                            total > 0 && matched > 0 ? ButtonVariant.Primary :
                            ButtonVariant.Default
                    };
                    // Exact conflicts should stay red even while selected unless
                    // explicitly staging a new key.
                    if (risk == AtlasRisk.Exact && !m.Editing && !selected)
                        button.Variant = ButtonVariant.Danger;
                    string tip;
                    data.Tooltips.TryGetValue(code, out tip);
                    button.TooltipText = tip == null ? "未绑定" :
                        total + " 个配置：" + tip;
                    row.Add(button.Width(KeyUnit * units).Height(KeyHeight));
                }
                board.Add(row.Height(KeyHeight));
            }
            return new ScrollView("atlas-keyboard-scroll") {
                board.Width(KeyboardWidth)
            }.Height(extraKeys ? 198f : 206f).ExpandWidth();
        }

        private static bool ParseKey(string token, out string name,
            out float units, out int code) {
            string[] parts = token.Split(':');
            name = parts[0];
            units = 1f;
            code = 0;
            if (parts.Length == 2) {
                float value;
                if (float.TryParse(parts[1], NumberStyles.Float,
                    CultureInfo.InvariantCulture, out value) && value >= 1f)
                    units = value;
            }
            try {
                code = (int)(KeyCode)Enum.Parse(typeof(KeyCode), name);
                return true;
            } catch (ArgumentException) {
                return false;
            }
        }

        private static string KeyLabel(string key) {
            if (key.StartsWith("Alpha", StringComparison.Ordinal))
                return key.Substring(5);
            if (key.StartsWith("Keypad", StringComparison.Ordinal))
                return "N" + key.Substring(6);
            switch (key) {
                case "Escape": return "Esc";
                case "BackQuote": return "`";
                case "Backspace": return "Back";
                case "Return": return "Enter";
                case "CapsLock": return "Caps";
                case "LeftShift": case "RightShift": return "Shift";
                case "LeftControl": case "RightControl": return "Ctrl";
                case "LeftAlt": case "RightAlt": return "Alt";
                case "Space": return "Space";
                case "LeftBracket": return "[";
                case "RightBracket": return "]";
                case "Backslash": return "\\";
                case "Semicolon": return ";";
                case "Quote": return "'";
                case "Comma": return ",";
                case "Period": return ".";
                case "Slash": return "/";
                case "Minus": return "-";
                case "Equals": return "=";
                case "UpArrow": return "↑";
                case "DownArrow": return "↓";
                case "LeftArrow": return "←";
                case "RightArrow": return "→";
                case "PageUp": return "PgUp";
                case "PageDown": return "PgDn";
                default: return key.Length <= 5 ? key : key.Substring(0, 5);
            }
        }

        private Widget BuildResults(AtlasViewModel m, List<AtlasBinding> filtered) {
            if (filtered.Count == 0) return new Label("没有匹配的绑定") {
                Role = LabelRole.Muted
            }.Height(32f).ExpandWidth();
            return new VirtualList(filtered.Count, 36f, index => {
                AtlasBinding item = filtered[index];
                string description = ShortText(
                    (item.PluginName ?? item.PluginId ?? "") + " · " +
                    (item.Action ?? "") + "  [" +
                    AtlasScanner.Shortcut(item) + "]", 56);
                return new Button(description, () => {
                    if (m.SelectBinding != null) m.SelectBinding(item.Id);
                }, "atlas-result-" + item.Id) {
                    Variant = m.SelectedId == item.Id ?
                        ButtonVariant.Primary : ButtonVariant.Quiet
                }.Height(34f).ExpandWidth().Tooltip(item.Description);
            }, "atlas-results") {
                Height = 140f
            }.ExpandWidth();
        }

        private Widget BuildDetailPanel(AtlasViewModel m,
            List<AtlasBinding> filtered, KeyData data) {
            var matching = new List<AtlasBinding>();
            foreach (AtlasBinding b in filtered)
                if (b.Main == m.SelectedKey) matching.Add(b);
            AtlasBinding selected = m.Selected();
            if (selected != null && !filtered.Contains(selected))
                selected = null;
            var body = new VStack(9f, "atlas-detail-content") {
                new Label("按键 " + AtlasScanner.Label(m.SelectedKey)) {
                    Role = LabelRole.Heading
                }.Height(34f).ExpandWidth(),
                new Label(matching.Count + " 条相关设置 · " +
                    RiskName(AtlasRules.MaximumRiskForKey(
                        m.ShowOffline ? m.Entries :
                        m.Entries.FindAll(b => b.IsLoaded), m.SelectedKey))) {
                    Role = LabelRole.Caption, WordWrap = true
                }.Height(36f).ExpandWidth(),
                new Separator("atlas-detail-divider")
            };
            if (matching.Count == 0) {
                body.Add(new Label("没有匹配的绑定。切换筛选或点击其他键帽。") {
                    WordWrap = true, Role = LabelRole.Muted
                }.Height(68f).ExpandWidth());
            } else {
                foreach (AtlasBinding item in matching) {
                    string title = ShortText((item.PluginName ?? "") + " · " +
                        (item.Action ?? ""), 29);
                    body.Add(new Button(title, () => {
                        if (m.SelectBinding != null) m.SelectBinding(item.Id);
                    }, "atlas-detail-" + item.Id) {
                        Variant = item.Id == m.SelectedId ?
                            ButtonVariant.Primary : ButtonVariant.Default
                    }.Height(34f).ExpandWidth().Tooltip(item.Description));
                }
            }

            body.Add(new Separator("atlas-editor-separator"));
            if (selected == null) {
                body.Add(new Label("选择一项操作，才可手动修改绑定。") {
                    Role = LabelRole.Muted, WordWrap = true
                }.Height(56f).ExpandWidth());
            } else {
                body.Add(BuildEditor(m, selected));
            }
            return new ScrollView("atlas-details-scroll") {
                body.ExpandWidth()
            }.ExpandHeight().ExpandWidth();
        }

        private Widget BuildEditor(AtlasViewModel m, AtlasBinding b) {
            var controls = new VStack(8f, "atlas-editor") {
                new Label(b.Action ?? "") {
                    Role = LabelRole.Subheading, WordWrap = true
                }.MinHeight(32f).ExpandWidth(),
                new ValueLabel("当前绑定", AtlasScanner.Shortcut(b)) {
                    LabelWidth = 86f
                }.Height(32f).ExpandWidth()
            };
            if (!m.Editing) {
                controls.Add(new Button(b.Editable ?
                    "手动修改此绑定" : "离线配置不可在线修改",
                    b.Editable ? m.BeginEdit : null, "atlas-edit") {
                    Variant = b.Editable ?
                        ButtonVariant.Primary : ButtonVariant.Default
                }.Enabled(b.Editable).Height(34f).ExpandWidth());
                return controls;
            }
            if (m.DraftMask < 0) {
                controls.Add(new HelpBox(
                    "此绑定包含非标准或右侧修饰键。默认原样保留，只有点击清空才会删除。",
                    HelpBoxType.Warning, "atlas-unknown-modifier").ExpandWidth());
            }
            string staged = m.DraftMask < 0
                ? AtlasScanner.Label(m.DraftKey) + " + 原有特殊修饰键"
                : AtlasScanner.Shortcut(m.DraftKey,
                    b.IsShortcut ?
                    AtlasModifierKeys.FromMask(m.DraftMask) : new int[0]);
            controls.Add(new ValueLabel("暂存", staged) {
                LabelWidth = 56f
            }.Height(34f).ExpandWidth());

            if (m.DraftMask < 0) {
                controls.Add(new Button("清空修饰键", () => {
                    if (m.ChangeMask != null) m.ChangeMask(0);
                }, "atlas-clear-modifier").Height(32f).ExpandWidth());
            } else if (b.IsShortcut) {
                var masks = new HStack(6f, "atlas-modifier-toggles");
                for (int i = 0; i < MaskBits.Length; i++) {
                    int bit = MaskBits[i];
                    bool on = (m.DraftMask & bit) != 0;
                    masks.Add(new Button(MaskNames[i], () => {
                        if (m.ChangeMask != null) m.ChangeMask(m.DraftMask ^ bit);
                    }, "atlas-mod-" + bit) {
                        Variant = on ? ButtonVariant.Primary : ButtonVariant.Default
                    }.Height(32f).ExpandWidth());
                }
                controls.Add(masks.Height(32f).ExpandWidth());
            }
            controls.Add(new Label("点击左侧键帽暂存主键；只有确认保存才会写回原插件配置。") {
                Role = LabelRole.Caption, WordWrap = true
            }.Height(50f).ExpandWidth());
            controls.Add(new HStack(6f, "atlas-save-actions") {
                new Button("解绑", () => {
                    if (m.StageKey != null) m.StageKey(0);
                }, "atlas-unbind").Height(32f).ExpandWidth(),
                new Button("取消", m.Cancel, "atlas-cancel").Height(32f).ExpandWidth(),
                new Button("确认保存", m.Apply, "atlas-save") {
                    Variant = ButtonVariant.Primary
                }.Height(32f).ExpandWidth()
            }.Height(32f).ExpandWidth());
            return controls;
        }

        private static string RiskName(AtlasRisk risk) {
            switch (risk) {
                case AtlasRisk.Exact: return "确定重复";
                case AtlasRisk.PossibleOverlap: return "可能同时触发";
                case AtlasRisk.SharedMain: return "同主键、不同修饰键";
                case AtlasRisk.Offline: return "包含离线配置";
                default: return "没有确认的冲突";
            }
        }
    }
}
