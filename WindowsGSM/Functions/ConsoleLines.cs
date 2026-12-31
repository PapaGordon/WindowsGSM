using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace WindowsGSM.Functions
{
    // The newest lines of a console. Lines are numbered, so a reader only asks for what's new since last time.
    // Every line has a kind (error, warning, network, player, debug) and sits a second time in a list of that kind.
    // So the last errors are still there when the console has long moved on.
    public class ConsoleLines
    {
        public const int MaxLines = 500;

        private static readonly ConsoleKind[] KeptKinds = { ConsoleKind.Error, ConsoleKind.Warning, ConsoleKind.Network, ConsoleKind.Player, ConsoleKind.Debug };

        private readonly List<string> _lines = new List<string>();
        private readonly List<ConsoleKind> _kinds = new List<ConsoleKind>();
        private readonly List<bool> _parts = new List<bool>();
        private readonly Dictionary<ConsoleKind, ConsoleLines> _only;

        // Everything but debug. A list of its own, or a flood of debug lines pushes the rest out.
        private readonly ConsoleLines _quiet;
        private ConsoleKind _lastKind = ConsoleKind.Other;
        private long _firstNumber;

        public ConsoleLines() : this(true) { }

        private ConsoleLines(bool keepKinds)
        {
            if (!keepKinds) { return; }

            _only = new Dictionary<ConsoleKind, ConsoleLines>();
            foreach (ConsoleKind kind in KeptKinds) { _only[kind] = new ConsoleLines(false); }
            _quiet = new ConsoleLines(false);
        }

        // set it once the game is known
        public ConsoleRules Rules { get; set; } = ConsoleRules.General;

        public int Count => _lines.Count;

        public string this[int index] => _lines[index];

        public ConsoleKind KindAt(int index) => _kinds[index];

        // true for a line that only continues the error or warning above, like a stack trace frame
        public bool IsPartAt(int index) => _parts[index];

        // goes up with every Clear
        public int Clears { get; private set; }

        // since the last Clear. An error over several lines counts once.
        public int Errors { get; private set; }

        // counted like the errors
        public int Warnings { get; private set; }

        private int _seenErrors;

        // Errors since somebody last looked at this console. The number next to the server in the list.
        public int NewErrors => Math.Max(0, Errors - _seenErrors);

        // console is on screen, its errors are no news anymore
        public void Seen() { _seenErrors = Errors; }

        private const int MostPlayers = 1000;
        private readonly HashSet<string> _players = new HashSet<string>();
        private readonly Queue<string> _playersByAge = new Queue<string>();

        // Somebody who has been on the server, so his chat is known as chat. Clear doesn't forget him, he's still there.
        public void KnowPlayer(string name)
        {
            if (string.IsNullOrWhiteSpace(name) || !_players.Add(name)) { return; }
            _playersByAge.Enqueue(name);
            if (_playersByAge.Count > MostPlayers) { _players.Remove(_playersByAge.Dequeue()); }
        }

        // back to 0, the lines stay
        public void ResetErrors()
        {
            Errors = 0;
            _seenErrors = 0;
        }

        public void ResetWarnings() { Warnings = 0; }

        // Only the lines of one kind, numbered on their own. Other = all lines, with or without debug.
        public ConsoleLines Only(ConsoleKind kind, bool debug = true)
        {
            ConsoleLines lines;
            if (_only != null && _only.TryGetValue(kind, out lines)) { return lines; }
            return debug || _quiet == null ? this : _quiet;
        }

        // Some games color their lines for a terminal, like Necesse with ESC[39m. Here that's only junk in front of the text.
        private static readonly Regex TerminalCodes = new Regex(@"\x1B(\[[0-?]*[ -/]*[@-~]|\][^\x07\x1B]*(\x07|\x1B\\)|[ -/]+[0-~]|[@-Z\\^_])", RegexOptions.Compiled | RegexOptions.CultureInvariant);

        public static string WithoutTerminalCodes(string line)
        {
            return line == null || line.IndexOf('\x1B') < 0 ? line : TerminalCodes.Replace(line, string.Empty);
        }

        public void Add(string line)
        {
            ConsoleRules rules = Rules ?? ConsoleRules.General;
            if (rules.NamedChat) { KnowPlayer(ConsoleRules.PlayerIn(line)); }
            ConsoleKind kind = rules.Classify(line, _players);

            // The stack trace belongs to the error or warning above. Same kind, not counted again.
            bool part = (_lastKind == ConsoleKind.Error || _lastKind == ConsoleKind.Warning) && IsPart(rules, line, kind);
            if (part) { kind = _lastKind; }
            if (kind == ConsoleKind.Error && !part) { Errors++; }
            if (kind == ConsoleKind.Warning && !part) { Warnings++; }

            _luaError = ConsoleRules.IsLuaErrorHead(line);
            _lastKind = kind;
            // In Java an error can have a list between its first line and the exception. NeoForge writes frames like "at TRANSFORMER/minecraft@1.21.1/net...".
            bool frame = ConsoleRules.IsTraceFrame(line) || (part && line.TrimStart().StartsWith("at ", StringComparison.Ordinal));
            _takesTrace = !ConsoleRules.IsTraceHead(line) && (!part || (_takesTrace && rules.Java && kind == ConsoleKind.Error && !frame));
            Add(line, kind, part);

            ConsoleLines only;
            if (_only != null && _only.TryGetValue(kind, out only)) { only.Add(line, kind, part); }
            if (kind != ConsoleKind.Debug) { _quiet?.Add(line, kind, part); }
        }

        // true as long as the exception name of an error or warning may still follow
        private bool _takesTrace;

        // true after "[Alex|1|STEAM_0:1:1] Lua Error:"
        private bool _luaError;

        private bool IsPart(ConsoleRules rules, string line, ConsoleKind kind)
        {
            if (ConsoleRules.IsTraceFrame(line)) { return true; }
            if (_luaError && kind == ConsoleKind.Error && !ConsoleRules.IsLuaErrorHead(line)) { return true; }

            // An exception name right below an error is what went wrong there. Another one after that is a new error,
            // some games write one exception after the other with nothing in between.
            // Below a warning only Java is sure to mean the warning. Elsewhere it can be its own error.
            if (ConsoleRules.IsTraceHead(line)) { return _takesTrace && (_lastKind == ConsoleKind.Error || rules.Java); }

            return ConsoleRules.Continues(line) && (kind == ConsoleKind.Other || kind == _lastKind || rules.Java);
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
            _takesTrace = false;
            _luaError = false;
            Errors = 0;
            Warnings = 0;
            _seenErrors = 0;
            Clears++;
            if (_only != null) { foreach (ConsoleLines lines in _only.Values) { lines.Clear(); } }
            _quiet?.Clear();
        }

        // lines from this number on, moves the number behind the last one
        public List<string> ReadFrom(ref long number)
        {
            return ReadFrom(ref number, null);
        }

        // same, plus the kind of every line
        public List<string> ReadFrom(ref long number, List<ConsoleKind> kinds)
        {
            return ReadFrom(ref number, kinds, null);
        }

        // same, plus which lines only continue the one above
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
