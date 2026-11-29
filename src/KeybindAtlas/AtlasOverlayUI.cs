using System;
using System.Collections.Generic;
using UnityEngine;

namespace KeybindAtlas {
    /// <summary>
    /// Purpose-built full-screen visual map. MaximumUI remains unchanged:
    /// a normal widget stack could not fit a 104-key map and long captions
    /// inside its narrow scroll pane without overlapping controls.
    /// Draws the native Koikatsu OnGUI surface using bounded screen-space
    /// geometry, while reusing AtlasViewModel's explicit editing callbacks.
    /// No textures or third-party atlas artwork is included.
    /// </summary>
    internal sealed class AtlasOverlayUI {
        internal AtlasViewModel Model;
        internal bool TextEditing { get; private set; }

        private const float DesignWidth = 1280f;
        private const float DesignHeight = 720f;
        private const float KeyboardX = 41f;
        private const float KeyboardY = 216f;
        private const float KeyUnit = 45f;
        private const float Gap = 4f;
        private const float KeyHeight = 35f;

        private static readonly Color Back = C(11, 15, 23);
        private static readonly Color Panel = C(22, 29, 41);
        private static readonly Color Pane2 = C(27, 36, 51);
        private static readonly Color Border = C(55, 68, 86);
        private static readonly Color White = C(234, 241, 249);
        private static readonly Color Dim = C(157, 174, 195);
        private static readonly Color Blue = C(23, 107, 205);
        private static readonly Color BlueLight = C(54, 151, 252);
        private static readonly Color Conflict = C(177, 58, 79);
        private static readonly Color Amber = C(197, 139, 47);
        private static readonly Color Empty = C(46, 55, 70);
        private static readonly Color LineColor = new Color(.38f, .53f, .70f, .48f);
        private static readonly Color AccentLine = C(91, 170, 246, 165);
        private static readonly GUIStyle Bare = GUIStyle.none;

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
            new[] { "Insert", "Home", "PageUp", "Delete", "End",
                "PageDown", "UpArrow", "LeftArrow", "DownArrow", "RightArrow" },
            new[] { "Numlock", "KeypadDivide", "KeypadMultiply", "KeypadMinus",
                "Keypad7", "Keypad8", "Keypad9", "KeypadPlus" },
            new[] { "Keypad4", "Keypad5", "Keypad6", "Keypad1",
                "Keypad2", "Keypad3", "Keypad0", "KeypadPeriod", "KeypadEnter" },
            new[] { "Mouse0", "Mouse1", "Mouse2", "Mouse3", "Mouse4",
                "Mouse5", "Pause", "ScrollLock", "Print" }
        };

        private struct KeyShape {
            internal int Code;
            internal string Name;
            internal Rect Rect;
        }
        private readonly List<KeyShape> mainKeys = new List<KeyShape>();
        private readonly List<KeyShape> extraKeys = new List<KeyShape>();
        private readonly Dictionary<int, KeyShape> locations =
            new Dictionary<int, KeyShape>();
        private readonly Dictionary<int, int> counts = new Dictionary<int, int>();
        private readonly Dictionary<int, int> onlineCounts = new Dictionary<int, int>();
        private readonly Dictionary<int, AtlasRisk> riskByKey =
            new Dictionary<int, AtlasRisk>();
        private List<AtlasBinding> focused = new List<AtlasBinding>();
        private GUIStyle mainLabel, mutedLabel, centeredLabel, tinyLabel,
            headingLabel, textInput, titleLabel;
        private Font atlasFont;
        private bool extraPage, pluginMenu, stylesReady;
        private int calloutPage;
        private string calloutScope = "";
        private readonly Dictionary<int,string> keyTooltips = new Dictionary<int,string>();
        private readonly Dictionary<int, GUIContent> keyContents =
            new Dictionary<int, GUIContent>();
        private readonly Dictionary<int, string> keyLabels =
            new Dictionary<int, string>();
        private readonly HashSet<int> focusedKeys = new HashSet<int>();
        private readonly List<AtlasBinding> sidebarMatches = new List<AtlasBinding>();
        private readonly List<AtlasBinding> calloutMatches = new List<AtlasBinding>();
        private static readonly GUIContent EmptyKeyContent =
            new GUIContent("", "未绑定");
        private int pluginPage, bindingPage, previousSelectionKey = -1;
        private AtlasViewModel previousModel;
        private bool previousExtraPage;

