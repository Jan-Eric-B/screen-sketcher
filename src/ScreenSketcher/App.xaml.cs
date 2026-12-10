using ScreenSketcher.Services;
using ScreenSketcher.ViewModels;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;

namespace ScreenSketcher
{
    public partial class App : System.Windows.Application, IDisposable
    {
        private bool _disposed;
        private NotifyIcon? _notifyIcon;
        private MainWindow _mainWindow = null!;
        private Icon? _trayIcon;
        private HwndSource? _source;
        private const int HOTKEY_ID = 9000;

        // Also used by the installer's AppMutex
        private const string SingleInstanceMutexName = "ScreenSketcher.SingleInstance";
        private const string ActivateEventName = "ScreenSketcher.Activate";
        private Mutex? _singleInstanceMutex;
        private EventWaitHandle? _activateEvent;
        private RegisteredWaitHandle? _activateWait;

        [DllImport("User32.dll", SetLastError = true)]
        private static extern bool RegisterHotKey(
            [In] IntPtr hWnd,
            [In] int id,
            [In] uint fsModifiers,
            [In] uint vk);

        [DllImport("User32.dll", SetLastError = true)]
        private static extern bool UnregisterHotKey(
            [In] IntPtr hWnd,
            [In] int id);

        protected override void OnStartup(StartupEventArgs e)
        {
            RegisterErrorHandlers();

            base.OnStartup(e);

            if (!TryBecomePrimaryInstance())
            {
                Shutdown();
                return;
            }

            _mainWindow = new();

            string iconPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Resources", "Icons", "Icon.ico");
            _trayIcon = new(fileName: iconPath);

            _notifyIcon = CreateNotifyIcon();
            _notifyIcon.MouseDown += OnNotifyIconMouseDown;

            // Create message-only window for hotkey registration
            WindowInteropHelper? wndHelper = new(_mainWindow);
            HwndSource? source = HwndSource.FromHwnd(wndHelper.EnsureHandle());
            _source = source;
            source.AddHook(HwndHook);

            RegisterHotKey();
            MainWindow_Hide();
        }

        #region Single Instance

        private bool TryBecomePrimaryInstance()
        {
            _activateEvent = new EventWaitHandle(false, EventResetMode.AutoReset, ActivateEventName);
            _singleInstanceMutex = new Mutex(false, SingleInstanceMutexName, out bool createdNew);

            if (!createdNew)
            {
                _activateEvent.Set();
                return false;
            }

            _activateWait = ThreadPool.RegisterWaitForSingleObject(
                _activateEvent,
                (_, _) => Dispatcher.BeginInvoke(OpenOverlayIfHidden),
                state: null,
                millisecondsTimeOutInterval: Timeout.Infinite,
                executeOnlyOnce: false);

            return true;
        }

        #endregion Single Instance

        #region Error Handling

        private void RegisterErrorHandlers()
        {
            DispatcherUnhandledException += OnDispatcherUnhandledException;
            AppDomain.CurrentDomain.UnhandledException += OnDomainUnhandledException;
            TaskScheduler.UnobservedTaskException += OnUnobservedTaskException;
        }

        /// <summary>
        /// UI thread
        /// </summary>
        private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
        {
            e.Handled = true;
            ErrorLog.Write(e.Exception, "Unhandled exception on the UI thread");
            RemoveTrayIcon();
            _mainWindow?.Hide();

            System.Windows.MessageBox.Show(
                $"Screen Sketcher ran into an unexpected problem and has to close.\n\nDetails were written to:\n{ErrorLog.FilePath}",
                "Screen Sketcher",
                MessageBoxButton.OK,
                MessageBoxImage.Error);

            Shutdown(1);
        }

        /// <summary>
        /// Background thread
        /// </summary>
        private void OnDomainUnhandledException(object sender, UnhandledExceptionEventArgs e)
        {
            if (e.ExceptionObject is Exception exception)
            {
                ErrorLog.Write(exception, "Unhandled exception on a background thread");
            }
            RemoveTrayIcon();
        }

        /// <summary>
        /// Faulted task not awaited
        /// </summary>
        private static void OnUnobservedTaskException(object? sender, UnobservedTaskExceptionEventArgs e)
        {
            ErrorLog.Write(e.Exception, "Unobserved task exception");
            e.SetObserved();
        }

        private void RemoveTrayIcon()
        {
            try
            {
                _notifyIcon?.Dispose();
            }
            catch (Exception)
            {
                // Best effort while the app is already failing
            }
        }

        #endregion Error Handling

        #region Hotkey

        private IntPtr HwndHook(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            const int WM_HOTKEY = 0x0312;
            switch (msg)
            {
                case WM_HOTKEY:
                    switch (wParam.ToInt32())
                    {
                        case HOTKEY_ID:
                            OpenOverlayIfHidden();
                            handled = true;
                            break;
                    }
                    break;
            }
            return IntPtr.Zero;
        }

        private void RegisterHotKey()
        {
            WindowInteropHelper? wndHelper = new(_mainWindow);

            const uint VK_F8 = 0x77;  // F8
            const uint MOD_CTRL = 0x0002; // CTRL

            if (!RegisterHotKey(wndHelper.Handle, HOTKEY_ID, MOD_CTRL, VK_F8))
            {
                // handle error
                System.Windows.MessageBox.Show("Failed to register hotkey (Ctrl+F8). The application may not work as expected.");
            }
        }

        private void UnregisterHotKey()
        {
            if (_mainWindow != null)
            {
                WindowInteropHelper? wndHelper = new(_mainWindow);
                UnregisterHotKey(wndHelper.Handle, HOTKEY_ID);
            }
        }

        private void OpenOverlayIfHidden()
        {
            if (_mainWindow.Visibility == Visibility.Hidden)
            {
                MainWindow_Open();
            }
        }

        #endregion Hotkey

        #region NotifyIcon

        private NotifyIcon CreateNotifyIcon() => new()
        {
            Icon = _trayIcon,
            Visible = true,
            Text = "ScreenSketcher",
            ContextMenuStrip = new()
            {
                Items =
                {
                    new ToolStripMenuItem("Open (CTRL + F8)", null, (s, ev) => MainWindow_Open()),
                    new ToolStripMenuItem("Close", null, (s, ev) => Current.Shutdown())
                }
            },
        };

        private void OnNotifyIconMouseDown(object? sender, MouseEventArgs args)
        {
            if (args.Button == MouseButtons.Left)
            {
                MainWindow_Open();
            }
        }

        #endregion NotifyIcon

        #region Window State

        private void MainWindow_Open()
        {
            MainWindowViewModel.This.ResetDrawing();
            _mainWindow.Visibility = Visibility.Visible;
        }

        private void MainWindow_Hide()
        {
            _mainWindow.Visibility = Visibility.Hidden;
        }

        protected override void OnExit(ExitEventArgs e)
        {
            Dispose();
            base.OnExit(e);
        }

        #endregion Window State

        #region Dispose

        protected virtual void Dispose(bool disposing)
        {
            if (!_disposed && disposing)
            {
                UnregisterHotKey();
                _source?.Dispose();
                _notifyIcon?.Dispose();
                _trayIcon?.Dispose();
                _mainWindow?.Close();
                _activateWait?.Unregister(null);
                _activateEvent?.Dispose();
                _singleInstanceMutex?.Dispose();
                _disposed = true;
            }
        }

        public void Dispose()
        {
            Dispose(true);
            GC.SuppressFinalize(this);
        }

        #endregion Dispose
    }
}
