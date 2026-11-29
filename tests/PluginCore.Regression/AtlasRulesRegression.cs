using System;
using System.Collections.Generic;
using KeybindAtlas;

internal static class AtlasRulesRegression {
    private static void Assert(bool ok, string message) {
        if (!ok) throw new InvalidOperationException("KeybindAtlas: " + message);
    }

    internal static void RunAll() {
        var juice = new AtlasBinding { Id = "juice:menu", Main = 48,
            IsShortcut = true, IsLoaded = true, Modifiers = new int[0] };
        var skin = new AtlasBinding { Id = "skin:clear", Main = 48,
            IsShortcut = true, IsLoaded = true, Modifiers = new int[0] };
        Assert(AtlasRules.Compare(juice, skin) == AtlasRisk.Exact,
            "same primary and modifiers is a definite duplicate");
        var shifted = new AtlasBinding { Id = "shift", Main = 48,
            IsShortcut = true, IsLoaded = true, Modifiers = new[]{304} };
        Assert(AtlasRules.Compare(juice, shifted) == AtlasRisk.SharedMain,
            "different BepInEx shortcut modifiers are not necessarily conflicts");
        var raw = new AtlasBinding { Id = "raw", Main = 48,
            IsShortcut = false, IsLoaded = true };
        Assert(AtlasRules.Compare(raw, shifted) == AtlasRisk.PossibleOverlap,
            "plain KeyCode can fire even when shift is held");
        var offline = new AtlasBinding { Id = "cfg", Main = 48,
            IsShortcut = true, IsLoaded = false };
        Assert(AtlasRules.Compare(offline, juice) == AtlasRisk.Offline,
            "a stale cfg is not proof of active competing hotkey");
        var other = new AtlasBinding { Id = "other", Main = 65,
            IsShortcut = true, IsLoaded = true };
        var unbound = new AtlasBinding { Id = "none", Main = 0,
            IsShortcut = true, IsLoaded = true };
        Assert(AtlasRules.Compare(juice, other) == AtlasRisk.None &&
               AtlasRules.Compare(juice, unbound) == AtlasRisk.None &&
               AtlasRules.Compare(juice, juice) == AtlasRisk.None,
            "unrelated, unbound and identical identity do not conflict");
        Assert(AtlasRules.SameModifiers(new[]{305,304},new[]{304,305}),
            "modifier order is irrelevant");
        Assert(!AtlasRules.SameModifiers(new[]{304},new int[0]),
            "missing modifier does not match");
        AtlasKeyName.ResolveCode = delegate(string name) {
            if (name == "Alpha0") return 48;
            if (name == "J") return 106;
            if (name == "LeftShift") return 304;
            if (name == "LeftControl") return 306;
            return -1;
        };
        string cfg = @"## Settings file was created by plugin JuiceControl v0.2.10
## Plugin GUID: MaxMixAlex.JuiceControl
[General]
# Setting type: KeyboardShortcut
# Default value: Alpha0
Show menu = Alpha0
# Setting type: String
Preset XML path = Alpha0
# Setting type: KeyboardShortcut
Modified key = J + LeftShift + LeftControl
";
        List<AtlasBinding> parsed = AtlasCfgParser.Parse(cfg,
            "BepInEx/config/MaxMixAlex.JuiceControl.cfg");
        Assert(parsed.Count == 2 &&
               parsed[0].Main == 48 && parsed[0].Modifiers.Length == 0 &&
               parsed[1].Main == 106 && parsed[1].Modifiers.Length == 2,
            "only typed keybinds are parsed without changing cfg");
        Assert(!parsed[0].IsLoaded && !parsed[0].Editable &&
               parsed[0].PluginName == "JuiceControl",
            "offline cfg is clearly marked read only");
        Assert(AtlasRules.Search(parsed[0], "juicE") &&
               AtlasRules.Search(parsed[0], "show menu") &&
               !AtlasRules.Search(parsed[0], "unrelated"),
            "case-insensitive plugin and action search");
        Console.WriteLine("KeybindAtlas conflict and cfg parsing checks passed.");
    }
}