        private static Color C(byte r, byte g, byte b, byte a = 255) {
            return new Color32(r, g, b, a);
        }

        internal AtlasOverlayUI() {
            MakeKeys(MainRows, mainKeys, KeyboardX, KeyboardY, 43f);
            MakeKeys(ExtraRows, extraKeys, KeyboardX + 65f, KeyboardY + 50f, 54f);
        }

        private static void MakeKeys(string[][] source, List<KeyShape> result,
            float left, float top, float rowPitch) {
            for (int row = 0; row < source.Length; row++) {
                float x = left;
                foreach (string token in source[row]) {
                    string[] parts = token.Split(':');
                    KeyCode value;
                    try { value = (KeyCode)Enum.Parse(typeof(KeyCode), parts[0]); }
                    catch { continue; } // Unknown game/key layouts are simply omitted.
                    float units = 1f;
                    if (parts.Length == 2)
                        float.TryParse(parts[1],
                            System.Globalization.NumberStyles.Float,
                            System.Globalization.CultureInfo.InvariantCulture, out units);
                    if (units < 1f) units = 1f;
                    float width = units * KeyUnit;
                    result.Add(new KeyShape {
                        Code = (int)value, Name = parts[0],
                        Rect = new Rect(x, top + row * rowPitch, width, KeyHeight)
                    });
                    x += width + Gap;
                }
            }
        }

        private void SetupStyles() {
            if (stylesReady && mainLabel != null) return;
            try {
                atlasFont = Font.CreateDynamicFontFromOSFont(new[] {
                    "Segoe UI", "Microsoft YaHei UI", "Microsoft YaHei",
                    "Yu Gothic UI", "Meiryo", "Noto Sans CJK SC", "Arial"
                }, 16);
                if (atlasFont != null)
                    atlasFont.hideFlags = HideFlags.HideAndDontSave;
            } catch (Exception) { atlasFont = null; }
            mainLabel = LabelStyle(15, TextAnchor.MiddleLeft, White);
            mutedLabel = LabelStyle(12, TextAnchor.MiddleLeft, Dim);
            centeredLabel = LabelStyle(15, TextAnchor.MiddleCenter, White);
            tinyLabel = LabelStyle(11, TextAnchor.MiddleCenter, White);
            headingLabel = LabelStyle(21, TextAnchor.MiddleLeft, White);
            titleLabel = LabelStyle(25, TextAnchor.MiddleLeft, White);
            textInput = new GUIStyle(GUI.skin.textField);
            textInput.fontSize = 15;
            textInput.alignment = TextAnchor.MiddleLeft;
            textInput.padding = new RectOffset(11, 7, 3, 3);
            textInput.normal.background = null;
            textInput.focused.background = null;
            textInput.hover.background = null;
            textInput.active.background = null;
            textInput.normal.textColor = White;
            textInput.focused.textColor = White;
            textInput.hover.textColor = White;
            if (atlasFont != null) {
                mainLabel.font = mutedLabel.font =
                    centeredLabel.font = tinyLabel.font =
                    headingLabel.font = titleLabel.font =
                    textInput.font = atlasFont;
            }
            stylesReady = true;
        }

        private static GUIStyle LabelStyle(int size, TextAnchor align, Color color) {
            var style = new GUIStyle(GUI.skin.label) {
                fontSize = size, alignment = align, wordWrap = false,
                richText = false, clipping = TextClipping.Clip
            };
            style.normal.textColor = color;
            return style;
        }

        private static void Fill(Rect r, Color color) {
            Color old = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(r, Texture2D.whiteTexture);
            GUI.color = old;
        }

