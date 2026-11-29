using System;
using System.Reflection;
using MaximumUI;

namespace MaximumUI.Tests {
    internal static class RenderLayoutPerformanceTests {
        internal const int TestCount = 8;

        internal static void RunAll() {
            PrivateLayoutsReuseStorageWithoutReusingMeasurements();
            ReplacedShapesKeepDeclarationPathsAndDropInactiveChildren();
            NestedScrollReflowMatchesFreshLayouts();
            CacheStorageIsBoundedAndRemovedRootsExpire();
            RepeatedPrivateRemeasureAllocatesNoNodesOrPaths();
            TextMetricsSeparateInputsAndBoundMemory();
            PaintRejectionUsesClippedCoordinatesAndConservativeBounds();
            StateIdsPreserveKeyPathRoleAndMutableObjectSemantics();
            Console.WriteLine("MaximumUI render/layout performance regressions: " + TestCount + " passed.");
        }

        private static void PrivateLayoutsReuseStorageWithoutReusingMeasurements() {
            LayoutMetrics metrics = new LayoutMetrics { RowHeight = 20f, TextWidth = 7f };
            LayoutCache cache = new LayoutCache(new LayoutEngine(metrics), true);
            VStack stack = new VStack();
            Label label = new Label("before");
            stack.Add(label);
            MuiRect bounds = new MuiRect(1f, 2f, 500f, 120f);
            LayoutNode first = cache.Layout(stack, bounds, "root");
            LayoutNode firstChild = first.Children[0];
            string path = firstChild.Path;
            label.Text = "a longer current value";
            metrics.RowHeight = 35f;
            metrics.TextWidth = 9f;
            cache.Invalidate();
            LayoutNode changed = cache.Layout(stack, bounds, "root");
            Require(ReferenceEquals(first, changed) && ReferenceEquals(firstChild, changed.Children[0]) &&
                ReferenceEquals(path, changed.Children[0].Path), "Renderer rebuilds reuse node/list/path storage.");
            Require(changed.Children[0].DesiredSize.X == label.Text.Length * 9f && changed.Children[0].Rect.Height == 35f,
                "Storage reuse must still measure mutable text and metrics on every invalidation.");
            Require(cache.LayoutPassCount == 2 && cache.CacheHitCount == 0, "A reused allocation is not a measurement cache hit.");

            LayoutCache publicCache = new LayoutCache(new LayoutEngine(metrics));
            LayoutNode publicFirst = publicCache.Layout(stack, bounds, "root");
            bounds.Width -= 10f;
            Require(!ReferenceEquals(publicFirst, publicCache.Layout(stack, bounds, "root")),
                "The public cache preserves fresh returned trees after size changes.");
        }

        private static void ReplacedShapesKeepDeclarationPathsAndDropInactiveChildren() {
            LayoutCache cache = new LayoutCache(new LayoutEngine(), true);
            MuiRect bounds = new MuiRect(0f, 0f, 500f, 400f);
            VStack first = new VStack { new Label("first"), new Label("second"), new Label("third") };
            cache.Layout(first, bounds, "shape");
            Tabs tabs = new Tabs(1) {
                new Tab("one").Content(new Label("inactive")),
                new Tab("two").Content(new Label("selected"))
            };
            Dialog dialog = new Dialog("overlay").Content(new Label("dialog body"));
            Foldout foldout = new Foldout("branch", true).Content(new Label("child"));
            VStack next = new VStack { dialog, tabs, foldout };
            cache.Invalidate();
            LayoutNode root = cache.Layout(next, bounds, "shape");
            Require(root.Children.Count == 3 && root.Children[2].Widget == dialog && root.Children[2].Path == "shape.0",
                "Overlay ordering must preserve declaration paths when reusing slots from a different shape.");
            Require(root.Find("shape.1.1.0") != null && root.Find("shape.1.0") == null,
                "Only selected tab content is retained with its original declaration index.");
            foldout.Open = false;
            tabs.SelectedIndex = 0;
            cache.Invalidate();
            root = cache.Layout(next, bounds, "shape");
            Require(root.Find("shape.2").Children.Count == 0 && root.Find("shape.1.1") == null && root.Find("shape.1.0.0") != null,
                "Closed branches and changed tab selection cannot keep stale children or paths.");
            next.Children.Clear();
            next.Add(new Label("leaf"));
            cache.Invalidate();
            root = cache.Layout(next, bounds, "shape");
            Require(root.Children.Count == 1 && root.Children[0].Children.Count == 0,
                "Replacing a container with a leaf releases its entire previous child subtree.");
        }

