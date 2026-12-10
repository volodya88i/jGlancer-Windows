namespace JGlancer.Core.TextRecognition;

/// <summary>
/// Text selected on a photo (W-128), as in a document: the words in reading order, the word the selection started on and
/// the word it reaches now; everything between them is selected. Positions are fractions of the picture (see
/// <see cref="RecognizedWord"/>) and <c>aspect</c> is its width over its height, so distances are measured evenly.
/// </summary>
public sealed class TextSelection
{
    /// <summary>A word counts as under the pointer this far beyond its box (a fraction of its height).</summary>
    private const double Slack = 0.25;

    public TextSelection(RecognizedText text)
    {
        ArgumentNullException.ThrowIfNull(text);
        Text = text;
        var words = new List<(RecognizedWord, int)>();
        for (var line = 0; line < text.Lines.Count; line++)
        {
            words.AddRange(text.Lines[line].Words.Select(word => (word, line)));
        }
        Words = words;
    }

    public RecognizedText Text { get; }

    /// <summary>Every word in reading order, with the index of its line.</summary>
    public IReadOnlyList<(RecognizedWord Word, int Line)> Words { get; }

    /// <summary>Where the selection started (null: nothing selected).</summary>
    public int? Anchor { get; private set; }

    /// <summary>Where the selection reaches.</summary>
    public int? Focus { get; private set; }

    public bool HasSelection => Anchor is not null;

    /// <summary>The selection changed.</summary>
    public event EventHandler? Changed;

    public bool IsSelected(int index) =>
        Anchor is { } anchor && Focus is { } focus && index >= Math.Min(anchor, focus) && index <= Math.Max(anchor, focus);

    public void Select(int anchor, int focus)
    {
        if (Words.Count == 0)
        {
            return;
        }
        anchor = Math.Clamp(anchor, 0, Words.Count - 1);
        focus = Math.Clamp(focus, 0, Words.Count - 1);
        if (Anchor == anchor && Focus == focus)
        {
            return;
        }
        (Anchor, Focus) = (anchor, focus);
        Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Moves the end of the selection, keeping where it started.</summary>
    public void Extend(int focus) => Select(Anchor ?? focus, focus);

    /// <summary>The words of one line.</summary>
    public void SelectLine(int index)
    {
        if (index < 0 || index >= Words.Count)
        {
            return;
        }
        var line = Words[index].Line;
        var first = index;
        while (first > 0 && Words[first - 1].Line == line)
        {
            first--;
        }
        var last = index;
        while (last < Words.Count - 1 && Words[last + 1].Line == line)
        {
            last++;
        }
        Select(first, last);
    }

    public void SelectAll()
    {
        if (Words.Count > 0)
        {
            Select(0, Words.Count - 1);
        }
    }

    public void Clear()
    {
        if (Anchor is null)
        {
            return;
        }
        (Anchor, Focus) = (null, null);
        Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>The selected words: spaces between the words of a line, a line break between lines.</summary>
    public string SelectedText()
    {
        if (Anchor is not { } anchor || Focus is not { } focus)
        {
            return "";
        }
        var lines = new List<string>();
        var current = new List<string>();
        var line = -1;
        for (var i = Math.Min(anchor, focus); i <= Math.Max(anchor, focus); i++)
        {
            if (Words[i].Line != line && current.Count > 0)
            {
                lines.Add(string.Join(' ', current));
                current.Clear();
            }
            line = Words[i].Line;
            current.Add(Words[i].Word.Text);
        }
        if (current.Count > 0)
        {
            lines.Add(string.Join(' ', current));
        }
        return string.Join(Environment.NewLine, lines);
    }

    /// <summary>The word under (<paramref name="x"/>, <paramref name="y"/>), allowing a little slack; null over no text.</summary>
    public int? WordAt(double x, double y)
    {
        for (var i = 0; i < Words.Count; i++)
        {
            var word = Words[i].Word;
            var slack = word.Height * Slack;
            if (x >= word.X - slack && x <= word.X + word.Width + slack && y >= word.Y - slack && y <= word.Y + word.Height + slack)
            {
                return i;
            }
        }
        return null;
    }

    /// <summary>
    /// The word a drag over (<paramref name="x"/>, <paramref name="y"/>) reaches: the nearest line by height, then the
    /// nearest word along it; null without words.
    /// </summary>
    public int? Nearest(double x, double y, double aspect)
    {
        int? best = null;
        var bestLine = double.MaxValue;
        var bestAlong = double.MaxValue;
        for (var i = 0; i < Words.Count; i++)
        {
            var word = Words[i].Word;
            // Inside a line's height is distance zero, so the pointer between two lines picks the closer one.
            var across = Math.Max(0, Math.Max(word.Y - y, y - (word.Y + word.Height)));
            var along = Math.Max(0, Math.Max(word.X - x, x - (word.X + word.Width))) * aspect;
            if (across < bestLine - 1e-9 || (Math.Abs(across - bestLine) < 1e-9 && along < bestAlong))
            {
                (best, bestLine, bestAlong) = (i, across, along);
            }
        }
        return best;
    }
}
