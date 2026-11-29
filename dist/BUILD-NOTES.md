# MaxIllusionPlugins sandbox build

Source commit: `a88763a178505d762b9af2eefc88bf2ac47bae13` (MaximumUI 0.5.3 merged via PR #7).

Build method: SDK 9.0.321 Roslyn C# compiler directly; net35 framework references and repository-restored NuGet project references; production `.csproj` assembly versions preserved. All nine functional plugin DLLs, the MaximumUI shared DLL, and Common DLL were compiled from this same source checkout, not combined from different GitHub Actions runs. The repository's `scripts/package.py` created the ZIP.

Validated: compilation of all production projects and MaximumUIGallery; ZIP CRC integrity; 24 Python packaging/UI validation tests passed. Game E2E and full GitHub Actions UI screenshot/benchmark pipeline **not** certified by this sandbox build.

SHA-256: `9cbff19e183545cede65f9f7e3e0a81cf17d74cf57b6a9d0a4551d9a892d068f`

The ZIP is 529,823 bytes and contains 9 functional plugins + MaximumUI.dll + MaxIllusionPlugins.Common.dll, plus INSTALL.md and LICENSE. It is stored on this separate builds branch so the feature branch and its SDK are unchanged.
