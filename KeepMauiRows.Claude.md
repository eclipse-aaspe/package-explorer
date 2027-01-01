# Keeping MAUI rows: idea, risks, debugging

How the MAUI element panel avoids creating all controls again. State: 2027-01-01, branch `MIHO/MauiExplorerClaude1`. History and measurements: see `Protocol.Claude.md`.

## The problem

In MAUI, the number of controls is the cost: about 1.4 ms per control for attaching and layout. A large "Nameplate" has about 1500 controls, so each display took about 2 s. The old view created all controls again after every edit, even if only one text was changed.

Building the AnyUI tree is cheap in comparison: a few ms.

## The idea

**Build the AnyUI tree anew each time, compare it with the displayed one, and create controls only for the differences.**

Business logic (`AasxPackageLogic`) and AnyUI do not know about this. WPF and Blazor are not affected.

```
AasxPackageLogic builds a new AnyUI tree ("update")
        |
        v
same element?  --yes-->  compare with the displayed tree ("live")
        |                   equal part      -> keep control, copy callbacks
        |                   different part  -> create new control
        no
        v
kept as hidden page?  --yes-->  compare and update it, then show it
        |
        no
        v
new page: create the rows in view first, the others step by step
```

### Live and update

* **live:** the AnyUI elements, to which the MAUI event handlers are bound. They stay as long as their controls.
* **update:** the newly built elements. They hold the new callbacks, which know the actual data.

If a control is kept, the callbacks of the update are copied to the live element. The handlers in `AnyUiMaui_RenderRecs.cs` read the callback from the live element when the event occurs, so they use the new one. In return, the update gets the `DisplayData` (reference to the control) of the live element.

### How is compared

* All public fields and properties are compared, except callbacks and the names in `_notCompared`. In doubt, the control is created again: slower, but correct.
* **Stacks:** children are compared one by one, only different ones are replaced.
* **Grids, borders and others:** all or nothing. One different child recreates the whole grid. A stack inside is an exception, it is updated by itself.
* First everything is checked (`CanKeep`), then it is changed (`Keep`). A negative check has no side effects.

### Pages and scroll position

* The last displayed elements stay as hidden pages. When returning, they are compared and updated as well.
* The scroll position is carried over to the next element. A short page shows its end, but the wanted position is not lost.

## Where is what

All in `maui-src/MauiExplorer`, unless noted. The code is tagged with `// CLAUDE`.

| File | Task |
|---|---|
| `AnyUi/AnyUiMauiReconciler.cs` | compare (`CanKeep`, `Match`) and take over (`Keep`, `KeepStack`) |
| `MainWindow/KeptRowsPresenter.cs` | pages, filling step by step, scroll position |
| `MainWindow/DispEditAasxEntityMaui.xaml.cs` | `PrepareKeptRows`, `ShowKeptRows`: connects both with the panel |
| `UtilsDebug/RenderTiming.cs` | timing and diagnosis (CSV) |
| `src/AasxPackageLogic/Options.cs` | `MauiKeepControls` (default `false`), `MauiKeepPages` (default `5`) |

## First steps for any problem

1. **Narrow it down with the options** in `MauiExplorer.options.json` (app data folder), then restart:
   * error remains with `"MauiKeepControls": false` -> not caused by this approach
   * error is gone with `"MauiKeepPages": 0` -> hidden pages are the cause
   * error remains with `0`, but is gone with `false` -> comparison, filling or scrolling
2. **Look into the log** for `updating the element panel, will be displayed anew` or `filling the element panel`. After the first one, the page is created completely new, so only the speed suffers.
3. **Look into `render-timing-6.csv`** (same folder), one row per display:

| Column | Meaning |
|---|---|
| `mode` | `new`, `same` (edit), `returned` (hidden page), `old` (option off) |
| `kept` / `created` | kept AnyUI elements / newly created MAUI controls |
| `differences` | what was different, e.g. `AnyUiTextBox.Text` |
| `total` / `complete` | ms until visible / until all rows are created |
| `scrollError` | pixels between wanted and reached position |
| `keptPages`, `memoryMB` | hidden pages, memory of the app |

## The 5 things which could go wrong

### 1. A kept control changes the wrong data

The most serious one, because it can damage data without being noticed.

