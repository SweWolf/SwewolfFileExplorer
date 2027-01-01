using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.VisualBasic.FileIO;
using SwewolfFileExplorer.Helpers;

namespace SwewolfFileExplorer.Views;

/// <summary>
/// The picture viewer: opens full screen on a black background, shows one picture of the list at a time.
/// Left/Right (and the wheel, click, Space, Enter, Backspace ...) go to the next or previous picture, Ctrl + wheel
/// or numpad +/- zoom, dragging pans a zoomed picture, F11 switches between full screen and a maximized window.
/// Rotating is for viewing only: no file is ever written.
/// </summary>
public partial class PictureViewerWindow : Window
{
    private readonly List<string> _files;
    private int _index;

    /// <summary>Raised when another picture is shown, so the Explorer can select it in its list.</summary>
    public event Action<string>? PictureChanged;

    /// <summary>The path of the picture shown now.</summary>
    public string CurrentPath => _files.Count > 0 ? _files[_index] : "";

    /// <summary>True if a picture was moved to the Recycle Bin from the viewer: the Explorer must read its folder again.</summary>
    public bool AnyDeleted { get; private set; }

    // "Close" in the right-click menu means "go on to the Explorer"; Esc, X, Alt+F4 and the window's own close button end the program
    // when the program was started with a picture (as TeraTool did). Only the program that started with a picture cares.
    private bool _closeToExplorer;
    public bool ExitApplication => !_closeToExplorer;

    // What is on show, and how.
    private LoadedPicture? _picture;
    private int _loadVersion;                // a picture loads in the background: only the last one asked for is shown
    private double _zoom = 1;                // on top of the size that fits the window
    private bool _normalSize;                // "Normal size": fit the window, but never enlarge past 100 %
    private int _quarterTurns;               // rotation clockwise; a JPEG or PNG on the disk can be saved (SaveRotation)
    private double _offsetX, _offsetY;       // panning, in device-independent pixels

    private GifAnimator? _animator;
    private readonly DispatcherTimer _animationTimer = new();

    private bool _fullscreen = true;

    /// <summary>Set before the window is shown: it opens maximized with its title bar instead of full screen (the picker window uses this).</summary>
    public bool StartInWindow { get; set; }

    /// <summary>Start in "Normal Size" (fit the window, never enlarge past 100 %), so a small picture looks small. The numpad * and / still switch.</summary>
    public bool StartNormalSize { get; set; }

    // ── Slide show ─────────────────────────────────────────────────────────
    // Set by the Explorer's Play bar: the next picture comes by itself every N seconds. The Pause key (and P, while a slide show runs) pauses
    // and resumes it; Left / Right and the other keys still work and start the count again. At the end of the list: what the Play bar says.
    /// <summary>How the slide show runs; null = an ordinary viewer (the pictures change when the user asks).</summary>
    public SlideshowOptions? Slideshow { get; set; }

    /// <summary>True if the slide show ran to the end of the list and closed by itself (end action Close), as opposed to the user closing it.</summary>
    public bool ReachedEnd { get; private set; }

    private readonly DispatcherTimer _slideTimer = new();
    private bool _playing;   // a slide show is on (it may be paused)
    private bool _paused;
    private bool _closed;    // the window is closing or closed: nothing may be started again (a timer that ticked after the end-of-list question closed it crashed)

    private readonly DispatcherTimer _cursorTimer = new() { Interval = IdlePointerTime };   // windowed: the pointer hides after this long without moving
    private readonly DispatcherTimer _overlayTimer = new() { Interval = TimeSpan.FromMilliseconds(1500) };
    private readonly DispatcherTimer _clickTimer = new();   // a click waits to see if it becomes a double click
    private int _pendingClickDirection;
    private int _pendingClickTimestamp;   // when the click was made (input time), see UserNavigate

    // Mouse state for dragging and clicking.
    private Point _pressPoint;
    private Point _pressOffset;
    private int _pressClickCount;
    private bool _dragged;
    private bool _pressed;   // the button went down in the viewer: a release that did not is not a click (see Viewport_MouseLeftButtonUp)

    public PictureViewerWindow(IEnumerable<string> files, string current)
    {
        InitializeComponent();

        _files = files.ToList();
        _index = Math.Max(0, _files.FindIndex(f => string.Equals(f, current, StringComparison.OrdinalIgnoreCase)));

        _slideTimer.Tick     += (_, _) => { _slideTimer.Stop(); Navigate(+1); };
        _animationTimer.Tick += (_, _) => ShowNextAnimationFrame();
        _cursorTimer.Tick    += (_, _) => HideCursor();
        _overlayTimer.Tick   += (_, _) => { _overlayTimer.Stop(); Overlay.Visibility = Visibility.Collapsed; };
        _clickTimer.Interval  = TimeSpan.FromMilliseconds(GetDoubleClickTime());
        PreviewTouchDown     += (_, _) => _lastTouchTick = Environment.TickCount64;
        PreviewStylusDown    += (_, _) => _lastTouchTick = Environment.TickCount64;
        _clickTimer.Tick     += (_, _) =>
        {
            _clickTimer.Stop();
            UserNavigate(_pendingClickDirection, _pendingClickTimestamp);
        };
    }

    private void Window_Loaded(object sender, RoutedEventArgs e)
    {
        // No screensaver or sleeping screen while looking at pictures.
        SetThreadExecutionState(ES_CONTINUOUS | ES_DISPLAY_REQUIRED);
        ShowCursor();
        if (StartInWindow && _fullscreen) ToggleFullscreen();
        if (StartNormalSize) _normalSize = true;
        if (Slideshow != null) _playing = true;
        InitInfo();
        ShowCurrent(Slideshow != null ? $"Slide show, {Slideshow.Seconds} s per picture. The Pause key pauses." : null);
        if (StartWithNewest) { NewestMenuItem.IsChecked = true; SetNewest(true); }
        Focus();
    }

    private void Window_Closing(object? sender, System.ComponentModel.CancelEventArgs e)
    {
        SetThreadExecutionState(ES_CONTINUOUS);
        FinishRating();
        _closed = true;   // a turn that was not saved stays unsaved (the same as No)
        StopNewestWatch();
        StopNextFolderSearch();
        _slideTimer.Stop();
        _animationTimer.Stop();
        _cursorTimer.Stop();
        _overlayTimer.Stop();
        _clickTimer.Stop();
    }

    /// <summary>The next picture comes after the time per picture, counted from when this one is on screen (not while paused or while the end-of-list question is open).</summary>
    private void RestartSlideTimer()
    {
        _slideTimer.Stop();
        if (_closed || !_playing || _paused || _askingAtEnd || Slideshow == null) return;
        _slideTimer.Interval = TimeSpan.FromSeconds(Math.Max(1, Slideshow.Seconds));
        _slideTimer.Start();
    }

