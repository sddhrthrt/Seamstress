using System.Numerics;
using Seamstress.Core.Editing;
using Seamstress.Core.Geometry;
using Seamstress.Core.IO;
using Seamstress.Core.Model;
using Xunit;

namespace Seamstress.Tests;

public class ChainSeamTests
{
    private static (Workspace Ws, PatternPiece A, PatternPiece B) TwoSquares()
    {
        var ws = new Workspace();
        var a = ws.AddPiece(new[] { new Vector2(0, 0), new Vector2(20, 0), new Vector2(20, 20), new Vector2(0, 20) }, "A")!;
        var b = ws.AddPiece(new[] { new Vector2(20, 0), new Vector2(40, 0), new Vector2(40, 20), new Vector2(20, 20) }, "B")!;
        return (ws, ws.Document.FindPiece(a.Id)!, ws.Document.FindPiece(b.Id)!);
    }

    private static int ChainVertexCount(PieceMesh mesh, IReadOnlyList<int> edges)
    {
        int count = 0;
        foreach (int edge in edges)
            count += mesh.EdgeChains[edge].Length - 1;
        return count + 1;
    }

    [Fact]
    public void ChainSeamStitchesTheWholeRunAsOneEdge()
    {
        var (ws, a, b) = TwoSquares();
        var seam = ws.AddSeam(new EdgeChain(a.Id, new[] { 0, 1 }), new EdgeChain(b.Id, new[] { 2, 3 }));
        Assert.NotNull(seam);

        var mesh = Mesher.Build(ws.Document.Garments[0]);
        int count = ChainVertexCount(mesh.Pieces[0], new[] { 0, 1 });
        Assert.Equal(count, ChainVertexCount(mesh.Pieces[1], new[] { 2, 3 }));
        Assert.Equal(count, mesh.Stitches.Count);
        Assert.Equal(mesh.Pieces[0].EdgeChains[0][0], mesh.Stitches[0].VertexA);
        Assert.Equal(mesh.Pieces[1].EdgeChains[3][^1], mesh.Stitches[0].VertexB);
        Assert.Equal(mesh.Pieces[0].EdgeChains[1][^1], mesh.Stitches[^1].VertexA);
        Assert.Equal(mesh.Pieces[1].EdgeChains[2][0], mesh.Stitches[^1].VertexB);
    }

    [Fact]
    public void ChainSeamCanWrapAndCoverTheWholeLoop()
    {
        var (ws, a, b) = TwoSquares();
        Assert.NotNull(ws.AddSeam(new EdgeChain(a.Id, new[] { 3, 0 }), new EdgeChain(b.Id, new[] { 1, 2 })));
        var wrap = ws.Document.Garments[0].Seams[^1];
        Assert.Equal(new[] { 3, 0 }, wrap.A.Edges);

        var (ws2, a2, b2) = TwoSquares();
        Assert.NotNull(ws2.AddSeam(new EdgeChain(a2.Id, new[] { 0, 1, 2, 3 }), new EdgeChain(b2.Id, new[] { 0, 1, 2, 3 })));
        var mesh = Mesher.Build(ws2.Document.Garments[0]);
        int full = ChainVertexCount(mesh.Pieces[0], new[] { 0, 1, 2, 3 }) - 1; // a closed loop has no repeated end
        Assert.Equal(full, mesh.Stitches.Count);
    }

    [Fact]
    public void ShiftClickSelectsAContiguousRangeOnEachSide()
    {
        var (ws, _, _) = TwoSquares();
        var editor = new PatternEditor(ws) { Tool = PatternTool.Sew };

        editor.PointerDown(new Vector2(10, 20), 0.5f, false);       // A edge 2 (top)
        editor.Constrain = true;
        editor.PointerDown(new Vector2(0, 10), 0.5f, false);        // A edges 2..3
        editor.Constrain = false;
        editor.PointerDown(new Vector2(30, 0), 0.5f, false);        // B edge 0 (bottom)
        editor.Constrain = true;
        editor.PointerDown(new Vector2(40, 10), 0.5f, false);       // B edges 0..1
        editor.Constrain = false;
        editor.Confirm();

        var seam = Assert.Single(ws.Document.Garments[0].Seams);
        Assert.Equal(new[] { 2, 3 }, seam.A.Edges);
        Assert.Equal(new[] { 0, 1 }, seam.B.Edges);
        Assert.Empty(editor.SewChains);
    }

