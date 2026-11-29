using System;
using LoveJuice;

internal static class Program {
    private static int checks;
    private static void Check(bool condition, string message) {
        checks++;
        if (!condition) throw new InvalidOperationException("LoveJuice: " + message);
    }

    private sealed class LegacySkinEffectsFixture {
        internal int Writes;
        private int _drool = 2;
        public int DroolLevel { get { return _drool; } set { Writes++; _drool = value; } }
        public int SalivaLevel { get { return 3; } }
        public int SweatLevel { get { return 1; } }
        public int PussyJuiceLevel { get { return 0; } }
        public int TearLevel { get { throw new InvalidOperationException("unavailable"); } }
    }
    private static void CheckLegacySkinEffects() {
        Check(SkinEffectValueReader.LegacyProperty("DroolFace") == "DroolLevel" &&
              SkinEffectValueReader.LegacyProperty("SalivaFace") == "SalivaLevel" &&
              SkinEffectValueReader.LegacyProperty("WetBody") == "SweatLevel",
              "Installed SkinEffects property mappings");
        var fixture = new LegacySkinEffectsFixture();
        int level;
        Check(SkinEffectValueReader.TryReadLegacy(fixture, "DroolFace", out level) && level == 2,
              "Read installed legacy drool property");
        Check(SkinEffectValueReader.TryReadLegacy(fixture, "SalivaFace", out level) && level == 3,
              "Read installed legacy saliva property");
        Check(SkinEffectValueReader.TryReadLegacy(fixture, "WetBody", out level) && level == 1,
              "Read installed legacy sweat property");
        Check(SkinEffectValueReader.TryReadLegacy(fixture, "PussyJuiceBody", out level) && level == 0,
              "Explicit zero is distinct from absent data");
        Check(!SkinEffectValueReader.TryReadLegacy(fixture, "Unknown", out level) && level == -1,
              "Unknown source does not become zero");
        Check(!SkinEffectValueReader.TryReadLegacy(fixture, "TearFace", out level) && level == -1,
              "Unreadable property is not mistaken for zero");
        Check(fixture.Writes == 0, "Readback never writes external SkinEffects state");
    }

    private static void CheckActorSelection() {
        object alice = new object(), bob = new object(), extra = new object();
        LiveActorRoster<object> roster = new LiveActorRoster<object>();
        Check(roster.Replace(new[] { alice, bob }) && roster.Count == 2 &&
            ReferenceEquals(roster.Selected, alice), "First actual actor is selected.");
        Check(roster.Select(1) && ReferenceEquals(roster.Selected, bob), "Select second actual actor.");
        Check(roster.Replace(new[] { bob, extra, alice }) && roster.SelectedIndex == 0 &&
            ReferenceEquals(roster.Selected, bob), "Reordering preserves the same performer identity.");
        Check(!roster.Select(0) && !roster.Select(99), "No redundant or out-of-range selection.");
        Check(roster.Replace(new[] { extra, alice }) && ReferenceEquals(roster.Selected, extra),
            "Removing a selected actor does not redirect to an unrelated stale instance.");
        Check(!roster.Replace(new[] { extra, extra, alice }) && roster.Count == 2,
            "Roster deduplicates identical actor references.");
        Check(roster.Replace(null) && roster.Count == 0 && roster.SelectedIndex == -1 &&
            roster.Selected == null, "Scene exit clears all previous actors.");
    }

    private static void CheckLiquidLevelEvents() {
        var events = new LiquidLevelEvents();
        LiquidLevelBursts first = events.Observe(3, 2, 2, 2);
        Check(first.Face == 0 && first.Body == 0 && first.Special == 0 && first.Intimate == 0,
            "A loaded card with existing visual status does not receive a false burst.");
        LiquidLevelBursts changed = events.Observe(4, 5, 3, 3);
        Check(changed.Face == 1 && changed.Body == 3 && changed.Special == 1 && changed.Intimate == 1,
            "New Siru/SkinEffects status immediately creates independent native particle bursts.");
        changed = events.Observe(4, 5, 3, 3);
        Check(changed.Face == 0 && changed.Body == 0 && changed.Special == 0,
            "Unchanged status does not create a second burst.");
        changed = events.Observe(0, 1, 0, 0);
        Check(changed.Face == 0 && changed.Body == 0 && changed.Special == 0,
            "Removing overlays does not cause a burst.");
        changed = events.Observe(255, 255, 255, 255);
        Check(changed.Face == 3 && changed.Body == 3 && changed.Special == 3 && changed.Intimate == 3,
            "Large level jumps are capped to protect the global particle budget.");
        LiquidLevelEvents analEvents = new LiquidLevelEvents();
        analEvents.Observe(0, 0, 0, 2, 0);
        LiquidLevelBursts analStart = analEvents.Observe(0, 0, 0, 2, 2);
        Check(analStart.Anal == 2 && analStart.Intimate == 0,
            "Anal source has its own bounded burst on activation");
        Check(analEvents.Observe(0, 0, 0, 2, 0).Anal == 0,
            "Anal source stops without an exit burst");
        events.Reset();
        changed = events.Observe(1, 2, 3, 4);
        Check(changed.Face == 0 && changed.Body == 0 && changed.Special == 0,
            "Reset scene re-establishes a clean baseline.");
    }

