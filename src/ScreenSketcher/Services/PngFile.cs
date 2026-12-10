using System.IO;
using System.Windows.Media.Imaging;

namespace ScreenSketcher.Services
{
    /// <summary>
    /// Writes images as PNG files
    /// </summary>
    internal static class PngFile
    {
        /// <summary>
        /// Encodes and writes the image on a background thread, so the UI stays responsive. The image must be frozen.
        /// Throws when the file cannot be written.
        /// </summary>
        public static Task WriteAsync(string path, BitmapSource image) => Task.Run(() =>
        {
            PngBitmapEncoder encoder = new();
            encoder.Frames.Add(BitmapFrame.Create(image));

            using FileStream stream = new(path, FileMode.Create);
            encoder.Save(stream);
        });
    }
}
