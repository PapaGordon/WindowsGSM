using System;
using System.IO;
using System.Threading;

// The server in these checks. Files in its folder tell it what to do.
static class StandIn
{
    static string In(string name) => Path.Combine(AppContext.BaseDirectory, name);

    static int Main()
    {
        // Two of the same server at once are what the lock has to prevent
        FileStream alone;
        try { alone = new FileStream(In("running"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None); }
        catch (IOException) { File.AppendAllText(In("twice"), "x"); return 9; }

        using (alone)
        {
            var stop = new ManualResetEventSlim();
            new Thread(() =>
            {
                string line;
                while ((line = Console.ReadLine()) != null)
                {
                    if (line.Trim() != "stop") { Console.WriteLine("Heard: " + line); continue; }
                    if (!File.Exists(In("deaf"))) { stop.Set(); }
                }
            }) { IsBackground = true }.Start();

            // Only this run, the next one stays up
            var up = System.Diagnostics.Stopwatch.StartNew();
            int crashAfter = int.MaxValue;
            if (File.Exists(In("crash-after"))) { crashAfter = int.Parse(File.ReadAllText(In("crash-after"))); File.Delete(In("crash-after")); }
            Console.WriteLine("Stand-in is up");

            while (!stop.Wait(Math.Min(30, crashAfter)))
            {
                if (up.ElapsedMilliseconds >= crashAfter) { return 3; }
                if (File.Exists(In("crash"))) { File.Delete(In("crash")); return 3; }
                if (File.Exists(In("crash-always"))) { return 3; }
            }
            return File.Exists(In("exit-code")) ? int.Parse(File.ReadAllText(In("exit-code"))) : 0;
        }
    }
}
