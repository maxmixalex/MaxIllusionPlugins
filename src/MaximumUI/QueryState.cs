using System;
using System.Collections.Generic;

namespace MaximumUI {
    public sealed class ItemQuery {
        public string Id;
        public string Key;
        public string Path;
        public string TypeName;
        public MuiRect Rect;
        public bool Visible;
        public bool Hovered;
        public bool Active;
        public bool Focused;
        public bool Clicked;
        public bool Edited;
        public bool Activated;
        public bool Deactivated;
        public bool DeactivatedAfterEdit;
        public bool ToggledOpen;

        public ItemQuery Clone() {
            return (ItemQuery)MemberwiseClone();
        }
    }

    public sealed class WindowQuery {
        public string Id;
        public string Key;
        public string Title;
        public MuiRect Rect;
        public MuiRect TitleRect;
        public bool Visible;
        public bool Hovered;
        public bool Focused;
        public bool TitleHovered;
        public bool TitleActive;

        public WindowQuery Clone() {
            return (WindowQuery)MemberwiseClone();
        }
    }

    public sealed class InputCaptureState {
        public bool WantCaptureMouse;
        public bool WantCaptureKeyboard;
        public bool WantTextInput;
        public bool WantSetMousePos;
        public bool NavActive;
        public bool NavVisible;
        public bool MouseDownOnUi;
        public MuiVec2 MousePosition;
        public int KeyCode;
        public char Character;
        public bool Control;
        public bool Shift;
        public bool Alt;
        public bool Command;

        public InputCaptureState Clone() {
            return (InputCaptureState)MemberwiseClone();
        }
    }

    public sealed class UiQueryStore {
        private readonly List<ItemQuery> items = new List<ItemQuery>();
        private readonly List<WindowQuery> windows = new List<WindowQuery>();
        // Repainting a dense 1000+ item view twice per frame used to allocate
        // a NEW ItemQuery for every item after #512. Retain all observed
        // records up to a bounded cap; reused items are overwritten each GUI
        // event and the pool is reclaimed when its mount is unmounted.
        private const int MaximumPooledItems = 8192;
        private readonly List<ItemQuery> itemPool = new List<ItemQuery>();
        private readonly List<WindowQuery> windowPool = new List<WindowQuery>();
        private readonly List<MuiRect> inputRegions = new List<MuiRect>();
        private readonly List<MuiRect> overlayRegions = new List<MuiRect>();
        // Most views never query individual items. Index only on demand, and
        // keep keys/paths separate so frequent lookups need no prefix strings.
        private readonly Dictionary<string, ItemQuery> itemByKey = new Dictionary<string, ItemQuery>(StringComparer.Ordinal);
        private readonly Dictionary<string, ItemQuery> itemByPath = new Dictionary<string, ItemQuery>(StringComparer.Ordinal);
        private readonly Dictionary<string, WindowQuery> windowByKey = new Dictionary<string, WindowQuery>(StringComparer.Ordinal);
        private bool itemKeysIndexed;
        private bool itemPathsIndexed;
        private bool windowKeysIndexed;
        private readonly InputCaptureState capture = new InputCaptureState();

        public InputCaptureState Capture {
            get { return capture; }
        }

        public int ItemCount {
            get { return items.Count; }
        }

        internal int PooledItemCount { get { return itemPool.Count; } }

        public int WindowCount {
            get { return windows.Count; }
        }

        public void BeginFrame() {
            items.Clear();
            windows.Clear();
            inputRegions.Clear();
            overlayRegions.Clear();
            itemByKey.Clear();
            itemByPath.Clear();
            windowByKey.Clear();
            itemKeysIndexed = itemPathsIndexed = windowKeysIndexed = false;
            capture.WantCaptureMouse = false;
            capture.WantCaptureKeyboard = false;
            capture.WantTextInput = false;
            capture.WantSetMousePos = false;
            capture.NavActive = false;
            capture.NavVisible = false;
            capture.MouseDownOnUi = false;
            capture.KeyCode = 0;
            capture.Character = '\0';
            capture.Control = false;
            capture.Shift = false;
            capture.Alt = false;
            capture.Command = false;
        }

