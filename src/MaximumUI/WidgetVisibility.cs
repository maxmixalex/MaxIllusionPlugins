using System;
using System.Collections.Generic;

namespace MaximumUI {
    internal static class WidgetVisibility {
        // A dialog-free subtree stays dialog-free until Children changes. The
        // collection tracks every IList mutation, including retained-tree edits
        // outside Build. Cache on the widget so detached trees are not kept alive
        // by a process-wide dictionary. Visibility remains live below.
        public static bool MayContainDialog(Widget root) {
            if (root == null || root is EmptyWidget) return false;
            if (root is Dialog) return true;
            long revision = Widget.TopologyRevision;
            if (root.DialogTopologyRevision == revision) return root.DialogTopologyPresent;
            root.ObserveTopology();
            bool result = false;
            for (int i = 0; i < root.Children.Count; i++) {
                if (!MayContainDialog(root.Children[i])) continue;
                result = true;
                break;
            }
            root.DialogTopologyPresent = result;
            root.DialogTopologyRevision = revision;
            return result;
        }

        public static bool ContainsRootDialog(Widget root, RenderContext context, string rootPath) {
            // Avoid even creating a window state ID for the common stable,
            // dialog-free root. An unknown folded window can still exit below
            // without scanning its hidden subtree.
            if (root != null && root.DialogTopologyRevision == Widget.TopologyRevision && !root.DialogTopologyPresent) return false;
            // RenderWindow stores folding outside the declarative tree and skips
            // its entire content in DrawWindowContents while folded.
            Window window = root as Window;
            if (window != null) {
                if (!window.Visible) return false;
                WindowState state;
                if (context != null && context.StateStore != null &&
                    context.StateStore.TryGet(context.StateId(window, "window", rootPath), out state) && state.Folded) return false;
            }
            return ContainsDialog(root);
        }

        public static bool ContainsDialog(Widget widget) {
            return ContainsDialog(widget, null);
        }

        // The renderer inspects nested trees multiple times while a modal
        // blocks background controls. Cache every subtree for ONE GUI event
        // so a deep chain cannot be rescanned quadratically. Keep the public
        // live-visibility form for isolated callers and runtime modal checks.
        internal static bool ContainsDialog(Widget widget,
            Dictionary<Widget, bool> memo) {
            if (!MayContainDialog(widget)) return false;
            bool cached;
            if (memo != null && memo.TryGetValue(widget, out cached))
                return cached;
            bool result = ContainsDialogUncached(widget, memo);
            if (memo != null) memo[widget] = result;
            return result;
        }

        private static bool ContainsDialogUncached(Widget widget,
            Dictionary<Widget, bool> memo) {
            if (widget is Dialog) return true;

            Window window = widget as Window;
            if (window != null && !window.Visible) return false;
            Tab tab = widget as Tab;
            if (tab != null && !tab.Visible) return false;
            Foldout foldout = widget as Foldout;
            if (foldout != null && !foldout.Open) return false;
            CollapsingHeader header = widget as CollapsingHeader;
            if (header != null && !header.Open) return false;
            ClosableCollapsingHeader closable = widget as ClosableCollapsingHeader;
            if (closable != null && (!closable.Visible || !closable.Open)) return false;
            TreeNode tree = widget as TreeNode;
            if (tree != null && (!tree.Open || tree.Leaf)) return false;

            Tabs tabs = widget as Tabs;
            if (tabs != null) {
                int selected = Math.Max(0, tabs.SelectedIndex);
                int ordinal = 0;
                Tab last = null;
                for (int i = 0; i < tabs.Children.Count; i++) {
                    Tab candidate = tabs.Children[i] as Tab;
                    if (candidate == null || !candidate.Visible) continue;
                    if (ordinal++ == selected) return ContainsDialog(candidate, memo);
                    last = candidate;
                }
                // An out-of-range selection is clamped to the last visible
                // tab. No preliminary full count is needed for valid indices.
                return ContainsDialog(last, memo);
            }

            // Dialogs are often appended after large content tables. The last
            // successful branch is only a hint: re-check its live visibility,
            // then fall back to the other current children when it closes,
            // moves or disappears. An index retains no detached child graph.
            int previous = widget.DialogVisibleChildIndex;
            if (previous >= 0 && previous < widget.Children.Count && ContainsDialog(widget.Children[previous], memo)) return true;
            for (int i = 0; i < widget.Children.Count; i++) {
                if (i == previous || !ContainsDialog(widget.Children[i], memo)) continue;
                widget.DialogVisibleChildIndex = i;
                return true;
            }
            widget.DialogVisibleChildIndex = -1;
            return false;
        }
    }
}
