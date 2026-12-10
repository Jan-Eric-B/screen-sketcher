using Ookii.Dialogs.Wpf;
using System.IO;
using System.Windows;

namespace ScreenSketcher.Services;

/// <summary>
/// Asks the user where to save the sketch. Starts in the folder of the last save during this run of the app,
/// or in Pictures\ScreenSketcher the first time. Nothing is stored between runs.
/// </summary>
internal static class SaveDialog
{
    private static string? s_lastFolder;

    /// <summary>
    /// Shows the save dialog for a PNG file. Returns the chosen path, or null when the user cancels.
    /// </summary>
    public static string? AskForPngPath(Window owner)
    {
        string fileName = $"ScreenSketch_{DateTime.Now:yyyy-MM-dd_HH-mm-ss}.png";

        VistaSaveFileDialog dialog = new()
        {
            Filter = "PNG image (*.png)|*.png",
            DefaultExt = "png",

            // A full path makes the dialog open in that folder. InitialDirectory would only be a default
            // that Windows overrides with the folder it remembers from the last time.
            FileName = Path.Combine(StartFolder(), fileName),
            AddExtension = true
        };

        if (dialog.ShowDialog(owner) != true)
            return null;

        s_lastFolder = Path.GetDirectoryName(dialog.FileName);
        return dialog.FileName;
    }

    /// <summary>
    /// The folder to start in; empty (the dialog's own default) when the Pictures folder is not available
    /// </summary>
    private static string StartFolder()
    {
        if (s_lastFolder is not null && Directory.Exists(s_lastFolder))
            return s_lastFolder;

        string pictures = Environment.GetFolderPath(Environment.SpecialFolder.MyPictures);
        if (pictures.Length == 0)
            return string.Empty;

        string folder = Path.Combine(pictures, "ScreenSketcher");
        try
        {
            Directory.CreateDirectory(folder);
            return folder;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            ErrorLog.Write(ex, $"Creating the default save folder {folder} failed");
            return pictures;
        }
    }
}
