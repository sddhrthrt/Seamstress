using System.Linq;
using Seamstress.Core.Model;
using Xunit;

namespace Seamstress.Tests;

public class SegmentModelTests
{
    [Fact]
    public void DocumentCloneKeepsSegmentsIndependent()
    {
        var (doc, prototype, _, segment) = BuildSegmentedDocument();

        var clone = doc.Clone();
        var cloneSegment = Assert.Single(clone.Segments);

        Assert.NotSame(segment, cloneSegment);
        Assert.Equal(segment.Id, cloneSegment.Id);
        Assert.Equal(segment.PrototypePieceId, cloneSegment.PrototypePieceId);
        Assert.True(cloneSegment.InstanceIds.SetEquals(segment.InstanceIds));

        var extraId = Document.NewId();
        cloneSegment.Name = "Clone Only";
        cloneSegment.InstanceIds.Add(extraId);

        Assert.Equal("Linked Segment", segment.Name);
        Assert.DoesNotContain(extraId, segment.InstanceIds);

        var clonePrototype = clone.FindPiece(prototype.Id);
        Assert.NotNull(clonePrototype);
        Assert.Equal(cloneSegment.Id, clonePrototype!.SegmentId);
    }

    [Fact]
    public void DocumentSegmentHelpersReturnLivePieces()
    {
        var (doc, prototype, instance, segment) = BuildSegmentedDocument();

        var owningSegments = doc.SegmentsOfPiece(instance.Id).ToList();
        Assert.Single(owningSegments);
        Assert.Equal(segment.Id, owningSegments[0].Id);

        var linkedPieces = doc.SegmentInstances(segment.Id).Select(p => p.Id).OrderBy(id => id).ToList();
        var expected = new[] { instance.Id, prototype.Id }.OrderBy(id => id).ToList();
        Assert.Equal(expected, linkedPieces);

        doc.Garments[0].Pieces.Remove(instance);
        var remaining = doc.SegmentInstances(segment.Id).Select(p => p.Id).ToList();
        Assert.Single(remaining);
        Assert.Equal(prototype.Id, remaining[0]);

        Assert.Empty(doc.SegmentsOfPiece(Document.NewId()));
    }

    private static (Document doc, PatternPiece prototype, PatternPiece instance, PatternSegment segment) BuildSegmentedDocument()
    {
        var doc = new Document();
        var garment = new Garment { Name = "Test Garment" };
        var prototype = new PatternPiece { Name = "Prototype" };
        var instance = new PatternPiece { Name = "Instance" };
        garment.Pieces.Add(prototype);
        garment.Pieces.Add(instance);
        doc.Garments.Add(garment);

        var segment = new PatternSegment
        {
            Name = "Linked Segment",
            PrototypePieceId = prototype.Id,
        };
        segment.InstanceIds.Add(prototype.Id);
        segment.InstanceIds.Add(instance.Id);
        doc.Segments.Add(segment);

        prototype.SegmentId = segment.Id;
        instance.SegmentId = segment.Id;

        return (doc, prototype, instance, segment);
    }
}