        private static void Outline(Rect r, Color color, float width = 1f) {
            Fill(new Rect(r.x, r.y, r.width, width), color);
            Fill(new Rect(r.x, r.yMax - width, r.width, width), color);
            Fill(new Rect(r.x, r.y, width, r.height), color);
            Fill(new Rect(r.xMax - width, r.y, width, r.height), color);
        }

        private static void Segment(float x1, float y1, float x2, float y2, Color color) {
            if (Mathf.Abs(x1 - x2) < .1f)
                Fill(new Rect(x1, Mathf.Min(y1, y2), 1f, Mathf.Max(1f, Mathf.Abs(y2-y1))), color);
            else if (Mathf.Abs(y1 - y2) < .1f)
                Fill(new Rect(Mathf.Min(x1,x2), y1, Mathf.Max(1f, Mathf.Abs(x2-x1)), 1f), color);
        }

        private void Caption(Rect r, string text, GUIStyle style) {
            GUI.Label(r, text ?? "", style);
        }

        private static string Cut(string s, int max) {
            // One CJK ideograph takes roughly twice the space of a short
            // Latin glyph. Trim by displayed width, not source characters,
            // so Chinese labels do not clip into adjacent keyboard boxes.
            if (string.IsNullOrEmpty(s)) return "";
            int width = 0;
            for (int i = 0; i < s.Length; i++) {
                width += s[i] >= 0x2E80 ? 2 : 1;
                if (width >= max && i < s.Length - 1)
                    return s.Substring(0, i) + "…";
            }
            return s;
        }

        internal void Dispose() {
            if (atlasFont != null) UnityEngine.Object.Destroy(atlasFont);
            atlasFont = null;
            stylesReady = false;
        }

        private bool Click(Rect r, string text, Color background, bool selected = false,
            int size = 14) {
            Fill(r, background);
            Outline(r, selected ? BlueLight : Border, selected ? 2f : 1f);
            if (size == 14)
                Caption(r, text, centeredLabel);
            else
                Caption(r, text, tinyLabel);
            return GUI.Button(r, GUIContent.none, Bare);
        }

        private void Recalculate(AtlasViewModel m) {
            if (object.ReferenceEquals(previousModel, m) &&
                previousExtraPage == extraPage) return;
            previousModel = m;
            previousExtraPage = extraPage;
            counts.Clear();
            onlineCounts.Clear();
            riskByKey.Clear();
            keyTooltips.Clear();
            keyContents.Clear();
            keyLabels.Clear();
            focusedKeys.Clear();
            sidebarMatches.Clear();
            calloutMatches.Clear();
            focused = m.Visible();
            foreach (AtlasBinding entry in focused) {
                if (entry.Main <= 0) continue;
                focusedKeys.Add(entry.Main);
                if (entry.Main == m.SelectedKey) sidebarMatches.Add(entry);
            }
            string newScope = m.Search + "|" + m.Plugin + "|" +
                m.Filter + "|" + extraPage;
            if (newScope != calloutScope) {
                calloutScope = newScope;
                calloutPage = 0;
            }
            foreach (AtlasBinding a in m.Entries) {
                if (a.Main <= 0) continue;
                int count; counts.TryGetValue(a.Main, out count);
                counts[a.Main] = count + 1;
                if (a.IsLoaded) {
                    int online;
                    onlineCounts.TryGetValue(a.Main, out online);
                    onlineCounts[a.Main] = online + 1;
                }
            }
            foreach (AtlasBinding a in m.Entries) {
                if (a.Main <= 0) continue;
                string priorTooltip;
                keyTooltips.TryGetValue(a.Main, out priorTooltip);
                if (string.IsNullOrEmpty(priorTooltip))
                    keyTooltips[a.Main] = a.PluginName + " · " + a.Action;
                else if (priorTooltip.Length < 138)
                    keyTooltips[a.Main] = priorTooltip + " | " +
                        a.PluginName + " · " + a.Action;
                AtlasRisk worst = AtlasRules.MaximumRisk(m.Entries, a);
                AtlasRisk prior;
                riskByKey.TryGetValue(a.Main, out prior);
                if (worst > prior) riskByKey[a.Main] = worst;
            }
            foreach (KeyShape key in mainKeys) CacheKey(key);
            foreach (KeyShape key in extraKeys) CacheKey(key);
            List<KeyShape> mapped = extraPage ? extraKeys : mainKeys;
            // Pin the currently selected key before other labeled leaders.
            foreach (AtlasBinding entry in focused)
                if (entry.Main == m.SelectedKey &&
                    IsMappedCode(mapped, entry.Main))
                    calloutMatches.Add(entry);
            foreach (AtlasBinding entry in focused)
                if (entry.Main != m.SelectedKey &&
                    IsMappedCode(mapped, entry.Main))
                    calloutMatches.Add(entry);
        }

