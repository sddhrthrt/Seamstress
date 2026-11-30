using System.Linq;
using System.Numerics;
using Seamstress.Core.Editing;
using Xunit;

namespace Seamstress.Tests;

public class SegmentWorkspaceTests
{
    [Fact]
    public void ConvertPiecesToSegmentCreatesUndoableSegment()
    {
        var ws = new Workspace();
        var garment = ws.AddTemplate("Skirt");
        var ids = garment.Pieces.Take(2).Select(p => p.Id).ToList();

        var segment = ws.ConvertPiecesToSegment(ids);
        Assert.NotNull(segment);
        Assert.All(ids, id => Assert.Equal(segment!.Id, ws.Document.FindPiece(id)!.SegmentId));
        Assert.Equal(ids.Count, ws.Document.FindSegment(segment!.Id)!.InstanceIds.Count);

        Assert.True(ws.History.Undo());
        Assert.Null(ws.Document.FindSegment(segment.Id));
        Assert.All(ids, id => Assert.Null(ws.Document.FindPiece(id)!.SegmentId));

        Assert.True(ws.History.Redo());
        var restored = ws.Document.FindSegment(segment.Id);
        Assert.NotNull(restored);
        Assert.All(ids, id => Assert.Equal(restored!.Id, ws.Document.FindPiece(id)!.SegmentId));
    }

    [Fact]
    public void DetachSegmentInstancePromotesPrototypeAndRemovesWhenEmpty()
    {
        var ws = new Workspace();
        var garment = ws.AddTemplate("Skirt");
        var ids = garment.Pieces.Take(2).Select(p => p.Id).ToList();
        var segment = ws.ConvertPiecesToSegment(ids)!;
        var docSegment = ws.Document.FindSegment(segment.Id)!;
        var prototypeId = docSegment.PrototypePieceId;
        var otherId = ids.First(id => id != prototypeId);

        Assert.True(ws.DetachSegmentInstance(prototypeId));
        var updated = ws.Document.FindSegment(segment.Id);
        Assert.NotNull(updated);
        Assert.Equal(otherId, updated!.PrototypePieceId);
        Assert.Equal(updated.Id, ws.Document.FindPiece(otherId)!.SegmentId);

        Assert.True(ws.DetachSegmentInstance(otherId));
        Assert.Null(ws.Document.FindSegment(segment.Id));
    }

    [Fact]
    public void ExecuteSegmentEditPropagatesGeometryToInstances()
    {
        var ws = new Workspace();
        var garment = ws.AddTemplate("Skirt");
        var ids = garment.Pieces.Take(2).Select(p => p.Id).ToList();
        var segment = ws.ConvertPiecesToSegment(ids)!;
        var segmentRecord = ws.Document.FindSegment(segment.Id)!;
        var prototypeId = segmentRecord.PrototypePieceId;
        var instanceId = ids.First(id => id != prototypeId);
        var prototype = ws.Document.FindPiece(prototypeId)!;
        var instance = ws.Document.FindPiece(instanceId)!;
        prototype.Origin = new Vector2(12, 7);
        instance.Origin = new Vector2(-4, 13);
        var prototypeOrigin = prototype.Origin;
        var instanceOrigin = instance.Origin;
        var before = instance.Points[0].Position;

        bool edited = ws.ExecuteSegmentEdit(segment.Id, "Offset prototype", (doc, _, source) =>
        {
            source.Points[0].Position += new Vector2(5, 0);
        });

        Assert.True(edited);
        Assert.Equal(prototypeOrigin, prototype.Origin);
        Assert.Equal(instanceOrigin, instance.Origin);
        Assert.Equal(prototype.Points[0].Position, instance.Points[0].Position);
        Assert.Null(instance.Drape);
        Assert.Empty(instance.Pins);
        Assert.NotEqual(before, instance.Points[0].Position);
    }

    [Fact]
    public void LinkedPieceMovesByItsPlacementOutsideSegmentMode()
    {
        var (ws, editor, segmentId, instanceId) = BuildLinkedSkirt();
        var instance = ws.Document.FindPiece(instanceId)!;
        var origin = instance.Origin;
        var points = instance.Points.Select(p => p.Position).ToList();
        ws.SelectPiece(instanceId);
        var start = origin + new Vector2(30, 20);

        editor.PointerDown(start, 1, false);
        editor.PointerMove(start + new Vector2(10, 5), 1);
        editor.PointerUp(start + new Vector2(10, 5));

        var moved = ws.Document.FindPiece(instanceId)!;
        Assert.Equal(origin + new Vector2(10, 5), moved.Origin);
        Assert.Equal(points, moved.Points.Select(p => p.Position).ToList());
        Assert.Equal(segmentId, moved.SegmentId);
        Assert.Equal("Move piece", ws.History.UndoName);
        Assert.True(ws.History.Undo());
        Assert.Equal(origin, ws.Document.FindPiece(instanceId)!.Origin);
    }

    [Fact]
    public void SegmentInstanceMovesWhileItsSegmentIsSelectedWithoutPointEdits()
    {
        var (ws, editor, segmentId, instanceId) = BuildLinkedSkirt();
        Assert.True(ws.SelectSegment(segmentId));
        var instance = ws.Document.FindPiece(instanceId)!;
        var origin = instance.Origin;
        var points = instance.Points.Select(p => p.Position).ToList();
        var start = origin + new Vector2(30, 20);

        editor.PointerDown(start, 1, false);
        editor.PointerMove(start + new Vector2(10, 5), 1);
        editor.PointerUp(start + new Vector2(10, 5));

        var moved = ws.Document.FindPiece(instanceId)!;
        Assert.Equal(origin + new Vector2(10, 5), moved.Origin);
        Assert.Equal(points, moved.Points.Select(p => p.Position).ToList());
        Assert.Equal(segmentId, ws.SelectedSegmentId);
        Assert.Empty(ws.SelectedPieces);
        Assert.Equal("Move piece", ws.History.UndoName);
        Assert.True(ws.History.Undo());
        Assert.Equal(origin, ws.Document.FindPiece(instanceId)!.Origin);
    }

    private static (Workspace Ws, PatternEditor Editor, string SegmentId, string InstanceId) BuildLinkedSkirt()
    {
        var ws = new Workspace();
        var garment = ws.AddTemplate("Skirt");
        var ids = garment.Pieces.Take(2).Select(p => p.Id).ToList();
        var segment = ws.ConvertPiecesToSegment(ids)!;
        var prototypeId = ws.Document.FindSegment(segment.Id)!.PrototypePieceId;
        var instanceId = ids.First(id => id != prototypeId);
        return (ws, new PatternEditor(ws) { Tool = PatternTool.Select }, segment.Id, instanceId);
    }
}
