using System.Globalization;
using Avalonia;
using Avalonia.Animation;
using Avalonia.Animation.Easings;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Interactivity;
using Avalonia.Threading;
using JGlancer.Core.Localization;
using JGlancer.Design;
using JGlancer.Platform.Windows;

namespace JGlancer.App.Viewer;

/// <summary>
/// The photo viewer (macOS PhotoViewerView): ← → page through the folder wherever the focus is, Esc returns to the
/// library, Ctrl+0 / 9 / 1 / = / - zoom. The HUD fades after <see cref="JGMetrics.HudIdleSeconds"/> without pointer
/// movement (and the cursor hides until it moves); the filmstrip comes and goes as <see cref="FilmstripRevealer"/> says.
/// Each wait is one single-shot timer restarted by activity, never a polling loop.
/// </summary>
internal sealed partial class PhotoViewerView : UserControl
{
    private readonly SwipePager _pager = new();
    private readonly DispatcherTimer _hudTimer;
    private readonly FilmstripRevealer _filmstrip;
    private readonly PhotoTextBar _textBar = new();
    private PhotoViewerModel? _model;
    private bool _isHudVisible = true;
    private Point? _lastPointer;

    public PhotoViewerView()
    {
        InitializeComponent();
        FailedText.Text = L.T("Can't open this photo.");
        _hudTimer = new DispatcherTimer(TimeSpan.FromSeconds(JGMetrics.HudIdleSeconds), DispatcherPriority.Normal, (_, _) => HideHud());
        _hudTimer.Stop();
        _filmstrip = new FilmstripRevealer(FilmstripToggle, FilmstripToggleGlyph, FilmstripPanel, Strip);

        TopBar.BackRequested += (_, _) => LibraryRequested?.Invoke(this, EventArgs.Empty);
        TextButton.Click += (_, _) => SetTextMode(!_isTextMode);
        _textBar.CopyRequested += async (_, _) => await CopyTextAsync();
        _textBar.CloseRequested += (_, _) => SetTextMode(false);
        Grid.SetRow(_textBar.View, 1);
        Hud.Children.Add(_textBar.View);
        RotateLeftButton.Click += (_, _) => _model?.Rotate(-1);
        RotateRightButton.Click += (_, _) => _model?.Rotate(1);
        FitButton.Click += (_, _) => Canvas.Zoom(ZoomCommand.Fit);
        ActualSizeButton.Click += (_, _) => Canvas.Zoom(ZoomCommand.ActualSize);
        PreviousButton.Click += (_, _) => Page(-1);
        NextButton.Click += (_, _) => Page(1);

        Canvas.Pager = _pager;
        Canvas.Neighbor = offset => _model?.NeighborPicture(offset);
        Canvas.Navigate += (_, direction) => Page(direction);
        Canvas.ZoomedBeyondFit += (_, _) => _model?.RequestFullResolution();
        _pager.Changed += (_, _) => Canvas.InvalidateVisual();
        _pager.Host = () => TopLevel.GetTopLevel(this);
        _pager.CanPage = direction => _model?.CanMove(direction) ?? false;
        _pager.Page = direction => _model?.Move(direction);

        AddHandler(KeyDownEvent, OnKeyDown, RoutingStrategies.Tunnel);
        AddHandler(PointerMovedEvent, OnPointerMoved, RoutingStrategies.Tunnel, handledEventsToo: true);
        AddHandler(PointerPressedEvent, (_, _) => ShowHud(), RoutingStrategies.Tunnel, handledEventsToo: true);
        AddHandler(ContextRequestedEvent, (_, _) => ShowHud(), RoutingStrategies.Tunnel, handledEventsToo: true);
        AddHandler(PointerWheelChangedEvent, (_, _) => ShowHud(), RoutingStrategies.Tunnel, handledEventsToo: true);
        PointerExited += (_, _) => _filmstrip.PointerLeft();
    }

    /// <summary>Esc or "‹ Library".</summary>
    public event EventHandler? CloseRequested;

    /// <summary>"‹ Library" (it also loads the library when the app was opened for a file, D-65).</summary>
    public event EventHandler? LibraryRequested;

    public PhotoViewerModel? Model
    {
        get => _model;
        set
        {
            if (_model is not null)
            {
                _model.Changed -= OnModelChanged;
            }
            _model = value;
            Strip.Model = value;
            if (_model is not null)
            {
                _model.Changed += OnModelChanged;
            }
            Update();
        }
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        // Fades and the swipe follow Windows' animation effects setting (Reduce Motion counterpart).
        var animated = Settings.Motion.Enabled;
        // Settings → Appearance: the neighbor slides in while swiping (Beauty), or the photo turns at once.
        _pager.IsAnimated = animated && Settings.SettingsStore.Current.Settings.SwipeAnimation;
        if (animated)
        {
            Hud.Transitions = [Fade()];
            FilmstripPanel.Transitions = [Fade()];
        }
        _filmstrip.Attach();
        ShowHud();
        Dispatcher.UIThread.Post(() => Canvas.Focus(), DispatcherPriority.Input);
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        StopAnimation();
        _hudTimer.Stop();
        _filmstrip.Detach();
        SetTextMode(false);
        Cursor = null;
        base.OnDetachedFromVisualTree(e);
    }