        private void CacheKey(KeyShape key) {
            int count = Count(key.Code);
            string label = Name(key.Name);
            if (count > 1) label += " ×" + count;
            else if (count == 1) label += " •";
            keyLabels[key.Code] = label;
            string tooltip;
            keyTooltips.TryGetValue(key.Code, out tooltip);
            keyContents[key.Code] = string.IsNullOrEmpty(tooltip)
                ? EmptyKeyContent : new GUIContent("", tooltip);
        }

        private int Count(int main) {
            int result;
            return counts.TryGetValue(main, out result) ? result : 0;
        }

        private bool HasLoaded(int main) {
            int count;
            return onlineCounts.TryGetValue(main, out count) && count > 0;
        }

        private AtlasRisk Risk(int main) {
            AtlasRisk value;
            return riskByKey.TryGetValue(main, out value) ? value : AtlasRisk.None;
        }

        private static string Name(string key) {
            if (key.StartsWith("Alpha")) return key.Substring(5);
            if (key.StartsWith("Keypad")) return "N" + key.Substring(6);
            switch (key) {
                case "Escape": return "ESC";
                case "BackQuote": return "`";
                case "Backspace": return "BKSP";
                case "Tab": return "TAB";
                case "Minus": return "-";
                case "Equals": return "=";
                case "LeftBracket": return "[";
                case "RightBracket": return "]";
                case "Backslash": return "\\";
                case "Semicolon": return ";";
                case "Quote": return "'";
                case "Comma": return ",";
                case "Period": return ".";
                case "Slash": return "/";
                case "Insert": return "INS";
                case "Delete": return "DEL";
                case "Home": return "HOME";
                case "End": return "END";
                case "Numlock": return "NUM";
                case "KeypadDivide": return "N/";
                case "KeypadMultiply": return "N*";
                case "KeypadMinus": return "N-";
                case "KeypadPlus": return "N+";
                case "KeypadPeriod": return "N.";
                case "KeypadEnter": return "N↵";
                case "LeftControl": case "RightControl": return "CTRL";
                case "LeftShift": case "RightShift": return "SHIFT";
                case "LeftAlt": case "RightAlt": return "ALT";
                case "CapsLock": return "CAPS";
                case "Return": return "ENTER";
                case "Space": return "SPACE";
                case "PageUp": return "PGUP";
                case "PageDown": return "PGDN";
                case "LeftArrow": return "←";
                case "RightArrow": return "→";
                case "UpArrow": return "↑";
                case "DownArrow": return "↓";
                case "Mouse0": return "LMB";
                case "Mouse1": return "RMB";
                case "Mouse2": return "MMB";
                default: return key.Length > 5 ? key.Substring(0, 5) : key;
            }
        }

        private static string RiskText(AtlasRisk risk) {
            switch (risk) {
                case AtlasRisk.Exact: return "确定重复";
                case AtlasRisk.PossibleOverlap: return "可能同时触发";
                case AtlasRisk.SharedMain: return "相同主键，不同修饰键";
                case AtlasRisk.Offline: return "包含离线配置";
                default: return "未发现冲突";
            }
        }

