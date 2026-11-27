using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;

namespace Kunkun.Desktop;

internal sealed class PetWindow : Window
{
    private const int ExtendedStyleIndex = -20;
    private const int NoActivateStyle = 0x08000000;
    private const int ToolWindowStyle = 0x00000080;
    private const int MouseActivateMessage = 0x0021;
    private const int MouseNoActivate = 3;
    private const uint ResizeWithoutActivation = 0x0014;
    private const uint MoveWithoutResizeOrActivation = 0x0015;
    private const uint NearestMonitor = 2;
    private const double AuthoredFlightHeight = 620;
    private static readonly TimeSpan DefaultFrameInterval = TimeSpan.FromMilliseconds(32);
    private static readonly TimeSpan MotionFrameInterval = TimeSpan.FromMilliseconds(16);

    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private readonly DispatcherTimer _timer = new(DispatcherPriority.Render)
    {
        Interval = DefaultFrameInterval
    };
    private readonly PetPlayback _playback;
    private readonly PetArtwork _art;
    private readonly IReadOnlyList<PetDance> _dances;
    private readonly IReadOnlyList<PetDeparture> _departures;
    private readonly PetSurface _surface;
    private readonly List<EffectSurface> _effectSurfaces = [];
    private readonly MenuItem _exitItem;
    private readonly TextWriter? _phaseLog;

    private nint _windowHandle;
    private ScreenPoint _pressPoint;
    private NativeRect _pressWindow;
    private (PetFrame Frame, Point Point) _pressSample;
    private bool _pressHitBasketball;
    private bool _pressed;
    private bool _dragging;
    private PetPhase? _loggedPhase;
    private PetDeparture? _departure;

    internal PetWindow(PetArtwork art, IReadOnlyList<PetDance> dances, DanceLighting? lighting, TextWriter? phaseLog,
        PetEntrance? entrance = null, PortalEntranceLighting? portalLighting = null,
        IReadOnlyList<PetDeparture>? departures = null)
    {
        _phaseLog = phaseLog;
        _art = art;
        _dances = dances;
        _departures = departures ?? Array.Empty<PetDeparture>();
        double entranceDuration = entrance?.Clip.DurationSeconds ?? 0;
        _playback = new PetPlayback(art.BasketballDurationSeconds,
            dances.Select(dance => dance.Clip.DurationSeconds).ToArray(), entranceDuration,
            FindDance(PetDance.OriginalId), FindDance(PetDance.CatchId));
        _surface = new PetSurface(art, dances, entrance);
        RenderOptions.SetBitmapScalingMode(_surface, BitmapScalingMode.HighQuality);
        Width = 300;
        Height = 270;
        WindowStyle = WindowStyle.None;
        AllowsTransparency = true;
        ResizeMode = ResizeMode.NoResize;
        ShowActivated = false;
        ShowInTaskbar = false;
        Topmost = true;
        Background = Brushes.Transparent;
        Focusable = false;
        Title = "坤坤小黄鸡";
        var layers = new Grid();
        bool hasDepartureLighting = _departures.Any(departure => departure.Lighting is not null);
        if (portalLighting is not null)
            AddEffect(layers, PetPhase.Entrance, (context, frame) =>
                portalLighting.DrawBehind(context, frame.Seconds, entranceDuration));
        if (dances.Count > 0 && lighting is not null)
            AddEffect(layers, PetPhase.Dance, (context, frame) =>
                lighting.Draw(context, frame.Seconds, dances[frame.DanceIndex].Clip.DurationSeconds));
        if (hasDepartureLighting)
            AddEffect(layers, PetPhase.Departure, (context, frame) =>
            {
                if (_departure is { Lighting: { } effect } departure)
                    effect.DrawBehind(context, frame.Seconds, departure.Clip);
            });
        layers.Children.Add(_surface);
        if (portalLighting is not null)
            AddEffect(layers, PetPhase.Entrance, (context, frame) =>
                portalLighting.DrawFront(context, frame.Seconds, entranceDuration));
        if (hasDepartureLighting)
            AddEffect(layers, PetPhase.Departure, (context, frame) =>
            {
                if (_departure is { Lighting: { } effect } departure)
                    effect.DrawFront(context, frame.Seconds, departure.Clip);
            });
        Content = layers;

        Rect workArea = SystemParameters.WorkArea;
        Left = Math.Max(workArea.Left, workArea.Right - Width - 12);
        Top = Math.Max(workArea.Top, workArea.Bottom - Height - 4);

        _exitItem = new MenuItem { Header = "回去练习" };
        _exitItem.Click += (_, _) => BeginDeparture();
        var menu = new ContextMenu();
        menu.Items.Add(_exitItem);
        _surface.ContextMenu = menu;

        SourceInitialized += ConfigureNativeWindow;
        Loaded += (_, _) =>
        {
            double now = _clock.Elapsed.TotalSeconds;
            PresentFrame(_playback.Tick(now), now);
            _timer.Start();
        };
        Closed += (_, _) => _timer.Stop();
        _timer.Tick += UpdateFrame;
        _surface.MouseLeftButtonDown += StartPointerPress;
        _surface.MouseMove += MovePointer;
        _surface.MouseLeftButtonUp += FinishPointerPress;
        _surface.LostMouseCapture += (_, _) => ReleasePointer();
    }

