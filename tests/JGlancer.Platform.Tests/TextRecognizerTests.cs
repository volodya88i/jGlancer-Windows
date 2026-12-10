using JGlancer.Core.Tests.Support;
using JGlancer.Platform.Windows;

namespace JGlancer.Platform.Tests;

/// <summary>Windows' text recognition behind Copy Text (W-128), on pictures drawn for the test.</summary>
public sealed class TextRecognizerTests
{
    [Fact]
    public async Task TheLinesOfAPictureAreRead()
    {
        Assert.SkipUnless(await TextRecognizer.IsAvailableAsync(), "Windows has no text recognizer for this user's languages");
        using var folder = new TemporaryDirectory();
        var path = folder.Full("text.bmp");
        TextPicture.Write(path, ["Hello from jGlancer", "Second line 2026"]);
        var text = await TextRecognizer.RecognizeAsync(path, TestContext.Current.CancellationToken);
        Assert.NotNull(text);
        TestContext.Current.SendDiagnosticMessage($"{text.Language}: {text.Text}");
        Assert.Equal(2, text.Lines.Count);
        Assert.Contains("jGlancer", text.Lines[0].Text, StringComparison.Ordinal);
        Assert.Contains("2026", text.Lines[1].Text, StringComparison.Ordinal);
        Assert.False(string.IsNullOrEmpty(text.Language));
        // Words sit where they were drawn: from 40 px in on a 900 px picture, the second line below the first.
        var hello = text.Lines[0].Words[0];
        Assert.Equal("Hello", hello.Text);
        Assert.InRange(hello.X, 0.02, 0.08);
        Assert.InRange(hello.CenterY, 0.15, 0.4);
        Assert.True(text.Lines[1].Words[0].CenterY > hello.CenterY + 0.2);
        Assert.Equal(0, text.Angle, 1);
    }

    [Fact]
    public async Task APictureWithoutTextHasNoLines()
    {
        Assert.SkipUnless(await TextRecognizer.IsAvailableAsync(), "Windows has no text recognizer for this user's languages");
        using var folder = new TemporaryDirectory();
        var path = folder.Full("blank.bmp");
        TextPicture.Write(path, []);
        var text = await TextRecognizer.RecognizeAsync(path, TestContext.Current.CancellationToken);
        Assert.NotNull(text);
        Assert.Empty(text.Lines);
    }

    [Fact]
    public async Task AFileThatIsNoPictureGivesNothing()
    {
        using var folder = new TemporaryDirectory();
        var path = folder.Full("broken.jpg");
        File.WriteAllText(path, "not a picture");
        Assert.Null(await TextRecognizer.RecognizeAsync(path, TestContext.Current.CancellationToken));
    }

    [Fact]
    public void TransparencyBecomesPaper()
    {
        // Premultiplied: clear, half-clear grey, opaque black.
        var pixels = TextRecognizer.OnWhite([0, 0, 0, 0, 64, 64, 64, 128, 0, 0, 0, 255]);
        Assert.Equal(new byte[] { 255, 255, 255, 255, 191, 191, 191, 255, 0, 0, 0, 255 }, pixels);
    }

    [Theory]
    [InlineData("Привет, это jGlancer", "IIPl/lBeT, 3T0 jGlancer")]
    [InlineData("Mixed English text 42", "Мixеd Еnglish tехt 42")]
    [InlineData("Дата: 2024-05-17, 10:32", "Дaтa: 2O24-O5-17, 1O:32")]
    public void TheReadingThatLooksLikeWordsWins(string right, string wrong) =>
        Assert.True(TextPlausibility.Score([right]) > TextPlausibility.Score([wrong]));

    [Fact]
    public async Task EachInstalledLanguageReadsAndTheRightOneWins()
    {
        Assert.SkipUnless(await TextRecognizer.IsAvailableAsync(), "Windows has no text recognizer for this user's languages");
        using var folder = new TemporaryDirectory();
        var path = folder.Full("russian.bmp");
        TextPicture.Write(path, ["Привет из jGlancer", "Вторая строка"]);
        var text = await TextRecognizer.RecognizeAsync(path, TestContext.Current.CancellationToken);
        Assert.NotNull(text);
        // Only where Windows has a Russian recognizer (Settings → Language → Russian → Optical character recognition).
        Assert.SkipUnless(text.Language.StartsWith("ru", StringComparison.OrdinalIgnoreCase), $"read as {text.Language}: {text.Text}");
        Assert.Contains("Привет", text.Lines[0].Text, StringComparison.Ordinal);
        Assert.Contains("jGlancer", text.Lines[0].Text, StringComparison.Ordinal);
        Assert.Contains("строка", text.Lines[1].Text, StringComparison.Ordinal);
    }
}
