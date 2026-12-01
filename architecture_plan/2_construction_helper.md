# Construction Helper Plan

## Context and Goal
- Drawing a polygon currently shows a length label for every side, including the side from the last placed point to the cursor (`PatternEditor.SceneJson` → `draftMeasures`, drawn by `PatternView.qml`'s `measure`).
- The user wants a **construction helper** while the Polygon tool is active:
  - The first dot has no distance or angle guide.
  - After the first dot, moving the mouse shows the distance from it. Once a previous side exists, the popup also shows the **interior angle** at the previous dot.
  - Type a number → it becomes the exact distance of the next point.
  - Press **Tab**, type another number → it becomes the exact interior angle of the next side. The angle is tracked from the acute side and stays on that side; any value from 0 up to (but not including) 360° is placed verbatim, with no acute-supplement conversion.
  - **Enter or click** places the next dot at that exact point. There is no auto-placement.
- These are **transient construction guides only**: no document model change, no file format change, no undo entry for the typed values. The number and angle are discarded when the point is placed or the polygon is finished. A later feature will promote them into saved constraints.

## Current Behavior and Constraints
1. **Polygon draft state** — `PatternEditor` keeps `_draft` (placed corners), `_draftCursor` (snapped preview), and `_draftCursorRaw` (raw pointer) (`src/Seamstress.Core/Editing/PatternEditor.cs:74-76`). `PolygonPoint(world)` applies Shift snapping: 15° angle steps and whole `LengthStep` distances (`:378-392`).
2. **Pointer flow** — clicking adds `PolygonPoint(world)` to `_draft` (`:1249-1262`); moving updates `_draftCursorRaw`/`_draftCursor` (`:1404-1408`); clicking the first point, double-clicking, or Enter finishes (`:1251-1253`, `:1581-1590`, `:1812-1819`). Esc cancels (`:1823-1830`).
3. **Draft overlay** — `SceneJson` already emits the draft polyline, `draftClosed`, and `draftMeasures` (midpoint + length per side) (`:2195-2215`). `PatternView.qml` draws the dashed draft, corner squares, and length pills (`:409-417`, `:468-472`).
4. **Keyboard** — the 2D view only handles Shift itself (`PatternView.qml:50-51`). Global commands are QML `Shortcut`s filtered by `window.typing`, which is true only when a text input has focus (`Main.qml:46`, `:231-235`). Tab and Enter are not reserved by the 2D view today.
5. **Units** — the editor works in centimetres; the UI displays cm or inches (`AppController.Imperial`, `PatternView.lengthText`). `LengthStep` switches to 0.635 cm in imperial (`AppController.cs:446`). Typed distances must follow the displayed unit; typed angles are always degrees.
6. **Transient-only** — the polygon draft is already outside `Document`/`GarmentFile`/`History` until `AddPiece` creates the piece. The helper must stay in that transient layer.

## UX Specification

### Live guide (mouse only)
- Before any corner is placed, there is no popup and no construction input.
- After the first corner, the popup shows `Distance  12.5 cm` — from the last placed point to the preview point.
- Once `_draft.Count >= 2`, it also shows `Angle  135°  ↰` — the **interior angle** at the previous dot between the incoming side and the preview side. A dotted arc at a fixed screen radius around the previous dot shows the same angle.
- While no angle is typed, the guide flips to the interior (smaller) side as the pointer crosses the previous line. Once an angle is typed, the side shown is frozen and the typed value replaces the displayed angle on that side.
- The popup **follows the pointer**, using the same offset logic as the existing `measure` pill: it sits beside the pointer, offset away from the previous side (or above it with no previous side), and is clamped to the viewport.
- Existing per-side length labels stay; any label that would overlap the popup is hidden.
- The preview point remains the current `PolygonPoint(world)` result, including Shift snapping when no field is typed.

### Typing a distance
- With at least one placed corner, typing a digit or `.` activates the **Distance** field.
- The preview is placed exactly that distance from the last point, along the current cursor direction (the angle stays live).
- Typed distance is exact: it bypasses grid and `LengthStep` snapping. Moving the mouse changes the angle, not the distance.
- The popup shows the typed text in a bordered **text box** with the unit (`cm`/`in`) outside it. When the field starts empty, the caret is at the left of the box and the live value is a dim placeholder; once typing starts, the typed number is shown with the caret after it.

### Tab and the angle
- **Tab** switches to the **Angle** field. The distance value stays locked if it was typed; otherwise the distance stays live from the cursor.
- Typing an angle (degrees, `0 ≤ angle < 360`) places the preview at that **interior angle** from the previous side, on the tracked side. The tracked side starts on the acute side and stays there; moving across the previous line shows a reflex angle instead of flipping to the acute supplement.
- No previous side exists (only one corner placed): the Angle field is hidden/disabled; Tab does nothing and the popup shows Distance only.
- **Tab from Angle returns to Distance.** Enter or click places the point; there is no auto-placement.
- Typed angle is exact: it overrides Shift's 15° snapping. The untyped field keeps following the cursor.

### Placing the point
- **Enter** or a click places the preview point exactly. Enter must place the point, not finish the polygon, while construction input is active.
- The typed distance and angle are cleared immediately after placement. The new point becomes the anchor; the popup returns to live values for the next side.
- Clicking the first corner, double-clicking, or Enter with no active construction input keeps the existing finish behavior.
- Esc clears the typed values first; Esc again (or Esc with no active input) cancels the polygon.

### Input state machine
```mermaid
stateDiagram-v2
    [*] --> Live
    Live --> Distance: digit / .
    Live --> Angle: Tab (only with a previous side)
    Distance --> Angle: Tab
    Angle --> Distance: Tab
    Distance --> Live: Esc
    Angle --> Live: Esc
    note right of Distance: Backspace edits the number and is consumed even when empty
    note right of Angle: Backspace edits the number and is consumed even when empty
    Distance --> Live: Enter / click places point
    Angle --> Live: Enter / click places point
    Live --> [*]: finish / cancel / tool change
```

## Geometry and Semantics

### Distance
- `liveDistance = |cursor - anchor|` in cm.
- `distance = typedDistance ?? liveDistance`.
- Parse the typed value in the current display unit:
  - cm: value as-is.
  - inches: `value * 2.54`.
- Reject non-finite or `<= 0`; clamp to a small minimum (e.g. `0.01 cm`) and show the field invalid rather than placing a degenerate point.

### Interior angle
- Let `anchor = _draft[^1]`, `previous = _draft[^2]` (when it exists).
- `back = normalize(previous - anchor)` points from the anchor back along the incoming side; `out = normalize(cursor - anchor)` is the new side.
- The oriented turn from `back` to `out` is `turn = atan2(cross(back, out), dot(back, out))` in `(-π, π]`.
- The guide tracks one side `s ∈ {+1, -1}`:
  - **While no angle is typed**, it flips to the interior (smaller) angle: `s = sign(turn)` and `α = |turn|`, so `α` is in `[0, 180]`. Moving across the previous line flips the side instead of showing a reflex angle.
  - **Once an angle is typed**, the side shown at that moment is frozen. The typed value replaces the displayed angle on that side, so `α` can be reflex (`0 ≤ α < 360`).
- A typed angle is used verbatim: `direction = rotate(back, s * α)`. No acute-supplement conversion. `360` is rejected as out of range.
- A dotted arc is drawn around the previous dot at a fixed screen radius, sweeping from the previous side through the displayed angle on the tracked side.
- `180°` continues straight; `90°` turns perpendicular on the tracked side; `270°` is the reflex perpendicular on the frozen side.
- With only one corner, there is no previous side: no angle guide, no arc, and no Angle field.

### Combining typed and live values
- Both typed: `point = anchor + rotate(back, s * typedAngle) * typedDistance`.
- Distance typed only: `point = anchor + out * typedDistance`.
- Angle typed only: `point = anchor + rotate(back, s * typedAngle) * liveDistance`.
- Neither: existing `PolygonPoint(world)` behavior, including Shift snapping.
- Typed fields are exact and bypass `GridStep`/`LengthStep`/15° snapping. Untyped fields follow the existing Shift behavior.

## Architecture

### 1. Transient state in `PatternEditor`
Add a small state object, not a document model change:

| Field | Meaning |
| --- | --- |
| `ConstructionField Field` | `None`, `Distance`, `Angle` |
| `string DistanceText` | Raw typed distance, display units |
| `string AngleText` | Raw typed interior angle, degrees |
| `int TrackedSide` | `0` until the first guide, then `+1`/`-1`; kept for the whole side |
| `bool Active` | `Field != None`; also drives shortcut suppression |

Suggested shape:
```csharp
private enum ConstructionField { None, Distance, Angle }

private sealed class ConstructionInput
{
    public ConstructionField Field;
    public string DistanceText = "";
    public string AngleText = "";
    public int TrackedSide; // 0 until chosen; then +1 or -1 for the current vertex
    public bool Active => Field != ConstructionField.None;
}

private readonly ConstructionInput _construction = new();
```

Add a display-unit scale on the editor, set by `AppController` alongside `LengthStep`:
```csharp
public float DisplayUnitToCm { get; set; } = 1f; // 2.54 when imperial
```

### 2. Guide computation
Refactor `PolygonPoint` so the same computation feeds the preview and the scene payload:

```csharp
private readonly record struct ConstructionGuide(
    Vector2 Anchor,
    Vector2? Previous,
    Vector2 Preview,
    float LiveDistance,
    float? LiveInteriorAngle,
    float Distance,
    float? InteriorAngle,
    int Side,
    ConstructionField Field);

private ConstructionGuide? BuildGuide(Vector2 world)
```

- `BuildGuide` returns `null` when `_draft.Count == 0`.
- It parses `DistanceText`/`AngleText` once per call (cheap; called on pointer move/key press).
- When a previous side exists and `TrackedSide == 0`, it sets `TrackedSide = sign(turn)` (or keeps `+1` when exactly collinear). The side is not recomputed until the point is placed.
- `PolygonPoint(world)` returns `BuildGuide(world)?.Preview ?? world`.
- `PointerMove` and every key edit call a small `RefreshDraftCursor()`:
  ```csharp
  _draftCursor = PolygonPoint(_draftCursorRaw);
  Changed?.Invoke();
  ```
  The existing `Constrain` setter already does this; reuse the helper.

### 3. Keyboard API
Expose a single key entry point so the editor owns parsing, units, and state:

```csharp
public bool ConstructionKey(int key, string text, bool shift, bool ctrl, bool alt);
public bool ConstructionTyping { get; }
```

Behavior:
- Digits, `.`, `,`, `-`: append to the active field (or activate Distance if none); accept.
- `Backspace`: remove the last character; keep the field active when it becomes empty and consume the key. An empty field does nothing — it never falls through to delete or navigation.
- `Tab`: switch Distance ↔ Angle; **Tab from Angle returns to Distance**. Activate Angle even if Distance was not typed, when a previous side exists; accept. Reject when no previous side.
- `Enter`/`Return`: if construction is active, place the preview point; accept. Otherwise return `false` so the normal polygon finish runs. There is no auto-placement.
- `Esc`: if construction is active, clear it; accept. Otherwise return `false` so the normal cancel runs.
- Any other key: return `false`.

`AppController` forwards this to QML:
```csharp
public bool ConstructionKey(int key, string text, bool shift, bool ctrl, bool alt)
    => _editor.ConstructionKey(key, text, shift, ctrl, alt);
public bool ConstructionTyping => _editor.ConstructionTyping;
```

### 4. QML key routing and shortcut suppression
- `PatternView.Keys.onPressed` already handles Shift. Extend it:
  ```qml
  Keys.onPressed: (e) => {
      if (e.key === Qt.Key_Shift) { App.constrain = true; return }
      if (root.scene.tool === "Polygon" && root.scene.draft
          && App.constructionKey(e.key, e.text, (e.modifiers & Qt.ShiftModifier) !== 0,
                                (e.modifiers & Qt.ControlModifier) !== 0,
                                (e.modifiers & Qt.AltModifier) !== 0)) {
          e.accepted = true
      }
  }
  ```
- `Main.qml` currently suppresses non-modifier shortcuts while `window.typing`. Add construction typing:
  ```qml
  readonly property bool typing: activeFocusItem !== null && activeFocusItem.cursorPosition !== undefined
  // shortcut filter uses: (window.typing || App.constructionTyping)
  ```
- The view already calls `forceActiveFocus()` on mouse press, so after placing the first corner the key events reach it.
- If shortcut ordering proves unreliable, fall back to a small QML `TextInput` overlay focused during the polygon draft; that makes `window.typing` true automatically. The `Keys.onPressed` route is preferred because it keeps the popup on the Canvas and avoids focus fights.

### 5. Scene payload
Extend the draft block in `PatternEditor.SceneJson`:

```json
"construction": {
  "anchor": [200, 0],
  "previous": [230, 0],
  "preview": [200, 20],
  "cursor": [200, 20],
  "liveDistance": 20,
  "liveInteriorAngle": 90,
  "distance": 20,
  "interiorAngle": 90,
  "trackedSide": 1,
  "field": "angle",
  "distanceText": "",
  "angleText": "90",
  "active": true
}
```

- `cursor` is the raw pointer in pattern coordinates; the popup follows it. `preview` is the effective point after typed values and snapping.
- `distance`/`interiorAngle` are the effective values (typed when present, otherwise live), in cm/degrees.
- `interiorAngle` is the interior angle at `anchor`, in `[0, 360)`.
- `liveDistance`/`liveInteriorAngle` are always from the raw cursor, so the popup can show the other field as live.
- `trackedSide` is `+1`/`-1`; the side is fixed for the current vertex.
- `previous` is absent when there is no previous side.
- The preview point is also the last point of `draft`, so the QML already draws the guide line; `construction` drives the popup.

### 6. Popup rendering
- Add a `guide` helper in `PatternView.qml` next to `measure` (`:212-222`), drawing a rounded popup:
  - Row 1: `Distance  [number] cm/in`
  - Row 2: `Angle  [number]°  ↰/↱` (hidden when no previous side)
  - The active number sits in a bordered **text box**. When the typed text is empty the caret is at the left of the box and the live value is a dim placeholder; once typing starts the number is shown with the caret after it.
  - Hint row: `Tab: distance/angle   Enter/click: place` (localized).
- Position the popup at `construction.cursor` (the raw pointer), offset with the same normal logic as the `measure` pill; clamp to the viewport.
- Draw it after the draft and existing measures so it stays on top.
- Hide any `draftMeasures` label that would overlap the popup.

### 7. Lifecycle
Clear the construction state in:
- `FinishPolygon` (also clears `_draft`/`_draftCursor`).
- `Cancel`.
- `PatternTool` setter (through `Cancel`).
- After placing a point in `PointerDown`/`ConstructionKey(Enter)`.
- On a document change/undo while a polygon is being drafted (listen to the existing workspace/history change signal if available; otherwise clear when the draft's pieces disappear).

The state is never serialized and never enters `History`. Only the final `AddPiece` is an undo step, as today.

## Implementation Plan
1. **Core guide math**
   - Add `ConstructionField`, `ConstructionInput`, `DisplayUnitToCm`.
   - Add `BuildGuide(world)`, `PolygonPoint` delegation, and `RefreshDraftCursor()`.
   - Keep the existing Shift snapping path for untyped fields.
2. **Keyboard and placement**
   - Add `ConstructionKey`, `ConstructionTyping`, and the place-point path.
   - Make `Enter` place while active; keep finish behavior otherwise.
   - Clear state after placement.
3. **Payload**
   - Emit `construction` from `SceneJson`.
   - Hide any `draftMeasures` label that would overlap the popup.
4. **QML**
   - Route keys from `PatternView`.
   - Add the two-row popup that follows the pointer, with a text box and caret for the active number.
   - Add `App.constructionTyping` to `Main.qml`'s shortcut filter.
5. **Units/localization**
   - Set `DisplayUnitToCm` from `AppController.Imperial`.
   - Add `Distance`, `Angle`, `Tab: distance/angle`, `Enter/click: place` to the catalogs.
6. **Tests**
   - Core: interior-angle math, tracked side staying fixed, reflex angles, exact distance/angle placement, units, clearing, Shift precedence, first dot with no guide, first side with distance only, Enter/Esc/Backspace/Tab behavior.
   - QML smoke: type a distance, Tab, type an angle, Enter; assert the placed point and popup payload; assert Tab from Angle returns to Distance; assert shortcuts are suppressed while typing; assert imperial input converts.
7. **Docs**
   - Update the Polygon section of `docs/USER_GUIDE.md` with the guide and typed input.
   - Note in the guide that the values are transient; saved constraints are future work.

## Edge Cases and Decisions
- **First dot**: no popup, no distance, no angle, no input.
- **No previous side**: distance only; Angle hidden/disabled.
- **Zero or negative distance**: reject/clamp; do not place a duplicate point.
- **Angle range**: accept `0 ≤ angle < 360` verbatim on the tracked side; `360` and invalid values are rejected. Reflex angles are allowed; no acute-supplement conversion.
- **Tracked side**: chosen once from the acute side when the previous dot is placed; it stays fixed for the whole side. Crossing the previous line shows a reflex angle instead of flipping.
- **Cursor exactly on the previous side**: keep the already tracked side; if none, default to `+1`.
- **Cursor exactly on the anchor**: `out` has no direction; keep the last direction (or the previous side's forward direction) for the live angle instead of dividing by zero.
- **Shift while a field is typed**: typed field stays exact; the other field may still snap.
- **Typed value then mouse leaves the view**: the preview stays at the typed value; the live field updates when the mouse returns.
- **Typing while the polygon has no corners**: ignore; the normal shortcuts apply.
- **Typing while another tool is active**: ignore.
- **Clicking while a field is active**: place the computed preview, not the raw cursor.
- **Double-click finish**: clear input first, then finish.
- **Undo/redo during draft**: clear typed values; the draft is transient.
- **Popup position**: follows the pointer with the `measure`-style offset; hide any side label it overlaps.
- **Backspace on an empty number**: consumed, does nothing; it never navigates or deletes.

## Risks
| Risk | Mitigation |
| --- | --- |
| Single-key shortcuts fire while typing digits | `App.constructionTyping` in the `Shortcut` filter; accept the key in `Keys.onPressed`; test in the smoke pass. |
| Tab moves focus instead of switching fields | Accept the Tab key while construction is active; keep focus on the 2D view. |
| Angle side flips unexpectedly near collinearity | Choose the tracked side once and keep it; show the side marker; test exact-collinear and reflex cases. |
| Units/locale parsing differences | Centralize parsing in the editor; accept `.` and `,`; convert with `DisplayUnitToCm`; test imperial. |
| Typed values conflict with Shift snapping | Typed fields override; document the precedence. |
| Popup overlaps existing side labels | Hide any side label that overlaps the popup; clamp the popup to the viewport. |
| Stale values after undo/tool change | Clear in `Cancel`, `FinishPolygon`, `PatternTool`, and on document changes. |

## Future: Saved Constraints
- Keep the guide state separate from `PatternPoint`/`PatternPiece` so it can later become a `ConstructionConstraint`:
  - `DistanceCm`, `AngleDegrees`, `Side`, optional `ReferencePointId`/`ReferenceEdge`.
  - Serialized with the piece/points, edited by selecting the point/edge, and maintained through insert/delete/cut/mirror like seams.
- The transient helper can then be the input surface for creating/editing those constraints without changing the interaction.

## Decisions
1. **Angle**: interior angle, always. It is measured at the previous dot between the incoming side and the new side; `180°` is straight, `90°` is perpendicular. While untyped it flips to the interior (smaller) side; a typed angle freezes the shown side and can be reflex. A dotted arc at a fixed radius shows it.
2. **Placement**: Enter or click places the point. There is no auto-placement.
3. **First dot**: no distance or angle guide, and no construction input.
4. **Typed angle**: any value in `[0, 360)` is placed verbatim on the side shown when typing starts. No acute-supplement conversion; the typed angle is discarded when the point is placed.
5. **Tab**: toggles Distance ↔ Angle. Tab from Angle returns to Distance.
6. **Typed distance**: exact; no `LengthStep`/`GridStep` snapping.
7. **Popup**: follows the pointer with the `measure`-style offset; the active number sits in a text box, the caret starts at its left, and Backspace edits only that number (an empty number is consumed and does nothing). Hide any side label it overlaps.