    private static void CheckHardParticleBudget() {
        var budget = new NativeParticleBudget();
        Check(budget.TryReserve(100, 9, 10),
            "Last available native particle can be emitted.");
        Check(!budget.TryReserve(100, 9, 10),
            "Immediate additional Emit is blocked even before particleCount advances.");
        Check(!budget.TryReserve(100, 10, 10),
            "Observed count at cap blocks emission.");
        Check(budget.TryReserve(101, 8, 10) && budget.TryReserve(101, 8, 10) &&
            !budget.TryReserve(101, 8, 10),
            "A new frame uses its own observed count with exact remaining slots.");
        budget.Reset();
        Check(budget.TryReserve(200, 0, 1) && !budget.TryReserve(200, 0, 1),
            "Scene reset does not reuse stale reservations.");
        Check(!budget.TryReserve(201, 0, 0),
            "Disabled particle budget rejects requests.");
    }

    public static int Main() {
        try {
            CheckLegacySkinEffects();
            CheckActorSelection();
            CheckLiquidLevelEvents();
            CheckHardParticleBudget();
            Check(StudioLiquidCatalog.Bundle == "studio/00.unity3d" &&
                StudioLiquidCatalog.Manifest == "studio00", "Verified installed bundle path/manifest");
            Check(StudioLiquidCatalog.Prefab(LoveJuiceChannel.Water) ==
                "p_koi_syu_LiquidWater_00_00", "Real Studio water item");
            Check(StudioLiquidCatalog.Prefab(LoveJuiceChannel.Saliva) ==
                "p_koi_syu_LiquidSio_00_00", "Real Studio light-liquid item");
            Check(StudioLiquidCatalog.Prefab(LoveJuiceChannel.Body) ==
                "p_koi_syu_LiquidSiru_00_00", "Real Studio viscous-liquid item");
            Check(StudioLiquidCatalog.Prefab(LoveJuiceChannel.Intimate) ==
                "p_koi_syu_LiquidSiru_00_00", "Independent pelvis source reuses Studio viscous-liquid asset");
            Check(StudioLiquidCatalog.Prefab(LoveJuiceChannel.AnalFluid) ==
                "p_koi_syu_LiquidSiru_00_00",
                "Anal source shares the genuine Studio viscous-liquid asset");
            Check(LiquidSourceTriggers.AnalFluidLevel(1, true, true, 3) == 3 &&
                  LiquidSourceTriggers.AnalFluidLevel(1, false, true, 3) == 0 &&
                  LiquidSourceTriggers.AnalFluidLevel(1, true, false, 3) == 0 &&
                  LiquidSourceTriggers.AnalFluidLevel(0, true, true, 3) == 0 &&
                  LiquidSourceTriggers.AnalFluidLevel(1, true, true, 0) == 0,
                "Anal source needs actual heroine anal-loop and positive wetness");
            Check(StudioLiquidCatalog.Prefab(LoveJuiceChannel.MalePre) ==
                "p_koi_syu_LiquidWater_00_00", "Male pre-fluid reuses native transparent Studio water asset");
            Check(LiquidSourceTriggers.KissAnimationSignal("A_Kiss_Loop", false) &&
                LiquidSourceTriggers.KissAnimationSignal("Idle", true) &&
                LiquidSourceTriggers.KissAnimationSignal("ベロチュー", false) &&
                !LiquidSourceTriggers.KissAnimationSignal("Orgasm_Loop", false),
                "saliva strings require native kissing cues, never generic caress");
            Check(LiquidSourceTriggers.SalivaActive(false, true, false, false, true) &&
                LiquidSourceTriggers.SalivaActive(false, false, true, false, true) &&
                LiquidSourceTriggers.SalivaActive(false, false, false, true, true) &&
                !LiquidSourceTriggers.SalivaActive(false, true, true, false, false) &&
                LiquidSourceTriggers.SalivaActive(false, false, false, true, false) &&
                LiquidSourceTriggers.SalivaActive(true, false, false, false, false),
                "saliva can be triggered by oral, wet face or preview, not just kisses");
            Check(LiquidSourceTriggers.DrawSalivaFilament(true, true, .035f, false) &&
                !LiquidSourceTriggers.DrawSalivaFilament(true, false, .035f, false) &&
                !LiquidSourceTriggers.DrawSalivaFilament(true, true, .20f, false) &&
                !LiquidSourceTriggers.DrawSalivaFilament(true, true, .035f, true) &&
                !LiquidSourceTriggers.DrawSalivaFilament(false, true, .035f, false),
                "native kiss string suppresses only overlapping original thread");
            Check(LiquidSourceTriggers.SalivaRadius(.5f, 0f, 1f) >
                    LiquidSourceTriggers.SalivaRadius(.5f, .99f, 1f) &&
                LiquidSourceTriggers.SalivaRadius(.90f, .99f, 1f) <
                    LiquidSourceTriggers.SalivaRadius(.5f, 0f, 1f) &&
                LiquidSourceTriggers.SalivaRadius(.7f, .5f, 0f) == 0f,
                "3-D viscoelastic cross section narrows before tear and disappears at zero");
            Check(LiquidSourceTriggers.SalivaTearPeriod(.015f) >= .55f &&
                LiquidSourceTriggers.SalivaTearPeriod(.150f) <= .95f &&
                LiquidSourceTriggers.SalivaTearPeriod(.15f) >
                    LiquidSourceTriggers.SalivaTearPeriod(.015f),
                "saliva tear period varies with filament length");
            Check(LiquidSourceTriggers.SalivaSag(.08f, .20f, .80f) >
                    LiquidSourceTriggers.SalivaSag(.08f, .20f, .10f) &&
                Math.Abs(LiquidSourceTriggers.SalivaSag(.08f, .12f, .50f) -
                    LiquidSourceTriggers.SalivaSag(.08f, .42f, .50f)) > .0001f &&
                !float.IsNaN(LiquidSourceTriggers.SalivaSag(
                    float.NaN, 0f, 0f)),
                "saliva filament visibly sags, stretches and oscillates even when anchors are still");
            Check(LiquidSourceTriggers.SalivaHangLength(0f) >= .01f &&
                  LiquidSourceTriggers.SalivaHangLength(.5f) >
                      LiquidSourceTriggers.SalivaHangLength(0f) &&
                  LiquidSourceTriggers.SalivaHangLength(1f) >
                      LiquidSourceTriggers.SalivaHangLength(.5f) &&
                  LiquidSourceTriggers.SalivaHangLength(1f) <= .057f &&
                  LiquidSourceTriggers.SalivaHangLength(float.NaN) == .012f,
                "free-hanging saliva grows and detaches instead of maintaining a static endpoint");
            Check(LiquidSourceTriggers.MalePreLevel(0, true, true, 65f, 45f) == 2,
                "Active primary male with sufficient gauge emits at a bounded level");
            Check(LiquidSourceTriggers.MalePreLevel(1, true, true, 100f, 0f) == 0 &&
                LiquidSourceTriggers.MalePreLevel(0, false, true, 100f, 0f) == 0 &&
                LiquidSourceTriggers.MalePreLevel(0, true, false, 100f, 0f) == 0,
                "Female roles, stopped animations and secondary performers do not auto-emit");
            Check(LiquidSourceTriggers.MalePreLevel(1, true, true, true,
                      0f, 65f, 45f) == 2 &&
                  LiquidSourceTriggers.MalePreLevel(1, false, true, true,
                      100f, 100f, 45f) == 0 &&
                  LiquidSourceTriggers.MalePreLevel(1, true, true, true,
                      100f, 20f, 45f) == 0,
                  "marked FemboyMode heroine uses female gauge and no unmarked alias");
            Check(LiquidSourceTriggers.MalePreLevel(0, true, true, 25f, 45f) == 0 &&
                LiquidSourceTriggers.MalePreLevel(0, true, true, float.NaN, 0f) == 0,
                "Below-threshold and invalid gauge values never trigger emission");
            Check(StudioLiquidCatalog.Prefab(LoveJuiceChannel.Special) ==
                "p_koi_syu_LiquidKancho_00_00", "Real Studio heavy-liquid item");
            Check(StudioLiquidCatalog.Prefab(LoveJuiceChannel.Shower) ==
                "p_koi_syu_LiquidWater_00_00",
                "Optional shower environment uses discrete water drops, never the continuous shower prefab");
            Check(!StudioLiquidCatalog.Valid((LoveJuiceChannel)77), "Unknown item is not replaced by synthetic visuals");
            DropletMotion initial = new DropletMotion { Y = 1f, VY = 0f, VX = 1f };
            DropletMotion next = DropletPhysics.Step(initial, .03f, 9.8f, 0f);
            Check(next.Y < initial.Y && next.VY < 0f, "Gravity accelerates downward");
            Check(next.X > initial.X && next.Age == .03f, "Trajectory advances in world coordinates");
            DropletMotion upper = DropletPhysics.Step(initial, 1f, 9.8f, 0f);
            Check(upper.Age <= .051f, "Delta clamps load spikes");
            DropletMotion invalid = DropletPhysics.Step(initial, float.NaN, float.PositiveInfinity, float.NaN);
            Check(invalid.Age == 0f && invalid.Y == 1f, "Invalid data cannot produce NaN trajectory");
            for (int i = 0; i < 200; i++) next = DropletPhysics.Step(next, .03f, 8f, .9f);
            Check(!float.IsNaN(next.Y) && !float.IsInfinity(next.Y), "Trajectory remains finite");
            Console.WriteLine("LoveJuice native asset catalogue and ballistic assertions: " + checks + " passed.");
            return 0;
        } catch (Exception ex) { Console.Error.WriteLine(ex); return 1; }
    }
}
