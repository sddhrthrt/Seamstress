# Segment Concept Implementation Tracking

## Step 1 – Model scaffolding (Status: ✅ Complete)
- **Scope:** PatternSegment model, Document segment list & helpers, PatternPiece.SegmentId.
- **Artifacts:** `PatternSegment` class, `Document.Segments`, helper APIs (`FindSegment`, `SegmentsOfPiece`, `SegmentInstances`), cloning updates, tests (`SegmentModelTests`, `DocumentTests` additions).
- **Notes:** Verified via `dotnet test` targeting new segment regression suite.
## Step 2 – Workspace plumbing (Status: ✅ Complete)
- **Scope:** Workspace selection state, conversion/detach APIs, propagation helper, sanitization.
- **Artifacts:** `Workspace.SelectedSegmentId`, `SelectSegment`, `ConvertPiecesToSegment`, `DetachSegmentInstance`, `ExecuteSegmentEdit`, propagation + cleanup helpers, and Sanitize integration.
- **Verification:** `SegmentWorkspaceTests` cover conversion, detach, execute-edit propagation; targeted `dotnet test` suite run.

## Step 3 – Layers API & UI (Status: ✅ Complete)
- **Goal:** expose segments in `App.layers()` and render/select them in `LayersPanel.qml`.
- **Artifacts:** per-garment collapsible Segments row, segment rows with prototype/instance ids, segment selection API, piece lock indicators, and smoke assertions for payload, collapse, selection, and highlighting.
- **Verification:** `./build.sh run --smoke /tmp/seamstress-segment-smoke` passed, including all segment layers assertions.

## Step 4 – Pattern editor integration (Status: ✅ Complete)
- **Scope:** keep segment selection separate from piece selection, and route geometry edits through the segment prototype.
- **Artifacts:** prototype-only point editing, transforms, curve edits, point insertion/deletion with instance propagation; linked pieces are read-only outside segment mode and all instances stay highlighted.
- **Verification:** `./build.sh run --smoke /tmp/seamstress-segment-editor` passed, including propagation, undo/redo, and independent-edit lock assertions.

## Step 5 – Instance placement (Status: ✅ Complete)
- **Scope:** let linked pieces move on the 2D pattern plane without unlocking their points.
- **Artifacts:** linked pieces drag by `Origin` in Select mode, and a child dragged while its segment is selected moves independently as an ordinary move undo step; point editing stays on the prototype.
- **Verification:** `SegmentWorkspaceTests` covers movement both outside and inside segment mode, point positions staying fixed, and undo; targeted `dotnet test` passed.