        public void RecordInput(MuiInputEvent input) {
            if (input == null) return;

            capture.MousePosition = input.MousePosition;
            capture.KeyCode = input.KeyCode;
            capture.Character = input.Character;
            capture.Control = input.Control;
            capture.Shift = input.Shift;
            capture.Alt = input.Alt;
            capture.Command = input.Command;
        }

        internal void RecordInputRegion(MuiRect rect) {
            RecordInputRegion(rect, false);
        }

        internal void RecordInputRegion(MuiRect rect, bool overlay) {
            if (rect.Width <= 0f || rect.Height <= 0f) return;
            inputRegions.Add(rect);
            if (overlay) overlayRegions.Add(rect);
        }

        internal bool ContainsInputRegion(MuiVec2 point) {
            for (int i = inputRegions.Count - 1; i >= 0; i--)
                if (inputRegions[i].Contains(point)) return true;
            return false;
        }

        internal bool ContainsOverlayRegion(MuiVec2 point) {
            for (int i = overlayRegions.Count - 1; i >= 0; i--)
                if (overlayRegions[i].Contains(point)) return true;
            return false;
        }

        internal bool ContainsVisibleWindow(MuiVec2 point) {
            for (int i = windows.Count - 1; i >= 0; i--)
                if (windows[i].Visible && windows[i].Rect.Contains(point)) return true;
            return false;
        }

        public void SetCapture(bool mouse, bool keyboard, bool textInput) {
            capture.WantCaptureMouse = capture.WantCaptureMouse || mouse;
            capture.WantCaptureKeyboard = capture.WantCaptureKeyboard || keyboard;
            capture.WantTextInput = capture.WantTextInput || textInput;
            capture.NavActive = capture.NavActive || keyboard;
            capture.NavVisible = capture.NavVisible || keyboard;
        }

        public void SetNavigation(bool active, bool visible) {
            capture.NavActive = capture.NavActive || active;
            capture.NavVisible = capture.NavVisible || visible;
        }

        public void RecordLayout(LayoutNode root, InputDispatchResult result) {
            if (root == null) return;
            RecordLayoutNode(root, result);
        }

        public void RecordItem(Widget widget, string path, MuiRect rect, bool hovered, bool active, bool focused, bool clicked) {
            if (widget == null || widget is EmptyWidget) return;

            int slot = items.Count;
            ItemQuery query;
            if (slot < itemPool.Count) query = itemPool[slot];
            else {
                query = new ItemQuery();
                if (slot < MaximumPooledItems) itemPool.Add(query);
            }
            query.Id = widget.Identity(path);
            query.Key = widget.IdentityKeyText;
            query.Path = path ?? string.Empty;
            query.TypeName = widget.IdentityTypeName;
            query.Rect = rect;
            query.Visible = true;
            query.Hovered = hovered;
            query.Active = active;
            query.Focused = focused;
            query.Clicked = clicked;
            query.Edited = query.Activated = query.Deactivated = query.DeactivatedAfterEdit = query.ToggledOpen = false;
            items.Add(query);
            // Queries may be issued partway through drawing, followed by more
            // records. Keep any already-materialized index current, including
            // the existing last-record-wins semantics for duplicate keys.
            if (itemKeysIndexed && widget.Key != null) itemByKey[query.Key ?? string.Empty] = query;
            if (itemPathsIndexed) itemByPath[query.Path] = query;
        }

        public void RecordWindow(Window window, string path, MuiRect rect, MuiRect titleRect, bool hovered, bool focused, bool titleHovered, bool titleActive) {
            if (window == null) return;

            int slot = windows.Count;
            WindowQuery query;
            if (slot < windowPool.Count) query = windowPool[slot];
            else {
                query = new WindowQuery();
                if (slot < 256) windowPool.Add(query);
            }
            query.Id = window.Identity(path);
            query.Key = window.IdentityKeyText;
            query.Title = window.Title ?? string.Empty;
            query.Rect = rect;
            query.TitleRect = titleRect;
            query.Visible = window.Visible;
            query.Hovered = hovered;
            query.Focused = focused;
            query.TitleHovered = titleHovered;
            query.TitleActive = titleActive;

            windows.Add(query);
            if (windowKeysIndexed && window.Key != null) windowByKey[query.Key ?? string.Empty] = query;
        }

