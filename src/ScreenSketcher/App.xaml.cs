using ScreenSketcher.Hotkeys;
using ScreenSketcher.Overlay;
using ScreenSketcher.Services;
using ScreenSketcher.ViewModels;
using ScreenSketcher.Views;
using CommunityToolkit.Mvvm.Input;
using H.NotifyIcon;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace ScreenSketcher;

/// <summary>
/// Composition root: wires the overlay, the tray icon and the global hotkey, and cleans up on exit
/// </summary>
public sealed partial class App : Application
{
    // Also used by the installer's AppMutex
    private const string SingleInstanceMutexName = "ScreenSketcher.SingleInstance";
    private const string ActivateEventName = "ScreenSketcher.Activate";
    private Mutex? _singleInstanceMutex;
    private EventWaitHandle? _activateEvent;
    private RegisteredWaitHandle? _activateWait;

    private OverlayWindow? _overlayWindow;
    private OverlaySession? _overlaySession;
    private HotkeyService? _hotkey;
    private TaskbarIcon? _trayIcon;

    protected override void OnStartup(StartupEventArgs e)
    {
        RegisterErrorHandlers();

        base.OnStartup(e);

        if (!TryBecomePrimaryInstance())
        {
            Shutdown();
            return;
        }

        OverlayViewModel viewModel = new();
        _overlayWindow = new OverlayWindow(viewModel);
        _overlaySession = new OverlaySession(_overlayWindow, viewModel);

        _trayIcon = CreateTrayIcon();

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
        _trayIcon?.Dispose();

        base.OnExit(e);
    }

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

        MessageBox.Show(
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
            // The icon is a WPF object bound to the UI thread; the process is about to die, so wait briefly at most
            if (Dispatcher.CheckAccess())
            {
                _trayIcon?.Dispose();
            }
            else
            {
                Dispatcher.Invoke(() => _trayIcon?.Dispose(), DispatcherPriority.Send, CancellationToken.None, TimeSpan.FromSeconds(2));
            }
        }
        catch (Exception)
        {
            // Best effort while the app is already failing
        }
    }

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

            MessageBox.Show(
                $"{reason}\n\nScreen Sketcher keeps running. You can open the drawing overlay from its icon in the notification area.",
                "Screen Sketcher",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
        }
    }

    private TaskbarIcon CreateTrayIcon()
    {
        MenuItem open = new() { Header = $"Open ({HotkeyService.DisplayText})" };
        open.Click += (_, _) => _overlaySession?.Open();

        MenuItem close = new() { Header = "Close" };
        close.Click += (_, _) => Shutdown();

        TaskbarIcon icon = new()
        {
            IconSource = LoadTrayIconFrame(),
            ToolTipText = "ScreenSketcher",
            ContextMenu = new ContextMenu { Items = { open, close } },
            LeftClickCommand = new RelayCommand(() => _overlaySession?.Open()),
            NoLeftClickDelay = true,
        };

        // There is no visible window that would create the icon, and efficiency mode would throttle the overlay
        icon.ForceCreate(enablesEfficiencyMode: false);
        return icon;
    }

    /// <summary>
    /// The ico holds several sizes; hand the tray the frame that fits the small icon size at the current DPI,
    /// so Windows does not have to scale a larger one
    /// </summary>
    private BitmapFrame LoadTrayIconFrame()
    {
        BitmapDecoder decoder = BitmapDecoder.Create(
            new Uri("pack://application:,,,/Resources/Icons/Icon.ico"),
            BitmapCreateOptions.None,
            BitmapCacheOption.OnLoad);

        double pixels = SystemParameters.SmallIconWidth * VisualTreeHelper.GetDpi(_overlayWindow!).DpiScaleX;

        return decoder.Frames.OrderBy(frame => frame.PixelWidth).FirstOrDefault(frame => frame.PixelWidth >= pixels - 0.5)
            ?? decoder.Frames[^1];
    }
}
