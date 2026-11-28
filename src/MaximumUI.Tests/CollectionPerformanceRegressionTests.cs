using System;
using System.Collections.Generic;
using System.Reflection;

namespace MaximumUI.Tests {
    internal static class CollectionPerformanceRegressionTests {
        internal const int TestCount = 11;

        internal static void RunAll() {
            QueriesCanStartBeforeDuringOrAfterRecording();
            DuplicateKeysAndPathsKeepTheirIndependentLastRecords();
            QuerySnapshotsAndFrameResetRemainIsolated();
            NullAndUnusualKeysRemainCompatible();
            WindowQueriesTrackLateRecordsAndFrameReset();
            EveryChildrenMutationInvalidatesStructuralAbsence();
            SharedSubtreesAndFragmentsRemainCorrect();
            ChildrenKeepListAndEnumerationSemantics();
            PublicDrawListsKeepIndependentPointSnapshots();
            ReusableDrawListsHandleChangingShapeAndAppend();
            PointRetentionIsBoundedWithoutTruncatingDraws();
        }

        private static readonly MuiRect Bounds = new MuiRect(1f, 2f, 30f, 40f);
        private static readonly MuiColor Color = new MuiColor(1f, 0.5f, 0.25f, 1f);

        private static void Record(UiQueryStore store, Widget widget, string path, bool hovered) {
            store.RecordItem(widget, path, Bounds, hovered, false, false, false);
        }

        private static void QueriesCanStartBeforeDuringOrAfterRecording() {
            UiQueryStore store = new UiQueryStore();
            store.BeginFrame();
            Assert(store.GetItem("a") == null && store.GetItemByPath("0") == null, "empty early query");
            Record(store, new Label("A", "a"), "0", true);
            Assert(store.IsHovered("a") && store.GetItemByPath("0").Key == "a", "record after early query");
            Record(store, new Label("B", "b"), "1", false);
            Assert(store.GetItem("b").Path == "1" && store.GetItemByPath("1").Key == "b", "record after populated query");
            store.BeginFrame();
            Record(store, new Label("C", "c"), "2", true);
            Record(store, new Label("D", "d"), "3", false);
            Assert(store.GetItemByPath("2").Key == "c" && store.GetItem("d").Path == "3", "late independent indexes");
        }

        private static void DuplicateKeysAndPathsKeepTheirIndependentLastRecords() {
            UiQueryStore store = new UiQueryStore();
            Record(store, new Label("old", "same"), "old-path", true);
            Record(store, new Label("new", "same"), "new-path", false);
            Assert(store.GetItem("same").Path == "new-path", "last duplicate key wins");
            Assert(store.GetItemByPath("old-path").Hovered, "old path retains its own item");
            Record(store, new Label("other", "other"), "new-path", true);
            Assert(store.GetItemByPath("new-path").Key == "other", "last duplicate path wins after query");
            Assert(store.GetItem("same").Path == "new-path" && !store.IsHovered("same"), "path replacement preserves other key");
            Record(store, new Label("last", "same"), "last-path", true);
            Assert(store.IsHovered("same") && store.GetItem("same").Path == "last-path", "key replacement after index exists");
        }

        private static void QuerySnapshotsAndFrameResetRemainIsolated() {
            UiQueryStore store = new UiQueryStore();
            Record(store, new Label("A", "a"), "0", true);
            ItemQuery copy = store.GetItem("a");
            IList<ItemQuery> snapshot = store.SnapshotItems();
            copy.Path = "changed";
            Assert(store.GetItem("a").Path == "0", "returned item is a copy");
            store.BeginFrame();
            Record(store, new Label("B", "b"), "1", false);
            Assert(store.GetItem("a") == null && store.GetItemByPath("0") == null, "stale query entries removed");
            Assert(snapshot.Count == 1 && snapshot[0].Key == "a" && snapshot[0].Hovered, "pooled records do not mutate snapshots");
            store.BeginFrame();
            Assert(store.ItemCount == 0 && store.GetItem("b") == null && store.GetItemByPath("1") == null, "empty frame clears both indexes");
        }

        private sealed class NullTextKey { public override string ToString() { return null; } }

        private static void NullAndUnusualKeysRemainCompatible() {
            UiQueryStore store = new UiQueryStore();
            Record(store, new Label("unkeyed"), null, false);
            Assert(store.GetItem("") == null && store.GetItem(null) == null, "unkeyed item is not empty-string key");
            Assert(store.GetItemByPath("").Id == "path:" && store.GetItemByPath(null) == null, "null recorded path is empty path");
            Record(store, new Label("null-text", new NullTextKey()), "null-text", true);
            Assert(store.IsHovered(new NullTextKey()) && store.GetItem("").Id == "key:", "null ToString keeps concatenation semantics");
            Record(store, new Label("prefix", "path:0"), "key:path:0", false);
            Assert(store.GetItem("path:0").Path == "key:path:0", "literal prefix key stays independent");
            Assert(store.GetItemByPath("key:path:0").Key == "path:0", "literal prefix path stays independent");
        }

