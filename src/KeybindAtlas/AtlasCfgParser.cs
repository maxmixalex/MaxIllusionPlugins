using System;
using System.Collections.Generic;
using System.IO;

namespace KeybindAtlas {
    // Read-only parser for BepInEx *.cfg files whose plugin is not running.
    // Never instantiate ConfigFile for discovery: BepInEx could write new
    // settings or rewrite user files during construction.
    internal static class AtlasCfgParser {
        internal static List<AtlasBinding> Parse(string text, string file) {
            var output = new List<AtlasBinding>();
            if (string.IsNullOrEmpty(text)) return output;
            string pluginId = Path.GetFileNameWithoutExtension(file) ?? "Unknown";
            string pluginName = pluginId;
            string section = string.Empty, settingType = string.Empty;
            string[] lines = text.Split(new[] {'\r', '\n'}, StringSplitOptions.RemoveEmptyEntries);
            foreach (string original in lines) {
                string line = original.Trim();
                if (line.StartsWith("## Plugin GUID:", StringComparison.OrdinalIgnoreCase)) {
                    pluginId = line.Substring(line.IndexOf(':') + 1).Trim();
                    continue;
                }
                const string creator = "## Settings file was created by plugin ";
                if (line.StartsWith(creator, StringComparison.OrdinalIgnoreCase)) {
                    string title = line.Substring(creator.Length).Trim();
                    int version = title.LastIndexOf(" v", StringComparison.OrdinalIgnoreCase);
                    pluginName = version > 0 ? title.Substring(0, version) : title;
                    continue;
                }
                if (line.StartsWith("[") && line.EndsWith("]")) {
                    section = line.Substring(1, line.Length - 2).Trim();
                    settingType = string.Empty;
                    continue;
                }
                if (line.StartsWith("#")) {
                    int type = line.IndexOf("Setting type:", StringComparison.OrdinalIgnoreCase);
                    if (type >= 0) settingType = line.Substring(type + 13).Trim();
                    continue;
                }
                int equals = line.IndexOf('=');
                if (equals <= 0) continue;
                string keyName = line.Substring(0, equals).Trim();
                string raw = line.Substring(equals + 1).Trim();
                bool shortcut = string.Equals(settingType, "KeyboardShortcut", StringComparison.OrdinalIgnoreCase);
                bool keycode = string.Equals(settingType, "KeyCode", StringComparison.OrdinalIgnoreCase);
                settingType = string.Empty;
                if (!shortcut && !keycode) continue;
                int main;
                int[] mods;
                if (!AtlasKeyName.TryParse(raw, shortcut, out main, out mods)) continue;
                output.Add(new AtlasBinding {
                    Id = file + "|" + section + "|" + keyName, PluginId = pluginId,
                    PluginName = pluginName, Section = section, Action = keyName,
                    ConfigPath = file, Main = main, Modifiers = mods,
                    IsShortcut = shortcut, IsLoaded = false
                });
            }
            return output;
        }
    }

    // Test-friendly BepInEx/Unity key naming (numeric codes are passed through
    // from the adapter). The enum resolution itself belongs to the live
    // scanner so the parser does not need to reference Unity assemblies.
    internal static class AtlasKeyName {
        internal static Func<string, int> ResolveCode;

        internal static bool TryParse(string value, bool shortcut, out int main, out int[] modifiers) {
            main = 0;
            modifiers = new int[0];
            if (ResolveCode == null) return false;
            if (string.IsNullOrEmpty(value) ||
                value.Equals("Not set", StringComparison.OrdinalIgnoreCase) ||
                value.Equals("None", StringComparison.OrdinalIgnoreCase)) return true;
            string[] parts = shortcut ? value.Split('+') : new[] { value };
            var mods = new List<int>();
            for (int i = 0; i < parts.Length; i++) {
                int code = ResolveCode(parts[i].Trim());
                if (code < 0) return false;
                if (i == 0) main = code;
                else if (code > 0 && code != main && !mods.Contains(code)) mods.Add(code);
            }
            modifiers = mods.ToArray();
            return true;
        }
    }
}
