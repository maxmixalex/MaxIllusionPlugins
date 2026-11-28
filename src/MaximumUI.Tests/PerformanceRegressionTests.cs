using System;
using System.Collections.Generic;
using MaximumUI;

namespace MaximumUI.Tests {
    // Regression contracts for the optimized production stores/router. Tests
    // intentionally cover mutation, duplicate identity and lifecycle edges.
    internal static class PerformanceRegressionTests {
        internal const int TestCount = 13;

        internal static void RunAll() {
            DuplicateNavigationKeysKeepFirstSequenceAndLastLookup();
            NavigationIndicesFollowReorderRemovalAndDisabledItems();
            NavigationPathAliasesKeepCanonicalIdentity();
            NavigationDuringPartialRegistrationDropsOldSuffix();
            HiddenModalWitnessDoesNotHideMutatedSibling();
            ModalWitnessIndicesFollowReorderAndNullSlots();
            DispatcherResultsKeepIndependentPublicIdentity();
            DisabledAncestorsReleaseCaptureAndFocus();
            DuplicateLayoutPathsKeepReleaseLookupOrder();
            RoutingFocusRequestsKeepVisibilityAndOrderPrecedence();
            RoutingPrecedenceAndRawReleaseAcrossSixteenWindows();
            OwnedCallbacksRejectStaleAndHiddenOwners();
            OwnedCallbacksKeepDeferralAndExceptionIsolation();
            Console.WriteLine("MaximumUI performance semantic regressions: " + TestCount + " passed.");
        }

        private static void DuplicateNavigationKeysKeepFirstSequenceAndLastLookup() {
            var store = new UiNavigationStore();
            var first = new Button("first", null, "duplicate");
            var middle = new Button("middle", null, "middle");
            var last = new Button("last", null, "duplicate");
            Register(store, first, middle, last);
            Require(store.Focus("duplicate") && store.FocusedItem().Path == "2", "Duplicate ID lookup keeps the last registered row.");
            Require(store.FocusNext() && store.FocusedId == "key:middle", "Sequential navigation starts from the first duplicate identity.");
            store.Focus("duplicate");
            Require(store.FocusPrevious() && store.FocusedItem().Path == "2", "Reverse navigation wraps from the first duplicate to the last row.");
            NavigationItem snapshot = store.FocusedItem();
            Register(store, middle, first);
            Require(snapshot.Path == "2" && store.FocusedItem().Path == "1", "Navigation snapshots survive pool reuse and reordering.");
        }

        private static void NavigationIndicesFollowReorderRemovalAndDisabledItems() {
            var store = new UiNavigationStore();
            var a = new Button("a", null, "a"); var b = new Button("b", null, "b"); var c = new Button("c", null, "c");
            Register(store, a, b, c);
            store.Focus("b");
            Register(store, c, b, a);
            Require(store.FocusNext() && store.FocusedId == "key:a", "Sequence cache must follow current declaration order.");
            a.Enabled = false;
            Register(store, c, b, a);
            Require(store.Count == 2 && store.FocusedId == "key:c" && !store.KeyboardActive, "Disabled focused row falls back without activating keyboard navigation.");
            Register(store);
            Require(store.FocusedId == null && !store.FocusNext() && !store.FocusPrevious(), "Empty navigation must release all identities.");
            Register(store, b);
            Require(store.FocusNext() && store.FocusedId == "key:b", "A new frame cannot use a removed row's index.");
        }

        private static void NavigationPathAliasesKeepCanonicalIdentity() {
            var store = new UiNavigationStore();
            var keyed = new Button("keyed", null, "same");
            var other = new Button("other", null, "other");
            store.BeginFrame();
            store.Register(keyed, "shared", new MuiRect(), true);
            store.Register(other, "shared", new MuiRect(), true);
            store.EndFrame();
            Require(store.FocusPath("shared") && store.FocusedId == "key:other", "Duplicate path alias resolves the last registration's canonical ID.");
            Require(store.FocusNext() && store.FocusedId == "key:same", "Path-alias focus uses the canonical sequence index.");
            Require(!store.FocusPath("missing") && store.FocusedId == "key:same", "Failed focus must leave current selection intact.");
        }

