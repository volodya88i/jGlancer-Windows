using JGlancer.Core.TextRecognition;

namespace JGlancer.Core.Tests.TextRecognition;

/// <summary>Selecting the text read in a photo (W-128).</summary>
public sealed class TextSelectionTests
{
    // Two lines: "Hello big world" at the top, "Second line" below it.
    private static readonly RecognizedText Text = new("en-US",
    [
        new("Hello big world", [new("Hello", 0.1, 0.1, 0.2, 0.1), new("big", 0.35, 0.1, 0.1, 0.1), new("world", 0.5, 0.1, 0.2, 0.1)]),
        new("Second line", [new("Second", 0.1, 0.4, 0.25, 0.1), new("line", 0.4, 0.4, 0.15, 0.1)]),
    ]);

    [Fact]
    public void WordsComeInReadingOrderWithTheirLines()
    {
        var selection = new TextSelection(Text);
        Assert.Equal(["Hello", "big", "world", "Second", "line"], selection.Words.Select(w => w.Word.Text));
        Assert.Equal([0, 0, 0, 1, 1], selection.Words.Select(w => w.Line));
        Assert.Equal("Hello big world" + Environment.NewLine + "Second line", Text.Text);
    }

    [Fact]
    public void ADragAcrossLinesSelectsWhatLiesBetween()
    {
        var selection = new TextSelection(Text);
        selection.Select(4, 1);
        Assert.Equal("big world" + Environment.NewLine + "Second line", selection.SelectedText());
        Assert.True(selection.IsSelected(2));
        Assert.False(selection.IsSelected(0));
    }

    [Fact]
    public void ALineAndEverything()
    {
        var selection = new TextSelection(Text);
        selection.SelectLine(4);
        Assert.Equal("Second line", selection.SelectedText());
        selection.SelectAll();
        Assert.Equal(Text.Text, selection.SelectedText());
        selection.Clear();
        Assert.False(selection.HasSelection);
        Assert.Equal("", selection.SelectedText());
    }

    [Fact]
    public void ThePointerFindsWordsAndTheNearestOne()
    {
        var selection = new TextSelection(Text);
        Assert.Equal(1, selection.WordAt(0.4, 0.15));
        Assert.Null(selection.WordAt(0.9, 0.9));
        // Right of the first line's end: its last word; below everything: the last line, its nearest word.
        Assert.Equal(2, selection.Nearest(0.95, 0.15, 1.5));
        Assert.Equal(3, selection.Nearest(0.05, 0.9, 1.5));
        Assert.Equal(4, selection.Nearest(0.9, 0.45, 1.5));
    }

    [Fact]
    public void ChangesAreToldOnce()
    {
        var selection = new TextSelection(Text);
        var told = 0;
        selection.Changed += (_, _) => told++;
        selection.Select(0, 1);
        selection.Select(0, 1);
        selection.Extend(2);
        Assert.Equal(2, told);
        Assert.Equal("Hello big world", selection.SelectedText());
    }
}
