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

### StylePack for SubmodelElements (roadmap goal 2), Plan 1

Changed: 7 files `src/AasxPackageLogic/DispEditHelper*.cs`. Not committed by Claude.

* `DisplayOrEditAasEntitySubmodelElement` and `DisplayOrEditAasEntityOperationVariable` take `StylePack stylePack = null` and forward it. `DisplayOrEditCommonEntity` passes it to both, and to a directly selected ConceptDescription.
* Modified only where the Submodel page does it, too: boxes, references, In/Out/InOut buttons.
* Helper functions, which could not take a StylePack, take it now (e.g. `AddKeyInfo`, `AddSmallCheckBox`, `AddGroup`, `DispSmeCutCopyPasteHelper`, `DispSmeListAddNewHelper`, `SpecificAssetIdHelper`, `DisplayOrEditEntityCheckValue`).
* Replaced old arguments (`keyHandling`, `buttonOverStyle` ..) are commented out with `// *D*`, on caller and callee side. The user deletes them later.
* Decision of the user: a missing StylePack stays null, no function creates one by itself. All accesses are `stylePack?.`. Only `DisplayOrEditCommonEntity` creates the StylePack.
* Fixed: `NullReferenceException` in edit mode for AAS, ConceptDescription and OperationVariable, and in view mode for AAS and ConceptDescription.
* Fixed: with floating labels and edit mode off, `AddKeyValue` showed the value without its key. Now `key: value`.

Without StylePack on purpose: the info lines "# of input/output/in-out vars.", "# of statements", "Statements" and "Value" of Capability.

Tests:

* Console test outside of the repository, old against new code: 238 pages (20 SubmodelElements of all types, OperationVariable, ConceptDescription, Submodel, AAS, AssetInformation; edit/view, WPF/MAUI styles, floating labels on/off, StylePack null). New: 0 exceptions. Old: 21 exceptions. For the WPF styles, the test had to set heading styles (see first finding).
* Self-test in the MAUI app (Release, test code removed again): 96 of 96 pages displayed, with label of id/idShort.
* MAUI Debug and Release, WPF: 0 errors, no new warnings. WPF and Blazor were not started.

Findings, not changed:

* `AddHeadline` (`DispEditHelperBasics.cs`): `ls.Margin.Left += 8` fails, if no heading style is set. WPF and Blazor set none, so their pages with a link in the heading should fail with a `NullReferenceException`. Old code has the same. Only seen in the console test, not in the WPF app.
* Blazor does not build, also before this change: `BlazorSession.cs:523`, `Startup.cs:44` (3 errors).
* `StylePack.With(buttonPreference: ..)` changes the shared style. Now visible on SubmodelElement pages in MAUI: for a relationship, "Add blank" has text and icon for `first`, but only the icon for `second`. Is item 5 of Plan 2.
* `SafeguardAccess` calls without StylePack (AAS and AssetInformation pages, `kind:` of Submodel and others) show their "Add" button without action style in MAUI, until they get a StylePack.

Open: visual check by the user; Plan 2 only after a separate OK.

### Two findings fixed (after OK of the user)

* **Crash in headings with a link (WPF, Blazor):** `AddHeadline` and `AddBorderedGroup` (`DispEditHelperBasics.cs`) create an empty margin, if no heading style is set.
* **Different buttons on one page (MAUI):** `StylePack.With(buttonPreference: ..)` (`AnyUiBase.cs`) copies the button style before changing it. This was item 5 of Plan 2. Side effect: other buttons, which lost their text by the same fault (e.g. "SAMM records"), show text and icon again.
* Console test, now without heading styles for WPF: 238 pages, 0 exceptions. Before the fix: 92 exceptions, all with WPF styles. The content of the WPF pages is unchanged.
* MAUI Debug and Release, WPF: 0 errors, no new warnings. Blazor: same 3 errors as before. No app was started.

### Permanent render test for MAUI