        private static void NestedScrollReflowMatchesFreshLayouts() {
            LayoutMetrics metrics = new LayoutMetrics { RowHeight = 32f, TextWidth = 8f };
            LayoutCache cache = new LayoutCache(new LayoutEngine(metrics), true);
            Label label = new Label(new string('W', 120)) { WordWrap = true };
            ScrollView nested = new ScrollView { Height = 100f };
            nested.Add(label); nested.Add(new Label("last"));
            ScrollView outer = new ScrollView { Height = 80f };
            outer.Add(nested); outer.Add(new Label("footer"));
            for (int iteration = 0; iteration < 12; iteration++) {
                label.Text = new string('W', 30 + iteration * 10);
                metrics.TextWidth = 7f + iteration % 3;
                MuiRect bounds = new MuiRect(iteration, iteration * 2f, 200f + iteration * 9f, 80f);
                cache.Invalidate();
                LayoutNode reused = cache.Layout(outer, bounds, "scroll");
                LayoutNode fresh = new LayoutEngine(metrics).Layout(outer, bounds, "scroll");
                EqualTree(reused, fresh);
            }
        }

        private static void CacheStorageIsBoundedAndRemovedRootsExpire() {
            LayoutCache cache = new LayoutCache(new LayoutEngine(), true);
            MuiRect bounds = new MuiRect(0f, 0f, 100f, 40f);
            for (int i = 0; i < 1000; i++) cache.Layout(new Label("row"), bounds, "row." + i);
            Require(cache.Count <= 256, "Dynamic roots must not grow cache storage without bound.");
            cache.Invalidate();
            cache.Layout(new Label("active"), bounds, "active");
            cache.Invalidate();
            Require(cache.Count == 1, "A stale generation releases roots that were not reused.");
            cache.Invalidate();
            Require(cache.Count == 0, "An unused last root expires on the following invalidation.");
        }

        private static void RepeatedPrivateRemeasureAllocatesNoNodesOrPaths() {
            MethodInfo method = typeof(GC).GetMethod("GetAllocatedBytesForCurrentThread", BindingFlags.Public | BindingFlags.Static);
            if (method == null) return;
            Func<long> bytes = (Func<long>)Delegate.CreateDelegate(typeof(Func<long>), method);
            LayoutCache cache = new LayoutCache(new LayoutEngine(), true);
            VStack root = new VStack();
            for (int i = 0; i < 512; i++) root.Add(new Label("repeated"));
            MuiRect bounds = new MuiRect(0f, 0f, 800f, 20000f);
            for (int i = 0; i < 10; i++) { cache.Invalidate(); cache.Layout(root, bounds, "allocation"); }
            long before = bytes();
            for (int i = 0; i < 100; i++) { cache.Invalidate(); cache.Layout(root, bounds, "allocation"); }
            long allocated = bytes() - before;
            Require(allocated == 0, "Hot renderer remeasure of 512 labels must allocate no nodes, paths or root constraints; measured " + allocated + " bytes.");
        }

