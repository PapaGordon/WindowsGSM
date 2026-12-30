using System;
using System.Diagnostics;
using static WindowsGSM.MainWindow;

namespace WindowsGSM.Core
{
    public enum Job { Start, Stop, Restart, Update, Repair, Backup, Restore, Delete, Archive, Kill, Command }

    // Who wants something from a server
    public sealed class Sender
    {
        public static readonly Sender Window = new Sender("window"), AutoStart = new Sender("auto start"), AutoUpdate = new Sender("auto update"),
            Schedule = new Sender("schedule"), Crash = new Sender("crash"), Hang = new Sender("hang"), Server = new Sender("server");

        public static Sender Discord(string id, string name) => new Sender("discord", id, name);

        public readonly string Kind, Id, Name;
        public bool IsSomebody => Kind == Window.Kind || Id != null; // Not WindowsGSM by itself

        private Sender(string kind, string id = null, string name = null)
        {
            Kind = kind;
            Id = id;
            Name = name;
        }
    }

    // What came of a command. Refused says why nothing was done, it's null if something was.
    public sealed class Answer
    {
        public readonly bool Done;
        public readonly string Refused;

        private Answer(bool done, string refused)
        {
            Done = done;
            Refused = refused;
        }

        public static readonly Answer Yes = new Answer(true, null), Failed = new Answer(false, null);
        public static Answer No(string why) => new Answer(false, why);
    }

    // Something that is being done with a server right now. Until it's over nothing else begins, however many steps it has.
    public sealed class Operation
    {
        public readonly Job Job;
        public readonly Sender By;
        public readonly DateTime Since = DateTime.UtcNow;
        private readonly Stopwatch _running = Stopwatch.StartNew();
        public TimeSpan Running => _running.Elapsed;
        public bool Killed; // Somebody pressed Kill, so the server doesn't come up

        public Operation(Job job, Sender by)
        {
            Job = job;
            By = by;
        }

        // How long and not since when, somebody on Discord can live in another time zone
        public override string ToString()
        {
            string what = Job == Job.Repair ? "File check" : Job.ToString();
            int seconds = (int)_running.Elapsed.TotalSeconds;
            return $"{what} has been running for {(seconds < 60 ? Count(seconds, "second") : Count(seconds / 60, "minute"))}.";
        }

        private static string Count(int number, string what) => $"{number} {what}{(number == 1 ? string.Empty : "s")}";

        // Null if the server can take this command now. running: null while nothing is being done with it.
        public static string WhyNot(Job wanted, ServerStatus status, Operation running)
        {
            if (running != null)
            {
                bool comesUp = running.Job == Job.Start || running.Job == Job.Restart;
                if (wanted == Job.Kill && (comesUp || running.Job == Job.Stop)) { return null; }
                if (wanted == Job.Command && comesUp) { return null; }
                return running.ToString();
            }

            bool off = status == ServerStatus.Stopped;
            switch (wanted)
            {
                case Job.Start: return off ? null : "The server is already running.";
                case Job.Stop: return off ? "The server is already stopped." : null;
                case Job.Restart:
                case Job.Kill:
                case Job.Command: return off ? "The server isn't running." : null;
                default: return off ? null : "The server has to be stopped first.";
            }
        }
    }
}