        public ItemQuery GetItem(object key) {
            ItemQuery query = FindItem(key);
            return query == null ? null : query.Clone();
        }

        public ItemQuery GetItemByPath(string path) {
            if (path == null) return null;
            EnsureItemPaths();
            ItemQuery query;
            return itemByPath.TryGetValue(path, out query) ? query.Clone() : null;
        }

        public WindowQuery GetWindow(object key) {
            WindowQuery query = FindWindow(key);
            return query == null ? null : query.Clone();
        }

        public bool IsHovered(object key) {
            ItemQuery query = FindItem(key);
            return query != null && query.Hovered;
        }

        public bool IsActive(object key) {
            ItemQuery query = FindItem(key);
            return query != null && query.Active;
        }

        public bool IsFocused(object key) {
            ItemQuery query = FindItem(key);
            return query != null && query.Focused;
        }

        public bool IsClicked(object key) {
            ItemQuery query = FindItem(key);
            return query != null && query.Clicked;
        }

        public bool IsVisible(object key) {
            ItemQuery query = FindItem(key);
            return query != null && query.Visible;
        }

        public bool IsWindowHovered(object key) {
            WindowQuery query = FindWindow(key);
            return query != null && query.Hovered;
        }

        public IList<ItemQuery> SnapshotItems() {
            List<ItemQuery> result = new List<ItemQuery>(items.Count);
            for (int i = 0; i < items.Count; i++) {
                result.Add(items[i].Clone());
            }

            return result;
        }

        public IList<WindowQuery> SnapshotWindows() {
            List<WindowQuery> result = new List<WindowQuery>(windows.Count);
            for (int i = 0; i < windows.Count; i++) {
                result.Add(windows[i].Clone());
            }

            return result;
        }

        private void RecordLayoutNode(LayoutNode node, InputDispatchResult result) {
            bool hovered = result != null && string.Equals(result.HoveredPath, node.Path, StringComparison.Ordinal);
            bool active = result != null && string.Equals(result.ActivePath, node.Path, StringComparison.Ordinal);
            bool focused = result != null && string.Equals(result.FocusedPath, node.Path, StringComparison.Ordinal);
            bool clicked = result != null && string.Equals(result.ClickedPath, node.Path, StringComparison.Ordinal);
            RecordItem(node.Widget, node.Path, node.Rect, hovered, active, focused, clicked);

            for (int i = 0; i < node.Children.Count; i++) {
                RecordLayoutNode(node.Children[i], result);
            }
        }

        private ItemQuery FindItem(object key) {
            if (key == null) return null;
            EnsureItemKeys();
            ItemQuery query;
            return itemByKey.TryGetValue(key.ToString() ?? string.Empty, out query) ? query : null;
        }

        private WindowQuery FindWindow(object key) {
            if (key == null) return null;
            EnsureWindowKeys();
            WindowQuery query;
            return windowByKey.TryGetValue(key.ToString() ?? string.Empty, out query) ? query : null;
        }

        private void EnsureItemKeys() {
            if (itemKeysIndexed) return;
            for (int i = 0; i < items.Count; i++) {
                ItemQuery query = items[i];
                if (IsKeyed(query.Id)) itemByKey[query.Key ?? string.Empty] = query;
            }
            itemKeysIndexed = true;
        }

        private void EnsureItemPaths() {
            if (itemPathsIndexed) return;
            for (int i = 0; i < items.Count; i++) itemByPath[items[i].Path] = items[i];
            itemPathsIndexed = true;
        }

        private void EnsureWindowKeys() {
            if (windowKeysIndexed) return;
            for (int i = 0; i < windows.Count; i++) {
                WindowQuery query = windows[i];
                if (IsKeyed(query.Id)) windowByKey[query.Key ?? string.Empty] = query;
            }
            windowKeysIndexed = true;
        }

        private static bool IsKeyed(string id) {
            return id != null && id.StartsWith("key:", StringComparison.Ordinal);
        }
    }
}
