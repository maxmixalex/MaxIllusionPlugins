# MaxIllusionPlugins — MaximumUI 0.5.3 integrated sandbox build

Source commit: `a88763a178505d762b9af2eefc88bf2ac47bae13`, incorporating MaximumUI 0.5.3 (PR #7).

**Build**: all 9 functional plugins, MaximumUI, Common and MaximumUIGallery compiled from this exact merged source checkout. We invoked the Roslyn C# compiler from .NET SDK 9.0.321 with the repository's NuGet-restored framework and game references; target framework net35 and individual project assembly versions were preserved. We did not splice previously published DLLs. Packaging was produced by the repository's unmodified `scripts/package.py`. The build ZIP contains 11 DLLs, INSTALL.md and LICENSE.

**Checks performed**:
- All 12 production assemblies compiled successfully.
- ZIP CRC/integrity and 11 expected DLLs verified; `packages.json` records the source commit.
- 24 Python packaging/UI validation checks passed.
- HSControl 2,231 state-machine and 453 Aibu assertions passed; LoveJuice 52 checks; FemboyMode production-hook stub regression passed; MultiTeamH 60 tests; Accessory/Clothing 56 tests; PluginCore 80 tests.
- MaximumUI headless runner: seven initial regression areas passed, and six remaining areas (plugin editor, embedded UI, inline dialogs, semantics, collection and render/layout performance) passed separately. The full runner could **not** be certified: the Alpine sandbox's .NET runtime uses invariant-culture defaults even for de-DE, so NumericInputTests decimal comma tests fail there.
- Native MaximumUI Preview exporter compiled and exported **461 SVG snapshots with zero geometry errors**. Without Pango, the typography backend used deterministic estimates and reported 95 text review items. Full raster/font review is **not** claimed.

**Not performed**: GitHub Actions end-to-end workflow on this merged commit, physical game/Unity E2E. Neither should be inferred from compilation or headless tests.

**SHA-256**: `9cbff19e183545cede65f9f7e3e0a81cf17d74cf57b6a9d0a4551d9a892d068f` (529,823 bytes).
**Git blob**: `06d2d10fcd7d8862a6110e8ba019e8995ffc38c7`.

The binary ZIP lives only on this separate `builds/` branch, not in the plugin development PR.
