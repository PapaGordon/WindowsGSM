// Made by PapaGordon
using System;
using System.Collections.Generic;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using ICSharpCode.AvalonEdit;
using ICSharpCode.AvalonEdit.Document;
using ICSharpCode.AvalonEdit.Editing;
using ICSharpCode.AvalonEdit.Rendering;

namespace WindowsGSM.Functions
{
    /// <summary>
    /// Shows console lines. New lines are appended and old ones cut off at the top, the text is never replaced as a whole.
    /// At the bottom the view moves along with the output. After scrolling up it stays where it is.
    /// Every line has the color of its kind, and a sign in front of it so the color is not the only hint.
    /// </summary>
    public class ConsoleView
    {
        // Old lines are removed in one go, so the text is cut only now and then
        private const int SpareLines = 100;

        private readonly TextEditor _box;
        private readonly List<ConsoleKind> _kinds = new List<ConsoleKind>();
        private readonly List<ConsoleKind> _newKinds = new List<ConsoleKind>();
        private readonly List<bool> _parts = new List<bool>();
        private readonly List<bool> _newParts = new List<bool>();
        private ConsoleLines _source;
        private long _next;
        private int _clears;
        private bool _follow = true;
        private bool _autoScroll = true;
        private bool _busy;
        private int _byHandAt = Environment.TickCount - 60000;
        private string _search = string.Empty;
        private string _shownSearch = string.Empty;

        public ConsoleView(TextEditor box)
        {
            _box = box;
            _box.AddHandler(ScrollViewer.ScrollChangedEvent, new ScrollChangedEventHandler(OnScrollChanged));
            _box.AddHandler(ScrollBar.ScrollEvent, new ScrollEventHandler(OnBarMoved));
            _box.AddHandler(UIElement.PreviewMouseWheelEvent, new MouseWheelEventHandler(OnWheel), true);
            _box.AddHandler(UIElement.PreviewKeyDownEvent, new KeyEventHandler(OnKey), true);

            _box.Options.EnableHyperlinks = false;
            _box.Options.EnableEmailHyperlinks = false;
            _box.Options.AllowScrollBelowDocument = false;
            _box.Options.EnableRectangularSelection = false;
            _box.TextArea.SelectionBrush = Frozen(Color.FromArgb(0x66, 0xFF, 0xFF, 0xFF));
            _box.TextArea.SelectionForeground = null;
            _box.TextArea.SelectionBorder = null;
            _box.TextArea.SelectionCornerRadius = 0;
            _box.TextArea.Caret.CaretBrush = Brushes.Transparent;
            _box.TextArea.TextView.LineTransformers.Add(new Colors(this));
            _box.TextArea.LeftMargins.Add(new Signs(this));
        }

        /// <summary>Only lines of this kind are shown. ConsoleKind.Other shows all.</summary>
        public ConsoleKind Filter { get; set; } = ConsoleKind.Other;

        /// <summary>Only lines with this text are shown, capitals don't matter. Empty shows all.</summary>
        public string Search
        {
            get { return _search; }
            set { _search = (value ?? string.Empty).Trim(); }
        }

        public bool IsEmpty => _box.Document.TextLength == 0;

        /// <summary>True while the view moves along with new output.</summary>
        public bool Follows => _follow;

        /// <summary>The scroll change that last stopped the view from moving along, for the checks.</summary>
        public string LastStop { get; private set; } = string.Empty;

        /// <summary>True while a kind or a search leaves lines out.</summary>
        public bool IsFiltered => Filter != ConsoleKind.Other || _search.Length > 0;

        // Asked from the text itself. The scroll bar around it learns of a change only after the layout.
        private bool AtBottom
        {
            get
            {
                TextView text = _box.TextArea.TextView;
                return text.VerticalOffset + text.ActualHeight >= text.DocumentHeight - 2;
            }
        }

        public static Brush BrushOf(ConsoleKind kind)
        {
            switch (kind)
            {
                case ConsoleKind.Error: return ErrorBrush;
                case ConsoleKind.Warning: return WarningBrush;
                case ConsoleKind.Network: return NetworkBrush;
                case ConsoleKind.Player: return PlayerBrush;
                default: return OtherBrush;
            }
        }