* New option `MauiRenderTest` = folder (`Options.cs`, default empty = off), to be set in `MauiExplorer.options.json`, e.g. `"MauiRenderTest": "C:\\Temp\\RenderTest"`. New file `maui-src/MauiExplorer/UtilsDebug/RenderTest.cs`, called in `Window_Loaded` of `MainPage.xaml.cs`.
* At start, the app displays a test environment in memory instead of loading AASX files: 25 elements (20 SubmodelElements, OperationVariable, ConceptDescription, Submodel, AAS, AssetInformation), each in edit and view mode, with and without floating labels. 100 pages, about 75 s. The app stays open.
* Result per page: `.png` (complete page) and `.txt` (visible texts and icons). Summary in `report.txt`.
* Comparing: copy the files of a good run into the sub folder `reference`. Later runs are compared with it. To accept wanted changes, replace the files in `reference`.
* Texts are compared exactly. Pictures of the same code differ slightly in each run (edges of letters), therefore a picture only counts as different, if at least half of the pixels of a 16x16 tile changed. Changes of thin lines only are not found.
* Checked: same code against itself: 100 of 100 OK. Old code (`b1c9d7ca`) against current code: changes are found, see `report.txt`. The old code fails on 10 pages (AAS, ConceptDescription, OperationVariable in edit mode; AAS, ConceptDescription in view mode).
* Pictures of this comparison: `C:\HOMI\Develop\Aasx\MauiRenderTest`, old code in `reference`.
* Limits: only MAUI styles, tested only on Windows. On other platforms, pictures which are not exactly the same count as different. Splitting of too high pages into several pictures was never needed, so it is not tested.
* `MauiExplorer.options.json` of the user was changed only during the runs and restored.
* MAUI Debug and Release, WPF: 0 errors. Blazor: same 3 errors as before.

### Command "Copy content panel as bitmap to clipboard" (MAUI)

* Menu entry `ScreenshotContentToClipboard` (`ExplorerMenuFactory.cs`) was added by the user. New function `ScreenshotContentToClipboardAsync` in `IMainWindow`, with an empty default (returns `false`). `MainWindowAnyUiDialogs.cs` calls it and writes the result to the log. WPF and Blazor use the empty default.
* MAUI: new file `maui-src/MauiExplorer/MainWindow/MainPage.Screenshot.cs`. Copies the complete page, also the parts scrolled out of view. Windows only; other platforms return `false`.
* If Windows cannot capture a page in one piece, it is captured part by part while scrolling, and joined. The user sees the scrolling; the scroll position is restored afterwards.
* The capture code was moved out of `RenderTest.cs`, both use it now. So the render test always writes one picture per page. This replaces the remark on several pictures above.
* Self-test in the MAUI app (Release, Windows, test code removed again), started via the command dispatcher, picture read back from the clipboard: AssetInformation (473 high, 0.5 s), HandoverDocumentation (1862, 0.5 s), Nameplate (7938, joined from parts, 4.9 s). Sizes are right, no gaps seen, scroll position unchanged, picture still in the clipboard after the app was stopped.
* Render test again: 100 of 100 OK. MAUI Debug and Release, WPF: 0 errors, no new warnings. Blazor: same 3 errors as before.
* Not tested: dark theme, menu click and key press.

Finding, not changed: `ParseWpfInputGesture` (`MainPage.xaml.cs:265`) registers "Shift" as Ctrl. So in MAUI, Shift+Ctrl+T is registered as Ctrl+T and Shift+Ctrl+C as Ctrl+C. Ctrl+Shift+H, L and O are registered the same as Ctrl+H, L and O.

### Shortcuts with Shift (MAUI)

* Fixed, after OK of the user: `ParseWpfInputGesture` (`MainPage.xaml.cs`) registers "Shift" as Shift, no longer as Ctrl.
* **Shift+Ctrl+T still does not work.** Test with real key presses (Release, Windows, temporary logging removed again): the keys arrive in the window, but no tested menu shortcut starts its command: Ctrl+O, F12 (top level of the menu), Shift+Ctrl+T, Ctrl+Shift+P (sub menus). So the finding above on wrongly registered shortcuts had no visible effect up to now.
* Cause not found yet. Not tested: if shortcuts work after the menu was opened once. The menu entry itself is the way to go until then.
* MAUI Debug and Release: 0 errors, no new warnings. WPF and Blazor do not use this file.

### Exception when closing the application (MAUI)

* Reported by the user: closing the window and answering "Yes" stops the VS debugger in `App.g.i.cs`. Older fault.
* Cause: `ObjectDisposedException` ('IServiceProvider'). The dialog reported "Yes" before its page was removed. The application quit at once, and removing the page afterwards failed.
* Fixed: `StartFlyoverModalAsync` (`MainPage.xaml.cs`) returns only after the page of the dialog is removed. This applies to all dialogs started by this function.
* Test (Debug, Windows, exceptions recorded from outside, no test code in the repository): before the fix, the exception was reproduced. After the fix: "No" keeps the app open and the dialog is gone; closing again with "Yes" ends the app with exit code 0, without this exception.
* MAUI Debug and Release: 0 errors, no new warnings. WPF and Blazor do not use this file.
* Not tested: closing with Nameplate selected (the test could not select it), the other kinds of dialogs, run in the VS debugger.

