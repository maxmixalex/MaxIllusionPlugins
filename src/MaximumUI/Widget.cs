using System.Collections;
using System.Collections.Generic;

namespace MaximumUI {
    public abstract class Widget : IEnumerable {
        private readonly WidgetChildren children = new WidgetChildren();
        private static long topologyRevision;
        internal static long TopologyRevision { get { return topologyRevision; } }
        internal long DialogTopologyRevision = -1;
        internal bool DialogTopologyPresent;
        internal int DialogVisibleChildIndex = -1;
        internal void ObserveTopology() { children.ObserveTopology(); }
        private object identityKey;
        private string identityKeyText;
        private string identityKeyId;
        private string identityPath;
        private string identityPathId;
        private string identityTypeName;

        public object Key;
        public bool Enabled = true;
        public bool Focusable = true;
        public bool HasDefaultFocus;
        public bool RequestFocus;
        public readonly LayoutHints Layout = new LayoutHints();
        public string TooltipText;
        public Widget ContextMenuContent;

        protected Widget()
            : this(null) {
        }

        protected Widget(object key) {
            Key = key;
        }

        public IList<Widget> Children {
            get { return children; }
        }

        internal string IdentityKeyText {
            get {
                RefreshIdentityKey();
                return identityKeyText;
            }
        }

        private void RefreshIdentityKey() {
            if (object.ReferenceEquals(identityKey, Key)) return;
            identityKey = Key;
            identityKeyText = Key == null ? null : Key.ToString();
            identityKeyId = Key == null ? null : "key:" + identityKeyText;
        }

        internal string IdentityTypeName {
            get { return identityTypeName ?? (identityTypeName = GetType().Name); }
        }

        internal string Identity(string path) {
            // Keys are stable identifiers, not mutable display values.
            RefreshIdentityKey();
            return Key != null ? identityKeyId : PathIdentity(path);
        }

        internal string PathIdentity(string path) {
            path = path ?? string.Empty;
            if (identityPathId == null || !string.Equals(identityPath, path, System.StringComparison.Ordinal)) {
                identityPath = path;
                identityPathId = "path:" + path;
            }
            return identityPathId;
        }

        public void Add(Widget child) {
            if (child == null || child is EmptyWidget) return;

            Fragment fragment = child as Fragment;
            if (fragment != null) {
                for (int i = 0; i < fragment.Children.Count; i++) {
                    Add(fragment.Children[i]);
                }
                return;
            }

            children.Add(child);
        }

        public IEnumerator GetEnumerator() {
            return children.GetEnumerator();
        }

        // Children is a public mutable IList, so mutations must invalidate
        // structural caches even when callers bypass Widget.Add. Allocate the
        // backing List only for containers (or callers requesting an enumerator).
        private sealed class WidgetChildren : IList<Widget> {
            private static readonly List<Widget> Empty = new List<Widget>(0);
            private List<Widget> items;
            private bool topologyObserved;

            internal void ObserveTopology() { topologyObserved = true; }

            private List<Widget> Storage {
                get { return items ?? (items = new List<Widget>()); }
            }

            public int Count { get { return items == null ? 0 : items.Count; } }
            public bool IsReadOnly { get { return false; } }

            public Widget this[int index] {
                get { return (items ?? Empty)[index]; }
                set {
                    if (items == null) throw new System.ArgumentOutOfRangeException("index");
                    items[index] = value;
                    Changed();
                }
            }

            public void Add(Widget item) { Storage.Add(item); Changed(); }
            public void Insert(int index, Widget item) { Storage.Insert(index, item); Changed(); }

            public bool Remove(Widget item) {
                if (items == null || !items.Remove(item)) return false;
                Changed();
                return true;
            }

            public void RemoveAt(int index) {
                if (items == null) throw new System.ArgumentOutOfRangeException("index");
                items.RemoveAt(index);
                Changed();
            }

            public void Clear() {
                if (items == null) return;
                bool changed = items.Count != 0;
                items.Clear();
                if (changed) Changed();
            }

            public bool Contains(Widget item) { return items != null && items.Contains(item); }
            public int IndexOf(Widget item) { return items == null ? -1 : items.IndexOf(item); }
            public void CopyTo(Widget[] array, int arrayIndex) { (items ?? Empty).CopyTo(array, arrayIndex); }
            public List<Widget>.Enumerator GetEnumerator() { return Storage.GetEnumerator(); }
            IEnumerator<Widget> IEnumerable<Widget>.GetEnumerator() { return GetEnumerator(); }
            IEnumerator IEnumerable.GetEnumerator() { return GetEnumerator(); }

            private void Changed() {
                // Building a new, as-yet unobserved tree cannot invalidate any
                // existing cache. Every descendant of a cached-absent root was
                // observed during its scan; insertion into an observed parent
                // invalidates before a newly attached subtree can be reused.
                if (topologyObserved) unchecked { topologyRevision++; }
            }
        }
    }
}
