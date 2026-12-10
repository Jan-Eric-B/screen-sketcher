using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ScreenSketcher.Enums;
using ScreenSketcher.Sketching;
using System.Windows.Controls;
using System.Windows.Ink;
using System.Windows.Input;
using System.Windows.Media;

namespace ScreenSketcher.ViewModels
{
    /// <summary>
    /// Drawing state of the overlay: tool, colour, size, strokes and undo history.
    /// Window mechanics (showing, hiding, bounds, saving) live in <see cref="Overlay.OverlaySession"/>.
    /// </summary>
    internal class MainWindowViewModel : ObservableObject
    {
        #region Properties

        private int _drawingThickness = 20;

        public int DrawingThickness
        {
            get => _drawingThickness;
            set
            {
                if (SetProperty(ref _drawingThickness, Math.Max(1, Math.Min(500, value))))
                {
                    UpdateDrawingAttributes();
                    if (CurrentTool == DrawingTool.Eraser)
                    {
                        EraserShape = new RectangleStylusShape(DrawingThickness, DrawingThickness);
                    }
                }
            }
        }

        private System.Windows.Media.Color _currentColor = Colors.Red;

        public System.Windows.Media.Color CurrentColor
        {
            get => _currentColor;
            set
            {
                if (SetProperty(ref _currentColor, value))
                {
                    UpdateDrawingAttributes();
                }
            }
        }

        private DrawingAttributes? _drawingAttributes;

        public DrawingAttributes? DrawingAttributes
        {
            get => _drawingAttributes;
            private set => SetProperty(ref _drawingAttributes, value);
        }

        public StrokeCollection Strokes { get; }

        private readonly StrokeHistory _history;

        private DrawingTool _currentTool = DrawingTool.Brush;

        public DrawingTool CurrentTool
        {
            get => _currentTool;
            set
            {
                if (SetProperty(ref _currentTool, value))
                {
                    UpdateDrawingAttributes();
                    OnPropertyChanged(nameof(CanvasEditingMode));
                }
            }
        }

        private InkCanvasEditingMode _canvasEditingMode = InkCanvasEditingMode.Ink;

        public InkCanvasEditingMode CanvasEditingMode
        {
            get => _canvasEditingMode;
            set => SetProperty(ref _canvasEditingMode, value);
        }

        private RectangleStylusShape _eraserShape = new(20, 20);

        public RectangleStylusShape EraserShape
        {
            get => _eraserShape;
            set
            {
                _eraserShape = value;
                UpdateDrawingAttributes();
                OnPropertyChanged(nameof(EraserShape));
            }
        }

        #endregion Properties

        #region Commands

        public RelayCommand? ResetCommand { get; private set; }

        public RelayCommand? BeginGestureCommand { get; private set; }
        public RelayCommand? EndGestureCommand { get; private set; }
        public RelayCommand? UndoCommand { get; private set; }
        public RelayCommand? RedoCommand { get; private set; }

        public RelayCommand<MouseWheelEventArgs>? MouseWheelCommand { get; private set; }

        public RelayCommand<DrawingTool>? OnToolSelected { get; private set; }

        #endregion Commands

        #region Constructor

        public MainWindowViewModel()
        {
            Strokes = [];
            _history = new StrokeHistory(Strokes);
            InitializeCommands();
            InitializeTools();
        }

        private void InitializeCommands()
        {
            // [CTRL + N] Reset Drawing
            ResetCommand = new RelayCommand(ResetDrawing);

            // A pointer gesture on the canvas (a stroke, one drag of the eraser) is one undo step
            BeginGestureCommand = new RelayCommand(_history.BeginGroup);
            EndGestureCommand = new RelayCommand(_history.EndGroup);

            UndoCommand = new RelayCommand(_history.Undo, () => _history.CanUndo);
            RedoCommand = new RelayCommand(_history.Redo, () => _history.CanRedo);
            _history.Changed += (_, _) =>
            {
                UndoCommand.NotifyCanExecuteChanged();
                RedoCommand.NotifyCanExecuteChanged();
            };

            // Control Brush Size
            MouseWheelCommand = new RelayCommand<MouseWheelEventArgs>(HandleMouseWheelScrolled);

            OnToolSelected = new RelayCommand<DrawingTool>(tool => CurrentTool = tool);
        }

        private void InitializeTools()
        {
            UpdateDrawingAttributes();
            EraserShape = new RectangleStylusShape(DrawingThickness, DrawingThickness);
        }

        #endregion Constructor

        #region Methods

        private void UpdateDrawingAttributes()
        {
            switch (CurrentTool)
            {
                case DrawingTool.Brush:
                    CanvasEditingMode = InkCanvasEditingMode.Ink;
                    DrawingAttributes = new DrawingAttributes
                    {
                        Color = CurrentColor,
                        Width = DrawingThickness,
                        Height = DrawingThickness,
                        StylusTip = StylusTip.Ellipse,
                        IsHighlighter = false
                    };
                    break;

                case DrawingTool.Highlighter:
                    CanvasEditingMode = InkCanvasEditingMode.Ink;
                    DrawingAttributes = new DrawingAttributes
                    {
                        Color = CurrentColor,
                        Width = DrawingThickness * 0.5,
                        Height = DrawingThickness * 2,
                        StylusTip = StylusTip.Rectangle,
                        IsHighlighter = false
                    };
                    break;

                case DrawingTool.Eraser:
                    CanvasEditingMode = InkCanvasEditingMode.EraseByPoint;
                    break;
            }
            OnPropertyChanged(nameof(DrawingAttributes));
        }

        /// <summary>
        /// Starts a new drawing: removes the strokes and forgets the history, so undo cannot bring back the old drawing
        /// </summary>
        public void ResetDrawing()
        {
            Strokes.Clear();
            _history.Clear();
        }

        private void HandleMouseWheelScrolled(MouseWheelEventArgs? args)
        {
            if (args is null)
            {
                return;
            }

            // Increases and decreases drawing thickness
            if (Keyboard.Modifiers == ModifierKeys.Control)
            {
                if (args.Delta > 0)
                {
                    DrawingThickness = Math.Min(500, DrawingThickness + 1);
                }
                else
                {
                    DrawingThickness = Math.Max(5, DrawingThickness - 1);
                }
            }
        }

        #endregion Methods
    }
}
