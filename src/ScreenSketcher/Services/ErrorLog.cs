using System.IO;

namespace ScreenSketcher.Services
{
    /// <summary>
    /// Appends error details to log file in local application data folder
    /// </summary>
    internal static class ErrorLog
    {
        public static string FilePath { get; } = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ScreenSketcher", "error.log");

        /// <summary>
        /// Write exception with short description of what failed. Never throws.
        /// </summary>
        public static void Write(Exception exception, string context)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
                File.AppendAllText(FilePath, $"[{DateTimeOffset.Now:O}] {context}{Environment.NewLine}{exception}{Environment.NewLine}{Environment.NewLine}");
            }
            catch (Exception)
            {
                // Logging runs inside error handlers, so a logging failure must not raise another error
            }
        }
    }
}