Findings, not changed:

* `SelectFromRepositoryFlyoutPage.xaml.cs` (lines 86, 96, 178) closes on Ctrl+Enter, Escape and click on an item without reporting a result. By reading the code, the caller then waits forever. Not tested.
* `Window_Destroying` (`App.xaml.cs`) runs the closing code a second time, and the main timer is never stopped. No exception by them in the test.

### Conventional scrollbars (MAUI on Windows)

* `maui-src/MauiExplorer/Platforms/Windows/App.xaml`: own template for `ScrollBar`. Always visible at full width (16 units) if there is something to scroll, with track, thumb and arrow buttons. Own colours for light and dark theme. The former style (half-transparent black, green) is commented out.
* `ScrollViewerScrollBarMargin` is set to 0. WinUI has 1, which left a gap between bar and border.
* No change for tree and content panel: the content panel keeps 16 units free, the rows of the tree are cut at the right anyway.
* Applies to all scrollbars of the app on Windows, also in dialogs.
* Test (Release, Windows, light theme, Nameplate selected), tree and content panel: bar visible without the mouse; arrows, click on track, mouse wheel and dragging the thumb work.
* MAUI Debug and Release: 0 errors, no new warnings.
* Not tested: dialogs (a bar could cover up to 16 units at the right), horizontal bars, dark theme, touch.
* Width and colours: see `AasxScrollBar..` at the top of `App.xaml`.
* Android and iPad: not changed. Android can show a permanent native bar; for iPad an own control would be needed.

Addition to "Shortcuts with Shift (MAUI)": likely cause found by reading the code. `GenerateMainMenu` (`MainPage.xaml.cs`) creates the menu bar, and with it the shortcuts, only for `ScreenIdiom` = Desktop. The options file used in the test has `"ScreenIdiom": "Phone"`. So the key test could not work. Shortcuts in Desktop mode are not tested yet.

### New look of the content panel: design and mock-up (no app code changed)

* Goal: lighter look, focus on the edit fields, no loss of information density.
* Agreed design:
  * Two tinted bands, separated by a 6px white stripe: element (pale blue), ConceptDescription (light brown).
  * Small white cards on the bands, without border line, never nested. Long lists: one card per entry.
  * Light blue fields with the label inside. Height to be tested with 38 units (today 36), not above 40. Blue border only for the active field.
  * Missing attributes share one row of buttons. No card for a single button: unused groups share one card.
  * Dark grey headlines. Hint texts stay in the concept, later only with the "hints" option.
  * All colours by purpose in `Colors.xaml`, so that companies can use their own scheme. Red only for errors.
* Mock-up: `MauiStyleMockup.Claude.html` in the repository root, opens locally in a browser. Switches for width, field height, hints, brown shade and colour scheme. "Today" is the real picture `edit-float-Property` of the render test, without the stray "ValueId:" bar at the end.
* Page heights in units, PC width, field height 38:

| Hints | Today | New |
|---|---|---|
| on | 2695 | 1534 (-43 %) |
| off | 2359 (recommendations cut out of the picture) | 1121 (-52 %) |

* Field height 36 or 40 changes the page height by only 20 units.
* Checked in Edge for all widths, field heights and hint settings: labels and values fit into the fields. At phone width, long URLs are cut, as in any text field.
* Not checked: MAUI itself. Real heights, Android and speed need the prototype.

#### Mock-up, round 2 (2027-01-02)

Decided by the user:

* ConceptDescription: sand (`#F3ECE5`). Labels inside the field, to be checked on Android after the first prototype in the app.
* Hint of a headline: right of it on PC, below it on mobile. Becomes a variable in `StylePack`.
* Recommendations: "i" in a circle, text in a second column. Errors (red): own symbol in a circle.
* Short button texts ("+ displayName"). Several buttons in one row only, if the source code does not get more complicated.
* Key of a reference (e.g. "semanticId") optionally as label of the first combobox: function argument.
* Boxes:
  * Property (SME): Referable, Semantics, Value, Qualifiers (SME), Extensions (SME), button "data specification IDs" on the band. Later for Submodel: Identifiable, Administrative information.
  * ConceptDescription: Referable, Identifiable, Administrative information, button "isCaseOf" on the band, Embedded data specifications, one card per data specification with its content (IEC 61360).
  * Buttons on the band have a 4px white border. Qualifiers and Extensions have a 3-dot menu at the right.