        private static void TextMetricsSeparateInputsAndBoundMemory() {
            TextMeasurementCache cache = new TextMeasurementCache();
            object firstStyle = new object(), secondStyle = new object();
            cache.Store(firstStyle, "same", 0f, false, new MuiVec2(44f, 20f));
            MuiVec2 size;
            Require(cache.TryGet(firstStyle, new string(new[] { 's', 'a', 'm', 'e' }), 0f, false, out size) && size.X == 44f,
                "Equal text content must share its metric even across rebuilt string instances.");
            Require(!cache.TryGet(secondStyle, "same", 0f, false, out size) &&
                !cache.TryGet(firstStyle, "same", 100f, true, out size) && !cache.TryGet(firstStyle, "Same", 0f, false, out size),
                "Style identity, exact content, width and width/height mode must all distinguish metrics.");
            for (int i = 0; i < 5000; i++) cache.Store(firstStyle, new string('x', 100) + i, i, true, new MuiVec2(0f, i));
            Require(cache.Count <= TextMeasurementCache.MaximumEntries && cache.RetainedCharacters <= TextMeasurementCache.MaximumCharacters,
                "Rapidly changing labels must stay within both entry and retained-text budgets.");
            Require(cache.TryGet(firstStyle, "same", 0f, false, out size),
                "Exceeding the text budget retains warm entries instead of cycling through all misses.");
            int count = cache.Count;
            string longText = new string('x', TextMeasurementCache.MaximumTextLength + 1);
            cache.Store(firstStyle, longText, 0f, false, new MuiVec2());
            Require(cache.Count == count && !cache.TryGet(firstStyle, longText, 0f, false, out size),
                "Unbounded log/text inputs are measured directly instead of retained.");
            cache.Clear();
            Require(cache.Count == 0 && cache.RetainedCharacters == 0 && !cache.TryGet(firstStyle, "same", 0f, false, out size),
                "Font/style/default-font invalidation clears all retained metrics.");

            int revision = 0, measuredRevision = -1;
            float currentWidth = 20f, cachedWidth = 0f;
            LayoutMetrics metrics = new LayoutMetrics {
                TextMeasurementBoundary = delegate { revision++; },
                MeasureText = delegate {
                    if (measuredRevision != revision) { measuredRevision = revision; cachedWidth = currentWidth; }
                    return cachedWidth;
                }
            };
            VStack formatted = new VStack {
                new Label("same"),
                new ComboBox<int>(string.Empty, 1, new[] { 1 }, delegate { currentWidth = 60f; return "same"; }),
                new SegmentedControl<int>(1, new[] { 1, 2 }, delegate(int value) { currentWidth = value * 40f; return "same"; })
            };
            LayoutNode measured = new LayoutEngine(metrics).Layout(formatted, new MuiRect(0f, 0f, 1000f, 400f));
            Require(measured.Children[1].DesiredSize.X == 92f && measured.Children[2].DesiredSize.X == 157f,
                "Combo and segment formatters must refresh mutable native-style metrics before each same-event text measurement.");
        }

        private static void PaintRejectionUsesClippedCoordinatesAndConservativeBounds() {
            GuiCoordinates coordinates = new GuiCoordinates();
            coordinates.Reset(1000f, 800f);
            coordinates.PushGroup(new MuiRect(100f, 50f, 400f, 300f));
            coordinates.PushScroll(new MuiRect(20f, 30f, 200f, 100f), new MuiVec2(0f, 225f), new MuiRect(0f, 0f, 200f, 1000f));
            Require(PaintBounds.Intersects(coordinates.Clip, coordinates.ToScreen(new MuiRect(0f, 225f, 200f, 30f))) &&
                !PaintBounds.Intersects(coordinates.Clip, coordinates.ToScreen(new MuiRect(0f, 0f, 200f, 30f))),
                "Paint culling uses nested group and current scroll transforms rather than unscrolled layout rectangles.");
            MuiRect line = PaintBounds.Line(new MuiVec2(0f, 222f), new MuiVec2(100f, 222f), 8f);
            Require(PaintBounds.Intersects(coordinates.Clip, coordinates.ToScreen(line)),
                "A thick line whose center is outside still paints when its stroke reaches the clip.");
            Require(PaintBounds.Intersects(coordinates.Clip, new MuiRect(float.NaN, 0f, 10f, 10f)) &&
                PaintBounds.Intersects(coordinates.Clip, new MuiRect(coordinates.Clip.Right, coordinates.Clip.Y, 1f, 1f)),
                "Unknown geometry and touching antialiased edges must not be rejected.");
            coordinates.Pop(); coordinates.Pop();
        }

        private static void EqualTree(LayoutNode actual, LayoutNode expected) {
            Require(actual.Path == expected.Path && actual.Widget == expected.Widget && actual.Children.Count == expected.Children.Count &&
                actual.Rect.X == expected.Rect.X && actual.Rect.Y == expected.Rect.Y && actual.Rect.Width == expected.Rect.Width &&
                actual.Rect.Height == expected.Rect.Height && actual.DesiredSize.X == expected.DesiredSize.X && actual.DesiredSize.Y == expected.DesiredSize.Y,
                "A reused nested-scroll tree must exactly match fresh measurement and arrangement: " + expected.Path);
            for (int i = 0; i < actual.Children.Count; i++) EqualTree(actual.Children[i], expected.Children[i]);
        }