        private static string ShortBinding(AtlasBinding entry) {
            if (entry == null) return "未绑定";
            return AtlasScanner.Shortcut(entry);
        }

        private void DrawKey(KeyShape shape, AtlasViewModel m) {
            int n = Count(shape.Code);
            bool highlighted = focusedKeys.Contains(shape.Code);
            bool selected = (m.Editing && m.DraftKey == shape.Code) ||
                (!m.Editing && m.SelectedKey == shape.Code);
            AtlasRisk risk = Risk(shape.Code);
            Color color = n == 0 ? Empty :
                !HasLoaded(shape.Code) ? C(52, 59, 72) :
                risk == AtlasRisk.Exact ? Conflict :
                risk == AtlasRisk.PossibleOverlap ? Amber : Blue;
            if (!highlighted && focused.Count > 0 &&
                (!string.IsNullOrEmpty(m.Search) || m.Plugin.Length > 0))
                color = Color.Lerp(Empty, color, .21f);
            if (selected) color = BlueLight;
            Rect r = shape.Rect;
            Fill(new Rect(r.x+1f, r.y+3f, r.width, r.height), C(5, 8, 14));
            Fill(r, color);
            Outline(r, selected ? White :
                n > 0 && !HasLoaded(shape.Code) ? Amber :
                C(83, 98, 116), selected ? 2f : 1f);
            string label;
            if (!keyLabels.TryGetValue(shape.Code, out label))
                label = Name(shape.Name);
            GUI.Label(r, label, label.Length > 7 ? tinyLabel : centeredLabel);
            GUIContent content;
            if (!keyContents.TryGetValue(shape.Code, out content))
                content = EmptyKeyContent;
            if (GUI.Button(r, content, Bare) &&
                m.SelectKey != null) m.SelectKey(shape.Code);
        }

        private static bool IsMapped(List<KeyShape> list, int key, out Rect rect) {
            foreach (KeyShape shape in list)
                if (shape.Code == key) { rect = shape.Rect; return true; }
            rect = new Rect();
            return false;
        }

        private void DrawKeyboard(AtlasViewModel m) {
            Rect housing = new Rect(27, 200, 850, 326);
            Fill(housing, Panel);
            Outline(housing, Border);
            Caption(new Rect(43,202,620,19), extraPage ?
                "EXPANDED KEYS / NUMPAD · 点击键以查看绑定" :
                "MAIN KEYBOARD / QWERTY · 点击键以查看绑定",
                mutedLabel);
            List<KeyShape> keys = extraPage ? extraKeys : mainKeys;
            foreach (KeyShape shape in keys) DrawKey(shape, m);
        }

        private static bool IsMappedCode(List<KeyShape> keys, int code) {
            foreach (KeyShape k in keys) if (k.Code == code) return true;
            return false;
        }

