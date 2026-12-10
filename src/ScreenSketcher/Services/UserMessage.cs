using System.Windows;

namespace ScreenSketcher.Services;

/// <summary>
/// Message boxes with the app's caption. Texts are for the user; technical details belong in the <see cref="ErrorLog"/>.
/// </summary>
internal static class UserMessage
{
    private const string Caption = "ScreenSketcher";

    /// <param name="owner">The window the box belongs to, or null when no window is showing</param>
    public static void Show(Window? owner, string text, MessageBoxImage icon)
    {
        if (owner is null)
        {
            MessageBox.Show(text, Caption, MessageBoxButton.OK, icon);
        }
        else
        {
            MessageBox.Show(owner, text, Caption, MessageBoxButton.OK, icon);
        }
    }

    /// <summary>
    /// The sentence that sends the user to the log
    /// </summary>
    public static string LogHint => $"Details were written to:\n{ErrorLog.FilePath}";
}
