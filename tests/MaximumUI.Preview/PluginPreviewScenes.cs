using System;
using System.Collections.Generic;
using AccessoryBatchManager;
using ClothingControl;
using JuiceControl;
using HSControl;
using LoveJuice;
using KeybindAtlas;
using MaximumUI;
using UnityEngine;

// Public examples only. These fixtures do not read cards, XML, configuration,
// the game, or the user's uploaded files. Composition is the shipped View code.
internal static class PluginPreviewScenes {
    internal static IEnumerable<PreviewScene> Create() {
        yield return HsControl(0);
        yield return HsControl(1);
        yield return HsControl(2);
        yield return LoveJuicePanel();
        yield return Juice("main");
        yield return Juice("name");
        yield return Juice("xml-error");
        yield return Juice("empty");
        yield return Accessory(0);
        yield return Accessory(1);
        yield return Accessory(2);
        yield return Accessory(0, true);
        yield return Wardrobe("main");
        yield return Wardrobe("busy");
        yield return Wardrobe("empty");
        yield return Wardrobe("xml-error");
        yield return Wardrobe("garments");
        yield return Wardrobe("free-h");
        yield return Wardrobe("filtered");
        yield return Wardrobe("scene");
        yield return Wardrobe("scene-applying");
        yield return KeybindAtlasFixture("loaded");
        yield return KeybindAtlasFixture("list");
        yield return KeybindAtlasFixture("offline");
        yield return KeybindAtlasFixture("editing");
        yield return KeybindAtlasFixture("narrow");
    }

    // Deliberately exercise the actual production MaximumUI tree; no
    // screenshot is painted or mocked here. Data are synthetic and never
    // loaded from the user's BepInEx configuration.
    private static PreviewScene KeybindAtlasFixture(string state) {
        var bindings = new List<AtlasBinding>();
        var main = new[] {
            KeyCode.Alpha0, KeyCode.F9, KeyCode.F10,
            KeyCode.F1, KeyCode.F2, KeyCode.F3,
            KeyCode.F4, KeyCode.F5, KeyCode.F6, KeyCode.F7,
            KeyCode.F8, KeyCode.F11, KeyCode.F12, KeyCode.Insert,
            KeyCode.Q, KeyCode.W, KeyCode.E, KeyCode.R, KeyCode.T,
            KeyCode.A, KeyCode.S, KeyCode.D, KeyCode.Z,
            KeyCode.X, KeyCode.C, KeyCode.V, KeyCode.Space,
            KeyCode.LeftShift, KeyCode.Tab
        };
        for (int i = 0; i < 217; i++) {
            bool loaded = i < 75;
            KeyCode key = main[i % main.Length];
            int[] mods = i % 13 == 0 ?
                new[] { (int)KeyCode.LeftControl } : new int[0];
            bindings.Add(new AtlasBinding {
                Id = "atlas-synthetic-" + i,
                Main = (int)key,
                Modifiers = mods,
                IsShortcut = true,
                IsLoaded = loaded,
                PluginId = loaded ? "demo.loaded." + i % 8 : "demo.offline." + i % 30,
                PluginName = loaded ?
                    new[] { "JuiceControl", "Additional Skin Effects", "FemboyMode",
                        "ClothingControl", "HSControl", "MaximumUI Gallery",
                        "Studio Keybinds", "Maker Camera" }[i % 8] :
                    "Not loaded / archived plugin " + i % 30,
                Section = "General",
                Action = i == 0 ? "Show menu" :
                    i == 29 ? "Clear all effects in H scene" :
                    "Example configurable action " + i,
                ConfigPath = "BepInEx/config/demo-" + i + ".cfg",
                LiveEntry = loaded ? new object() : null,
                LiveFile = loaded ? new object() : null
            });
        }
        bool narrow = state == "narrow";
        var model = new AtlasViewModel {
            Entries = bindings,
            Search = "",
            SelectedId = bindings[0].Id,
            SelectedKey = (int)KeyCode.Alpha0,
            Page = state == "list" ? 1 : 0,
            ShowOffline = state == "offline",
            Editing = state == "editing",
            DraftKey = (int)KeyCode.F8,
            DraftMask = 3,
            Context = state == "offline" ? "CharaStudio / Studio" :
                state == "narrow" ? "Koikatu / CustomScene" :
                "Koikatu / FreeH",
            Status = "本图仅展示配置关系，不拦截游戏或其他插件快捷键。",
            SelectKey = delegate { }, SelectBinding = delegate { },
            ChangeSearch = delegate { }, ChangePlugin = delegate { },
            ChangeFilter = delegate { }, ChangePage = delegate { },
            ChangeMask = delegate { }, ChangeShowOffline = delegate { },
            BeginEdit = delegate { }, Cancel = delegate { },
            Apply = delegate { }, StageKey = delegate { },
            Rescan = delegate { }, Close = delegate { }
        };
        var view = new AtlasMaximumUIView {
            Model = model,
            PreviewScreenWidth = narrow ? 800 : 1098,
            PreviewScreenHeight = narrow ? 600 : 745
        };
        Window root = (Window)view.Build(new BuildContext());
        return new PreviewScene {
            Slug = "keybindatlas-" + state + "-preview",
            Title = "KeybindAtlas / " + state,
            Source = "KeybindAtlas.AtlasMaximumUIView.Build",
            Detail = "Synthetic Koikatsu window/scene fixture, " + state +
                "; production MaximumUI tree, not game input",
            Widget = root,
            StateId = state == "loaded" ? "default" : state,
            Palette = ThemePalettes.MetroDark(),
            PaletteName = "Metro Dark",
            RequiredKeys = state == "list" ?
                new[] { "atlas-view-tabs", "atlas-results", "atlas-detail-content" } :
                new[] { "atlas-view-tabs", "atlas-keyboard-scroll",
                    "atlas-keys-board", "atlas-show-offline",
                    "atlas-detail-content", "atlas-search" }
        };
    }