    private static DoubleTransition Fade() => new()
    {
        Property = OpacityProperty,
        Duration = TimeSpan.FromSeconds(JGMetrics.FadeDuration),
        Easing = new CubicEaseOut(),
    };

    private void OnModelChanged(object? sender, EventArgs e) => Update();

    /// <summary>
    /// The window is clear behind the viewer (Settings → See through the photo viewer, MAC-023): the photo lies on the
    /// desktop's acrylic under <c>bg.media</c> at 25 % instead of on solid <c>bg.media</c>.
    /// </summary>
    public bool SeeThrough
    {
        get => _seeThrough;
        set
        {
            _seeThrough = value;
            Root[!Avalonia.Controls.Panel.BackgroundProperty] = Root.GetResourceObservable(Design.JGColor.BgMedia.ResourceKey,
                brush => value && brush is Avalonia.Media.ISolidColorBrush solid
                    ? new Avalonia.Media.SolidColorBrush(solid.Color, Design.JGMetrics.SeeThroughTintOpacity) : brush).ToBinding();
        }
    }

    private bool _seeThrough;

    private Support.AnimationPlayer? _animation;
    private long? _animatedId;

    /// <summary>
    /// An animated GIF or PNG plays once its own picture is decoded (MAC-039): still while a thumbnail stands in, while
    /// it is turned, out of the window, or with motion off; the decoded first frame shows until the frames come.
    /// </summary>
    private void UpdateAnimation(PhotoViewerModel model)
    {
        var plays = model.Picture is { IsPlaceholder: false } && model.QuarterTurns == 0 && model.Current is { } asset
            && Support.AnimationPlayer.MayAnimate(asset.Path) && Settings.Motion.Enabled && VisualRoot is not null;
        if (!plays)
        {
            StopAnimation();
            return;
        }
        if (_animatedId == model.CurrentId)
        {
            return;
        }
        StopAnimation();
        var id = model.CurrentId;
        _animatedId = id;
        _animation = Support.AnimationPlayer.Start(model.Current!.Path, frame =>
        {
            if (_animatedId == id)
            {
                Canvas.AnimationFrame = frame;
            }
        });
    }

    private void StopAnimation()
    {
        Canvas.AnimationFrame = null;
        _animation?.Dispose();
        _animation = null;
        _animatedId = null;
    }

    private void Update()
    {
        if (_model is not { } model)
        {
            Canvas.Display(null, null, 0);
            return;
        }
        Canvas.Display(model.CurrentId, model.Picture, model.QuarterTurns);
        UpdateAnimation(model);
        var name = model.Current?.Name ?? "";
        TopBar.Show(name, model.Index, model.Count, model.CurrentId);
        Avalonia.Automation.AutomationProperties.SetName(Canvas, name);
        PreviousButton.IsVisible = model.CanMove(-1);
        NextButton.IsVisible = model.CanMove(1);
        FailedMessage.IsVisible = model.Failed;
        if (_isTextMode)
        {
            ReadText();
        }
        DownloadingText.IsVisible = model.IsDownloading && model.Picture is null;
        _filmstrip.SetAvailable(model.Count > 1);
    }

    /// <summary><c>--photo-text</c>: text mode on, the words over the photo and the card, for a snapshot.</summary>
    internal void ShowTextPanelInWindow() => SetTextMode(true);

    private void Page(int offset)
    {
        _model?.Move(offset);
        ShowHud();
    }

    // MARK: Keyboard

    private void OnKeyDown(object? sender, KeyEventArgs e)
    {
        if (_isTextMode && TextKey(e))
        {
            e.Handled = true;
            return;
        }
        var control = e.KeyModifiers == KeyModifiers.Control;
        var plain = e.KeyModifiers == KeyModifiers.None;
        ZoomCommand? zoom = !control ? null : e.Key switch
        {
            Key.D0 or Key.NumPad0 => ZoomCommand.Fit,
            Key.D9 or Key.NumPad9 => ZoomCommand.Fill,
            Key.D1 or Key.NumPad1 => ZoomCommand.ActualSize,
            Key.OemPlus or Key.Add => ZoomCommand.ZoomIn,
            Key.OemMinus or Key.Subtract => ZoomCommand.ZoomOut,
            _ => null,
        };
        if (zoom is { } command)
        {
            Canvas.Zoom(command);
        }
        else if (plain && e.Key == Key.Left)
        {
            Page(-1);
        }
        else if (plain && e.Key == Key.Right)
        {
            Page(1);
        }
        else if (plain && e.Key == Key.Escape)
        {
            CloseRequested?.Invoke(this, EventArgs.Empty);
        }
        else
        {
            return;
        }
        e.Handled = true;
    }

