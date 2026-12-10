using System.Windows.Ink;

namespace ScreenSketcher.Sketching
{
    /// <summary>
    /// Undo/redo for a <see cref="StrokeCollection"/>, recorded from its <see cref="StrokeCollection.StrokesChanged"/> event.
    /// Every change to the collection (drawing, point erasing, clearing) is recorded as the strokes it added and removed,
    /// so the history needs no knowledge of which tool produced the change.
    /// </summary>
    internal sealed class StrokeHistory
    {
        /// <summary>
        /// Most steps that can be undone. Older steps are dropped, so the history does not grow for as long as the app sits in the tray.
        /// </summary>
        public const int MaxSteps = 100;

        private sealed record Change(StrokeCollection Added, StrokeCollection Removed);

        private readonly StrokeCollection _strokes;

        // One step is the list of changes made by one user action, in the order they happened
        private readonly List<List<Change>> _undoSteps = [];
        private readonly Stack<List<Change>> _redoSteps = new();
        private List<Change>? _openGroup;
        private bool _isApplying;

        public StrokeHistory(StrokeCollection strokes)
        {
            _strokes = strokes;
            _strokes.StrokesChanged += OnStrokesChanged;
        }

        public bool CanUndo => _undoSteps.Count != 0;

        public bool CanRedo => _redoSteps.Count != 0;

        /// <summary>
        /// Raised when <see cref="CanUndo"/> or <see cref="CanRedo"/> may have changed
        /// </summary>
        public event EventHandler? Changed;

        /// <summary>
        /// Starts collecting all changes into one undo step until <see cref="EndGroup"/>.
        /// Point erasing changes the collection once per pointer move, but the user did one thing by dragging the eraser.
        /// Calling it while a group is open has no effect.
        /// </summary>
        public void BeginGroup() => _openGroup ??= [];

        /// <summary>
        /// Ends the group started by <see cref="BeginGroup"/>. Calling it without an open group has no effect.
        /// </summary>
        public void EndGroup()
        {
            if (_openGroup is null)
                return;

            List<Change> group = _openGroup;
            _openGroup = null;

            if (group.Count != 0)
            {
                PushUndoStep(group);
                Changed?.Invoke(this, EventArgs.Empty);
            }
        }

        public void Undo()
        {
            EndGroup();
            if (!CanUndo)
                return;

            List<Change> step = _undoSteps[^1];
            _undoSteps.RemoveAt(_undoSteps.Count - 1);

            _isApplying = true;
            try
            {
                for (int i = step.Count - 1; i >= 0; i--)
                {
                    Change change = step[i];
                    _strokes.Remove(change.Added);
                    _strokes.Add(change.Removed);
                }
            }
            finally
            {
                _isApplying = false;
            }

            _redoSteps.Push(step);
            Changed?.Invoke(this, EventArgs.Empty);
        }

        public void Redo()
        {
            EndGroup();
            if (!CanRedo)
                return;

            List<Change> step = _redoSteps.Pop();

            _isApplying = true;
            try
            {
                foreach (Change change in step)
                {
                    _strokes.Remove(change.Removed);
                    _strokes.Add(change.Added);
                }
            }
            finally
            {
                _isApplying = false;
            }

            _undoSteps.Add(step);
            Changed?.Invoke(this, EventArgs.Empty);
        }

        /// <summary>
        /// Forgets all steps without touching the strokes
        /// </summary>
        public void Clear()
        {
            _openGroup = null;
            _undoSteps.Clear();
            _redoSteps.Clear();
            Changed?.Invoke(this, EventArgs.Empty);
        }

        private void OnStrokesChanged(object sender, StrokeCollectionChangedEventArgs e)
        {
            // Undo and redo change the collection themselves
            if (_isApplying)
                return;

            if (e.Added.Count == 0 && e.Removed.Count == 0)
                return;

            // The event's collections are not ours, so keep copies
            Change change = new(new StrokeCollection(e.Added), new StrokeCollection(e.Removed));

            if (_openGroup is not null)
            {
                _openGroup.Add(change);
                return;
            }

            PushUndoStep([change]);
            Changed?.Invoke(this, EventArgs.Empty);
        }

        private void PushUndoStep(List<Change> step)
        {
            // A new action ends the redo chain
            _redoSteps.Clear();

            _undoSteps.Add(step);
            if (_undoSteps.Count > MaxSteps)
            {
                _undoSteps.RemoveAt(0);
            }
        }
    }
}
