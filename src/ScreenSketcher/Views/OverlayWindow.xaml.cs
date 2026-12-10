using ScreenSketcher.Services;
using ScreenSketcher.ViewModels;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Ink;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace ScreenSketcher.Views;

/// <summary>
/// Overlay window: a screenshot of one monitor with the ink canvas on top, covering that monitor exactly.
/// Its lifetime (show, hide, bounds) is owned by <see cref="Overlay.OverlaySession"/>.
/// </summary>
internal sealed partial class OverlayWindow : Window
{
    private const uint SWP_NOZORDER = 0x0004;
    private const uint SWP_NOACTIVATE = 0x0010;
    private const uint SWP_NOOWNERZORDER = 0x0200;
    private const int WM_GETDPISCALEDSIZE = 0x02E4;
    private const int VK_SHIFT = 0x10;

    private readonly OverlayViewModel _viewModel;

    // The straight line being dragged while Shift is held, or null
    private Stroke? _line;

    public OverlayWindow(OverlayViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        DataContext = viewModel;

        // InkCanvas.EraserShape is not a dependency property, so it cannot be bound.
        // The canvas picks up a new shape for the next erase gesture and updates its eraser cursor itself.
        Ink.EraserShape = viewModel.CreateEraserShape();
        viewModel.PropertyChanged += OnViewModelPropertyChanged;

        // A drag of the eraser is one undo step. The handlers also take events marked as handled, which the canvas may do with
        // the stylus input of a pen or touch, and mouse events promoted from the stylus are not raised then, so the stylus
        // events are hooked as well. Starting or ending a gesture twice has no effect.
        Ink.AddHandler(PreviewMouseDownEvent, new MouseButtonEventHandler(OnGestureStart), handledEventsToo: true);
        Ink.AddHandler(PreviewMouseUpEvent, new MouseButtonEventHandler(OnGestureEnd), handledEventsToo: true);
        Ink.AddHandler(LostMouseCaptureEvent, new MouseEventHandler(OnGestureEnd), handledEventsToo: true);
        Ink.AddHandler(PreviewStylusDownEvent, new StylusDownEventHandler(OnGestureStart), handledEventsToo: true);
        Ink.AddHandler(PreviewStylusUpEvent, new StylusEventHandler(OnGestureEnd), handledEventsToo: true);
        Ink.AddHandler(LostStylusCaptureEvent, new StylusEventHandler(OnGestureEnd), handledEventsToo: true);

        // Keyboard focus and screen readers land on the picker's inner button, which has no name of its own
        if (InkColorPicker.FindName("toggleButton") is UIElement colorButton)
        {
            AutomationProperties.SetName(colorButton, "Color");
        }
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(OverlayViewModel.DrawingThickness))
        {
            Ink.EraserShape = _viewModel.CreateEraserShape();
        }
        else if (e.PropertyName == nameof(OverlayViewModel.CanvasEditingMode))
        {
            // In EditingMode None the canvas would show an arrow, so it shows its own Cursor (the pen) instead
            Ink.UseCustomCursor = _viewModel.CanvasEditingMode == InkCanvasEditingMode.None;
        }
    }

    private void OnGestureStart(object sender, RoutedEventArgs e) => _viewModel.BeginGesture();

    private void OnGestureEnd(object sender, RoutedEventArgs e)
    {
        _viewModel.EndGesture();

        // Shift pressed or released during the gesture counts from now on. Not right away: the canvas may still be
        // finishing the stroke in this event, and changing its mode then could cut the stroke short.
        Dispatcher.BeginInvoke(UpdateLineMode);
    }

    protected override void OnActivated(EventArgs e)
    {
        base.OnActivated(e);

        // The overlay may open while Shift is still held from Win+Shift+D
        UpdateLineMode();
    }

    protected override void OnDeactivated(EventArgs e)
    {
        base.OnDeactivated(e);

        // Hiding (Esc) or switching to another window ends a line in progress, and Shift no longer counts
        if (_line is not null)
        {
            Ink.ReleaseMouseCapture();
        }
        UpdateLineMode();
    }

    // Any key event may come with a change of Shift, alone or with other modifiers
    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        base.OnPreviewKeyDown(e);
        UpdateLineMode();
    }

    protected override void OnPreviewKeyUp(KeyEventArgs e)
    {
        base.OnPreviewKeyUp(e);
        UpdateLineMode();
    }

    /// <summary>
    /// Line mode is on while the window is active and Shift is held. It changes only between gestures, so a stroke,
    /// an erase or a line in progress finishes as it started; the canvas or the line holds the pointer capture until then.
    /// The physical key state is read because the window does not see a Shift that went down while another app had the keyboard.
    /// </summary>
    private void UpdateLineMode()
    {
        if (Ink.IsMouseCaptured || Ink.IsStylusCaptured)
            return;

        _viewModel.IsLineMode = IsActive && GetAsyncKeyState(VK_SHIFT) < 0;
    }

    // In line mode the canvas collects no ink (EditingMode None), so these handlers draw the line: a stroke from where
    // the pointer went down to where it is now. Pen and touch arrive here as promoted mouse events.
    private void InkCanvas_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (_viewModel.CanvasEditingMode != InkCanvasEditingMode.None || _line is not null || !Ink.CaptureMouse())
            return;

        // Added inside the gesture started by the preview event, so the line is one undo step.
        // Moving its end later changes only the stroke's points, which the history does not need to record.
        Point start = e.GetPosition(Ink);
        _line = new Stroke(new StylusPointCollection(new[] { start, start }), _viewModel.DrawingAttributes);
        _viewModel.Strokes.Add(_line);
    }

    private void InkCanvas_MouseMove(object sender, MouseEventArgs e)
    {
        if (_line is null)
            return;

        Point end = e.GetPosition(Ink);
        _line.StylusPoints[1] = new StylusPoint(end.X, end.Y);
    }

    private void InkCanvas_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (_line is not null)
        {
            Ink.ReleaseMouseCapture();
        }
    }

    // Releasing the button, Esc, a save or another window taking the capture leaves the line where it is
    private void InkCanvas_LostMouseCapture(object sender, MouseEventArgs e) => _line = null;

    // Ctrl + wheel changes the size of the brush
    private void InkCanvas_MouseWheel(object sender, MouseWheelEventArgs e)
    {
        if (Keyboard.Modifiers == ModifierKeys.Control)
        {
            _viewModel.ChangeThickness(e.Delta);
        }
    }

    /// <summary>
    /// Shows the screenshot and moves the window over the monitor it was taken from, so every screenshot pixel lies on its screen pixel
    /// </summary>
    public void ShowScreenshot(Screenshot screenshot)
    {
        ScreenshotImage.Source = screenshot.Image;
        PlaceOver(screenshot.Bounds);
    }

    public void ClearScreenshot() => ScreenshotImage.Source = null;

    /// <summary>
    /// The shown screenshot with the strokes drawn over it, at the screenshot's pixel size
    /// </summary>
    public BitmapSource RenderSketch() =>
        SketchRenderer.Render((BitmapSource)ScreenshotImage.Source, _viewModel.Strokes, VisualTreeHelper.GetDpi(this));

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        HwndSource.FromHwnd(new WindowInteropHelper(this).Handle).AddHook(WndProc);
    }

    /// <summary>
    /// Sets the window bounds in physical pixels. Left, Top, Width and Height are in device-independent units
    /// of the monitor the window is on now, which are not those of the target monitor when the two have different scales.
    /// </summary>
    private void PlaceOver(Int32Rect bounds)
    {
        IntPtr hwnd = new WindowInteropHelper(this).EnsureHandle();

        // When the move changes the window's DPI, WPF applies the rectangle Windows suggests in WM_DPICHANGED.
        // WndProc keeps that rectangle at our size; the second call puts the window back in place in case it was moved anyway.
        for (int i = 0; i < 2; i++)
        {
            if (!SetWindowPos(hwnd, IntPtr.Zero, bounds.X, bounds.Y, bounds.Width, bounds.Height, SWP_NOZORDER | SWP_NOACTIVATE | SWP_NOOWNERZORDER))
            {
                int error = Marshal.GetLastPInvokeError();
                throw new Win32Exception(error, $"SetWindowPos failed (error {error}).");
            }
        }
    }

    private static IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        // The window always covers one monitor in physical pixels, so it must keep its pixel size when it moves to a monitor
        // with another scale. Returning TRUE without changing the proposed size makes WM_DPICHANGED suggest that size.
        if (msg == WM_GETDPISCALEDSIZE)
        {
            handled = true;
            return 1;
        }
        return IntPtr.Zero;
    }

    [LibraryImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int x, int y, int width, int height, uint flags);

    // The high bit (a negative result) is set while the key is down
    [LibraryImport("user32.dll")]
    private static partial short GetAsyncKeyState(int vKey);
}