        private static void StateIdsPreserveKeyPathRoleAndMutableObjectSemantics() {
            RenderContext context = new RenderContext { MountId = "mount", Path = "0.1" };
            Label label = new Label("label", "stable");
            string first = context.StateId(label, "text");
            Require(first == "mount:key:stable:text" && ReferenceEquals(first, context.StateId(label, "text")),
                "Repeated string keys reuse their full state ID without allocating concatenation fragments.");
            context.Path = "0.2";
            Require(context.StateId(label, "text") == first && context.StateId(label, "scroll") == "mount:key:stable:scroll",
                "Keyed IDs ignore declaration path while retaining role separation.");
            label.Key = null;
            Require(context.StateId(label, "text") == "mount:path:0.2:text", "Unkeyed controls follow the current path.");
            context.MountId = "other";
            Require(context.StateId(label, "text") == "other:path:0.2:text", "State IDs cannot collide across mounts.");
            MutableKey key = new MutableKey { Value = "one" };
            label.Key = key;
            Require(context.StateId(label, "text") == "other:key:one:text", "Custom keys use current ToString text.");
            key.Value = "two";
            Require(context.StateId(label, "text") == "other:key:two:text" && key.Calls == 2,
                "The same custom key instance can change text; ToString is still evaluated on every request.");
            key.Value = null;
            Require(context.StateId(label, null) == "other:key::", "A null custom ToString retains keyed rather than path identity.");
            context.MountId = null; context.Path = null; label.Key = null;
            Require(context.StateId(label, null) == ":path::", "Null concatenation inputs preserve the original string result.");
            StateIdCache cache = new StateIdCache();
            string warmId = cache.Get("mount", true, "warm", "role");
            for (int i = 0; i < 10000; i++) cache.Get("mount", i % 2 == 0, new string('k', 80) + i, "role");
            Require(cache.Count <= StateIdCache.MaximumEntries && cache.RetainedCharacters <= StateIdCache.MaximumCharacters,
                "Ephemeral rows cannot grow retained state IDs beyond the entry/text budgets.");
            Require(ReferenceEquals(warmId, cache.Get("mount", true, "warm", "role")),
                "A working set larger than the budget must not evict every hot ID in cyclic order.");
            StateIdCache roles = new StateIdCache();
            string[] suffixes = { "first", "second", "third", "fourth" };
            string[] roleIds = new string[suffixes.Length];
            for (int i = 0; i < suffixes.Length; i++) roleIds[i] = roles.Get("mount", true, "shared", suffixes[i]);
            for (int i = 0; i < suffixes.Length; i++)
                Require(ReferenceEquals(roleIds[i], roles.Get("mount", true, "shared", suffixes[i])),
                    "Each widget's common state roles must share one identity lookup without evicting each other.");
            Require(roles.Count == 1 && roles.Get("mount", true, "shared", "fifth") == "mount:key:shared:fifth" &&
                roles.Get("mount", false, "shared", "first") == "mount:path:shared:first",
                "Uncached extra roles and equal key/path text retain exact identity prefixes.");
            int retained = roles.RetainedCharacters;
            string longMount = new string('m', 100000);
            Require(roles.Get(longMount, true, "key", "role") == longMount + ":key:key:role" && roles.RetainedCharacters == retained,
                "Unbounded external mount IDs bypass cached prefixes and entries.");
            Require(roles.Get("changed", true, "shared", "first") == "changed:key:shared:first" && roles.Count == 1,
                "Changing a RenderContext mount clears the previous mount's identities before reuse.");

            MethodInfo method = typeof(GC).GetMethod("GetAllocatedBytesForCurrentThread", BindingFlags.Public | BindingFlags.Static);
            if (method != null) {
                Func<long> bytes = (Func<long>)Delegate.CreateDelegate(typeof(Func<long>), method);
                context.MountId = "allocation"; label.Key = "key";
                for (int i = 0; i < 10; i++) context.StateId(label, "text");
                long before = bytes();
                for (int i = 0; i < 10000; i++) context.StateId(label, "text");
                long allocated = bytes() - before;
                Require(allocated == 0, "Warm state ID lookups must not allocate; measured " + allocated + " bytes.");
            }
        }

        private sealed class MutableKey {
            internal string Value;
            internal int Calls;
            public override string ToString() { Calls++; return Value; }
        }

        private static void Require(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
    }
}