    private void TogglePause()
    {
        if (!_playing)
        {
            // Not in a slide show: P and Pause switch "Show newest picture automatically" on and off instead.
            NewestMenuItem.IsChecked = !NewestMenuItem.IsChecked;
            SetNewest(NewestMenuItem.IsChecked);
            return;
        }
        _paused = !_paused;
        ShowOverlay(_paused ? "Paused" : "Playing");
        RestartSlideTimer();
    }

    // ── Showing a picture ────────────────────────────────────────────────────

    private async void ShowCurrent(string? message = null)
    {
        int version = ++_loadVersion;
        _loading = true;
        bool announceLast = _announceLast;
        _announceLast = false;
        HideRotateSavePanel(restartSlideShow: false);   // going on to another picture counts as "No" (the slide show restarts below)
        string path = CurrentPath;
        PictureChanged?.Invoke(path);
        WatchFolderOfCurrent();
        UpdateHostUrl();
        UpdateInfo();

        if (_index == _files.Count - 1) StartNextFolderSearch();   // the end is here: look ahead while the user looks at the picture

        // Transition (Settings > Picture viewer): fade through black. Not after a touch swipe (it has its own slide), not for the very first
        // picture, and only in a slide show when that is chosen.
        var settings = AppSettingsStore.Current;
        double seconds = Math.Clamp(settings.ViewerTransitionSeconds, 0.1, 2);
        double halfSeconds = seconds / 2;
        int direction = _navDirection;   // +1 = forward (the new picture comes in from the right in a slide)
        _navDirection = 1;
        if (_fxRunning) EndEffects();   // a key pressed in the middle of an effect: it ends at once
        int mode = settings.ViewerTransition;
        if (mode == TransitionRandom) mode = Random.Shared.Next(1, TransitionRandom);
        bool effect = mode > 0 && _slideIn == 0 && Picture.Source != null && !_closed
                      && (_playing || !settings.ViewerTransitionSlideshowOnly);
        bool fade = effect && mode == 1;   // fade through black: out, then in
        bool overlap = effect && mode >= 2; // the others: the old picture goes while the new one comes

        // Off the UI thread: a big photo takes a moment to decode, and a quick key press must not wait for it.
        var loadTask = Task.Run(() => PictureLoader.Load(path));
        if (fade)
        {
            // The old picture fades out while the new one is read; the swap waits for both.
            Picture.BeginAnimation(UIElement.OpacityProperty, new System.Windows.Media.Animation.DoubleAnimation(0, TimeSpan.FromSeconds(halfSeconds)));
            await Task.WhenAll(loadTask, Task.Delay(TimeSpan.FromSeconds(halfSeconds)));
        }
        var loaded = await loadTask;
        if (version != _loadVersion) return;   // another picture was asked for meanwhile

        overlap &= loaded != null;
        if (overlap) StartGhost(mode, direction, seconds);   // the old picture, still as it is on screen, before it is replaced

        _animationTimer.Stop();
        _animator = null;
        _picture  = loaded;

        _zoom = 1;
        _quarterTurns = 0;
        _offsetX = _offsetY = 0;

        // After a swipe the new picture starts outside the window on the side the old one left from, and slides in (see UpdateTransform).
        double slideFrom = _slideIn;
        _slideIn = 0;
        _slide.BeginAnimation(TranslateTransform.XProperty, null);
        _slide.X = slideFrom;

        // "End of file list" belongs to the last picture only: going back (or on) takes it away at once instead of letting the timer run out.
        if (Overlay.Visibility == Visibility.Visible && OverlayText.Text == EndOfListText)
        {
            _overlayTimer.Stop();
            Overlay.Visibility = Visibility.Collapsed;
        }

        if (loaded == null)
        {
            Picture.Source = null;
            // A JPEG XL picture with nothing to read it: say what is needed, not just that it failed.
            ShowOverlay(JxlSupport.IsJxl(path) && JxlSupport.FindMagick() == null
                ? $"Cannot show {Path.GetFileName(path)}: {JxlSupport.MissingHint}"
                : ThumbnailLoader.MissingCodecHint(path) is { } codecHint
                    ? $"Cannot show {Path.GetFileName(path)}: this file {codecHint}"
                    : $"Cannot show {Path.GetFileName(path)}");
        }
        else
        {
            Picture.Width  = loaded.Width;    // one pixel of the picture is one unit here; the scale does the rest
            Picture.Height = loaded.Height;

            if (loaded.Frames != null)
            {
                _animator = new GifAnimator(loaded.Frames, loaded.Width, loaded.Height);
                ShowNextAnimationFrame();
            }
            else
            {
                Picture.Source = loaded.Image;
            }

            if (message != null) ShowOverlay(message);
            else ShowCurrentRating();
            if (announceLast) ShowOverlay(EndOfListText, atTop: true, seconds: 2);
        }

        UpdateTransform();
        if (fade)
        {
            // The new picture comes up from black, from wherever the opacity was (a quick next key may have interrupted a fade).
            Picture.BeginAnimation(UIElement.OpacityProperty, new System.Windows.Media.Animation.DoubleAnimation(0, 1, TimeSpan.FromSeconds(halfSeconds)));
        }
        else if (overlap)
        {
            StartNewPictureEffect(mode, direction, seconds);
        }
        else
        {
            Picture.BeginAnimation(UIElement.OpacityProperty, null);
            Picture.Opacity = 1;
        }
        if (slideFrom != 0)
            _slide.BeginAnimation(TranslateTransform.XProperty, new System.Windows.Media.Animation.DoubleAnimation(slideFrom, 0, TimeSpan.FromMilliseconds(170))
            {
                EasingFunction = new System.Windows.Media.Animation.CubicEase { EasingMode = System.Windows.Media.Animation.EasingMode.EaseOut }
            });
        RestartSlideTimer();   // also after a picture that could not be shown: the slide show goes on to the next one

        // The picture counts as shown when the window has drawn it (a big one takes a moment): keys pressed before that are dropped.
        _ = Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.ContextIdle, () =>
        {
            if (version != _loadVersion) return;   // another picture was asked for meanwhile; that one ends the wait
            _shownAtTick = Environment.TickCount;
            _loading = false;
        });
    }

    // ── Transitions between pictures (Settings > Picture viewer) ─────────────
    // 1 fade through black (in ShowCurrent), 2 crossfade, 3 slide, 4 slide with fade, 5 zoom, 6 random. A touch swipe has its own slide
    // (_slideIn) and never gets one of these.

    private const int TransitionRandom = 6;
    private readonly ScaleTransform _fx = new(1, 1);   // zoom transition
    private int _navDirection = 1;                      // set by Navigate: +1 forward, -1 back
    private bool _fxRunning;
    private int _fxToken;

    private static System.Windows.Media.Animation.DoubleAnimation Ease(double from, double to, double seconds) =>
        new(from, to, TimeSpan.FromSeconds(seconds))
        { EasingFunction = new System.Windows.Media.Animation.CubicEase { EasingMode = System.Windows.Media.Animation.EasingMode.EaseInOut } };

    /// <summary>Puts the old picture into the Ghost image, exactly as it is on screen, and lets it go away.</summary>
    private void StartGhost(int mode, int direction, double seconds)
    {
        _fxRunning = true;
        int token = ++_fxToken;
        double w = Viewport.ActualWidth, h = Viewport.ActualHeight;
        _fx.CenterX = w / 2; _fx.CenterY = h / 2;

        Ghost.Source = Picture.Source;
        Ghost.Width  = _picture!.Width;
        Ghost.Height = _picture.Height;
        Ghost.Opacity = 1;
        var group = (TransformGroup)Picture.RenderTransform.CloneCurrentValue();   // its own copy: _slide and _fx are the new picture's
        Ghost.RenderTransform = group;
        var slide = (TranslateTransform)group.Children[^2];
        var fx    = (ScaleTransform)group.Children[^1];
        var time  = TimeSpan.FromSeconds(seconds);

        if (mode == 2)   // crossfade: the old picture stays solid for the first half so there is no dip, then fades
        {
            var keys = new System.Windows.Media.Animation.DoubleAnimationUsingKeyFrames { Duration = time };
            keys.KeyFrames.Add(new System.Windows.Media.Animation.LinearDoubleKeyFrame(1, TimeSpan.FromSeconds(seconds * 0.5)));
            keys.KeyFrames.Add(new System.Windows.Media.Animation.LinearDoubleKeyFrame(0, time));
            Ghost.BeginAnimation(UIElement.OpacityProperty, keys);
        }
        if (mode == 3 || mode == 4)
            slide.BeginAnimation(TranslateTransform.XProperty, Ease(0, -direction * w, seconds));
        if (mode == 4)
            Ghost.BeginAnimation(UIElement.OpacityProperty, Ease(1, 0, seconds));
        if (mode == 5)
        {
            fx.BeginAnimation(ScaleTransform.ScaleXProperty, Ease(1, 1.12, seconds));
            fx.BeginAnimation(ScaleTransform.ScaleYProperty, Ease(1, 1.12, seconds));
            Ghost.BeginAnimation(UIElement.OpacityProperty, Ease(1, 0, seconds));
        }

        // A timer, not an animation's Completed event: mode 3 animates no opacity, and the end is the same for all of them.
        var timer = new DispatcherTimer { Interval = time + TimeSpan.FromMilliseconds(60) };
        timer.Tick += (_, _) =>
        {
            timer.Stop();
            if (token == _fxToken) EndEffects();
        };
        timer.Start();
    }

    /// <summary>What the new picture does while the old one goes: fade in, come in from the side, or grow into place.</summary>
    private void StartNewPictureEffect(int mode, int direction, double seconds)
    {
        Picture.BeginAnimation(UIElement.OpacityProperty, null);
        Picture.Opacity = 1;
        if (mode == 2 || mode == 4 || mode == 5)
            Picture.BeginAnimation(UIElement.OpacityProperty, Ease(0, 1, seconds));
        if (mode == 3 || mode == 4)
            _slide.BeginAnimation(TranslateTransform.XProperty, Ease(direction * Viewport.ActualWidth, 0, seconds));
        if (mode == 5)
        {
            _fx.BeginAnimation(ScaleTransform.ScaleXProperty, Ease(0.9, 1, seconds));
            _fx.BeginAnimation(ScaleTransform.ScaleYProperty, Ease(0.9, 1, seconds));
        }
    }

    /// <summary>Takes the old picture away and puts everything of the new one back to normal.</summary>
    private void EndEffects()
    {
        _fxRunning = false;
        _fxToken++;
        Ghost.BeginAnimation(UIElement.OpacityProperty, null);
        Ghost.Source = null;
        Ghost.RenderTransform = null;
        Picture.BeginAnimation(UIElement.OpacityProperty, null);
        Picture.Opacity = 1;
        _slide.BeginAnimation(TranslateTransform.XProperty, null);
        _slide.X = 0;
        _fx.BeginAnimation(ScaleTransform.ScaleXProperty, null);
        _fx.BeginAnimation(ScaleTransform.ScaleYProperty, null);
        _fx.ScaleX = _fx.ScaleY = 1;
    }

    private void ShowNextAnimationFrame()
    {
        if (_animator == null) return;
        Picture.Source = _animator.Next(out int delay);
        _animationTimer.Interval = TimeSpan.FromMilliseconds(delay);
        _animationTimer.Start();
    }

    private const string EndOfListText = "End of file list";

    private void ShowOverlay(string text, bool atTop = false, double seconds = 1.5)
    {
        OverlayText.Text = text;
        Overlay.VerticalAlignment = atTop ? VerticalAlignment.Top : VerticalAlignment.Center;
        Overlay.Margin = atTop ? new Thickness(0) : new Thickness(0);
        _overlayTimer.Interval = TimeSpan.FromSeconds(seconds);
        Overlay.Visibility = Visibility.Visible;
        _overlayTimer.Stop();
        _overlayTimer.Start();
    }

    // ── Size, zoom, panning ──────────────────────────────────────────────────

    private double DpiScale => VisualTreeHelper.GetDpi(this).DpiScaleX;

    /// <summary>The size of the picture on screen as the window is turned, in pixels of the picture.</summary>
    private (double Width, double Height) TurnedSize =>
        _picture == null ? (0, 0)
        : _quarterTurns % 2 == 0 ? (_picture.Width, _picture.Height)
        : (_picture.Height, _picture.Width);

    /// <summary>Screen pixels per picture pixel when the picture fits the window (and zoom is 1).</summary>
    private double FitScale()
    {
        var (w, h) = TurnedSize;
        if (w <= 0 || h <= 0) return 1;

        double dpi  = DpiScale;
        double fit  = Math.Min(Viewport.ActualWidth * dpi / w, Viewport.ActualHeight * dpi / h);
        return _normalSize && fit > 1 ? 1 : fit;
    }

    /// <summary>Screen pixels per picture pixel now: 1 shows the picture at its real size.</summary>
    private double CurrentScale => FitScale() * _zoom;

    private void UpdateTransform()
    {
        if (_picture == null) return;

        double dips = CurrentScale / DpiScale;   // units of this window per pixel of the picture
        var (w, h) = TurnedSize;

        // A picture bigger than the window can be moved until its edge meets the window's; a smaller one stays in the middle.
        double maxX = Math.Max(0, (w * dips - Viewport.ActualWidth) / 2);
        double maxY = Math.Max(0, (h * dips - Viewport.ActualHeight) / 2);
        _offsetX = Math.Clamp(_offsetX, -maxX, maxX);
        _offsetY = Math.Clamp(_offsetY, -maxY, maxY);

        // The picture sits at the top left of its Canvas, at its real size: put its middle on the origin, turn it,
        // scale it, then move the middle to the middle of the window (plus the panning).
        var transform = new TransformGroup();
        transform.Children.Add(new TranslateTransform(-_picture.Width / 2.0, -_picture.Height / 2.0));
        transform.Children.Add(new RotateTransform(_quarterTurns * 90));
        transform.Children.Add(new ScaleTransform(dips, dips));
        transform.Children.Add(new TranslateTransform(Viewport.ActualWidth / 2 + _offsetX,
                                                      Viewport.ActualHeight / 2 + _offsetY));
        transform.Children.Add(_slide);   // the sideways move of a swipe (and of the slide transitions)
        transform.Children.Add(_fx);      // the grow / shrink of the zoom transition
        Picture.RenderTransform = transform;

        UpdateTitle();
    }

    private bool CanPan
    {
        get
        {
            var (w, h) = TurnedSize;
            double dips = CurrentScale / DpiScale;
            return w * dips > Viewport.ActualWidth + 0.5 || h * dips > Viewport.ActualHeight + 0.5;
        }
    }

    /// <summary>The title is not visible in full screen, but shows in the taskbar and when the window is not full screen.</summary>
    private void UpdateTitle()
    {
        if (_picture == null) { Title = "Picture viewer"; return; }

        string size = $"{_picture.Width}x{_picture.Height} pixels";
        long percent = (long)Math.Round(CurrentScale * 100);
        if (percent != 100) size += $" - Scaled {percent}%";
        Title = $"{CurrentPath} ({size})";
    }

    /// <summary>Zooms in or out; the point under <paramref name="anchor"/> (the mouse) stays where it is.</summary>
    private void ZoomBy(double factor, Point? anchor = null)
    {
        if (_picture == null) return;

        double zoom = Math.Clamp(_zoom * factor, 0.1, 50);
        if (Math.Abs(zoom - 1) < 0.001) zoom = 1;
        double k = zoom / _zoom;

        var center = new Point(Viewport.ActualWidth / 2, Viewport.ActualHeight / 2);
        var point  = anchor ?? center;
        _offsetX = (point.X - center.X) * (1 - k) + k * _offsetX;
        _offsetY = (point.Y - center.Y) * (1 - k) + k * _offsetY;

        _zoom = zoom;
        UpdateTransform();
    }

    private void ResetView(bool normalSize)
    {
        _normalSize = normalSize;
        _zoom = 1;
        _offsetX = _offsetY = 0;
        UpdateTransform();
    }

    private void Rotate(int quarterTurns)
    {
        if (_picture == null) return;
        _quarterTurns = (_quarterTurns + quarterTurns + 4) % 4;   // the file is only touched if the user says Yes to the question
        _zoom = 1;
        _offsetX = _offsetY = 0;
        UpdateTransform();
        UpdateRotateSavePanel();   // a JPEG or PNG on the disk: "Do you want to save the turned picture?"
    }

    private void Viewport_SizeChanged(object sender, SizeChangedEventArgs e) => UpdateTransform();

    // ── Moving through the list ──────────────────────────────────────────────

    /// <summary>
    /// Going to the next / previous picture because the user asked (key, wheel, click). While a picture is still being loaded and
    /// put on screen, and for input made before it was shown, nothing happens: on a slow computer the user would otherwise press
    /// again and again, think nothing happens, and then fly through all the pictures that were queued. <paramref name="timestamp"/>
    /// is the input event's own time (<see cref="InputEventArgs.Timestamp"/>, the system's tick count).
    /// </summary>
    private void UserNavigate(int direction, int timestamp)
    {
        if (_loading || unchecked(timestamp - _shownAtTick) < 0) return;
        Navigate(direction);
    }

    private bool _announceLast;   // the picture about to be shown is the last one, reached by going forward
    private bool _loading;     // a picture is being read, or has been read and is not on screen yet
    private int _shownAtTick;  // Environment.TickCount of the moment the last picture was on screen

    private void Navigate(int direction)
    {
        if (_files.Count == 0) return;

        int next = _index + direction;
        if (next < 0)
        {
            ShowOverlay("This is the first item in the list");   // stays on the picture; no wrapping around
            return;
        }
        // Another program may have added pictures to the folder while this window was open: look again before calling this the end.
        if (next >= _files.Count && TryRefreshList()) next = _index + direction;

        if (next >= _files.Count)
        {
            if (_playing) EndOfSlideshow();
            else AskAtEndOfList();
            return;
        }

        _index = next;
        _navDirection = direction >= 0 ? 1 : -1;
        // Arriving at the last picture (not trying to go past it) says so for a moment.
        _announceLast = direction > 0 && _index == _files.Count - 1 && _files.Count > 1;
        ShowCurrent();
    }

    /// <summary>
    /// The pictures of a folder as they are on the disk now (in the order the Explorer's list shows them), or null when that cannot be
    /// told. Set by the Explorer. Used at the end of the list, so pictures that another program made meanwhile are found.
    /// </summary>
    public Func<string, string, List<string>?>? RefreshPictures { get; set; }

    /// <summary>
    /// Reads the folder of the picture on show again. If the list is different the viewer goes on with the new one (staying on the same
    /// picture) and this returns true. Not for a playlist, a picture inside an archive, or when the picture on show is not found in
    /// the new list (it was moved or deleted outside): the list then stays as it was.
    /// </summary>
    private bool TryRefreshList()
    {
        if (RefreshPictures == null || IsPlaylist || KeepList || _files.Count == 0) return false;

        string current = CurrentPath;
        if (!File.Exists(current)) return false;   // inside an archive: nothing changes there while it is open

        List<string>? fresh;
        try { fresh = RefreshPictures(Path.GetDirectoryName(current) ?? "", current); }
        catch { return false; }
        if (fresh == null || fresh.Count == 0) return false;

        int index = fresh.FindIndex(f => string.Equals(f, current, StringComparison.OrdinalIgnoreCase));
        if (index < 0) return false;
        if (fresh.SequenceEqual(_files, StringComparer.OrdinalIgnoreCase)) return false;

        _files.Clear();
        _files.AddRange(fresh);
        _index = index;
        return true;
    }

    // ── The end of the list: the next folder ─────────────────────────────────

    /// <summary>
    /// Finds the next folder with pictures (on a background thread; see <see cref="NextFolderFinder"/>). Set by the Explorer.
    /// Arguments: the folder shown now, and a token that is canceled when the viewer closes or moves to another folder.
    /// </summary>
    public Func<string, CancellationToken, string?>? FindNextFolder { get; set; }

    /// <summary>
    /// Makes the Explorer go to a folder and returns its pictures in the order its list shows them
    /// (null if it cannot be opened). Set by the Explorer.
    /// </summary>
    public Func<string, List<string>?>? OpenFolder { get; set; }

    private CancellationTokenSource? _nextFolderCts;
    private Task<string?>? _nextFolderTask;
    private string? _nextFolderFor;      // the folder the search was started for
    private bool _askingAtEnd;

    private const string NoNextFolderText = "There is no next folder.";

    /// <summary>
    /// Starts looking for the next folder as soon as the last picture is on show, so the answer is ready (or nearly)
    /// when the user goes on. One search per folder.
    /// </summary>
    private void StartNextFolderSearch()
    {
        if (FindNextFolder == null || OpenFolder == null || _files.Count == 0) return;

        string folder = Path.GetDirectoryName(CurrentPath) ?? "";
        if (folder.Length == 0 || (_nextFolderTask != null && string.Equals(_nextFolderFor, folder, StringComparison.OrdinalIgnoreCase)))
            return;

        _nextFolderCts?.Cancel();
        var cts = _nextFolderCts = new CancellationTokenSource();
        var find = FindNextFolder;
        _nextFolderFor  = folder;
        _nextFolderTask = Task.Run(() => find(folder, cts.Token), cts.Token);
    }

    private void StopNextFolderSearch()
    {
        _nextFolderCts?.Cancel();
        _nextFolderCts  = null;
        _nextFolderTask = null;
        _nextFolderFor  = null;
    }

    /// <summary>
    /// Past the last picture: a choice, as TeraTool had. Go to the next folder, start again from the first picture, or close.
    /// With no one touching the mouse or keyboard, the next folder is chosen after ten seconds.
    /// </summary>
    /// <summary>The pictures are those of an M3U playlist: there is no folder after it, so the end of the list only offers Start from Beginning or Close.</summary>
    public bool IsPlaylist { get; set; }

    /// <summary>The pictures are a run of a list the Play bar plays (random order, several folders): at its end the viewer does not look at the folder again and take its pictures instead.</summary>
    public bool KeepList { get; set; }

    private void AskAtEndOfList(int defaultIndex = 0, int countdownSeconds = 10)
    {
        if (_askingAtEnd || _closed) return;
        _askingAtEnd = true;
        _slideTimer.Stop();   // no picture changes while the question is open

        try
        {
            if (IsPlaylist)
            {
                var ask = new ChoiceDialog("This is the last picture in the playlist.", new[] { "Start from beginning", "Close" },
                                           defaultIndex: defaultIndex == (int)EndOfListAction.StartOver ? 0 : 1, cancelIndex: 1)
                {
                    Owner = this,
                    CountdownSeconds = countdownSeconds,
                };
                ShowCursor();
                ask.ShowDialog();
                if (ask.Result == 0)
                {
                    _index = 0;
                    ShowCurrent("Start of file list");
                }
                else
                {
                    ReachedEnd = true;
                    Close();
                }
                return;
            }

            StartNextFolderSearch();
            var search = _nextFolderTask;   // null if the Explorer gave no way to look

            const string Intro = "This is the last picture in this folder.";
            string textFor(string? found) => found == null
                ? $"{Intro}\n\n{NoNextFolderText}"
                : $"{Intro}\n\nNext folder:\n{found}";

            bool done = search == null || search.IsCompleted;
            string? found = search != null && search.IsCompletedSuccessfully ? search.Result : null;

            var dialog = new ChoiceDialog(
                done ? textFor(found) : $"{Intro}\n\nLooking for the next folder...",
                new[] { "Go to next folder", "Start from beginning", "Close" },
                defaultIndex: defaultIndex, cancelIndex: 2)
            {
                Owner = this,
                CountdownSeconds = countdownSeconds,
            };
            dialog.SetButtonEnabled(0, done && found != null);

            // The search may finish while the dialog is open: then the text and the button follow.
            if (!done)
            {
                _ = search!.ContinueWith(t =>
                {
                    string? result = t.IsCompletedSuccessfully ? t.Result : null;
                    dialog.Dispatcher.BeginInvoke(() =>
                    {
                        dialog.SetMessage(textFor(result));
                        dialog.SetButtonEnabled(0, result != null);
                    });
                }, TaskScheduler.Default);
            }

            ShowCursor();
            dialog.ShowDialog();

            switch (dialog.Result)
            {
                case 0:
                    var target = search != null && search.IsCompletedSuccessfully ? search.Result : null;
                    if (target != null) GoToFolder(target);
                    break;

                case 1:
                    _index = 0;
                    ShowCurrent("Start of file list");
                    break;

                default:
                    Close();
                    break;
            }
        }
        finally
        {
            _askingAtEnd = false;
            RestartSlideTimer();   // a slide show goes on after the answer (a new picture restarts it too)
        }
    }

    /// <summary>
    /// A slide show reached the end of the list. With "Ask First" the question comes (its countdown takes the chosen action by itself); without it
    /// the chosen action is taken at once: the next folder (if there is none, the question explains), start over, or close.
    /// </summary>
    private async void EndOfSlideshow()
    {
        var options = Slideshow;
        if (_closed) return;
        if (options == null) { AskAtEndOfList(); return; }

        if (options.AskFirst)
        {
            AskAtEndOfList((int)options.End, options.TimeoutSeconds);
            return;
        }

        _slideTimer.Stop();
        switch (options.End)
        {
            case EndOfListAction.StartOver:
                _index = 0;
                ShowCurrent("Start of file list");
                break;

            case EndOfListAction.Close:
                ReachedEnd = true;   // the playlist of the Play bar goes on after a run of pictures
                Close();
                break;

            default:
                if (IsPlaylist)   // nothing after a playlist: stop
                {
                    ReachedEnd = true;
                    Close();
                    break;
                }
                StartNextFolderSearch();
                var search = _nextFolderTask;
                string? target = null;
                try { if (search != null) target = await search; } catch { /* no next folder */ }
                if (_closed) return;   // closed while looking
                if (target != null) GoToFolder(target);
                else AskAtEndOfList(0, 0);   // nowhere to go: the question says so (no countdown)
                break;
        }
    }

    private void GoToFolder(string folder)
    {
        var pictures = OpenFolder?.Invoke(folder);
        if (pictures == null || pictures.Count == 0)
        {
            ShowOverlay("Cannot open the next folder");
            return;
        }

        StopNextFolderSearch();
        _files.Clear();
        _files.AddRange(pictures);
        _index = 0;
        ShowCurrent(Path.GetFileName(folder.TrimEnd('\\', '/')));
    }

    private void GoTo(int index)
    {
        if (index == _index || index < 0 || index >= _files.Count) return;
        _index = index;
        ShowCurrent();
    }

    private bool _deleteAsking;

    private async void DeleteCurrent()
    {
        if (_deleteAsking) return;
        if (_files.Count == 0) return;
        string path = CurrentPath;

        // A picture in an archive cannot be deleted: archives are read-only here.
        if (!File.Exists(path))
        {
            ShowOverlay("Cannot delete from an archive");
            return;
        }

        ShowCursor();
        // The same question and the same "don't ask again" as in the list (DeleteConfirm).
        bool go;
        _deleteAsking = true;
        try { go = await DeleteConfirm.AskAsync(this, new[] { (path, Path.GetFileName(path), false) }, permanent: false); }
        finally { _deleteAsking = false; }
        if (!go || _closed || _files.Count == 0 || CurrentPath != path) return;

        // For the Undo button of the Explorer (Helpers/FileUndo.cs): found out before the file goes, started-at for the Recycle Bin lookup.
        long size = 0;
        try { size = new FileInfo(path).Length; } catch { }
        bool canBeRestored = FileReplace.WhyNotRecycled(path, size) == null;
        var deleteStartedUtc = DateTime.UtcNow;

        try
        {
            FileSystem.DeleteFile(path, UIOption.OnlyErrorDialogs, RecycleOption.SendToRecycleBin);
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, $"Cannot delete '{Path.GetFileName(path)}': {ex.Message}",
                AppInfo.Name, MessageBoxButton.OK, MessageBoxImage.Error);
            return;
        }

        // This delete is the step the Explorer's Undo takes back when the viewer is closed (never an older step).
        if (!File.Exists(path)) FileUndo.Set(canBeRestored ? new DeleteUndo(new List<string> { path }, deleteStartedUtc) : null);

        AnyDeleted = true;
        LibraryService.Forget(new[] { path });   // its read mark and rating go with it
        _files.RemoveAt(_index);
        if (_files.Count == 0)
        {
            Close();
            return;
        }

        if (_index >= _files.Count) _index = _files.Count - 1;
        ShowCurrent();
    }

    // ── Full screen ──────────────────────────────────────────────────────────

    private void ToggleFullscreen()
    {
        _fullscreen = !_fullscreen;

        // Both are maximized: full screen covers the whole screen without a frame; the other keeps the title bar
        // and the taskbar. Going through Normal first makes the window lay itself out again for the new style.
        WindowState = WindowState.Normal;
        if (_fullscreen)
        {
            WindowStyle = WindowStyle.None;
            ResizeMode  = ResizeMode.NoResize;
            WindowState = WindowState.Maximized;
            ShowCursor();
        }
        else
        {
            WindowStyle = WindowStyle.SingleBorderWindow;
            ResizeMode  = ResizeMode.CanResize;
            WindowState = WindowState.Maximized;
            RevealCursor();
        }
    }

    // The mouse pointer over the picture:
    //  * Full screen: never visible, except while the right-click menu or the save question is open (moving the mouse does not show it).
    //  * Windowed: visible, and hidden after IdlePointerTime without moving (2026-11-10, asked by the user: 3 seconds, as video players do); the next move
    //    shows it again. Over the title bar and the frame it is always visible (those are Windows' own, not the picture's).
    private static readonly TimeSpan IdlePointerTime = TimeSpan.FromSeconds(3);
    private bool _pointerIdle;   // windowed: the pointer has been still for IdlePointerTime and is hidden

    private void ShowCursor()
    {
        bool needed = Viewport.ContextMenu.IsOpen || RotateSavePanel.Visibility == Visibility.Visible;   // the mouse is in use
        if (needed || _fullscreen) _pointerIdle = false;
        if (_fullscreen) _cursorTimer.Stop();
        Cursor = _fullscreen ? (needed ? null : Cursors.None) : (_pointerIdle ? Cursors.None : null);
    }

    /// <summary>The mouse moved (or a menu closed): in a window the pointer shows again and the count to hide it starts over.</summary>
    private void RevealCursor()
    {
        _pointerIdle = false;
        ShowCursor();
        if (_fullscreen || _closed) return;
        _cursorTimer.Stop();
        _cursorTimer.Start();
    }

    /// <summary>The pointer has been still for IdlePointerTime (windowed only; the timer is stopped in full screen).</summary>
    private void HideCursor()
    {
        _cursorTimer.Stop();
        if (_fullscreen || _closed || Viewport.ContextMenu.IsOpen || RotateSavePanel.Visibility == Visibility.Visible) return;
        _pointerIdle = true;
        ShowCursor();
        try { Mouse.UpdateCursor(); } catch { }   // the mouse lies still: Windows would not ask the window for the pointer again by itself
    }

    // ── Keyboard ─────────────────────────────────────────────────────────────

    private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        bool plain = Keyboard.Modifiers == ModifierKeys.None;
        bool ctrl  = Keyboard.Modifiers == ModifierKeys.Control;

        // A button of the save question has the keyboard focus: Enter and Space press it, the arrow keys move between the buttons.
        if (RotateSavePanel.IsKeyboardFocusWithin && e.Key is Key.Return or Key.Space or Key.Left or Key.Right) return;

        // While the save question is up: Y = Yes, N = No, Esc = Cancel (and the viewer stays open), Enter = No (the default). The other keys,
        // Ctrl+K / Ctrl+L above all, work as usual, so the picture can be turned more.
        if (plain && HandleRotateSaveKey(e)) return;

        // Text selected in the information column: Ctrl+C copies that text (not the picture).
        if (ctrl && e.Key == Key.C && Keyboard.FocusedElement is System.Windows.Controls.TextBox { SelectionLength: > 0 }) return;

        if (HandleRatingKey(e)) return;

        // The viewer opens on Enter in the list: a key held down a moment too long repeats here and must not count.
        if (e.IsRepeat && e.Key is Key.Return or Key.Space)
        {
            e.Handled = true;
            return;
        }

        // Alt+Enter also toggles the information, as in Microsoft Photos (with Alt held the key arrives as Key.System, the real key is SystemKey).
        if (e.Key == Key.System && e.SystemKey == Key.Return && Keyboard.Modifiers == ModifierKeys.Alt && !e.IsRepeat)
        {
            SetInfo(!InfoOn);
            e.Handled = true;
            return;
        }

        switch (e.Key)
        {
            case Key.Right or Key.PageDown or Key.Space or Key.Return when plain:
            case Key.N when plain:
                UserNavigate(+1, e.Timestamp);
                break;

            case Key.Pause when plain:
            case Key.P when plain:   // a slide show: pause; otherwise: Show newest picture automatically on / off
                TogglePause();
                break;

            case Key.Left or Key.PageUp or Key.Back when plain:
                UserNavigate(-1, e.Timestamp);
                break;

            case Key.I when plain: SetInfo(!InfoOn); break;

            case Key.Home when plain || ctrl: GoTo(0); break;                  // Ctrl+Home / Ctrl+End as in the file list
            case Key.End when plain || ctrl:  GoTo(_files.Count - 1); break;

            case Key.Escape or Key.X when plain:
                // A message on the picture goes first: the first Esc only removes it, the next one closes the viewer.
                if (e.Key == Key.Escape && Overlay.Visibility == Visibility.Visible)
                {
                    _overlayTimer.Stop();
                    Overlay.Visibility = Visibility.Collapsed;
                    break;
                }
                Close();
                break;

            case Key.F11:
            case Key.F when plain:
                ToggleFullscreen();
                break;

            case Key.Add or Key.OemPlus:       ZoomBy(1.1);       break;
            case Key.Subtract or Key.OemMinus: ZoomBy(1 / 1.1);   break;
            case Key.Multiply: ResetView(normalSize: false); break;
            case Key.Divide:   ResetView(normalSize: true);  break;

            case Key.R when plain: AskRating(); break;

            case Key.C when ctrl: CopyPicture(); break;
            case Key.M when plain: MoveOrCopyCurrent(); break;
            case Key.T when plain: MoveToTrash(); break;
            case Key.Z when ctrl:  UndoTrash();   break;

            case Key.K when ctrl: Rotate(+1); break;
            case Key.L when ctrl: Rotate(-1); break;

            case Key.Delete when plain:
                DeleteCurrent();
                break;

            default:
                return;
        }

        e.Handled = true;
    }

    // ── Mouse ────────────────────────────────────────────────────────────────

    private void Window_PreviewMouseWheel(object sender, MouseWheelEventArgs e)
    {
        if (InfoOn && Keyboard.Modifiers == ModifierKeys.None && InfoScroll.IsMouseOver) return;   // the wheel scrolls the information

        if (Keyboard.Modifiers == ModifierKeys.Control)
            ZoomBy(e.Delta > 0 ? 1.1 : 1 / 1.1, e.GetPosition(Viewport));
        else
            UserNavigate(e.Delta < 0 ? +1 : -1, e.Timestamp);   // wheel down: the next picture

        e.Handled = true;
    }

    private void Viewport_MouseMove(object sender, MouseEventArgs e)
    {
        RevealCursor();   // windowed: shows the pointer again and starts the 3 second count over

        if (!Viewport.IsMouseCaptured || e.LeftButton != MouseButtonState.Pressed) return;

        var point = e.GetPosition(Viewport);
        var move  = point - _pressPoint;
        // A finger always moves a little during a tap, so for touch the picture only counts as dragged after a bigger move.
        double startX = _pressTouch ? TouchTapSlop : SystemParameters.MinimumHorizontalDragDistance;
        double startY = _pressTouch ? TouchTapSlop : SystemParameters.MinimumVerticalDragDistance;
        if (!_dragged && (Math.Abs(move.X) > startX || Math.Abs(move.Y) > startY))
            _dragged = true;

        if (_dragged && CanPan)
        {
            _offsetX = _pressOffset.X + move.X;
            _offsetY = _pressOffset.Y + move.Y;
            UpdateTransform();
        }
        else if (_dragged && (_pressTouch || SwipeWithMouse) && (_swiping || Math.Abs(move.X) > Math.Abs(move.Y)))
        {
            // The picture fits the window: a sideways drag moves it with the finger (or the mouse), see EndSwipe.
            _swiping = true;
            _slide.BeginAnimation(TranslateTransform.XProperty, null);
            _slide.X = move.X;
        }
    }

    // ── Swiping to the next / previous picture ───────────────────────────────

    /// <summary>Swiping is for touch (a finger or pen). Whether the mouse may swipe too is meant to become a setting later; until then it is off.</summary>
    private static bool SwipeWithMouse => false;
    private const double TouchTapSlop = 12;   // device-independent pixels (1/96 inch, about 3 mm): less than this is still a tap

    private readonly TranslateTransform _slide = new();   // the sideways move of a swipe, on top of everything else in the picture's transform
    private bool _swiping;     // the picture is being dragged sideways
    private bool _swipeBusy;   // the old picture is sliding out: input is ignored
    private double _slideIn;   // where the next picture starts (and slides in from); 0 = no slide
    private bool _pressTouch;  // the press that is going on was made with a finger or a pen
    private long _pressTick;
    private long _lastTouchTick = long.MinValue / 2;   // when a finger last touched the viewer (TickCount64)

    /// <summary>
    /// Was this mouse press made by a finger or a pen? Windows turns a touch into a mouse press, and no single sign proves it in every
    /// version of WPF's input stack, so any of three counts: the stylus device, Windows' marker in the message's extra info, or a real
    /// touch event just before.
    /// </summary>
    private bool IsTouchPress(MouseButtonEventArgs e)
    {
        if (e.StylusDevice != null) return true;
        if (((long)GetMessageExtraInfo() & 0xFFFFFF00L) == 0xFF515700L) return true;   // the signature of touch / pen input
        return Environment.TickCount64 - _lastTouchTick < 700;
    }

    private void EndSwipe(double dx)
    {
        double width   = Viewport.ActualWidth;
        long   elapsed = Environment.TickCount64 - _pressTick;
        bool far   = Math.Abs(dx) > Math.Max(80, width * 0.15);   // dragged far enough ...
        bool flick = Math.Abs(dx) > 40 && elapsed < 300;          // ... or a short quick flick
        int dir  = dx < 0 ? +1 : -1;                              // dragged to the left: the next picture
        int next = _index + dir;

        if ((far || flick) && next >= 0 && next < _files.Count)
        {
            _swipeBusy = true;
            double target = dx < 0 ? -width : width;
            var anim = new System.Windows.Media.Animation.DoubleAnimation(dx, target, TimeSpan.FromMilliseconds(130))
            {
                EasingFunction = new System.Windows.Media.Animation.CubicEase { EasingMode = System.Windows.Media.Animation.EasingMode.EaseIn }
            };
            anim.Completed += (_, _) =>
            {
                _swipeBusy = false;
                if (_closed) return;
                _slideIn = -target;   // the next one comes in from the other side
                Navigate(dir);
            };
            _slide.BeginAnimation(TranslateTransform.XProperty, anim);
            return;
        }

        // Not far enough: back it goes. At the ends of the list the usual message / question comes as for a key press.
        var back = new System.Windows.Media.Animation.DoubleAnimation(dx, 0, TimeSpan.FromMilliseconds(150))
        {
            EasingFunction = new System.Windows.Media.Animation.CubicEase { EasingMode = System.Windows.Media.Animation.EasingMode.EaseOut }
        };
        _slide.BeginAnimation(TranslateTransform.XProperty, back);
        if (far || flick) Navigate(dir);
    }

    private void Viewport_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        // A click that only closes the right-click menu does nothing else (the user clicked away to get rid of the menu).
        // Depending on the order of the events the menu is still open here or was closed a moment ago.
        if (_menuOpen || Viewport.ContextMenu.IsOpen || Environment.TickCount64 - _menuClosedAt < 200)
        {
            _pressed = false;
            _clickTimer.Stop();
            return;
        }

        if (_swipeBusy) return;
        _pressTouch      = IsTouchPress(e);
        _pressTick       = Environment.TickCount64;
        _swiping         = false;
        _pressPoint      = e.GetPosition(Viewport);
        _pressOffset    = new Point(_offsetX, _offsetY);
        _pressClickCount = e.ClickCount;
        _dragged         = false;
        _pressed         = true;
        Viewport.CaptureMouse();
    }

    private void Viewport_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        Viewport.ReleaseMouseCapture();

        // The viewer opens on the second click of a double click in the list: that button is released here,
        // and without this check it would count as a click on the picture and go to the next one at once.
        if (!_pressed) return;
        _pressed = false;

        if (_swiping)
        {
            _swiping = false;
            EndSwipe(e.GetPosition(Viewport).X - _pressPoint.X);
            return;
        }
        if (_dragged) return;

        if (_pressClickCount >= 2)
        {
            // A double click: switch full screen, and do not go on to the next picture.
            _clickTimer.Stop();
            ToggleFullscreen();
            return;
        }

        // A click: the left third goes back, the rest goes on. It waits a moment, in case it is the first of a double click.
        _pendingClickDirection = _pressPoint.X / Viewport.ActualWidth <= 1.0 / 3 ? -1 : +1;
        _pendingClickTimestamp = e.Timestamp;
        _clickTimer.Stop();
        _clickTimer.Start();
    }

    // ── Context menu ─────────────────────────────────────────────────────────

    /// <summary>The menu key (also the X button of a game controller) opens the right-click menu: the focus is on the window,
    /// not on the picture that has the menu, so WPF would not do it. On the release, or the menu would close again.</summary>
    protected override void OnPreviewKeyUp(KeyEventArgs e)
    {
        base.OnPreviewKeyUp(e);
        if (e.Key != Key.Apps || Viewport.ContextMenu.IsOpen) return;
        Viewport.ContextMenu.PlacementTarget = Viewport;
        Viewport.ContextMenu.Placement = System.Windows.Controls.Primitives.PlacementMode.Center;
        Viewport.ContextMenu.IsOpen = true;
        e.Handled = true;
    }

    private void Menu_Opened(object sender, RoutedEventArgs e)
    {
        _menuOpen = true;
        UndoTrashMenuItem.IsEnabled = _trashed.Count > 0;
        ShowInFolderMenuItem.Visibility = CanShowInFolder && _files.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        ShowCursor();
    }

    private void Menu_Closed(object sender, RoutedEventArgs e)
    {
        _menuClosedAt = Environment.TickCount64;
        // Not at once: the click that closed the menu may still be waiting in the input queue, and it must see the menu as open
        // (the first version looked at IsOpen and a timestamp only, and the click still went on to the next picture).
        Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Background, () => _menuOpen = false);
        RevealCursor();
    }

    private bool _menuOpen;   // the right-click menu is open, or closed so a moment ago that its closing click has not been handled yet

    private long _menuClosedAt = long.MinValue / 2;   // when the right-click menu last closed (TickCount64), see Viewport_MouseLeftButtonDown

    /// <summary>
    /// Set by the program when it started with a picture: "Close" in the menu then asks it to get the Explorer ready first (it takes
    /// a few seconds), and it closes this window when that is done, so the viewer stays on screen with an hourglass meanwhile.
    /// Null: the viewer just closes.
    /// </summary>
    public Action? CloseToExplorerHandler { get; set; }

    /// <summary>Set by the Explorer for a Random order run with Include subfolders: "Close and open folder in new tab" is offered.</summary>
    public bool CanShowInFolder { get; set; }

    /// <summary>The viewer was closed with "Close and open folder in new tab": the Explorer opens the folder of <see cref="CurrentPath"/> in a new tab and selects it.</summary>
    public bool ShowInFolder { get; private set; }

    private void MenuShowInFolder_Click(object sender, RoutedEventArgs e)
    {
        ShowInFolder = true;
        MenuClose_Click(sender, e);   // the same way out as Close (with a program started on a picture, the Explorer is made ready first)
    }

    private void MenuClose_Click(object sender, RoutedEventArgs e)
    {
        _closeToExplorer = true;
        if (CloseToExplorerHandler != null) CloseToExplorerHandler();
        else Close();
    }
    private void MenuRotateClockwise_Click(object sender, RoutedEventArgs e) => Rotate(+1);
    private void MenuRotateCounterclockwise_Click(object sender, RoutedEventArgs e) => Rotate(-1);
    private void MenuFullscreen_Click(object sender, RoutedEventArgs e) => ToggleFullscreen();
    private void MenuNormalSize_Click(object sender, RoutedEventArgs e) => ResetView(normalSize: true);
    private void MenuStretch_Click(object sender, RoutedEventArgs e) => ResetView(normalSize: false);
    private void MenuDelete_Click(object sender, RoutedEventArgs e) => DeleteCurrent();

    /// <summary>The regular Settings window on its Picture viewer tab (the other tabs greyed out). A slide show waits while it is open.</summary>
    private void MenuViewerSettings_Click(object sender, RoutedEventArgs e)
    {
        _slideTimer.Stop();
        try { new SettingsWindow(pictureViewerOnly: true) { Owner = this }.ShowDialog(); }
        finally
        {
            RestartSlideTimer();
            ShowCursor();
        }
    }
    private void MenuRating_Click(object sender, RoutedEventArgs e) => AskRating();

    // ── Rating ───────────────────────────────────────────────────────────────

    /// <summary>The rating and expectation of a picture; set by the Explorer (its list follows). Without it the library is read directly.</summary>
    public Func<string, LibraryStore.Marks>? GetMarks { get; set; }

    /// <summary>Sets (null removes) the rating of a picture; set by the Explorer (its list and column follow). Without it the library is written directly.</summary>
    public Action<string, int?>? SetRating { get; set; }

    /// <summary>R / "Rating..." in the menu: the same box as the Explorer's Ctrl+R, for the picture shown.</summary>
    private void AskRating()
    {
        string path = CurrentPath;
        if (path.Length == 0 || _closed) return;

        var marks = GetMarks != null ? GetMarks(path) : LibraryStore.GetMark(path);

        _slideTimer.Stop();   // a slide show waits while the box is open
        try
        {
            var dialog = new InputDialog("Rating", "Rating from 1 to 10. Leave it empty to remove it:", RatingRules.Format(marks.Rating)) { Owner = this };
            if (dialog.ShowDialog() != true) return;

            var value = RatingRules.ParseRating(dialog.InputText);
            if (SetRating != null) SetRating(path, value);
            else LibraryService.Queue(() => LibraryStore.SetRating(new[] { path }, value));

            ShowOverlay(value == null ? "Rating removed" : $"Rating: {RatingRules.Format(value)}");
        }
        finally
        {
            RestartSlideTimer();
            ShowCursor();
        }
    }

    // ── Windows ──────────────────────────────────────────────────────────────

    private const uint ES_CONTINUOUS       = 0x80000000;
    private const uint ES_DISPLAY_REQUIRED = 0x00000002;

    [DllImport("kernel32.dll")]
    private static extern uint SetThreadExecutionState(uint flags);

    [DllImport("user32.dll")]
    private static extern uint GetDoubleClickTime();

    [DllImport("user32.dll")]
    private static extern IntPtr GetMessageExtraInfo();
}
