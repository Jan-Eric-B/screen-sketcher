using Microsoft.Win32;
using System.IO;
using System.Windows;
using System.Windows.Media.Imaging;

namespace ScreenSketcher.Services;

/// <summary>
/// Saves the sketch as a PNG file where the user chooses. The dialog starts in the folder of the last save during this run of the app,
/// or in Pictures\ScreenSketcher the first time. Nothing is stored between runs.
/// </summary>
internal static class SketchFile
{
    private static string? s_lastFolder;

    /// <summary>
    /// Asks where to save and writes the image there as a PNG. Returns the path, or null when the user cancels.
    /// The file is encoded and written on a background thread, so the UI stays responsive; the image must be frozen.
    /// Throws when the file cannot be written.
    /// </summary>
    public static async Task<string?> SaveAsync(Window owner, BitmapSource image)
    {
        string? path = AskForPath(owner);
        if (path is null)
            return null;

        await Task.Run(() => WritePng(path, image));
        return path;
    }

    private static string? AskForPath(Window owner)
    {
        string fileName = $"ScreenSketch_{DateTime.Now:yyyy-MM-dd_HH-mm-ss}.png";

        SaveFileDialog dialog = new()
        {
            Filter = "PNG image (*.png)|*.png",
            DefaultExt = "png",
            AddExtension = true,

            // InitialDirectory always opens the dialog in that folder; DefaultDirectory would only be used
            // when Windows remembers no folder from an earlier save in this app
            InitialDirectory = StartFolder(),
            FileName = fileName
        };

        if (dialog.ShowDialog(owner) != true)
            return null;

        s_lastFolder = Path.GetDirectoryName(dialog.FileName);
        return dialog.FileName;
    }

    private static void WritePng(string path, BitmapSource image)
    {
        PngBitmapEncoder encoder = new();
        encoder.Frames.Add(BitmapFrame.Create(image));

        // Writes a temporary file next to the target and replaces the target only once it is complete,
        // so a failed write never destroys the file the user chose to replace
        string tempPath = path + ".tmp";
        try
        {
            using (FileStream stream = new(tempPath, FileMode.Create))
            {
                encoder.Save(stream);
            }
            File.Move(tempPath, path, overwrite: true);
        }
        catch
        {
            // Cleaning up must not hide the error that made the save fail
            try { File.Delete(tempPath); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
            throw;
        }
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
