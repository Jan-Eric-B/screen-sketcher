using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ScreenSketcher.Enums;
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

        private readonly Stack<StrokeCollection> _undoStack = new();
        private readonly Stack<StrokeCollection> _redoStack = new();
        public StrokeCollection Strokes { get; } = [];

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

        public RelayCommand<InkCanvasStrokeCollectedEventArgs>? StrokeCollectedCommand { get; private set; }
        public RelayCommand? UndoCommand { get; private set; }
        public RelayCommand? RedoCommand { get; private set; }

        public RelayCommand<MouseWheelEventArgs>? MouseWheelCommand { get; private set; }

        public RelayCommand<DrawingTool>? OnToolSelected { get; private set; }

        #endregion Commands

        #region Constructor

        public MainWindowViewModel()
        {
            InitializeCommands();
            InitializeTools();
        }

        private void InitializeCommands()
        {
            // [CTRL + N] Reset Drawing
            ResetCommand = new RelayCommand(ResetDrawing);

            StrokeCollectedCommand = new RelayCommand<InkCanvasStrokeCollectedEventArgs>(OnStrokeCollected);
            UndoCommand = new RelayCommand(Undo, () => _undoStack.Count != 0);
            RedoCommand = new RelayCommand(Redo, () => _redoStack.Count != 0);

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

        public void ResetDrawing()
        {
            Strokes.Clear();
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

        #region Undo/Redo Functions

        private void Undo()
        {
            if (_undoStack.Count == 0)
                return;

            // Save current for redo
            _redoStack.Push(new StrokeCollection(Strokes));

            // Restore previous
            Strokes.Clear();
            foreach (Stroke stroke in _undoStack.Pop())
            {
                Strokes.Add(stroke);
            }
        }

        private void Redo()
        {
            if (_redoStack.Count == 0)
                return;

            // Save current
            _undoStack.Push(new StrokeCollection(Strokes));

            // Restore undone state
            Strokes.Clear();
            foreach (Stroke stroke in _redoStack.Pop())
            {
                Strokes.Add(stroke);
            }
        }

        private void OnStrokeCollected(InkCanvasStrokeCollectedEventArgs? e)
        {
            _undoStack.Push(new StrokeCollection(Strokes.Take(Strokes.Count - 1)));
            _redoStack.Clear();
        }

        #endregion Undo/Redo Functions

        #endregion Methods
    }
}
