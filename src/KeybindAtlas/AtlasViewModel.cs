using System;
using System.Collections.Generic;
using UnityEngine;

namespace KeybindAtlas {
    // Immutable-for-one-render snapshot of detected bindings and all
    // staged UI choices. The overlay's physical keyboard is rendered by
    // AtlasOverlayUI rather than an overflowing widget stack.
    internal sealed class AtlasViewModel {
        internal List<AtlasBinding> Entries = new List<AtlasBinding>();
        internal string Search = "", Plugin = "", SelectedId = "", Status = "";
        internal int SelectedKey = (int)KeyCode.Alpha0, Filter, DraftKey, DraftMask;
        internal bool Editing;
        internal Action<int> SelectKey, ChangeFilter, ChangeMask, StageKey;
        internal Action<string> SelectBinding, ChangeSearch, ChangePlugin;
        internal Action BeginEdit, Apply, Cancel, Rescan, Close;

        internal AtlasBinding Selected() {
            foreach (AtlasBinding entry in Entries)
                if (entry.Id == SelectedId) return entry;
            return null;
        }

        internal List<AtlasBinding> Visible() {
            var matches = new List<AtlasBinding>();
            foreach (AtlasBinding entry in Entries) {
                bool searchMatch = AtlasRules.Search(entry, Search) ||
                    (!string.IsNullOrEmpty(Search) &&
                     AtlasScanner.Shortcut(entry).IndexOf(Search,
                        StringComparison.OrdinalIgnoreCase) >= 0);
                if (!searchMatch ||
                    (Plugin.Length > 0 && entry.PluginName != Plugin)) continue;
                AtlasRisk risk = AtlasRules.MaximumRisk(Entries, entry);
                if (Filter == 1 && risk != AtlasRisk.Exact) continue;
                if (Filter == 2 && risk != AtlasRisk.PossibleOverlap &&
                    risk != AtlasRisk.Offline) continue;
                if (Filter == 3 && risk != AtlasRisk.SharedMain) continue;
                if (Filter == 4 && entry.Main > 0) continue;
                matches.Add(entry);
            }
            return matches;
        }

        internal string[] Plugins() {
            var names = new List<string>();
            foreach (AtlasBinding entry in Entries) {
                if (!string.IsNullOrEmpty(entry.PluginName) &&
                    !names.Contains(entry.PluginName))
                    names.Add(entry.PluginName);
            }
            names.Sort(StringComparer.OrdinalIgnoreCase);
            names.Insert(0, "");
            return names.ToArray();
        }
    }

    internal static class AtlasModifierKeys {
        internal static int[] FromMask(int mask) {
            var result = new List<int>();
            if ((mask & 2) != 0) result.Add((int)KeyCode.LeftControl);
            if ((mask & 1) != 0) result.Add((int)KeyCode.LeftShift);
            if ((mask & 4) != 0) result.Add((int)KeyCode.LeftAlt);
            return result.ToArray();
        }
    }
}
