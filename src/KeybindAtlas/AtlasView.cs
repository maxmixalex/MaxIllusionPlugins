using System;
using System.Collections.Generic;
using MaximumUI;
using UnityEngine;

namespace KeybindAtlas {
    internal sealed class AtlasViewModel {
        internal List<AtlasBinding> Entries = new List<AtlasBinding>();
        internal string Search = "", Plugin = "", SelectedId = "", Status = "";
        internal int SelectedKey = (int)KeyCode.Alpha0, Filter, DraftKey, DraftMask;
        internal bool Editing;
        internal Action<int> SelectKey, ChangeFilter, ChangeMask, StageKey;
        internal Action<string> SelectBinding, ChangeSearch, ChangePlugin;
        internal Action BeginEdit, Apply, Cancel, Rescan, Close;

        internal AtlasBinding Selected() {
            foreach (AtlasBinding b in Entries) if (b.Id == SelectedId) return b;
            return null;
        }
        internal List<AtlasBinding> Visible() {
            var items = new List<AtlasBinding>();
            foreach (AtlasBinding b in Entries) {
                bool matches = AtlasRules.Search(b, Search) ||
                    (!string.IsNullOrEmpty(Search) &&
                     AtlasScanner.Shortcut(b).IndexOf(Search,
                         StringComparison.OrdinalIgnoreCase) >= 0);
                if (!matches ||
                    (Plugin.Length > 0 && b.PluginName != Plugin)) continue;
                AtlasRisk risk = AtlasRules.MaximumRisk(Entries, b);
                if (Filter == 1 && risk != AtlasRisk.Exact) continue;
                if (Filter == 2 && risk != AtlasRisk.PossibleOverlap &&
                    risk != AtlasRisk.Offline) continue;
                if (Filter == 3 && risk != AtlasRisk.SharedMain) continue;
                if (Filter == 4 && b.Main > 0) continue;
                items.Add(b);
            }
            return items;
        }
        internal string[] Plugins() {
            var names = new List<string>();
            foreach (AtlasBinding b in Entries)
                if (!string.IsNullOrEmpty(b.PluginName) && !names.Contains(b.PluginName))
                    names.Add(b.PluginName);
            names.Sort(StringComparer.OrdinalIgnoreCase);
            names.Insert(0, "");
            return names.ToArray();
        }
    }

    internal sealed class AtlasView : View {
        internal AtlasViewModel Model = new AtlasViewModel();
        private static readonly string[][] Keys = {
            new[] {"Escape","F1","F2","F3","F4","F5","F6","F7","F8","F9","F10","F11","F12"},
            new[] {"BackQuote","Alpha1","Alpha2","Alpha3","Alpha4","Alpha5","Alpha6","Alpha7","Alpha8","Alpha9","Alpha0","Minus","Equals","Backspace"},
            new[] {"Tab","Q","W","E","R","T","Y","U","I","O","P","LeftBracket","RightBracket","Backslash"},
            new[] {"CapsLock","A","S","D","F","G","H","J","K","L","Semicolon","Quote","Return"},
            new[] {"LeftShift","Z","X","C","V","B","N","M","Comma","Period","Slash","RightShift"},
            new[] {"LeftControl","LeftAlt","Space","RightAlt","RightControl"},
            new[] {"Insert","Home","PageUp","Delete","End","PageDown","UpArrow","LeftArrow","DownArrow","RightArrow"},
            new[] {"Keypad7","Keypad8","Keypad9","Keypad4","Keypad5","Keypad6","Keypad1","Keypad2","Keypad3","Keypad0"},
            new[] {"Mouse0","Mouse1","Mouse2"}
        };

