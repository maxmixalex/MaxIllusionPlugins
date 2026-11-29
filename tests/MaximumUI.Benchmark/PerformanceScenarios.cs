#if FIXED
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text.Json;
using MaximumUI;

// All workloads call the compiled MaximumUI assembly. Setup/JIT/pool warmup
// is outside measurement. This is a managed microbenchmark, not Unity FPS.
internal static class PerformanceScenarios {
    private const int Frames = 120;
    private const int EventsPerFrame = 2;
    private const int Trials = 5;
    private static readonly MuiRect Bounds = new MuiRect(0, 0, 640, 480);
    private static readonly MuiColor Ink = new MuiColor(0.2f, 0.4f, 0.6f, 1f);
    private static readonly List<string> rows = new List<string>();
    private static readonly List<object> measurements = new List<object>();
    private static long sink;
    private static string scenarioFilter;

    internal static void Run(string csvPath, string filter) {
        Console.WriteLine("Assembly: " + typeof(Widget).Assembly.Location);
        Console.WriteLine("Runtime: " + System.Runtime.InteropServices.RuntimeInformation.FrameworkDescription);
        Console.WriteLine("Managed production components; 1/8/16 independent windows; 120 frames x 2 GUI events unless noted; 2 warmups, 5 trials. No Unity native rendering/input/GPU or game FPS.");
        rows.Clear();
        measurements.Clear();
        scenarioFilter = filter;
        rows.Add("scenario,windows,controls,iterations,median_ms,min_ms,max_ms,median_bytes");
        foreach (int windows in new[] { 1, 8, 16 }) {
            Query(windows, false);
            Query(windows, true);
            Navigation(windows, false);
            Navigation(windows, true);
            Modal(windows);
            ModalWithUnrelatedBuild(windows);
            ModalAtEnd(windows);
            Layout(windows, false, false);
            Layout(windows, true, false);
            Layout(windows, true, true);
            Draw(windows, false);
            Draw(windows, true);
            Paint(windows);
            Input(windows);
            Routing(windows);
            StateIds(windows, false);
            StateIds(windows, true);
            StateIds(windows, false, 4096);
        }
        if (csvPath != null) {
            File.WriteAllLines(csvPath, rows);
            File.WriteAllText(Path.ChangeExtension(csvPath, ".json"), JsonSerializer.Serialize(new {
                assembly = typeof(Widget).Assembly.Location,
                assemblyVersion = typeof(Widget).Assembly.GetName().Version.ToString(),
                framework = System.Runtime.InteropServices.RuntimeInformation.FrameworkDescription,
                os = System.Runtime.InteropServices.RuntimeInformation.OSDescription,
                architecture = System.Runtime.InteropServices.RuntimeInformation.ProcessArchitecture.ToString(),
                tieredCompilation = Environment.GetEnvironmentVariable("DOTNET_TieredCompilation"),
                timestampUtc = DateTime.UtcNow,
                warmups = 2, warmupIterations = "min(measured iterations, 8)", trials = Trials,
                allocationCounter = "GC.GetAllocatedBytesForCurrentThread; measurement loop only",
                timing = "Stopwatch.GetTimestamp; setup, warmups and explicit GC excluded",
                disclosure = "Managed production methods in .NET 9. No paced display refresh, Unity native GUI/GPU, game FPS or competing framework measurement.",
                semanticChecksum = sink,
                results = measurements
            }, new JsonSerializerOptions { WriteIndented = true }) + "\n");
        }
        Console.WriteLine("Semantic checksum: " + sink);
    }

    private static void Query(int windows, bool read) {
        const int controls = 1024;
        Button[] widgets = Buttons(controls);
        string[] paths = Paths(controls);
        UiQueryStore[] stores = Make(windows, () => new UiQueryStore());
        Measure(read ? "query_record_lookup" : "query_record", windows, controls, Frames * EventsPerFrame, count => {
            for (int iteration = 0; iteration < count; iteration++)
                for (int w = 0; w < windows; w++) {
                    UiQueryStore store = stores[w];
                    store.BeginFrame();
                    for (int i = 0; i < controls; i++) {
                        store.RecordItem(widgets[i], paths[i], Bounds, true, false, false, false);
                        if (read && !store.IsHovered(widgets[i].Key)) throw new Exception("Incremental query lookup lost a row.");
                    }
                    if (store.ItemCount != controls) throw new Exception("Query count differs.");
                    sink += store.ItemCount;
                }
        });
    }

