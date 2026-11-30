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
}
