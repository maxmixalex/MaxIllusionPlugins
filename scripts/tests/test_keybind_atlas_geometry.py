"""Prevent KeybindAtlas from silently replacing MaximumUI with custom Unity OnGUI."""
from pathlib import Path
import re
import unittest

ROOT = Path(__file__).resolve().parents[2]
VIEW_PATH = ROOT / "src/KeybindAtlas/AtlasMaximumUIView.cs"
PLUGIN_PATH = ROOT / "src/KeybindAtlas/KeybindAtlasPlugin.cs"
VIEW = VIEW_PATH.read_text(encoding="utf-8")
PLUGIN = PLUGIN_PATH.read_text(encoding="utf-8")


class KeybindAtlasMaximumUITests(unittest.TestCase):
    def test_all_controls_belong_to_maximumui(self):
        self.assertIn("class AtlasMaximumUIView : View", VIEW)
        for typename in (
            "Window", "HStack", "VStack", "ScrollView", "VirtualList",
            "SearchBox", "ComboBox", "Button", "Label"
        ):
            self.assertRegex(VIEW, r"new\s+" + typename + r"(?:<[^>]+>)?\s*\(")
        self.assertNotIn("GUI.Button(", VIEW)
        self.assertNotIn("GUI.Label(", VIEW)
        self.assertNotIn("GUI.TextField(", VIEW)
        self.assertNotIn("GUI.DrawTexture(", VIEW)
        self.assertNotIn("GUI.matrix", VIEW)
        self.assertFalse((ROOT / "src/KeybindAtlas/AtlasOverlayUI.cs").exists())

    def test_maximumui_owns_lifecycle_and_input(self):
        self.assertIn("MaximumUIRuntime.Mount(MountId, view", PLUGIN)
        self.assertIn("MaximumUIRuntime.SetVisible(MountId, true)", PLUGIN)
        self.assertIn("MaximumUIRuntime.SetVisible(MountId, false)", PLUGIN)
        self.assertIn("MaximumUIRuntime.MarkDirty(view)", PLUGIN)
        self.assertIn("MaximumUIRuntime.Unmount(MountId)", PLUGIN)
        self.assertNotIn("void OnGUI(", PLUGIN)
        self.assertNotIn("AtlasOverlayUI", PLUGIN)

    def test_native_keyboard_geometry_has_safe_width(self):
        self.assertIn("new ScrollView(\"atlas-keyboard-scroll\")", VIEW)
        self.assertIn("board.Width(KeyboardWidth)", VIEW)
        unit = float(re.search(r"KeyUnit\s*=\s*(\d+)f", VIEW).group(1))
        gap = float(re.search(r"KeyGap\s*=\s*(\d+)f", VIEW).group(1))
        width = float(re.search(r"KeyboardWidth\s*=\s*(\d+)f", VIEW).group(1))
        for row_source in ("MainRows", "ExtraRows"):
            start = VIEW.index(f"private static readonly string[][] {row_source}")
            end = VIEW.index("};", start)
            snippet = VIEW[start:end]
            rows = re.findall(r"new\[\]\s*\{([^{}]+)\}", snippet, re.S)
            self.assertGreaterEqual(len(rows), 5)
            for row in rows:
                keys = re.findall(r'"([^"]+)"', row)
                self.assertTrue(keys)
                total = sum((float(key.rsplit(":", 1)[1])
                             if ":" in key else 1.0) * unit for key in keys)
                total += (len(keys) - 1) * gap
                self.assertLessEqual(total, width,
                                     f"{row_source}: {keys!r} exceed viewport")

    def test_explicit_save_and_modifier_preservation(self):
        self.assertIn("m.Apply", VIEW)
        self.assertIn("m.Cancel", VIEW)
        self.assertIn("m.DraftMask < 0", VIEW)
        self.assertIn("原样保留", VIEW)
        self.assertIn("atlas-details-scroll", VIEW)
        self.assertIn("keyboard.Layout.ExpandWidth = false", VIEW)
        self.assertIn("details.Layout.ExpandWidth = false", VIEW)
        self.assertIn("detail.Layout.ExpandWidth = false", VIEW)
        self.assertNotIn("完整列表请切换至", VIEW)
        self.assertIn("screenHeight < 650", VIEW)
        self.assertIn("minWidth: narrow ? 560f : 900f", VIEW)
        self.assertIn("minHeight: narrow ? 420f : 580f", VIEW)
        self.assertNotIn("total == 0 ? ButtonVariant.Quiet", VIEW)
        self.assertIn("ShortText(", VIEW)
        self.assertIn("filtered.Contains(selected)", VIEW)

    def test_koikatsu_context_and_real_view_previews(self):
        plugin = PLUGIN
        preview_file = (ROOT / "tests/MaximumUI.Preview/PluginPreviewScenes.cs").read_text(encoding="utf-8")
        project = (ROOT / "tests/MaximumUI.Preview/MaximumUI.Preview.csproj").read_text(encoding="utf-8")
        self.assertIn("RuntimeContext()", plugin)
        self.assertNotIn("Screen.width", VIEW)
        self.assertNotIn("Screen.height", VIEW)
        self.assertIn("UpdateViewport()", plugin)
        self.assertIn("includeOffline && Directory.Exists", (
            ROOT / "src/KeybindAtlas/AtlasScanner.cs"
        ).read_text(encoding="utf-8"))
        self.assertIn("AtlasRules.MaximumRisk(scope, entry)", (
            ROOT / "src/KeybindAtlas/AtlasViewModel.cs"
        ).read_text(encoding="utf-8"))
        self.assertIn("UnityEngine.SceneManagement.SceneManager.GetActiveScene()", plugin)
        self.assertIn("Theme = MaximumTheme.MetroDark", plugin)
        self.assertNotIn("Time.unscaledTime >= nextScan", plugin)
        self.assertIn("if (!ShowOffline && !entry.IsLoaded) continue", (
            ROOT / "src/KeybindAtlas/AtlasViewModel.cs"
        ).read_text(encoding="utf-8"))
        for name in ("loaded", "list", "offline", "editing", "narrow"):
            self.assertIn('KeybindAtlasFixture("' + name + '")', preview_file)
        self.assertIn("AtlasMaximumUIView.cs", project)
        self.assertIn("AtlasRules.cs", project)
        self.assertIn("AtlasViewModel.cs", project)

    def test_gallery_retains_user_requested_insert_default(self):
        gallery = (ROOT / "src/MaximumUIGallery/MaximumUIGalleryPlugin.cs").read_text(encoding="utf-8")
        self.assertIn("new KeyboardShortcut(KeyCode.Insert)", gallery)
        self.assertIn("shortcut.Value.MainKey == KeyCode.F10", gallery)


if __name__ == "__main__":
    unittest.main()