Added by Claude, to be confirmed: cards "SAMM Extensions" and "Extensions (CD)" at the end, as they exist today; one card per Qualifier.

New switches in the mock-up: data (as in the picture / more filled in), key of references, add buttons, error symbol. The switch for the brown shade is removed.

Page heights, PC width, field height 38, same data as in the picture:

| Hints | Today | New |
|---|---|---|
| on | 2695 | 1838 (-32 %) |
| off | 2359 | 1498 (-36 %) |

* Higher than round 1, because there are more cards.
* Key in the first combobox instead of an own line: saves 38 units, with more data 95.
* Buttons in one row instead of one per line: saves 72 units, with more data 326 (mostly the unused attributes of IEC 61360).
* All 64 combinations of data, key, buttons, width, hints and field height 38/40 checked in Edge: nothing cut except long URLs on the phone.

Buttons in one row, idea for the app (from reading the code, not tried): `SafeguardAccess` already puts each button into its own wrap panel. If the previous element of the stack is such a panel, it can add the button there instead; recommendations in between move above the panel. The calls and the editing code after them stay as they are. To be switched by `StylePack`, so that WPF and Blazor keep their layout.

Finding, not changed: `DispEditHelperModules.cs:1872`, menu "Delete supplementalSemanticId" sets `semElem.SemanticId = null`, i.e. it deletes the main semanticId instead of the supplemental one. Found by reading, not tested.

#### Mock-up, round 3 (2027-01-02)

Decided by the user, now fixed in the mock-up (switches for these removed; width, hints, data and colours remain):

* Field height 38. Key of references on an own line. Error symbol: lightning.
* "+" buttons in one row, but a recommendation splits the row: recommendation, next row its "+" button.
* 9 units of white space before each "suppl.Sem.ID[..]" and before "valueId".
* "+ suppl. semanticId" stands before the references "suppl.Sem.ID[0]" ..

Page heights, PC width: hints on 1961 (today 2695, -27 %), hints off 1536 (today 2359, -35 %).

Checked in Edge for all 8 combinations of data, width and hints: the spaces are 9 units, each recommendation is followed by its button in an own row, nothing cut except long URLs on the phone.

Effect on the idea for `SafeguardAccess`: simpler than in round 2. A button is added to the previous panel only if that is directly before it. A recommendation in between starts a new row by itself, so nothing has to be moved.

#### Mock-up, round 4 (2027-01-02)

* Decided by the user: only one level of cards. Each Qualifier, SAMM extension and extension has its own card.
* Shown one after the other in the mock-up, to be decided:
  * 1a/2a: heading card (headline and button), then one card per entry.
  * 1b/2b: no heading card, the button stands on the outer region with a white recess, then one card per entry.
* New switch "Groups of entries": both, only a, only b. "Extensions (SME)" follows the switch for a or b. Example entries have nonsense content.
* Page heights, PC width, same data as in the picture: hints on a 1973, b 1802 (today 2695); hints off a 1556, b 1374 (today 2359).
* Checked in Edge for all 24 combinations of data, groups, width and hints: nothing cut except long URLs on the phone.

### Fix: "Delete supplementalSemanticId" deleted the main semanticId

* `src/AasxPackageLogic/DispEditHelperModules.cs`, `DisplayOrEditEntitySemanticId`: the menu now removes the chosen supplemental semanticId. If it was the last one, the list is set to null. Affects WPF, Blazor and MAUI.
* Test with a small program outside the repository, which calls the menu function: before, the main semanticId was null and the list unchanged; after, the main one stays and the right entry is removed (3 entries: middle and last; 1 entry), with and without floating labels.
* The other delete menus for single references were compared by reading: they delete the right element.
* MAUI Release and WPF Debug: 0 errors, no new warnings. Blazor: only the 3 errors known from before (`BlazorSession.cs:523`, `Startup.cs:44`). MAUI Debug not built.
* Not tested in the running app.

#### Mock-up, round 5 (2027-01-02)

* Decided by the user: the 3-dot menu of Qualifiers and Extensions is shown only if there are entries. "Content for IEC 61360" is bold, as second headline of its card.
* Claude did the same for the 3-dot menu of "Administrative information".
* New variant c, to be decided: headline with LINK and hint on the outer region, below it the button with white recess, then one card per entry. Also for data specification IDs, isCaseOf and Embedded data specifications.
* Switch "Groups of entries": all (a, b, c one after the other), only a, only b, only c.
* "Data specification IDs" and "isCaseOf" have no headline hint today; the texts in the mock-up are proposals by Claude.
* Page heights, PC width, same data as in the picture:

| Hints | Today | a | b | c |
|---|---|---|---|---|
| on | 2695 | 1967 | 1806 | 2004 |
| off | 2359 | 1550 | 1378 | 1571 |

* Checked in Edge for all 32 combinations of data, groups, width and hints: nothing cut except long URLs on the phone.

#### Mock-up, round 6 (2027-01-02)

* The user leans to variant a (heading cards, then one card per entry). No 3-dot buttons on the outer region. Variants b and c are removed from the mock-up.
* Two entries per list for Qualifiers and Extensions. The reference below "Embedded data specifications" is treated as a list entry, too.
* New switch "List entries", to be decided: 6px indent (wish of the user), coloured edge, joined block, tinted heading card, nothing.
* All but the indent keep the left alignment. Height is the same for all; "joined block" saves 4 units per entry.
* Page heights, PC width, same data as in the picture: hints on 1961 (today 2695), hints off 1544 (today 2359).
* Checked in Edge for all 40 combinations of data, list entries, width and hints: indent is exactly 6 units, nothing cut except long URLs on the phone.
* For the app: "joined block" needs different radii per corner, AnyUI has only one radius per border today. "Coloured edge" needs one more element per card.

### New look, phase a) MAUI on Windows, step 1: foundation (2027-01-02)

Plan approved by the user: six steps, OK of the user after each step. Nothing visible changes in step 1.

* `Resources/Styles/Colors.xaml`: 20 new colours (outer regions, tinted cards, content card, headline texts, edit fields, buttons). The colours for edit fields and buttons are not used yet, this comes with steps 2 and 3.
* `AnyUiBase.cs`: `StylePack` has `OuterRegion`, `OuterHeadline`, `TintedCard`, `ContentCard`, `HintPlacement` and `ButtonsInRow` (not used yet). New class `RegionColors`, set by `With(colors: ..)`. `AnyUiStackPanel.ChildrenAreRows`: children are independent rows of the page.
* `DispEditHelperBasics.cs`: `UILayoutHints` has one colour set per kind of element. New functions `AddOuterRegion`, `AddCard` (content or tinted) and `AddCardHeadline`. With keys in the first column or without StylePack, they draw what the old functions draw.
* `AddHeadline`, `AddHeadlineForIdtaSpec`, `AddBorderedGroup`, `AddBorderedGroupForIdtaSpec` are marked `[Obsolete]`: 32 new warnings CS0618, which go away with the next steps.
* `DispEditHelperEntities.cs`: colours are set in `DisplayOrEditCommonEntity` (Environment) and at the top of the functions for AAS, Submodel, ConceptDescription and SubmodelElement. `DisplayOrEditAasEntityAas` has a new optional parameter `stylePack`.
* New file `PanelRow.cs`: splits regions into single rows, used by `KeptRowsPresenter` and by the display without kept rows. Each row paints the background of the region. Rows overlap by 1 unit, otherwise thin light lines were visible between them.
* `MainPage.xaml.cs`: for ScreenIdiom Phone, hints are below the headlines, else right of them.

Checks:

* MAUI Release and Debug, WPF: 0 errors. Blazor: only the 3 errors known from before. New warnings: only the 32 named above; one null warning in `DispEditAasxEntityMaui.xaml.cs` changed its number (CS8602 to CS8604), same cause.
* 238 AnyUI trees (WPF and MAUI styles, view and edit, with and without StylePack) are identical before and after. New and old functions give the same result with the first column (32 combinations).
* MAUI render test: 100 of 100 pages as before, texts and pictures.
* As no page uses regions yet, they were tested in a trial copy outside the repository: Property and ConceptDescription with regions and cards, PC and Phone, with and without kept rows. Adding and removing Qualifiers and semanticId, changing the value: the updated page equals a newly created one (7 cases).
* Time until visible in ms, Release, without debugger, median of 7 (ConceptDescription before: 6), test data. Single values vary a lot (about 100 to 570), so small differences mean nothing:

| Page | Before | After | Trial with regions |
|---|---|---|---|
| Property | 154 | 159 | 161 |
| Submodel | 199 | 175 | 150 (no region yet) |
| ConceptDescription | 126 | 131 | 165 |

* Seen on the way, not changed: `maui-src/FunctionZero.Maui.Controls` is ignored by git, but `MauiExplorer.csproj` needs it. A fresh clone cannot be built.