        // On the dark console all five have a contrast of more than 7 to 1
        private static readonly Brush ErrorBrush = Frozen(Color.FromRgb(0xFF, 0x8F, 0x8F));
        private static readonly Brush WarningBrush = Frozen(Color.FromRgb(0xF0, 0xC0, 0x4A));
        private static readonly Brush NetworkBrush = Frozen(Color.FromRgb(0x6F, 0xB9, 0xF0));
        private static readonly Brush PlayerBrush = Frozen(Color.FromRgb(0x6F, 0xD6, 0x94));
        private static readonly Brush OtherBrush = Frozen(Color.FromRgb(0xC8, 0xC8, 0xCC));
        private static readonly Brush FoundBrush = Frozen(Color.FromArgb(0x59, 0xFF, 0xFF, 0xFF));

        private static Brush Frozen(Color color)
        {
            var brush = new SolidColorBrush(color);
            brush.Freeze();
            return brush;
        }

        /// <summary>Call this often. It does nothing when there is nothing new.</summary>
        public void Show(ConsoleLines source, bool autoScroll)
        {
            if (autoScroll && !_autoScroll) { _follow = true; }
            _autoScroll = autoScroll;

            ConsoleLines lines = source.Only(Filter);
            if (!ReferenceEquals(lines, _source) || lines.Clears != _clears || _search != _shownSearch)
            {
                _source = lines;
                _clears = lines.Clears;
                _shownSearch = _search;
                _next = 0;
                _follow = true;
                _kinds.Clear();
                _parts.Clear();
                _box.Document.Text = string.Empty;
            }

            _newKinds.Clear();
            _newParts.Clear();
            List<string> read = lines.ReadFrom(ref _next, _newKinds, _newParts);
            if (read.Count == 0)
            {
                // Nothing new, but the end can have moved: lines are measured when they come into view
                if (_follow && _autoScroll && !AtBottom) { GoToEnd(); }
                return;
            }

            var text = new StringBuilder();
            for (int i = 0; i < read.Count; i++)
            {
                if (_search.Length > 0 && read[i].IndexOf(_search, StringComparison.OrdinalIgnoreCase) < 0) { continue; }

                // One console line is one line here, or the kinds would slip out of step with the text
                if (_kinds.Count > 0) { text.Append('\n'); }
                text.Append(read[i].Replace('\r', ' ').Replace('\n', ' '));
                _kinds.Add(_newKinds[i]);
                _parts.Add(_newParts[i]);
            }

            if (text.Length > 0) { _box.Document.Insert(_box.Document.TextLength, text.ToString()); }

            if (_kinds.Count > ConsoleLines.MaxLines + SpareLines) { RemoveOldLines(); }

            if (_follow && _autoScroll) { GoToEnd(); }
        }

        // The height of a line is only known once it was in view, until then it counts as one row.
        // So the end moves down while the last lines are measured, and one scroll is not always enough.
        // The end is given as a number: asked to scroll past it, the text box can stop one row short.
        private void GoToEnd()
        {
            // Nothing to do while the console is not on screen
            TextView text = _box.TextArea.TextView;
            if (!_box.IsVisible || text.ActualHeight <= 0) { return; }

            _busy = true;
            try
            {
                for (int i = 0; i < 40; i++)
                {
                    double offset = text.VerticalOffset;
                    double height = text.DocumentHeight;
                    _box.ScrollToVerticalOffset(End);
                    _box.UpdateLayout();
                    if (AtBottom || (text.VerticalOffset == offset && text.DocumentHeight == height)) { break; }
                }
            }
            finally
            {
                _busy = false;
            }
        }

        // Where the view stands when its last row is the last row of the text
        private double End
        {
            get
            {
                TextView text = _box.TextArea.TextView;
                return Math.Max(0, text.DocumentHeight - text.ActualHeight);
            }
        }

        // No further than one row from the end. That is where the text box stops when it is scrolled past the end.
        private bool NearBottom
        {
            get
            {
                TextView text = _box.TextArea.TextView;
                return text.VerticalOffset + text.ActualHeight >= text.DocumentHeight - text.DefaultLineHeight - 2;
            }
        }

