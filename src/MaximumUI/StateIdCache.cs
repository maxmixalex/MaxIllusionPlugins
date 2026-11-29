using System;
using System.Collections.Generic;

namespace MaximumUI {
    internal sealed class StateIdCache {
        // Bound identities independently of the handful of state roles each
        // widget uses. A window, for example, has window/drag/resize state IDs.
        internal const int MaximumEntries = 2048;
        internal const int MaximumCharacters = 131072;
        private const int MaximumIdentityLength = 2048;

        private sealed class Identity {
            internal string FirstSuffix, FirstValue;
            internal string SecondSuffix, SecondValue;
            internal string ThirdSuffix, ThirdValue;
            internal string FourthSuffix, FourthValue;

            internal string Find(string suffix) {
                if (string.Equals(FirstSuffix, suffix, StringComparison.Ordinal)) return FirstValue;
                if (string.Equals(SecondSuffix, suffix, StringComparison.Ordinal)) return SecondValue;
                if (string.Equals(ThirdSuffix, suffix, StringComparison.Ordinal)) return ThirdValue;
                return string.Equals(FourthSuffix, suffix, StringComparison.Ordinal) ? FourthValue : null;
            }

            internal bool Full { get { return FourthValue != null; } }
            internal void Add(string suffix, string value) {
                if (FirstValue == null) { FirstSuffix = suffix; FirstValue = value; }
                else if (SecondValue == null) { SecondSuffix = suffix; SecondValue = value; }
                else if (ThirdValue == null) { ThirdSuffix = suffix; ThirdValue = value; }
                else { FourthSuffix = suffix; FourthValue = value; }
            }
        }

        private readonly Dictionary<string, Identity> keyed = new Dictionary<string, Identity>(StringComparer.Ordinal);
        private readonly Dictionary<string, Identity> paths = new Dictionary<string, Identity>(StringComparer.Ordinal);
        private string currentMount;
        private string keyedPrefix;
        private string pathPrefix;
        private int characters;
        internal int Count { get { return keyed.Count + paths.Count; } }
        internal int RetainedCharacters { get { return characters; } }

        internal string Get(string mount, bool hasKey, string identity, string suffix) {
            mount = mount ?? string.Empty;
            identity = identity ?? string.Empty;
            suffix = suffix ?? string.Empty;
            if (mount.Length > MaximumIdentityLength) {
                // Extremely long external IDs bypass prefix retention as well
                // as entry retention. Keep the four-string concat overload.
                return string.Concat(mount, hasKey ? ":key:" : ":path:", identity, ":" + suffix);
            }
            if (keyedPrefix == null || !string.Equals(currentMount, mount, StringComparison.Ordinal)) {
                currentMount = mount;
                keyedPrefix = mount + ":key:";
                pathPrefix = mount + ":path:";
                keyed.Clear(); paths.Clear();
                characters = currentMount.Length + keyedPrefix.Length + pathPrefix.Length;
            }
            Dictionary<string, Identity> lookup = hasKey ? keyed : paths;
            Identity entry;
            bool cache = mount.Length + identity.Length + suffix.Length <= MaximumIdentityLength;
            if (cache && lookup.TryGetValue(identity, out entry)) {
                string found = entry.Find(suffix);
                if (found != null) return found;
            } else entry = null;
            // The four-string overload allocates only the final ID. In
            // particular, saturated caches do not allocate a params array or
            // another temporary "key:"/"path:" identity on every GUI event.
            string value = string.Concat(hasKey ? keyedPrefix : pathPrefix, identity, ":", suffix);
            if (!cache || (entry != null && entry.Full)) return value;
            int retained = suffix.Length + value.Length + (entry == null ? identity.Length : 0);
            if (characters + retained > MaximumCharacters) return value;
            if (entry == null) {
                if (Count >= MaximumEntries) return value;
                entry = new Identity();
                lookup.Add(identity, entry);
            }
            // Preserve warm identities when an oversized control sequence
            // cycles. Four inline roles avoid an allocation/hash per role and
            // keep state memory bounded for arbitrary external suffixes.
            entry.Add(suffix, value);
            characters += retained;
            return value;
        }
    }
}
