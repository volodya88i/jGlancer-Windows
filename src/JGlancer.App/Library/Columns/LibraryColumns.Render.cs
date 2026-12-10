using System.Globalization;
using Avalonia;
using Avalonia.Media;
using JGlancer.Core.Model;
using JGlancer.Design;

namespace JGlancer.App.Library.Columns;

/// <summary>
/// Drawing the columns (W-135): a hairline after each column; in a row a small thumbnail or glyph, the name shortened
/// in its middle as Finder's ("com.apple.de…p.admin.png"), the flag star, and a chevron at the right edge of a folder.
/// The chosen rows: <c>accent.dim</c> in the active column, <c>bg.raised</c> in the others (Finder's grey). A column
/// longer than the window shows a thin scroll thumb at its right edge.
/// </summary>
internal sealed partial class LibraryColumns
{
    private static readonly Typeface TextFace = new(JGFonts.Text);
    private static readonly Dictionary<string, Geometry> Paths = [];

    private readonly Dictionary<(string Text, double Width, IBrush Brush), FormattedText> _texts = [];
    private Avalonia.Styling.ThemeVariant? _textTheme;

    private static double Padding => JGSpacing.Xs;

    private static double IconGap => JGSpacing.Xs;

    private static double ChevronSide => JGMetrics.IconSizeSmall;

    /// <summary>The scroll thumb's width; it lies clear of the edge that sizes the column.</summary>
    private static double ThumbWidth => JGSpacing.Xxs;

    /// <summary>What a row keeps free at its right: the scroll thumb, inside the edge that sizes the column, and a gap.</summary>
    private static double RightReserve => JGSpacing.Xs + ThumbWidth + JGSpacing.Xxs;

    private double IconSide => Math.Clamp(RowHeight - JGSpacing.Xs, JGMetrics.IconSize, ListLayout.MaxRowHeight - JGSpacing.Xs);

    /// <summary>Where a row's name starts and how wide it may be, in a column at <paramref name="x"/>.</summary>
    private (double X, double Width) NameSpan(double x, double width, bool isFolder, bool starred)
    {
        var textX = x + Padding + IconSide + IconGap;
        var right = x + width - RightReserve - (isFolder ? ChevronSide + JGSpacing.Xxs : 0) - (starred ? JGMetrics.FlagStarSize + JGSpacing.Xs : 0);
        return (textX, Math.Max(0, right - textX));
    }

    public override void Render(DrawingContext context)
    {
        context.FillRectangle(Brushes.Transparent, new Rect(Bounds.Size));
        if (_model is not { } model || model.Refs.Count == 0 || _stale)
        {
            // Nothing to show: the pane's empty state shows instead.
            return;
        }
        if (_textTheme != ActualThemeVariant)
        {
            _textTheme = ActualThemeVariant;
            _texts.Clear();
        }
        var hair = new Pen(this.Brush(JGColor.LineHair), JGMetrics.OutlineWidth);
        var (first, last) = VisibleColumns();
        for (var column = first; column < last; column++)
        {
            var x = Left(column) - _offsetX;
            var width = ColumnWidth(column);
            using (context.PushClip(new Rect(x, 0, width, Bounds.Height)))
            {
                DrawColumn(context, column, x, width);
            }
            var edge = Math.Round(x + width) - JGMetrics.OutlineWidth / 2;
            context.DrawLine(hair, new Point(edge, _insets.Top), new Point(edge, Bounds.Height));
        }
    }

    private void DrawColumn(DrawingContext context, int column, double x, double width)
    {
        var rows = _path.Rows(column);
        var height = RowHeight;
        var scroll = Scroll(column);
        var active = column == _path.Active;
        var (start, end) = VisibleRows(column);
        for (var index = start; index < end; index++)
        {
            DrawRow(context, column, rows[index], x, width, RowsTop + index * height - scroll, height, active);
        }
        if (MaxScroll(column) > 0 && Thumb(column, x, width) is { } thumb)
        {
            context.DrawRectangle(this.Brush(JGColor.LineStrong), null, thumb, ThumbWidth / 2, ThumbWidth / 2);
        }
    }

    /// <summary>The scroll thumb of a column longer than the window, in this control's coordinates.</summary>
    private Rect? Thumb(int column, double x, double width)
    {
        var max = MaxScroll(column);
        var trackTop = RowsTop;
        var track = Bounds.Height - _insets.Bottom - trackTop;
        if (max <= 0 || track <= 0)
        {
            return null;
        }
        var total = max + Bounds.Height;
        var side = Math.Max(JGMetrics.ControlHeightCompact, track * Bounds.Height / total);
        var y = trackTop + (track - side) * Scroll(column) / max;
        return new Rect(x + width - JGSpacing.Xs - ThumbWidth, y, ThumbWidth, side);
    }

