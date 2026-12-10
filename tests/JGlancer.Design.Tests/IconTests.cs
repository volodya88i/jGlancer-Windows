using JGlancer.Tools;

namespace JGlancer.Design.Tests;

/// <summary>The app's icons (W-122): one per slot, generated from the kept SVGs, filled outlines on their canvas.</summary>
public sealed class IconTests
{
    private static readonly string Root = RepoPaths.FindRoot();

    private static List<IconPackGenerator.Slot> Slots() => IconPackGenerator.Slots(File.ReadAllLines(RepoPaths.IconSlots(Root)));

    [Fact]
    public void EverySlotHasItsSvgAndItsGlyph()
    {
        var slots = Slots();
        Assert.All(slots, slot => Assert.True(File.Exists(Path.Combine(RepoPaths.AppIcons(Root), slot.Name + ".svg")), slot.Name));
        Assert.Equal(slots.Select(s => s.Name).ToHashSet(), typeof(JGGlyphs).GetFields().Select(f => f.Name).ToHashSet());
        Assert.Equal(slots.Count, Directory.GetFiles(RepoPaths.AppIcons(Root), "*.svg").Length);
    }

    [Fact]
    public void TheGlyphsAreThoseOfTheSvgs()
    {
        var generated = IconPackGenerator.Generate(IconPackGenerator.AppPack(Root), Slots());
        Assert.True(generated == File.ReadAllText(RepoPaths.GlyphsOutput(Root)),
            "JGGlyphs.g.cs is stale: run `dotnet run --project tools/JGlancer.Tools -- iconpack write`");
    }

    [Fact]
    public void EveryGlyphIsAFilledOutlineOnItsCanvas()
    {
        foreach (var field in typeof(JGGlyphs).GetFields())
        {
            var data = (string)field.GetValue(null)!;
            Assert.Matches("^F[01] M", data);
            using var path = SkiaSharp.SKPath.ParseSvgPathData(data[2..]);
            var bounds = path.TightBounds;
            Assert.True(bounds.Width > 4 && bounds.Height > 4, $"{field.Name}: {bounds}");
            Assert.True(bounds.Left >= 0 && bounds.Top >= 0 && bounds.Right <= 24 && bounds.Bottom <= 24, $"{field.Name}: {bounds}");
        }
    }

    [Fact]
    public void AnySvgViewBoxLandsOnTheCanvas()
    {
        // Material's 960-unit box that starts at -960, and Carbon's 32-unit box with its transparent frame.
        using var material = IconPackGenerator.Load("""<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 -960 960 960"><path d="M120-840h720v720H120z"/></svg>""");
        Assert.Equal((3f, 3f, 21f, 21f), (material.Bounds.Left, material.Bounds.Top, material.Bounds.Right, material.Bounds.Bottom));
        using var carbon = IconPackGenerator.Load("""
            <svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 32 32"><rect x="4" y="4" width="8" height="24"/>
            <rect id="_Transparent_Rectangle_" data-name="&lt;Transparent Rectangle&gt;" style="fill: none" width="32" height="32"/></svg>
            """);
        Assert.Equal((3f, 3f, 9f, 21f), (carbon.Bounds.Left, carbon.Bounds.Top, carbon.Bounds.Right, carbon.Bounds.Bottom));
    }
}
