using System.Linq;
using System.Numerics;
using Seamstress.Core.Editing;
using Seamstress.Core.Model;

namespace Seamstress.Tests;

public class PolygonConstructionTests
{
    private static PatternEditor Editor(out Workspace ws)
    {
        ws = new Workspace();
        return new PatternEditor(ws) { Tool = PatternTool.Polygon };
    }

    private static List<Vector2> WorldPoints(Workspace ws)
    {
        var piece = ws.Document.Garments[0].Pieces[0];
        return piece.Points.Select(p => p.Position + piece.Origin).ToList();
    }

    [Fact]
    public void FirstDotHasNoGuideOrInput()
    {
        var editor = Editor(out _);
        editor.PointerMove(new Vector2(10, 10), 1);

        Assert.Null(editor.ConstructionDistance);
        Assert.Null(editor.ConstructionInteriorAngle);
        Assert.False(editor.ConstructionTyping);
        Assert.False(editor.ConstructionType("10"));
        Assert.False(editor.ConstructionTab());
        Assert.False(editor.ConstructionEnter());
    }

    [Fact]
    public void FirstSideShowsDistanceOnly()
    {
        var editor = Editor(out _);
        editor.PointerDown(new Vector2(0, 0), 1, false);
        editor.PointerMove(new Vector2(10, 0), 1);

        Assert.Equal(10f, editor.ConstructionDistance!.Value, 0.001f);
        Assert.Null(editor.ConstructionInteriorAngle);
        Assert.True(editor.ConstructionTab());          // consumed, but no angle without a previous side
        Assert.False(editor.ConstructionAngleField);

        Assert.True(editor.ConstructionType("20"));
        Assert.True(editor.ConstructionEnter());
        Assert.Equal(2, editor.DraftPointCount);
    }

    [Fact]
    public void TypedDistanceIsExact()
    {
        var editor = Editor(out var ws);
        editor.PointerDown(new Vector2(0, 0), 1, false);
        editor.PointerMove(new Vector2(10, 0), 1);
        Assert.True(editor.ConstructionType("20"));
        Assert.True(editor.ConstructionEnter());
        editor.PointerDown(new Vector2(20, 10), 1, false);
        editor.Confirm();

        Assert.Contains(WorldPoints(ws), p => Vector2.Distance(p, new Vector2(20, 0)) < 1e-3f);
    }

    [Fact]
    public void TypedInteriorAngleUsesTheTrackedSide()
    {
        var editor = Editor(out var ws);
        editor.PointerDown(new Vector2(0, 0), 1, false);
        editor.PointerDown(new Vector2(10, 0), 1, false);
        editor.PointerMove(new Vector2(10, 10), 1);

        Assert.Equal(90f, editor.ConstructionInteriorAngle!.Value, 0.01f);
        Assert.Equal(-1, editor.ConstructionTrackedSide);

        Assert.True(editor.ConstructionType("10"));
        Assert.True(editor.ConstructionTab());
        Assert.True(editor.ConstructionAngleField);
        Assert.True(editor.ConstructionType("90"));
        Assert.True(editor.ConstructionEnter());

        editor.PointerDown(new Vector2(0, 10), 1, false);
        editor.Confirm();
        Assert.Contains(WorldPoints(ws), p => Vector2.Distance(p, new Vector2(10, 10)) < 1e-3f);
    }

    [Fact]
    public void InteriorAngleFlipsWhenNotTyped()
    {
        var editor = Editor(out _);
        editor.PointerDown(new Vector2(0, 0), 1, false);
        editor.PointerDown(new Vector2(10, 0), 1, false);

        editor.PointerMove(new Vector2(10, 10), 1);
        Assert.Equal(-1, editor.ConstructionTrackedSide);
        Assert.Equal(90f, editor.ConstructionInteriorAngle!.Value, 0.01f);

        editor.PointerMove(new Vector2(10, -10), 1);    // flip to the interior side
        Assert.Equal(1, editor.ConstructionTrackedSide);
        Assert.Equal(90f, editor.ConstructionInteriorAngle!.Value, 0.01f);
    }

    [Fact]
    public void TypedReflexAngleKeepsTheShownSide()
    {
        var editor = Editor(out var ws);
        editor.PointerDown(new Vector2(0, 0), 1, false);
        editor.PointerDown(new Vector2(10, 0), 1, false);
        editor.PointerMove(new Vector2(10, 10), 1);     // tracked side is clockwise

        Assert.True(editor.ConstructionType("10"));
        Assert.True(editor.ConstructionTab());
        Assert.True(editor.ConstructionType("270"));
        Assert.True(editor.ConstructionEnter());

        editor.PointerDown(new Vector2(0, -10), 1, false);
        editor.Confirm();
        Assert.Contains(WorldPoints(ws), p => Vector2.Distance(p, new Vector2(10, -10)) < 1e-3f);
    }

