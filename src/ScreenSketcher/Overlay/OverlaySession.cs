using ScreenSketcher.Services;
using ScreenSketcher.ViewModels;
using System.ComponentModel;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace ScreenSketcher.Overlay
{
    /// <summary>
    /// Single owner of the overlay window: opens, closes, toggles and saves.
    /// Nothing else shows or hides the window.
    /// Every open freezes a fresh screenshot of the monitor under the mouse pointer, and the user draws on that screenshot.
    /// Closing only hides the overlay; the drawing is kept for the next open until Ctrl+N or a successful save.
    /// </summary>
    internal sealed class OverlaySession
    {
        private enum State
        {
            Hidden,
            Active,
            Saving
        }

        private readonly MainWindow _window;
        private readonly MainWindowViewModel _viewModel;
        private State _state = State.Hidden;
        private bool _windowClosed;

        // The screenshot shown while the overlay is open
        private Screenshot? _screenshot;

        public OverlaySession(MainWindow window, MainWindowViewModel viewModel)
        {
            _window = window;
            _viewModel = viewModel;

            // Esc and Ctrl+S in the window are routed to the session
            _window.CommandBindings.Add(new CommandBinding(ApplicationCommands.Close, (_, _) => Close(), CanExecuteWhileActive));
            _window.CommandBindings.Add(new CommandBinding(ApplicationCommands.Save, async (_, _) => await SaveAsync(), CanExecuteWhileActive));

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

            if (_state != State.Hidden)
            {
                if (_state == State.Active)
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
                System.Windows.MessageBox.Show($"The drawing overlay could not be opened.\n\n{ex.Message}", "Screen Sketcher", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            _state = State.Active;
            _window.Show();
            _window.Activate();
        }

        /// <summary>
        /// Hides the overlay and keeps the drawing
        /// </summary>
        public void Close()
        {
            if (_windowClosed || _state != State.Active)
                return;

            _state = State.Hidden;
            _window.Hide();

            // The next open takes a new screenshot, so do not hold on to this one while sitting in the tray
            _screenshot = null;
            _window.ClearScreenshot();
        }

        public void Toggle()
        {
            if (_state == State.Hidden)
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
            if (_state != State.Active || _screenshot is null)
                return new SaveResult.Cancelled();

            _state = State.Saving;
            SaveResult result;

            try
            {
                string? path = SaveDialog.AskForPngPath();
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
                _state = State.Active;
            }

            switch (result)
            {
                case SaveResult.Saved:
                    _viewModel.ResetDrawing();
                    Close();
                    break;

                case SaveResult.Failed failed:
                    ErrorLog.Write(failed.Error, "Saving the screenshot failed");
                    System.Windows.MessageBox.Show(_window, $"The screenshot could not be saved.\n\n{failed.Error.Message}", "Screen Sketcher", MessageBoxButton.OK, MessageBoxImage.Warning);
                    break;

                case SaveResult.Cancelled:
                    break;
            }

            return result;
        }

        private void CanExecuteWhileActive(object sender, CanExecuteRoutedEventArgs e)
        {
            e.CanExecute = _state == State.Active;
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
}