        private static string Risk(AtlasRisk level) {
            if (level == AtlasRisk.Exact) return "确定重复";
            if (level == AtlasRisk.PossibleOverlap) return "可能同时触发";
            if (level == AtlasRisk.Offline) return "涉及未加载配置";
            if (level == AtlasRisk.SharedMain) return "主键相同但修饰键不同";
            return "无已发现冲突";
        }
        private static string FilterText(int value) {
            return value == 1 ? "确定重复" : value == 2 ? "可能冲突/离线" :
                value == 3 ? "仅共享主键" : value == 4 ? "未绑定" : "全部";
        }
        private static string ModText(int mask) {
            string s = "";
            if ((mask & 2) != 0) s += "Ctrl";
            if ((mask & 1) != 0) s += (s.Length > 0 ? " + " : "") + "Shift";
            if ((mask & 4) != 0) s += (s.Length > 0 ? " + " : "") + "Alt";
            return s.Length > 0 ? s : "无修饰键";
        }
        internal static int[] Modifiers(int mask) {
            var result = new List<int>();
            if ((mask & 2) != 0) result.Add((int)KeyCode.LeftControl);
            if ((mask & 1) != 0) result.Add((int)KeyCode.LeftShift);
            if ((mask & 4) != 0) result.Add((int)KeyCode.LeftAlt);
            return result.ToArray();
        }
        private static string DisplayKey(string key) {
            if (key.StartsWith("Alpha")) return key.Substring(5);
            if (key.StartsWith("Keypad")) return "Num" + key.Substring(6);
            if (key == "LeftControl" || key == "RightControl") return "Ctrl";
            if (key == "LeftShift" || key == "RightShift") return "Shift";
            if (key == "LeftAlt" || key == "RightAlt") return "Alt";
            if (key == "Backspace") return "Back";
            if (key == "Escape") return "Esc";
            if (key == "BackQuote") return "Grave";
            return key.Length > 7 ? key.Substring(0, 7) : key;
        }
        private static Widget KeyboardMap(AtlasViewModel m) {
            var panel = new VStack(3f, "atlas-keys");
            for (int i = 0; i < Keys.Length; i++) {
                var row = new HStack(3f, "atlas-row-" + i);
                foreach (string name in Keys[i]) {
                    int code = (int)(KeyCode)Enum.Parse(typeof(KeyCode), name);
                    int uses = 0;
                    foreach (AtlasBinding b in m.Entries)
                        if (b.Main == code) uses++;
                    AtlasRisk risk = AtlasRules.MaximumRiskForKey(m.Entries, code);
                    string label = DisplayKey(name) +
                        (uses > 1 ? "×" + uses : uses == 1 ? "·" : "");
                    if (risk == AtlasRisk.PossibleOverlap ||
                        risk == AtlasRisk.Offline) label += "?";
                    bool selected = code == m.SelectedKey ||
                        (m.Editing && code == m.DraftKey);
                    row.Add(new Button(label, () => {
                        if (m.SelectKey != null) m.SelectKey(code);
                    }, "atlas-key-" + name) {
                        Variant = risk == AtlasRisk.Exact ? ButtonVariant.Danger :
                            selected ? ButtonVariant.Primary :
                            uses > 0 ? ButtonVariant.Default : ButtonVariant.Quiet
                    }.Width(name == "Space" ? 210f : name == "Backspace" ?
                        72f : 47f).Height(31f));
                }
                panel.Add(row.Height(33f));
            }
            panel.Add(new Label("红色 = 重复绑定；? = 风险/离线；· = 有绑定",
                "atlas-legend").Height(26f));
            return new ScrollView("atlas-key-scroll") {
                panel.ExpandWidth()
            }.ExpandWidth().ExpandHeight();
        }