        private void DrawCallouts(AtlasViewModel m) {
            int total = calloutMatches.Count;
            calloutPage = Mathf.Clamp(calloutPage, 0,
                Math.Max(0, (total - 1) / 8));
            int start = calloutPage * 8;
            int pageCount = Math.Min(8, total - start);
            List<KeyShape> keys = extraPage ? extraKeys : mainKeys;
            for (int i = 0; i < pageCount; i++) {
                AtlasBinding b = calloutMatches[start + i];
                Rect target;
                if (!IsMapped(keys, b.Main, out target)) continue;
                bool top = i < 4;
                int column = top ? i : i - 4;
                Rect card = new Rect(43f + column * 207f,
                    top ? 121f : 549f, 195f, 53f);
                Color stroke = b.Main == m.SelectedKey ?
                    AccentLine : LineColor;
                float mx = card.center.x;
                float edge = top ? card.yMax : card.yMin;
                float bridge = top ? 190f + column * 2f :
                    537f - column * 2f;
                float tx = target.center.x;
                float ty = top ? target.yMin : target.yMax;
                Segment(mx, edge, mx, bridge, stroke);
                Segment(mx, bridge, tx, bridge, stroke);
                Segment(tx, bridge, tx, ty, stroke);
                Fill(new Rect(tx-2f,ty-2f,4f,4f), stroke);
                Fill(card, C(29, 39, 54));
                Outline(card, b.Main == m.SelectedKey ?
                    BlueLight : Border);
                Caption(new Rect(card.x+8,card.y+5,card.width-16,20),
                    Cut(b.Action,23), mainLabel);
                Caption(new Rect(card.x+8,card.y+28,card.width-16,16),
                    Cut(b.PluginName,23), mutedLabel);
                if (GUI.Button(card, GUIContent.none, Bare) &&
                    m.SelectBinding != null) m.SelectBinding(b.Id);
            }
            if (total > pageCount) {
                Caption(new Rect(43,627,545,22),
                    "地图第 " + (calloutPage + 1) + " / " +
                    ((total + 7) / 8) + " 页 · 其余绑定也能点击键帽查看。",
                    mutedLabel);
                if (Click(new Rect(631,624,102,29), "上一组", Pane2) &&
                    calloutPage > 0) calloutPage--;
                if (Click(new Rect(741,624,102,29), "下一组", Pane2) &&
                    (calloutPage + 1) * 8 < total) calloutPage++;
            }
        }

        private void DrawPill(Rect r, string name, Color color) {
            Fill(r, color);
            Caption(r, name, tinyLabel);
        }

        private void DrawHeader(AtlasViewModel m) {
            Caption(new Rect(28,11,300,38), "KEYBIND  ATLAS", titleLabel);
            Caption(new Rect(29,44,400,22),
                "键位地图  /  可视化 · 冲突 · 手动改键", mutedLabel);
            Rect searchRect = new Rect(422,19,365,38);
            Fill(searchRect, Panel);
            Outline(searchRect, Border);
            GUI.SetNextControlName("keybindatlas-search");
            string search = GUI.TextField(searchRect, m.Search, textInput);
            TextEditing = GUI.GetNameOfFocusedControl() == "keybindatlas-search";
            if (search != m.Search && m.ChangeSearch != null)
                m.ChangeSearch(search);
            if (search.Length == 0)
                Caption(new Rect(searchRect.x+11,searchRect.y+2,341,31),
                    "搜索插件、动作、键位...", mutedLabel);
            if (Click(new Rect(800,19,172,38),
                "筛选插件  ▾  " + Cut(string.IsNullOrEmpty(m.Plugin) ?
                    "全部" : m.Plugin,12), Pane2))
                pluginMenu = !pluginMenu;
            if (Click(new Rect(980,19,86,38),
                extraPage ? "主键盘" : "扩展键", Pane2)) {
                extraPage = !extraPage;
                calloutPage = 0;
                Recalculate(m);
            }
            if (Click(new Rect(1074,19,95,38),
                m.Filter == 1 ? "只看重复" : "全部绑定",
                m.Filter == 1 ? Conflict : Pane2)) {
                if (m.ChangeFilter != null) m.ChangeFilter(
                    m.Filter == 1 ? 0 : 1);
            }
            if (Click(new Rect(1178,19,74,38),"关闭", Pane2) &&
                m.Close != null) m.Close();
            Fill(new Rect(27,72,1225,1),Border);
        }

        private void DrawPluginMenu(AtlasViewModel m) {
            string[] options = m.Plugins();
            if (!pluginMenu) return;
            Rect panel = new Rect(800,62,300,315);
            Fill(panel, C(22,31,44));
            Outline(panel, BlueLight);
            int max = Math.Min(8,options.Length);
            pluginPage = Mathf.Clamp(pluginPage,0,
                Math.Max(0,options.Length-max));
            for (int i=0;i<max;i++) {
                string item = options[i+pluginPage];
                Rect row = new Rect(panel.x+6,panel.y+8+i*34,panel.width-12,30);
                if (Click(row,Cut(item.Length>0?item:"全部插件",34),
                    item==m.Plugin?Blue:Pane2,item==m.Plugin,12)) {
                    pluginMenu=false;
                    if (m.ChangePlugin!=null) m.ChangePlugin(item);
                }
            }
            if (options.Length>max) {
                Rect prev=new Rect(panel.x+7,panel.yMax-32,135,25);
                Rect next=new Rect(panel.x+153,panel.yMax-32,135,25);
                if (Click(prev,"上一页",Pane2)) pluginPage=Math.Max(0,pluginPage-max);
                if (Click(next,"下一页",Pane2)) pluginPage=Math.Min(
                    options.Length-max,pluginPage+max);
            }
        }

