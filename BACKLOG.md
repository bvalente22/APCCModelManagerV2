# Backlog / possible future work

Items identified during the 2026‑05 code review that are **not** yet scheduled. These are
candidates, not commitments.

## Refactoring
- **De‑duplicate `LoadAPModelInstruction` and `LoadAPModelSimpleInstruction`** (review item
  **#4**). The two instructions repeat ~600 lines of near‑identical selection‑mode and load
  logic; a shared helper ("resolve model path for the selected mode" + "load via service")
  would mean fixes land once instead of twice. **Deferred — possible.**
- **Move `Options.xaml.cs` toward MVVM.** It currently locates controls by name via
  `VisualTreeHelper` walking and pushes text imperatively (~1300 lines of code‑behind). A
  ViewModel + data binding would remove most of it. Large effort; do incrementally, e.g. the
  database‑status panel first.
- **Collapse settings/combo boilerplate** — ~30 settings properties and 8 near‑identical
  ComboBox `SelectionChanged` handlers could be reduced with a generic helper.

## Logging
- Move the verbose `APCCCommandService` per‑command `Logger.Info` banners (the `═══` boxes)
  to `Logger.Debug` so they don't flood NINA's shared log.

## Housekeeping
- Reconcile duplicated version metadata (`manifest.json` vs `AssemblyInfo.cs`) and the
  `© 2024` copyright string.
- Decide whether `Current Release Version/*.zip` belongs in git or only as GitHub Release
  assets.

## From the 2026‑12 review (not yet done — need a decision)
- **Live target dec should win at run time.** `LoadAPModelInstruction` / `LoadAPModelSimpleInstruction`
  use `TestDeclination ?? TargetDeclination`, so a stale saved test value can beat the real target
  (templates, Target Scheduler containers). Replace the reflection probe / manual parent walk with
  `ItemUtility.RetrieveContextCoordinates(Parent)?.Coordinates?.Dec` (available since NINA 3.0).
- **`APSetLoadModelModeInstruction` never fails** (mount not connected / no container / nothing
  changed only set `LastResult`), and passes `default` instead of the sequence token. Throw
  `SequenceEntityFailedException` when running in a sequence.
- **Folder‑watcher handlers** (`ModelDatabase` ~642‑669) write into `_models` outside
  `_refreshLock` and parse files APPM may still be writing. Make them trigger a debounced
  refresh, or drop the watcher (polling already covers it). `SetupFileWatcher` lacks a
  `_disposed` check.
- **Debug‑mode `MessageBox.Show`** from sequence threads blocks unattended runs; consider
  `Notification.ShowInformation`.
- **`AutoScanOnStartup` has no effect** — the startup scan also starts folder monitoring, so it
  runs either way. Either remove the option or make "off" mean watcher‑only with a lazy scan.
- **Per‑profile settings** via `PluginOptionsAccessor` instead of `Properties.Settings`
  (user.config is per Windows user, not per NINA profile).
- **Plugin identity mismatch:** `manifest.json` Identifier ≠ assembly `[Guid]`
  (`AssemblyInfo.cs`). Matters if the plugin is ever listed in NINA's plugin repository;
  changing either changes the plugin's identity. Consider generating the manifest with
  NINA's `CreateManifest.ps1`.
- **CommunityToolkit.Mvvm** (`[RelayCommand]`) could replace the `async void` click handlers
  that walk the visual tree to find the instruction.
- **Minor:** dead code (`ModelDatabase.FindBestModel`, `PointingModel.IsExpired`,
  `APCCCommandService.VerifyAPCCCompatibility`, unused `AutoCreateIfMissing`); container
  `Validate()` ignores children's results; constructor default of 90 expiration days vs the
  documented 365; release zip ships a stale `.dll.config`.
- **NINA.Plugin version:** builds cleanly against 3.2.0.9001 too, but nothing used changed —
  stay on 3.0.0.9001 until a 3.2‑only API is needed.

## Done (for reference)
- ✅ Enable/disable (power) button in the AP Load Model / AP Model Refresh headers; reset no
  longer re‑enables a disabled container
- ✅ Cancellation no longer swallowed (stopped items were marked finished)
- ✅ Child instructions run through NINA's container strategy (error behaviours, triggers)
- ✅ No double Initialize of children; "move down" stays inside the container
- ✅ Startup scan off NINA's startup thread; Options status timer stopped on unload
- ✅ Repo URL fix, expiry consistency, resilient folder scan, dead‑code removal, logged catches
- ✅ `ModelDatabase` refresh thread‑safety (lock + atomic publish)
- ✅ Test Match uses the real matching methods (no divergence from selection)
- ✅ Configurable folder‑monitor poll interval (default 30 s)
- ✅ README + unit tests for the matching logic
