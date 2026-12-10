using System.Windows;
using System.Windows.Ink;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace ScreenSketcher.Services
{
    /// <summary>
    /// Composes the screenshot and the strokes drawn over it into one image
    /// </summary>
    internal static class SketchRenderer
    {
        /// <summary>
        /// Draws the strokes over the screenshot into a frozen bitmap of the screenshot's pixel size.
        /// The strokes are in device-independent units of the overlay, so they are scaled by the overlay's DPI scale to land on the same pixels.
        /// </summary>
        public static BitmapSource Render(BitmapSource screenshot, StrokeCollection strokes, DpiScale dpi)
        {
            int width = screenshot.PixelWidth;
            int height = screenshot.PixelHeight;

            DrawingVisual visual = new();
            using (DrawingContext context = visual.RenderOpen())
            {
                // At 96 DPI one unit of the visual is one pixel of the bitmap
                context.DrawImage(screenshot, new Rect(0, 0, width, height));
                context.PushTransform(new ScaleTransform(dpi.DpiScaleX, dpi.DpiScaleY));
                strokes.Draw(context);
                context.Pop();
            }

            RenderTargetBitmap image = new(width, height, 96, 96, PixelFormats.Pbgra32);
            image.Render(visual);
            image.Freeze();
            return image;
        }
    }
}
