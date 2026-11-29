using System;
using UnityEngine;

namespace KeybindAtlas {
    // Preview runner only: the production AtlasScanner reads BepInEx plugins
    // and configuration. Keep all data synthetic in the standalone exporter.
    internal static class AtlasScanner {
        internal static string Label(int code) {
            if (code <= 0) return "未绑定";
            KeyCode value = (KeyCode)code;
            if (value >= KeyCode.Alpha0 && value <= KeyCode.Alpha9)
                return ((int)value - (int)KeyCode.Alpha0).ToString();
            return value.ToString();
        }

        internal static string Shortcut(AtlasBinding entry) {
            return entry == null ? "未绑定" :
                Shortcut(entry.Main, entry.Modifiers);
        }

        internal static string Shortcut(int main, int[] modifiers) {
            string text = Label(main);
            if (main <= 0 || modifiers == null) return text;
            foreach (int modifier in modifiers) text += " + " + Label(modifier);
            return text;
        }
    }
}