### New look, step 2: fields and hints (2027-01-02)

Only with floating labels. Without them, MAUI draws the same as before, including the height 36.

* Text and combo boxes: label inside at the top, value below, height 38, light blue background, grey-blue border. Colours from `Colors.xaml` (`EditField..`). New: `AnyUiPlateLabelData.Inside`; without it, the label is on the border as before.
* The active field has a blue border: new `AnyUiControl.BorderColorActive`, drawn by `SetPointerOverEffect` in `AnyUiMaui_RenderRecs.cs`. A click anywhere in the field, also on the label, shall activate it.
* Hints: symbol and text in two columns, "i" in a circle for recommendations and lightning in a circle for errors (Material Symbols `Info` and `Offline_bolt`, in `IconPool` as `HintNotice` and `HintHigh`). Switched by `UILayoutHints.HintsWithSymbol`. WPF and Blazor keep their bubbles.
* Fields of references have no label yet and the key type is cut off as before (step 4). Multi-line text boxes have no label.
* On other systems than Windows, the inner label uses margins instead of the padding of the native control. This is not tested, see phase b) Android.

Checks:

* MAUI Release and Debug, WPF: 0 errors, no new warnings. Blazor: only the 3 errors known from before. 238 AnyUI trees are identical to the state before step 1.
* MAUI render test: all 50 pages without floating labels as before. With floating labels, 24 of 25 edit pages and 3 of 25 view pages differ as intended (fields, hints, height of buttons).
* Test copy outside the repository: border is blue only for the active field (text and combo box), typing changes the value, field keeps control and focus after a redisplay. Updated pages equal newly created ones (6 cases). Mouse clicks were not tested.
* Time until visible in ms, Release, median of 7, test data: Property 159 to 163, Submodel 175 to 176, ConceptDescription 131 to 154. The single values of both runs overlap widely (ConceptDescription 102-528 and 117-504). A hint with symbol needs 3 controls instead of 1.
* Property page is 3 percent higher than before (3459 to 3555 pixels), because of height 38. Space is saved in steps 3 and 4.

### New look, step 3: Property, Submodel, ConceptDescription (2027-01-02)

Regions and cards are visible now. Only with floating labels. With the first column (WPF, Blazor, MAUI without floating labels), only the agreed headline texts are new.

* Shared functions in `DispEditHelperModules.cs`, `..MiniModules.cs`, `..SammModules.cs`, `..Extensions.cs` get the region and create their cards themselves. New optional parameter `entryStack`: Qualifiers, extensions, SAMM records and data specifications are placed below their tinted heading card, not inside.
* Administrative information is a card of its own, also without data. Version and revision side by side. Menu "Delete" only with data.
* Submodel: region "Submodel reference" in the colour of the AAS, if selected below an AAS. Tinted card "Value". "SMT value check" and endpoint information are cards.
* Without data, "data specification IDs" and "isCaseOf" are buttons on the outer region with a white border (`StyleButtonOuterRegion`). With data, they are cards.
* "ConceptDescription cannot be looked up" is a hint in a tinted card, instead of a coloured bar.
* Pairs of a value list are headlines within the card, as there is only one level of cards.
* `AddCard` can show an icon (SAMM, known extensions). `AddCardHeadline` can show a context menu. `StyleButtonCardHeadline`: flat menu button, so that headlines do not get higher.
* Button colours are taken from `Colors.xaml`. Margins at the end of cards: 9 instead of 24.
* `PanelRow.cs`: overlap of the rows is 2 units. With 1 unit, a thin line was left in some cases.
* Replaced style arguments are kept as `// *D*` comments.

Fixed on the way, only in the new look:

* "Delete" for an embedded data specification: the menu was prepared, but never shown and without function. Now it deletes the record.

Checks:

* MAUI Release and Debug, WPF: 0 errors, no new warnings. Blazor: only the 3 errors known from before.
* 188 AnyUI trees with first column or without StylePack: only the agreed texts differ (also "Referable" and "Identifiable" of the AAS).
* MAUI render test: 100 pages without errors, each for PC look and for Phone look without kept rows.
* Test copy outside the repository with full data: 20 changes (Qualifiers, extensions, supplemental semanticIds, data specifications, semanticId with and without ConceptDescription, administration, creator, IEC 61360, SAMM). Each updated page equals a newly created one.
* Not tested: endpoint information and "SMT value check" (no repository and no SMT data in the test), Android, mouse clicks.
* Time until visible / until complete in ms, Release, medians of 14 to 16 displays (after: 7 to 8), old and new build measured alternately, test data:

