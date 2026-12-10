using ScreenSketcher.ViewModels;
using System.Windows;

namespace ScreenSketcher
{
    /// <summary>
    /// Overlay window. Its lifetime (show, hide, bounds) is owned by <see cref="Overlay.OverlaySession"/>.
    /// </summary>
    internal partial class MainWindow : Window
    {
        private readonly Thickness _chromeBorderThickness;

        public MainWindow(MainWindowViewModel viewModel)
        {
            InitializeComponent();
            DataContext = viewModel;
            _chromeBorderThickness = brdMain.BorderThickness;
        }

        /// <summary>
        /// Shows or hides the drawing-mode border and the toolbox, which must not end up in a screenshot
        /// </summary>
        public void SetChromeVisible(bool visible)
        {
            brdMain.BorderThickness = visible ? _chromeBorderThickness : new Thickness(0);
            brdToolbox.Visibility = visible ? Visibility.Visible : Visibility.Hidden;
        }
    }
}