        private static Widget Detail(AtlasViewModel m) {
            var stack = new VStack(4f, "atlas-detail");
            stack.Add(new Label("主键：" + AtlasScanner.Label(m.SelectedKey),
                "atlas-selected-key") { Role = LabelRole.Heading });
            int count = 0;
            foreach (AtlasBinding b in m.Entries) {
                if (b.Main != m.SelectedKey) continue;
                count++;
                stack.Add(new Button(b.PluginName + " / " + b.Action +
                    "\n" + AtlasScanner.Shortcut(b),
                    () => { if (m.SelectBinding != null) m.SelectBinding(b.Id); },
                    "atlas-associated-" + b.Id) {
                    Variant = b.Id == m.SelectedId ?
                        ButtonVariant.Primary : ButtonVariant.Default
                }.ExpandWidth().MinHeight(40f));
            }
            if (count == 0) stack.Add(new Label("此键尚未被已知配置占用。",
                "atlas-key-free") { WordWrap = true });
            stack.Add(new Separator());
            AtlasBinding selected = m.Selected();
            if (selected == null) stack.Add(new Label(
                "从下方动作列表或此键绑定中选择一个条目。",
                "atlas-no-selected-action") { WordWrap = true });
            else {
                stack.Add(new Label(selected.Description,
                    "atlas-selected-action") { WordWrap = true });
                stack.Add(new Label("当前：" + AtlasScanner.Shortcut(selected) +
                    (selected.IsLoaded ? "（运行中）" : "（只有磁盘配置）"),
                    "atlas-current") { WordWrap = true });
                stack.Add(new Label("判断：" +
                    Risk(AtlasRules.MaximumRisk(m.Entries, selected)),
                    "atlas-risk") { WordWrap = true });
                if (!m.Editing) {
                    stack.Add(new Button("手动修改", m.BeginEdit,
                        "atlas-begin-edit").Enabled(selected.Editable)
                        .ExpandWidth().Height(34f));
                } else {
                    stack.Add(new Label("待保存：" + AtlasScanner.Shortcut(
                        m.DraftKey, selected.IsShortcut ?
                        Modifiers(m.DraftMask) : new int[0]) +
                        "。点击键盘选择新主键，再明确保存。",
                        "atlas-draft") { WordWrap = true }.MinHeight(52f));
                    stack.Add(new ComboBox<int>("修饰键", m.DraftMask,
                        new[] {0,1,2,3,4,5,6,7}, ModText,
                        m.ChangeMask, "atlas-mods")
                        .Enabled(selected.IsShortcut).ExpandWidth().Height(34f));
                    stack.Add(new HStack(4f) {
                        new Button("解绑", () => {
                            if (m.StageKey != null) m.StageKey(0);
                        }, "atlas-unbind").ExpandWidth(),
                        new Button("取消", m.Cancel, "atlas-cancel").ExpandWidth()
                    }.Height(32f));
                    stack.Add(new Button("确认保存（会修改原插件配置）",
                        m.Apply, "atlas-apply") { Variant = ButtonVariant.Primary }
                        .ExpandWidth().Height(36f));
                }
            }
            return new ScrollView("atlas-detail-scroll") {
                stack.ExpandWidth()
            }.Width(340f).ExpandHeight();
        }

        public override Widget Build(BuildContext context) {
            AtlasViewModel m = Model;
            List<AtlasBinding> visible = m.Visible();
            var list = new VirtualList(visible.Count, 33f, i => {
                AtlasBinding b = visible[i];
                AtlasRisk risk = AtlasRules.MaximumRisk(m.Entries, b);
                return new Button((b.IsLoaded ? "" : "[仅配置] ") +
                    b.PluginName + " / " + b.Action + "  [" +
                    AtlasScanner.Shortcut(b) + "] " + Risk(risk),
                    () => { if (m.SelectBinding != null) m.SelectBinding(b.Id); },
                    "atlas-list-" + b.Id) {
                    Variant = b.Id == m.SelectedId ? ButtonVariant.Primary :
                        risk == AtlasRisk.Exact ? ButtonVariant.Danger :
                        ButtonVariant.Default
                }.ExpandWidth().Height(31f);
            }, "atlas-list") { Height = 0f };
            var window = new Window("KeybindAtlas 0.1.0", 1100f, 750f,
                key: "atlas-window", minWidth: 890f, minHeight: 610f,
                closable: true, onVisibleChange: v => {
                    if (!v && m.Close != null) m.Close();
                });
            window.Add(new VStack(6f, "atlas-root") {
                new HStack(5f) {
                    new TextField(m.Search, m.ChangeSearch, "atlas-search") {
                        Placeholder = "搜索插件、动作、分类、配置文件", MaxLength = 120
                    }.ExpandWidth().Height(34f),
                    new ComboBox<int>("状态",m.Filter,new[]{0,1,2,3,4},
                        FilterText,m.ChangeFilter,"atlas-filter")
                        .Width(210f).Height(34f),
                    new Button("扫描",m.Rescan,"atlas-rescan").Width(70f).Height(34f),
                    new Button("关闭",m.Close,"atlas-close").Width(70f).Height(34f)
                }.ExpandWidth().Height(36f),
                new ComboBox<string>("按插件筛选",m.Plugin,m.Plugins(),
                    s => string.IsNullOrEmpty(s) ? "全部" : s,
                    m.ChangePlugin,"atlas-plugin").ExpandWidth().Height(32f),
                new HStack(7f) {
                    KeyboardMap(m),
                    Detail(m)
                }.ExpandWidth().ExpandHeight(),
                new Label("绑定列表：" + visible.Count +
                    "；只识别 BepInEx 公开配置，硬编码 GetKeyDown 不保证可发现。",
                    "atlas-info") { WordWrap = true }.MinHeight(25f),
                list.ExpandWidth().Height(155f),
                new Label(m.Status ?? "", "atlas-status") {
                    WordWrap = true
                }.MinHeight(25f)
            }.ExpandWidth().ExpandHeight());
            return window;
        }
    }
}
