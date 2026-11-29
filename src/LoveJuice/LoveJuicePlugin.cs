using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using BepInEx;
using BepInEx.Configuration;
using KKAPI;
using MaximumUI;
using UnityEngine;

[assembly: System.Reflection.AssemblyFileVersion(LoveJuice.LoveJuicePlugin.Version)]

namespace LoveJuice {
    [BepInDependency(KoikatuAPI.GUID)]
    [BepInDependency("Marco.SkinEffects", BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency("MaxMixAlex.FemboyMode", BepInDependency.DependencyFlags.SoftDependency)]
    [BepInProcess(KoikatuAPI.GameProcessName)]
    [BepInProcess(KoikatuAPI.GameProcessNameSteam)]
    [BepInPlugin(GUID, Name, Version)]
    public sealed class LoveJuicePlugin : BaseUnityPlugin {
        public const string GUID = "MaxMixAlex.LoveJuice";
        public const string Name = "LoveJuice";
        public const string Version = "0.4.2";

        private static readonly FieldInfo FemaleField = typeof(HSceneProc).GetField("lstFemale",
            BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        private static readonly FieldInfo MaleField = typeof(HSceneProc).GetField("male",
            BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        private static readonly FieldInfo Male1Field = typeof(HSceneProc).GetField("male1",
            BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        private static LoveJuicePlugin instance;

        private ConfigEntry<bool> masterEnabled, face, salivaAnytime, body, intimate, anal, malePre, milk, special, collision, experimentalSpheres;
        private ConfigEntry<int> maxActive, previewChannel;
        private ConfigEntry<float> interval, gravity, drag, lifetime, scale, launchSpeed, milkThreshold, malePreThreshold;
        private ConfigEntry<KeyboardShortcut> preview, panelShortcut;
        private LoveJuiceView panel;
        private bool panelVisible;
        private int panelRevision;
        private float nextPanelRefresh;
        private string panelStatus = "就绪。";
        private const string MountId = GUID + ".window";
        private readonly OptionalEffectBridge integrations = new OptionalEffectBridge();
        private readonly Dictionary<ChaControl, Actor> actors = new Dictionary<ChaControl, Actor>();
        private readonly LiveActorRoster<ChaControl> roster = new LiveActorRoster<ChaControl>();
        private StudioLiquidPool visuals;
        private NativeMetaballPool nativeVisuals;
        private HSceneProc scene;
        private float nextProbe, nextResolve;
        private readonly System.Random random = new System.Random();
        private float manualSalivaUntil;

        private sealed class Actor {
            internal ChaControl Character;
            internal Transform Mouth, Torso, Pelvis, Anus, ChestLeft, ChestRight, Alternate;
            internal Transform TrackedTop, TrackedHeadRoot, TrackedBodyRoot;
            internal int LastBoneProbe;
            internal bool ChestLeftIsFallback, ChestRightIsFallback;
            internal float FaceTime, BodyTime, IntimateTime, AnalTime, MalePreTime, MilkTime, SpecialTime;
            internal int FaceLevel, BodyLevel, IntimateLevel, AnalLevel, SpecialLevel;
            internal readonly LiquidLevelEvents LevelChanges = new LiquidLevelEvents();
        }

        public bool IsEnabled { get { return isActiveAndEnabled && masterEnabled != null && masterEnabled.Value; } }
        public static int ActiveDrops { get {
            if (instance == null) return 0;
            return (instance.nativeVisuals == null ? 0 :
                instance.nativeVisuals.ActiveCount) +
                (instance.visuals == null ? 0 : instance.visuals.ActiveCount);
        } }

        // Optional readback/write interface for independent integrations.
        // The adapter never touches game overlays or another plugin's state.
        private ConfigEntry<bool> FindToggle(string key) {
            switch (key) {
                case "Enabled": return masterEnabled;
                case "Face": return face;
                case "Body": return body;
                case "Intimate": return intimate;
                case "Anal": return anal;
                case "MalePre": return malePre;
                case "Milk": return milk;
                case "Special": return special;
                default: return null;
            }
        }

        public static bool TryGetSetting(string key, out bool value) {
            value = false;
            LoveJuicePlugin plugin = instance;
            if (plugin == null || !plugin.isActiveAndEnabled) return false;
            ConfigEntry<bool> setting = plugin.FindToggle(key);
            if (setting == null) return false;
            value = setting.Value;
            return true;
        }

        public static bool TrySetSetting(string key, bool value) {
            LoveJuicePlugin plugin = instance;
            if (plugin == null || !plugin.isActiveAndEnabled) return false;
            ConfigEntry<bool> setting = plugin.FindToggle(key);
            if (setting == null) return false;
            setting.Value = value;
            if (plugin.panelVisible) plugin.RefreshPanel();
            return setting.Value == value;
        }

        public static bool ShowControlPanel() {
            LoveJuicePlugin plugin = instance;
            if (plugin == null || !plugin.isActiveAndEnabled) return false;
            plugin.OpenPanel();
            return true;
        }

        private void Awake() {
            instance = this;
            masterEnabled = Config.Bind("General", "Enabled", false,
                "Enable native Studio liquid drips in active H scenes. Off by default until selected by the user.");
            preview = Config.Bind("General", "Preview key", new KeyboardShortcut(KeyCode.F9),
                "Emit native Studio particles from the currently selected active H scene actor.");
            panelShortcut = Config.Bind("General", "Control panel key",
                new KeyboardShortcut(KeyCode.F9, KeyCode.LeftControl),
                "Ctrl+F9 toggles the LoveJuice window; F9 emits the selected preview.");
            previewChannel = Config.Bind("General", "Preview channel", 0,
                "Preview liquid type for Free H: 0 water, 1 mouth, 2 body, 4 milk, 5 special, 6 intimate, 7 pre-fluid, 8 anal.");
            face = Config.Bind("Sources", "Saliva strings", true,
                "Enable native 3-D mouth droplets (the obsolete strand mesh is not used). Kisses are not the sole trigger.");
            salivaAnytime = Config.Bind("Sources", "Saliva strings outside kissing", true,
                "Allow mouth droplets during oral actions or while face-drool/SkinEffects readback is present. F9 mouth preview works regardless.");
            body = Config.Bind("Sources", "Body drips", true,
                "Read current body overlay / optional SkinEffects levels, including JuiceControl changes.");
            intimate = Config.Bind("Sources", "Intimate fluid drips", true,
                "Use SkinEffects PussyJuiceBody wetness for female intimate fluid during non-anal scenes.");
            anal = Config.Bind("Sources", "Anal fluid drips", true,
                "Native anal-loop plus positive SkinEffects PussyJuiceBody level; emit only if a genuine anal-opening bone is found.");
            malePre = Config.Bind("Sources", "Male pre-fluid drips", false,
                "Opt-in viscous glans-tip droplets in active Free H loops: primary male gauge, or marked FemboyMode heroine's female gauge.");
            malePreThreshold = Config.Bind("Sources", "Male pre-fluid gauge threshold", 45f,
                "Minimum native male gauge for optional periodic pre-fluid drips; this is a proxy, not a dedicated native event.");
            milk = Config.Bind("Sources", "Milk emission", false,
                "Enable independent chest-source droplets during active loop scenes above the gauge threshold.");
            milkThreshold = Config.Bind("Sources", "Milk gauge threshold", 65f,
                "Female gauge needed for the optional milk channel; independent of body overlay state.");
            special = Config.Bind("Sources", "Marked geometry drips", false,
                "Enable the independent native liquid channel when FemboyMode marks a character.");
            collision = Config.Bind("Physics", "World collision", true,
                "Recycle a drop when its ballistic trajectory first touches a world collider.");
            maxActive = Config.Bind("Performance", "Max active drops", 48,
                "Hard native particle budget across all pooled Studio emitters.");
            interval = Config.Bind("Performance", "Emission interval", .44f,
                "Seconds between events from one active liquid source (new default 0.44s). Existing saved settings are preserved.");
            gravity = Config.Bind("Physics", "Gravity", 8f, "World-space droplet gravity.");
            drag = Config.Bind("Physics", "Air damping", 1.0f, "Ballistic velocity damping.");
            lifetime = Config.Bind("Physics", "Drop lifetime", 1.6f, "Maximum seconds a droplet stays visible.");
            scale = Config.Bind("Visual", "Prefab scale multiplier", .045f,
                "Multiply the original Studio liquid ParticleSystem transform scale.");
            launchSpeed = Config.Bind("Physics", "Launch speed", .24f,
                "Additional initial speed, relative to the source bone orientation.");
            // The old sphere+trail implementation was unverified and was
            // rejected in actual visual acceptance. Keep it available only
            // behind an explicit diagnostic switch, OFF by default.
            experimentalSpheres = Config.Bind("Experimental",
                "Enable unverified material spheres", false,
                "Disabled by default. The previous sphere/trail drops are not proven Studio liquid geometry. Inspect installed Studio native assets before opting into this fallback.");
            visuals = new StudioLiquidPool(message => Logger.LogWarning(message));
            nativeVisuals = new NativeMetaballPool(message => Logger.LogWarning(message));
            if (previewChannel.Value == 3) previewChannel.Value = 1; // removed shower selector
            Logger.LogInfo(Name + " " + Version + " loaded; native Studio liquid catalog available on demand.");
        }

        private static Transform Bone(ChaControl character, params string[] names) {
            if (character == null) return null;
            Transform root = character.objTop == null ? character.transform : character.objTop.transform;
            if (root == null) return null;
            Transform[] transforms = root.GetComponentsInChildren<Transform>(true);
            for (int k = 0; k < names.Length; k++) {
                string desired = names[k];
                for (int i = 0; i < transforms.Length; i++) {
                    Transform item = transforms[i];
                    if (item != null && string.Equals(item.name, desired, StringComparison.OrdinalIgnoreCase))
                        return item;
                }
            }
            return null;
        }

        private static Transform HeadRoot(ChaControl cha) {
            return cha.objHeadBone != null ? cha.objHeadBone.transform :
                cha.objHead != null ? cha.objHead.transform : cha.transform;
        }

        private static Transform BodyRoot(ChaControl cha) {
            return cha.objBodyBone != null ? cha.objBodyBone.transform : cha.transform;
        }

        private static void RebindActorBones(Actor actor) {
            ChaControl cha = actor.Character;
            if (cha == null) return;
            Transform headRoot = HeadRoot(cha), bodyRoot = BodyRoot(cha);
            // Prefer actual animated nipple/end bones. The regular bust
            // joint is only a fallback: its local offset is handled below.
            Transform leftTip = Bone(cha, "cf_j_bnip02_L", "cf_s_bnip025_L",
                "cf_J_Nip_L", "cf_J_Bust03_L", "cf_J_Bust02_L");
            Transform rightTip = Bone(cha, "cf_j_bnip02_R", "cf_s_bnip025_R",
                "cf_J_Nip_R", "cf_J_Bust03_R", "cf_J_Bust02_R");
            Transform left = leftTip ?? Bone(cha,
                "cf_J_Bust01_L", "cf_J_Bust00_L", "cf_s_bust03_L");
            Transform right = rightTip ?? Bone(cha,
                "cf_J_Bust01_R", "cf_J_Bust00_R", "cf_s_bust03_R");
            actor.TrackedTop = cha.objTop == null ? null : cha.objTop.transform;
            actor.TrackedHeadRoot = headRoot;
            actor.TrackedBodyRoot = bodyRoot;
            actor.Mouth = Bone(cha, "cf_J_MouthBase", "cf_J_Mouth", "cf_J_MouthMove", "cf_J_Head") ?? headRoot;
            actor.Torso = Bone(cha, "cf_J_Spine03", "cf_J_Spine02", "cf_J_Hips") ?? bodyRoot;
            // A pelvis root, a bust root and the shaft BASE are not
            // anatomically valid liquid outlets. Skip rather than spawn
            // from the wrong body part if the expected tip is unavailable.
            actor.Pelvis = Bone(cha, "cf_J_Kokan", "cf_J_Kokan_00");
            // Never substitute a hip or buttock joint for the anal outlet.
            actor.Anus = Bone(cha, "cf_J_Ana", "cf_J_Ana00",
                "cf_J_Anus", "cf_J_Anal", "cf_J_Anal_00");
            actor.ChestLeft = left;
            actor.ChestRight = right;
            actor.ChestLeftIsFallback = leftTip == null;
            actor.ChestRightIsFallback = rightTip == null;
            actor.Alternate = Bone(cha, "cm_J_dan109_00",
                "cm_J_dan109", "cm_j_dan109_00");
            actor.LastBoneProbe = Time.frameCount;
        }

        private static void EnsureActorBones(Actor actor) {
            ChaControl cha = actor == null ? null : actor.Character;
            if (cha == null) return;
            Transform top = cha.objTop == null ? null : cha.objTop.transform;
            bool rigChanged = !ReferenceEquals(actor.TrackedTop, top) ||
                !ReferenceEquals(actor.TrackedHeadRoot, HeadRoot(cha)) ||
                !ReferenceEquals(actor.TrackedBodyRoot, BodyRoot(cha));
            bool unresolved = ReferenceEquals(actor.Mouth, actor.TrackedHeadRoot) ||
                actor.Alternate == null || actor.Pelvis == null ||
                actor.Anus == null ||
                actor.ChestLeftIsFallback || actor.ChestRightIsFallback;
            if (rigChanged || unresolved && Time.frameCount - actor.LastBoneProbe >= 180)
                RebindActorBones(actor);
        }

        private Actor DiscoverActor(ChaControl cha) {
            if (cha == null) return null;
            Actor actor = new Actor { Character = cha };
            RebindActorBones(actor);
            return actor;
        }

        private bool HasActiveSceneCharacter(ChaControl character) {
            return character != null && actors.ContainsKey(character) &&
                character.visibleAll && character.hiPoly &&
                scene != null && scene.flags != null && scene.flags.isFreeH;
        }

        // Optional public integration for other plugins. No dependency is
        // required, and calls outside the current H scene do not create objects.
        public static bool Emit(ChaControl character, LoveJuiceChannel channel, int count) {
            return instance != null && instance.EmitExplicit(character, channel, count);
        }

        private bool EmitExplicit(ChaControl character, LoveJuiceChannel kind, int count) {
            if (!IsEnabled || (nativeVisuals == null && visuals == null) ||
                !StudioLiquidCatalog.Valid(kind) ||
                !HasActiveSceneCharacter(character)) return false;
            Actor actor;
            if (!actors.TryGetValue(character, out actor)) return false;
            bool spawned = false;
            count = Math.Max(0, Math.Min(12, count));
            for (int i = 0; i < count; i++) spawned |= EmitFrom(actor, kind, i);
            return spawned;
        }

        private float RandomSigned() { return (float)(random.NextDouble() * 2.0 - 1.0); }

        private bool EmitFrom(Actor actor, LoveJuiceChannel kind, int n) {
            // Default path is the game's actual physically simulated
            // MetaballShoot/UpdateMeta, not a textured sphere. Historical
            // sphere+trail approximation remains explicitly experimental.
            // Every channel now shares the same real 3-D native Metaball
            // renderer. In particular, mouth drops are NOT a custom strand.
            if (kind == LoveJuiceChannel.Shower) return false;
            if ((kind == LoveJuiceChannel.Intimate ||
                kind == LoveJuiceChannel.AnalFluid) &&
                actor.Character.sex != 1) return false;
            if (kind == LoveJuiceChannel.MalePre && actor.Character.sex != 0 &&
                !(actor.Character.sex == 1 && integrations.IsMarked(actor.Character)))
                return false;
            Transform source = kind == LoveJuiceChannel.Saliva ? actor.Mouth :
                kind == LoveJuiceChannel.Intimate ? actor.Pelvis :
                kind == LoveJuiceChannel.AnalFluid ? actor.Anus :
                kind == LoveJuiceChannel.MalePre ? actor.Alternate :
                kind == LoveJuiceChannel.Milk ? (n % 2 == 0 ? actor.ChestLeft : actor.ChestRight) :
                kind == LoveJuiceChannel.Special && actor.Alternate != null ? actor.Alternate : actor.Torso;
            if (source == null || (nativeVisuals == null && visuals == null) ||
                (kind == LoveJuiceChannel.Special && actor.Alternate == null)) return false;
            bool leftChest = n % 2 == 0;
            Vector3 local = kind == LoveJuiceChannel.Saliva ?
                new Vector3(0f, -.008f, .018f) :
                kind == LoveJuiceChannel.Intimate ? new Vector3(0f, -.012f, .010f) :
                kind == LoveJuiceChannel.AnalFluid ? Vector3.zero :
                kind == LoveJuiceChannel.MalePre ? Vector3.zero :
                kind == LoveJuiceChannel.Milk ?
                    (leftChest ? actor.ChestLeftIsFallback : actor.ChestRightIsFallback)
                        ? new Vector3(0f, 0f, .050f)
                        : new Vector3(0f, 0f, .005f) :
                new Vector3(0f, -.08f, .025f);
            Vector3 origin = source.TransformPoint(local);
            // The Studio liquid ITEM supplies its native material, but not
            // its continuous shower emitter. Individual droplets begin near
            // the body, move gently, then fall under world gravity.
            float speed = DropletPhysics.Clamp(launchSpeed.Value, 0f, 5f) * .09f;
            Vector3 velocity = source.TransformDirection(new Vector3(
                RandomSigned() * .008f, -.22f * speed,
                RandomSigned() * .009f));
            velocity += Vector3.down * (.035f + speed * .40f);
            if (kind == LoveJuiceChannel.MalePre)
                velocity += source.forward * (.014f + speed * .12f);
            if (kind == LoveJuiceChannel.Milk)
                velocity += source.forward * .010f;
            if (experimentalSpheres.Value)
                return visuals != null && visuals.Spawn(kind, origin, velocity,
                    DropletPhysics.Clamp(scale.Value, .001f, .3f),
                    DropletPhysics.Clamp(lifetime.Value, .2f, 8f),
                    Math.Max(1, Math.Min(128, maxActive.Value)),
                    gravity.Value, drag.Value, collision.Value);
            return nativeVisuals != null && nativeVisuals.Spawn(
                actor.Character, kind, origin, velocity,
                Math.Max(1, Math.Min(128, maxActive.Value)),
                launchSpeed.Value);
        }

        private void OnSceneChanged(HSceneProc next) {
            panelRevision++;
            panelStatus = next == null ? "尚未进入场景。" : "已连接当前场景。";
            scene = next;
            manualSalivaUntil = 0f;
            actors.Clear();
            roster.Replace(null);
            integrations.Reset();
            nextResolve = 0f;
            if (visuals != null) visuals.Attach(scene == null ? null : scene.transform);
            if (nativeVisuals != null) nativeVisuals.Attach(scene);
        }

        private void AddActorToRoster(ChaControl cha, HashSet<ChaControl> seen, List<ChaControl> order) {
            if (cha == null || !cha.visibleAll || !cha.hiPoly || !seen.Add(cha)) return;
            order.Add(cha);
            Actor existing;
            if (!actors.TryGetValue(cha, out existing)) actors.Add(cha, DiscoverActor(cha));
            else EnsureActorBones(existing);
        }

        private void RefreshRoster() {
            if (scene == null) return;
            HashSet<ChaControl> seen = new HashSet<ChaControl>();
            List<ChaControl> order = new List<ChaControl>();
            // The vanilla H scene has a distinct male field in addition
            // to the 1–2 heroine list. Read *both*; don't enumerate every
            // ChaControl in the scene, which could include inactive NPCs.
            IList female = FemaleField == null ? null : FemaleField.GetValue(scene) as IList;
            if (female != null)
                foreach (object entry in female) AddActorToRoster(entry as ChaControl, seen, order);
            ChaControl male = MaleField == null ? null : MaleField.GetValue(scene) as ChaControl;
            AddActorToRoster(male, seen, order);
            // Optional second male performer in 3P/MMF scenes.
            ChaControl male1 = Male1Field == null ? null : Male1Field.GetValue(scene) as ChaControl;
            AddActorToRoster(male1, seen, order);
            List<ChaControl> stale = null;
            foreach (ChaControl cha in actors.Keys)
                if (!seen.Contains(cha)) {
                    if (stale == null) stale = new List<ChaControl>();
                    stale.Add(cha);
                }
            if (stale != null) foreach (ChaControl cha in stale) actors.Remove(cha);
            if (roster.Replace(order)) {
                panelRevision++;
                nextPanelRefresh = 0f;
            }
        }

        private static string ActorDisplayName(ChaControl character) {
            if (character == null) return "角色";
            string name = character.chaFile != null && character.chaFile.parameter != null
                ? character.chaFile.parameter.fullname : null;
            return string.IsNullOrEmpty(name) ? character.name : name;
        }

        private string[] ActorNames() {
            string[] names = new string[roster.Count];
            for (int i = 0; i < names.Length; i++)
                names[i] = (i + 1) + ". " + ActorDisplayName(roster.At(i));
            return names;
        }

        private int SkinLevel(ChaControl cha, params string[] kinds) {
            int level = -1;
            foreach (string kind in kinds) {
                int value = integrations.Level(cha, kind);
                if (value >= 0) level = Math.Max(level, value);
            }
            return level;
        }

        private void UpdateLevels(Actor actor) {
            ChaControl cha = actor.Character;
            // Facial cum is not saliva. Mouth readback must come from
            // actual SkinEffects drool/saliva levels (or live kiss/oral cues).
            actor.FaceLevel = Math.Max(0, SkinLevel(cha, "DroolFace", "SalivaFace"));
            int fromBody = Math.Max(
                Math.Max(cha.GetSiruFlags(ChaFileDefine.SiruParts.SiruFrontUp),
                    cha.GetSiruFlags(ChaFileDefine.SiruParts.SiruFrontDown)),
                Math.Max(cha.GetSiruFlags(ChaFileDefine.SiruParts.SiruBackUp),
                    cha.GetSiruFlags(ChaFileDefine.SiruParts.SiruBackDown)));
            actor.BodyLevel = Math.Max(fromBody, Math.Max(0, SkinLevel(cha, "WetBody")));
            // The installed legacy SkinEffects exposes this separately from
            // sweat; body overlays must not trigger the intimate source.
            actor.IntimateLevel = cha.sex == 1 ? Math.Max(0, SkinLevel(cha, "PussyJuiceBody")) : 0;
            bool activeLoop = scene != null && scene.flags != null &&
                (scene.flags.nowAnimStateName ?? string.Empty).IndexOf(
                    "Loop", StringComparison.OrdinalIgnoreCase) >= 0;
            actor.AnalLevel = LiquidSourceTriggers.AnalFluidLevel(
                cha.sex, scene != null && scene.flags != null &&
                scene.flags.isAnalPlay, activeLoop, actor.IntimateLevel);
            actor.SpecialLevel = special.Value && integrations.IsMarked(cha) ? actor.BodyLevel : 0;

            LiquidLevelBursts bursts = actor.LevelChanges.Observe(
                actor.FaceLevel, actor.BodyLevel, actor.SpecialLevel,
                actor.IntimateLevel, actor.AnalLevel);
            // Match the currently selected effect sources; one readback rise
            // produces a bounded native burst before the periodic drips.
            if (face.Value && salivaAnytime.Value && cha.sex == 1)
                for (int i = 0; i < bursts.Face; i++)
                    EmitFrom(actor, LoveJuiceChannel.Saliva, i);
            if (body.Value) for (int i = 0; i < bursts.Body; i++)
                EmitFrom(actor, LoveJuiceChannel.Body, i);
            if (intimate.Value && (scene == null || scene.flags == null ||
                !scene.flags.isAnalPlay))
                for (int i = 0; i < bursts.Intimate; i++)
                    EmitFrom(actor, LoveJuiceChannel.Intimate, i);
            if (anal.Value)
                for (int i = 0; i < bursts.Anal; i++)
                    EmitFrom(actor, LoveJuiceChannel.AnalFluid, i);
            if (special.Value) for (int i = 0; i < bursts.Special; i++)
                EmitFrom(actor, LoveJuiceChannel.Special, i);
        }

        private void TickSource(Actor actor, LoveJuiceChannel kind, int level,
            ref float timer, float delta) {
            if (level <= 0) { timer = 0f; return; }
            // Viscous effects should not erupt into a spray at high level.
            // Scale cadence gently rather than dividing by sqrt(level).
            float period = DropletPhysics.Clamp(interval.Value, .12f, 4f) /
                (1f + .16f * Mathf.Clamp(level - 1, 0f, 9f));
            timer += delta;
            if (timer < period) return;
            timer -= period;
            timer = Mathf.Min(timer, period);
            EmitFrom(actor, kind, random.Next(0, 2));
        }

        // Mouth now uses precisely the same 3-D native droplet channel
        // and source timing as body, milk and intimate fluids. No strand
        // renderer, detached mesh chain or fake fixed mouth-to-mouth anchor.
        private void TickSaliva(float delta) {
            bool explicitPreview = Time.unscaledTime < manualSalivaUntil;
            // Explicit F9 preview must work even when automatic mouth
            // emissions are turned off, just as it did before replacing
            // the obsolete custom strand renderer.
            if ((!face.Value && !explicitPreview) ||
                scene == null || scene.flags == null)
                return;
            bool nativeKiss = LiquidSourceTriggers.KissAnimationSignal(
                scene.flags.nowAnimStateName,
                scene.flags.click == HFlag.ClickKind.mouth);
            int mode = (int)scene.flags.mode;
            bool oralScene = mode == 1 || mode == 6 || mode == 8;
            foreach (Actor actor in actors.Values) {
                if (actor.Character == null || actor.Character.sex != 1 ||
                    actor.Mouth == null) continue;
                bool enabled = LiquidSourceTriggers.SalivaActive(
                    nativeKiss, oralScene, actor.FaceLevel > 0,
                    explicitPreview, salivaAnytime.Value);
                TickSource(actor, LoveJuiceChannel.Saliva, enabled ?
                    Mathf.Max(1, actor.FaceLevel) : 0,
                    ref actor.FaceTime, delta);
            }
        }

        private void Update() {
            if (panelShortcut != null && panelShortcut.Value.IsDown() &&
                !MaximumUIRuntime.IsAnyTextFieldFocused && !MaximumUIRuntime.IsModalOpen) {
                if (panelVisible) ClosePanel(); else OpenPanel();
            }
            if (panelVisible && Time.unscaledTime >= nextPanelRefresh) {
                nextPanelRefresh = Time.unscaledTime + .2f;
                RefreshPanel();
            }
            if (!IsEnabled) {
                if (scene != null) OnSceneChanged(null);
                return;
            }
            if (Time.unscaledTime >= nextProbe) {
                nextProbe = Time.unscaledTime + .65f;
                HSceneProc observed = UnityEngine.Object.FindObjectOfType<HSceneProc>();
                // Do not create emitters in story mode or other H scenes.
                if (observed != null && (observed.flags == null ||
                    !observed.flags.isFreeH)) observed = null;
                if (!ReferenceEquals(scene, observed)) OnSceneChanged(observed);
            }
            if (scene == null || scene.flags == null || scene.isEnd) return;
            if ((int)scene.flags.mode < 0) return;
            if (Time.unscaledTime >= nextResolve) {
                nextResolve = Time.unscaledTime + .3f;
                RefreshRoster();
                foreach (Actor actor in actors.Values) UpdateLevels(actor);
            }
            if (preview.Value.IsDown() && !panelShortcut.Value.IsDown())
                PreviewFromPanel();
            float dt = DropletPhysics.Clamp(Time.deltaTime, 0f, .15f);
            string state = scene.flags.nowAnimStateName ?? string.Empty;
            bool activeLoop = state.IndexOf("Loop", StringComparison.Ordinal) >= 0;
            ChaControl primaryMale = MaleField == null ? null : MaleField.GetValue(scene) as ChaControl;
            if (primaryMale == null && Male1Field != null)
                primaryMale = Male1Field.GetValue(scene) as ChaControl;
            int milkLevel = milk.Value && activeLoop &&
                scene.flags.gaugeFemale >= DropletPhysics.Clamp(milkThreshold.Value, 0f, 100f)
                ? Mathf.Clamp(Mathf.RoundToInt(scene.flags.gaugeFemale / 33f), 1, 3) : 0;
            foreach (Actor actor in actors.Values) {
                if (body.Value) TickSource(actor, LoveJuiceChannel.Body, actor.BodyLevel, ref actor.BodyTime, dt);
                if (intimate.Value && actor.Character.sex == 1 &&
                    !scene.flags.isAnalPlay)
                    TickSource(actor, LoveJuiceChannel.Intimate, actor.IntimateLevel,
                        ref actor.IntimateTime, dt);
                if (anal.Value && actor.Character.sex == 1)
                    TickSource(actor, LoveJuiceChannel.AnalFluid, actor.AnalLevel,
                        ref actor.AnalTime, dt);
                if (malePre.Value) {
                    bool marked = actor.Character.sex == 1 &&
                        integrations.IsMarked(actor.Character);
                    bool eligible = marked ||
                        ReferenceEquals(actor.Character, primaryMale);
                    int maleLevel = LiquidSourceTriggers.MalePreLevel(
                        actor.Character.sex, marked, activeLoop, eligible,
                        scene.flags.gaugeMale, scene.flags.gaugeFemale,
                        malePreThreshold.Value);
                    TickSource(actor, LoveJuiceChannel.MalePre,
                        actor.Alternate != null ? maleLevel : 0,
                        ref actor.MalePreTime, dt);
                }
                // Do not turn a scene-wide female gauge into milk emissions
                // on the male's fallback torso anchor.
                if (milk.Value && actor.Character.sex == 1)
                    TickSource(actor, LoveJuiceChannel.Milk, milkLevel, ref actor.MilkTime, dt);
                if (special.Value) TickSource(actor, LoveJuiceChannel.Special,
                    actor.SpecialLevel, ref actor.SpecialTime, dt);
            }
            TickSaliva(dt);
            if (nativeVisuals != null) nativeVisuals.Tick(dt);
            if (experimentalSpheres.Value && visuals != null)
                visuals.Tick(dt, gravity.Value, drag.Value, collision.Value);
        }

        private void OpenPanel() {
            if (panel == null) {
                MaximumUIRuntime.EnsureHost();
                panel = new LoveJuiceView();
                MaximumUIRuntime.Mount(MountId, panel, new MountOptions {
                    Visible = false, BuildEveryFrame = false,
                    SoftMouseCapture = true, SoftKeyboardCapture = true, SortOrder = 145
                });
            }
            panelVisible = true;
            panelRevision++;
            RefreshPanel();
            MaximumUIRuntime.SetVisible(MountId, true);
            MaximumUIRuntime.Focus(MountId);
        }

        private void ClosePanel() {
            panelVisible = false;
            panelRevision++;
            if (panel != null) MaximumUIRuntime.SetVisible(MountId, false);
        }

        private void PreviewFromPanel() {
            if (!IsEnabled || scene == null || scene.flags == null || scene.isEnd ||
                roster.Selected == null) {
                panelStatus = "当前无可用角色或效果未启用。";
                return;
            }
            LoveJuiceChannel channel = (LoveJuiceChannel)previewChannel.Value;
            if (channel == LoveJuiceChannel.Saliva) {
                manualSalivaUntil = Time.unscaledTime + 3f;
                panelStatus = "已触发 3 秒口部原生液滴预览；不要求亲吻动作。";
                return;
            }
            int emitted = 0;
            Actor actor;
            if (actors.TryGetValue(roster.Selected, out actor))
                for (int i = 0; i < 4; i++)
                    if (EmitFrom(actor, channel, i)) emitted++;
            panelStatus = emitted > 0
                ? "已为 " + ActorDisplayName(roster.Selected) +
                    " 启动 " + emitted + " 次原生物理液体。"
                : "未发射：素材、粒子预算或骨骼不可用；请检查 BepInEx 日志。";
        }

        private void RefreshPanel() {
            if (!panelVisible || panel == null) return;
            Actor selected = null;
            if (roster.Selected != null) actors.TryGetValue(roster.Selected, out selected);
            bool sceneReady = scene != null && scene.flags != null &&
                scene.flags.isFreeH && !scene.isEnd;
            bool nativeObject = sceneReady && scene.objMetaball != null;
            string nativeSummary = !sceneReady
                ? "液滴引擎：仅自由 H 可用"
                : !nativeObject ? "液滴引擎：未找到原生 Metaball 容器"
                    : "液滴引擎：已检测到原生 Metaball 容器";
            bool analPlay = sceneReady && scene.flags.isAnalPlay;
            int sex = selected == null || selected.Character == null ?
                -1 : selected.Character.sex;
            int faceLevel = selected == null ? 0 : selected.FaceLevel;
            bool kissing = sceneReady && LiquidSourceTriggers.KissAnimationSignal(
                scene.flags.nowAnimStateName,
                scene.flags.click == HFlag.ClickKind.mouth);
            int nativeMode = sceneReady ? (int)scene.flags.mode : -1;
            bool oral = nativeMode == 1 || nativeMode == 6 || nativeMode == 8;
            bool mouthReady = face.Value && sex == 1 &&
                LiquidSourceTriggers.SalivaActive(kissing, oral,
                    faceLevel > 0, false, salivaAnytime.Value);
            string sourceInfo = selected == null
                ? "选择角色后查看实际触发条件和滴落位置。"
                : "口部：" + (mouthReady ? "符合" : "等待") +
                    "（接吻；或开启扩展时口部动作/[Ex]口水 " + faceLevel +
                    "），嘴部骨骼\n" +
                  "身体：" + (body.Value && selected.BodyLevel > 0 ? "符合" : "等待") +
                    "（原生身体沾液或[Ex]湿身 " + selected.BodyLevel +
                    "），躯干\n" +
                  "爱液：" + (intimate.Value && !analPlay &&
                    selected.IntimateLevel > 0 ? "符合" : "等待") +
                    "（[Ex]爱液 " + selected.IntimateLevel +
                    "，非肛交），阴部骨骼\n" +
                  "肛门爱液：" + (anal.Value && selected.AnalLevel > 0 &&
                    selected.Anus != null ? "符合" : "等待") +
                    "（肛交循环动作＋[Ex]爱液 " + selected.AnalLevel +
                    "），肛门骨骼" +
                    (selected.Anus == null ? "（未找到）" : "");
            int token = panelRevision;
            Func<bool> live = () => panelVisible && panelRevision == token;
            LoveJuiceViewModel m = new LoveJuiceViewModel {
                Version = Version, Enabled = IsEnabled,
                HasScene = scene != null && scene.flags != null && !scene.isEnd,
                ActorCount = roster.Count, ActorNames = ActorNames(),
                SelectedActorIndex = roster.SelectedIndex, ActiveParticles = ActiveDrops,
                NativeSourceState = nativeSummary,
                CurrentAnimation = sceneReady ?
                    (scene.flags.nowAnimStateName ?? string.Empty) : string.Empty,
                SelectedFaceLevel = selected == null ? -1 : selected.FaceLevel,
                SelectedBodyLevel = selected == null ? -1 : selected.BodyLevel,
                SelectedIntimateLevel = selected == null ||
                    selected.Character == null ||
                    selected.Character.sex != 1 ? -1 :
                    selected.IntimateLevel,
                SelectedAnalLevel = selected == null ||
                    selected.Character == null ||
                    selected.Character.sex != 1 ? -1 :
                    selected.AnalLevel,
                SourceExplanation = sourceInfo,
                Status = panelStatus, Integration = integrations.HasSkinEffects
                    ? "SkinEffects：已连接（仅读取状态）。"
                    : "SkinEffects：未连接，使用游戏自身状态。",
                Face = face.Value, SalivaAnytime = salivaAnytime.Value,
                ExperimentalSpheres = experimentalSpheres.Value,
                Body = body.Value, Intimate = intimate.Value, Anal = anal.Value,
                MalePre = malePre.Value, Milk = milk.Value,
                Special = special.Value, Collision = collision.Value,
                MaximumParticles = maxActive.Value, PreviewChannel = previewChannel.Value,
                Interval = interval.Value, Gravity = gravity.Value, Damping = drag.Value,
                Lifetime = lifetime.Value, Scale = scale.Value, LaunchSpeed = launchSpeed.Value,
                MilkThreshold = milkThreshold.Value, MalePreThreshold = malePreThreshold.Value,
                Close = () => { if (live()) ClosePanel(); }
            };
            m.ChangeEnabled = value => { if (live()) { masterEnabled.Value = value; RefreshPanel(); } };
            m.ChangeFace = value => { if (live()) { face.Value = value; RefreshPanel(); } };
            m.ChangeSalivaAnytime = value => { if (live()) {
                salivaAnytime.Value = value; RefreshPanel();
            } };
            m.ChangeExperimentalSpheres = value => { if (live()) {
                experimentalSpheres.Value = value;
                if (!value && visuals != null) visuals.Attach(scene == null ? null : scene.transform);
                RefreshPanel();
            } };
            m.InspectStudio = () => { if (live()) {
                panelStatus = StudioAssetAudit.Inspect(line => Logger.LogInfo(line));
                RefreshPanel();
            } };
            m.ChangeBody = value => { if (live()) { body.Value = value; RefreshPanel(); } };
            m.ChangeIntimate = value => { if (live()) { intimate.Value = value; RefreshPanel(); } };
            m.ChangeAnal = value => { if (live()) { anal.Value = value; RefreshPanel(); } };
            m.ChangeMalePre = value => { if (live()) { malePre.Value = value; RefreshPanel(); } };
            m.ChangeMilk = value => { if (live()) { milk.Value = value; RefreshPanel(); } };
            m.ChangeSpecial = value => { if (live()) { special.Value = value; RefreshPanel(); } };
            m.ChangeCollision = value => { if (live()) { collision.Value = value; RefreshPanel(); } };
            m.ChangeInterval = value => { if (live()) { interval.Value = DropletPhysics.Clamp(value, .06f, 4f); RefreshPanel(); } };
            m.ChangeGravity = value => { if (live()) { gravity.Value = DropletPhysics.Clamp(value, 0f, 30f); RefreshPanel(); } };
            m.ChangeDamping = value => { if (live()) { drag.Value = DropletPhysics.Clamp(value, 0f, 10f); RefreshPanel(); } };
            m.ChangeLifetime = value => { if (live()) { lifetime.Value = DropletPhysics.Clamp(value, .2f, 8f); RefreshPanel(); } };
            m.ChangeScale = value => { if (live()) { scale.Value = DropletPhysics.Clamp(value, .001f, .3f); RefreshPanel(); } };
            m.ChangeLaunchSpeed = value => { if (live()) { launchSpeed.Value = DropletPhysics.Clamp(value, 0f, 5f); RefreshPanel(); } };
            m.ChangeMilkThreshold = value => { if (live()) { milkThreshold.Value = DropletPhysics.Clamp(value, 0f, 100f); RefreshPanel(); } };
            m.ChangeMalePreThreshold = value => { if (live()) { malePreThreshold.Value = DropletPhysics.Clamp(value, 0f, 100f); RefreshPanel(); } };
            m.ChangeMaximum = value => { if (live()) { maxActive.Value = Mathf.Clamp(value, 1, 128); RefreshPanel(); } };
            m.ChangePreviewChannel = value => { if (live() && value >= 0 &&
                value <= 8 && value != 3) { previewChannel.Value = value; RefreshPanel(); } };
            m.SelectActor = value => {
                if (!live() || scene == null || scene.flags == null || scene.isEnd) return;
                if (roster.Select(value)) {
                    panelRevision++;
                    panelStatus = "当前预览角色：" + ActorDisplayName(roster.Selected);
                    RefreshPanel();
                }
            };
            m.Preview = () => { if (live()) { PreviewFromPanel(); RefreshPanel(); } };
            if (!panel.Model.SameDisplayAs(m)) {
                panel.Model = m;
                MaximumUIRuntime.MarkDirty(panel);
            }
        }

        private void OnDisable() {
            ClosePanel();
            if (panel != null) MaximumUIRuntime.Unmount(MountId);
            panel = null;
            OnSceneChanged(null);
        }
        private void OnDestroy() {
            ClosePanel();
            if (panel != null) MaximumUIRuntime.Unmount(MountId);
            panel = null;
            OnSceneChanged(null);
            if (visuals != null) visuals.Dispose();
            if (nativeVisuals != null) nativeVisuals.Dispose();
            if (ReferenceEquals(instance, this)) instance = null;
        }
    }
}