* **Symptom:** after add, delete or move, an edit changes the neighbour entry, or the new value is lost.
* **Cause:** the control still uses an old callback. Possible, if a render record copies a callback or a value into a local variable when creating the control, or if a new kind of callback is not recognized by `IsCallback`.
* **Debug:** breakpoint in the handler in `AnyUiMaui_RenderRecs.cs` (e.g. `TextChanged`) and then in the callback in `AasxPackageLogic`. Check the captured values, e.g. `currentI`, and if the list is still the one of the model. Breakpoint in `Keep`: is the callback in `GetTypeInfo(..).Callbacks`?
* **Fix:** in the render record, always read from the element at the time of the event (`cntl.setValueAsyncLambda`), never from a copy. Add new callback types to `IsCallback`. As an immediate measure, let `CanKeep` return `Differs(...)` for this element type.

### 2. The display is outdated

* **Symptom:** the model has the new value, the panel shows the old one. It is correct after restarting or with the option off.
* **Cause:** a visible property is not compared (listed in `_notCompared`), or the control was changed without the live element knowing it. Example: the user selects an entry, but the business logic rejects it.
* **Debug:** if `created` is 0 although something should have changed, set a breakpoint in `CanKeep` for the element. Compare three values: update, live and the MAUI control. If update and live are equal but the control differs, the control was changed from outside.
* **Fix:** remove the name from `_notCompared`, or write the change back to the live element in the render record. For changes from outside, add the `DisplayData` to `Outdated`; `TryUpdateStatus` already does this for touched elements.

### 3. Too much is created again

Not wrong, but slow. This already happened: each edit created 655 controls again.

* **Symptom:** edits take longer than about 0.3 s, `created` is high although little was changed.
* **Cause:** a value is different each time. Typical: a render record writes a computed value back (this was `SelectedIndex` of the combo boxes), or a value is unique per instance, like `ImageGuid`. Also an object in `Tag` without own comparison.
* **Debug:** press Enter without changing anything. Then `created` must be 0. If not, `differences` names the type and property.
* **Fix:** compare the effective value (see `EffectiveIndex`), or add the property to `_notCompared`, if it is surely not visible. If one large grid is the reason, split it into smaller grids inside a stack.

### 4. The scroll position jumps or is lost

* **Symptom:** the view moves after an edit or when switching, or does not return to the former position.
* **Cause:** `NotePosition` takes a difference between `ScrollPosition` and `_reachedPosition` as a scroll of the user. Exceptions: while rows or pages are exchanged (`_adjusting`), and if the page is at its end and too short for the wanted position, e.g. after resizing the window. Other reasons can still change the position, e.g. a control got the focus and was scrolled into view.
* **Debug:** check `scrollError`. If it is 0 but the view is wrong, the wanted position was already wrong: breakpoint at `_wantedPosition = ` in `NotePosition`. If it is not 0, check in `FillForPosition`, if the rows above are created and `HeightsKnown` is right.
* **Fix:** take over the position only after real user input (mouse wheel, scroll bar, keys), or set `_adjusting` during the other change and `_reachedPosition` after it, as `FillKeepingPosition` and `FillAndCorrect` do. For wrong heights, drop the saved ones in `FindHeights`.

Resizing the window while a short page is displayed was such a case. It is fixed and tested (2027-01-01). A side effect: scrolling to the very end of a short page does not change the wanted position, if this is further down.

### 5. Hidden pages or step by step filling cause trouble

* **Symptom:** memory grows; data of a closed package is still held; short freezes; rows stay empty.
* **Cause:** up to `MauiKeepPages` pages hold their controls and data. They are dropped, if the environment of the main or auxiliary package changes (`PrepareKeptRows`), but only with the next display of the panel. Freezes: a single large box is created in one piece, regardless of `FillStepMs`. Empty rows: the filling was stopped by an exception, or a new display raised `_generation`.
* **Debug:** watch `keptPages` and `memoryMB` while switching between many elements; compare with `"MauiKeepPages": 0`. For freezes, see `maxRowElements`. For empty rows, check the log and if `FillRemainingAsync` was called after each `Show`; `complete` is empty, if it did not finish.
* **Fix:** lower `MauiKeepPages`, or call `ClearKeptPages` at more events. For freezes, create large boxes in smaller steps, or use header-like sections instead of boxes.

## Rules for new AnyUI elements and render records

1. Handlers read callbacks from the AnyUI element at the time of the event.
2. If the user changes a control, write the value to the AnyUI element as well.
3. Do not write computed values back to the element. If needed, adapt the comparison.
4. New visible properties are public fields or properties; then they are compared automatically.
5. Prefer several small grids in a stack over one large grid.

**Quick test after each change:** press Enter without a change (`created` = 0), then add an entry at the top, edit the entry below it, and check in the model that the right one was changed.

## Limits today

* Panels of plugins are always created anew.
* Tested on Windows only. On Android and iOS, the first 6 rows are created at once and the position is set later.
* Undo has no function in MAUI, independent of this approach.