    // These business previews use the shipped production View classes,
    // not hand-drawn mock-ups. Cover each HSControl tab independently:
    // the previous exporter did not include any HSControl/ LoveJuice cases.
    private static PreviewScene HsControl(int scenario) {
        // Production HCtrl-style single-panel layout in 3 *configuration*
        // variants, not three separate UI pages.
        int speedMode = scenario == 0 ? 2 : scenario == 1 ? 0 : 1;
        var model = new HSControlViewModel {
            Version = "0.1.6", Available = true, Enabled = true,
            SceneMode = scenario == 2 ? 1 : 0, AnimationState = scenario == 2 ? "WLoop" : "M_Idle",
            Status = "已连接当前 H 场景",
            Mode = speedMode, ManualOverride = scenario == 1,
            AutoStrength = scenario == 2,
            Band = 1, ManualSpeed = .35f,
            RangeMin = .2f, RangeMax = .8f,
            CurrentSpeed = .45f, TargetSpeed = .65f,
            GaugeFemale = 38f, GaugeMale = 27f,
            StrengthMinSeconds = 10f, StrengthMaxSeconds = 30f,
            CanForceLoop = true, CanStageMale = true,
            CanStageFemale = true, CanStageBoth = true,
            CanFinishMale = true, CanFemaleFinish = true,
            CanFinishBoth = true, AutoFemaleFinish = true,
            ChangeEnabled = delegate { }, ChangeManualOverride = delegate { },
            ChangeManualSpeed = delegate { },
            ChangeMode = delegate { }, ChangeRangeMin = delegate { },
            ChangeRangeMax = delegate { }, ChangeBand = delegate { },
            ChangeLinkage = delegate { }, ChangeGaugeMale = delegate { },
            ChangeGaugeFemale = delegate { }, ChangeAutoStrength = delegate { },
            ChangeStrengthMin = delegate { }, ChangeStrengthMax = delegate { },
            ChangeAutoMaleFinish = delegate { }, ChangeAutoFemaleFinish = delegate { },
            ChangeAutoReplay = delegate { },
            ToggleFemaleLock = delegate { }, ToggleMaleLock = delegate { },
            Reroll = delegate { },
            PlayLoop = delegate { }, PlayWeak = delegate { },
            PlayStrong = delegate { }, StageMale = delegate { },
            StageFemale = delegate { }, StageBoth = delegate { },
            FinishMale = delegate { }, FinishFemale = delegate { },
            FinishBoth = delegate { }, Close = delegate { }
        };
        Window window = (Window)new HSControlView { Model = model }.Build(new BuildContext());
        string name = scenario == 0 ? "range" : scenario == 1 ? "manual" : "band";
        return new PreviewScene {
            Slug = "hscontrol-original-" + name + "-preview",
            Title = "HSControl / HCtrl original layout",
            Source = "HSControl.HSControlView.Build",
            Detail = "Production single-panel GUIFunc parity, mode=" + speedMode,
            Widget = window,
            StateId = scenario == 0 ? "default" : name,
            RequiredKeys = scenario == 0
                ? new[] { "hscontrol-enabled", "hscontrol-female-lock",
                    "hscontrol-male-lock", "hscontrol-mode-range",
                    "hscontrol-min", "hscontrol-max", "hscontrol-aibu-explain",
                    "hscontrol-play-loop", "hscontrol-finish-female" }
                : scenario == 1
                    ? new[] { "hscontrol-enabled", "hscontrol-manual-speed",
                        "hscontrol-mode-none", "hscontrol-stage-both",
                        "hscontrol-finish-both" }
                    : new[] { "hscontrol-enabled", "hscontrol-mode-half",
                        "hscontrol-band", "hscontrol-strength-min",
                        "hscontrol-strength-max", "hscontrol-female-finish" }
        };
    }