        private static void NavigationDuringPartialRegistrationDropsOldSuffix() {
            var store = new UiNavigationStore();
            var a = new Button("a", null, "a"); var b = new Button("b", null, "b");
            var c = new Button("c", null, "c"); var replacement = new Button("replacement", null, "replacement");
            Register(store, a, b, c);
            store.Focus("b");
            store.FocusNext();
            Require(store.FocusedId == "key:c", "Setup fills the lazy sequence index.");
            store.BeginFrame();
            store.Register(a, "0", new MuiRect(), true);
            Require(store.FocusNext() && store.FocusedId == "key:a", "A partial frame cannot navigate into the old frame's suffix.");
            store.Register(replacement, "1", new MuiRect(), true);
            store.Register(b, "2", new MuiRect(), true);
            store.EndFrame();
            Require(store.FocusNext() && store.FocusedId == "key:replacement", "Continuing registration extends the current sequence after a partial lookup.");
            Require(store.FocusNext() && store.FocusedId == "key:b", "The final suffix uses current canonical indices.");
        }

        private static void HiddenModalWitnessDoesNotHideMutatedSibling() {
            var visibleWitness = new Foldout("first", true);
            var originalDialog = new Dialog("original");
            visibleWitness.Add(originalDialog);
            var sibling = new VStack();
            var root = new VStack { visibleWitness, sibling };
            Require(WidgetVisibility.ContainsDialog(root), "Setup observes a positive structural witness.");
            var lateDialog = new Dialog("late sibling");
            sibling.Children.Add(lateDialog);
            visibleWitness.Open = false;
            Require(WidgetVisibility.ContainsDialog(root), "Hiding the earlier witness must still inspect a later mutated sibling.");
            visibleWitness.Children.Remove(originalDialog);
            Require(WidgetVisibility.ContainsDialog(root), "Removing the original witness cannot invalidate the sibling's actual modal.");
            sibling.Children.Clear();
            Require(!WidgetVisibility.ContainsDialog(root), "Removing the last live dialog clears cached structural presence.");
        }

        private static void ModalWitnessIndicesFollowReorderAndNullSlots() {
            var early = new Foldout("early", false) { new Dialog("early dialog") };
            var late = new Foldout("late", true) { new Dialog("late dialog") };
            var root = new VStack { new Label("ordinary"), early };
            root.Children.Add(null);
            root.Add(late);
            Require(WidgetVisibility.ContainsDialog(root), "Initial last-child witness is live.");
            early.Open = true; late.Open = false;
            Require(WidgetVisibility.ContainsDialog(root), "A hidden cached witness falls back to another newly live branch.");
            root.Children.Insert(0, new Label("inserted"));
            Require(WidgetVisibility.ContainsDialog(root), "Insertion moves but does not lose a witness.");
            root.Children[2] = null;
            Require(!WidgetVisibility.ContainsDialog(root), "Replacing the live branch with null clears modal presence.");
            root.Children[2] = early;
            Require(WidgetVisibility.ContainsDialog(root), "Restored branch is discovered.");
            root.Children.RemoveAt(2);
            Require(!WidgetVisibility.ContainsDialog(root), "Removing an indexed branch cannot return stale true.");
            late.Open = true;
            Require(WidgetVisibility.ContainsDialog(root), "Another visible branch becomes the current witness.");
            root.Children.Clear();
            root.Add(early);
            Require(WidgetVisibility.ContainsDialog(root), "A reused root adopts its replacement structure.");
            early.Children.Clear();
            Require(!WidgetVisibility.ContainsDialog(root), "Removing the final dialog invalidates all cached witnesses.");
        }

