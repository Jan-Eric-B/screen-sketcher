using ScreenSketcher.ViewModels;
using System.ComponentModel;
using System.Windows;
using System.Windows.Input;

namespace ScreenSketcher
{
    /// <summary>
    /// Overlay window. Its lifetime (show, hide, bounds) is owned by <see cref="Overlay.OverlaySession"/>.
    /// </summary>
    internal partial class MainWindow : Window
    {
        private readonly MainWindowViewModel _viewModel;
        private readonly Thickness _chromeBorderThickness;

        public MainWindow(MainWindowViewModel viewModel)
        {
            InitializeComponent();
            _viewModel = viewModel;
            DataContext = viewModel;
            _chromeBorderThickness = brdMain.BorderThickness;

            // InkCanvas.EraserShape is not a dependency property, so it cannot be bound.
            // The canvas picks up a new shape for the next erase gesture and updates its eraser cursor itself.
            ikcMain.EraserShape = viewModel.CreateEraserShape();
            viewModel.PropertyChanged += OnViewModelPropertyChanged;
        }

        private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(MainWindowViewModel.DrawingThickness))
            {
                ikcMain.EraserShape = _viewModel.CreateEraserShape();
            }
        }

        // Ctrl + wheel changes the size of the brush
        private void InkCanvas_MouseWheel(object sender, MouseWheelEventArgs e)
        {
            if (Keyboard.Modifiers == ModifierKeys.Control)
            {
                _viewModel.ChangeThickness(e.Delta);
            }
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
