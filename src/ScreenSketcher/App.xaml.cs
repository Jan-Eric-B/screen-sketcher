using ScreenSketcher.Overlay;
using ScreenSketcher.Services;
using ScreenSketcher.ViewModels;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;

namespace ScreenSketcher
{
    /// <summary>
    /// Composition root: wires the overlay, the tray icon and the global hotkey, and cleans up on exit
    /// </summary>
    public partial class App : System.Windows.Application
    {
        private const int HotkeyId = 9000;

        // Also used by the installer's AppMutex
        private const string SingleInstanceMutexName = "ScreenSketcher.SingleInstance";
        private const string ActivateEventName = "ScreenSketcher.Activate";
        private Mutex? _singleInstanceMutex;
        private EventWaitHandle? _activateEvent;
        private RegisteredWaitHandle? _activateWait;

        private MainWindow? _overlayWindow;
        private OverlaySession? _overlaySession;
        private HwndSource? _hotkeySource;
        private Icon? _trayIcon;
        private NotifyIcon? _notifyIcon;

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

            MainWindowViewModel viewModel = new();
            _overlayWindow = new MainWindow(viewModel);
            _overlaySession = new OverlaySession(_overlayWindow, viewModel);

            string iconPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Resources", "Icons", "Icon.ico");
            _trayIcon = new(fileName: iconPath);
            _notifyIcon = CreateNotifyIcon(_trayIcon);
            _notifyIcon.MouseDown += OnNotifyIconMouseDown;

            RegisterHotKey(_overlayWindow);
            ListenForSecondInstance();
        }

        protected override void OnExit(ExitEventArgs e)
        {
            // The overlay window is already closed here and its HwndSource belongs to WPF,
            // so only release what the App created itself
            _activateWait?.Unregister(null);
            _activateEvent?.Dispose();
            _singleInstanceMutex?.Dispose();
            _notifyIcon?.Dispose();
            _trayIcon?.Dispose();

            base.OnExit(e);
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

            return true;
        }

        /// <summary>
        /// A second instance signals the event and exits; this instance then opens its overlay
        /// </summary>
        private void ListenForSecondInstance()
        {
            _activateWait = ThreadPool.RegisterWaitForSingleObject(
                _activateEvent!,
                (_, _) => Dispatcher.BeginInvoke(() => _overlaySession?.Open()),
                state: null,
                millisecondsTimeOutInterval: Timeout.Infinite,
                executeOnlyOnce: false);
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
            _overlayWindow?.Hide();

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

        /// <summary>
        /// Registers Ctrl+F8 on the overlay window's HWND, which exists from startup even while the window is hidden.
        /// The registration is removed in WM_DESTROY of that window (see <see cref="HwndHook"/>).
        /// </summary>
        private void RegisterHotKey(MainWindow window)
        {
            const uint VK_F8 = 0x77;  // F8
            const uint MOD_CTRL = 0x0002; // CTRL

            IntPtr hwnd = new WindowInteropHelper(window).EnsureHandle();
            _hotkeySource = HwndSource.FromHwnd(hwnd);
            _hotkeySource.AddHook(HwndHook);

            if (!RegisterHotKey(hwnd, HotkeyId, MOD_CTRL, VK_F8))
            {
                System.Windows.MessageBox.Show("Failed to register hotkey (Ctrl+F8). The application may not work as expected.");
            }
        }

        private void UnregisterHotKey(IntPtr hwnd)
        {
            UnregisterHotKey(hwnd, HotkeyId);
            _hotkeySource?.RemoveHook(HwndHook);
            _hotkeySource = null;
        }

        private IntPtr HwndHook(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            const int WM_DESTROY = 0x0002;
            const int WM_HOTKEY = 0x0312;

            switch (msg)
            {
                case WM_HOTKEY when wParam.ToInt32() == HotkeyId:
                    _overlaySession?.Toggle();
                    handled = true;
                    break;

                // The last point where the HWND is still valid; by Window.Closed and App.OnExit it is gone
                case WM_DESTROY:
                    UnregisterHotKey(hwnd);
                    break;
            }
            return IntPtr.Zero;
        }

        #endregion Hotkey

        #region NotifyIcon

        private NotifyIcon CreateNotifyIcon(Icon icon) => new()
        {
            Icon = icon,
            Visible = true,
            Text = "ScreenSketcher",
            ContextMenuStrip = new()
            {
                Items =
                {
                    new ToolStripMenuItem("Open (CTRL + F8)", null, (s, ev) => _overlaySession?.Open()),
                    new ToolStripMenuItem("Close", null, (s, ev) => Shutdown())
                }
            },
        };

        private void OnNotifyIconMouseDown(object? sender, MouseEventArgs args)
        {
            if (args.Button == MouseButtons.Left)
            {
                _overlaySession?.Open();
            }
        }

        #endregion NotifyIcon
    }
}
