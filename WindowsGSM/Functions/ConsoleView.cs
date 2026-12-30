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
    // Shows console lines. New ones are appended, old ones cut at the top, the text is never replaced as a whole.
    // At the bottom the view follows the output. Scrolled up it stays put.
    // Every line has the color of its kind and a sign in front, so color isn't the only hint.
    public class ConsoleView
    {
        // old lines go in batches, so the text is only cut now and then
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

        // Other = show all
        public ConsoleKind Filter { get; set; } = ConsoleKind.Other;

        // debug lines too, only counts while all kinds are shown
        public bool Debug { get; set; }

        // case doesn't matter, empty = show all
        public string Search
        {
            get { return _search; }
            set { _search = (value ?? string.Empty).Trim(); }
        }

        public bool IsEmpty => _box.Document.TextLength == 0;

        // view follows new output
        public bool Follows => _follow;

        // everything the server wrote so far is debug, and that's hidden
        public bool HidesDebugOnly => !Debug && Filter == ConsoleKind.Other && _search.Length == 0 && IsEmpty;

        // a kind or a search hides lines
        public bool IsFiltered => Filter != ConsoleKind.Other || _search.Length > 0;

        // Asked from the text itself. The scroll bar around it only learns of a change after layout.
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
                case ConsoleKind.Debug: return DebugBrush;
                default: return OtherBrush;
            }
        }

        // All have more than 7:1 contrast on the dark console. Debug is darker on purpose, still more than 4.5:1.
        private static readonly Brush ErrorBrush = Frozen(Color.FromRgb(0xFF, 0x8F, 0x8F));
        private static readonly Brush WarningBrush = Frozen(Color.FromRgb(0xF0, 0xC0, 0x4A));
        private static readonly Brush NetworkBrush = Frozen(Color.FromRgb(0x6F, 0xB9, 0xF0));
        private static readonly Brush PlayerBrush = Frozen(Color.FromRgb(0x6F, 0xD6, 0x94));
        private static readonly Brush OtherBrush = Frozen(Color.FromRgb(0xC8, 0xC8, 0xCC));
        private static readonly Brush DebugBrush = Frozen(Color.FromRgb(0x86, 0x86, 0x8D));
        private static readonly Brush FoundBrush = Frozen(Color.FromArgb(0x59, 0xFF, 0xFF, 0xFF));

        private static Brush Frozen(Color color)
        {
            var brush = new SolidColorBrush(color);
            brush.Freeze();
            return brush;
        }

        // call often, does nothing when nothing is new
        public void Show(ConsoleLines source, bool autoScroll)
        {
            if (autoScroll && !_autoScroll) { _follow = true; }
            _autoScroll = autoScroll;

            ConsoleLines lines = source.Only(Filter, Debug);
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

                // one console line = one line here, or the kinds slip out of step with the text
                if (_kinds.Count > 0) { text.Append('\n'); }
                text.Append(read[i].Replace('\r', ' ').Replace('\n', ' '));
                _kinds.Add(_newKinds[i]);
                _parts.Add(_newParts[i]);
            }

            if (text.Length > 0) { _box.Document.Insert(_box.Document.TextLength, text.ToString()); }

            if (_kinds.Count > ConsoleLines.MaxLines + SpareLines) { RemoveOldLines(); }

            if (_follow && _autoScroll) { GoToEnd(); }
        }

        // A line's height is only known once it was in view, until then it counts as one row.
        // So the end moves down while the last lines get measured. One scroll isn't always enough.
        // The end is given as a number: told to scroll past it, the text box can stop one row short.
        private void GoToEnd()
        {
            // console isn't on screen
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

        // Within one row of the end. That's where the text box stops when scrolled past the end.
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

            // remember how high the removed lines were, so the line in view stays put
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
            // what the view does itself doesn't change whether it follows
            if (_busy) { return; }

            bool atBottom = e.VerticalOffset + e.ViewportHeight >= e.ExtentHeight - 2;

            // Lines grow when measured. A view that was at the end still belongs there.
            bool wasAtBottom = e.ExtentHeightChange > 0 && e.VerticalChange >= 0
                && e.VerticalOffset + e.ViewportHeight >= e.ExtentHeight - e.ExtentHeightChange - 2;

            // The offset also shrinks on a window resize or when long lines wrap differently.
            // Right after wheel, key or a pull on the scroll bar it was the user.
            bool resized = e.ViewportHeightChange != 0 || e.ViewportWidthChange != 0;
            bool byHand = unchecked(Environment.TickCount - _byHandAt) < 300;
            if (e.VerticalChange < 0 && (byHand || (!resized && e.ExtentHeightChange >= 0)))
            {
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

        // line colors, and a light background behind search hits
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

        // Small sign in front of every line that isn't ordinary: cross, triangle, diamond, dot.
        // Stack trace frames get none, so one sign per counted error.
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
                    if (kind == ConsoleKind.Other || kind == ConsoleKind.Debug || _view.IsPart(line.FirstDocumentLine.LineNumber)) { continue; }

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
