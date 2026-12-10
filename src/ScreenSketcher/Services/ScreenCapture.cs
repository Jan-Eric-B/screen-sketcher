using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media.Imaging;

namespace ScreenSketcher.Services
{
    /// <summary>
    /// A screenshot of one monitor and where that monitor is on the virtual screen, in physical pixels
    /// </summary>
    internal sealed record Screenshot(BitmapSource Image, Int32Rect Bounds);

    /// <summary>
    /// Captures a monitor with GDI. The process is per-monitor DPI aware (app.manifest), so all coordinates are physical pixels.
    /// Throws <see cref="Win32Exception"/> when a Win32 call fails.
    /// </summary>
    internal static partial class ScreenCapture
    {
        private const int SRCCOPY = 0x00CC0020;

        // Includes layered windows of other applications in the copy
        private const int CAPTUREBLT = 0x40000000;

        private const uint MONITOR_DEFAULTTONEAREST = 2;

        /// <summary>
        /// Captures the whole monitor the mouse pointer is on
        /// </summary>
        public static Screenshot CaptureMonitorUnderCursor()
        {
            Int32Rect bounds = GetMonitorUnderCursor();
            return new Screenshot(Capture(bounds), bounds);
        }

        private static Int32Rect GetMonitorUnderCursor()
        {
            if (!GetCursorPos(out POINT cursor))
                throw LastError(nameof(GetCursorPos));

            IntPtr monitor = MonitorFromPoint(cursor, MONITOR_DEFAULTTONEAREST);
            MONITORINFO info = new() { cbSize = Marshal.SizeOf<MONITORINFO>() };
            if (!GetMonitorInfo(monitor, ref info))
                throw LastError(nameof(GetMonitorInfo));

            RECT rect = info.rcMonitor;
            return new Int32Rect(rect.left, rect.top, rect.right - rect.left, rect.bottom - rect.top);
        }

        /// <summary>
        /// Copies the given rectangle of the screen into a frozen bitmap
        /// </summary>
        private static BitmapSource Capture(Int32Rect bounds)
        {
            IntPtr screenDC = IntPtr.Zero;
            IntPtr memoryDC = IntPtr.Zero;
            IntPtr bitmap = IntPtr.Zero;
            IntPtr previousBitmap = IntPtr.Zero;

            try
            {
                screenDC = GetDC(IntPtr.Zero);
                if (screenDC == IntPtr.Zero)
                    throw LastError(nameof(GetDC));

                memoryDC = CreateCompatibleDC(screenDC);
                if (memoryDC == IntPtr.Zero)
                    throw LastError(nameof(CreateCompatibleDC));

                bitmap = CreateCompatibleBitmap(screenDC, bounds.Width, bounds.Height);
                if (bitmap == IntPtr.Zero)
                    throw LastError(nameof(CreateCompatibleBitmap));

                previousBitmap = SelectObject(memoryDC, bitmap);
                if (previousBitmap == IntPtr.Zero)
                    throw LastError(nameof(SelectObject));

                if (!BitBlt(memoryDC, 0, 0, bounds.Width, bounds.Height, screenDC, bounds.X, bounds.Y, SRCCOPY | CAPTUREBLT))
                    throw LastError(nameof(BitBlt));

                // The bitmap must not be selected into a DC while it is read
                SelectObject(memoryDC, previousBitmap);
                previousBitmap = IntPtr.Zero;

                BitmapSource image = Imaging.CreateBitmapSourceFromHBitmap(bitmap, IntPtr.Zero, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
                image.Freeze();
                return image;
            }
            finally
            {
                if (previousBitmap != IntPtr.Zero)
                    SelectObject(memoryDC, previousBitmap);
                if (bitmap != IntPtr.Zero)
                    DeleteObject(bitmap);
                if (memoryDC != IntPtr.Zero)
                    DeleteDC(memoryDC);
                if (screenDC != IntPtr.Zero)
                    ReleaseDC(IntPtr.Zero, screenDC);
            }
        }

        private static Win32Exception LastError(string function)
        {
            int error = Marshal.GetLastPInvokeError();
            return new Win32Exception(error, $"{function} failed (error {error}).");
        }

        #region Win32

        [StructLayout(LayoutKind.Sequential)]
        private struct POINT
        {
            public int x;
            public int y;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct RECT
        {
            public int left;
            public int top;
            public int right;
            public int bottom;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct MONITORINFO
        {
            public int cbSize;
            public RECT rcMonitor;
            public RECT rcWork;
            public uint dwFlags;
        }

        [LibraryImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static partial bool GetCursorPos(out POINT point);

        // Never fails with MONITOR_DEFAULTTONEAREST
        [LibraryImport("user32.dll")]
        private static partial IntPtr MonitorFromPoint(POINT point, uint flags);

        [LibraryImport("user32.dll", EntryPoint = "GetMonitorInfoW", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static partial bool GetMonitorInfo(IntPtr monitor, ref MONITORINFO info);

        [LibraryImport("user32.dll", SetLastError = true)]
        private static partial IntPtr GetDC(IntPtr hWnd);

        [LibraryImport("user32.dll")]
        private static partial int ReleaseDC(IntPtr hWnd, IntPtr hDC);

        [LibraryImport("gdi32.dll", SetLastError = true)]
        private static partial IntPtr CreateCompatibleDC(IntPtr hdc);

        [LibraryImport("gdi32.dll", SetLastError = true)]
        private static partial IntPtr CreateCompatibleBitmap(IntPtr hdc, int width, int height);

        [LibraryImport("gdi32.dll", SetLastError = true)]
        private static partial IntPtr SelectObject(IntPtr hdc, IntPtr gdiObject);

        [LibraryImport("gdi32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static partial bool BitBlt(
            IntPtr hdcDest, int xDest, int yDest, int width, int height,
            IntPtr hdcSource, int xSource, int ySource, int rop);

        [LibraryImport("gdi32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static partial bool DeleteObject(IntPtr gdiObject);

        [LibraryImport("gdi32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static partial bool DeleteDC(IntPtr hdc);

        #endregion Win32
    }
}
