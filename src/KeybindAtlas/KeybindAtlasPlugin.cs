using System;
using System.Collections.Generic;
using BepInEx;
using BepInEx.Configuration;
using MaximumUI;
using UnityEngine;

[assembly: System.Reflection.AssemblyFileVersion("0.4.0.0")]

namespace KeybindAtlas {
    [BepInPlugin(GUID, "KeybindAtlas", Version)]
    public sealed class KeybindAtlasPlugin : BaseUnityPlugin {
        public const string GUID = "MaxMixAlex.KeybindAtlas";
        public const string Version = "0.4.0";


        private const string MountId = GUID + ".main";
        private ConfigEntry<KeyboardShortcut> toggle;
        private AtlasMaximumUIView view;
        private readonly List<AtlasBinding> entries = new List<AtlasBinding>();
        private float nextContextCheck;
        private bool visible, editing, showOffline;
        private int page;
        private string context = "未知";
        private int selectedKey = (int)KeyCode.Alpha0, filter, draftKey, draftMask;
        private string selectedId = "", search = "", plugin = "", status = "";
        private int[] draftModifiers = new int[0];

        private void Awake() {
            // One simple configurable key. No automatic remapping, even
            // when the player's existing mods also use F10.
            toggle = Config.Bind("General", "Open atlas",
                new KeyboardShortcut(KeyCode.F10),
                "F10 opens the visual keymap. Conflicts are shown, never auto-fixed.");
            status = "F10 打开按键总览；发现冲突也不会自动修改任何键位。";
            view = new AtlasMaximumUIView();
            UpdateViewport();
            MaximumUIRuntime.EnsureHost();
            MaximumUIRuntime.Mount(MountId, view, new MountOptions {
                Visible = false,
                BuildEveryFrame = false,
                SortOrder = 850,
                Theme = MaximumTheme.MetroDark
            });
        }

        private void Update() {
            // Escape is already meaningful to Koikatsu and may open its
            // native pause/exit menu. Only the configured toggle and native
            // MaximumUI close button manage this window.
            if (toggle != null && toggle.Value.IsDown() &&
                !MaximumUIRuntime.IsAnyTextFieldFocused &&
                !MaximumUIRuntime.IsModalOpen) {
                if (visible) Close();
                else Open();
            }
            if (visible && Time.unscaledTime >= nextContextCheck) {
                nextContextCheck = Time.unscaledTime + 2f;
                string active = RuntimeContext();
                bool changed = !string.Equals(context, active, StringComparison.Ordinal);
                context = active;
                changed |= UpdateViewport();
                if (changed) Refresh();
            }
        }

        private bool UpdateViewport() {
            if (view == null) return false;
            int width = Screen.width > 0 ? Screen.width : 1200;
            int height = Screen.height > 0 ? Screen.height : 800;
            if (view.ViewportWidth == width && view.ViewportHeight == height)
                return false;
            view.ViewportWidth = width;
            view.ViewportHeight = height;
            return true;
        }

        private static string RuntimeContext() {
            string process = "未知进程";
            string scene = "未知场景";
            try {
                process = System.Diagnostics.Process.GetCurrentProcess().ProcessName;
            } catch (Exception) { }
            try {
                scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;
            } catch (Exception) { }
            return process + " / " + scene;
        }

        private void Open() {
            visible = true;
            UpdateViewport();
            context = RuntimeContext();
            nextContextCheck = Time.unscaledTime + 2f;
            Scan();
            MaximumUIRuntime.SetVisible(MountId, true);
            MaximumUIRuntime.Focus(MountId);
        }

        private void Close() {
            visible = false;
            editing = false;
            MaximumUIRuntime.SetVisible(MountId, false);
        }

        private void OnDisable() { Close(); }

        private void OnDestroy() {
            Close();
            MaximumUIRuntime.Unmount(MountId);
        }

        private void Scan() {
            // Deliberate rescan on open/save/user request only. Reading many
            // offline .cfg files every four seconds stutters busy KK scenes.
            List<AtlasBinding> discovered =
                AtlasScanner.Scan(message => Logger.LogWarning(message),
                    showOffline);
            entries.Clear();
            entries.AddRange(discovered);
            if (editing && Find(selectedId) == null) {
                editing = false;
                status = "当前插件/条目已消失。取消未保存的修改。";
            }
            Refresh();
        }

        private AtlasBinding Find(string id) {
            foreach (AtlasBinding entry in entries)
                if (entry.Id == id) return entry;
            return null;
        }

