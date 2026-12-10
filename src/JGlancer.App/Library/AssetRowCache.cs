using Avalonia.Media.Imaging;
using Avalonia.Threading;
using JGlancer.Core.Model;
using JGlancer.Media.Thumbnails;

namespace JGlancer.App.Library;

/// <summary>
/// The library rows and small thumbnails of the files a custom-drawn view shows (the column view, W-135; the list keeps
/// its own): rows fetched in batches for what is on screen and around it, at most <see cref="Capacity"/> kept; small
/// thumbnails for what is on screen, cancelled when the files change; rows fetched again half a second after the
/// library changed, at once after a flag changed. <paramref name="changed"/> runs on the UI thread when something
/// arrived.
/// </summary>
internal sealed class AssetRowCache(Action changed)
{
    private const int Capacity = 5000;

    private readonly Dictionary<long, Asset> _rows = [];
    private readonly Queue<long> _order = new();
    private readonly HashSet<long> _inFlight = [];
    private readonly Dictionary<long, CancellationTokenSource> _thumbnailTasks = [];
    private readonly HashSet<long> _cloudMisses = [];
    private DispatcherTimer? _refresh;
    private LibraryModel? _model;
    private bool _stale;

    /// <summary>The ids to fetch again after the library changed (the window's files).</summary>
    public Func<IEnumerable<long>>? Shown { get; set; }

    public LibraryModel? Model
    {
        get => _model;
        set
        {
            if (_model is not null)
            {
                _model.Store.Changed -= OnStoreChanged;
                _model.FlagsChanged -= OnFlagsChanged;
            }
            CancelThumbnails();
            _model = value;
            if (_model is not null)
            {
                _model.Store.Changed += OnStoreChanged;
                _model.FlagsChanged += OnFlagsChanged;
            }
        }
    }

    /// <summary>The row of a file, if it is here.</summary>
    public Asset? Get(long id) => _rows.GetValueOrDefault(id);

    /// <summary>Fetches the rows not here yet.</summary>
    public void Want(IEnumerable<long> ids)
    {
        var missing = ids.Where(id => !_rows.ContainsKey(id) && !_inFlight.Contains(id)).ToList();
        if (missing.Count > 0)
        {
            Fetch(missing, replace: false);
        }
    }

    /// <summary>The small thumbnail of a file, when it is here (null also for one that could not be made).</summary>
    public Bitmap? Thumbnail(Asset asset) =>
        _model is { } model && model.Services.Bitmaps.TryGet(ThumbnailRequest.For(asset, ThumbnailBucket.Small).Key, out var bitmap)
            ? bitmap
            : null;

    /// <summary>Asks for the small thumbnail of a file on screen, unless it is here or on its way.</summary>
    public void WantThumbnail(Asset asset)
    {
        if (_model is not { } model)
        {
            return;
        }
        var request = ThumbnailRequest.For(asset, ThumbnailBucket.Small);
        if (!model.Services.Bitmaps.Contains(request.Key))
        {
            RequestThumbnail(model, asset, request);
        }
    }

    /// <summary>Stops the thumbnails on their way (the files changed, the view went away).</summary>
    public void CancelThumbnails()
    {
        foreach (var cancel in _thumbnailTasks.Values)
        {
            cancel.Cancel();
        }
        _thumbnailTasks.Clear();
    }

    /// <summary>The view went away: no more refreshes.</summary>
    public void Stop()
    {
        CancelThumbnails();
        _refresh?.Stop();
    }

    private void Fetch(List<long> ids, bool replace)
    {
        if (_model is not { } model)
        {
            return;
        }
        _inFlight.UnionWith(ids);
        var store = model.Store;
        _ = Load();
        async Task Load()
        {
            var assets = await store.AssetsAsync(ids);
            _inFlight.ExceptWith(ids);
            foreach (var asset in assets)
            {
                if (_rows.ContainsKey(asset.Id))
                {
                    if (!replace)
                    {
                        continue;
                    }
                }
                else
                {
                    _order.Enqueue(asset.Id);
                }
                if (!asset.IsCloudOnly)
                {
                    _cloudMisses.Remove(asset.Id);
                }
                _rows[asset.Id] = asset;
            }
            while (_order.Count > Capacity)
            {
                _rows.Remove(_order.Dequeue());
            }
            changed();
        }
    }

    private void RequestThumbnail(LibraryModel model, Asset asset, ThumbnailRequest request)
    {
        if (_thumbnailTasks.ContainsKey(asset.Id) || (asset.IsCloudOnly && _cloudMisses.Contains(asset.Id)))
        {
            return;
        }
        var cancel = new CancellationTokenSource();
        _thumbnailTasks[asset.Id] = cancel;
        var service = model.Thumbnails;
        var bitmaps = model.Services.Bitmaps;
        _ = Load();
        async Task Load()
        {
            var image = await service.GetAsync(request, ThumbnailPriority.Visible, cancel.Token);
            if (cancel.IsCancellationRequested)
            {
                return;
            }
            _thumbnailTasks.Remove(asset.Id);
            if (image is null && asset.IsCloudOnly)
            {
                _cloudMisses.Add(asset.Id);
                changed();
                return;
            }
            var bitmap = image is null ? null : await Task.Run(() => ThumbnailCache.ToBitmap(image));
            if (cancel.IsCancellationRequested)
            {
                bitmap?.Dispose();
                return;
            }
            bitmaps.Insert(request.Key, bitmap);
            changed();
        }
    }

    private void OnStoreChanged(object? sender, EventArgs e) => Dispatcher.UIThread.Post(() =>
    {
        _stale = true;
        _refresh ??= new DispatcherTimer(TimeSpan.FromMilliseconds(500), DispatcherPriority.Background, (_, _) => Refresh());
        if (!_refresh.IsEnabled)
        {
            _refresh.Start();
        }
    });

    private void OnFlagsChanged(object? sender, EventArgs e)
    {
        _stale = true;
        Refresh();
    }

    private void Refresh()
    {
        _refresh?.Stop();
        if (!_stale)
        {
            return;
        }
        _stale = false;
        var ids = Shown?.Invoke().ToList() ?? [];
        if (ids.Count > 0)
        {
            Fetch(ids, replace: true);
        }
    }
}
