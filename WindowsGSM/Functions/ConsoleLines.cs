// Made by PapaGordon
using System;
using System.Collections.Generic;

namespace WindowsGSM.Functions
{
    /// <summary>
    /// The newest lines of a console. Every line has a running number, so a reader can ask for what is new
    /// since its last visit instead of taking the whole text again.
    /// Every line also has a kind (error, warning, network, player). The lines of each kind are kept a second time
    /// in a list of their own, so the last errors can still be read when the console has long moved on.
    /// </summary>
    public class ConsoleLines
    {
        public const int MaxLines = 500;

        private static readonly ConsoleKind[] KeptKinds = { ConsoleKind.Error, ConsoleKind.Warning, ConsoleKind.Network, ConsoleKind.Player };

        private readonly List<string> _lines = new List<string>();
        private readonly List<ConsoleKind> _kinds = new List<ConsoleKind>();
        private readonly List<bool> _parts = new List<bool>();
        private readonly Dictionary<ConsoleKind, ConsoleLines> _only;
        private ConsoleKind _lastKind = ConsoleKind.Other;
        private long _firstNumber;

        public ConsoleLines() : this(true) { }

        private ConsoleLines(bool keepKinds)
        {
            if (!keepKinds) { return; }

            _only = new Dictionary<ConsoleKind, ConsoleLines>();
            foreach (ConsoleKind kind in KeptKinds) { _only[kind] = new ConsoleLines(false); }
        }

        /// <summary>How the lines are sorted into kinds. Set it when the game of the server is known.</summary>
        public ConsoleRules Rules { get; set; } = ConsoleRules.General;

        public int Count => _lines.Count;

        public string this[int index] => _lines[index];

        public ConsoleKind KindAt(int index) => _kinds[index];

        /// <summary>True for a line that only continues the error or warning above it, like the frame of a stack trace.</summary>
        public bool IsPartAt(int index) => _parts[index];

        /// <summary>Goes up with every Clear.</summary>
        public int Clears { get; private set; }

        /// <summary>Errors since the last Clear. An error that runs over several lines counts once.</summary>
        public int Errors { get; private set; }

        /// <summary>Warnings since the last Clear, counted like the errors.</summary>
        public int Warnings { get; private set; }

        private int _seenErrors;

        /// <summary>Errors that came since somebody last looked at this console. The list shows this number next to the server.</summary>
        public int NewErrors => Math.Max(0, Errors - _seenErrors);

        /// <summary>The console is on screen, so its errors are no news any more.</summary>
        public void Seen() { _seenErrors = Errors; }

        /// <summary>Only the lines of one kind, with numbers of their own. ConsoleKind.Other gives all lines.</summary>
        public ConsoleLines Only(ConsoleKind kind)
        {
            ConsoleLines lines;
            return _only != null && _only.TryGetValue(kind, out lines) ? lines : this;
        }

        public void Add(string line)
        {
            ConsoleKind kind = (Rules ?? ConsoleRules.General).Classify(line);

            // The frames of a stack trace belong to the error above them
            bool noticed = _lastKind == ConsoleKind.Error || _lastKind == ConsoleKind.Warning;
            if (kind == ConsoleKind.Other && noticed && ConsoleRules.Continues(line)) { kind = _lastKind; }

            bool part = kind == _lastKind && ConsoleRules.IsPart(line);
            if (kind == ConsoleKind.Error && !part) { Errors++; }
            if (kind == ConsoleKind.Warning && !part) { Warnings++; }

            _lastKind = kind;
            Add(line, kind, part);
            if (kind != ConsoleKind.Other && _only != null) { _only[kind].Add(line, kind, part); }
        }

        private void Add(string line, ConsoleKind kind, bool part)
        {
            _lines.Add(line);
            _kinds.Add(kind);
            _parts.Add(part);
            if (_lines.Count > MaxLines)
            {
                _lines.RemoveAt(0);
                _kinds.RemoveAt(0);
                _parts.RemoveAt(0);
                _firstNumber++;
            }
        }

        public void Clear()
        {
            _firstNumber += _lines.Count;
            _lines.Clear();
            _kinds.Clear();
            _parts.Clear();
            _lastKind = ConsoleKind.Other;
            Errors = 0;
            Warnings = 0;
            _seenErrors = 0;
            Clears++;
            if (_only != null) { foreach (ConsoleLines lines in _only.Values) { lines.Clear(); } }
        }

        /// <summary>Returns the lines from the given number on and moves the number behind the last one.</summary>
        public List<string> ReadFrom(ref long number)
        {
            return ReadFrom(ref number, null);
        }

        /// <summary>The same, and fills in the kind of every returned line.</summary>
        public List<string> ReadFrom(ref long number, List<ConsoleKind> kinds)
        {
            return ReadFrom(ref number, kinds, null);
        }

        /// <summary>The same, and also tells which lines only continue the one above them.</summary>
        public List<string> ReadFrom(ref long number, List<ConsoleKind> kinds, List<bool> parts)
        {
            int start = (int)Math.Max(0, number - _firstNumber);
            number = _firstNumber + _lines.Count;
            if (start >= _lines.Count) { return new List<string>(); }

            kinds?.AddRange(_kinds.GetRange(start, _lines.Count - start));
            parts?.AddRange(_parts.GetRange(start, _lines.Count - start));
            return _lines.GetRange(start, _lines.Count - start);
        }

        public override string ToString() => string.Join(Environment.NewLine, _lines);
    }
}
