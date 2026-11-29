"""Guard the visual atlas's measured layout from the 0.1.0 overflow regression."""
from pathlib import Path
import re
import unittest

ROOT = Path(__file__).resolve().parents[2]
CODE = (ROOT / "src/KeybindAtlas/AtlasOverlayUI.cs").read_text(encoding="utf-8")


def rows(name):
    start = CODE.index(f"private static readonly string[][] {name}")
    end = CODE.index("};", start)
    snippet = CODE[start:end]
    return [re.findall(r'"([^"]+)"', row)
            for row in re.findall(r"new\[\]\s*\{([^{}]+)\}", snippet, re.S)]


class KeybindAtlasGeometryTests(unittest.TestCase):
    def test_main_keycaps_do_not_overflow_or_overlap_detail_rail(self):
        main = rows("MainRows")
        self.assertEqual(len(main), 6)
        self.assertGreaterEqual(sum(map(len, main)), 65)
        right_edge = 27 + 850
        left = 41
        unit = 45
        gap = 4
        for row in main:
            x = left
            for item in row:
                name, *w = item.split(":")
                width = float(w[0]) * unit if w else unit
                self.assertGreaterEqual(width, 45, name)
                self.assertLessEqual(x + width, right_edge - 10,
                                     f"key '{name}' would run into the detail rail")
                x += width + gap

    def test_labeled_callouts_live_outside_keyboard_and_sidebar(self):
        self.assertIn("Rect(43f + column * 207f,", CODE)
        self.assertIn("top ? 121f : 549f, 195f, 53f", CODE)
        top_bottom = 121 + 53
        keyboard_top = 200
        keyboard_bottom = 200 + 326
        lower_top = 549
        last_label_right = 43 + 3 * 207 + 195
        sidebar_left = 900
        self.assertLess(top_bottom, keyboard_top)
        self.assertGreater(lower_top, keyboard_bottom)
        self.assertLess(last_label_right, sidebar_left)

    def test_main_view_is_visual_not_an_unbounded_virtual_list(self):
        self.assertIn('GUI.matrix=Matrix4x4.TRS', CODE)
        self.assertIn("DrawCallouts(m);", CODE)
        self.assertIn("new GUIContent", CODE)
        self.assertNotIn("new VirtualList", CODE)
        self.assertIn("calloutPage * 8", CODE)

    def test_repaint_does_not_allocate_one_tooltip_and_closure_per_key(self):
        self.assertIn("focusedKeys.Contains(shape.Code)", CODE)
        self.assertIn("keyContents.TryGetValue(shape.Code", CODE)
        self.assertIn("private void CacheKey(KeyShape key)", CODE)
        self.assertIn("calloutMatches[start + i]", CODE)
        self.assertNotIn("focused.Exists(", CODE)
        self.assertNotIn('new GUIContent("", tooltip ??', CODE)
        self.assertNotIn("CalloutBindings(", CODE)

    def test_filtered_sidebar_and_unknown_modifiers_are_safe(self):
        self.assertIn("List<AtlasBinding> matching = sidebarMatches;", CODE)
        self.assertIn("!matching.Contains(bsel)", CODE)
        self.assertIn('m.DraftMask < 0', CODE)
        self.assertIn('"保留原有特殊修饰键"', CODE)
        self.assertIn('m.ChangeMask(0)', CODE)

    def test_gallery_moves_only_old_default_f10(self):
        gallery = (ROOT / "src/MaximumUIGallery/MaximumUIGalleryPlugin.cs").read_text(
            encoding="utf-8"
        )
        self.assertIn('new KeyboardShortcut(KeyCode.Insert)', gallery)
        self.assertIn('shortcut.Value.MainKey == KeyCode.F10', gallery)
        self.assertIn('Moved old Gallery F10 binding to Insert', gallery)
        self.assertIn("Config.Save();", gallery)


if __name__ == "__main__":
    unittest.main()
