// Made by PapaGordon
using System;
using System.Collections.Generic;

namespace WindowsGSM.Functions
{
    /// <summary>
    /// The newest lines of a console. Every line has a running number, so a reader can ask for what is new
    /// since its last visit instead of taking the whole text again.
    /// </summary>
    public class ConsoleLines
    {
        public const int MaxLines = 500;

        private readonly List<string> _lines = new List<string>();
        private long _firstNumber;

        public int Count => _lines.Count;

        public string this[int index] => _lines[index];

        /// <summary>Goes up with every Clear.</summary>
        public int Clears { get; private set; }

        public void Add(string line)
        {
            _lines.Add(line);
            if (_lines.Count > MaxLines)
            {
                _lines.RemoveAt(0);
                _firstNumber++;
            }
        }

        public void Clear()
        {
            _firstNumber += _lines.Count;
            _lines.Clear();
            Clears++;
        }

        /// <summary>Returns the lines from the given number on and moves the number behind the last one.</summary>
        public List<string> ReadFrom(ref long number)
        {
            int start = (int)Math.Max(0, number - _firstNumber);
            number = _firstNumber + _lines.Count;
            return start >= _lines.Count ? new List<string>() : _lines.GetRange(start, _lines.Count - start);
        }

        public override string ToString() => string.Join(Environment.NewLine, _lines);
    }
}
