using ScreenSketcher.Services;
using ScreenSketcher.Tray;
using ScreenSketcher.Views;
using ScreenSketcher.ViewModels;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace ScreenSketcher.Overlay;

/// <summary>
/// Single owner of the overlay window: opens, closes, toggles, copies and saves.
/// Nothing else shows or hides the window.
/// Every open freezes a fresh screenshot of the monitor under the mouse pointer, and the user draws on that screenshot.
/// Closing only hides the overlay; the drawing is kept for the next open until it is cleared or saved.
/// </summary>
internal sealed class OverlaySession
{
    private enum State
    {
        Hidden,
        Active,
        Saving
    }

    private readonly OverlayWindow _window;
    private readonly OverlayViewModel _viewModel;
    private readonly AppTrayIcon _trayIcon;
    private State _currentState = State.Hidden;
    private bool _windowClosed;

    // The screenshot shown while the overlay is open
    private Screenshot? _screenshot;

    // The toolbar buttons for Copy, Save and Close ask CanExecuteWhileActive, so they must ask again whenever the state changes
    private State CurrentState
    {
        get => _currentState;
        set
        {
            _currentState = value;
            CommandManager.InvalidateRequerySuggested();
        }
    }

    public OverlaySession(OverlayWindow window, OverlayViewModel viewModel, AppTrayIcon trayIcon)
    {
        _window = window;
        _viewModel = viewModel;
        _trayIcon = trayIcon;

        // Esc, Ctrl+S and Ctrl+C in the window, and the toolbar buttons for them, are routed to the session.
        // The ink canvas has its own Copy binding for selected strokes, but it is not focusable, so Ctrl+C reaches the window.
        _window.CommandBindings.Add(new CommandBinding(ApplicationCommands.Close, (_, _) => Close(), CanExecuteWhileActive));
        _window.CommandBindings.Add(new CommandBinding(ApplicationCommands.Save, async (_, _) => await SaveAsync(), CanExecuteWhileActive));
        _window.CommandBindings.Add(new CommandBinding(ApplicationCommands.Copy, (_, _) => Copy(), CanExecuteWhileActive));

        _window.Closing += OnWindowClosing;
        _window.Closed += (_, _) => _windowClosed = true;
    }

    /// <summary>
    /// Captures the monitor under the mouse pointer and shows the overlay over it, with the drawing as it was left.
    /// If it is already open, only brings it to the front.
    /// </summary>
    public void Open()
    {
        if (_windowClosed)
            return;

        if (CurrentState != State.Hidden)
        {
            if (CurrentState == State.Active)
            {
                _window.Activate();
            }
            return;
        }

        // The overlay is hidden here, so it is not in the screenshot
        try
        {
            _screenshot = ScreenCapture.CaptureMonitorUnderCursor();
            _window.ShowScreenshot(_screenshot);
        }
        catch (Exception ex)
        {
            _screenshot = null;
            _window.ClearScreenshot();
            ErrorLog.Write(ex, "Opening the overlay failed");
            UserMessage.Show(null, $"The drawing overlay could not be opened. Please try again.\n\n{UserMessage.LogHint}", MessageBoxImage.Warning);
            return;
        }

        CurrentState = State.Active;
        _window.Show();
        _window.Activate();
    }

    /// <summary>
    /// Hides the overlay and keeps the drawing
    /// </summary>
    public void Close()
    {
        if (_windowClosed || CurrentState != State.Active)
            return;

        CurrentState = State.Hidden;
        _window.Hide();

        // The next open takes a new screenshot, so do not hold on to this one while sitting in the tray
        _screenshot = null;
        _window.ClearScreenshot();
    }

    public void Toggle()
    {
        if (CurrentState == State.Hidden)
        {
            Open();
        }
        else
        {
            Close();
        }
    }

    /// <summary>
    /// Asks where to save and writes the screenshot with the drawing as a PNG.
    /// When the image was saved, clears the drawing and closes the overlay; on cancel or error the overlay stays open as it is.
    /// </summary>
    public async Task<SaveResult> SaveAsync()
    {
        if (CurrentState != State.Active || _screenshot is null)
            return new SaveResult.Cancelled();

        CurrentState = State.Saving;
        SaveResult result;

        try
        {
            string? path = SaveDialog.AskForPngPath(_window);
            if (path is null)
            {
                result = new SaveResult.Cancelled();
            }
            else
            {
                BitmapSource image = SketchRenderer.Render(_screenshot.Image, _viewModel.Strokes, VisualTreeHelper.GetDpi(_window));
                await PngFile.WriteAsync(path, image);
                result = new SaveResult.Saved(path);
            }
        }
        catch (Exception ex)
        {
            result = new SaveResult.Failed(ex);
        }
        finally
        {
            CurrentState = State.Active;
        }

        switch (result)
        {
            case SaveResult.Saved saved:
                _viewModel.ResetDrawing();
                Close();
                _trayIcon.NotifySaved(saved.Path);
                break;

            case SaveResult.Failed failed:
                ErrorLog.Write(failed.Error, "Saving the screenshot failed");
                UserMessage.Show(_window, $"The screenshot could not be saved. Check that you may write to that folder and that the disk has room, then try again.\n\n{UserMessage.LogHint}", MessageBoxImage.Warning);
                break;

            case SaveResult.Cancelled:
                break;
        }

        return result;
    }

    /// <summary>
    /// Puts the screenshot with the drawing on the clipboard and closes the overlay, keeping the drawing like Esc does.
    /// If that fails (usually because another app holds the clipboard), says so and leaves the overlay open as it is.
    /// </summary>
    public void Copy()
    {
        if (CurrentState != State.Active || _screenshot is null)
            return;

        try
        {
            BitmapSource image = SketchRenderer.Render(_screenshot.Image, _viewModel.Strokes, VisualTreeHelper.GetDpi(_window));
            Clipboard.SetImage(image);
        }
        catch (Exception ex)
        {
            ErrorLog.Write(ex, "Copying the screenshot to the clipboard failed");
            string reason = ex is ExternalException
                ? "Another app is using the clipboard. Please try again in a moment."
                : $"Please try again.\n\n{UserMessage.LogHint}";
            UserMessage.Show(_window, $"The screenshot could not be copied. {reason}", MessageBoxImage.Warning);
            return;
        }

        Close();
        _trayIcon.NotifyCopied();
    }

    private void CanExecuteWhileActive(object sender, CanExecuteRoutedEventArgs e)
    {
        e.CanExecute = CurrentState == State.Active;
        e.Handled = true;
    }

    /// <summary>
    /// Alt+F4 must hide the overlay like Esc, not destroy the only window.
    /// During application shutdown WPF ignores the cancel and closes the window anyway.
    /// </summary>
    private void OnWindowClosing(object? sender, CancelEventArgs e)
    {
        e.Cancel = true;
        _window.Dispatcher.BeginInvoke(Close);
    }
}
