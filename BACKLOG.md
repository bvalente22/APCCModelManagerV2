# Backlog / possible future work

Candidates, not commitments. Grouped by the phase they're planned for.

## Phase: v2.1 — structural cleanup
- **De‑duplicate `LoadAPModelInstruction` and `LoadAPModelSimpleInstruction`.** The two
  instructions repeat ~600 lines of near‑identical selection‑mode and load logic; a shared
  helper ("resolve model path for the selected mode" + "load via service") means fixes land
  once instead of twice. Do this first.
- **CommunityToolkit.Mvvm `[RelayCommand]`** to replace the `async void` click handlers that
  walk the visual tree to find their instruction (`button.DataContext` already is the
  instruction). Needs `<PackageReference Include="CommunityToolkit.Mvvm" ExcludeAssets="runtime" />`
  (NINA's packages exclude analyzers) and `partial` classes.
- **Move `Options.xaml.cs` toward MVVM.** It locates controls by name via `VisualTreeHelper`
  and pushes text imperatively (~1300 lines of code‑behind). Do incrementally, e.g. the
  database‑status panel first.
- **Collapse settings/combo boilerplate** — ~30 settings properties and 8 near‑identical
  ComboBox `SelectionChanged` handlers could be reduced with a generic helper.

## Phase: later — distribution & profiles
- **Official NINA plugin listing.** Submit to NINA's plugin repository. Generate `manifest.json`
  from the built DLL with NINA's `CreateManifest.ps1` (so it can't drift from `AssemblyInfo.cs`),
  fill in the `Installer` block (download URL + checksum) and `ChangelogURL`, and check the
  manifest against NINA's schema (top‑level `ShortDescription`/`LongDescription` placement).
  Keep the plugin ID `d4e3a1c5-8f2e-4b6a-9c7d-1e5f8a9b2c3d`.
- **Release zips → GitHub Releases.** Publish each version as a GitHub Release with the zip
  attached (also gives the official listing its download URL), and stop committing
  `Current Release Version/*.zip` to git.
- **Per‑profile settings** via NINA's `PluginOptionsAccessor` instead of `Properties.Settings`
  (user.config is per Windows user, not per NINA profile — model folder and site criteria are
  really per rig). Needs a one‑time migration from the old settings and `ProfileChanged`
  handling.

## Notes
- **NINA.Plugin version:** builds cleanly against 3.2.0.9001 too, but nothing used changed —
  stay on 3.0.0.9001 until a 3.2‑only API is needed.
- `AutoCreateIfMissing` on the Load Model instructions is unused but stays: it is saved in
  existing sequence files.

## Done (for reference)
- ✅ v2.0.0.27: folder changes trigger one refresh after the folder has been quiet for 5 s
  (a .pnt still being written by APPM is never parsed half‑finished); debug‑mode pop‑ups are
  non‑blocking NINA notifications; APCC command detail logged at Debug; containers report
  invalid contained instructions; non‑AP‑mount warning logged once; 365‑day expiry fallback;
  dead code removed; release zip no longer ships the unused `.dll.config`; copyright updated
- ✅ Enable/disable (power) button in the AP Load Model / AP Model Refresh headers; reset no
  longer re‑enables a disabled container
- ✅ Cancellation no longer swallowed (stopped items were marked finished)
- ✅ Child instructions run through NINA's container strategy (error behaviours, triggers)
- ✅ No double Initialize of children; "move down" stays inside the container
- ✅ Startup scan off NINA's startup thread; Options status timer stopped on unload
- ✅ Automatic mode uses the live target dec (saved test dec only as fallback)
- ✅ AP Set Load Model Mode fails in a sequence when it can't change anything
- ✅ Removed the "Scan Folder Automatically" (AutoScanOnStartup) option — the scan always runs, in the background
- ✅ manifest.json Identifier = assembly Guid `d4e3a1c5-…` (the ID every release has shipped with)
- ✅ Repo URL fix, expiry consistency, resilient folder scan, dead‑code removal, logged catches
- ✅ `ModelDatabase` refresh thread‑safety (lock + atomic publish)
- ✅ Test Match uses the real matching methods (no divergence from selection)
- ✅ Configurable folder‑monitor poll interval (default 30 s)
- ✅ README + unit tests for the matching logic