    private static void Navigation(int windows, bool walk) {
        const int controls = 1024;
        Button[] widgets = Buttons(controls);
        string[] paths = Paths(controls);
        UiNavigationStore[] stores = Make(windows, () => new UiNavigationStore());
        for (int w = 0; w < windows; w++) FillNavigation(stores[w], widgets, paths);
        int iterations = walk ? controls * 4 : Frames * EventsPerFrame;
        Measure(walk ? "navigation_walk_4_cycles" : "navigation_register", windows, controls, iterations, count => {
            for (int iteration = 0; iteration < count; iteration++)
                for (int w = 0; w < windows; w++) {
                    if (walk) {
                        if (!stores[w].FocusNext()) throw new Exception("Navigation unexpectedly empty.");
                        sink++;
                    } else {
                        FillNavigation(stores[w], widgets, paths);
                        if (stores[w].Count != controls) throw new Exception("Navigation lost a row.");
                        sink += stores[w].Count;
                    }
                }
        });
    }

    private static void FillNavigation(UiNavigationStore store, Button[] widgets, string[] paths) {
        store.BeginFrame();
        for (int i = 0; i < widgets.Length; i++) store.Register(widgets[i], paths[i], Bounds, true);
        store.EndFrame();
    }

    private static void Modal(int windows) {
        const int controls = 1024;
        Widget[] trees = Make<Widget>(windows, () => Tree(controls));
        var contexts = Make(windows, () => new RenderContext());
        Measure("modal_retained_no_dialog", windows, controls, Frames * EventsPerFrame, count => {
            for (int iteration = 0; iteration < count; iteration++)
                for (int w = 0; w < windows; w++) {
                    if (WidgetVisibility.ContainsRootDialog(trees[w], contexts[w], "0")) throw new Exception("Unexpected modal.");
                    sink++;
                }
        });
    }

    private static void ModalWithUnrelatedBuild(int windows) {
        const int controls = 1024;
        Widget[] trees = Make<Widget>(windows, () => Tree(controls));
        var contexts = Make(windows, () => new RenderContext());
        Measure("modal_retained_unrelated_tree", windows, controls, Frames * EventsPerFrame, count => {
            for (int iteration = 0; iteration < count; iteration++) {
                // A separate freshly constructed virtual row/view must not
                // force all retained, dialog-free windows to be rescanned.
                Widget unrelated = Tree(8);
                sink += unrelated.Children.Count;
                for (int w = 0; w < windows; w++) {
                    if (WidgetVisibility.ContainsRootDialog(trees[w], contexts[w], "0")) throw new Exception("Unexpected modal after an unrelated build.");
                    sink++;
                }
            }
        });
    }

    private static void ModalAtEnd(int windows) {
        const int controls = 1024;
        Widget[] trees = Make<Widget>(windows, () => {
            Widget tree = Tree(controls);
            tree.Add(new Dialog("visible modal"));
            return tree;
        });
        var contexts = Make(windows, () => new RenderContext());
        Measure("modal_retained_dialog_at_end", windows, controls, Frames * EventsPerFrame, count => {
            for (int iteration = 0; iteration < count; iteration++)
                for (int w = 0; w < windows; w++) {
                    if (!WidgetVisibility.ContainsRootDialog(trees[w], contexts[w], "0")) throw new Exception("Retained modal lost.");
                    sink++;
                }
        });
    }

    private static void Layout(int windows, bool invalidate, bool rebuild) {
        const int controls = 256;
        LayoutCache[] caches = Make(windows, RendererLayoutCache);
        Widget[] trees = Make<Widget>(windows, () => Tree(controls));
        int iterations = invalidate ? 60 : Frames * EventsPerFrame;
        Measure(rebuild ? "renderer_layout_new_tree" : invalidate ? "renderer_layout_remeasure" : "layout_retained_idle", windows, controls, iterations, count => {
            for (int iteration = 0; iteration < count; iteration++)
                for (int w = 0; w < windows; w++) {
                    if (rebuild) trees[w] = Tree(controls);
                    if (invalidate) caches[w].Invalidate();
                    LayoutNode root = caches[w].Layout(trees[w], Bounds, "0");
                    if (root.Children.Count != controls || root.Children[controls - 1].Path != "0.255") throw new Exception("Layout identity lost.");
                    sink += root.Children.Count;
                }
        });
    }

