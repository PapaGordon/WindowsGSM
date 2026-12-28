// Made by PapaGordon
using System;
using System.Collections.Generic;
using System.Windows.Controls;

namespace WindowsGSM.Functions
{
    /// <summary>
    /// Shows console lines in a text box. New lines are appended and the text is not replaced for each of them,
    /// because a text box jumps to the top when its text is replaced.
    /// At the bottom the view moves along with the output. After scrolling up it stays where it is.
    /// </summary>
    public class ConsoleView
    {
        // Old lines are removed in one go, so the text is replaced only now and then
        private const int SpareLines = 100;

        private readonly TextBox _box;
        private readonly Queue<int> _lineLengths = new Queue<int>();
        private ConsoleLines _source;
        private long _next;
        private int _clears;
        private bool _follow = true;
        private bool _autoScroll = true;
        private bool _trimming;

        public ConsoleView(TextBox box)
        {
            _box = box;
            _box.AddHandler(ScrollViewer.ScrollChangedEvent, new ScrollChangedEventHandler(OnScrollChanged));
        }

        private bool AtBottom => _box.VerticalOffset + _box.ViewportHeight >= _box.ExtentHeight - 2;

        /// <summary>Call this often. It does nothing when there is nothing new.</summary>
        public void Show(ConsoleLines source, bool autoScroll)
        {
            if (autoScroll && !_autoScroll)
            {
                _follow = true;
                _box.ScrollToEnd();
            }
            _autoScroll = autoScroll;

            if (!ReferenceEquals(source, _source) || source.Clears != _clears)
            {
                _source = source;
                _clears = source.Clears;
                _next = 0;
                _follow = true;
                _lineLengths.Clear();
                _box.Clear();
            }

            List<string> lines = source.ReadFrom(ref _next);
            if (lines.Count == 0) { return; }

            string text = string.Join(Environment.NewLine, lines);
            _box.AppendText(_lineLengths.Count == 0 ? text : Environment.NewLine + text);
            foreach (string line in lines) { _lineLengths.Enqueue(line.Length + Environment.NewLine.Length); }

            if (_lineLengths.Count > ConsoleLines.MaxLines + SpareLines) { RemoveOldLines(); }

            if (_follow && _autoScroll) { _box.ScrollToEnd(); }
        }

        private void RemoveOldLines()
        {
            int removed = 0;
            while (_lineLengths.Count > ConsoleLines.MaxLines) { removed += _lineLengths.Dequeue(); }

            _trimming = true;
            try
            {
                _box.UpdateLayout();
                int selectionStart = _box.SelectionStart - removed;
                int selectionEnd = _box.SelectionStart + _box.SelectionLength - removed;

                // Remember the first line in view and how far it was scrolled out at the top
                bool stay = !(_follow && _autoScroll);
                int anchor = 0;
                double top = 0;
                int line = _box.GetFirstVisibleLineIndex();
                if (stay && line >= 0)
                {
                    int index = _box.GetCharacterIndexFromLineIndex(line);
                    top = _box.GetRectFromCharacterIndex(index).Top;
                    anchor = index - removed;
                }

                _box.Text = _box.Text.Substring(removed);
                if (selectionEnd > 0 && selectionEnd > selectionStart)
                {
                    _box.Select(Math.Max(0, selectionStart), selectionEnd - Math.Max(0, selectionStart));
                }

                _box.UpdateLayout();
                if (stay && anchor > 0)
                {
                    _box.ScrollToVerticalOffset(_box.VerticalOffset + _box.GetRectFromCharacterIndex(anchor).Top - top);
                    _box.UpdateLayout();
                }
            }
            finally
            {
                _trimming = false;
            }
        }

        private void OnScrollChanged(object sender, ScrollChangedEventArgs e)
        {
            if (_trimming) { return; }

            // The offset also shrinks when the window is resized or when long lines wrap differently
            bool resized = e.ViewportHeightChange != 0 || e.ViewportWidthChange != 0;
            if (!resized && e.VerticalChange < 0 && e.ExtentHeightChange >= 0) { _follow = false; }
            if (AtBottom) { _follow = true; }

            // A text box measures long text in the background, so the end can move after ScrollToEnd
            if (_follow && _autoScroll && !AtBottom) { _box.ScrollToEnd(); }
        }
    }
}
