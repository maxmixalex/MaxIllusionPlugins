using System;
using System.Collections.Generic;
using UnityEngine;

namespace KeybindAtlas {
    // Snapshot of one frame's MaximumUI model. Offline configuration is
    // opt-in: the running KK executable is the default context.
    internal sealed class AtlasViewModel {
        internal List<AtlasBinding> Entries = new List<AtlasBinding>();
        internal string Search = "", Plugin = "", SelectedId = "", Status = "", Context = "";
        internal int SelectedKey = (int)KeyCode.Alpha0, Filter, DraftKey, DraftMask;
        internal bool Editing, ShowOffline;
        internal int Page;
        internal Action<bool> ChangeShowOffline;
        internal Action<int> SelectKey, ChangeFilter, ChangeMask, StageKey, ChangePage;
        internal Action<string> SelectBinding, ChangeSearch, ChangePlugin;
        internal Action BeginEdit, Apply, Cancel, Rescan, Close;

        internal AtlasBinding Selected() {
            foreach (AtlasBinding entry in Entries)
                if (entry.Id == SelectedId) return entry;
            return null;
        }

        internal List<AtlasBinding> Visible() {
            var matches = new List<AtlasBinding>();
            List<AtlasBinding> scope = ShowOffline ? Entries :
                Entries.FindAll(entry => entry.IsLoaded);
            foreach (AtlasBinding entry in scope) {
                if (!ShowOffline && !entry.IsLoaded) continue;
                bool searchMatch = AtlasRules.Search(entry, Search) ||
                    (!string.IsNullOrEmpty(Search) &&
                     AtlasScanner.Shortcut(entry).IndexOf(Search,
                        StringComparison.OrdinalIgnoreCase) >= 0);
                if (!searchMatch ||
                    (Plugin.Length > 0 && entry.PluginName != Plugin)) continue;
                AtlasRisk risk = AtlasRules.MaximumRisk(scope, entry);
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
                if (!ShowOffline && !entry.IsLoaded) continue;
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
