using JGlancer.Core.Playback;

namespace JGlancer.Core.Tests.Playback;

public sealed class PerspectiveTurnTests
{
    private const double Angle = 0.87;
    private const double Ratio = 1.7;
    private const double Reach = 600;
    private const double Scale = 1.5;

    [Fact]
    public void FlatOnlyMoves()
    {
        var flat = PerspectiveTurn.Turn(0, 1, Reach, 1, 1, 100, 50, 130, 40);
        Assert.Equal((330.0, 240.0), flat.Apply(300, 250));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(1)]
    public void TheTurningEdgeLandsWhereAskedAtItsScale(int side)
    {
        var turn = PerspectiveTurn.Turn(Angle, Ratio, Reach, side, Scale, 100, 50, 900, 400);
        var (x, y) = turn.Apply(100, 50);
        Assert.Equal(900, x, 6);
        Assert.Equal(400, y, 6);
        var (edge, top) = turn.Apply(100, 50 - 100);
        Assert.Equal(900, edge, 6);
        Assert.Equal(400 - 100 * Scale, top, 6);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(1)]
    public void TheOuterEdgeLooksRatioTimesAsTall(int side)
    {
        var turn = PerspectiveTurn.Turn(Angle, Ratio, Reach, side, Scale, 0, 0, 0, 0);
        var (x, top) = turn.Apply(side * Reach, -100);
        var (_, bottom) = turn.Apply(side * Reach, 100);
        Assert.Equal(200 * Scale * Ratio, bottom - top, 6);
        Assert.Equal(side * PerspectiveTurn.Width(Angle, Ratio, Reach, Scale), x, 6);
    }

    [Fact]
    public void LettersGrowTowardTheOuterEdge()
    {
        var turn = PerspectiveTurn.Turn(Angle, Ratio, Reach, 1, Scale, 0, 0, 0, 0);
        var nearTurn = turn.Apply(20, 0).X - turn.Apply(0, 0).X;
        var nearOuter = turn.Apply(Reach, 0).X - turn.Apply(Reach - 20, 0).X;
        Assert.True(nearOuter > 2.5 * nearTurn);
        Assert.Equal(PerspectiveTurn.MiddleGain(Ratio),
            (turn.Apply(Reach / 2, 10).Y - turn.Apply(Reach / 2, -10).Y) / (20 * Scale), 6);
    }

    [Fact]
    public void TheSameConvergenceSlopesLinesAlike()
    {
        // A wide block and a narrow one at another scale: the narrow one's ratio follows from the wide one's convergence.
        var convergence = PerspectiveTurn.Convergence(Ratio, Reach, Scale);
        var narrowRatio = PerspectiveTurn.RatioFor(convergence, 280, 1.2);
        var wide = PerspectiveTurn.Turn(Angle, Ratio, Reach, 1, Scale, 0, 0, 0, 0);
        var narrow = PerspectiveTurn.Turn(Angle, narrowRatio, 280, 1, 1.2, 0, 0, 0, 0);
        // A line 120 drawn above the eye at the turning edge, followed 200 drawn across.
        double Slope(Projection p, double scale)
        {
            var v = -120 / scale;
            var (x0, y0) = p.Apply(0, v);
            var u = 1.0;
            while (p.Apply(u, v).X < 200)
            {
                u += 1;
            }
            var (x1, y1) = p.Apply(u, v);
            return (y1 - y0) / (x1 - x0);
        }
        Assert.Equal(Slope(wide, Scale), Slope(narrow, 1.2), 2);
        Assert.True(narrowRatio < Ratio);
    }

    [Fact]
    public void ProductsApplyLeftFirst()
    {
        var moveThenScale = Projection.Translation(10, 0) * Projection.Scale(2);
        Assert.Equal((22.0, 0.0), moveThenScale.Apply(1, 0));
    }
}
