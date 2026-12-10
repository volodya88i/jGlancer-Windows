using Avalonia.Media;
using JGlancer.Tools;

namespace JGlancer.Design.Tests;

public sealed class BrushTransitionTests
{
    /// <summary>Avalonia's "Transparent": white at zero opacity.</summary>
    private static readonly Color Clear = Colors.Transparent;

    [Theory]
    [InlineData(0xFF2A2A2Eu)]
    [InlineData(0xFFF2F2F2u)]
    [InlineData(0x80202020u)]
    public void ATransparentEndLendsNoColorOnlyOpacity(uint target)
    {
        var color = Color.FromUInt32(target);
        for (var step = 1; step < 10; step++)
        {
            var progress = step / 10.0;
            foreach (var (mixed, alpha) in new[]
            {
                (JGBrushTransition.Mix(Clear, color, progress), progress * color.A),
                (JGBrushTransition.Mix(color, Clear, progress), (1 - progress) * color.A),
            })
            {
                Assert.Equal((color.R, color.G, color.B), (mixed.R, mixed.G, mixed.B));
                Assert.InRange(mixed.A, Math.Floor(alpha), Math.Ceiling(alpha));
            }
        }
    }

    [Fact]
    public void OpaqueColorsMixEvenly()
    {
        var mixed = JGBrushTransition.Mix(Color.FromUInt32(0xFF000000), Color.FromUInt32(0xFFFFFFFF), 0.5);
        Assert.Equal(Color.FromUInt32(0xFF808080), mixed);
    }

    [Fact]
    public void TheStylesFadeBrushesWithPremultipliedColors()
    {
        // Avalonia's BrushTransition fades from Transparent through light gray: hovered controls flashed white.
        var styles = File.ReadAllText(Path.Combine(RepoPaths.FindRoot(), "src", "JGlancer.Design", "JGStyles.axaml"));
        Assert.DoesNotContain("<BrushTransition", styles, StringComparison.Ordinal);
        Assert.Contains("<d:JGBrushTransition", styles, StringComparison.Ordinal);
    }
}