    internal PetFrame CurrentFrame => _surface.CurrentFrame;

    private int FindDance(string id)
    {
        for (int index = 0; index < _dances.Count; index++)
        {
            if (_dances[index].Id == id)
                return index;
        }

        return -1;
    }

    private void AddEffect(Grid layers, PetPhase phase, Action<DrawingContext, PetFrame> draw)
    {
        var surface = new EffectSurface(phase, draw) { IsHitTestVisible = false };
        _effectSurfaces.Add(surface);
        layers.Children.Add(surface);
    }

    private void ConfigureNativeWindow(object? sender, EventArgs args)
    {
        var source = HwndSource.FromHwnd(new WindowInteropHelper(this).Handle)
            ?? throw new InvalidOperationException("桌宠窗口未能初始化。");
        _windowHandle = source.Handle;
        int style = GetWindowLong(_windowHandle, ExtendedStyleIndex);
        SetWindowLong(_windowHandle, ExtendedStyleIndex, style | NoActivateStyle | ToolWindowStyle);
        source.AddHook(HandleWindowMessage);
    }

    private static nint HandleWindowMessage(nint window, int message, nint wParam, nint lParam, ref bool handled)
    {
        if (message != MouseActivateMessage)
            return 0;

        handled = true;
        return MouseNoActivate;
    }

    private void UpdateFrame(object? sender, EventArgs args)
    {
        double now = _clock.Elapsed.TotalSeconds;
        PetFrame frame = _dragging ? new PetFrame(PetPhase.Idle, 0)
            : _playback.Tick(now, allowAutomatic: !_pressed || !_pressHitBasketball);
        PresentFrame(frame, now);
    }

    internal bool TryClickBasketball(Point point, PetFrame hitFrame, double now)
    {
        if (!_art.HitsBasketball(hitFrame.Phase, hitFrame.Seconds, point) || !_playback.TryStartClickedDance(now))
            return false;

        PresentFrame(_playback.Tick(now), now);
        return true;
    }

    private void BeginDeparture()
    {
        if (_departure is not null)
            return;
        if (_departures.Count == 0)
        {
            Close();
            return;
        }

        PetDeparture departure = _departures[Random.Shared.Next(_departures.Count)];
        double now = _clock.Elapsed.TotalSeconds;
        if (!_playback.TryStartDeparture(now, departure.Clip.DurationSeconds))
            return;

        _departure = departure;
        _exitItem.IsEnabled = false;
        ReleasePointer();
        double lift = departure.ExtendsAboveStage ? ExtendToMonitorTop() : 0;
        _surface.SetDeparture(departure, lift);
        PresentFrame(_playback.Tick(now), now);
    }

