using Ookii.Dialogs.Wpf;

namespace ScreenSketcher.Services
{
    /// <summary>
    /// Asks the user where to save the sketch
    /// </summary>
    internal static class SaveDialog
    {
        /// <summary>
        /// Shows the save dialog for a PNG file. Returns the chosen path, or null when the user cancels.
        /// </summary>
        public static string? AskForPngPath()
        {
            VistaSaveFileDialog dialog = new()
            {
                Filter = "PNG image (*.png)|*.png",
                DefaultExt = "png",
                FileName = $"ScreenSketch - {DateTime.Now:yyyy-MM-dd - HH-mm-ss.FFF}",
                AddExtension = true
            };

            return dialog.ShowDialog() == true ? dialog.FileName : null;
        }
    }
}