    // MARK: HUD

    private void OnPointerMoved(object? sender, PointerEventArgs e)
    {
        var point = e.GetPosition(this);
        // Layout changes can report the pointer again without movement; only real movement is activity.
        if (_lastPointer == point)
        {
            return;
        }
        _lastPointer = point;
        Cursor = null;
        ShowHud();
        _filmstrip.Pointer(point.Y >= Bounds.Height - JGMetrics.FilmstripHeight - JGMetrics.FilmstripRevealMargin);
    }

    /// <summary>Shows the HUD and the pointer and restarts the idle wait.</summary>
    private void ShowHud()
    {
        // The pointer too: a menu opened from here inherits the hidden cursor, and a right click after the controls
        // faded opened one with no pointer over it.
        Cursor = null;
        if (!_isHudVisible)
        {
            _isHudVisible = true;
            Hud.Opacity = 1;
            Hud.IsHitTestVisible = true;
        }
        _hudTimer.Stop();
        _hudTimer.Start();
    }

    private void HideHud()
    {
        _hudTimer.Stop();
        // The filmstrip stays while the pointer is on it; the text card while text is shown.
        if (_filmstrip.KeepsChrome || _isTextMode)
        {
            return;
        }
        // A menu is open (the photo's context menu): the controls and the pointer stay until it closes.
        if (Support.OpenPopups.Any)
        {
            _hudTimer.Start();
            return;
        }
        _isHudVisible = false;
        Hud.Opacity = 0;
        Hud.IsHitTestVisible = false;
        Cursor = new Cursor(StandardCursorType.None);
    }

    /// <summary>Shows the filmstrip and keeps it (developer snapshots).</summary>
    public void PinFilmstrip() => _filmstrip.Pin();

    // MARK: Text on the photo (W-128)

    private bool _isTextMode;
    private string? _textPath;
    private int _textReading;

    /// <summary>
    /// Text mode: the text button lit, the words over the photo to select and copy, the card at the top right, the HUD
    /// kept. It stays on from photo to photo until it is turned off or the viewer closes.
    /// </summary>
    private void SetTextMode(bool on)
    {
        if (on == _isTextMode)
        {
            return;
        }
        _isTextMode = on;
        TextButton.Classes.Set("on", on);
        _textBar.View.IsVisible = on;
        _textPath = null;
        _textReading++;
        Canvas.Text = null;
        if (on)
        {
            ShowHud();
            ReadText(again: true);
        }
        else
        {
            _hudTimer.Stop();
            _hudTimer.Start();
        }
    }

    /// <summary>Reads the photo shown, unless it is the one read last (<paramref name="again"/>: in any case).</summary>
    private async void ReadText(bool again = false)
    {
        var path = _model is { Failed: false, Current: { } asset } ? asset.Path : null;
        if (!again && string.Equals(path, _textPath, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }
        _textPath = path;
        var reading = ++_textReading;
        Canvas.Text = null;
        _textBar.ShowReading();
        Core.TextRecognition.RecognizedText? text = null;
        var readable = false;
        if (path is not null)
        {
            try
            {
                text = await PhotoText.ReadAsync(path);
                readable = true;
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
            {
            }
        }
        if (reading != _textReading)
        {
            return;
        }
        if (text is { Lines.Count: > 0 })
        {
            var selection = new Core.TextRecognition.TextSelection(text);
            Canvas.Text = selection;
            _textBar.ShowText(selection);
            return;
        }
        var why = readable ? await PhotoText.NothingAsync(text, brief: false) : L.T("Can't read this photo");
        if (reading == _textReading)
        {
            _textBar.ShowNothing(why);
        }
    }

    /// <summary>The selection, or all the text when nothing is selected, onto the clipboard.</summary>
    private async Task CopyTextAsync()
    {
        if (Canvas.Text is not { } text || TopLevel.GetTopLevel(this)?.Clipboard is not { } clipboard)
        {
            return;
        }
        await clipboard.SetTextAsync(text.HasSelection ? text.SelectedText() : text.Text.Text);
        _textBar.ShowCopied();
    }

    /// <summary>Ctrl+C copies, Ctrl+A selects all, Esc clears the selection, then leaves text mode (true when taken).</summary>
    private bool TextKey(KeyEventArgs e)
    {
        var control = e.KeyModifiers == KeyModifiers.Control;
        if (control && e.Key == Key.C && Canvas.Text is not null)
        {
            _ = CopyTextAsync();
            return true;
        }
        if (control && e.Key == Key.A && Canvas.Text is { } all)
        {
            all.SelectAll();
            return true;
        }
        if (e.KeyModifiers == KeyModifiers.None && e.Key == Key.Escape)
        {
            if (Canvas.Text is { HasSelection: true } selected)
            {
                selected.Clear();
            }
            else
            {
                SetTextMode(false);
            }
            return true;
        }
        return false;
    }
}
