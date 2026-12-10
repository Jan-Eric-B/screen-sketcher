using CommunityToolkit.Mvvm.Input;
using H.NotifyIcon;
using H.NotifyIcon.Core;
using ScreenSketcher.Hotkeys;
using ScreenSketcher.Services;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Imaging;

namespace ScreenSketcher.Tray;

/// <summary>
/// The icon in the notification area: a menu (Draw, Start with Windows, Exit), a left click that opens the overlay,
/// and the notifications that confirm a save or a copy. Must be used on the UI thread.
/// </summary>
internal sealed partial class AppTrayIcon : IDisposable
{
    private const string Title = "ScreenSketcher";
    private const int SM_CXSMICON = 49;

    private readonly TaskbarIcon _icon;

    // The file the last notification is about; clicking the notification shows it in Explorer. Null for notifications without a file.
    private string? _notifiedFile;

    /// <param name="openOverlay">Opens the drawing overlay, from the menu or a left click</param>
    /// <param name="exit">Ends the app</param>
    public AppTrayIcon(Action openOverlay, Action exit)
    {
        MenuItem draw = new() { Header = $"Draw ({HotkeyService.DisplayText})" };
        draw.Click += (_, _) => openOverlay();

        MenuItem startWithWindows = new() { Header = "Start with Windows", IsCheckable = true };
        startWithWindows.Click += (_, _) => ToggleAutostart(startWithWindows);

        MenuItem exitItem = new() { Header = "Exit" };
        exitItem.Click += (_, _) => exit();

        ContextMenu menu = new() { Items = { draw, startWithWindows, new Separator(), exitItem } };

        // The installer can change the setting too, so read it each time the menu opens
        menu.Opened += (_, _) => startWithWindows.IsChecked = ReadAutostart();

        _icon = new TaskbarIcon
        {
            IconSource = LoadIconFrame(),
            ToolTipText = $"ScreenSketcher - {HotkeyService.DisplayText} to draw",
            ContextMenu = menu,

            // Runs on the release of the button, without waiting for a possible double click
            LeftClickCommand = new RelayCommand(openOverlay),
            NoLeftClickDelay = true,
        };
        _icon.TrayBalloonTipClicked += (_, _) => ShowNotifiedFileInExplorer();

        // There is no visible window that would create the icon, and efficiency mode would throttle the overlay
        _icon.ForceCreate(enablesEfficiencyMode: false);
    }

    public void NotifySaved(string path)
    {
        Notify($"Saved to {Path.GetFileName(path)}", path);
    }

    public void NotifyCopied()
    {
        Notify("Copied to the clipboard", file: null);
    }

    public void Dispose() => _icon.Dispose();

    /// <summary>
    /// A notification only confirms what the user just did, so a failure to show it must never disturb that
    /// </summary>
    private void Notify(string message, string? file)
    {
        try
        {
            _notifiedFile = file;
            _icon.ShowNotification(Title, message, NotificationIcon.Info, sound: false, respectQuietTime: false);
        }
        catch (Exception ex)
        {
            ErrorLog.Write(ex, "Showing a notification failed");
        }
    }

    private void ShowNotifiedFileInExplorer()
    {
        if (_notifiedFile is null)
            return;

        try
        {
            // The full path: a bare name makes CreateProcess look in the app folder and the current directory first
            string explorerPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe");
            using Process? explorer = Process.Start(explorerPath, $"/select,\"{_notifiedFile}\"");
        }
        catch (Exception ex)
        {
            ErrorLog.Write(ex, "Showing the saved file in Explorer failed");
        }
    }

    private static bool ReadAutostart()
    {
        try
        {
            return Autostart.IsEnabled;
        }
        catch (Exception ex)
        {
            ErrorLog.Write(ex, "Reading the Start with Windows setting failed");
            return false;
        }
    }

    private static void ToggleAutostart(MenuItem item)
    {
        // A checkable item has already flipped itself; this is the state the user asked for
        bool wanted = item.IsChecked;

        try
        {
            Autostart.SetEnabled(wanted);
        }
        catch (Exception ex)
        {
            item.IsChecked = !wanted;
            ErrorLog.Write(ex, "Changing the Start with Windows setting failed");
            UserMessage.Show(null, $"The Start with Windows setting could not be changed.\n\n{UserMessage.LogHint}", MessageBoxImage.Warning);
        }
    }

    /// <summary>
    /// The ico holds several sizes; hand the tray the frame that fits the small icon size at the system DPI,
    /// so Windows does not have to scale a larger one
    /// </summary>
    private static BitmapFrame LoadIconFrame()
    {
        BitmapDecoder decoder = BitmapDecoder.Create(
            new Uri("pack://application:,,,/Resources/Icons/Icon.ico"),
            BitmapCreateOptions.None,
            BitmapCacheOption.OnLoad);

        // In physical pixels at the system DPI, which is what a per-monitor aware process gets from GetSystemMetrics
        // and what the taskbar of the primary monitor uses
        int pixels = GetSystemMetrics(SM_CXSMICON);

        return decoder.Frames.OrderBy(frame => frame.PixelWidth).FirstOrDefault(frame => frame.PixelWidth >= pixels)
            ?? decoder.Frames[^1];
    }

    [LibraryImport("user32.dll")]
    private static partial int GetSystemMetrics(int index);
}
