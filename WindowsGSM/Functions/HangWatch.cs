// Made by PapaGordon
using System;

namespace WindowsGSM.Functions
{
    /// <summary>
    /// Decides from the query answers whether a running server hangs.
    /// It only judges a server that has answered before in this run. A server that is still loading,
    /// or whose query port is wrong or blocked, is never reported.
    /// </summary>
    public class HangWatch
    {
        public enum Change { None, NotResponding, RespondingAgain }

        public static readonly TimeSpan Limit = TimeSpan.FromMinutes(5);

        // After the PC slept, a long time has passed without a single question to the server
        private const int MinimumMisses = 5;

        private DateTime? _lastAnswer;
        private int _misses;

        public bool NotResponding { get; private set; }

        public Change Report(bool answered, DateTime now)
        {
            if (answered)
            {
                bool wasHanging = NotResponding;
                _lastAnswer = now;
                _misses = 0;
                NotResponding = false;
                return wasHanging ? Change.RespondingAgain : Change.None;
            }

            _misses++;
            if (NotResponding || _lastAnswer == null || _misses < MinimumMisses || now - _lastAnswer < Limit) { return Change.None; }

            NotResponding = true;
            return Change.NotResponding;
        }
    }
}
