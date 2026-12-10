using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using JGlancer.App.Settings;
using JGlancer.App.Support;
using JGlancer.Core.Conversion;
using JGlancer.Core.Localization;
using JGlancer.Core.Model;
using JGlancer.Core.Scanning;
using JGlancer.Design;
using JGlancer.Platform.Windows;

namespace JGlancer.App.Conversion;

/// <summary>
/// Convert… (W-125): what the chosen photos, videos and songs become — a group per kind present (format, quality,
/// size) — and where the new files go (beside each original by default, or a chosen folder). From the library it is a
/// dialog and the window's queue converts; from Explorer ("Convert with jGlancer") it is a window of its own that
/// converts itself, shows the progress and the result, and takes the files of further launches until it starts.
/// </summary>
internal sealed class ConvertWindow : Window
{
    private readonly List<string> _files = [];
    private readonly bool _standalone;
    private readonly TextBlock _heading;
    private readonly TextBlock _where;
    private readonly Button _beside = new() { Content = L.T("Beside the Originals"), Classes = { "tertiary" } };
    private readonly Button _convert = new() { Content = L.T("Convert|button"), IsDefault = true, Classes = { "primary" } };
    private readonly Control _photos;
    private readonly Control _videos;
    private readonly Control _audio;
    private readonly Control _photoQuality;
    private readonly Control _photoLocation;
    private readonly Control _videoQuality;
    private readonly Control _videoSize;
    private readonly Control _audioQuality;
    private readonly TextBlock _photoNote;
    private readonly TextBlock _videoNote;
    private readonly TextBlock _audioNote;
    private ConvertChoice _choice;
    private string? _folder;
    private ConvertJobs? _jobs;
    private bool _closesWhenStopped;

