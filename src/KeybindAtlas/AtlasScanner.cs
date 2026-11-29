using System;
using System.Collections.Generic;
using System.IO;
using BepInEx;
using BepInEx.Bootstrap;
using BepInEx.Configuration;
using UnityEngine;

namespace KeybindAtlas {
    internal static class AtlasScanner {
        private static int ParseCode(string text) {
            if (string.IsNullOrEmpty(text)) return -1;
            try { return (int)(KeyCode)Enum.Parse(typeof(KeyCode), text, true); }
            catch { return -1; }
        }

        private static int[] Modifiers(KeyboardShortcut key) {
            var list = new List<int>();
            foreach (KeyCode modifier in key.Modifiers) list.Add((int)modifier);
            return list.ToArray();
        }

        private static bool Read(ConfigEntryBase entry, out int main,
            out int[] modifiers, out bool isShortcut) {
            main = 0;
            modifiers = new int[0];
            isShortcut = false;
            try {
                if (entry.SettingType == typeof(KeyboardShortcut)) {
                    KeyboardShortcut shortcut = (KeyboardShortcut)entry.BoxedValue;
                    main = (int)shortcut.MainKey;
                    modifiers = Modifiers(shortcut);
                    isShortcut = true;
                    return true;
                }
                if (entry.SettingType == typeof(KeyCode)) {
                    main = (int)(KeyCode)entry.BoxedValue;
                    return true;
                }
            } catch { }
            return false;
        }

        internal static List<AtlasBinding> Scan(Action<string> warning,
            bool includeOffline = true) {
            AtlasKeyName.ResolveCode = ParseCode;
            var found = new Dictionary<string, AtlasBinding>(StringComparer.OrdinalIgnoreCase);
            var loadedFiles = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            try {
                foreach (KeyValuePair<string, PluginInfo> plugin in Chainloader.PluginInfos) {
                    try {
                        var owner = plugin.Value.Instance as BaseUnityPlugin;
                        if (owner == null || owner.Config == null) continue;
                        ConfigFile file = owner.Config;
                        string path = Path.GetFullPath(file.ConfigFilePath);
                        loadedFiles.Add(path);
                        foreach (KeyValuePair<ConfigDefinition, ConfigEntryBase> pair in file) {
                            int main; int[] modifiers; bool shortcut;
                            if (!Read(pair.Value, out main, out modifiers, out shortcut)) continue;
                            string id = path + "|" + pair.Key.Section + "|" + pair.Key.Key;
                            found[id] = new AtlasBinding {
                                Id = id, PluginId = plugin.Key,
                                PluginName = plugin.Value.Metadata.Name,
                                Section = pair.Key.Section, Action = pair.Key.Key,
                                ConfigPath = path, Main = main, Modifiers = modifiers,
                                IsShortcut = shortcut, IsLoaded = true,
                                LiveEntry = pair.Value, LiveFile = file
                            };
                        }
                    } catch (Exception e) {
                        if (warning != null) warning("扫描单个插件失败：" + plugin.Key + " — " + e.Message);
                    }
                }
            } catch (Exception e) {
                if (warning != null) warning("插件列表读取失败：" + e.Message);
            }

            // A static cfg is NOT proof that the plugin is loaded or that
            // the corresponding shortcut will run. Show it distinctly as
            // "configuration only" and never write it through this scanner.
            try {
                if (includeOffline && Directory.Exists(Paths.ConfigPath)) {
                    string[] files = Directory.GetFiles(Paths.ConfigPath,
                        "*.cfg", SearchOption.AllDirectories);
                    foreach (string candidate in files) {
                        try {
                            string file = Path.GetFullPath(candidate);
                            if (loadedFiles.Contains(file) ||
                                new FileInfo(file).Length > 1024 * 1024) continue;
                            var entries = AtlasCfgParser.Parse(File.ReadAllText(file), file);
                            foreach (AtlasBinding entry in entries)
                                if (!found.ContainsKey(entry.Id)) found.Add(entry.Id, entry);
                        } catch (Exception e) {
                            if (warning != null) warning("只读配置扫描失败：" +
                                Path.GetFileName(candidate) + " — " + e.Message);
                        }
                    }
                }
            } catch (Exception e) {
                if (warning != null) warning("配置目录扫描失败：" + e.Message);
            }

            var result = new List<AtlasBinding>(found.Values);
            result.Sort(delegate(AtlasBinding a, AtlasBinding b) {
                int byPlugin = string.Compare(a.PluginName, b.PluginName,
                    StringComparison.OrdinalIgnoreCase);
                if (byPlugin != 0) return byPlugin;
                int bySection = string.Compare(a.Section, b.Section,
                    StringComparison.OrdinalIgnoreCase);
                return bySection != 0 ? bySection :
                    string.Compare(a.Action, b.Action, StringComparison.OrdinalIgnoreCase);
            });
            return result;
        }

        internal static string Label(int key) {
            if (key <= 0) return "未绑定";
            KeyCode code = (KeyCode)key;
            if (code >= KeyCode.Alpha0 && code <= KeyCode.Alpha9)
                return ((int)code - (int)KeyCode.Alpha0).ToString();
            return code.ToString();
        }

        internal static string Shortcut(AtlasBinding entry) {
            if (entry == null) return "未绑定";
            return Shortcut(entry.Main, entry.Modifiers);
        }

        internal static string Shortcut(int main, int[] modifiers) {
            string s = Label(main);
            if (main <= 0 || modifiers == null) return s;
            for (int i = 0; i < modifiers.Length; i++)
                s += " + " + Label(modifiers[i]);
            return s;
        }

        internal static bool SaveExplicit(AtlasBinding entry, int main,
            int[] modifiers, out string message) {
            message = string.Empty;
            if (entry == null || !entry.Editable) {
                message = "该条目仅来自磁盘配置，或插件未加载；不能直接修改。";
                return false;
            }
            ConfigEntryBase current = entry.LiveEntry as ConfigEntryBase;
            ConfigFile file = entry.LiveFile as ConfigFile;
            if (current == null || file == null) {
                message = "原插件配置实例已不可用。";
                return false;
            }
            int liveMain; int[] liveModifiers; bool shortcut;
            if (!Read(current, out liveMain, out liveModifiers, out shortcut) ||
                liveMain != entry.Main ||
                !AtlasRules.SameModifiers(liveModifiers, entry.Modifiers)) {
                message = "原插件已在外部修改该键位。请重新扫描，避免覆盖新设置。";
                return false;
            }
            if (!shortcut && modifiers != null && modifiers.Length != 0) {
                message = "此插件使用 KeyCode（不支持修饰键），请选择无修饰键。";
                return false;
            }
            object previous = current.BoxedValue;
            try {
                if (shortcut) {
                    var keys = new KeyCode[modifiers == null ? 0 : modifiers.Length];
                    for (int i = 0; i < keys.Length; i++) keys[i] = (KeyCode)modifiers[i];
                    current.BoxedValue = new KeyboardShortcut((KeyCode)main, keys);
                } else current.BoxedValue = (KeyCode)main;
                file.Save();
                message = "已按你的确认保存到 " + Path.GetFileName(file.ConfigFilePath) + "。";
                return true;
            } catch (Exception e) {
                // Do not silently report success after failed persistence.
                try { current.BoxedValue = previous; } catch { }
                message = "保存失败，尝试恢复原值：" + e.Message;
                return false;
            }
        }
    }
}
