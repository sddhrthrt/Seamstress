# Segment Concept Architecture Plan

## Context and Goal
- Pants workflow today: mirroring produces two unrelated `PatternPiece`s, so geometry edits must be reapplied manually. We need a reusable "segment" concept so multiple pieces (including mirrored legs) stay in sync automatically.
- Scope of this document: only the foundational architecture for segments (data model, selection, UI plumbing, propagation contracts). Drafting, persistence upgrades, and UX polish will build on this plan later.

## Current Constraints
1. **Document model** — `Document` currently carries garments, groups, pieces, colliders only (`src/Seamstress.Core/Model/Document.cs`). Every edit mutates `PatternPiece.Points`/`Holes` directly; undo/redo clones whole garments and pieces.
2. **Layers panel + selection** — `App.layers()` exposes garments/groups/pieces for `LayersPanel.qml`. `Workspace.SelectLayer()` only knows those kinds. Selecting something drives both highlighting and which objects the Pattern view edits.
3. **History semantics** — All edits go through `Workspace.History.Execute`, which expects per-piece mutations (mirror, duplicate, cut, inset, etc.). Segment-aware edits must stay atomic so undo/redo keeps prototype + instances consistent.
4. **Mesh + drape caches** — mesh keys hash per-piece geometry; when points move, code explicitly calls `ClearDrape()` / `ClearPins()`. Segment propagation must preserve those invariants for every instance.
5. **Serialization** — `GarmentFile` only serializes garments → pieces. Adding segments requires a format bump plus load/save logic, though compatibility isn’t required immediately.

## High-Level Design
### 1. Core Model Additions
- `Document.Segments : List<PatternSegment>` where `PatternSegment` stores:
  - `Id`, `Name`.
  - `PrototypePieceId` – points to the piece that owns the authoritative geometry.
  - `InstanceIds : HashSet<string>` – piece ids linked to the segment (prototype included).
  - Optional metadata (creation timestamp, description) for future UX affordances.
- `PatternPiece.SegmentId` (nullable). When set, geometry edits are blocked unless routed through the owning segment.
- Helper APIs on `Document`/`Workspace`:
  - `FindSegment(string id)`, `SegmentsOfPiece(string pieceId)`.
  - `SegmentInstances(string segmentId)` returning live `PatternPiece` refs.

### 2. Layers Tree & Selection Flow
- Add a dedicated "Segments" root node per garment in the layers JSON payload. Each child row represents a segment; prototype piece remains listed under its usual group as well.
- `LayersPanel.qml` updates:
  - New row `kind === "segment"` rendered with its own icon and lock indicator.
  - Selecting a segment highlights all its instances (pieces stay in their existing locations but receive the highlight state).
  - Context menu entries: "Convert selection to segment", "Detach from segment", "Duplicate segment" (hooks stubbed initially).
- `Workspace.SelectLayer` gains a branch for segment ids: selecting sets `SelectedSegmentId`, snapshots highlighted piece ids, and switches Pattern view into segment-edit mode (see next section).

### 3. Editing Pipeline (Prototype-as-piece)
- **Editing target**: when `SelectedSegmentId != null`, Pattern view operates on the prototype piece (tracked via `PatternSegment.PrototypePieceId`).
- **Propagation contract**:
  1. Pattern editor applies geometry changes to the prototype only.
  2. `PatternPiece.CopyGeometryFrom` copies `Points` and `Holes` (positions, curve handles, and topology) to each instance; each piece retains its own `Origin`/placement.
  3. Drape caches and pins are reset on the prototype and instances. Seam records are not copied; operations that change edge indices update each instance's seam references separately.
- **Lock UX**: pieces tied to a segment advertise a small lock glyph in Layers panel and Pattern view selection overlays. Attempting to edit them outside segment mode shows a toast "Unlock from segment to edit independently"; the action is routed to `Workspace.DetachFromSegment(pieceId)` if confirmed.

### 4. History & Undo
- Introduce helper `Workspace.ExecuteSegmentEdit(segmentId, action)` that:
  - Wraps a `History.Execute` call naming the segment.
  - Runs `action(Document doc, PatternSegment segment, PatternPiece prototype)` to mutate the prototype geometry.
  - Re-applies geometry to each instance in the same history step.
- Ensure cloned documents carry segment collections (update `Document.Clone`, `Garment.Clone`, `PatternPiece.Clone`).
- Add sanitization to `Workspace.Sanitize()` removing segment ids whose prototype/instances were deleted via undo.

### 5. Serialization (stubbed for later)
- Note: compatibility deferred, but plan now so fields have clear names.
  - File structure: add top-level `"segments"` array, each entry `{ "id", "name", "prototype", "instances": [] }`.
  - Pieces gain optional `"segment": "segment-id"` flag.
  - Loading code must rebuild the bidirectional links and verify prototype presence.

## Implementation Plan
1. **Model scaffolding**
   - Define `PatternSegment` class and add `Document.Segments` with clone support.
   - Extend `PatternPiece` with `SegmentId` and ensure existing cloning/duplicate paths copy it.
   - Add helper methods (`Document.FindSegment`, `Workspace.SegmentInstances`, etc.).
2. **Workspace plumbing**
   - Add `SelectedSegmentId`, `SelectSegment(...)`, sanitization, and `ConvertPiecesToSegment / DetachSegmentInstance` APIs (no UI yet).
   - Implement propagation helper for geometry copying.
3. **Layers API & UI**
   - Update `App.layers()` to emit segment rows grouped under each garment with references to their prototype piece ids.
   - Teach `LayersPanel.qml` to render, select, and highlight segment rows.
4. **Pattern editor integration**
   - When `SelectedSegmentId` is set, Pattern view restricts editable pieces to the prototype and highlights all instances.
   - Hook `Workspace.ExecuteSegmentEdit` into the editing actions triggered from Pattern view (point move, transform, etc.) when in segment mode.
5. **User actions & feedback**
   - Add context menu items/buttons for creating a segment from selection and for detaching pieces.
   - Provide toast/warning messaging when a locked piece is edited outside its segment.
6. **Serialization pass (later milestone)**
   - Bump format version, write/load segments, add migration guard for missing prototypes.

## Risk & Mitigation
| Risk | Mitigation |
| --- | --- |
| Prototype piece deleted or undo’d while segment still referenced | Sanitize segments after every history change; auto-promote another instance as prototype or dissolve segment with warning. |
| Partial propagation leaves seams inconsistent | Segment propagation must call existing seam-maintenance helpers (e.g. re-run `Outline.Bounds`, `ClearDrape`). Add unit tests asserting that seams referencing instance edges survive propagation. |
| Pattern editor accidentally edits non-prototype while in segment mode | Pattern view should make non-prototype instances read-only overlays (hit-testing disabled) and visually differentiate the prototype (bold outline). |
| Performance hit when segments have many instances | Propagation copies only outline and hole point data; each instance keeps its placement. If needed, throttle to dirty instances (track hash of last applied geometry). |

## Next Steps
- Validate the scaffolding plan with a spike test (`Workspace` unit test) once model helpers are in place.
- After serialization lands, update smoke tests to cover selecting a segment row and ensuring all instances highlight.
- Future extension: allow non-prototype instances to override physics and other metadata while still inheriting outline geometry; placement is already instance-local.
