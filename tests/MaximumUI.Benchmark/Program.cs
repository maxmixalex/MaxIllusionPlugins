using System;
using System.Diagnostics;
using MaximumUI;

internal static class Program {
    private sealed class Sample {
        public double Ms;
        public long Bytes;
        public int Builds;
        public long Layouts;
    }

    private static void Main(string[] args) {
        if (args.Length > 0 && args[0] == "--api") {
            ApiSurface.Write(args.Length > 1 ? args[1] : null);
            return;
        }
        if (args.Length > 0 && args[0] == "--stress") {
#if FIXED
            PerformanceScenarios.Run(args.Length > 1 ? args[1] : null, args.Length > 2 ? args[2] : null);
            return;
#else
            throw new InvalidOperationException("--stress requires -p:UseFixedApi=true and a MaximumUI DLL with the current internal benchmark paths.");
#endif
        }
#if FIXED
        int modes = 3;
        string version = "fixed";
#else
        int modes = 1;
        string version = "baseline";
#endif
        Console.WriteLine("Assembly: " + typeof(LayoutEngine).Assembly.Location);
        Console.WriteLine("Version: " + typeof(LayoutEngine).Assembly.GetName().Version);
        Console.WriteLine("1000 labels, 150 frames, 2 events/frame; median of 5 after 3 warmups; build/layout only, not Unity FPS.");
        for (int mode = 0; mode < modes; mode++) {
            for (int warmup = 0; warmup < 3; warmup++) Run(25, mode);
            Sample[] samples = new Sample[5];
            for (int trial = 0; trial < samples.Length; trial++) samples[trial] = Run(150, mode);
            Array.Sort(samples, delegate(Sample a, Sample b) { return a.Ms.CompareTo(b.Ms); });
            Sample median = samples[samples.Length / 2];
            Console.WriteLine(version + " mode=" + mode + " median_ms=" + median.Ms.ToString("F3", System.Globalization.CultureInfo.InvariantCulture) +
                " bytes=" + median.Bytes + " builds=" + median.Builds + " layouts=" + median.Layouts);
        }
        // The dense-query scenario exercises real retained query objects,
        // not a duplicated mock implementation. Source is identical when
        // benchmarking historical and optimized MaximumUI DLLs.
        foreach (int windows in new[] { 1, 8, 16 }) {
            for (int warm = 0; warm < 2; warm++) DenseQueries(windows, 4);
            Sample[] samples = new Sample[3];
            for (int i = 0; i < samples.Length; i++)
                samples[i] = DenseQueries(windows, 240);
            Array.Sort(samples, delegate(Sample a, Sample b) {
                return a.Ms.CompareTo(b.Ms);
            });
            Sample m = samples[1];
            Console.WriteLine(version + " dense-query windows=" + windows +
                " frames=240 eventsPerFrame=2 controlsPerWindow=1024" +
                " median_ms=" + m.Ms.ToString("F3",
                    System.Globalization.CultureInfo.InvariantCulture) +
                " bytes=" + m.Bytes);
        }
    }

    private static Sample DenseQueries(int windows, int frames) {
        const int controls = 1024;
        UiQueryStore[] stores = new UiQueryStore[windows];
        Button[] widgets = new Button[controls];
        string[] paths = new string[controls];
        for (int i = 0; i < controls; i++) {
            widgets[i] = new Button("Row", null, "bench-row-" + i);
            paths[i] = "0." + i;
        }
        for (int i = 0; i < windows; i++) stores[i] = new UiQueryStore();
        MuiRect rect = new MuiRect(0f, 0f, 240f, 32f);
        // Prime each store and all widget identity caches before measuring.
        for (int w = 0; w < windows; w++) {
            stores[w].BeginFrame();
            for (int i = 0; i < controls; i++)
                stores[w].RecordItem(widgets[i], paths[i], rect,
                    false, false, false, false);
        }
        GC.Collect();
        long before = GC.GetAllocatedBytesForCurrentThread();
        Stopwatch watch = Stopwatch.StartNew();
        for (int f = 0; f < frames; f++)
            for (int e = 0; e < 2; e++)
                for (int w = 0; w < windows; w++) {
                    UiQueryStore store = stores[w];
                    store.BeginFrame();
                    for (int i = 0; i < controls; i++)
                        store.RecordItem(widgets[i], paths[i], rect,
                            false, false, false, false);
                    if (store.ItemCount != controls)
                        throw new InvalidOperationException("Query items lost");
                }
        watch.Stop();
        return new Sample { Ms = watch.Elapsed.TotalMilliseconds,
            Bytes = GC.GetAllocatedBytesForCurrentThread() - before };
    }

    private static Sample Run(int frames, int mode) {
        LayoutEngine engine = new LayoutEngine();
#if FIXED
        LayoutCache cache = new LayoutCache(engine);
        ViewBuildSchedule schedule = new ViewBuildSchedule();
        MountOptions options = new MountOptions { BuildEveryFrame = mode != 2 };
#endif
        Widget tree = null;
        MuiRect viewport = new MuiRect(0f, 0f, 520f, 620f);
        Sample sample = new Sample();
        GC.Collect();
        long before = GC.GetAllocatedBytesForCurrentThread();
        Stopwatch watch = Stopwatch.StartNew();
        for (int frame = 0; frame < frames; frame++) {
            for (int guiEvent = 0; guiEvent < 2; guiEvent++) {
                bool build = true;
#if FIXED
                build = mode == 0 || schedule.ShouldBuild(options, frame, tree != null);
#endif
                if (build) {
                    VStack stack = new VStack(2f);
                    for (int i = 0; i < 1000; i++) stack.Add(new Label("Benchmark row " + i));
                    tree = stack;
                    sample.Builds++;
#if FIXED
                    schedule.CompleteBuild(frame, schedule.Revision);
                    cache.Invalidate();
#endif
                }
#if FIXED
                LayoutNode layout = mode == 0 ? engine.Layout(tree, viewport) : cache.Layout(tree, viewport, "0");
#else
                LayoutNode layout = engine.Layout(tree, viewport);
#endif
                if (layout.Children.Count != 1000) throw new InvalidOperationException("Benchmark dropped rows");
                if (layout.Children[999].Path != "0.999") throw new InvalidOperationException("Benchmark lost widget identity");
            }
        }
        watch.Stop();
        sample.Ms = watch.Elapsed.TotalMilliseconds;
        sample.Bytes = GC.GetAllocatedBytesForCurrentThread() - before;
#if FIXED
        sample.Layouts = mode == 0 ? frames * 2 : cache.LayoutPassCount;
#else
        sample.Layouts = frames * 2;
#endif
        int expectedBuilds = mode == 0 ? frames * 2 : mode == 1 ? frames : 1;
        if (sample.Builds != expectedBuilds || sample.Layouts != expectedBuilds) throw new InvalidOperationException("Unexpected scheduling behavior");
        return sample;
    }
}