    [Fact]
    public void ClickingPlacesTheTypedPoint()
    {
        var editor = Editor(out var ws);
        editor.PointerDown(new Vector2(0, 0), 1, false);
        editor.PointerMove(new Vector2(10, 0), 1);
        Assert.True(editor.ConstructionType("20"));
        editor.PointerDown(new Vector2(5, 5), 1, false);
        Assert.Equal(2, editor.DraftPointCount);

        editor.PointerDown(new Vector2(0, 5), 1, false);
        editor.Confirm();
        Assert.Contains(WorldPoints(ws), p => Vector2.Distance(p, new Vector2(20, 0)) < 1e-3f);
    }

    [Fact]
    public void ImperialDistanceIsConverted()
    {
        var editor = Editor(out var ws);
        editor.DisplayUnitToCm = 2.54f;
        editor.PointerDown(new Vector2(0, 0), 1, false);
        editor.PointerMove(new Vector2(10, 0), 1);
        Assert.True(editor.ConstructionType("1"));
        Assert.True(editor.ConstructionEnter());
        editor.PointerDown(new Vector2(0, 10), 1, false);
        editor.Confirm();

        Assert.Contains(WorldPoints(ws), p => Vector2.Distance(p, new Vector2(2.54f, 0)) < 1e-3f);
    }

    [Fact]
    public void TabReturnsToDistance()
    {
        var editor = Editor(out _);
        editor.PointerDown(new Vector2(0, 0), 1, false);
        editor.PointerDown(new Vector2(10, 0), 1, false);
        editor.PointerMove(new Vector2(10, 10), 1);

        Assert.True(editor.ConstructionTab());
        Assert.True(editor.ConstructionAngleField);
        Assert.True(editor.ConstructionTab());
        Assert.False(editor.ConstructionAngleField);
    }

    [Fact]
    public void InvalidValuesDoNotPlacePoints()
    {
        var editor = Editor(out _);
        editor.PointerDown(new Vector2(0, 0), 1, false);
        editor.PointerDown(new Vector2(10, 0), 1, false);
        editor.PointerMove(new Vector2(10, 10), 1);

        Assert.True(editor.ConstructionType("0"));
        Assert.True(editor.ConstructionEnter());
        Assert.Equal(2, editor.DraftPointCount);
        Assert.True(editor.ConstructionTyping);

        Assert.True(editor.ConstructionBackspace());
        Assert.True(editor.ConstructionTyping);          // empty, but the field stays active
        Assert.True(editor.ConstructionBackspace());     // empty: consumed, does nothing
        Assert.True(editor.ConstructionTyping);

        Assert.True(editor.ConstructionTab());
        Assert.True(editor.ConstructionType("360"));
        Assert.True(editor.ConstructionEnter());
        Assert.Equal(2, editor.DraftPointCount);
    }

    [Fact]
    public void BackspaceOnEmptyStaysInTheField()
    {
        var editor = Editor(out _);
        editor.PointerDown(new Vector2(0, 0), 1, false);
        editor.PointerMove(new Vector2(10, 0), 1);
        Assert.True(editor.ConstructionType("1"));
        Assert.True(editor.ConstructionBackspace());
        Assert.True(editor.ConstructionTyping);
        Assert.True(editor.ConstructionBackspace());     // empty: still consumed, no navigation/delete
        Assert.True(editor.ConstructionTyping);
        Assert.Equal(1, editor.DraftPointCount);
    }

    [Fact]
    public void EscapeClearsInputBeforeCancelling()
    {
        var editor = Editor(out _);
        editor.PointerDown(new Vector2(0, 0), 1, false);
        editor.PointerMove(new Vector2(10, 0), 1);
        Assert.True(editor.ConstructionType("10"));

        Assert.True(editor.ConstructionEscape());
        Assert.False(editor.ConstructionTyping);
        Assert.False(editor.ConstructionEscape());
    }

    [Fact]
    public void EnterWithoutInputDoesNotPlace()
    {
        var editor = Editor(out _);
        editor.PointerDown(new Vector2(0, 0), 1, false);
        editor.PointerMove(new Vector2(10, 0), 1);

        Assert.False(editor.ConstructionEnter());
        Assert.Equal(1, editor.DraftPointCount);
    }

    [Fact]
    public void SmokeSequencePlacesTheTypedCorner()
    {
        var editor = Editor(out var ws);
        editor.PointerDown(new Vector2(0, 80), 1, false);
        editor.PointerUp(new Vector2(0, 80));
        editor.PointerDown(new Vector2(30, 80), 1, false);
        editor.PointerUp(new Vector2(30, 80));
        editor.PointerMove(new Vector2(30, 110), 1);
        Assert.True(editor.ConstructionType("30"));
        Assert.True(editor.ConstructionTab());
        Assert.True(editor.ConstructionType("90"));
        Assert.True(editor.ConstructionEnter());
        editor.PointerDown(new Vector2(0, 110), 1, false);
        editor.PointerUp(new Vector2(0, 110));
        editor.Confirm();

        Assert.Contains(WorldPoints(ws), p => Vector2.Distance(p, new Vector2(30, 110)) < 0.01f);
    }
}