    private static PreviewScene LoveJuicePanel() {
        var model = new LoveJuiceViewModel {
            Version = "0.4.2", Enabled = true, HasScene = true,
            ActorCount = 2, ActiveParticles = 8, MaximumParticles = 48,
            ActorNames = new[] { "示例角色 A", "示例角色 B" },
            SelectedActorIndex = 0, Face = true, SalivaAnytime = true,
            ExperimentalSpheres = false, Body = true,
            Intimate = true, Anal = true, MalePre = false, Milk = false,
            Special = false, Collision = true,
            Interval = .44f, Gravity = 8f, Damping = 1f,
            Lifetime = 1.6f, Scale = .045f, LaunchSpeed = .24f,
            MilkThreshold = 65f, MalePreThreshold = 45f,
            Integration = "SkinEffects：只读连接",
            Status = "自由 H 原生口部、身体与局部液滴预览",
            ChangeEnabled = delegate { }, ChangeFace = delegate { },
            ChangeSalivaAnytime = delegate { },
            ChangeExperimentalSpheres = delegate { },
            InspectStudio = delegate { },
            ChangeBody = delegate { }, ChangeIntimate = delegate { },
            ChangeAnal = delegate { },
            ChangeMalePre = delegate { }, ChangeMilk = delegate { },
            ChangeSpecial = delegate { },
            ChangeCollision = delegate { }, ChangeMaximum = delegate { },
            ChangePreviewChannel = delegate { }, SelectActor = delegate { },
            ChangeInterval = delegate { }, ChangeGravity = delegate { },
            ChangeDamping = delegate { }, ChangeLifetime = delegate { },
            ChangeScale = delegate { }, ChangeLaunchSpeed = delegate { },
            ChangeMilkThreshold = delegate { },
            ChangeMalePreThreshold = delegate { }, Preview = delegate { },
            Close = delegate { }
        };
        Window window = (Window)new LoveJuiceView { Model = model }
            .Build(new BuildContext());
        return new PreviewScene {
            Slug = "lovejuice-control-preview",
            Title = "LoveJuice 0.4.2",
            Source = "LoveJuice.LoveJuiceView.Build",
            Detail = "Production panel showing exact automatic triggers and collapsed advanced settings",
            Widget = window, StateId = "default",
            RequiredKeys = new[] { "lovejuice-enabled", "lovejuice-scroll",
                "lovejuice-how-to", "lovejuice-face", "lovejuice-saliva-anytime",
                "lovejuice-intimate-condition", "lovejuice-anal-condition",
                "lovejuice-source-explanation", "lovejuice-advanced",
                "lovejuice-body", "lovejuice-preview-channel" }
        };
    }