    private static LayoutCache RendererLayoutCache() {
        // Match ImguiRenderer's private-cache configuration when supported;
        // baseline ImguiRenderer uses the original one-argument constructor.
        ConstructorInfo reusable = typeof(LayoutCache).GetConstructor(BindingFlags.Instance | BindingFlags.NonPublic,
            null, new[] { typeof(LayoutEngine), typeof(bool) }, null);
        return reusable == null ? new LayoutCache(new LayoutEngine()) :
            (LayoutCache)reusable.Invoke(new object[] { new LayoutEngine(), true });
    }

    private static void Draw(int windows, bool polyline) {
        const int controls = 1024;
        DrawList[] lists = Make(windows, () => new DrawList(true));
        var points = new[] { new MuiVec2(0, 0), new MuiVec2(10, 6), new MuiVec2(25, 9), new MuiVec2(32, 0) };
        Measure(polyline ? "draw_reused_polyline" : "draw_reused_mixed", windows, controls, Frames, count => {
            for (int iteration = 0; iteration < count; iteration++)
                for (int w = 0; w < windows; w++) {
                    DrawList list = lists[w];
                    list.Clear();
                    for (int i = 0; i < controls; i++) {
                        if (polyline) list.Polyline(points, Ink, 1f, true);
                        else switch (i % 4) {
                            case 0: list.FillRect(Bounds, Ink); break;
                            case 1: list.Text(Bounds, "retained label", null, Ink); break;
                            case 2: list.Line(points[0], points[1], Ink, 1f); break;
                            default: list.StrokeRect(Bounds, Ink, 1f); break;
                        }
                    }
                    if (list.Commands.Count != controls) throw new Exception("Draw commands lost.");
                    sink += list.Commands.Count;
                }
        });
    }

    private static void Paint(int windows) {
        const int controls = 256;
        LayoutNode[] layouts = Make(windows, () => new LayoutEngine().Layout(Tree(controls), Bounds));
        WidgetPainter[] painters = Make(windows, () => new WidgetPainter());
        WidgetPaintState[] states = Make(windows, () => new WidgetPaintState());
        DrawList[] lists = Make(windows, () => new DrawList(true));
        Measure("widget_paint_reused", windows, controls, Frames, count => {
            for (int iteration = 0; iteration < count; iteration++)
                for (int w = 0; w < windows; w++) {
                    lists[w].Clear();
                    painters[w].Paint(layouts[w], states[w], lists[w]);
                    if (lists[w].Commands.Count < controls) throw new Exception("Painter dropped rows.");
                    sink += lists[w].Commands.Count;
                }
        });
    }

    private static void Input(int windows) {
        const int controls = 1024;
        LayoutNode[] layouts = Make(windows, () => new LayoutEngine().Layout(Tree(controls), new MuiRect(0, 0, 640, 100000)));
        InputDispatcher[] dispatchers = Make(windows, () => new InputDispatcher());
        var input = new MuiInputEvent { Type = MuiEventType.MouseDown, MouseButton = 0 };
        for (int w = 0; w < windows; w++) {
            MuiRect last = layouts[w].Children[controls - 1].Rect;
            input.MousePosition = new MuiVec2(last.X + 5, last.Y + 5);
            dispatchers[w].Dispatch(input, layouts[w]);
        }
        input.Type = MuiEventType.MouseMove;
        Measure("input_focused_hover", windows, controls, Frames * EventsPerFrame, count => {
            for (int iteration = 0; iteration < count; iteration++)
                for (int w = 0; w < windows; w++) {
                    InputDispatchResult result = dispatchers[w].Dispatch(input, layouts[w]);
                    if (result.FocusedPath != "0.1023" || result.HoveredPath != "0.1023") throw new Exception("Input focus/hover lost.");
                    sink++;
                }
        });
    }