        private void RemoveOldLines()
        {
            int lines = _kinds.Count - ConsoleLines.MaxLines;
            TextDocument document = _box.Document;
            if (lines <= 0 || document.LineCount <= lines) { return; }

            // Remember how high the removed lines were, so the line in view stays where it is
            bool stay = !(_follow && _autoScroll);
            double height = stay ? _box.TextArea.TextView.GetVisualTopByDocumentLine(lines + 1) : 0;

            _busy = true;
            try
            {
                document.Remove(0, document.GetLineByNumber(lines + 1).Offset);
                _kinds.RemoveRange(0, lines);
                _parts.RemoveRange(0, lines);
                if (stay)
                {
                    _box.ScrollToVerticalOffset(Math.Max(0, _box.VerticalOffset - height));
                    _box.UpdateLayout();
                }
            }
            finally
            {
                _busy = false;
            }
        }

        private void OnScrollChanged(object sender, ScrollChangedEventArgs e)
        {
            // What the view does itself never changes whether it moves along
            if (_busy) { return; }

            bool atBottom = e.VerticalOffset + e.ViewportHeight >= e.ExtentHeight - 2;

            // Lines grow when they are measured. A view that was at the end before that still belongs there.
            bool wasAtBottom = e.ExtentHeightChange > 0 && e.VerticalChange >= 0
                && e.VerticalOffset + e.ViewportHeight >= e.ExtentHeight - e.ExtentHeightChange - 2;

            // The offset also shrinks when the window is resized or when long lines wrap differently.
            // Right after a turn of the wheel, a key or a pull on the scroll bar it was the user.
            bool resized = e.ViewportHeightChange != 0 || e.ViewportWidthChange != 0;
            bool byHand = unchecked(Environment.TickCount - _byHandAt) < 300;
            if (e.VerticalChange < 0 && (byHand || (!resized && e.ExtentHeightChange >= 0)))
            {
                if (_follow) { LastStop = $"offset {e.VerticalOffset:0.0} ({e.VerticalChange:0.0}), extent {e.ExtentHeight:0.0} ({e.ExtentHeightChange:0.0}), viewport {e.ViewportHeight:0.0}, by hand {byHand}"; }
                _follow = false;
            }
            if (atBottom || wasAtBottom || (byHand && e.VerticalChange > 0 && NearBottom)) { _follow = true; }

            if (_follow && _autoScroll && !atBottom) { _box.ScrollToVerticalOffset(End); }
        }

        private bool CanScroll => _box.ExtentHeight > _box.ViewportHeight + 2;

        private void OnWheel(object sender, MouseWheelEventArgs e)
        {
            _byHandAt = Environment.TickCount;
            if (e.Delta > 0 && CanScroll) { _follow = false; }
            if (e.Delta < 0 && NearBottom) { _follow = true; }
        }

        private void OnKey(object sender, KeyEventArgs e)
        {
            bool up = e.Key == Key.Up || e.Key == Key.PageUp || e.Key == Key.Home;
            if (!up && e.Key != Key.Down && e.Key != Key.PageDown && e.Key != Key.End) { return; }

            _byHandAt = Environment.TickCount;
            if (up && CanScroll) { _follow = false; }
        }

        private void OnBarMoved(object sender, ScrollEventArgs e)
        {
            var bar = e.OriginalSource as ScrollBar;
            if (bar == null || bar.Orientation != Orientation.Vertical) { return; }

            _byHandAt = Environment.TickCount;
            _follow = e.NewValue >= bar.Maximum - _box.TextArea.TextView.DefaultLineHeight - 2;
        }

        private ConsoleKind KindOf(int lineNumber)
        {
            return lineNumber >= 1 && lineNumber <= _kinds.Count ? _kinds[lineNumber - 1] : ConsoleKind.Other;
        }

        private bool IsPart(int lineNumber)
        {
            return lineNumber >= 1 && lineNumber <= _parts.Count && _parts[lineNumber - 1];
        }

        // The color of each line, and a light background behind what the search found
        private class Colors : DocumentColorizingTransformer
        {
            private readonly ConsoleView _view;