    private ConvertWindow(IReadOnlyList<string> files, ConvertChoice choice, bool standalone)
    {
        _choice = choice;
        _standalone = standalone;
        Title = L.T("Convert");
        Width = JGMetrics.ReadableTextWidth;
        SizeToContent = SizeToContent.Height;
        CanResize = false;
        ShowInTaskbar = standalone;
        WindowStartupLocation = standalone ? WindowStartupLocation.CenterScreen : WindowStartupLocation.CenterOwner;
        this[!BackgroundProperty] = this.GetResourceObservable(JGColor.BgPanel.ResourceKey).ToBinding();
        JGWindowChrome.Apply(this);
        if (standalone)
        {
            Icon = new WindowIcon(Avalonia.Platform.AssetLoader.Open(new Uri("avares://jGlancer/Assets/jGlancer.ico")));
        }

        _heading = SettingsUi.Text("", "heading", JGColor.TextPrimary);
        _heading.TextWrapping = TextWrapping.Wrap;
        _where = SettingsUi.Text("", "mono", JGColor.TextSecondary);
        var choose = new Button { Content = L.T("Choose…") };
        choose.Click += async (_, _) => await ChooseFolderAsync();
        _beside.Click += (_, _) =>
        {
            _folder = null;
            Refresh();
        };
        var whereRow = new Avalonia.Controls.Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto,Auto"), ColumnSpacing = JGSpacing.S };
        whereRow.Children.Add(_where);
        Avalonia.Controls.Grid.SetColumn(_beside, 1);
        whereRow.Children.Add(_beside);
        Avalonia.Controls.Grid.SetColumn(choose, 2);
        whereRow.Children.Add(choose);

        // Photos
        var photoFormat = Row(L.T("Format"), [("JPEG", PhotoTarget.Jpeg), ("PNG", PhotoTarget.Png), ("WebP", PhotoTarget.Webp),
            ("AVIF", PhotoTarget.Avif), ("TIFF", PhotoTarget.Tiff)], choice.Photo, value => _choice = _choice with { Photo = value });
        _photoQuality = QualityRow(choice.PhotoQuality, value => _choice = _choice with { PhotoQuality = value });
        var photoSize = Row(L.T("Size"), [.. Conversions.PhotoSides.Select(side => (SideLabel(side, "{0}"), side))], choice.PhotoMaxSide,
            value => _choice = _choice with { PhotoMaxSide = value });
        _photoLocation = SettingsUi.Toggle(L.T("Remove the location"), choice.PhotoRemovesLocation, value =>
            _choice = _choice with { PhotoRemovesLocation = value });
        _photoNote = Note();
        _photos = SettingsUi.Group(L.T("Photos"), photoFormat, _photoQuality, photoSize, _photoLocation, _photoNote);

        // Videos
        var videoFormat = Row(L.T("Format"), [("H.264", VideoTarget.H264), ("HEVC", VideoTarget.Hevc), ("AV1", VideoTarget.Av1),
            (L.T("Sound Only"), VideoTarget.SoundOnly)], choice.Video, value => _choice = _choice with { Video = value });
        _videoQuality = QualityRow(choice.VideoQuality, value => _choice = _choice with { VideoQuality = value });
        _videoSize = Row(L.T("Size"), [.. Conversions.VideoSides.Select(side => (SideLabel(side, "{0}p"), side))], choice.VideoMaxShortSide,
            value => _choice = _choice with { VideoMaxShortSide = value });
        _videoNote = Note();
        _videos = SettingsUi.Group(L.T("Videos"), videoFormat, _videoQuality, _videoSize, _videoNote);

        // Audio
        var audioFormat = Row(L.T("Format"), [("MP3", AudioTarget.Mp3), ("M4A", AudioTarget.M4a), ("Opus", AudioTarget.Opus),
            ("FLAC", AudioTarget.Flac), ("WAV", AudioTarget.Wav)], choice.Audio, value => _choice = _choice with { Audio = value });
        _audioQuality = QualityRow(choice.AudioQuality, value => _choice = _choice with { AudioQuality = value });
        _audioNote = Note();
        _audio = SettingsUi.Group(L.T("Audio"), audioFormat, _audioQuality, _audioNote);

        var cancel = new Button { Content = L.T("Cancel"), IsCancel = true };
        cancel.Click += (_, _) => Close(null);
        _convert.Click += (_, _) => Start();
        Content = new StackPanel
        {
            Margin = new Thickness(JGSpacing.L),
            Spacing = JGSpacing.M,
            Children =
            {
                _heading,
                SettingsUi.Group(L.T("Save To"), whereRow),
                _photos,
                _videos,
                _audio,
                new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    HorizontalAlignment = HorizontalAlignment.Right,
                    Spacing = JGSpacing.Xs,
                    Children = { cancel, _convert },
                },
            },
        };
        // Closed while converting: the file being made is stopped and removed first, then the window goes.
        Closing += (_, e) =>
        {
            if (_jobs is { IsBusy: true } jobs)
            {
                e.Cancel = true;
                _closesWhenStopped = true;
                jobs.Stop();
            }
        };
        Add(files);
    }

    /// <summary>From the library: the window as a dialog; the run it returns goes to the window's queue.</summary>
    public static Task<ConvertRun?> AskAsync(Window owner, IReadOnlyList<string> files, ConvertChoice choice) =>
        new ConvertWindow(files, choice, standalone: false).ShowDialog<ConvertRun?>(owner);

    /// <summary>From Explorer: a window of its own that converts by itself.</summary>
    public static ConvertWindow Standalone(IReadOnlyList<string> files, ConvertChoice choice) => new(files, choice, standalone: true);

    /// <summary>The user pressed Convert (the caller remembers the choice).</summary>
    public event EventHandler<ConvertRun>? Started;

    /// <summary>Convert was pressed: files from later launches open a window of their own.</summary>
    public bool HasStarted { get; private set; }

    /// <summary>More files (Explorer starts the app once per file); ignored once the conversion started.</summary>
    public void Add(IEnumerable<string> files)
    {
        if (HasStarted)
        {
            return;
        }
        foreach (var file in files)
        {
            if (MediaClassifier.Classify(file) is not null && !_files.Contains(file, StringComparer.OrdinalIgnoreCase))
            {
                _files.Add(file);
            }
        }
        Refresh();
    }

    /// <summary>The heading, the folder, which groups and rows show, the notes.</summary>
    private void Refresh()
    {
        _heading.Text = _files.Count == 1 ? L.T("Convert “{0}”", Path.GetFileName(_files[0])) : L.Plural("Convert {0} files", _files.Count);
        var where = _folder ?? L.T("Beside the originals");
        _where.Text = where;
        ToolTip.SetTip(_where, where);
        _beside.IsVisible = _folder is not null;
        var kinds = _files.Select(f => MediaClassifier.Classify(f)?.Kind).OfType<MediaKind>().ToHashSet();
        _photos.IsVisible = kinds.Contains(MediaKind.Photo);
        _videos.IsVisible = kinds.Contains(MediaKind.Video);
        var soundOnly = _choice.Video == VideoTarget.SoundOnly;
        _audio.IsVisible = kinds.Contains(MediaKind.Audio) || (_videos.IsVisible && soundOnly);
        _photoQuality.IsVisible = !Conversions.IsLossless(_choice.Photo);
        _photoLocation.IsVisible = _choice.Photo is PhotoTarget.Jpeg or PhotoTarget.Tiff;
        _photoNote.Text = _choice.Photo switch
        {
            PhotoTarget.Png => L.T("Lossless, keeps transparency; without the camera details."),
            PhotoTarget.Tiff => L.T("Lossless; keeps the date taken and the camera details."),
            PhotoTarget.Webp or PhotoTarget.Avif => L.T("Small files, read by browsers and newer apps; without the camera details."),
            _ => L.T("Keeps the date taken and the camera details; transparency becomes white."),
        };
        _videoQuality.IsVisible = !soundOnly;
        _videoSize.IsVisible = !soundOnly;
        _videoNote.Text = soundOnly
            ? L.T("The first sound track, in the audio format below.")
            : L.T("MP4 with the first sound track; subtitles are left out. The graphics card encodes when it can.");
        _audioQuality.IsVisible = !Conversions.IsLossless(_choice.Audio);
        _audioNote.Text = _choice.Audio switch
        {
            AudioTarget.Wav => L.T("Uncompressed, as the track decodes: the largest files."),
            AudioTarget.Flac => L.T("Lossless, about half the size of WAV."),
            _ => L.T("Titles and artists are kept; the cover is left out."),
        };
        _convert.IsEnabled = _files.Count > 0;
    }

    private void Start()
    {
        if (_files.Count == 0 || HasStarted)
        {
            return;
        }
        var run = new ConvertRun([.. _files], _choice, _folder);
        Started?.Invoke(this, run);
        if (!_standalone)
        {
            Close(run);
            return;
        }
        HasStarted = true;
        var jobs = new ConvertJobs((_, result) => ShowResult(result));
        _jobs = jobs;
        var card = new JobProgressView
        {
            Margin = default,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Top,
            MinWidth = 0,
            BoxShadow = default,
            Jobs = jobs,
        };
        Detach(_heading);
        Content = new StackPanel { Margin = new Thickness(JGSpacing.L), Spacing = JGSpacing.M, Children = { _heading, card } };
        jobs.Enqueue(run);
    }

    /// <summary>Explorer's window when its run ended: what was made, Show in Explorer, Close.</summary>
    private void ShowResult(ConvertResult result)
    {
        if (_closesWhenStopped)
        {
            Close();
            return;
        }
        _heading.Text = result.Message;
        var close = new Button { Content = L.T("Close"), IsDefault = true, IsCancel = true, Classes = { "primary" } };
        close.Click += (_, _) => Close();
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Spacing = JGSpacing.Xs };
        if (result.Made.Count > 0)
        {
            var show = new Button { Content = L.T("Show in Explorer") };
            show.Click += (_, _) => ShellFiles.ShowInExplorer(result.Made);
            buttons.Children.Add(show);
        }
        buttons.Children.Add(close);
        Detach(_heading);
        Content = new StackPanel { Margin = new Thickness(JGSpacing.L), Spacing = JGSpacing.M, Children = { _heading, buttons } };
        Activate();
    }

    /// <summary>Takes a control out of the panel it is in, so the next page can hold it.</summary>
    private static void Detach(Control control)
    {
        if (control.Parent is Panel panel)
        {
            panel.Children.Remove(control);
        }
    }

    /// <summary>A labeled segmented choice that refreshes the window when it changes.</summary>
    private Control Row<T>(string label, IReadOnlyList<(string Label, T Value)> options, T current, Action<T> set) =>
        SettingsUi.Labeled(label, SettingsUi.Segmented(label, options, current, value =>
        {
            set(value);
            Refresh();
        }));

    private Control QualityRow(ConvertQuality current, Action<ConvertQuality> set) =>
        Row(L.T("Quality"), [(L.T("High|quality"), ConvertQuality.High), (L.T("Medium|quality"), ConvertQuality.Medium),
            (L.T("Small|quality"), ConvertQuality.Small)], current, set);

    /// <summary>"Original" for 0, else the number ("1920", "1080p").</summary>
    private static string SideLabel(int side, string format) =>
        side == 0 ? L.T("Original|size") : string.Format(System.Globalization.CultureInfo.InvariantCulture, format, side);

    private static TextBlock Note() => SettingsUi.Text("", "body", JGColor.TextTertiary, wraps: true);

    private async Task ChooseFolderAsync()
    {
        var first = _files.Count > 0 ? Path.GetDirectoryName(_files[0]) : null;
        var start = _folder ?? first;
        var suggested = start is null ? null : await StorageProvider.TryGetFolderFromPathAsync(new Uri(start + Path.DirectorySeparatorChar));
        var folders = await StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions
        {
            AllowMultiple = false,
            Title = L.T("Save To"),
            SuggestedStartLocation = suggested,
        });
        if (folders is [var folder] && folder.TryGetLocalPath() is { } path)
        {
            _folder = path;
            Refresh();
        }
    }
}