        private static void DispatcherResultsKeepIndependentPublicIdentity() {
            var button = new Button("button");
            var root = Node(button, "0", new MuiRect(0, 0, 40, 30));
            var dispatcher = new InputDispatcher();
            InputDispatchResult press = dispatcher.Dispatch(Input(MuiEventType.MouseDown, 5, 5), root);
            InputDispatchResult release = dispatcher.Dispatch(Input(MuiEventType.MouseUp, 5, 5), root);
            Require(!ReferenceEquals(press, release) && press.ActivePath == "0" && press.ClickedWidget == null,
                "Public dispatch results must retain their original event state after later events.");
            Require(release.ActivePath == null && ReferenceEquals(release.ClickedWidget, button), "Release keeps click semantics.");
        }

        private static void DisabledAncestorsReleaseCaptureAndFocus() {
            var panel = new Panel(); var button = new Button("button");
            var root = Node(panel, "0", new MuiRect(0, 0, 100, 100));
            root.Children.Add(Node(button, "0.0", new MuiRect(0, 0, 40, 30)));
            var dispatcher = new InputDispatcher();
            Require(dispatcher.Dispatch(Input(MuiEventType.MouseDown, 5, 5), root).Consumed, "Setup press must capture child.");
            panel.Enabled = false;
            InputDispatchResult key = dispatcher.Dispatch(Input(MuiEventType.KeyDown, 5, 5), root);
            Require(!key.Consumed && key.ActivePath == null && key.FocusedPath == null, "Disabling an ancestor invalidates both identities before keyboard dispatch.");
            panel.Enabled = true;
            InputDispatchResult release = dispatcher.Dispatch(Input(MuiEventType.MouseUp, 5, 5), root);
            Require(release.ClickedWidget == null && !release.Consumed, "Re-enabling cannot resurrect an invalidated press.");
        }

        private static void DuplicateLayoutPathsKeepReleaseLookupOrder() {
            var root = Node(new Panel(), "root", new MuiRect(0, 0, 100, 30));
            var first = new Button("first") { Enabled = false };
            var second = new Button("second");
            root.Children.Add(Node(first, "duplicate", new MuiRect(0, 0, 40, 30)));
            root.Children.Add(Node(second, "duplicate", new MuiRect(50, 0, 40, 30)));
            var dispatcher = new InputDispatcher();
            Require(ReferenceEquals(dispatcher.Dispatch(Input(MuiEventType.MouseDown, 55, 5), root).ActiveWidget, second), "Enabled duplicate can receive capture.");
            Require(ReferenceEquals(dispatcher.Dispatch(Input(MuiEventType.KeyDown, 55, 5), root).FocusedWidget, second), "Interactive validation skips the disabled earlier duplicate.");
            // Duplicate paths are ambiguous caller input. Preserve the SDK's
            // existing root.Find(first match) release behavior during this perf change.
            Require(ReferenceEquals(dispatcher.Dispatch(Input(MuiEventType.MouseUp, 55, 5), root).ClickedWidget, first),
                "Release lookup order must not silently change as part of traversal optimization.");
        }

        private static void RoutingFocusRequestsKeepVisibilityAndOrderPrecedence() {
            var first = new MountInputTarget { Available = true, ExplicitFocusRevision = 1 };
            var last = new MountInputTarget { Available = true, ExplicitFocusRevision = 2 };
            var hidden = new MountInputTarget { Available = false, ExplicitFocusRevision = 3 };
            var targets = new[] { first, last, hidden };
            var router = new MountInputRouting();
            router.Route(targets, MuiEventType.KeyDown, 0);
            Require(ReferenceEquals(router.KeyboardOwner, last) && hidden.ObservedFocusRevision == 3, "Last available new request wins and hidden requests are consumed.");
            hidden.Available = true;
            router.Route(targets, MuiEventType.KeyDown, 0);
            Require(ReferenceEquals(router.KeyboardOwner, last), "Making a previously observed hidden request visible must not replay it.");
            first.ExplicitFocusRevision++;
            last.HasModal = true;
            router.Route(targets, MuiEventType.KeyDown, 0);
            Require(ReferenceEquals(router.EventOwner, last), "Modal owner overrides explicit keyboard focus temporarily.");
            last.HasModal = false;
            router.Route(targets, MuiEventType.KeyDown, 0);
            Require(ReferenceEquals(router.EventOwner, first), "Closing modal restores the most recently requested keyboard owner.");
        }