    private static PreviewScene Wardrobe(string state) {
        var model = new WardrobeViewModel {
            Version = "0.5.9", Targets = new[] { "1. 示例角色 A", "2. 示例角色 B" },
            Coordinates = new[] { "日常配装", "旅行配装", "运动配装" },
            Presets = new[] { "日常配装", "旅行配装" }, TargetIndex = 0, CoordinateIndex = 1, PresetIndex = 0,
            Name = "旅行配装", Status = "就绪。", CanWrite = true, HasTarget = true,
            SelectTarget = delegate { }, SelectCoordinate = delegate { }, SelectPreset = delegate { },
            ChangeName = delegate { }, Apply = delegate { }, Create = delegate { },
            Overwrite = delegate { }, Delete = delegate { }, Reload = delegate { }, Close = delegate { },
            ChangePage = delegate { }, ChangeAccessoryGroup = delegate { }, ChangeAccessoryQuery = delegate { },
            ChangeShoeMode = delegate { }, SetAllGarments = delegate { },
            SetFilteredAccessories = delegate { },
            ChangeHighlightOnHover = delegate { },
            ChangeAccessoryHover = delegate { }
        };
        string[] names = { "帽子", "眼镜", "围巾", "发夹", "手表", "胸针", "耳饰", "背包" };
        for (int i = 0; i < 32; i++) model.Rows.Add(new WardrobeRow {
            Slot = i, Type = 121, Item = i + 1, Group = i % 2, Label = (i + 1) + ". " + names[i % names.Length],
            Visible = i % 3 != 0, Change = delegate { }
        });
        // Clothing is now tab 0; accessory-heavy previews use tab 1.
        model.Page = state == "main" || state == "garments" ||
            state == "free-h" ? 0 : 1;
        if (state == "free-h") {
            model.CanChangeCoordinate = false;
            model.Targets = new[] { "1. 活动角色 A", "2. 活动角色 B", "3. 活动角色 C" };
            model.HasTarget = true;
            model.Status = "Free H：当前配装的服装状态可编辑，配装重载已禁用。";
        }
        if (state == "main" || state == "garments" || state == "free-h") {
            model.ShoeMode = 0;
            string[] garmentLabels = {
                "上衣", "下装", "胸衣", "内裤", "手套", "连裤袜", "袜子", "室内鞋", "室外鞋"
            };
            for (int i = 0; i < garmentLabels.Length; i++) model.Garments.Add(new WardrobeRow {
                Slot = i, Item = i + 1, Label = garmentLabels[i],
                State = i < 4 ? i % 4 : i % 2 == 0 ? 0 : 3,
                AllowedStates = i < 4 ? new[] { 0, 1, 2, 3 } : new[] { 0, 3 },
                ChangeState = delegate { }
            });
        }
        if (state == "filtered") {
            model.AccessoryGroup = 2;
            model.AccessoryQuery = model.AccessoryFilter = "围巾";
            model.HighlightOnHover = true;
        }
        if (state == "scene" || state == "scene-applying") {
            model.Scope = 1; model.CanScenePresets = true; model.HasSceneTargets = true;
            model.Presets = new[] { "旅行组合", "舞台配装" }; model.Name = "旅行组合";
            model.ChangeScope = delegate { }; model.Cancel = delegate { };
            if (state == "scene-applying") {
                model.Busy = true; model.Status = "场景预设 旅行组合：1/2（成功 1，部分 0，跳过 0）";
            }
        }
        if (state == "busy") { model.Busy = true; model.Status = "正在载入配装…"; }
        if (state == "empty") {
            model.Targets = new string[0]; model.Coordinates = new string[0];
            model.TargetIndex = -1; model.CoordinateIndex = -1; model.HasTarget = false;
            model.Rows.Clear(); model.Status = "当前场景中没有可用角色。";
        }
        if (state == "xml-error") {
            model.CanWrite = false; model.Error = "example.xml: Invalid XML at line 8. Expected closing element. Reload after repairing the source file.";
        }
        Window window = (Window)new WardrobeView { Model = model }.Build(new BuildContext());
        return new PreviewScene {
            Slug = "clothingcontrol-" + state + "-preview", Title = "ClothingControl",
            Source = "ClothingControl.WardrobeView.Build", Detail = "Synthetic wardrobe fixture; " + state,
            Widget = window, StateId = state == "main" ? "default" : state,
            Width = state == "xml-error" ? window.MinWidth : 0f,
            Height = state == "xml-error" ? window.MinHeight : 0f,
            RequiredKeys = state == "main" || state == "garments" || state == "free-h"
                ? new[] { "wardrobe-target", "wardrobe-coordinate",
                    "wardrobe-wear-all", "wardrobe-hide-all", "wardrobe-garment-rows",
                    "garment-state-0-current", "wardrobe-shoe-mode",
                    "wardrobe-preset-current" }
                : new[] { "wardrobe-target", "wardrobe-coordinate", "wardrobe-accessories",
                    "wardrobe-preset-current", "wardrobe-name", "wardrobe-apply", "wardrobe-reload",
                    "wardrobe-accessory-search", "wardrobe-highlight-hover",
                    "wardrobe-accessory-group-current", "wardrobe-hide-filtered" }
        };
    }

