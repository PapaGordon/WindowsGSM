using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using WindowsGSM.Functions;

// The shared stop: wait time, CTRL+C to real consoles and noticing a kill.
// The console tests only run on Windows. The stand-in server is this program itself.
static class ServerStopChecks
{
    [DllImport("kernel32.dll")]
    static extern bool FreeConsole();

    static int _failed;

    class WithField { public int StopSeconds = 180; }
    class TooSmall { public int StopSeconds = 1; }
    class WrongType { public string StopSeconds = "180"; }
    class ClosesItsLog { public string File; public bool HasShutDown(DateTime asked) { return ServerStop.LogEndsWith(File, "Log file closed", asked); } }
    class QuitsLikeRust { public int QuitExitCode = -1; }
    class OnlyEnds { public bool EndsWithoutShutdown = true; }
    class Throws { public bool HasShutDown(DateTime asked) { throw new InvalidOperationException(); } }

    static int Main(string[] args)
    {
        if (args.Length > 0 && args[0] == "--fake-server") return FakeServer(args[1], int.Parse(args[2]));
        if (args.Length > 0 && args[0] == "--fake-console") return FakeConsole(args[1]);

        Test("server setting wins over the game default", () => Check(ServerStop.GetSeconds("300", new WithField()) == 300));
        Test("an empty or broken setting uses the game default", () => Check(
            ServerStop.GetSeconds("", new WithField()) == 180 && ServerStop.GetSeconds(null, new WithField()) == 180 && ServerStop.GetSeconds("abc", new WithField()) == 180));
        Test("games and plugins without the field get the general default", () => Check(
            ServerStop.GetSeconds("", new object()) == 60 && ServerStop.GetSeconds("", null) == 60 && ServerStop.GetSeconds("", new WrongType()) == 60));
        Test("values stay between 10 seconds and 30 minutes", () => Check(
            ServerStop.GetSeconds("3", null) == 10 && ServerStop.GetSeconds("99999", null) == 1800 && ServerStop.GetSeconds("0", null) == 60 && ServerStop.GetSeconds("", new TooSmall()) == 10));
        Test("a server that closed its log counts as shut down, an old or open log does not", () =>
        {
            string file = Path.Combine(Path.GetTempPath(), "wgsm-stop-" + Guid.NewGuid().ToString("N") + ".log");
            try
            {
                DateTime asked = DateTime.UtcNow;
                File.WriteAllText(file, new string('x', 5000) + "\nLogExit: Exiting.\nLog file closed, 12/29/26 03:43:47\n");
                Check(ServerStop.LogEndsWith(file, "Log file closed", asked));
                Check(ServerStop.SaysItHasShutDown(new ClosesItsLog { File = file }, asked));
                Check(!ServerStop.LogEndsWith(file, "Log file closed", asked.AddMinutes(5)));
                File.WriteAllText(file, "Log file closed\n" + new string('x', 5000));
                Check(!ServerStop.LogEndsWith(file, "Log file closed", asked));
                Check(!ServerStop.LogEndsWith(file + ".missing", "Log file closed", asked));
                Check(!ServerStop.SaysItHasShutDown(new object(), asked) && !ServerStop.SaysItHasShutDown(null, asked) && !ServerStop.SaysItHasShutDown(new Throws(), asked));
            }
            finally { File.Delete(file); }
        });
        Test("a program that runs is found by its file, one that doesn't run is not", () => Check(
            ServerStop.RunsFrom(Environment.ProcessPath) && !ServerStop.RunsFrom(Path.Combine(Path.GetTempPath(), "wgsm-no-such-server.exe"))));
        Test("only a game that says so counts as one that can only be ended", () => Check(
            ServerStop.EndsWithoutShutdown(new OnlyEnds()) && !ServerStop.EndsWithoutShutdown(new QuitsLikeRust()) && !ServerStop.EndsWithoutShutdown(null)));
        Test("a line becomes key presses that end with Enter", () =>
        {
            ushort[][] keys = ServerStop.KeysFor("/a", c => c == '/' ? (short)0x137 : (short)0x41);
            Check(keys.Length == 6 && keys[0][0] == 1 && keys[1][0] == 0, "Each key is pressed and released");
            Check(keys[0][1] == 0x37 && keys[0][2] == '/' && keys[0][3] == 0x10, "A character on a shifted key keeps its character and says so");
            Check(keys[2][1] == 0x41 && keys[2][2] == 'a' && keys[2][3] == 0, "A plain key");
            Check(keys[4][1] == 0x0D && keys[4][2] == '\r', "Enter comes last");
            Check(ServerStop.KeysFor("é", c => (short)-1)[0][1] == 0, "A character the keyboard doesn't have is sent without a key");
            Check(!ServerStop.TypeIntoConsole(null, "x"), "No process, nothing typed");
        });
        Test("a missing process counts as closed", () => Check(ServerStop.HasExited(null) && ServerStop.SendCtrlC(null) && !ServerStop.WasKilled(null)));

        Test("7 Days to Die: the Telnet console is read from serverconfig.xml", () =>
        {
            string file = TempFile();
            File.WriteAllText(file, "<?xml version=\"1.0\"?>\n<ServerSettings>\n\t<property name=\"TelnetEnabled\"\t\tvalue=\"true\"/>\n\t<property name=\"TelnetPort\" value=\"8081\"/>\n\t<!-- <property name=\"TelnetPort\" value=\"9\"/> -->\n\t<property name=\"TelnetPassword\" value=\"s3cret\"/>\n</ServerSettings>");
            SdtdTelnet.Settings read = SdtdTelnet.Read(file);
            Check(read != null && read.Enabled && read.Port == 8081 && read.Password == "s3cret", "Settings were not read");

            File.WriteAllText(file, "<ServerSettings><property name=\"TelnetEnabled\" value=\"false\"/><property name=\"TelnetPort\" value=\"8081\"/></ServerSettings>");
            Check(!SdtdTelnet.Read(file).Enabled, "A console that is switched off counted as on");

            File.WriteAllText(file, "<ServerSettings><property name=\"TelnetEnabled\" value=\"true\"/></ServerSettings>");
            Check(!SdtdTelnet.Read(file).Enabled, "Without a port in the file nothing may be sent");

            File.WriteAllText(file, "<ServerSettings><property name=");
            Check(SdtdTelnet.Read(file) == null && SdtdTelnet.Read(file + ".missing") == null, "A broken or missing file must give nothing");
            Check(!SdtdTelnet.Shutdown(Environment.ProcessId, file + ".missing"), "Without a file nothing may be sent");
        });

        Test("7 Days to Die: shutdown is sent after the password, and only after the right one", () =>
        {
            using (var console = new FakeTelnet("s3cret"))
            {
                Check(SdtdTelnet.Send(new SdtdTelnet.Settings { Enabled = true, Port = console.Port, Password = "s3cret" }, "shutdown", 4000), "The command was not taken");
                Check(console.WaitForLines(2) && console.Lines[0] == "s3cret" && console.Lines[1] == "shutdown", "The console got: " + string.Join(" | ", console.Lines));
            }

            using (var console = new FakeTelnet("s3cret"))
            {
                Check(!SdtdTelnet.Send(new SdtdTelnet.Settings { Enabled = true, Port = console.Port, Password = "wrong" }, "shutdown", 1500), "A wrong password counted as sent");
                console.WaitForLines(1);
                Check(console.Lines.Count == 1 && !console.Lines.Contains("shutdown"), "A command or a second try followed a wrong password");
            }
        });

        Test("7 Days to Die: a console without a password takes the command at once, a closed port takes none", () =>
        {
            int port;
            using (var console = new FakeTelnet(string.Empty))
            {
                port = console.Port;
                Check(SdtdTelnet.Send(new SdtdTelnet.Settings { Enabled = true, Port = port }, "shutdown", 4000), "The command was not taken");
                Check(console.WaitForLines(1) && console.Lines[0] == "shutdown", "The console got: " + string.Join(" | ", console.Lines));
            }

            Check(!SdtdTelnet.Send(new SdtdTelnet.Settings { Enabled = true, Port = port }, "shutdown", 1500), "A closed port counted as sent");

            using (var console = new FakeTelnet(string.Empty) { Silent = true })
            {
                Check(!SdtdTelnet.Send(new SdtdTelnet.Settings { Enabled = true, Port = console.Port }, "shutdown", 700), "A console that never names the command counted as taken");
            }

            using (var console = new FakeTelnet(string.Empty) { HangsUp = true })
            {
                Check(SdtdTelnet.Send(new SdtdTelnet.Settings { Enabled = true, Port = console.Port }, "shutdown", 4000), "A console that closes after the command did not count as taken");
            }
        });

        if (OperatingSystem.IsWindows())
        {
            Test("7 Days to Die: the command only goes to a Telnet console of the server itself", () =>
            {
                using (var console = new FakeTelnet(string.Empty))
                {
                    Check(SdtdTelnet.ListenerProcess(console.Port) == Environment.ProcessId, "The listener of the port was not found");

                    string file = TempFile();
                    File.WriteAllText(file, "<ServerSettings><property name=\"TelnetEnabled\" value=\"true\"/><property name=\"TelnetPort\" value=\"" + console.Port + "\"/></ServerSettings>");
                    Check(!SdtdTelnet.Shutdown(4, file), "The command went to the console of another program");
                    Thread.Sleep(300);
                    Check(console.Lines.Count == 0, "The console of another program got: " + string.Join(" | ", console.Lines));

                    Check(SdtdTelnet.Shutdown(Environment.ProcessId, file), "The own console did not get the command");
                    Check(console.WaitForLines(1) && console.Lines[0] == "shutdown", "The console got: " + string.Join(" | ", console.Lines));
                }
            });
        }

        if (!OperatingSystem.IsWindows())
        {
            Console.WriteLine("SKIP Console checks need Windows.");
            return _failed;
        }

        // WindowsGSM is a window program without a console of its own, so redirect the output, e.g. with | more
        Console.Out.Flush();
        FreeConsole();

        foreach (bool embedded in new[] { true, false })
        {
            Test("CTRL+C lets the server save and close, " + (embedded ? "embedded" : "own window"), () =>
            {
                string file = TempFile();
                using (var p = StartServer(file, 3000, embedded))
                {
                    Check(ServerStop.SendCtrlC(p), "CTRL+C was not sent");
                    Check(!p.HasExited, "The server was closed before it could save");
                    Check(ServerStop.WaitForExit(p, 15000) && p.ExitCode == 0 && File.ReadAllText(file) == "saved", "The server did not save");
                    Check(!ServerStop.WasKilled(p), "A clean exit counted as killed");
                }
            });
        }

        Test("two servers can be stopped at the same moment", () =>
        {
            string a = TempFile(), b = TempFile();
            using (var first = StartServer(a, 2000, true))
            using (var second = StartServer(b, 2000, true))
            {
                bool one = false, two = false;
                var threads = new[] { new Thread(() => one = ServerStop.Request(first)), new Thread(() => two = ServerStop.Request(second)) };
                foreach (var t in threads) t.Start();
                foreach (var t in threads) t.Join();
                Check(one && two, "One server could not be asked to close");
                Check(ServerStop.WaitForExit(first, 15000) && ServerStop.WaitForExit(second, 15000), "A server did not close");
                Check(File.ReadAllText(a) == "saved" && File.ReadAllText(b) == "saved", "A server did not save");
            }
        });

        Test("a server started during another stop still reacts to CTRL+C", () =>
        {
            string a = TempFile(), b = TempFile();
            using (var first = StartServer(a, 100, true))
            {
                var stop = new Thread(() => ServerStop.SendCtrlC(first));
                stop.Start();
                Thread.Sleep(400);
                using (var second = StartServer(b, 100, true))
                {
                    stop.Join();
                    Check(ServerStop.SendCtrlC(second) && ServerStop.WaitForExit(second, 10000), "CTRL+C is ignored by the new server");
                    Check(File.ReadAllText(b) == "saved", "The new server did not save");
                }
            }
        });

        Test("a server that WindowsGSM picked up is stopped by its process ID", () =>
        {
            string file = TempFile();
            using (var own = StartServer(file, 1000, true))
            using (var picked = Process.GetProcessById(own.Id))
            {
                Check(ServerStop.Request(picked) && ServerStop.WaitForExit(picked, 10000) && File.ReadAllText(file) == "saved", "Not saved");
            }
        });

        Test("a stop command for a picked-up server without a window becomes CTRL+C", () =>
        {
            string file = TempFile();
            using (var own = StartServer(file, 1000, true))
            using (var picked = Process.GetProcessById(own.Id))
            {
                ServerStop.SendCommand(picked, "stop");
                Check(ServerStop.WaitForExit(picked, 10000) && File.ReadAllText(file) == "saved", "Not saved");
            }
        });

        {
            Test("a typed line reaches a console that reads the keyboard itself", () =>
            {
                string file = TempFile(), ready = file + ".ready";
                Files.Add(ready);
                using (var p = Process.Start(new ProcessStartInfo(Environment.ProcessPath, "--fake-console \"" + file + "\"")
                { UseShellExecute = true, WindowStyle = ProcessWindowStyle.Minimized }))
                {
                    for (int i = 0; i < 100 && !File.Exists(ready); i++) Thread.Sleep(100);
                    Check(File.Exists(ready), "The fake console did not start");
                    Check(ServerStop.TypeIntoConsole(p, "/shutdown"), "The console could not be reached");
                    Check(ServerStop.WaitForExit(p, 15000) && p.ExitCode == 0, "The line did not arrive");
                    Check(File.ReadAllText(file) == "/shutdown", "Another line arrived: " + File.ReadAllText(file));
                }
            });
        }

        Test("a killed server is recognized", () =>
        {
            using (var p = StartServer(TempFile(), 100, true))
            {
                ServerStop.Kill(p);
                p.WaitForExit();
                Check(ServerStop.WasKilled(p), "Exit code " + p.ExitCode);
                Check(ServerStop.WasForced(p, null) && ServerStop.WasForced(p, new QuitsLikeRust()), "A kill by WindowsGSM did not count as forced");
                Check(ServerStop.WasEndedHere(p), "WindowsGSM doesn't know that it ended this one");
            }
        });

        Test("a server that ends itself with exit code -1 after saving is not called killed, if its class says so", () =>
        {
            string file = TempFile();
            using (var p = StartServer(file, -1, true))
            {
                Check(ServerStop.SendCtrlC(p), "CTRL+C was not sent");
                Check(ServerStop.WaitForExit(p, 15000) && p.ExitCode == -1 && File.ReadAllText(file) == "saved", "The server did not save");
                Check(!ServerStop.WasForced(p, new QuitsLikeRust()), "Its own exit counted as forced");
                Check(ServerStop.WasForced(p, null) && ServerStop.WasForced(p, new WithField()), "Exit code -1 of other games has to count as forced");
                Check(!ServerStop.WasEndedHere(p), "WindowsGSM did not end this one");
            }
        });

        foreach (string file in Files) try { File.Delete(file); } catch (IOException) { }
        Console.WriteLine(_failed == 0 ? "All stop checks passed." : _failed + " stop checks failed.");
        return _failed;
    }

