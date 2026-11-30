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