        private static void RecordWindow(UiQueryStore store, Window window, string path, bool hovered) {
            store.RecordWindow(window, path, Bounds, Bounds, hovered, false, false, false);
        }

        private static void WindowQueriesTrackLateRecordsAndFrameReset() {
            UiQueryStore store = new UiQueryStore();
            Assert(store.GetWindow("w") == null, "early empty window query");
            RecordWindow(store, new Window("first", key: "w"), "0", true);
            WindowQuery copy = store.GetWindow("w");
            Assert(store.IsWindowHovered("w") && copy.Title == "first", "window recorded after query");
            RecordWindow(store, new Window("second", key: "w"), "1", false);
            Assert(!store.IsWindowHovered("w") && store.GetWindow("w").Title == "second", "duplicate window key updates");
            store.BeginFrame();
            RecordWindow(store, new Window("next", key: "x"), "2", true);
            Assert(store.GetWindow("w") == null && store.GetWindow("x").Title == "next", "window index resets");
            Assert(copy.Title == "first", "window snapshot survives pool reuse");
            RecordWindow(store, new Window("unkeyed"), "3", false);
            Assert(store.GetWindow("") == null, "unkeyed window is not empty-string key");
        }

        private static void EveryChildrenMutationInvalidatesStructuralAbsence() {
            VStack root = new VStack();
            VStack nested = new VStack();
            root.Add(nested);
            Dialog dialog = new Dialog("modal");
            Assert(!WidgetVisibility.MayContainDialog(root), "initial structural absence");
            nested.Children.Add(dialog);
            Assert(WidgetVisibility.MayContainDialog(root), "direct Add invalidates");
            nested.Children[0] = new Label("replacement");
            Assert(!WidgetVisibility.MayContainDialog(root), "index replacement removes modal");
            nested.Children[0] = dialog;
            Assert(WidgetVisibility.MayContainDialog(root), "index replacement adds modal");
            Assert(nested.Children.Remove(dialog) && !WidgetVisibility.MayContainDialog(root), "Remove invalidates");
            nested.Children.Insert(0, dialog);
            Assert(WidgetVisibility.MayContainDialog(root), "Insert invalidates");
            nested.Children.RemoveAt(0);
            Assert(!WidgetVisibility.MayContainDialog(root), "RemoveAt invalidates");
            nested.Children.Add(dialog);
            Assert(WidgetVisibility.MayContainDialog(root), "modal restored");
            nested.Children.Clear();
            Assert(!WidgetVisibility.MayContainDialog(root), "Clear invalidates");
            nested.Children.Add(null);
            Assert(!WidgetVisibility.MayContainDialog(root), "direct null child remains supported");
        }

        private static void SharedSubtreesAndFragmentsRemainCorrect() {
            VStack shared = new VStack();
            VStack left = new VStack { shared };
            VStack right = new VStack { shared };
            Assert(!WidgetVisibility.MayContainDialog(left) && !WidgetVisibility.MayContainDialog(right), "shared absence cached");
            shared.Add(new Dialog("shared"));
            Assert(WidgetVisibility.MayContainDialog(left) && WidgetVisibility.MayContainDialog(right), "shared mutation invalidates both roots");
            Fragment fragment = new Fragment { new Label("first") };
            VStack flattened = new VStack { fragment };
            Assert(flattened.Children.Count == 1 && flattened.Children[0] is Label, "fragment remains flattened");
            fragment.Add(new Dialog("detached"));
            Assert(flattened.Children.Count == 1 && !WidgetVisibility.MayContainDialog(flattened), "later fragment edits are not retroactively inserted");
        }