    static readonly List<string> Files = new List<string>();

    // Speaks like the Telnet console of the game: asks for the password when one is set, then takes lines
    sealed class FakeTelnet : IDisposable
    {
        readonly System.Net.Sockets.TcpListener _listener = new System.Net.Sockets.TcpListener(System.Net.IPAddress.Loopback, 0);
        readonly string _password;
        public readonly List<string> Lines = new List<string>();
        public bool Silent, HangsUp;
        public int Port { get { return ((System.Net.IPEndPoint)_listener.LocalEndpoint).Port; } }

        public FakeTelnet(string password)
        {
            _password = password;
            _listener.Start();
            var thread = new Thread(Serve) { IsBackground = true };
            thread.Start();
        }

        void Serve()
        {
            try
            {
                while (true)
                {
                    using (var client = _listener.AcceptTcpClient())
                    using (var reader = new StreamReader(client.GetStream()))
                    using (var writer = new StreamWriter(client.GetStream()) { AutoFlush = true, NewLine = "\r\n" })
                    {
                        bool loggedIn = _password.Length == 0;
                        writer.WriteLine(loggedIn ? "*** Connected with 7DTD server.\r\nPress 'help' to get a list of all commands. Press 'exit' to end session." : "Please enter password:");
                        string line;
                        while ((line = reader.ReadLine()) != null)
                        {
                            lock (Lines) Lines.Add(line);
                            if (loggedIn && HangsUp) { break; }
                            if (loggedIn) { if (!Silent) { writer.WriteLine("Executing command '" + line + "'"); } continue; }
                            loggedIn = line == _password;
                            writer.WriteLine(loggedIn ? "Logon successful.\r\n*** Connected with 7DTD server." : "Password incorrect, please enter password:");
                        }
                    }
                }
            }
            catch (Exception) { } // The listener was closed
        }