    [Fact]
    public void ShiftClickingTheAnchorSelectsTheWholeLoop()
    {
        var (ws, _, _) = TwoSquares();
        var editor = new PatternEditor(ws) { Tool = PatternTool.Sew };
        editor.PointerDown(new Vector2(10, 0), 0.5f, false);        // A edge 0
        editor.Constrain = true;
        editor.PointerDown(new Vector2(10, 0), 0.5f, false);        // the same edge: whole loop
        var chain = Assert.Single(editor.SewChains);
        Assert.Equal(new[] { 0, 1, 2, 3 }, chain.Edges);
    }

    [Fact]
    public void OverlappingSidesOrExistingSeamsAreRejected()
    {
        var (ws, a, b) = TwoSquares();
        Assert.Null(ws.AddSeam(new EdgeChain(a.Id, new[] { 0, 1 }), new EdgeChain(a.Id, new[] { 1, 2 })));
        Assert.Empty(ws.Document.Garments[0].Seams);

        Assert.NotNull(ws.AddSeam(new EdgeChain(a.Id, new[] { 0 }), new EdgeChain(b.Id, new[] { 0 })));
        Assert.Null(ws.AddSeam(new EdgeChain(a.Id, new[] { 0 }), new EdgeChain(b.Id, new[] { 1 })));
        Assert.Single(ws.Document.Garments[0].Seams);
    }

    [Fact]
    public void ChainSeamIsDroppedWhenItsEdgeIsSplitOrRemoved()
    {
        var (ws, a, b) = TwoSquares();
        Assert.NotNull(ws.AddSeam(new EdgeChain(a.Id, new[] { 0, 1 }), new EdgeChain(b.Id, new[] { 0, 1 })));
        ws.InsertPoint(a.Id, 0, new Vector2(10, 0));
        Assert.Empty(ws.Document.Garments[0].Seams);

        var (ws2, a2, b2) = TwoSquares();
        Assert.NotNull(ws2.AddSeam(new EdgeChain(a2.Id, new[] { 0, 1 }), new EdgeChain(b2.Id, new[] { 0, 1 })));
        ws2.DeletePoint(a2.Id, 0);
        Assert.Empty(ws2.Document.Garments[0].Seams);
    }

    [Fact]
    public void MirroringReversesTheChainOrder()
    {
        var (ws, a, b) = TwoSquares();
        Assert.NotNull(ws.AddSeam(new EdgeChain(a.Id, new[] { 0, 1 }), new EdgeChain(b.Id, new[] { 2, 3 })));
        ws.SelectPiece(a.Id);
        ws.MirrorSelection();

        var seam = Assert.Single(ws.Document.Garments[0].Seams);
        Assert.Equal(new[] { 2, 3 }, seam.A.Edges);
        Assert.Equal(new[] { 2, 3 }, seam.B.Edges);
    }

    [Fact]
    public void ChainSeamRoundTripsThroughTheGarmentFile()
    {
        var (ws, a, b) = TwoSquares();
        Assert.NotNull(ws.AddSeam(new EdgeChain(a.Id, new[] { 0, 1 }), new EdgeChain(b.Id, new[] { 2, 3 })));

        string path = Path.Combine(Path.GetTempPath(), $"seamstress-chain-{Guid.NewGuid():N}.garment.json");
        try
        {
            GarmentFile.Save(ws.Document, path);
            var loaded = GarmentFile.Load(path);
            var seam = Assert.Single(loaded.Garments[0].Seams);
            Assert.Equal(new[] { 0, 1 }, seam.A.Edges);
            Assert.Equal(new[] { 2, 3 }, seam.B.Edges);
        }
        finally
        {
            File.Delete(path);
        }
    }
}
