using ScreenSketcher.Hotkeys;
using ScreenSketcher.Overlay;
using ScreenSketcher.Services;
using ScreenSketcher.ViewModels;
using System.ComponentModel;
using System.IO;
using System.Windows;
using System.Windows.Threading;

namespace ScreenSketcher
{
    /// <summary>
    /// Composition root: wires the overlay, the tray icon and the global hotkey, and cleans up on exit
    /// </summary>
    public partial class App : System.Windows.Application
    {
        // Also used by the installer's AppMutex
        private const string SingleInstanceMutexName = "ScreenSketcher.SingleInstance";
        private const string ActivateEventName = "ScreenSketcher.Activate";
        private Mutex? _singleInstanceMutex;
        private EventWaitHandle? _activateEvent;
        private RegisteredWaitHandle? _activateWait;

        private MainWindow? _overlayWindow;
        private OverlaySession? _overlaySession;
        private HotkeyService? _hotkey;
        private Icon? _trayIcon;
        private NotifyIcon? _notifyIcon;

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

            RegisterHotkey();
            ListenForSecondInstance();
        }

        protected override void OnExit(ExitEventArgs e)
        {
            // The overlay window is already closed here and its HwndSource belongs to WPF,
            // so only release what the App created itself
            _hotkey?.Dispose();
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
        /// Registers the global hotkey. If that fails the app keeps running: the overlay can still be opened from the tray icon.
        /// </summary>
        private void RegisterHotkey()
        {
            _hotkey = new HotkeyService(() => _overlaySession?.Toggle());

            try
            {
                _hotkey.Register();
            }
            catch (Win32Exception ex)
            {
                ErrorLog.Write(ex, $"Registering the hotkey {HotkeyService.DisplayText} failed");

                string reason = ex.NativeErrorCode == HotkeyService.ERROR_HOTKEY_ALREADY_REGISTERED
                    ? $"Another application already uses {HotkeyService.DisplayText}."
                    : $"{HotkeyService.DisplayText} could not be set up as a shortcut.\n\nDetails were written to:\n{ErrorLog.FilePath}";

                System.Windows.MessageBox.Show(
                    $"{reason}\n\nScreen Sketcher keeps running. You can open the drawing overlay from its icon in the notification area.",
                    "Screen Sketcher",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
            }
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
                    new ToolStripMenuItem($"Open ({HotkeyService.DisplayText})", null, (s, ev) => _overlaySession?.Open()),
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