        private void DrawSidebar(AtlasViewModel m) {
            Rect sidebar = new Rect(900,88,352,569);
            Fill(sidebar,Panel);
            Outline(sidebar,Border);
            Caption(new Rect(919,106,290,29),
                "KEY  " + AtlasScanner.Label(m.SelectedKey),
                headingLabel);
            // The detail pane must obey the same search/plugin/risk filter
            // as the keyboard and its labeled leaders.
            List<AtlasBinding> matching = sidebarMatches;
            Caption(new Rect(920,143,315,24),
                matching.Count + " 个匹配 / " + Count(m.SelectedKey) +
                " 个占用 · " + RiskText(Risk(m.SelectedKey)),
                mutedLabel);
            Fill(new Rect(917,179,318,1),Border);
            int visible=4;
            if (previousSelectionKey!=m.SelectedKey) {
                bindingPage=0; previousSelectionKey=m.SelectedKey;
            }
            bindingPage=Mathf.Clamp(bindingPage,0,Math.Max(0,matching.Count-visible));
            for(int i=0;i<visible && i+bindingPage<matching.Count;i++) {
                AtlasBinding b=matching[i+bindingPage];
                Rect box=new Rect(917,190+i*75,318,68);
                bool selected=m.SelectedId==b.Id;
                Fill(box,selected?C(32,66,106):Pane2);
                Outline(box,selected?BlueLight:Border);
                Caption(new Rect(box.x+10,box.y+6,298,22),
                    Cut(b.Action,35),mainLabel);
                Caption(new Rect(box.x+10,box.y+29,298,17),
                    Cut(b.PluginName,38),mutedLabel);
                Caption(new Rect(box.x+10,box.y+47,298,15),
                    Cut(ShortBinding(b),38),tinyLabel);
                if(GUI.Button(box,GUIContent.none,Bare) &&
                    m.SelectBinding!=null)m.SelectBinding(b.Id);
            }
            if(matching.Count>visible) {
                if(Click(new Rect(917,492,153,30),"上一批",Pane2))
                    bindingPage=Math.Max(0,bindingPage-visible);
                if(Click(new Rect(1081,492,153,30),"下一批",Pane2))
                    bindingPage=Math.Min(matching.Count-visible,
                        bindingPage+visible);
            }
            AtlasBinding bsel=m.Selected();
            if (bsel != null && !matching.Contains(bsel)) bsel = null;
            if(bsel==null) {
                Caption(new Rect(920,542,310,74),
                    "点击键帽，再选右侧动作，就能查看具体绑定；\n不会自动更改任何键位。",
                    mutedLabel);
                return;
            }
            bool writable=bsel.Editable;
            if(!m.Editing) {
                Caption(new Rect(918,532,314,22),
                    Cut(bsel.Action,38),mainLabel);
                if(Click(new Rect(917,569,318,40),
                    writable?"手动修改此绑定":"仅磁盘配置 · 不可在线修改",
                    writable?Blue:Empty) && writable &&
                    m.BeginEdit!=null)m.BeginEdit();
            } else {
                string staged = m.DraftMask < 0 ?
                    "保留原有特殊修饰键" :
                    AtlasScanner.Shortcut(m.DraftKey,
                      bsel.IsShortcut ? AtlasModifierKeys.FromMask(m.DraftMask) :
                      new int[0]);
                Caption(new Rect(920,530,307,21),
                    "暂存：" + Cut(staged, 32), mainLabel);
                // Right-side/unfamiliar modifier keys cannot be represented
                // by our simple three toggles. Never silently rewrite them.
                if (m.DraftMask < 0) {
                    Caption(new Rect(919,555,316,28),
                        "原配置包含特殊修饰键；默认原样保留", mutedLabel);
                    if (Click(new Rect(917,590,152,31),
                        "清空修饰键", Pane2) && m.ChangeMask != null)
                        m.ChangeMask(0);
                    if (Click(new Rect(1081,590,154,31),
                        "取消", Pane2) && m.Cancel != null)
                        m.Cancel();
                    return;
                }
                int[] bits={2,1,4};
                string[] labels={"Ctrl","Shift","Alt"};
                for(int i=0;i<3;i++) {
                    int next=m.DraftMask^bits[i];
                    bool on=(m.DraftMask&bits[i])!=0;
                    if(Click(new Rect(917+i*106,555,99,27),
                        labels[i],on?Blue:Pane2) &&
                        bsel.IsShortcut && m.ChangeMask!=null)
                        m.ChangeMask(next);
                }
                if(Click(new Rect(917,590,95,31),"解绑",Pane2) &&
                    m.StageKey!=null) m.StageKey(0);
                if(Click(new Rect(1019,590,95,31),"取消",Pane2) &&
                    m.Cancel!=null) m.Cancel();
                if(Click(new Rect(1122,590,114,31),"确认保存",Blue) &&
                    m.Apply!=null)m.Apply();
            }
        }

