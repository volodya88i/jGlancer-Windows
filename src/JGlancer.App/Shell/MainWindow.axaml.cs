using Avalonia;
using Avalonia.Controls;
using JGlancer.App.Library;
using JGlancer.App.Preview;
using Avalonia.Threading;
using JGlancer.App.Viewer;
using JGlancer.App.Viewer.Media;
using JGlancer.Core.Playback;
using JGlancer.Core;
using JGlancer.Core.Model;
using JGlancer.Design;

namespace JGlancer.App.Shell;

/// <summary>The one main window: title bar with menus, the library, and the viewer filling the space below the bar.</summary>
[System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1001", Justification = "The previews are disposed in OnClosed, with the window.")]
internal sealed partial class MainWindow : Window, Actions.IActionHost
{
    private LibraryModel? _model;
    private PhotoViewerView? _viewer;
    private MediaViewerView? _mediaViewer;

    public MainWindow()
    {
        InitializeComponent();
        Title = AppIdentity.Name;
        JGWindowChrome.Apply(this);
        TitleBar.AddFolderRequested += async (_, _) => await Library.AddFolderAsync();
    }

    public MainWindow(LibraryModel model)
        : this()
    {
        _model = model;
        DataContext = model;
        TitleBar.Model = model;
        TitleBar.Primary = model;
        FlagStar.Library = model;
        model.OpenRequested += async (_, id) => await OpenAsync(id);
        // A stack folded or unfolded: the preview's frame timeline follows.
        model.RefsChanged += async (_, _) =>
        {
            if (_preview is { } preview)
            {
                await preview.SequencesChangedAsync();
            }
        };
        _preview = new PreviewModel(model.Services, model.Selection)
        {
            // A folded sequence scrubs and plays in the previews (W-86).
            SequenceFrames = id => ActiveModel is { } active && active.IsFolded(id) ? active.SequenceOf(id)?.Frames : null,
        };
        Library.AttachPreview(_preview);
        TitleBar.SidebarToggleRequested += (_, _) => Library.ToggleSidebar();
        TitleBar.IsSidebarDocked = () => Library.IsSidebarDocked;
        if (Developer.DeveloperOptions.Current.Sidebar is { } sidebar)
        {
            model.SetSidebarCollapsed(sidebar != "docked");
            if (sidebar == "peek")
            {
                model.RefsChanged += (_, _) => Library.PeekSidebar();
            }
        }
        if (Developer.DeveloperOptions.Current.FolderIcon is { } folderIcon)
        {
            var given = false;
            model.RefsChanged += async (_, _) =>
            {
                if (given || model.Roots.Count == 0)
                {
                    return;
                }
                given = true;
                if (folderIcon == "photo")
                {
                    if (model.Refs.Where(r => r.Kind == Core.Model.MediaKind.Photo && r.Id > 0).Select(r => r.Id).FirstOrDefault() is var photo and > 0)
                    {
                        await model.SetFolderIconFromAssetAsync(photo);
                    }
                }
                else
                {
                    await model.SetRootIconAsync(model.Roots[0].Id, Core.Model.FolderIcon.LastEmoji(folderIcon) is { } emoji
                        ? new Core.Model.FolderIcon.Emoji(emoji)
                        : new Core.Model.FolderIcon.Symbol(folderIcon));
                }
            };
        }
        if (Developer.DeveloperOptions.Current.SizeMap is { } mapSlot)
        {
            model.UpdateState(s =>
            {
                s.Split = Core.Model.SplitMode.Off;
                s.SetVisible(Core.Model.LibraryModule.SizeMap, true);
                if (s.SizeMapSlot != mapSlot)
                {
                    s.Move(Core.Model.LibraryModule.SizeMap);
                }
            });
        }
        model.QuickPreviewKey += (_, e) => e.Handled = HandleQuickPreviewKey(e.Key);
        TitleBar.QuickPreviewRequested += (_, _) => ToggleQuickPreview();
        TitleBar.IsQuickPreviewOpen = () => IsQuickPreviewOpen;
        _actions = new Actions.ActionPerformer(model.Services, this);
        AttachActions();
        AttachFileOperations(model);
        AttachSplit(model);
        AttachNowPlaying(model);
        ScanProgress.Model = model;
        WatchVolumes(model);
        // Space plays and pauses the open player wherever the keyboard is (a menu, the title bar, a control that took the
        // focus): the player's own keys reach it only from inside it.
        AddHandler(KeyDownEvent, (_, e) =>
        {
            if (e.Key == Avalonia.Input.Key.Space && e.KeyModifiers == Avalonia.Input.KeyModifiers.None && _mediaViewer is { } player
                && e.Source is Avalonia.Visual source && !Avalonia.VisualTree.VisualExtensions.IsVisualAncestorOf(player, source)
                && source is not TextBox && FocusManager?.GetFocusedElement() is not TextBox)
            {
                player.PerformMediaKey(JGlancer.App.Viewer.Media.MediaCommand.TogglePlay);
                player.Focus();
                e.Handled = true;
            }
        }, Avalonia.Interactivity.RoutingStrategies.Tunnel);
        Settings.SettingsStore.Current.Changed += (_, change) =>
        {
            if (change.Old.SeeThroughPhotoViewer != change.New.SeeThroughPhotoViewer)
            {
                ApplySeeThrough();
            }
        };
        ActualThemeVariantChanged += (_, _) => ApplySeeThrough();
        model.ConfirmWholeDrive = drive => Support.ConfirmDialog.ShowAsync(this, Core.Localization.L.T("Add the whole drive “{0}”?", drive),
            Core.Localization.L.T("Scanning a whole drive takes long and brings in every photo, video and song on it, system and program folders included."),
            Core.Localization.L.T("Add Drive"));
        ShowOnboarding();
    }

    /// <summary>
    /// Disks plugged in or ejected while the app runs (WM_DEVICECHANGE, broadcast to top-level windows): the library's
    /// roots go offline or come back at once (macOS MAC-032). A short wait lets a new volume's folders appear first.
    /// </summary>
    private void WatchVolumes(LibraryModel model)
    {
        const uint deviceChange = 0x0219; // WM_DEVICECHANGE
        const nint arrival = 0x8000; // DBT_DEVICEARRIVAL
        const nint removed = 0x8004; // DBT_DEVICEREMOVECOMPLETE
        var settle = new Avalonia.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        settle.Tick += (_, _) =>
        {
            settle.Stop();
            model.Indexer.VolumesChanged();
        };
        Win32Properties.AddWndProcHookCallback(this, (nint hwnd, uint message, nint wParam, nint lParam, ref bool handled) =>
        {
            if (message == deviceChange && (wParam == arrival || wParam == removed))
            {
                settle.Stop();
                settle.Start();
            }
            return 0;
        });
    }

    /// <summary>First launch: the choice of a look in place of the library, until it is made or skipped (macOS).</summary>
    private void ShowOnboarding()
    {
        var store = Settings.SettingsStore.Current;
        if (store.Settings.HasChosenAppearance)
        {
            return;
        }
        var onboarding = new Settings.OnboardingView();
        Body.Children.Add(onboarding);
        void OnChanged(object? sender, (Core.Settings.AppSettings Old, Core.Settings.AppSettings New) change)
        {
            if (change.New.HasChosenAppearance)
            {
                store.Changed -= OnChanged;
                Body.Children.Remove(onboarding);
                Library.Focus();
            }
        }
        store.Changed += OnChanged;
    }

    private readonly PreviewModel? _preview;
    private QuickPreviewWindow? _quickPreview;

    public LibraryView LibraryView => Library;

    /// <summary>The previews' model (developer hooks).</summary>
    public PreviewModel? Preview => _preview;

    /// <summary>Quick Preview, once it was opened (developer hooks).</summary>
    public QuickPreviewWindow? QuickPreview => _quickPreview;

    public bool IsQuickPreviewOpen => _quickPreview?.IsVisible == true;

    // MARK: Quick Preview

    /// <summary>Space toggles Quick Preview, Esc closes it, Enter pauses, F11 full screen (Space and Esc leave full
    /// screen first); false when the key is not for Quick Preview (macOS AppModel.handle).</summary>
    private bool HandleQuickPreviewKey(QuickPreviewKey key)
    {
        var open = IsQuickPreviewOpen;
        switch (key)
        {
            case QuickPreviewKey.Space when Support.SpaceRepeat.IsRepeat || (open && _quickPreview!.JustShown):
                // A held Space opened or closed it once already; a press right after it opened is the same press.
                return true;
            case QuickPreviewKey.Space when open && _quickPreview!.IsFullScreen:
                _quickPreview.ToggleFullScreen();
                return true;
            case QuickPreviewKey.Space:
                ToggleQuickPreview();
                return true;
            case QuickPreviewKey.Escape when open:
                _quickPreview!.Dismiss();
                return true;
            case QuickPreviewKey.Enter when open:
                _preview?.TogglePlay();
                return true;
            case QuickPreviewKey.FullScreen when open:
                _quickPreview!.ToggleFullScreen();
                return true;
            default:
                return false;
        }
    }

    public void ToggleQuickPreview()
    {
        if (IsQuickPreviewOpen)
        {
            _quickPreview!.Dismiss();
        }
        else
        {
            OpenQuickPreview();
        }
    }

    public void OpenQuickPreview()
    {
        if (_preview is null || _model is null || ActiveModel?.Selection.Previewed is null || IsViewerOpen)
        {
            return;
        }
        if (_quickPreview is null)
        {
            var window = new QuickPreviewWindow(_preview);
            window.Dismissed += (_, _) => QuickPreviewClosed();
            window.OpenRequested += async (_, _) =>
            {
                // The file shown opens in the viewer, as Enter on the grid would.
                if (ActiveModel?.Selection.Previewed is { } previewed)
                {
                    window.Dismiss();
                    await OpenAsync(previewed);
                }
            };
            window.ArrowPressed += (_, key) => Library.MoveSelection(key switch
            {
                Avalonia.Input.Key.Left => GridMove.Left,
                Avalonia.Input.Key.Right => GridMove.Right,
                Avalonia.Input.Key.Up => GridMove.Up,
                _ => GridMove.Down,
            });
            _quickPreview = window;
        }
        _quickPreview.Place(_model.State.QuickPreviewFrame, this);
        _preview.SetQuickPreviewOpen(true);
        _quickPreview.Show(this);
    }

    private void QuickPreviewClosed()
    {
        _preview?.SetQuickPreviewOpen(false);
        if (_quickPreview?.LastFrame is { } frame && _model is { } model && frame != model.State.QuickPreviewFrame)
        {
            model.UpdateState(s => s.QuickPreviewFrame = frame);
        }
    }

    protected override void OnClosing(WindowClosingEventArgs e)
    {
        base.OnClosing(e);
        if (_quickPreview is { } window)
        {
            window.AllowsClose = true;
        }
    }

    protected override void OnClosed(EventArgs e)
    {
        // An open player stops with the window: the app may stay in the notification area (Space helper), silent.
        CloseViewer(reveal: false);
        _quickPreview?.Close();
        _preview?.Dispose();
        _nowPlaying?.Dispose();
        _mediaKeys?.Dispose();
        _mediaSession?.Dispose();
        _stems?.Dispose();
        _conversions?.Dispose();
        base.OnClosed(e);
    }

    /// <summary>The open photo viewer, if any (developer hooks).</summary>
    public PhotoViewerView? Viewer => _viewer;

    /// <summary>The open video or audio viewer, if any (developer hooks).</summary>
    public MediaViewerView? MediaViewer => _mediaViewer;

    /// <summary>The largest screen in device pixels: screen-size decodes fit it, so moving or resizing the window never
    /// needs a new decode.</summary>
    private PixelSize LargestScreen
    {
        get
        {
            var largest = new PixelSize(2560, 1440);
            var area = 0L;
            foreach (var screen in Screens.All)
            {
                var size = screen.Bounds.Size;
                if ((long)size.Width * size.Height > area)
                {
                    area = (long)size.Width * size.Height;
                    largest = size;
                }
            }
            return largest;
        }
    }

    /// <summary>
    /// Opens the viewer on a library file (macOS openViewer, D-09): a photo pages through the photos the pane shows (its
    /// folder, with the subfolders' files only while View â–¸ Include Subfolders is on; W-67), a video or audio file plays
    /// through the files of its kind there, in the library's sort. A file outside that (a search) gets its own folder.
    /// </summary>
    /// <param name="from">The pane's model it was opened in (split view); the active one by default.</param>
    public async Task OpenAsync(long assetId, LibraryModel? from = null)
    {
        if ((from ?? ActiveModel) is not { } model || IsViewerOpen)
        {
            return;
        }
        var assets = await model.Store.AssetsAsync([assetId]);
        if (assets.Count == 0)
        {
            return;
        }
        var asset = assets[0];
        var ids = await PagingListAsync(model, asset);
        if (IsViewerOpen)
        {
            return;
        }
        // The previews stand aside while a viewer is open (macOS viewerChanged).
        if (IsQuickPreviewOpen)
        {
            _quickPreview!.Dismiss();
        }
        _preview?.Suspend();
        if (asset.Kind == MediaKind.Photo)
        {
            OpenPhotos(model, ids, ids.IndexOf(assetId), asset);
        }
        else
        {
            var rows = (await model.Store.AssetsAsync(ids)).ToDictionary(row => row.Id);
            var items = ids.Where(rows.ContainsKey).Select(id => PlaybackItem.From(rows[id])).ToList();
            OpenMedia(model, asset.Kind, items, Math.Max(0, items.FindIndex(item => item.AssetId == assetId)));
        }
    }

    /// <summary>The files a viewer pages through from <paramref name="asset"/>: of its kind, as the pane shows them.</summary>
    private static async Task<List<long>> PagingListAsync(LibraryModel model, Asset asset)
    {
        var query = new AssetQuery
        {
            // From an album: its files of that kind in its order; from the column view, its own column's (W-135); else
            // the folder shown, as the pane shows it.
            Scope = model.State.AlbumId is { } album ? QueryScope.Album(album)
                : model.ShowsColumns ? QueryScope.InFolder(asset.FolderId, includeSubfolders: false)
                : QueryScope.InFolder(model.State.FolderId ?? asset.FolderId, model.State.IncludeSubfolders),
            Kinds = new HashSet<MediaKind> { asset.Kind },
            Sort = model.State.Sort,
            Ascending = model.State.Ascending,
        };
        var ids = (await model.Store.AssetRefsAsync(query)).Select(r => r.Id).ToList();
        if (!ids.Contains(asset.Id))
        {
            // Not among them (found by a search elsewhere, or opened from Explorer while an album it is not in is
            // shown): the files of its own folder, in the library's sort.
            ids = [.. (await model.Store.AssetRefsAsync(query with { Scope = QueryScope.InFolder(asset.FolderId, includeSubfolders: false) })).Select(r => r.Id)];
        }
        if (ids.Count == 0)
        {
            ids.Add(asset.Id);
        }
        return ids;
    }

    private void OpenPhotos(LibraryModel model, List<long> ids, int index, Asset? opened = null)
    {
        var viewer = new PhotoViewerView
        {
            Model = new PhotoViewerModel(model.Services, ids, Math.Max(0, index), LargestScreen, opened),
        };
        viewer.CloseRequested += (_, _) => OnViewerClose();
        viewer.LibraryRequested += (_, _) => ShowLibrary();
        _viewer = viewer;
        Body.Children.Add(viewer);
        CoverLibrary(viewer);
        ApplySeeThrough();
    }

    /// <summary>
    /// A photo viewer opening over the library fades in (DESIGN.md §9); the library hides once it is covered, at once
    /// when nothing moves. The players appear at once: their video surface does not fade.
    /// </summary>
    private void CoverLibrary(Control viewer)
    {
        if (!Settings.Motion.Enabled)
        {
            Library.IsVisible = false;
            return;
        }
        Support.Animate.Appear(viewer);
        Avalonia.Threading.DispatcherTimer.RunOnce(() =>
        {
            if (IsViewerOpen && Body.Children.Contains(viewer))
            {
                Library.IsVisible = false;
            }
        }, TimeSpan.FromSeconds(Design.JGMetrics.FadeDuration));
    }

    /// <summary>
    /// Settings → See through the photo viewer (MAC-023): while a photo is open the window turns clear and shows the
    /// desktop and other windows through Windows' acrylic; opaque again when the viewer closes. Only with Windows'
    /// transparency effects on and no contrast theme.
    /// </summary>
    private void ApplySeeThrough()
    {
        var clear = _viewer is not null && Settings.SettingsStore.Current.Settings.SeeThroughPhotoViewer
            && Platform.Windows.SystemTransparency.Enabled && !Design.JGTheme.IsContrastTheme;
        if (_viewer is { } viewer)
        {
            viewer.SeeThrough = clear;
        }
        if (clear)
        {
            // The desktop shows through the viewer, not the library it opened over.
            Library.IsVisible = false;
        }
        if (clear == _isClear)
        {
            return;
        }
        _isClear = clear;
        TransparencyLevelHint = clear ? [WindowTransparencyLevel.AcrylicBlur, WindowTransparencyLevel.Blur] : [WindowTransparencyLevel.None];
        if (clear)
        {
            Background = Avalonia.Media.Brushes.Transparent;
        }
        else
        {
            this[!BackgroundProperty] = this.GetResourceObservable(Design.JGColor.BgBase.ResourceKey).ToBinding();
        }
    }

    private bool _isClear;

    private void OpenMedia(LibraryModel model, MediaKind kind, List<PlaybackItem> items, int index)
    {
        if (!JGlancer.Mpv.MpvPlayer.IsAvailable || items.Count == 0)
        {
            // Without libmpv (scripts\deps.ps1 not run) there is no player.
            _preview?.Resume();
            return;
        }
        var viewer = new MediaViewerView
        {
            Model = new MediaViewerModel(model.Services, kind, items, index, model.Services.PlaybackPreferences),
        };
        viewer.CloseRequested += (_, _) => OnViewerClose();
        viewer.LibraryRequested += (_, _) => ShowLibrary();
        viewer.MiniPlayerRequested += (_, media) => HandToMiniPlayer(media);
        viewer.FullScreenRequested += (_, _) => ToggleFullScreen();
        viewer.MessageRequested += (_, message) => _fileOps?.ShowMessage(message);
        _mediaViewer = viewer;
        viewer.BackdropUnderTitleBarChanged += (_, _) => UpdateTitleBarOverlay();
        Body.Children.Add(viewer);
        Library.IsVisible = false;
        UpdateTitleBarOverlay();
        UpdateMediaKeys();
        if (Developer.DeveloperOptions.Current.HdrCheck is { } hdrLog && kind == MediaKind.Video)
        {
            _ = viewer.RunHdrCheckAsync(hdrLog);
        }
        if (Developer.DeveloperOptions.Current.SwitchCheck is { } switchLog && kind == MediaKind.Video)
        {
            _ = viewer.RunSwitchCheckAsync(switchLog);
        }
        if (Developer.DeveloperOptions.Current.LiveCheck is { } liveLog && kind == MediaKind.Audio)
        {
            _ = viewer.RunLiveCheckAsync(liveLog);
        }
        if (Developer.DeveloperOptions.Current.TracksCheck is { } tracksLog && kind == MediaKind.Video)
        {
            _ = viewer.RunTracksCheckAsync(tracksLog);
        }
    }

    /// <summary>
    /// The title bar lies over the app (W-141): the body starts below it, except under a song's backdrop (the blurred cover
    /// or the live waves), which runs up under a clear title bar while the player's controls stay below it. Full screen
    /// hides it.
    /// </summary>
    private void UpdateTitleBarOverlay()
    {
        var shown = TitleBar.IsVisible;
        var under = shown && _mediaViewer is { BackdropUnderTitleBar: true } media && Body.Children.Contains(media);
        Body.Margin = shown && !under ? Design.JGInsets.UnderTitleBar : default;
        TitleBar.IsClear = under;
        if (_mediaViewer is { } viewer)
        {
            viewer.TopInset = under ? Design.JGMetrics.TitleBarHeight : 0;
        }
    }

    /// <summary>Full screen hides the title bar (W-04); the viewer's Esc leaves it first.</summary>
    private void ToggleFullScreen()
    {
        WindowState = WindowState == WindowState.FullScreen ? WindowState.Normal : WindowState.FullScreen;
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == WindowStateProperty)
        {
            var fullScreen = WindowState == WindowState.FullScreen;
            TitleBar.IsVisible = !fullScreen;
            NowPlayingHost.IsVisible = !fullScreen;
            if (_mediaViewer is not null)
            {
                _mediaViewer.IsFullScreen = fullScreen;
            }
            UpdateTitleBarOverlay();
        }
    }

    /// <summary>Back to the library with the file shown last selected and scrolled into view.</summary>
    /// <param name="reveal">False when another file opens right away (from Explorer): nothing to show in between.</param>
    public void CloseViewer(bool reveal = true)
    {
        long? shown = null;
        if (_viewer is { } viewer)
        {
            shown = viewer.Model?.CurrentId;
            viewer.Model?.Dispose();
            viewer.Model = null;
            Body.Children.Remove(viewer);
            _viewer = null;
            ApplySeeThrough();
        }
        shown = CloseCompare() ?? shown;
        if (_mediaViewer is { } media && media.Model is { } mediaModel)
        {
            shown = mediaModel.Current?.AssetId;
            mediaModel.Playback.Stop();
            var released = media.PlayerReleased;
            Body.Children.Remove(media);
            media.Model = null;
            _mediaViewer = null;
            UpdateTitleBarOverlay();
            UpdateMediaKeys();
            // The player goes once the video surface freed its render context (mpv's rule).
            _ = released.ContinueWith(_ => Dispatcher.UIThread.Post(mediaModel.Dispose), TaskScheduler.Default);
            if (WindowState == WindowState.FullScreen)
            {
                WindowState = WindowState.Normal;
            }
        }
        Library.IsVisible = !IsViewerOnly;
        _outsideFolder = null;
        if (reveal && shown is > 0 and var id)
        {
            Library.Reveal(id);
        }
        _preview?.Resume();
    }
}