        public bool WaitForLines(int count)
        {
            for (int i = 0; i < 50; i++)
            {
                lock (Lines) if (Lines.Count >= count) return true;
                Thread.Sleep(100);
            }
            return false;
        }

        public void Dispose() { _listener.Stop(); }
    }

    static string TempFile()
    {
        string file = Path.Combine(Path.GetTempPath(), "wgsm-stop-" + Guid.NewGuid().ToString("N") + ".txt");
        Files.Add(file);
        return file;
    }

    // its own console, as with WindowsGSM, which is a window program without one
    static Process StartServer(string file, int saveMs, bool embedded)
    {
        var server = Process.Start(new ProcessStartInfo(Environment.ProcessPath, "--fake-server \"" + file + "\" " + saveMs)
        { UseShellExecute = !embedded, CreateNoWindow = embedded, WindowStyle = ProcessWindowStyle.Minimized });
        string ready = file + ".ready";
        Files.Add(ready);
        for (int i = 0; i < 100 && !File.Exists(ready); i++) Thread.Sleep(100);
        Check(File.Exists(ready), "The fake server did not start");
        return server;
    }

    // Reads key by key the way the console of Heat does and ends on its shutdown command
    static int FakeConsole(string file)
    {
        var line = new System.Text.StringBuilder();
        File.WriteAllText(file + ".ready", "");
        var until = DateTime.UtcNow.AddSeconds(60);
        while (DateTime.UtcNow < until)
        {
            if (!Console.KeyAvailable) { Thread.Sleep(50); continue; }
            var key = Console.ReadKey(true);
            if (key.Key != ConsoleKey.Enter) { line.Append(key.KeyChar); continue; }
            File.WriteAllText(file, line.ToString());
            return line.ToString() == "/shutdown" ? 0 : 3;
        }
        return 7;
    }

    static int FakeServer(string file, int saveMs)
    {
        var stop = new ManualResetEventSlim();
        Console.CancelKeyPress += (s, e) => { e.Cancel = true; stop.Set(); };
        File.WriteAllText(file + ".ready", "");
        if (!stop.Wait(60000)) return 7;
        // Minus one: saves at once and leaves the way Rust does
        Thread.Sleep(Math.Max(0, saveMs));
        File.WriteAllText(file, "saved");
        return saveMs < 0 ? -1 : 0;
    }

    static void Check(bool condition, string message = "Wrong value")
    { if (!condition) throw new Exception(message); }

    static void Test(string name, Action action)
    {
        try { action(); Console.WriteLine("PASS " + name); }
        catch (Exception e) { _failed++; Console.WriteLine("FAIL " + name + ": " + e.Message); }
    }
}

namespace WindowsGSM.Functions
{
    // The real one needs the WindowsGSM window
    static class ServerConsole
    {
        public static void SendMessageToMainWindow(IntPtr window, string message) => throw new NotSupportedException();
    }
}