    private static PreviewScene Juice(string state) {
        JuiceEditorModel model = new JuiceEditorModel {
            Version = "0.2.1", Characters = new[] { "示例角色 A", "示例角色 B", "示例角色 C" },
            CharacterIndex = 0, HasCharacter = true, AllLocked = false,
            CharacterPresets = new[] { "自然效果", "雨后", "舞台妆容" },
            GroupPresets = new[] { "场景示例 A", "场景示例 B" },
            CharacterPresetIndex = 0, GroupPresetIndex = 0, CanSave = true,
            Error = string.Empty, Status = "已选择角色: 示例角色 A",
            Integration = "SkinEffects：示例扩展效果已连接。",
            NameDialogVisible = false, NamePrompt = string.Empty, Name = string.Empty, NameError = string.Empty,
            SelectCharacter = delegate { }, SelectCharacterPreset = delegate { }, SelectGroupPreset = delegate { },
            ChooseCharacterPreset = delegate { }, ChooseGroupPreset = delegate { },
            LockAll = delegate { }, ChangeName = delegate { }, Execute = delegate { }
        };
        string[] labels = { "脸部精液", "前上精液", "前下精液", "后上精液", "后下精液", "泪水", "脸红", "[Ex] 汗水", "[Ex] 水滴", "[Ex] 光泽", "[Ex] 红印", "[Ex] 眼影" };
        for (int i = 0; i < labels.Length; i++) {
            int maximum = i == 6 ? 100 : 3;
            int value = i == 6 ? 35 : i % 4;
            model.Effects.Add(new JuiceEffectRow {
                Id = "example-" + i, Name = labels[i], Maximum = maximum, Value = value,
                DisplayValue = value.ToString(), Locked = i == 2 || i == 5,
                Change = delegate { }, Lock = delegate { }
            });
        }
        if (state == "name") {
            model.NameDialogVisible = true; model.NamePrompt = "请输入汁液预设名"; model.Name = "自然效果";
        } else if (state == "xml-error") {
            model.CanSave = false;
            model.Error = "example.xml: Invalid data at line 8. Expected closing element.";
        } else if (state == "empty") {
            model.Characters = new string[0]; model.HasCharacter = false; model.Effects.Clear();
            model.CharacterPresets = new string[0]; model.GroupPresets = new string[0]; model.Status = "就绪。";
        }
        JuiceEditorView view = new JuiceEditorView { Model = model };
        return new PreviewScene {
            Slug = "juicecontrol-" + state + "-preview", Title = "JuiceControl",
            Source = "JuiceControl.JuiceEditorView.Build", Detail = "Anonymous fixture; restored pre-migration single window, " + state,
            Widget = view.Build(new BuildContext()), StateId = state == "main" ? "default" : state,
            RequiredKeys = state == "empty" ? new[] { "juice-no-character", "juice-character-preset", "juice-group-preset", "juice-command-ReloadXml" }
                : new[] { "juice-effects", "juice-lock-all", "juice-command-Fill", "juice-character-preset", "juice-group-preset", "juice-command-ReloadXml" }
        };
    }