    private void DrawRow(DrawingContext context, int column, ListRow row, double x, double width, double y, double height, bool active)
    {
        var asset = row.IsFolder ? null : _rows.Get(row.Id);
        var chosen = row.IsFolder ? _path.OpenedFrom(column) == row.Id : _model!.Selection.Contains(row.Id);
        if (chosen)
        {
            var inset = JGSpacing.Xxs;
            context.DrawRectangle(this.Brush(active ? JGColor.AccentDim : JGColor.BgRaised), null,
                new Rect(x + inset, y + 1, width - 2 * inset, height - 2), JGMetrics.RadiusSmall, JGMetrics.RadiusSmall);
        }
        var middle = y + height / 2;
        DrawIcon(context, row, asset, new Rect(x + Padding, middle - IconSide / 2, IconSide, IconSide));
        var flag = asset?.Flag ?? AssetFlag.None;
        var (textX, textWidth) = NameSpan(x, width, row.IsFolder, flag != AssetFlag.None);
        var text = FittedText(RowName(row), textWidth, this.Brush(JGColor.TextPrimary));
        context.DrawText(text, new Point(textX, middle - text.Height / 2));
        if (flag != AssetFlag.None)
        {
            var size = JGMetrics.FlagStarSize;
            FlagStyle.Draw(context, this.Brush(FlagStyle.Token(flag)),
                new Rect(textX + text.WidthIncludingTrailingWhitespace + JGSpacing.Xs, middle - size / 2, size, size));
        }
        if (row.IsFolder)
        {
            DrawPath(context, JGGlyphs.ChevronRight,
                new Rect(x + width - RightReserve - ChevronSide, middle - ChevronSide / 2, ChevronSide, ChevronSide),
                this.Brush(JGColor.TextSecondary));
        }
        if (row.IsFolder && _dropFolder == row.Id)
        {
            DrawDropMark(context, x, width, y, height);
        }
    }

    /// <summary>A folder's name, or a file's once its library row is here.</summary>
    private string RowName(ListRow row) => row.IsFolder
        ? _path.Outline.Folders.GetValueOrDefault(row.Id)?.Name ?? ""
        : _rows.Get(row.Id)?.Name ?? "";

    /// <summary>A small thumbnail, or a glyph: folder, kind, or cloud for a file kept only there.</summary>
    private void DrawIcon(DrawingContext context, ListRow row, Asset? asset, Rect box)
    {
        if (asset is not null && _rows.Thumbnail(asset) is { } bitmap)
        {
            var fit = Grid.LibraryGrid.AspectFit(bitmap.Size, box);
            using (context.PushClip(new RoundedRect(fit, JGMetrics.BadgeRadius)))
            {
                context.DrawImage(bitmap, new Rect(bitmap.Size), fit);
            }
            return;
        }
        var glyph = row.IsFolder ? JGGlyphs.Folder
            : asset?.IsCloudOnly == true ? JGGlyphs.Cloud
            : asset?.Kind switch
            {
                MediaKind.Video => JGGlyphs.Film,
                MediaKind.Audio => JGGlyphs.AudioLines,
                _ => JGGlyphs.Image,
            };
        var side = Math.Min(box.Height, JGMetrics.IconSize);
        DrawPath(context, glyph, new Rect(box.Center.X - side / 2, box.Center.Y - side / 2, side, side),
            this.Brush(row.IsFolder ? JGColor.TextSecondary : JGColor.TextTertiary));
    }

    private static void DrawPath(DrawingContext context, string data, Rect box, IBrush brush)
    {
        var scale = box.Width / 24;
        using (context.PushTransform(Matrix.CreateScale(scale, scale) * Matrix.CreateTranslation(box.X, box.Y)))
        {
            if (!Paths.TryGetValue(data, out var geometry))
            {
                Paths[data] = geometry = Geometry.Parse(data);
            }
            JGIcon.Fill(context, geometry, brush);
        }
    }

    /// <summary>A name in body text, shortened in its middle to fit <paramref name="width"/> (cached).</summary>
    private FormattedText FittedText(string text, double width, IBrush brush)
    {
        var key = (text, Math.Round(width), brush);
        if (_texts.TryGetValue(key, out var cached))
        {
            return cached;
        }
        if (_texts.Count > 6000)
        {
            _texts.Clear();
        }
        var fitted = MiddleEllipsis.Fit(text, Math.Max(0, width), candidate => Formatted(candidate, brush).WidthIncludingTrailingWhitespace);
        var formatted = Formatted(fitted, brush);
        formatted.MaxTextWidth = Math.Max(1, width);
        formatted.MaxLineCount = 1;
        formatted.Trimming = TextTrimming.CharacterEllipsis;
        _texts[key] = formatted;
        return formatted;
    }

    private static FormattedText Formatted(string text, IBrush brush) =>
        new(text, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, TextFace, JGTypeScale.Body.Size, brush);
}
