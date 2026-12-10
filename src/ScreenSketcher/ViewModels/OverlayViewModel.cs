using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ScreenSketcher.Sketching;
using System.Windows.Controls;
using System.Windows.Ink;
using System.Windows.Media;

namespace ScreenSketcher.ViewModels;

/// <summary>
/// Drawing state of the overlay: tool, colour, size, strokes and undo history.
/// The ink settings are derived from the tool, colour and size, so they can never disagree with them.
/// Showing, hiding, copying and saving live in <see cref="Overlay.OverlaySession"/>, the window bounds in <see cref="Views.OverlayWindow"/>.
/// </summary>
internal sealed partial class OverlayViewModel : ObservableObject
{
    public const int MinThickness = 1;
    public const int MaxThickness = 500;
    public const int DefaultThickness = 20;

    // Each wheel notch changes the size by this fraction of it, so a big brush is not slow to resize
    private const double ThicknessStepRatio = 0.1;

    // The highlighter is a flat tip that is narrower and taller than the brush of the same size
    private const double HighlighterTipWidthRatio = 0.5;
    private const double HighlighterTipHeightRatio = 2;

    private const int WheelNotchDelta = 120;

    private readonly StrokeHistory _history;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(DrawingAttributes), nameof(CanvasEditingMode))]
    public partial DrawingTool CurrentTool { get; set; } = DrawingTool.Brush;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(DrawingAttributes))]
    public partial Color CurrentColor { get; set; } = Colors.Red;

    // Only ChangeThickness writes this, and it clamps
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(DrawingAttributes))]
    public partial int DrawingThickness { get; private set; } = DefaultThickness;

    /// <summary>
    /// Set by the view while Shift is held: the brush and the highlighter then draw straight lines.
    /// The canvas does not collect ink in that mode; the view adds each line to <see cref="Strokes"/> itself.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanvasEditingMode))]
    public partial bool IsLineMode { get; set; }

    public StrokeCollection Strokes { get; }

    public InkCanvasEditingMode CanvasEditingMode => CurrentTool switch
    {
        DrawingTool.Eraser => InkCanvasEditingMode.EraseByPoint,
        _ when IsLineMode => InkCanvasEditingMode.None,
        _ => InkCanvasEditingMode.Ink
    };

    /// <summary>
    /// Ink settings for the current tool. While erasing they are not used, so they stay those of the brush.
    /// Strokes are smoothed into curves (FitToCurve) instead of joining the input points with straight lines.
    /// </summary>
    public DrawingAttributes DrawingAttributes => CurrentTool == DrawingTool.Highlighter
        ? new DrawingAttributes
        {
            Color = CurrentColor,
            Width = DrawingThickness * HighlighterTipWidthRatio,
            Height = DrawingThickness * HighlighterTipHeightRatio,
            StylusTip = StylusTip.Rectangle,
            IsHighlighter = true,
            FitToCurve = true
        }
        : new DrawingAttributes
        {
            Color = CurrentColor,
            Width = DrawingThickness,
            Height = DrawingThickness,
            StylusTip = StylusTip.Ellipse,
            IsHighlighter = false,
            FitToCurve = true
        };

    /// <summary>
    /// The eraser is as big as the brush. <see cref="InkCanvas.EraserShape"/> is not a dependency property,
    /// so the view applies this shape itself whenever <see cref="DrawingThickness"/> changes.
    /// </summary>
    public RectangleStylusShape CreateEraserShape() => new(DrawingThickness, DrawingThickness);

    public OverlayViewModel()
    {
        Strokes = [];
        _history = new StrokeHistory(Strokes);
        _history.Changed += (_, _) =>
        {
            UndoCommand.NotifyCanExecuteChanged();
            RedoCommand.NotifyCanExecuteChanged();
        };
        Strokes.StrokesChanged += (_, _) => ClearCommand.NotifyCanExecuteChanged();
    }

    /// <summary>
    /// A pointer gesture on the canvas (a stroke, a straight line, one drag of the eraser) is one undo step: the view calls this when it
    /// starts and <see cref="EndGesture"/> when it ends. Both can be called more than once per gesture.
    /// </summary>
    public void BeginGesture() => _history.BeginGroup();

    public void EndGesture() => _history.EndGroup();

    [RelayCommand(CanExecute = nameof(CanUndo))]
    private void Undo() => _history.Undo();

    private bool CanUndo() => _history.CanUndo;

    [RelayCommand(CanExecute = nameof(CanRedo))]
    private void Redo() => _history.Redo();

    private bool CanRedo() => _history.CanRedo;

    /// <summary>
    /// Removes all strokes as one step, so a misclick on Clear can be undone
    /// </summary>
    [RelayCommand(CanExecute = nameof(CanClear))]
    private void Clear() => Strokes.Clear();

    private bool CanClear() => Strokes.Count != 0;

    /// <summary>
    /// Starts a new drawing after the old one was saved: removes the strokes and forgets the history, so undo cannot bring back the old drawing
    /// </summary>
    public void ResetDrawing()
    {
        Strokes.Clear();
        _history.Clear();
    }

    /// <summary>
    /// Makes the brush bigger or smaller. One wheel notch (Delta 120) is a step of a tenth of the current size,
    /// at least 1, and a touchpad that sends smaller deltas moves proportionally less.
    /// </summary>
    public void ChangeThickness(int wheelDelta)
    {
        double notches = (double)wheelDelta / WheelNotchDelta;
        double step = Math.Max(1, DrawingThickness * ThicknessStepRatio);
        int change = (int)Math.Round(notches * step);
        if (change == 0)
        {
            change = Math.Sign(wheelDelta);
        }

        DrawingThickness = Math.Clamp(DrawingThickness + change, MinThickness, MaxThickness);
    }
}
