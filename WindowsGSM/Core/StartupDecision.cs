namespace WindowsGSM.Core
{
    // What happens to a server when WindowsGSM is opened. Only the rule, so every case can be tested.
    public sealed class StartupDecision
    {
        public enum What { PickUp, Start, StayOff }
        public enum Why
        {
            Runs, // it's the process from before
            StillThere, // not that process, but the same program runs from its folder. Neither started nor ended.
            RestoreInterrupted, // its files may be half of each
            PcRestarted, // or somebody signed in again: all with Auto start
            WasRunning, // it should be running and isn't
            WasOff, // Auto start is on, but it was off before
            NotKnown, // no run.json, so like 1.26: all with Auto start
            NoAutoStart
        }

        public bool Runs, StillThere, RestoreInterrupted;
        public bool Known; // There is a run.json, and the version before this one wrote it
        public bool SameSession, Wanted, ComesBack, Closed; // From there
        public bool AutoStart, AutoRestart; // The switches

        public (What, Why) Decide()
        {
            if (Runs) { return (What.PickUp, Why.Runs); }
            if (StillThere) { return (What.StayOff, Why.StillThere); }
            if (RestoreInterrupted) { return (What.StayOff, Why.RestoreInterrupted); }
            if (!Known) { return AutoStart ? (What.Start, Why.NotKnown) : (What.StayOff, Why.NoAutoStart); }
            if (!SameSession) { return AutoStart ? (What.Start, Why.PcRestarted) : (What.StayOff, Why.NoAutoStart); }
            if (AutoStart) { return Wanted ? (What.Start, Why.WasRunning) : (What.StayOff, Why.WasOff); }

            // Without Auto start only what Restart after a crash would have done if WindowsGSM had been there.
            // Closing WindowsGSM stops the servers, then nobody misses them. Not even one that was only down for a restart.
            // If WindowsGSM just ended, that restart is finished now.
            return Wanted && !Closed && (ComesBack || AutoRestart) ? (What.Start, Why.WasRunning) : (What.StayOff, Why.NoAutoStart);
        }
    }
}
