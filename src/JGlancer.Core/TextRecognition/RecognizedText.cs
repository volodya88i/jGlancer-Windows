namespace JGlancer.Core.TextRecognition;

/// <summary>
/// A word read in a photo (W-128) and its box as fractions of the upright picture (0 to 1 across and down), in the
/// picture turned back by <see cref="RecognizedText.Angle"/>.
/// </summary>
public sealed record RecognizedWord(string Text, double X, double Y, double Width, double Height)
{
    /// <summary>The box's centre across.</summary>
    public double CenterX => X + Width / 2;

    /// <summary>The box's centre down.</summary>
    public double CenterY => Y + Height / 2;
}

/// <summary>A line of words as the recognizer gave it.</summary>
public sealed record RecognizedLine(string Text, IReadOnlyList<RecognizedWord> Words);

/// <summary>
/// The text read in a photo, line by line, the language it was read in (a BCP-47 tag), and the angle in degrees
/// (clockwise, about the picture's centre) by which its lines lie turned: the word boxes are upright, so drawn over
/// the picture they turn by this angle.
/// </summary>
public sealed record RecognizedText(string Language, IReadOnlyList<RecognizedLine> Lines, double Angle = 0)
{
    /// <summary>The lines, one per line.</summary>
    public string Text => string.Join(Environment.NewLine, Lines.Select(line => line.Text));
}