        private static int Mask(int[] modifiers) {
            int mask = 0;
            if (modifiers == null) return mask;
            foreach (int k in modifiers) {
                KeyCode key = (KeyCode)k;
                if (key == KeyCode.LeftControl) mask |= 2;
                else if (key == KeyCode.LeftShift) mask |= 1;
                else if (key == KeyCode.LeftAlt) mask |= 4;
                else return -1; // Preserve unfamiliar/right-side keys until explicitly changed.
            }
            return mask;
        }

        private void SelectKey(int code) {
            if (editing) {
                draftKey = code;
                status = "只已暂存按键；尚未修改原插件配置。";
            } else {
                selectedKey = code;
                selectedId = "";
                foreach (AtlasBinding entry in entries)
                    if (entry.Main == code) { selectedId = entry.Id; break; }
            }
            Refresh();
        }

        private void SelectBinding(string id) {
            AtlasBinding entry = Find(id);
            if (entry == null) return;
            selectedId = id;
            selectedKey = entry.Main;
            editing = false;
            status = entry.Editable
                ? "该运行中插件的键位可以由你确认后保存。"
                : "该条目仅来自磁盘配置；请通过原插件设置修改。";
            Refresh();
        }

        private void BeginEdit() {
            AtlasBinding entry = Find(selectedId);
            if (entry == null || !entry.Editable) return;
            editing = true;
            draftKey = entry.Main;
            draftModifiers = (int[])entry.Modifiers.Clone();
            draftMask = Mask(draftModifiers);
            status = "点击可视键盘选择新主键。只有点击「确认保存」才会写入。";
            Refresh();
        }

        private void Apply() {
            AtlasBinding entry = Find(selectedId);
            if (!editing || entry == null) return;
            string message;
            int[] modifiers = entry.IsShortcut ? draftModifiers : new int[0];
            bool saved = AtlasScanner.SaveExplicit(entry, draftKey,
                modifiers, out message);
            if (saved) {
                editing = false;
                // Include conflicts in the result, but never correct them.
                var candidate = new AtlasBinding {
                    Id = entry.Id, Main = draftKey, Modifiers = modifiers,
                    IsShortcut = entry.IsShortcut, IsLoaded = true
                };
                AtlasRisk risk = AtlasRules.MaximumRisk(entries, candidate);
                if (risk == AtlasRisk.Exact)
                    message += " 注意：当前与其他绑定完全重复。";
                else if (risk == AtlasRisk.PossibleOverlap)
                    message += " 注意：可能与不检查修饰键的绑定同时触发。";
                selectedKey = draftKey;
                Scan();
            } else Refresh();
            status = message;
            Refresh();
        }

        private void Refresh() {
            if (!visible || view == null) return;
            var model = new AtlasViewModel {
                Entries = new List<AtlasBinding>(entries),
                Search = search, Plugin = plugin, SelectedId = selectedId,
                SelectedKey = selectedKey, Filter = filter,
                DraftKey = draftKey, DraftMask = draftMask,
                Editing = editing, Status = status,
                ShowOffline = showOffline, Page = page, Context = context
            };
            model.SelectKey = SelectKey;
            model.SelectBinding = SelectBinding;
            model.BeginEdit = BeginEdit;
            model.Cancel = () => {
                editing = false;
                status = "已取消；原插件键位未修改。";
                Refresh();
            };
            model.StageKey = SelectKey;
            model.ChangeMask = mask => {
                if (!editing || mask < 0 || mask > 7) return;
                draftMask = mask;
                draftModifiers = AtlasModifierKeys.FromMask(mask);
                status = "修饰键仅暂存，尚未保存。";
                Refresh();
            };
            model.Apply = Apply;
            model.Rescan = () => {
                if (editing) {
                    status = "请先保存或取消当前暂存修改。";
                    Refresh();
                } else Scan();
            };
            model.Close = Close;
            model.ChangeSearch = s => { search = s ?? ""; Refresh(); };
            model.ChangePlugin = s => { plugin = s ?? ""; Refresh(); };
            model.ChangeFilter = value => { filter = value; Refresh(); };
            model.ChangePage = value => {
                if (value != 0 && value != 1) return;
                page = value;
                Refresh();
            };
            model.ChangeShowOffline = value => {
                showOffline = value;
                if (!showOffline && Find(selectedId) != null &&
                    !Find(selectedId).IsLoaded) selectedId = "";
                if (!showOffline && plugin.Length > 0 &&
                    !entries.Exists(e => e.IsLoaded && e.PluginName == plugin))
                    plugin = "";
                Scan();
            };
            view.Model = model;
            MaximumUIRuntime.MarkDirty(view);
        }
    }
}