    private double ExtendToMonitorTop()
    {
        nint monitor = MonitorFromWindow(_windowHandle, NearestMonitor);
        var display = new MonitorInfo { Size = Marshal.SizeOf<MonitorInfo>() };
        if (monitor == 0 || !GetMonitorInfo(monitor, ref display) || !GetWindowRect(_windowHandle, out NativeRect bounds)
            || bounds.Top <= display.Monitor.Top)
            return 0;

        if (!SetWindowPos(_windowHandle, 0, bounds.Left, display.Monitor.Top,
            bounds.Right - bounds.Left, bounds.Bottom - display.Monitor.Top, ResizeWithoutActivation))
            return 0;

        return (bounds.Top - display.Monitor.Top) / VisualTreeHelper.GetDpi(this).DpiScaleY;
    }

    private void PresentFrame(PetFrame frame, double now)
    {
        foreach (EffectSurface effect in _effectSurfaces)
            effect.SetFrame(frame);
        _surface.SetFrame(frame);
        TimeSpan interval = frame.Phase is PetPhase.Entrance or PetPhase.Departure
            || (frame.Phase == PetPhase.Dance && _dances[frame.DanceIndex].Id == PetDance.CatchId)
            ? MotionFrameInterval
            : DefaultFrameInterval;
        if (_timer.Interval != interval)
            _timer.Interval = interval;
        LogPhase(frame.Phase, now);
        if (frame.Phase == PetPhase.Finished)
            Close();
    }

    private void LogPhase(PetPhase phase, double now)
    {
        if (_phaseLog is not null && phase != _loggedPhase)
        {
            _phaseLog.WriteLine(FormattableString.Invariant($"{now:F3}\t{phase}"));
            _loggedPhase = phase;
        }
    }

    private void StartPointerPress(object sender, MouseButtonEventArgs args)
    {
        if (_surface.CurrentFrame.Phase is PetPhase.Entrance or PetPhase.Departure or PetPhase.Finished
            || !GetCursorPos(out _pressPoint) || !GetWindowRect(_windowHandle, out _pressWindow))
            return;

        _pressed = _surface.CaptureMouse();
        if (_pressed)
        {
            _pressSample = (_surface.CurrentFrame, args.GetPosition(_surface));
            _pressHitBasketball = _art.HitsBasketball(_pressSample.Frame.Phase, _pressSample.Frame.Seconds, _pressSample.Point);
        }
        args.Handled = _pressed;
    }

    private void MovePointer(object sender, MouseEventArgs args)
    {
        if (!_pressed || !GetCursorPos(out ScreenPoint cursor))
            return;

        if (args.LeftButton != MouseButtonState.Pressed)
        {
            ReleasePointer();
            return;
        }

        int dx = cursor.X - _pressPoint.X;
        int dy = cursor.Y - _pressPoint.Y;
        if (!_dragging)
        {
            if (IsBelowDragThreshold(dx, dy))
                return;

            _dragging = true;
        }

        SetWindowPos(_windowHandle, 0, _pressWindow.Left + dx, _pressWindow.Top + dy,
            0, 0, MoveWithoutResizeOrActivation);
    }

    private void FinishPointerPress(object sender, MouseButtonEventArgs args)
    {
        args.Handled = _pressed;
        bool clicked = _pressed && _pressHitBasketball && !_dragging && GetCursorPos(out ScreenPoint cursor)
            && IsBelowDragThreshold(cursor.X - _pressPoint.X, cursor.Y - _pressPoint.Y);
        ReleasePointer();
        if (clicked)
            TryClickBasketball(_pressSample.Point, _pressSample.Frame, _clock.Elapsed.TotalSeconds);
    }

    private bool IsBelowDragThreshold(int dx, int dy)
    {
        DpiScale dpi = VisualTreeHelper.GetDpi(this);
        return Math.Abs(dx) < SystemParameters.MinimumHorizontalDragDistance * dpi.DpiScaleX
            && Math.Abs(dy) < SystemParameters.MinimumVerticalDragDistance * dpi.DpiScaleY;
    }