    private static PreviewScene Accessory(int page, bool confirming = false) {
        bool copy = page == 1;
        string[] names = {
            "发夹 / 左", "发夹 / 右", "丝带", "耳环 / 左", "耳环 / 右", "项链", "胸针", "腕饰 / 左", "腕饰 / 右", "戒指", "腰带装饰", "肩饰"
        };
        AccessoryEditorModel model = new AccessoryEditorModel {
            Version = "0.7.1", Available = true, Page = page,
            Status = "就绪。",
            Summary = "饰品 12 / 槽位 48", Mapping = "按槽位编号从小到大一一对应，共 3 组。",
            Sources = new[] { "学生服（校内）", "学生服（放学）", "体操服", "泳装", "社团", "私服", "睡衣", "服装卡（示例）" },
            Destinations = new[] { "学生服（校内）", "学生服（放学）", "体操服", "泳装", "社团", "私服", "睡衣" },
            SourceIndex = 0, DestinationIndex = 1, FollowCoordinate = false,
            ImmediateSync = true, SelectionHighlight = true, ClearAfter = false,
            ReverseParent = false, SyncScroll = true,
            CanCopy = true, CanMove = true, CanInsert = true, CanAdjust = true,
            Confirming = confirming, Confirmation = confirming ? "确定移除选中的 3 个槽位内容吗？" : string.Empty,
            ChangePage = delegate { }, ChangeSource = delegate { }, ChangeDestination = delegate { },
            SelectSlot = delegate { }, SelectionCommand = delegate { }, ChangeSetting = delegate { }, Execute = delegate { }
        };
        model.Batch = List(AccessoryListRole.Batch, 48, names, new[] { 1, 2, 5 });
        model.Source = List(AccessoryListRole.Source, 48, names, new[] { 1, 2, 5 });
        model.Destination = List(AccessoryListRole.Destination, 48, names, new[] { 3, 4, 5 });
        model.Destination.Scroll = model.Source.Scroll;
        return new PreviewScene {
            Slug = "accessory-batch-manager-" + (page == 2 ? "settings" : copy ? "copy" : "batch") + (confirming ? "-confirm" : "") + "-preview",
            Title = "AccessoryBatchManager / " + (page == 2 ? "设置" : copy ? "复制与移动" : "批量管理"),
            StateId = confirming ? "confirmation" : "default",
            Source = "AccessoryBatchManager.AccessoryEditorView.Build", Detail = "Anonymous fixture; production " + (page == 2 ? "settings" : copy ? "copy" : "batch") + " page",
            Widget = new AccessoryEditorView { Model = model }.Build(new BuildContext()),
            RequiredKeys = page == 2 ? new[] { "accessory-setting-ImmediateSync", "accessory-setting-SelectionHighlight" } : copy ? new[] { "accessory-list-Source", "accessory-list-Destination", "accessory-command-Copy", "accessory-command-Adjust2UpDown" }
                : new[] { "accessory-list-Batch", "accessory-command-Remove", "accessory-command-Compact" }
        };
    }

    private static AccessoryListModel List(AccessoryListRole role, int count, string[] names, int[] selected) {
        return new AccessoryListModel {
            Role = role, Count = count, Clothing = false, CanToggleKind = true,
            Selection = new HashSet<int>(selected),
            GetName = i => (i + 1) + "  " + (i < names.Length ? names[i] : "空")
        };
    }

    private static Widget Find(Widget root, string key) {
        if (Equals(root.Key, key)) return root;
        foreach (Widget child in root.Children) {
            Widget found = Find(child, key);
            if (found != null) return found;
        }
        return null;
    }
}

internal sealed class PreviewScene {
    internal string Slug;
    internal string Title;
    internal string Source;
    internal string Detail;
    internal Widget Widget;
    internal ThemeTokens Palette = ThemePalettes.MetroLight();
    internal string PaletteName = "Metro Light";
    internal float Width;
    internal float Height;
    internal string[] RequiredKeys = new string[0];
    internal bool Gallery;
    internal string PageId;
    internal string StateId = "default";
    internal string SizeName = "standard";
    internal Func<Widget> Build;
    internal string PaintState;
    internal object PaintKey;
    internal string PaintPath;
    internal string ScrollOf;
    internal string PopupKind;
    internal object PopupKey;
    internal string PopupFilter;
    internal int PopupMenuIndex;
    internal int PopupSubmenuIndex = -1;
    internal bool PopupBottom;
    internal readonly Dictionary<string, float> HorizontalOffsets = new Dictionary<string, float>(StringComparer.Ordinal);
    internal readonly Dictionary<string, float> ScrollOffsets = new Dictionary<string, float>(StringComparer.Ordinal);

    internal PreviewScene Copy(string slug) {
        PreviewScene copy = new PreviewScene {
            Slug = slug, Title = Title, Source = Source, Detail = Detail, Widget = Widget,
            Palette = Palette, PaletteName = PaletteName, Width = Width, Height = Height,
            RequiredKeys = RequiredKeys, Gallery = Gallery, PageId = PageId,
            StateId = StateId, SizeName = SizeName, Build = Build,
            PaintState = PaintState, PaintKey = PaintKey, PaintPath = PaintPath,
            ScrollOf = ScrollOf, PopupKind = PopupKind, PopupKey = PopupKey,
            PopupFilter = PopupFilter, PopupMenuIndex = PopupMenuIndex,
            PopupSubmenuIndex = PopupSubmenuIndex, PopupBottom = PopupBottom
        };
        foreach (KeyValuePair<string, float> pair in ScrollOffsets) copy.ScrollOffsets.Add(pair.Key, pair.Value);
        foreach (KeyValuePair<string, float> pair in HorizontalOffsets) copy.HorizontalOffsets.Add(pair.Key, pair.Value);
        return copy;
    }
}
