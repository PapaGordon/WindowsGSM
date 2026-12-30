using System;

namespace WindowsGSM.Functions
{
    // An update that fails must not restart the server for it again and again.
    // 3 tries, 6 hours apart, then "Auto update" waits for the next version.
    public class UpdateRetry
    {
        public const int MaxTries = 3;
        public static readonly TimeSpan Pause = TimeSpan.FromHours(6);

        private string _version;
        private int _failures;
        private DateTime _lastFailure;

        public bool GaveUp => _failures >= MaxTries;

        // Call before the server is stopped for it. false = leave the server alone.
        public bool MayTry(string version, DateTime now)
        {
            if (version != _version)
            {
                _version = version;
                _failures = 0;
            }

            return _failures == 0 || (!GaveUp && now - _lastFailure >= Pause);
        }

        public void ReportFailure(DateTime now)
        {
            _failures++;
            _lastFailure = now;
        }
    }
}