    private static void Routing(int windows) {
        MountInputTarget[] targets = Make(windows, () => new MountInputTarget { Available = true, PointerHit = true });
        var routing = new MountInputRouting();
        Measure("mount_route_idle", windows, 1, Frames * EventsPerFrame * 100, count => {
            for (int iteration = 0; iteration < count; iteration++) {
                routing.Route(targets, MuiEventType.MouseMove, 0);
                if (!ReferenceEquals(routing.EventOwner, targets[windows - 1])) throw new Exception("Routing order changed.");
                sink++;
            }
        });
    }

    private static void StateIds(int windows, bool mixed, int controls = 1024) {
        var contexts = new RenderContext[windows];
        for (int i = 0; i < windows; i++) contexts[i] = new RenderContext { MountId = "mount-" + i };
        Button[] widgets = Buttons(controls);
        string[] paths = Paths(controls);
        string[] suffixes = { "button", "text", "hover", "selection" };
        if (mixed) for (int i = 0; i < controls; i += 2) widgets[i].Key = null;
        string scenario = controls > 1024 ? "state_ids_saturated_4096" : mixed ? "state_ids_key_path_suffix" : "state_ids_keyed";
        Measure(scenario, windows, controls, Frames * EventsPerFrame, count => {
            for (int iteration = 0; iteration < count; iteration++)
                for (int w = 0; w < windows; w++) {
                    RenderContext context = contexts[w];
                    for (int i = 0; i < controls; i++) {
                        context.Path = paths[i];
                        string id = context.StateId(widgets[i], mixed ? suffixes[(i + iteration) % suffixes.Length] : "button");
                        if (id.Length == 0) throw new Exception("Empty state identity.");
                        sink += id.Length;
                    }
                }
        });
    }

    private static void Measure(string scenario, int windows, int controls, int iterations, Action<int> action) {
        if (scenarioFilter != null && scenario.IndexOf(scenarioFilter, StringComparison.Ordinal) < 0) return;
        action(Math.Min(iterations, 8));
        action(Math.Min(iterations, 8));
        double[] times = new double[Trials];
        long[] bytes = new long[Trials];
        for (int trial = 0; trial < Trials; trial++) {
            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();
            long before = GC.GetAllocatedBytesForCurrentThread();
            long started = Stopwatch.GetTimestamp();
            action(iterations);
            times[trial] = (Stopwatch.GetTimestamp() - started) * 1000.0 / Stopwatch.Frequency;
            bytes[trial] = GC.GetAllocatedBytesForCurrentThread() - before;
        }
        double[] trialTimes = (double[])times.Clone();
        long[] trialBytes = (long[])bytes.Clone();
        Array.Sort(times);
        Array.Sort(bytes);
        string row = scenario + "," + windows + "," + controls + "," + iterations + "," +
            Format(times[Trials / 2]) + "," + Format(times[0]) + "," + Format(times[Trials - 1]) + "," + bytes[Trials / 2];
        rows.Add(row);
        measurements.Add(new { scenario, windows, controls, iterations,
            medianMs = times[Trials / 2], minMs = times[0], maxMs = times[Trials - 1],
            medianBytes = bytes[Trials / 2], trialMs = trialTimes, trialBytes });
        Console.WriteLine(row);
    }

    private static string Format(double value) { return value.ToString("F4", CultureInfo.InvariantCulture); }

    private static T[] Make<T>(int count, Func<T> factory) {
        T[] values = new T[count];
        for (int i = 0; i < count; i++) values[i] = factory();
        return values;
    }

    private static Button[] Buttons(int count) {
        Button[] buttons = new Button[count];
        for (int i = 0; i < count; i++) buttons[i] = new Button("Row " + i, null, "row-" + i);
        return buttons;
    }

    private static string[] Paths(int count) {
        string[] paths = new string[count];
        for (int i = 0; i < count; i++) paths[i] = "0." + i;
        return paths;
    }

    private static Widget Tree(int count) {
        var stack = new VStack(0f);
        for (int i = 0; i < count; i++) stack.Add(new Button("Row " + i, null, "row-" + i));
        return stack;
    }
}
#endif