    private void ReleasePointer()
    {
        if (!_pressed)
            return;

        _pressed = false;
        if (_dragging)
        {
            _dragging = false;
            _playback.RestartIdle(_clock.Elapsed.TotalSeconds);
        }
        if (_surface.IsMouseCaptured)
            _surface.ReleaseMouseCapture();
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct ScreenPoint
    {
        internal int X;
        internal int Y;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct NativeRect
    {
        internal int Left;
        internal int Top;
        internal int Right;
        internal int Bottom;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MonitorInfo
    {
        internal int Size;
        internal NativeRect Monitor;
        internal NativeRect WorkArea;
        internal uint Flags;
    }

    [DllImport("user32.dll", EntryPoint = "GetWindowLongW")]
    private static extern int GetWindowLong(nint window, int index);

    [DllImport("user32.dll", EntryPoint = "SetWindowLongW")]
    private static extern int SetWindowLong(nint window, int index, int value);

    [DllImport("user32.dll")]
    private static extern bool GetCursorPos(out ScreenPoint point);

    [DllImport("user32.dll")]
    private static extern bool GetWindowRect(nint window, out NativeRect rect);

    [DllImport("user32.dll")]
    private static extern nint MonitorFromWindow(nint window, uint flags);

    [DllImport("user32.dll", EntryPoint = "GetMonitorInfoW")]
    private static extern bool GetMonitorInfo(nint monitor, ref MonitorInfo info);

    [DllImport("user32.dll")]
    private static extern bool SetWindowPos(nint window, nint insertAfter, int x, int y,
        int width, int height, uint flags);

    private sealed class PetSurface(PetArtwork art, IReadOnlyList<PetDance> dances, PetEntrance? entrance) : FrameworkElement
    {
        private PetDeparture? _departure;
        private double _lift;

        internal PetFrame CurrentFrame { get; private set; } = new(entrance is null ? PetPhase.Idle : PetPhase.Entrance, 0);

        internal void SetDeparture(PetDeparture departure, double lift)
        {
            _departure = departure;
            _lift = lift;
        }

        internal void SetFrame(PetFrame frame)
        {
            if (frame == CurrentFrame)
                return;

            CurrentFrame = frame;
            InvalidateVisual();
        }

        protected override void OnRender(DrawingContext context)
        {
            base.OnRender(context);
            switch (CurrentFrame.Phase)
            {
                case PetPhase.Entrance when entrance is not null:
                    entrance.Clip.Draw(context, CurrentFrame.Seconds);
                    break;
                case PetPhase.Dance:
                    dances[CurrentFrame.DanceIndex].Clip.Draw(context, CurrentFrame.Seconds);
                    break;
                case PetPhase.Departure when _departure is { } departure:
                    context.PushTransform(new TranslateTransform(0, _lift));
                    double scale = departure.ExtendsAboveStage ? Math.Max(0.1, _lift / AuthoredFlightHeight) : 1;
                    departure.Clip.Draw(context, CurrentFrame.Seconds, scale);
                    context.Pop();
                    break;
                case PetPhase.Finished:
                    break;
                default:
                    art.Draw(context, CurrentFrame.Phase, CurrentFrame.Seconds);
                    break;
            }
        }
    }

    private sealed class EffectSurface(PetPhase phase, Action<DrawingContext, PetFrame> draw) : FrameworkElement
    {
        private PetFrame _frame;

        internal void SetFrame(PetFrame frame)
        {
            if (_frame == frame)
                return;

            bool redraw = _frame.Phase == phase || frame.Phase == phase;
            _frame = frame;
            if (redraw)
                InvalidateVisual();
        }

        protected override void OnRender(DrawingContext context)
        {
            base.OnRender(context);
            if (_frame.Phase == phase)
                draw(context, _frame);
        }
    }
}
