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

## Done (for reference)
- ✅ Repo URL fix, expiry consistency, resilient folder scan, dead‑code removal, logged catches
- ✅ `ModelDatabase` refresh thread‑safety (lock + atomic publish)
- ✅ Test Match uses the real matching methods (no divergence from selection)
- ✅ Configurable folder‑monitor poll interval (default 30 s)
- ✅ README + unit tests for the matching logic
