using System;
using System.Collections.Generic;

namespace MaximumUI {
    /// <summary>
    /// Caches measured layouts for a retained widget tree. Invalidate after changing
    /// widget data or layout metrics. Runtime mounts do this whenever View.Build runs.
    /// </summary>
    public sealed class LayoutCache {
        private sealed class Entry {
            public Widget Widget;
            public LayoutNode Node;
            public MuiRect Viewport;
            public bool Valid;
            public LayoutConstraints Constraints;
        }

        private readonly LayoutEngine engine;
        private readonly bool reuseNodes;
        private readonly Dictionary<string, Entry> entries = new Dictionary<string, Entry>();
        private readonly List<string> expiredPaths = new List<string>();
        private const int MaximumEntries = 256;

        public long LayoutPassCount { get; private set; }
        public long CacheHitCount { get; private set; }
        public long ArrangePassCount { get; private set; }
        public int Count { get { return entries.Count; } }

        public LayoutCache() : this(new LayoutEngine()) { }

        public LayoutCache(LayoutEngine engine) : this(engine, false) { }

        // Renderer-owned layouts never escape the render pass. Reusing their
        // storage on a rebuild removes the dominant node/list/path allocations,
        // while the public cache continues to return fresh trees after a miss.
        internal LayoutCache(LayoutEngine engine, bool reuseNodes) {
            if (engine == null) throw new ArgumentNullException("engine");
            this.engine = engine;
            this.reuseNodes = reuseNodes;
        }

        public void Invalidate() {
            if (!reuseNodes) { entries.Clear(); return; }
            expiredPaths.Clear();
            foreach (KeyValuePair<string, Entry> item in entries) {
                if (!item.Value.Valid) expiredPaths.Add(item.Key);
                else item.Value.Valid = false;
            }
            // Keep just the most recent generation for reuse. Closed popups and
            // virtual rows release their trees on the next invalidation.
            for (int i = 0; i < expiredPaths.Count; i++) entries.Remove(expiredPaths[i]);
            expiredPaths.Clear();
        }

        internal void Clear() {
            entries.Clear();
            expiredPaths.Clear();
        }

        public LayoutNode Layout(Widget widget, MuiRect viewport, string rootPath) {
            string path = rootPath ?? string.Empty;
            Entry entry;
            if (entries.TryGetValue(path, out entry) && entry.Valid && ReferenceEquals(widget, entry.Widget) &&
                entry.Viewport.Width == viewport.Width && entry.Viewport.Height == viewport.Height) {
                if (entry.Viewport.X != viewport.X || entry.Viewport.Y != viewport.Y) {
                    engine.Arrange(entry.Node, viewport);
                    entry.Viewport = viewport;
                    ArrangePassCount++;
                }
                CacheHitCount++;
                return entry.Node;
            }

            // Dynamic menus/virtual rows must not retain every path ever encountered.
            if (entry == null) {
                if (entries.Count >= MaximumEntries) entries.Clear();
                entry = new Entry();
                entries[path] = entry;
            }
            entry.Valid = false;
            if (reuseNodes && entry.Constraints == null) entry.Constraints = new LayoutConstraints(0f, 0f, 0f, 0f);
            LayoutNode node = engine.Layout(widget, viewport, path, reuseNodes ? entry.Node : null, entry.Constraints);
            LayoutPassCount++;
            entry.Widget = widget;
            entry.Node = node;
            entry.Viewport = viewport;
            entry.Valid = true;
            return node;
        }
    }
}
