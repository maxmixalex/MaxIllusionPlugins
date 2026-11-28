using System;
using System.Collections.Generic;

namespace MaximumUI {
    internal interface IDeferredActionOwner {
        bool CanInvoke(int epoch);
        void OnInvoked();
    }

    internal sealed class DeferredActions {
        private struct Entry {
            public Action Action;
            public IDeferredActionOwner Owner;
            public int Epoch;
        }

        private List<Entry> pending = new List<Entry>();
        private List<Entry> executing = new List<Entry>();
        private bool flushing;
        public int Count { get { return pending.Count; } }

        public void Add(Action action) { Add(action, null, 0); }

        internal void Add(Action action, IDeferredActionOwner owner, int epoch) {
            if (action != null) pending.Add(new Entry { Action = action, Owner = owner, Epoch = epoch });
        }

        public void Flush(Action<Exception> report) {
            if (flushing || pending.Count == 0) return;
            List<Entry> swap = executing;
            executing = pending;
            pending = swap;
            flushing = true;
            try {
                for (int i = 0; i < executing.Count; i++) {
                    Entry entry = executing[i];
                    try {
                        if (entry.Owner != null && !entry.Owner.CanInvoke(entry.Epoch)) continue;
                        try { entry.Action(); }
                        finally { if (entry.Owner != null) entry.Owner.OnInvoked(); }
                    }
                    catch (Exception ex) { if (report != null) report(ex); }
                }
            } finally {
                executing.Clear();
                flushing = false;
            }
        }
    }
}
