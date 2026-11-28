using System;

namespace MaximumUI {
    public sealed class InputDispatchResult {
        public string HoveredPath;
        public string ActivePath;
        public string FocusedPath;
        public string ClickedPath;
        public Widget HoveredWidget;
        public Widget ActiveWidget;
        public Widget FocusedWidget;
        public Widget ClickedWidget;
        public bool Consumed;
    }

    public sealed class InputDispatcher {
        private string activePath;
        private string focusedPath;

        public InputDispatchResult Dispatch(MuiInputEvent input, LayoutNode root) {
            InputDispatchResult result = new InputDispatchResult {
                ActivePath = activePath,
                FocusedPath = focusedPath
            };

            if (input == null || root == null) return result;

            // A retained view can disable a control (or its containing panel)
            // between press and release. Old focus must not consume keyboard
            // input or complete a click after that change.
            Widget activeWidget = null;
            Widget focusedWidget = null;
            ResolveInteractiveWidgets(root, activePath, focusedPath, ref activeWidget, ref focusedWidget);
            if (!string.IsNullOrEmpty(activePath) && activeWidget == null) activePath = null;
            if (!string.IsNullOrEmpty(focusedPath) && focusedWidget == null) focusedPath = null;
            result.ActivePath = activePath;
            result.FocusedPath = focusedPath;

            LayoutNode hovered = HitTest(root, input.MousePosition);
            if (hovered != null) {
                result.HoveredPath = hovered.Path;
                result.HoveredWidget = hovered.Widget;
            }

            if (input.Type == MuiEventType.MouseDown && input.MouseButton == 0 && hovered != null && IsInteractive(hovered.Widget)) {
                activePath = hovered.Path;
                focusedPath = hovered.Path;
                result.ActivePath = activePath;
                result.FocusedPath = focusedPath;
                result.ActiveWidget = hovered.Widget;
                result.FocusedWidget = hovered.Widget;
                result.Consumed = true;
            } else if (input.Type == MuiEventType.MouseUp && input.MouseButton == 0) {
                LayoutNode active = string.IsNullOrEmpty(activePath) ? null : root.Find(activePath);
                if (active != null && hovered != null && string.Equals(active.Path, hovered.Path, StringComparison.Ordinal)) {
                    result.ClickedPath = active.Path;
                    result.ClickedWidget = active.Widget;
                    result.Consumed = true;
                }

                activePath = null;
                result.ActivePath = null;
            } else if (input.Type == MuiEventType.KeyDown || input.Type == MuiEventType.TextInput) {
                result.FocusedPath = focusedPath;
                result.FocusedWidget = focusedWidget;
                result.Consumed = result.FocusedWidget != null;
            } else {
                result.ActivePath = activePath;
                result.FocusedPath = focusedPath;
                result.ActiveWidget = activeWidget;
                result.FocusedWidget = focusedWidget;
            }

            return result;
        }

        public void ClearCapture() {
            activePath = null;
        }

        public void ClearFocus() {
            focusedPath = null;
        }

        private static void ResolveInteractiveWidgets(LayoutNode root, string active, string focused,
            ref Widget activeWidget, ref Widget focusedWidget) {
            bool needsActive = activeWidget == null && !string.IsNullOrEmpty(active);
            bool needsFocus = focusedWidget == null && !string.IsNullOrEmpty(focused);
            if ((!needsActive && !needsFocus) || root == null || root.Widget == null || !root.Widget.Enabled) return;
            bool matchesActive = needsActive && string.Equals(root.Path, active, StringComparison.Ordinal);
            bool matchesFocus = needsFocus && string.Equals(root.Path, focused, StringComparison.Ordinal);
            if ((matchesActive || matchesFocus) && IsInteractive(root.Widget)) {
                if (matchesActive) activeWidget = root.Widget;
                if (matchesFocus) focusedWidget = root.Widget;
            }
            // Matching a non-interactive node ends that path's search within
            // this branch, just as the original per-path traversal did.
            needsActive &= !matchesActive;
            needsFocus &= !matchesFocus;
            // One pass resolves both paths and the results are reused throughout
            // Dispatch. A pressed widget usually owns focus too; the previous
            // implementation traversed that same path up to four times per drag.
            for (int i = 0; i < root.Children.Count; i++) {
                if ((!needsActive || activeWidget != null) && (!needsFocus || focusedWidget != null)) return;
                ResolveInteractiveWidgets(root.Children[i], needsActive ? active : null,
                    needsFocus ? focused : null, ref activeWidget, ref focusedWidget);
            }
        }

        private static LayoutNode HitTest(LayoutNode node, MuiVec2 point) {
            if (node == null || node.Widget == null || !node.Widget.Enabled || !node.Rect.Contains(point)) return null;

            for (int i = node.Children.Count - 1; i >= 0; i--) {
                LayoutNode child = HitTest(node.Children[i], point);
                if (child != null) return child;
            }

            return node;
        }

        private static bool IsInteractive(Widget widget) {
            return widget is Button ||
                   widget is SmallButton ||
                   widget is ArrowButton ||
                   widget is ImageButton ||
                   widget is TextLink ||
                   widget is Toggle ||
                   widget is ToggleSwitch ||
                   widget is Checkbox ||
                   widget is RadioButton ||
                   widget is ISegmentedControlWidget ||
                   widget is Slider ||
                   widget is InputInt ||
                   widget is InputFloat ||
                   widget is InputDouble ||
                   widget is DragInt ||
                   widget is DragFloat ||
                   widget is SliderInt ||
                   widget is SliderFloat ||
                   widget is SliderAngle ||
                   widget is TextField ||
                   widget is TextArea ||
                   widget is PasswordField ||
                   widget is SearchBox ||
                   widget is IComboBoxWidget ||
                   widget is IListBoxWidget ||
                   widget is ThemeEditor ||
                   widget is Foldout ||
                   widget is CollapsingHeader ||
                   widget is ClosableCollapsingHeader ||
                   widget is MenuBar ||
                   widget is Selectable ||
                   widget is TreeNode ||
                   widget is TreeLeaf ||
                   widget is ColorButton ||
                   widget is ColorEdit ||
                   widget is ColorEdit3 ||
                   widget is ColorEdit4 ||
                   widget is ColorPicker3 ||
                   widget is ColorPicker4 ||
                   widget is VectorField ||
                   widget is VirtualList ||
                   widget is TwoPaneLayout ||
                   widget is DragSource ||
                   widget is DropTarget ||
                   widget is Tabs;
        }
    }
}
