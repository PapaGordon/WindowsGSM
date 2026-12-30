// Takes the place of a game server. Files in its folder tell it what to do.
// C# 5, because Windows PowerShell compiles it.
using System;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;

public static class StandIn
{
    private static readonly string Folder = AppDomain.CurrentDomain.BaseDirectory;

    private static string In(string name) { return Path.Combine(Folder, name); }

    private static bool Take(string name)
    {
        if (!File.Exists(In(name))) { return false; }
        for (int i = 0; i < 20; i++)
        {
            try { File.Delete(In(name)); return true; }
            catch (IOException) { Thread.Sleep(20); }
            catch (UnauthorizedAccessException) { Thread.Sleep(20); }
        }
        return true;
    }

    public static int Main(string[] args)
    {
        Console.WriteLine("Stand-in is up");
        Start(delegate { Answer(int.Parse(args[0])); });
        Start(Listen);

        DateTime started = DateTime.UtcNow;
        while (true)
        {
            if (Take("crash")) { return 3; }
            if (Take("close")) { return 0; }
            // Stays there, so every start ends like this
            if (File.Exists(In("crash-soon")) && DateTime.UtcNow - started > TimeSpan.FromSeconds(4)) { return 3; }
            Thread.Sleep(50);
        }
    }

    private static void Start(ThreadStart work)
    {
        var thread = new Thread(work);
        thread.IsBackground = true;
        thread.Start();
    }

    private static void Listen()
    {
        string line;
        while ((line = Console.ReadLine()) != null)
        {
            if (line.Trim() != "stop") { Console.WriteLine("Heard: " + line); continue; }
            if (File.Exists(In("deaf"))) { Console.WriteLine("Not now"); continue; }

            Console.WriteLine("Saving");
            Thread.Sleep(300);
            Environment.Exit(0);
        }
    }

    // The way Steam servers answer: name, map and players
    private static void Answer(int port)
    {
        using (var socket = new UdpClient(new IPEndPoint(IPAddress.Loopback, port)))
        {
            while (true)
            {
                try
                {
                    var from = new IPEndPoint(IPAddress.Any, 0);
                    byte[] question = socket.Receive(ref from);
                    if (question.Length < 5 || File.Exists(In("hang"))) { continue; }

                    var answer = new MemoryStream();
                    answer.Write(new byte[] { 0xFF, 0xFF, 0xFF, 0xFF }, 0, 4);
                    if (question[4] == 0x54)
                    {
                        byte players = File.Exists(In("players")) ? (byte)1 : (byte)0;
                        answer.WriteByte(0x49); answer.WriteByte(17);
                        foreach (string text in new[] { "Stand-in", "map", "folder", "game" }) { Write(answer, text); }
                        answer.Write(new byte[] { 0, 0, players, 10, 0, (byte)'d', (byte)'w', 0, 0 }, 0, 9);
                        Write(answer, "1"); answer.WriteByte(0);
                    }
                    else if (question[4] == 0x55) { answer.WriteByte(0x44); answer.WriteByte(0); }
                    else { continue; }
                    socket.Send(answer.ToArray(), (int)answer.Length, from);
                }
                catch (SocketException) { }
            }
        }
    }

    private static void Write(Stream to, string text)
    {
        byte[] bytes = Encoding.UTF8.GetBytes(text + "\0");
        to.Write(bytes, 0, bytes.Length);
    }
}