        private static void RoutingPrecedenceAndRawReleaseAcrossSixteenWindows() {
            var targets = new MountInputTarget[16];
            for (int i = 0; i < targets.Length; i++) targets[i] = new MountInputTarget { Available = true, PointerHit = true };
            var router = new MountInputRouting();
            for (int top = 15; top >= 0; top--) {
                router.Route(targets, MuiEventType.MouseDown, 0);
                Require(ReferenceEquals(router.EventOwner, targets[top]), "Top available window must own each new press.");
                router.Route(targets, MuiEventType.None, 1, true);
                Require(ReferenceEquals(router.PointerOwner, targets[top]), "An unrelated raw release cannot end the lease.");
                router.Route(targets, MuiEventType.None, 0, true);
                Require(router.PointerOwner == null, "A consumed matching release ends the lease.");
                targets[top].Available = false;
            }
            router.Route(targets, MuiEventType.MouseMove, 0);
            Require(router.EventOwner == null && router.KeyboardOwner == null, "No hidden window may retain event ownership.");
        }

        private sealed class Owner : IDeferredActionOwner {
            internal int Epoch;
            internal bool Available = true;
            internal int Invoked;
            public bool CanInvoke(int epoch) { return Available && Epoch == epoch; }
            public void OnInvoked() { Invoked++; }
        }

        private static void OwnedCallbacksRejectStaleAndHiddenOwners() {
            var actions = new DeferredActions(); var owner = new Owner(); int called = 0;
            actions.Add(delegate { called++; }, owner, 0);
            owner.Epoch++;
            actions.Flush(null);
            Require(called == 0 && owner.Invoked == 0, "A callback from a previous visibility epoch is discarded without dirtying.");
            actions.Add(delegate { called++; }, owner, owner.Epoch);
            owner.Available = false;
            actions.Flush(null);
            Require(called == 0 && owner.Invoked == 0, "Hidden/unmounted owner must not execute or dirty.");
            owner.Available = true;
            actions.Add(delegate { called++; }, owner, owner.Epoch);
            actions.Flush(null);
            Require(called == 1 && owner.Invoked == 1, "A valid callback executes and dirties exactly once.");
        }

        private static void OwnedCallbacksKeepDeferralAndExceptionIsolation() {
            var actions = new DeferredActions(); var owner = new Owner(); var order = new List<int>(); int reported = 0;
            actions.Add(delegate {
                order.Add(1);
                actions.Add(delegate { order.Add(3); }, owner, 0);
                actions.Flush(null);
                throw new InvalidOperationException("expected regression exception");
            }, owner, 0);
            actions.Add(delegate { order.Add(2); }, owner, 0);
            actions.Flush(delegate { reported++; });
            Require(order.Count == 2 && order[0] == 1 && order[1] == 2 && owner.Invoked == 2 && reported == 1 && actions.Count == 1,
                "Throwing callbacks still dirty, preserve batch isolation and defer reentrant work.");
            actions.Flush(null);
            Require(order.Count == 3 && order[2] == 3 && owner.Invoked == 3 && actions.Count == 0, "Next flush executes deferred work once.");
        }

        private static LayoutNode Node(Widget widget, string path, MuiRect rect) { return new LayoutNode { Widget = widget, Path = path, Rect = rect }; }
        private static MuiInputEvent Input(MuiEventType type, float x, float y) { return new MuiInputEvent { Type = type, MouseButton = 0, MousePosition = new MuiVec2(x, y) }; }
        private static void Register(UiNavigationStore store, params Widget[] widgets) {
            store.BeginFrame();
            for (int i = 0; i < widgets.Length; i++) store.Register(widgets[i], i.ToString(), new MuiRect(), true);
            store.EndFrame();
        }
        private static void Require(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
    }
}
