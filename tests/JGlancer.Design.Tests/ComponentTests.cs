using JGlancer.Tools;

namespace JGlancer.Design.Tests;

public sealed class ComponentTests
{
    [Fact]
    public void AccentTextMarksTheWordBetweenStars()
    {
        var parts = JGAccentText.Parse("Add a **folder**.");
        Assert.Equal([("Add a ", false), ("folder", true), (".", false)], parts);
    }

    [Theory]
    [InlineData("Plain text.")]
    [InlineData("Unclosed **marker.")]
    public void AccentTextWithoutAPairOfMarkersIsPlain(string markup) =>
        Assert.Equal([(markup, false)], JGAccentText.Parse(markup));
}
