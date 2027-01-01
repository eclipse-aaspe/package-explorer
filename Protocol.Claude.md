# Protocol of work with Claude

## 2026-12-30

Goal 1: make the display of MAUI contents faster. Today: measuring and choosing an approach, no optimization yet.

### Done

* Added timing for each display pass of the element panel (branch `MIHO/MauiExplorerClaude1`, not committed):
  * new: `maui-src/MauiExplorer/UtilsDebug/RenderTiming.cs`; `RenderTiming.Enabled = false` turns it off
  * calls in `DispEditAasxEntityMaui.xaml.cs` and `MainPage.xaml.cs`; rendering itself is unchanged
* Results are appended to `render-timing-2.csv` in the app data folder of the MAUI Explorer (first version: `render-timing.csv`). Debug and Release write to the same file.
* Debug and Release build with 0 errors.

### Measurements

Submodel "Nameplate" with 485 MAUI elements, edit mode, median of 6 repeat displays, in ms:

| Phase | Release | Debug | Debug + debugger |
|---|---|---|---|
| 1. Build AnyUI tree | 1 | 5 | 1 |
| 2. Create MAUI controls | 19 | 17 | 23 |
| 3. Layout until visible | 402 | 386 | 505 |
| Total from selection | 429 | 418 | 597 |

Same Submodel, enlarged step by step, Release, in ms:

| MAUI elements | Attach controls | Layout | Phase 3 |
|---|---|---|---|
| 497 | 187 | 222 | 409 |
| 958 | 414 | 612 | 1027 |
| 1464 (median of 5) | 636 | 1365 | 1989 |

### Findings

* The felt 1-2 s are confirmed: about 2.1 s from click to visible with 1464 elements.
* Almost all of the time is phase 3 (attaching and layout). AnyUI and AasxPackageLogic hardly matter.
* Debug without debugger is as fast as Release; the debugger adds about 40 %.
* The click handling of the tree takes only 11-29 ms.
* Layout time grows faster than the number of elements.
* After selecting the large "Nameplate", the rows in view held only 375 of 1464 elements.
* Each edit rebuilds the whole page.
* Single rows are very large (up to 627 elements). Causes in the code: bordered boxes, and language lists and key lists, which are one grid each.

### Virtualizing list

* MAUI 11 has a new Windows handler for `CollectionView`, based on WinUI `ItemsRepeater`, on by default. The installed version 11.0.20 contains it.
* The earlier `CollectionView` attempt was committed when the project used MAUI 9.0.120, so with the old handler. It was probably dropped because the scroll position could not be restored, especially with big boxes (from memory, not certain).
* A list only virtualizes whole rows, so large rows must be split.
* No published performance figures for Windows were found, nor documentation on very uneven rows. Therefore: prototype first.
* Alternatives: VirtualListView (Redth), MPowerKit VirtualizeListView, or loading the existing view row by row.

### Proposed next steps (not yet confirmed)

* A. Prototype with `CollectionView` behind a switch, MAUI code only, tested with "Floating labels" off. Continue only if:
  1. after an edit, the same row is at the top again
  2. scrolling does not jump noticeably
  3. typed text survives scrolling away and back
  4. the large page is visible in under about 0.5 s
* B. If A succeeds: heading-style sections instead of boxes, and one grid per language/key entry, switched on by MAUI only.
* If A fails: try VirtualListView, then loading row by row.

Compromises under discussion: no frames around groups, fixed width for the language column, scroll position exact to one row only, cursor may be lost when its field scrolls far away.

### Open points

* `maui-src/.gitignore` excludes `maui-src/FunctionZero.Maui.Controls`, although it contains own changes (marked "HOMI") and MauiExplorer needs it to build.

## 2026-12-31

Goal 1: two prototypes built and tested in Release. A (virtualized list) is dropped, B (keep unchanged controls) works well for editing. Nothing is committed.

### Prototype A: virtualized `CollectionView` (removed again)

* Exact scroll restore works technically on Windows (row index + offset inside the row, native `ScrollViewer.ChangeView`): error 0 pixels in the completed passes.
* Selecting the large "Nameplate" was faster (0.35-0.5 s, first display 0.7-0.8 s), but edits in the middle or near the end mostly took 2.0-2.4 s, because one row alone has about 630 elements.
* Observed: blank areas while scrolling; Enter moved the scroll position to the top ("Floating labels" on); a rectangle around the edited region ("Floating labels" off). Likely cause, not proven: the list row takes the keyboard focus.
* The display of `AssetInformation` became slower during use (from 85-140 to 205-320 ms).

### Question: repeated measuring

* In the old view, each row is measured once per display. There are no repeated sizing cycles to switch off; the number of elements is the cost (about 1.4 ms each).

### Prototype B: keep unchanged controls

* Switch: environment variable `AASPE_KEEP_CONTROLS=1`. Without it, the old view is used.
* The AnyUI tree is built anew each time (a few ms) and compared with the displayed one. Only differences get new controls; kept controls get the new callbacks.
* Another element: the rows in view are created first, the others follow step by step. The scroll position is remembered per element.
* New files in `maui-src/MauiExplorer`: `AnyUi/AnyUiMauiReconciler.cs`, `MainWindow/KeptRowsPresenter.cs`, `MainWindow/MeasuredRowView.cs`. AnyUI, AasxPackageLogic, WPF and Blazor are unchanged.
* A temporary self-test in the app (removed again) passed with "Floating labels" on and off: after insert, delete and move, edits went to the right entry; scroll position identical after edits and after switching.

Measurements of the user test, "Nameplate" with 1463-1633 MAUI elements, in ms (old view: 1880-2190 for each edit or selection):