            public Colors(ConsoleView view) { _view = view; }

            protected override void ColorizeLine(DocumentLine line)
            {
                if (line.Length == 0) { return; }

                Brush brush = BrushOf(_view.KindOf(line.LineNumber));
                ChangeLinePart(line.Offset, line.EndOffset, element => element.TextRunProperties.SetForegroundBrush(brush));

                string search = _view._shownSearch;
                if (search.Length == 0) { return; }

                string text = CurrentContext.Document.GetText(line);
                for (int at = text.IndexOf(search, StringComparison.OrdinalIgnoreCase); at >= 0; at = text.IndexOf(search, at + search.Length, StringComparison.OrdinalIgnoreCase))
                {
                    ChangeLinePart(line.Offset + at, line.Offset + at + search.Length, element => element.TextRunProperties.SetBackgroundBrush(FoundBrush));
                }
            }
        }

        // A small sign in front of each line that is not ordinary: cross, triangle, diamond, dot.
        // The frames of a stack trace get none, so there is one sign for each error that was counted.
        private class Signs : AbstractMargin
        {
            private const double Size = 7;
            private readonly ConsoleView _view;

            public Signs(ConsoleView view)
            {
                _view = view;
                IsHitTestVisible = false;
            }

            protected override Size MeasureOverride(Size availableSize)
            {
                return new Size(Size + 9, 0);
            }

            protected override void OnTextViewChanged(TextView oldTextView, TextView newTextView)
            {
                if (oldTextView != null) { oldTextView.VisualLinesChanged -= OnLinesChanged; }
                base.OnTextViewChanged(oldTextView, newTextView);
                if (newTextView != null) { newTextView.VisualLinesChanged += OnLinesChanged; }
                InvalidateVisual();
            }

            private void OnLinesChanged(object sender, EventArgs e)
            {
                InvalidateVisual();
            }

            protected override void OnRender(DrawingContext drawing)
            {
                TextView view = TextView;
                if (view == null || !view.VisualLinesValid) { return; }

                foreach (VisualLine line in view.VisualLines)
                {
                    ConsoleKind kind = _view.KindOf(line.FirstDocumentLine.LineNumber);
                    if (kind == ConsoleKind.Other || _view.IsPart(line.FirstDocumentLine.LineNumber)) { continue; }

                    double middle = line.VisualTop - view.VerticalOffset + view.DefaultLineHeight / 2;
                    Draw(drawing, kind, new Point(Size / 2 + 2, Math.Round(middle)));
                }
            }

            private static void Draw(DrawingContext drawing, ConsoleKind kind, Point center)
            {
                Brush brush = BrushOf(kind);
                double half = Size / 2;
                switch (kind)
                {
                    case ConsoleKind.Error:
                        var pen = new Pen(brush, 1.8);
                        drawing.DrawLine(pen, new Point(center.X - half, center.Y - half), new Point(center.X + half, center.Y + half));
                        drawing.DrawLine(pen, new Point(center.X - half, center.Y + half), new Point(center.X + half, center.Y - half));
                        break;
                    case ConsoleKind.Warning:
                        drawing.DrawGeometry(brush, null, Shape(new Point(center.X, center.Y - half), new Point(center.X + half, center.Y + half), new Point(center.X - half, center.Y + half)));
                        break;
                    case ConsoleKind.Network:
                        drawing.DrawGeometry(null, new Pen(brush, 1.4), Shape(new Point(center.X, center.Y - half), new Point(center.X + half, center.Y), new Point(center.X, center.Y + half), new Point(center.X - half, center.Y)));
                        break;
                    case ConsoleKind.Player:
                        drawing.DrawEllipse(brush, null, center, half - 0.5, half - 0.5);
                        break;
                }
            }

            private static Geometry Shape(params Point[] points)
            {
                var geometry = new StreamGeometry();
                using (StreamGeometryContext context = geometry.Open())
                {
                    context.BeginFigure(points[0], true, true);
                    for (int i = 1; i < points.Length; i++) { context.LineTo(points[i], true, false); }
                }
                geometry.Freeze();
                return geometry;
            }
        }
    }
}
