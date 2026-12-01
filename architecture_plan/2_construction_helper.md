# Construction Helper Plan

## Context and Goal
- Drawing a polygon currently shows a length label for every side, including the side from the last placed point to the cursor (`PatternEditor.SceneJson` → `draftMeasures`, drawn by `PatternView.qml`'s `measure`).
- The user wants a **construction helper** while the Polygon tool is active:
  - Move the mouse after placing a point → a popup shows the distance from the previous point.
  - Once a previous side exists → the popup also shows the acute angle from that previous side, with the side (left/right) it turns to.
  - Type a number → it becomes the exact distance of the next point.
  - Press **Tab**, type another number → it becomes the exact angle of the next side, on the acute-angle side chosen by the cursor.
  - The next dot is placed at that exact point (Enter or click).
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
- After the first corner, the popup shows:
  - `Distance  12.5 cm` — from the last placed point to the preview point.
  - Once `_draft.Count >= 2`: `Angle  45°  ↰` — the acute angle between the previous side and the preview side, plus a left/right marker.
- The popup sits beside the preview point, offset perpendicular to the side, using the same visual language as the existing `measure` pill.
- The existing per-side length labels stay; the current side's label is hidden while the popup is visible to avoid double text.
- The preview point remains the current `PolygonPoint(world)` result, including Shift snapping when no field is typed.

### Typing a distance
- With at least one placed corner, typing a digit or `.` activates the **Distance** field.
- The preview is placed exactly that distance from the last point, along the current cursor direction (the angle stays live).
- Typed distance overrides grid/length snapping. Moving the mouse changes the angle, not the distance.
- The popup shows the typed text and the unit (`cm`/`in`), with a caret/active highlight.

### Tab and the angle
- **Tab** switches to the **Angle** field. The distance value stays locked if it was typed; otherwise the distance stays live from the cursor.
- Typing an angle (degrees) places the preview at that acute angle from the previous side, on the side the cursor is on.
- If no previous side exists (only one corner placed), the Angle field is disabled/hidden; Tab does nothing and the popup shows only Distance.
- **Shift+Tab** returns to Distance. **Tab** from Angle may either cycle back to Distance or place the point; recommendation: cycle back, with **Enter** placing (see open questions).
- Typed angle overrides Shift's 15° snapping. The untyped field keeps following the cursor.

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
    Live --> Angle: Tab
    Distance --> Angle: Tab
    Angle --> Distance: Shift+Tab / Tab
    Distance --> Live: Esc / Backspace when empty
    Angle --> Live: Esc / Backspace when empty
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

### Angle
- Let `anchor = _draft[^1]`, `previous = _draft[^2]` (when it exists), `prevDir = normalize(anchor - previous)`, `cursorDir = normalize(cursor - anchor)`.
- The live turn is `turn = atan2(cross(prevDir, cursorDir), dot(prevDir, cursorDir))` in `(-π, π]`.
- The displayed/typed angle is the **acute deviation from the previous side's forward direction**:
  - `acute = min(|turn|, π - |turn|)` in `[0, π/2]`.
  - `side = sign(turn)` (+1 left, -1 right), retaining the last non-zero side when the cursor is exactly collinear.
- A typed angle `α` (degrees, recommended range `0..90`) produces `turn = side * α` and `direction = rotate(prevDir, turn)`.
- `0°` means continue in the previous forward direction. The side marker is irrelevant at 0°.
- If the user types an obtuse angle, recommendation: clamp to 90° and show a hint; the acute guide is the contract. (See open questions.)
- With only one corner, there is no previous side: no angle guide and no Angle field.

### Combining typed and live values
- Both typed: `point = anchor + rotate(prevDir, side * typedAngle) * typedDistance`.
- Distance typed only: `point = anchor + normalize(cursor - anchor) * typedDistance`.
- Angle typed only: `point = anchor + rotate(prevDir, side * typedAngle) * liveDistance`.
- Neither: existing `PolygonPoint(world)` behavior, including Shift snapping.
- Typed fields are exact and bypass `GridStep`/`LengthStep`/15° snapping. Untyped fields follow the existing Shift behavior.

## Architecture

### 1. Transient state in `PatternEditor`
Add a small state object, not a document model change:

| Field | Meaning |
| --- | --- |
| `ConstructionField Field` | `None`, `Distance`, `Angle` |
| `string DistanceText` | Raw typed distance, display units |
| `string AngleText` | Raw typed angle, degrees |
| `int LastSide` | Last non-zero side (+1/-1), used when the cursor is collinear |
| `bool Active` | `Field != None`; also drives shortcut suppression |

Suggested shape:
```csharp
private enum ConstructionField { None, Distance, Angle }

private sealed class ConstructionInput
{
    public ConstructionField Field;
    public string DistanceText = "";
    public string AngleText = "";
    public int LastSide = 1;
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
    float? LiveAngle,
    float Distance,
    float? Angle,
    int Side,
    ConstructionField Field);

private ConstructionGuide? BuildGuide(Vector2 world)
```

- `BuildGuide` returns `null` when `_draft.Count == 0`.
- It parses `DistanceText`/`AngleText` once per call (cheap; called on pointer move/key press).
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
- `Backspace`: remove the last character; deactivate the field when empty; accept.
- `Tab`: switch Distance ↔ Angle (Shift+Tab backwards); activate Angle even if Distance was not typed, when a previous side exists; accept. Reject when no previous side.
- `Enter`/`Return`: if construction is active, place the preview point; accept. Otherwise return `false` so the normal polygon finish runs.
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
  "preview": [230, 20],
  "liveDistance": 20,
  "liveAngle": 90,
  "distance": 20,
  "angle": 90,
  "side": 1,
  "field": "angle",
  "distanceText": "",
  "angleText": "90",
  "active": true
}
```

- `distance`/`angle` are the effective values (typed when present, otherwise live), in cm/degrees.
- `liveDistance`/`liveAngle` are always from the raw cursor, so the popup can show the other field as live.
- `previous` is absent when there is no previous side.
- The preview point is also the last point of `draft`, so the QML already draws the guide line; `construction` drives the popup.

### 6. Popup rendering
- Add a `guide` helper in `PatternView.qml` next to `measure` (`:212-222`), drawing a two-row rounded pill:
  - Row 1: `Distance  <value or typed text> cm/in`
  - Row 2: `Angle  <value or typed text>°  ↰/↱` (hidden when no previous side)
  - Active field highlighted; caret drawn as a `|` after the text.
  - Hint row: `Tab: angle   Enter: place` (localized).
- Position it near the preview point, offset perpendicular to the current side, clamped to the viewport.
- Draw it after the draft and existing measures so it stays on top.
- Hide the current side's `draftMeasures` label while the guide is visible to avoid overlapping pills.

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
   - Hide the current side's `draftMeasures` label when the guide is active.
4. **QML**
   - Route keys from `PatternView`.
   - Add the two-row popup and caret.
   - Add `App.constructionTyping` to `Main.qml`'s shortcut filter.
5. **Units/localization**
   - Set `DisplayUnitToCm` from `AppController.Imperial`.
   - Add `Distance`, `Angle`, `Tab: angle`, `Enter: place` to the catalogs.
6. **Tests**
   - Core: angle math, side selection, distance/angle placement, units, clearing, Shift precedence, first-side no angle, Enter/Esc/Backspace/Tab behavior.
   - QML smoke: type a distance, Tab, type an angle, Enter; assert the placed point and popup payload; assert shortcuts are suppressed while typing; assert imperial input converts.
7. **Docs**
   - Update the Polygon section of `docs/USER_GUIDE.md` with the guide and typed input.
   - Note in the guide that the values are transient; saved constraints are future work.

## Edge Cases and Decisions
- **No previous side**: only Distance; Angle hidden/disabled.
- **Zero or negative distance**: reject/clamp; do not place a duplicate point.
- **Angle > 90°**: recommendation clamp to 90° and show the acute value; see open questions.
- **Cursor exactly on the previous side**: keep the last non-zero side for the typed angle.
- **Shift while a field is typed**: typed field stays exact; the other field may still snap.
- **Typed value then mouse leaves the view**: the preview stays at the typed value; the live field updates when the mouse returns.
- **Typing while the polygon has no corners**: ignore; the normal shortcuts apply.
- **Typing while another tool is active**: ignore.
- **Clicking while a field is active**: place the computed preview, not the raw cursor.
- **Double-click finish**: clear input first, then finish.
- **Undo/redo during draft**: clear typed values; the draft is transient.

## Risks
| Risk | Mitigation |
| --- | --- |
| Single-key shortcuts fire while typing digits | `App.constructionTyping` in the `Shortcut` filter; accept the key in `Keys.onPressed`; test in the smoke pass. |
| Tab moves focus instead of switching fields | Accept the Tab key while construction is active; keep focus on the 2D view. |
| Angle side flips unexpectedly near collinearity | Retain the last non-zero side; show the side marker; test exact-collinear cases. |
| Units/locale parsing differences | Centralize parsing in the editor; accept `.` and `,`; convert with `DisplayUnitToCm`; test imperial. |
| Typed values conflict with Shift snapping | Typed fields override; document the precedence. |
| Popup overlaps existing side labels | Hide the current side's label while the guide is visible; clamp the popup to the viewport. |
| Stale values after undo/tool change | Clear in `Cancel`, `FinishPolygon`, `PatternTool`, and on document changes. |

## Future: Saved Constraints
- Keep the guide state separate from `PatternPoint`/`PatternPiece` so it can later become a `ConstructionConstraint`:
  - `DistanceCm`, `AngleDegrees`, `Side`, optional `ReferencePointId`/`ReferenceEdge`.
  - Serialized with the piece/points, edited by selecting the point/edge, and maintained through insert/delete/cut/mirror like seams.
- The transient helper can then be the input surface for creating/editing those constraints without changing the interaction.

## Open Questions
1. **Angle convention**: is the acute deviation from the previous side's forward direction correct (0° = straight, 90° = perpendicular), or should the popup show the interior angle (180° = straight)?
2. **Placement trigger**: Enter/click after typing, or should the point auto-place as soon as the angle's last digit is typed?
3. **First side**: no angle (as requested), or an absolute angle from +X?
4. **Angles above 90°**: clamp to 90°, reject, or accept the acute supplement and flip the side?
5. **Tab from Angle**: cycle back to Distance, or place the point?
6. **Typed distance**: exact (recommended) or snapped to `LengthStep`/`GridStep`?
7. **Popup and existing labels**: hide the current side's length label (recommended) or keep both?
