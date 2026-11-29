using System;
using System.Collections.Generic;

namespace KeybindAtlas {
    // Int key codes deliberately keep the detection policy independently testable.
    internal enum AtlasRisk { None = 0, SharedMain = 1, Offline = 2, PossibleOverlap = 3, Exact = 4 }

    internal sealed class AtlasBinding {
        internal string Id, PluginId, PluginName, Section, Action, ConfigPath;
        internal int Main;
        internal int[] Modifiers = new int[0];
        internal bool IsShortcut, IsLoaded;
        internal object LiveEntry, LiveFile;
        internal bool Editable { get { return IsLoaded && LiveEntry != null && LiveFile != null; } }
        internal string Description { get { return (PluginName ?? PluginId) + " / " + Section + " / " + Action; } }
    }

    internal static class AtlasRules {
        internal static bool SameModifiers(int[] a, int[] b) {
            a = a ?? new int[0]; b = b ?? new int[0];
            if (a.Length != b.Length) return false;
            for (int i = 0; i < a.Length; i++) {
                bool present = false;
                for (int j = 0; j < b.Length; j++)
                    if (a[i] == b[j]) { present = true; break; }
                if (!present) return false;
            }
            return true;
        }

        internal static AtlasRisk Compare(AtlasBinding a, AtlasBinding b) {
            if (a == null || b == null || a.Id == b.Id ||
                a.Main <= 0 || a.Main != b.Main) return AtlasRisk.None;
            if (!a.IsLoaded || !b.IsLoaded) return AtlasRisk.Offline;
            if (a.IsShortcut && b.IsShortcut)
                return SameModifiers(a.Modifiers, b.Modifiers)
                    ? AtlasRisk.Exact : AtlasRisk.SharedMain;
            // KeyCode.GetKeyDown ignores modifiers. A shortcut and a bare
            // KeyCode on the same physical main key MAY fire together.
            if (!a.IsShortcut && !b.IsShortcut) return AtlasRisk.Exact;
            return AtlasRisk.PossibleOverlap;
        }

        internal static AtlasRisk MaximumRisk(IList<AtlasBinding> entries, AtlasBinding item) {
            AtlasRisk severity = AtlasRisk.None;
            for (int i = 0; i < entries.Count; i++) {
                AtlasRisk next = Compare(entries[i], item);
                if (next > severity) severity = next;
            }
            return severity;
        }

        internal static AtlasRisk MaximumRiskForKey(IList<AtlasBinding> entries, int key) {
            AtlasRisk severity = AtlasRisk.None;
            for (int i = 0; i < entries.Count; i++)
                if (entries[i].Main == key) {
                    AtlasRisk item = MaximumRisk(entries, entries[i]);
                    if (item > severity) severity = item;
                }
            return severity;
        }

        internal static bool Search(AtlasBinding entry, string query) {
            if (entry == null) return false;
            if (string.IsNullOrEmpty(query)) return true;
            return Contains(entry.PluginName, query) ||
                   Contains(entry.PluginId, query) ||
                   Contains(entry.Action, query) ||
                   Contains(entry.Section, query) ||
                   Contains(entry.ConfigPath, query);
        }

        private static bool Contains(string value, string query) {
            return !string.IsNullOrEmpty(value) &&
                   value.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0;
        }
    }
}
