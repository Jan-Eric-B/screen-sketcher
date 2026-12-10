using Microsoft.Win32;

namespace ScreenSketcher.Services;

/// <summary>
/// Starts the app when the user signs in, through a value in the per-user Run key.
/// The installer's "start with Windows" task writes the same value (keep the name in sync with setup/setup.iss).
/// </summary>
internal static class Autostart
{
    private const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ValueName = "ScreenSketcher";

    public static bool IsEnabled
    {
        get
        {
            using RegistryKey? key = Registry.CurrentUser.OpenSubKey(RunKeyPath);
            return key?.GetValue(ValueName) is not null;
        }
    }

    /// <exception cref="InvalidOperationException">The path of the running exe is unknown</exception>
    /// <exception cref="UnauthorizedAccessException">The registry refuses the change</exception>
    public static void SetEnabled(bool enabled)
    {
        using RegistryKey key = Registry.CurrentUser.CreateSubKey(RunKeyPath);

        if (enabled)
        {
            string exePath = Environment.ProcessPath ?? throw new InvalidOperationException("The path of the running exe is unknown.");
            key.SetValue(ValueName, $"\"{exePath}\"", RegistryValueKind.String);
        }
        else
        {
            key.DeleteValue(ValueName, throwOnMissingValue: false);
        }
    }
}