| Action | Median | Range |
|---|---|---|
| Edit (22 passes) | 96 | 5-232 |
| Switch to "Nameplate", visible (10 passes) | 370 | 172-1439 |
| Switch to "Nameplate", all rows created | 2825 | 2093-2903 |
| Switch to `AssetInformation`, visible (5 passes) | 163 | 156-473 |

User observations:

* Editing texts, adding/deleting language entries and value list pairs: very smooth and fast, no flickering.
* Switching between "Nameplate" and `AssetInformation` still lags noticeably; sometimes the screen freezes a little.
* An element shown for the first time starts at the top. Desired: the scroll position stays roughly the same when switching between elements, as in the past, to compare and edit properties across elements.

### Findings

* Remaining lag: when switching, all controls of the page are created again, for "Nameplate" 2-3 s of work on the UI thread. The largest box is created in one piece. This probably explains the freezes.
* Undo has no function in MAUI: `CallUndoChanges` always returns false.
* In the self-test, displaying an AAS itself failed with a `NullReferenceException`, called from `DispEditHelperEntities.cs:1578`. Not yet confirmed by a manual click.

### Proposed next steps (not yet confirmed)

1. Carry the scroll position over to the next element.
2. Keep the controls of the last displayed pages, so that returning to them does not create them again.
3. Create large boxes in smaller steps.

### Prototype B, second step: carry over the scroll position, keep pages

Steps 1 and 2 of the proposal above were confirmed and implemented; step 3 (large boxes in smaller steps) is still open.

* **Scroll position:** carried over to the next element, also when it is displayed for the first time. This replaces the position per element. A short page shows its end, but the position chosen by the user is not lost. If the user scrolls on the next element, the new position applies.
* **Keep pages:** the controls of the last displayed elements stay in memory as hidden pages. When returning, they are compared with the new AnyUI tree and only differences are updated, as for an edit. All pages are dropped when another package is loaded. Plugin panels are not kept.
* **Options** in `src/AasxPackageLogic/Options.cs`, replacing the environment variable `AASPE_KEEP_CONTROLS`:

| Option | Default | Effect |
|---|---|---|
| `MauiKeepControls` | `false` | keep unchanged controls, carry over the scroll position |
| `MauiKeepPages` | `5` | number of previous elements kept in memory, 0 = off |

* MAUI reads the options only from `MauiExplorer.options.json` in its app data folder; command line arguments are ignored.
* All code by Claude is tagged with `// CLAUDE` (new files: `// CLAUDE: whole file`). This applies to future code as well.
* Timings are appended to `render-timing-6.csv`, with new columns for the kind of display (new, same, returned), the number of kept pages and the memory.

Automatic self-test in the app (Release, test code removed again), run with 5 and with 0 kept pages. All checks passed: scroll position carried over in all cases, edits on a returned page go to the right entry, also if the data was changed while the page was hidden.

Measurements of the self-test with 5 kept pages, in ms:

| Action | Visible | All rows created |
|---|---|---|
| "Nameplate" (1423 elements), new | 444-634 | 1788-2095 |
| "Nameplate", returned (3 passes) | 219-403 | 105-279 |
| `AssetInformation`, new / returned | 118 / 53 | 85 / 24 |
| "ContactInformations", new / returned | 229-278 / 75 | 268-400 / 36 |

("All rows created" can be shorter than "visible", because the frame is rendered afterwards.)

* Memory of the app: 320-350 MB at the end of both runs, so no extra use by the kept pages was seen.
* Debug and Release build with 0 errors and no new warnings. The final build without test code was not started by Claude.

## 2027-01-01

* The user committed the work of both days via Visual Studio (`8be5c01e`).
* Left out: `backup/backup000.aasx`, probably an automatic backup of the app (option `BackupDir`).

### Open points

* User test of the second step (compare Submodels at the same scroll position, edit after switching back, watch for freezes).
* The first display of a large element still takes about 2 s until all rows are created and can freeze briefly; also when returning after more than 5 other elements. Possible next step: create large boxes in smaller steps.
* Before merging to `main`: set `RenderTiming.Enabled = false`.
* Plugin panels, Android and iOS are not tested with `MauiKeepControls`.
* Undo in MAUI and the possible error on the AAS page (see findings of 2026-12-31) are not changed.

### Documentation

* New file `KeepMauiRows.Claude.md`: idea of keeping MAUI rows, 5 possible problems with debugging and fixes, rules for new render records.
* Found by reading the code while writing it, not tested and not changed:
  * Resizing the window while a short page shows its end can be taken as a scroll of the user; the former position would be lost.
  * Kept pages are dropped when the main package changes, but not when only the auxiliary package changes.

### Both weak points fixed

* **Resizing the window:** the position is now checked at each scroll event (`NotePosition` in `KeptRowsPresenter.cs`), not only when displaying. If the page is at its end and too short for the wanted position, the wanted position is kept. Side effect: scrolling to the very end of a short page does not change the wanted position, if this is further down.
* **Auxiliary package:** kept pages are also dropped when the auxiliary package changes, and also if nothing is selected (`PrepareKeptRows` in `DispEditAasxEntityMaui.xaml.cs`).
* Automatic self-test in the app (Release, 5 kept pages, test code removed again), all 11 checks passed: resizing larger and smaller on a short page (2000 -> 2000), real scrolling on a short and on a large page is taken over, page gets shorter at its end, pages dropped when setting and removing the auxiliary package. The auxiliary package was an empty one set by code, not loaded via the menu.
* `KeepMauiRows.Claude.md` adapted.
