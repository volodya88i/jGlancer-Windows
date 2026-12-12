using System.Text.RegularExpressions;
using System.Xml.Linq;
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

    /// <summary>The radii written out in JGStyles.axaml (XAML resources cannot read a constant) are the tokens' radii.</summary>
    [Theory]
    [InlineData("small", JGMetrics.RadiusSmall)]
    [InlineData("medium", JGMetrics.RadiusMedium)]
    [InlineData("pill", JGMetrics.RadiusPill)]
    public void StyleRadiiAreTheTokenRadii(string name, double radius)
    {
        var styles = File.ReadAllText(Path.Combine(RepoPaths.FindRoot(), "src", "JGlancer.Design", "JGStyles.axaml"));
        var match = Regex.Match(styles, $"<CornerRadius x:Key=\"JG\\.radius\\.{name}\">([0-9.]+)</CornerRadius>");
        Assert.True(match.Success, name);
        Assert.Equal(radius, double.Parse(match.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture));
    }

    /// <summary>
    /// No style sets a property twice: Avalonia throws on the first control it styles ("Duplicate setter encountered"),
    /// which ends the app at launch.
    /// </summary>
    [Fact]
    public void NoStyleSetsAPropertyTwice()
    {
        var styles = XDocument.Load(Path.Combine(RepoPaths.FindRoot(), "src", "JGlancer.Design", "JGStyles.axaml"));
        var twice = styles.Descendants()
            .Where(element => element.Name.LocalName is "Style" or "ControlTheme")
            .SelectMany(style => style.Elements()
                .Where(child => child.Name.LocalName == "Setter")
                .GroupBy(setter => (string?)setter.Attribute("Property"))
                .Where(group => group.Count() > 1)
                .Select(group => $"{(string?)style.Attribute("Selector") ?? (string?)style.Attribute("TargetType")}: {group.Key}"))
            .ToList();
        Assert.Empty(twice);
    }
}