        private static void ChildrenKeepListAndEnumerationSemantics() {
            VStack root = new VStack();
            IList<Widget> children = root.Children;
            IEnumerator<Widget> empty = children.GetEnumerator();
            Label item = new Label("item");
            children.Add(item);
            bool invalidated = false;
            try { empty.MoveNext(); } catch (InvalidOperationException) { invalidated = true; }
            Assert(invalidated, "enumerator created while empty detects mutation");
            Assert(children.Contains(item) && children.IndexOf(item) == 0 && !children.IsReadOnly, "IList operations preserve meaning");
            Widget[] copy = new Widget[2];
            children.CopyTo(copy, 1);
            Assert(object.ReferenceEquals(copy[1], item), "CopyTo respects index");
            IEnumerator<Widget> enumerator = children.GetEnumerator();
            Assert(!children.Remove(new Label("missing")), "missing remove does not mutate");
            Assert(enumerator.MoveNext() && object.ReferenceEquals(enumerator.Current, item), "failed remove does not invalidate enumeration");
            bool rejected = false;
            try { new VStack().Children[0] = item; } catch (ArgumentOutOfRangeException) { rejected = true; }
            Assert(rejected, "invalid empty index assignment rejected");
        }

        private static MuiVec2[] Points(int count) {
            MuiVec2[] points = new MuiVec2[count];
            for (int i = 0; i < count; i++) points[i] = new MuiVec2(i, -i);
            return points;
        }

        private static void PublicDrawListsKeepIndependentPointSnapshots() {
            DrawList list = new DrawList();
            MuiVec2[] source = Points(3);
            list.Polyline(source, Color, 2f, true);
            DrawCommand saved = list.Commands[0];
            Assert(saved.Points.Length == 4 && saved.Points[3].X == 0f, "closed polyline has exact closing point");
            source[0] = new MuiVec2(100f, 100f);
            Assert(saved.Points[0].X == 0f, "public polyline copies input");
            list.Clear();
            list.Polyline(source, Color, 1f);
            Assert(!object.ReferenceEquals(saved, list.Commands[0]) && saved.Points[0].X == 0f, "public clear keeps earlier command snapshots stable");
            DrawList other = new DrawList();
            other.Append(list, new MuiVec2(5f, 6f));
            list.Commands[0].Points[0] = new MuiVec2(200f, 200f);
            Assert(other.Commands[0].Points[0].X == 105f, "public append deep copies with offset");
        }

        private static void ReusableDrawListsHandleChangingShapeAndAppend() {
            DrawList list = new DrawList(true);
            MuiVec2[] source = Points(3);
            list.Polyline(source, Color, 1f);
            MuiVec2[] first = list.Commands[0].Points;
            list.Clear();
            source[0] = new MuiVec2(9f, 8f);
            list.Polyline(source, Color, 2f);
            Assert(object.ReferenceEquals(first, list.Commands[0].Points) && first[0].X == 9f, "private same-size buffer reused and overwritten");
            list.Clear();
            list.Polyline(source, Color, 1f, true);
            Assert(list.Commands[0].Points.Length == 4 && list.Commands[0].Points[3].X == 9f, "changed closed size is exact");
            list.Append(list, new MuiVec2(10f, 20f));
            Assert(list.Commands.Count == 2 && list.Commands[1].Points[0].X == 19f && list.Commands[0].Points[0].X == 9f, "private self-append copies without aliasing");
            list.Clear();
            list.Text(Bounds, "next", null, Color);
            Assert(list.Commands[0].Points == null, "point data does not escape into another command type");
            DrawList retained = new DrawList();
            retained.Polyline(source, Color, 1f);
            list.Clear();
            list.Append(retained, new MuiVec2(1f, 2f));
            MuiVec2[] appended = list.Commands[0].Points;
            list.Clear();
            list.Append(retained, new MuiVec2(3f, 4f));
            Assert(object.ReferenceEquals(appended, list.Commands[0].Points) && appended[0].X == 12f, "private append reuses and reapplies offset");
            Assert(retained.Commands[0].Points[0].X == 9f, "private append never mutates retained public source");
        }

        private static void PointRetentionIsBoundedWithoutTruncatingDraws() {
            DrawList list = new DrawList(true);
            MuiVec2[] source = Points(2048);
            for (int pass = 0; pass < 3; pass++) {
                list.Clear();
                for (int i = 0; i < 12; i++) list.Polyline(source, Color, 1f);
                Assert(list.Commands.Count == 12 && list.Commands[11].Points.Length == 2048, "pool exhaustion still draws all points");
            }
            FieldInfo field = typeof(DrawList).GetField("retainedPointCount", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert(field != null && (int)field.GetValue(list) <= 16384, "total retained points bounded");
            list.Clear();
            list.Polyline(Points(4097), Color, 1f, true);
            Assert(list.Commands[0].Points.Length == 4098 && list.Commands[0].Points[4096].X == 4096f, "oversized draw is complete");
            Assert((int)field.GetValue(list) <= 16384, "oversized transient does not increase retained budget");
        }

        private static void Assert(bool condition, string message) {
            if (!condition) throw new InvalidOperationException("Collection performance regression: " + message);
        }
    }
}
