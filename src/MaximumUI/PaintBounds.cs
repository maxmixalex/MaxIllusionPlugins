using System;

namespace MaximumUI {
    internal static class PaintBounds {
        // Conservative rejection only. Unknown/non-finite geometry is left to
        // Unity, and touching edges are retained for antialiasing at the clip.
        internal static bool Intersects(MuiRect clip, MuiRect bounds) {
            if (!Finite(clip.X) || !Finite(clip.Y) || !Finite(clip.Right) || !Finite(clip.Bottom) ||
                !Finite(bounds.X) || !Finite(bounds.Y) || !Finite(bounds.Right) || !Finite(bounds.Bottom)) return true;
            if (clip.Width <= 0f || clip.Height <= 0f) return false;
            if (bounds.Width < 0f || bounds.Height < 0f) return true;
            return bounds.Right >= clip.X && bounds.X <= clip.Right && bounds.Bottom >= clip.Y && bounds.Y <= clip.Bottom;
        }

        internal static MuiRect Line(MuiVec2 a, MuiVec2 b, float thickness) {
            float bleed = Math.Max(1f, thickness) * 0.5f;
            float left = Math.Min(a.X, b.X) - bleed;
            float top = Math.Min(a.Y, b.Y) - bleed;
            return new MuiRect(left, top, Math.Abs(a.X - b.X) + bleed * 2f, Math.Abs(a.Y - b.Y) + bleed * 2f);
        }

        private static bool Finite(float value) { return !float.IsNaN(value) && !float.IsInfinity(value); }
    }
}
