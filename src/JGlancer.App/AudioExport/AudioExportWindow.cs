using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using JGlancer.App.Settings;
using JGlancer.App.Viewer.Media;
using JGlancer.Core.Localization;
using JGlancer.Core.Playback;
using JGlancer.Design;

namespace JGlancer.App.AudioExport;

/// <summary>What the export window decided: the folder, the tracks (in the file's order) and the format.</summary>
internal sealed record AudioExportRequest(string Folder, IReadOnlyList<AudioTrackInfo> Tracks, AudioExportFormat Format);

/// <summary>
/// Export Audio… (W-121): a video's sound as its own file. Where it goes (next to the video by default, or a chosen
/// folder), which audio tracks when the video has several (each its own file, at least one ticked), and the format
/// (M4A, WAV or FLAC, remembered by the caller).
/// </summary>
internal sealed class AudioExportWindow : Window
{
    private readonly string _video;
    private readonly IReadOnlyList<AudioTrackInfo> _tracks;
    private readonly HashSet<long> _ticked;
    private readonly TextBlock _where;
    private readonly TextBlock _note;
    private readonly Button _export = new() { Content = L.T("Export|button"), IsDefault = true, Classes = { "primary" } };
    private string _folder;
    private AudioExportFormat _format;

    private AudioExportWindow(string video, IReadOnlyList<AudioTrackInfo> tracks, AudioExportFormat format)
    {
        _video = video;
        _tracks = tracks;
        _ticked = [.. AudioExports.FirstChoice(tracks)];
        _folder = Path.GetDirectoryName(video) ?? "";
        _format = format;
        Title = L.T("Export Audio");
        Width = JGMetrics.DialogWidth;
        SizeToContent = SizeToContent.Height;
        CanResize = false;
        ShowInTaskbar = false;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        this[!BackgroundProperty] = this.GetResourceObservable(JGColor.BgPanel.ResourceKey).ToBinding();
        JGWindowChrome.Apply(this);

        var heading = SettingsUi.Text(L.T("Export Audio from “{0}”", Path.GetFileName(video)), "heading", JGColor.TextPrimary);
        heading.TextWrapping = TextWrapping.Wrap;
        _where = SettingsUi.Text("", "mono", JGColor.TextSecondary);
        var choose = new Button { Content = L.T("Choose…") };
        choose.Click += async (_, _) => await ChooseFolderAsync();
        var whereRow = new Avalonia.Controls.Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = JGSpacing.S };
        whereRow.Children.Add(_where);
        Avalonia.Controls.Grid.SetColumn(choose, 1);
        whereRow.Children.Add(choose);

        var formats = SettingsUi.Segmented(L.T("Format"),
            [("M4A", AudioExportFormat.M4a), ("WAV", AudioExportFormat.Wav), ("FLAC", AudioExportFormat.Flac)], format, value =>
            {
                _format = value;
                ShowFormat();
            });
        _note = SettingsUi.Text("", "body", JGColor.TextTertiary, wraps: true);

        var cancel = new Button { Content = L.T("Cancel"), IsCancel = true };
        cancel.Click += (_, _) => Close(null);
        _export.Click += (_, _) => Close(new AudioExportRequest(_folder, [.. _tracks.Where(t => _ticked.Contains(t.Id))], _format));
        var content = new StackPanel
        {
            Margin = new Thickness(JGSpacing.L),
            Spacing = JGSpacing.M,
            Children = { heading, SettingsUi.Group(L.T("Save To"), whereRow) },
        };
        // One track needs no choice.
        if (tracks.Count > 1)
        {
            content.Children.Add(SettingsUi.Group(L.T("Audio Tracks"), [.. tracks.Select(TrackBox)]));
        }
        content.Children.Add(SettingsUi.Group(L.T("Format"), formats, _note));
        content.Children.Add(new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Right,
            Spacing = JGSpacing.Xs,
            Children = { cancel, _export },
        });
        Content = content;
        KeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape)
            {
                Close(null);
            }
        };
        ShowFolder();
        ShowFormat();
    }

    public static Task<AudioExportRequest?> AskAsync(Window owner, string video, IReadOnlyList<AudioTrackInfo> tracks, AudioExportFormat format) =>
        new AudioExportWindow(video, tracks, format).ShowDialog<AudioExportRequest?>(owner);

    /// <summary>A tick per track; the last ticked one stays ticked.</summary>
    private Control TrackBox(AudioTrackInfo track)
    {
        var title = TrackTitles.Title(track.Number, track.Language, track.Title, track.Codec, track.Channels);
        var box = new CheckBox { Content = title, IsChecked = _ticked.Contains(track.Id) };
        Avalonia.Automation.AutomationProperties.SetName(box, title);
        box.IsCheckedChanged += (_, _) =>
        {
            if (box.IsChecked == true)
            {
                _ticked.Add(track.Id);
            }
            else if (_ticked.Count > 1)
            {
                _ticked.Remove(track.Id);
            }
            box.IsChecked = _ticked.Contains(track.Id);
            ShowFolder();
        };
        return box;
    }

    /// <summary>The first file's path (or the folder, for several), as it will be named.</summary>
    private void ShowFolder()
    {
        var first = _tracks.FirstOrDefault(t => _ticked.Contains(t.Id));
        var shown = first is not null && _ticked.Count == 1
            ? Path.Combine(_folder, AudioExports.FileName(_video, first, _tracks.Count, _format))
            : _folder;
        _where.Text = shown;
        ToolTip.SetTip(_where, shown);
    }

    private void ShowFormat()
    {
        _note.Text = _format switch
        {
            AudioExportFormat.Wav => L.T("Uncompressed, as the track decodes: the largest files."),
            AudioExportFormat.Flac => L.T("Lossless, about half the size of WAV."),
            _ => L.T("AAC, small files; a lossless track stays lossless (Apple Lossless)."),
        };
        ShowFolder();
    }

    private async Task ChooseFolderAsync()
    {
        var start = await StorageProvider.TryGetFolderFromPathAsync(new Uri(_folder + Path.DirectorySeparatorChar));
        var folders = await StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions
        {
            AllowMultiple = false,
            Title = L.T("Save To"),
            SuggestedStartLocation = start,
        });
        if (folders is [var folder] && folder.TryGetLocalPath() is { } path)
        {
            _folder = path;
            ShowFolder();
        }
    }
}