| Page | Step 2 | Step 3 |
|---|---|---|
| Property | 160 / 586 | 281 / 480 |
| Submodel | 156 / 203 | 159 / 269 |
| ConceptDescription | 156 / 176 | 165 / 184 |

* Property needs more time until visible: 6 rows with 243 controls are in view instead of 3 rows with 182. The card "Value" with its selection fields is now created first. One layout calculation for all visible rows was tried, but did not help, and was removed again. The largest single row is smaller (66 instead of 114 controls).
* Height of the page in pixels (Phone look, step 2 to step 3): Property 3555 to 3103, Submodel 2105 to 1868, ConceptDescription 1660 to 1512.

Open:

* SAMM records have no menu, and their fields are in the old look. Some "Add" buttons of extensions have the old style.
* Grey buttons are hardly visible on tinted cards, as in the mock-up.
* "Migrate to Extensions" is only available with Qualifiers at the element itself, although it also works on all child elements.

### New look, after step 3: lighter regions, no white line (2027-01-02)

Feedback of the user on step 3.

* `Colors.xaml`: outer regions are 50 percent nearer to white. They now have the former colours of the tinted cards. Therefore, the tinted cards are moved halfway to white again, otherwise they could not be seen on the region.
* `DispEditAasxEntityMaui.xaml`: left margin of the scroll view is 0 instead of 2. This is also effective without floating labels.
* Action buttons above the region (white background): two options are prepared in a trial copy outside the repository: own background colour, or tinted card "Actions" below the headline of the region. To be decided by the user.
* Checks: the changes compile (MAUI Release, trial copy, 0 errors). Not yet checked in the running app, as the app was in use by the user.

Decided by the user: option 2, a tinted card "Actions" as first card of the region. Tinted cards nearer to the region.

* New function `AddActionsCard` in `DispEditHelperBasics.cs`, used for Submodel, ConceptDescription and SubmodelElement. Only in edit mode. Recommendations between the buttons are in the card, too. An embedded ConceptDescription has no such card, its "Copy" button stays in the card "Referable".
* Submodel below an AAS: one region "Submodel" only, with the cards "Actions", "Submodel reference", "Kind" .. The reference has no own region in the colour of the AAS anymore and no key "submodelRef" (`AddKeyListKeys`: key `null` shows no key).
* SubmodelElement: "SMT value check" is a card, as for the Submodel. "OperationVariables" is a card below the actions, adding annotations of an AnnotatedRelationshipElement is part of the card "Actions". Otherwise, both would be below the region.
* Tinted cards: 30 percent from the region to white (was 50).
* With first column, nothing changes: 188 AnyUI trees are identical to the state before.

Checks: MAUI Release and Debug, WPF: 0 errors, no new warnings. Blazor: only the 3 errors known from before. Render test: 100 pages without errors. White line: in a picture of the whole window, the region starts directly at the separator. Editing with kept rows: all updated pages equal newly created ones (17 cases), deleting of a data specification and of administrative information by menu works. Not tested: "SMT value check", endpoint information, Android, mouse clicks.

Time until visible / complete in ms, Release, median of 7, before and after the card "Actions", not measured alternately: Property 348 / 515 to 287 / 609, Submodel 197 / 270 to 157 / 287, ConceptDescription 144 / 163 to 149 / 167. Single values vary a lot (Property 215 to 803), so no clear difference. 3 warnings for old functions are left (4 before).

* Changed by the user afterwards: `ReferableTintedCard` is `#F9FAFC` and `CdTintedCard` is `#FCFAF9`, a little nearer to white again. These values are to be kept.
* The other tinted cards are adapted to this: `EnvironmentTintedCard` `#FBFBFC`, `AasTintedCard` `#FAFAFD`, `SubmodelTintedCard` `#F8FCFC` (50 percent from the region to white).

More feedback of the user, after seeing pictures of colour proposals:

* Colours: AAS `#F2FCF4`, tinted card `#F8FEFA` (light green). Submodel `#FCFAF2`, tinted card `#FEFCF8` (cream).
* The card "Actions" is white (`CardKind.Content`), so that the buttons stand out.
* No white bar at the top of the panel and between two regions (e.g. Property and ConceptDescription): margin of `StyleOuterRegion` is 0. In `PanelRow.cs`, the first row of a region overlaps the region before, in order to avoid a thin line.
* Checks: MAUI Release and WPF 0 errors, no new warnings in MAUI, Blazor only the 3 known errors, 188 AnyUI trees with first column are unchanged. Pictures of the running app are still to be taken.
* Buttons for adding in Qualifiers (list and single Qualifier) have the standard style (grey), not the action style (blue). In MAUI, also without floating labels.
* Pictures of the running app were taken: no white bar at the top, regions touch without a line between them. MAUI render test: 100 pages without errors. MAUI Debug: 0 errors.
* To be done in step 4: "+" buttons in one row and short texts ("+ kind", "+ semanticId").

### Investigation: combo boxes are cut off at the right (2027-01-02)

No code changed. Measured in a trial copy, Windows.

* The combo box needs 155 units for "ExternalReference" and 145 for "GlobalReference", including the arrow. It gets only its minimum width: 120 and 100. The right part with arrow and border is cut off. Language "en": needs 67, gets 62.
* Cause: the surrounding `AbsoluteLayout` (`RenderRecInit_AnyUiComboBox_MauiAbsoluteBorder`) does not report the width of its content, as the border is set to 100 percent of the layout. Therefore, a grid column with automatic width uses the minimum width only.
* Trial with a `Grid` instead of the `AbsoluteLayout`: all combo boxes are complete. But "valueType" gets shorter (107 instead of 252), the border has to fill the minimum width.
* No code was found, which hides the arrow on purpose. For Android, `MauiProgram.cs` removes the background of the picker (underline). Therefore, probably no arrow is visible there. To be checked in phase b).

### Fix: combo boxes are not cut off anymore (2027-01-02)

* New class `ComboBoxLayout` (`maui-src/MauiExplorer/CustomControls/ComboBoxLayout.cs`), used in `AnyUiMaui_RenderRecs.cs` instead of `AbsoluteLayout`. It reports the width of the combo box. Therefore, "valueType" and the floating labels stay as they are. Effective with and without floating labels.
* Measured on Windows: all combo boxes of Property and MultiLanguageProperty are complete (ExternalReference 155, GlobalReference 145, language 67, valueType 252 as before). When selecting "AnnotatedRelationshipElement", the field gets wider (227), and smaller again afterwards.
* Open: same width for both type fields of a reference (step 4). Arrow and width on Android (phase b), not tested.

### New look, step 4: references and row of "+" buttons (2027-01-02)

Only with floating labels. With first column, nothing changes: 188 AnyUI trees are identical to the state before.

* `SafeguardAccess` (both variants with a single action): successive "+" buttons share one row (`AddSafeguardButton`, switched by `StylePack.ButtonsInRow`). A recommendation or a field in between starts a new row. The order of the source code is not changed.
* Short texts without "Add": by default the key ("displayName", "semanticId", "kind"). Otherwise the new parameter `actionShort` ("suppl. semanticId", "Qualifier", "data specification IDs", "sourceOfDefinition").
* References (`AddKeyListKeys`, `AddKeyReference`): key on its own line, labels "type", "key 1", "value" within the fields, both type fields have the same width (164, longer names need more), distance of 9 before a further reference. The headlines "ValueId" and "Supplemental Semantic IDs" are dropped.
* Texts in multiple languages: labels "language" and "text" within the fields, button "+ language" in grey.
* Blue buttons are grey now: adding and deleting of supplemental semanticIds and data specification IDs. "Delete last" is kept, although not in the mock-up.
* References of Qualifiers, `unitId` and value list pairs have the same buttons as all other references (`StyleForReference`). Before: symbols only, or "More" with text.
* `referredSemanticId`: "+" button and normal reference instead of the grey bar. `levelType` has a key. `refersTo` and `valueId` of value list pairs had a button without style and only the text "Add".

Checks: MAUI Release and WPF 0 errors, no new warnings in MAUI. Blazor: only the 3 errors known from before. MAUI Debug not built, as Visual Studio was open. Render test: 100 pages without errors, in PC and Phone look. In a trial copy outside the repository: 20 "+" buttons were triggered by program and created the right data, all updated pages equal newly created ones. Not tested: mouse clicks, Android.

Time until visible in ms, Release, median of 7, measured alternately before / after, two rounds: Property 238 / 309 and 328 / 260, Submodel 156 / 164 and 162 / 148, ConceptDescription 170 / 131 and 200 / 449. The values vary a lot (ConceptDescription 139 to 514 in the last run), no clear difference. Number of controls is slightly lower (Property 454 to 448), largest row is unchanged (72).
