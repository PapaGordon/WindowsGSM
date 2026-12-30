// Made by PapaGordon
using System;

namespace WindowsGSM.Functions
{
    // Decides from the query answers whether a running server hangs.
    // Only for a server that has answered before in this run. Still loading, query port wrong or blocked: never reported.
    public class HangWatch
    {
        public enum Change { None, NotResponding, RespondingAgain }

        public static readonly TimeSpan Limit = TimeSpan.FromMinutes(5);

        // after the PC slept a long time has passed without a single query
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
