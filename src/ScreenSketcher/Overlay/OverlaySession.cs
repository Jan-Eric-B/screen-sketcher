using ScreenSketcher.Services;
using ScreenSketcher.ViewModels;
using System.ComponentModel;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace ScreenSketcher.Overlay
{
    /// <summary>
    /// Single owner of the overlay window: opens, closes, toggles and saves.
    /// Nothing else shows or hides the window.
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
        /// Shows the overlay over the primary screen with the drawing as it was left. If it is already open, only brings it to the front.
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

            // Bounds are read on every open, so resolution or scaling changes since the last open are picked up
            PositionOverPrimaryScreen();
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
        /// Captures the screen with the drawing and asks where to save it.
        /// When the image was saved, clears the drawing and closes the overlay; on cancel or error the overlay stays open as it is.
        /// </summary>
        public async Task<SaveResult> SaveAsync()
        {
            if (_state != State.Active)
                return new SaveResult.Cancelled();

            _state = State.Saving;
            SaveResult result;

            try
            {
                BitmapSource screenshot = await CaptureWithoutChromeAsync();
                result = await FileSystemInfoService.SaveImageAsync(screenshot);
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

        /// <summary>
        /// Hides the window chrome, waits until the desktop shows the drawing without it and captures the screen
        /// </summary>
        private async Task<BitmapSource> CaptureWithoutChromeAsync()
        {
            _window.SetChromeVisible(false);
            try
            {
                await _window.Dispatcher.InvokeAsync(() => { }, DispatcherPriority.Render);
                await Task.Delay(50);

                return Win32ScreenCaptureService.CaptureScreen();
            }
            finally
            {
                _window.SetChromeVisible(true);
            }
        }

        private void PositionOverPrimaryScreen()
        {
            (double width, double height) = Win32ScreenCaptureService.GetPrimaryScreenSizeInDips();
            _window.Left = 0;
            _window.Top = 0;
            _window.Width = width;
            _window.Height = height;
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
