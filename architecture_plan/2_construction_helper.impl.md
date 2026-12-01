# Construction Helper Implementation Tracking

## Stage 1 – Core guide and input (Status: ✅ Complete)
- **Scope:** transient construction state, interior-angle geometry, distance/angle parsing, keyboard API, click/Enter placement, scene payload.
- **Files:** `src/Seamstress.Core/Editing/PatternEditor.cs`, `src/Seamstress.App/AppController.cs` (unit scale), tests.
- **Acceptance:** first dot has no guide; first side distance only; interior angle tracked from the acute side and kept; typed angle `[0, 360)` verbatim; typed distance exact; Enter/click place; state clears after placement.
- **Verification:** `PolygonConstructionTests` covers the guide, tracked/reflex angle, exact distance, imperial conversion, click/Enter placement, Tab/Backspace/Esc, and invalid input; full non-localization suite passed (232 tests).

## Stage 2 – QML popup and key routing (Status: ✅ Complete)
- **Scope:** `PatternView.qml` key handling and popup at the previous dot, `Main.qml` shortcut suppression, `AppController` construction API/property notifications.
- **Acceptance:** typing digits/Tab/Enter/Backspace/Esc works from the 2D view; popup shows distance and interior angle; side marker; typed fields highlighted; shortcuts do not fire while typing.
- **Verification:** core keyboard tests and the UI smoke pass both cover distance → Tab → angle → Enter; the smoke check is unit-aware (imperial input converts). The smoke harness prints `smoke test passed`/`FAILED` but leaves the app open; the run wrapper waits for that marker and then stops the app.

## Stage 3 – Smoke, localization, docs (Status: ✅ Complete)
- **Scope:** smoke assertions for typed construction, catalog entries, user guide section, final full test and smoke run.
- **Acceptance:** smoke covers distance → Tab → angle → Enter; catalogs complete for new strings; guide documents the transient behavior.
- **Verification:** non-localization suite passed (233 tests); the smoke pass printed `smoke test passed` with the construction checks. The 5 `LocalizationTests` failures are the 15 pre-existing untranslated segment/export strings; the four new construction strings are translated in all five catalogs.

## Stage 4 – Pointer-following text box (Status: ✅ Complete)
- **Scope:** move the popup with the pointer, add a bordered text box around the active number with the caret at the start, and make Backspace field-only (consumed when empty).
- **Artifacts:** `construction.cursor` in the scene payload; `constructionGuide` positions at the pointer; text box and caret in `PatternView.qml`; `ConstructionBackspace` keeps the field active when empty.
- **Verification:** `PolygonConstructionTests` covers empty Backspace staying in the field; non-localization suite passed (234 tests); the smoke pass printed `smoke test passed` with the pointer-position check.

## Stage 5 – Angle arc and interior flip (Status: ✅ Complete)
- **Scope:** draw a dotted angle arc at a fixed radius around the previous dot; flip to the interior angle while untyped; freeze the shown side once an angle is typed.
- **Artifacts:** `BuildGuide` flips the tracked side when no angle is typed and keeps it when typed; `constructionGuide` draws the dotted arc from the previous side through the shown angle.
- **Verification:** `PolygonConstructionTests` covers the untyped flip and the typed reflex angle on the shown side; non-localization suite passed (235 tests); the smoke pass printed `smoke test passed`.
