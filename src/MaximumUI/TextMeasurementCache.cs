using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace MaximumUI {
    // Shared by the native width and wrapped-height paths. The caller validates
    // mutable font/style inputs before using this cache. Both entry and text
    // budgets matter: a small number of log messages can contain megabytes.
    internal sealed class TextMeasurementCache {
        internal const int MaximumEntries = 2048;
        internal const int MaximumCharacters = 131072;
        internal const int MaximumTextLength = 2048;

        private struct Key : IEquatable<Key> {
            internal object Style;
            internal string Text;
            internal float Width;
            internal bool WrappedHeight;

            public bool Equals(Key other) {
                return ReferenceEquals(Style, other.Style) && Width == other.Width &&
                    WrappedHeight == other.WrappedHeight && string.Equals(Text, other.Text, StringComparison.Ordinal);
            }
            public override bool Equals(object obj) { return obj is Key && Equals((Key)obj); }
            public override int GetHashCode() {
                unchecked {
                    int hash = Style == null ? 0 : RuntimeHelpers.GetHashCode(Style);
                    hash = hash * 31 + Text.GetHashCode();
                    hash = hash * 31 + Width.GetHashCode();
                    return hash * 31 + (WrappedHeight ? 1 : 0);
                }
            }
        }

        private readonly Dictionary<Key, MuiVec2> values = new Dictionary<Key, MuiVec2>();
        private int characters;
        internal int Count { get { return values.Count; } }
        internal int RetainedCharacters { get { return characters; } }

        internal bool TryGet(object style, string text, float width, bool height, out MuiVec2 size) {
            text = text ?? string.Empty;
            if (text.Length > MaximumTextLength || float.IsNaN(width) || float.IsInfinity(width)) {
                size = new MuiVec2();
                return false;
            }
            return values.TryGetValue(new Key { Style = style, Text = text, Width = width, WrappedHeight = height }, out size);
        }

        internal void Store(object style, string text, float width, bool height, MuiVec2 size) {
            text = text ?? string.Empty;
            if (text.Length > MaximumTextLength || float.IsNaN(width) || float.IsInfinity(width)) return;
            Key key = new Key { Style = style, Text = text, Width = width, WrappedHeight = height };
            if (values.ContainsKey(key)) { values[key] = size; return; }
            // Oversized stable lists keep their already warm metrics; an LRU
            // or FIFO cycle larger than the budget would miss on every label.
            if (values.Count >= MaximumEntries || characters + text.Length > MaximumCharacters) return;
            values.Add(key, size);
            characters += text.Length;
        }

        internal void Clear() {
            values.Clear();
            characters = 0;
        }
    }
}
