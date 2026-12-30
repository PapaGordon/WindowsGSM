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
            Console.WriteLine("Stand-in is up");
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

            while (!stop.Wait(30))
            {
                if (File.Exists(In("crash"))) { File.Delete(In("crash")); return 3; }
                if (File.Exists(In("crash-always"))) { return 3; }
            }
            return 0;
        }
    }
}
