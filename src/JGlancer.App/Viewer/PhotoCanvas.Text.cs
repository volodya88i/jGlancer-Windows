using Avalonia;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using JGlancer.Core.TextRecognition;
using JGlancer.Design;

namespace JGlancer.App.Viewer;

/// <summary>
/// The text read in the photo, over the photo itself (W-128, as Live Text on the Mac). With <see cref="Text"/> set every
/// word gets a faint accent wash where it lies, turned with the photo and by the text's own angle, and the selected
/// words a stronger one. The pointer is an I-beam over words; a drag that starts on a word selects from it to the word
/// nearest the pointer (across lines, as in a document), Shift+click extends, a double-click selects the line. A
/// drag that starts off the text pans or swipes as always, and a click there clears the selection.
/// </summary>
internal sealed partial class PhotoCanvas
{
    private static readonly Cursor TextCursor = new(StandardCursorType.Ibeam);
    private TextSelection? _text;
    private bool _isSelectingText;

    /// <summary>The words over the photo and their selection (null: the photo alone).</summary>
    public TextSelection? Text
    {
        get => _text;
        set
        {
            if (_text is not null)
            {
                _text.Changed -= OnTextChanged;
            }
            _text = value;
            if (_text is not null)
            {
                _text.Changed += OnTextChanged;
            }
            _isSelectingText = false;
            Cursor = null;
            InvalidateVisual();
        }
    }

    private void OnTextChanged(object? sender, EventArgs e) => InvalidateVisual();

    /// <summary>The picture's own space (its centre at 0, its size at the current zoom) to the canvas.</summary>
    private Matrix TextMatrix(double angle) =>
        Matrix.CreateRotation(angle * Math.PI / 180) * Matrix.CreateRotation(_turns * Math.PI / 2)
        * Matrix.CreateTranslation(_center.X + (Pager?.Offset ?? 0), _center.Y);

    /// <summary>The picture's size at the current zoom, before its turns.</summary>
    private Size TextPictureSize => _picture is { } picture ? new Size(picture.FullWidth * _scale, picture.FullHeight * _scale) : default;

    private void DrawText(DrawingContext context)
    {
        if (_text is not { Words.Count: > 0 } text)
        {
            return;
        }
        var size = TextPictureSize;
        if (size.Width <= 0 || size.Height <= 0)
        {
            return;
        }
        var accent = (this.Brush(JGColor.Accent) as ISolidColorBrush)?.Color ?? Colors.DodgerBlue;
        var wash = new ImmutableSolidColorBrush(accent, JGMetrics.PhotoTextWashOpacity);
        var selected = new ImmutableSolidColorBrush(accent, JGMetrics.PhotoTextSelectionOpacity);
        using (context.PushTransform(TextMatrix(text.Text.Angle)))
        {
            for (var i = 0; i < text.Words.Count; i++)
            {
                var word = text.Words[i].Word;
                var box = new Rect((word.X - 0.5) * size.Width, (word.Y - 0.5) * size.Height, word.Width * size.Width, word.Height * size.Height);
                var pad = box.Height * JGMetrics.PhotoTextPadding;
                box = box.Inflate(new Thickness(pad));
                var radius = box.Height * JGMetrics.PhotoTextPadding;
                context.DrawRectangle(text.IsSelected(i) ? selected : wash, null, box, radius, radius);
            }
        }
    }

    /// <summary>The pointer as fractions of the picture, in the text's upright space; null without a picture.</summary>
    private Point? TextPoint(Point position)
    {
        var size = TextPictureSize;
        if (_text is not { } text || size.Width <= 0 || size.Height <= 0 || !TextMatrix(text.Text.Angle).TryInvert(out var inverse))
        {
            return null;
        }
        var local = position.Transform(inverse);
        return new Point(local.X / size.Width + 0.5, local.Y / size.Height + 0.5);
    }

    private double TextAspect => _picture is { FullHeight: > 0 } picture ? (double)picture.FullWidth / picture.FullHeight : 1;

    /// <summary>A press on a word starts selecting (true); off the text it clears the selection and pans as always.</summary>
    private bool PressText(PointerPressedEventArgs e, Point position)
    {
        if (_text is not { } text || TextPoint(position) is not { } at)
        {
            return false;
        }
        if (text.WordAt(at.X, at.Y) is not { } word)
        {
            if (e.ClickCount == 1)
            {
                text.Clear();
            }
            return false;
        }
        if (e.ClickCount >= 2)
        {
            text.SelectLine(word);
        }
        else if (e.KeyModifiers.HasFlag(KeyModifiers.Shift) && text.HasSelection)
        {
            text.Extend(word);
        }
        else
        {
            text.Select(word, word);
        }
        _isSelectingText = e.ClickCount == 1;
        if (_isSelectingText)
        {
            e.Pointer.Capture(this);
        }
        e.Handled = true;
        return true;
    }

    /// <summary>A drag on the text extends the selection; the pointer turns into an I-beam over words (true while selecting).</summary>
    private bool MoveText(Point position)
    {
        if (_text is not { } text || TextPoint(position) is not { } at)
        {
            return false;
        }
        if (_isSelectingText)
        {
            if (text.Nearest(at.X, at.Y, TextAspect) is { } reached)
            {
                text.Extend(reached);
            }
            return true;
        }
        if (_dragStart is null)
        {
            Cursor = text.WordAt(at.X, at.Y) is not null ? TextCursor : null;
        }
        return false;
    }

    private void EndTextDrag(IPointer pointer)
    {
        if (_isSelectingText)
        {
            _isSelectingText = false;
            pointer.Capture(null);
        }
    }
}