        private void DrawFooter(AtlasViewModel m) {
            Fill(new Rect(27,671,1225,1),Border);
            DrawPill(new Rect(29,681,18,18),"",Blue);
            Caption(new Rect(51,679,112,23),"已占用",mutedLabel);
            DrawPill(new Rect(150,681,18,18),"",Empty);
            Caption(new Rect(174,679,92,23),"未绑定",mutedLabel);
            DrawPill(new Rect(270,681,18,18),"",Conflict);
            Caption(new Rect(294,679,100,23),"重复绑定",mutedLabel);
            DrawPill(new Rect(399,681,18,18),"",Amber);
            Caption(new Rect(422,679,130,23),"可能冲突／仅配置",mutedLabel);
            string currentTip = GUI.tooltip;
            Caption(new Rect(555,679,690,23),
                Cut(string.IsNullOrEmpty(currentTip) ? m.Status :
                    "悬停：" + currentTip, 85),mutedLabel);
        }

        internal void Paint() {
            AtlasViewModel m=Model;
            if(m==null || Event.current==null) return;
            Recalculate(m);
            SetupStyles();
            Matrix4x4 prior=GUI.matrix;
            Color color=GUI.color;
            int depth=GUI.depth;
            float scale=Mathf.Min(Screen.width/DesignWidth,
                Screen.height/DesignHeight);
            if(scale<.25f)scale=.25f;
            float ox=(Screen.width-DesignWidth*scale)*.5f;
            float oy=(Screen.height-DesignHeight*scale)*.5f;
            try {
                GUI.depth=-400;
                Fill(new Rect(0,0,Screen.width,Screen.height),
                    C(6,9,14,239));
                GUI.matrix=Matrix4x4.TRS(new Vector3(ox,oy,0f),
                    Quaternion.identity,new Vector3(scale,scale,1f));
                Fill(new Rect(0,0,DesignWidth,DesignHeight),Back);
                DrawHeader(m);
                Caption(new Rect(32,87,824,22),
                    focused.Count + " 个匹配设置 / " + m.Entries.Count +
                    " 个已发现键位 · 悬停键帽即可查看对应动作",
                    mutedLabel);
                DrawKeyboard(m);
                DrawCallouts(m);
                DrawSidebar(m);
                DrawFooter(m);
                DrawPluginMenu(m);
            } finally {
                GUI.matrix=prior;
                GUI.color=color;
                GUI.depth=depth;
            }
        }
    }
}
