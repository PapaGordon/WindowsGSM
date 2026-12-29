// Made by PapaGordon
using System;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Text;
using System.Xml.Linq;

namespace WindowsGSM.Functions
{
    /// <summary>
    /// 7 Days to Die takes neither CTRL+C nor a close request for its window. The way the game itself offers
    /// to save and shut down is the command "shutdown" on its Telnet console. This class reads where that console
    /// listens from serverconfig.xml and sends the command, to this computer only.
    /// </summary>
    public static class SdtdTelnet
    {
        public sealed class Settings
        {
            public bool Enabled;
            public int Port;
            public string Password = string.Empty;
        }

        /// <summary>What serverconfig.xml says about the Telnet console. Null when the file can't be read.</summary>
        public static Settings Read(string configFile)
        {
            try
            {
                var settings = new Settings();
                bool portNamed = false;
                foreach (XElement property in XDocument.Load(configFile).Descendants("property"))
                {
                    string name = (string)property.Attribute("name") ?? string.Empty;
                    string value = ((string)property.Attribute("value") ?? string.Empty).Trim();
                    if (name.Equals("TelnetEnabled", StringComparison.OrdinalIgnoreCase)) { settings.Enabled = value.Equals("true", StringComparison.OrdinalIgnoreCase); }
                    else if (name.Equals("TelnetPort", StringComparison.OrdinalIgnoreCase)) { portNamed = int.TryParse(value, out settings.Port) && settings.Port > 0 && settings.Port <= 65535; }
                    else if (name.Equals("TelnetPassword", StringComparison.OrdinalIgnoreCase)) { settings.Password = value; }
                }

                // Without a port in the file nobody can say which server would get the command
                if (!portNamed) { settings.Enabled = false; }
                return settings;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is System.Xml.XmlException || e is ArgumentException || e is NotSupportedException)
            {
                return null;
            }
        }

        /// <summary>
        /// Asks the server to save and shut down. False when its Telnet console is off, belongs to another program
        /// or does not take the command. The server is then stopped the way it was before.
        /// </summary>
        public static bool Shutdown(int processId, string configFile)
        {
            Settings settings = Read(configFile);
            if (settings == null || !settings.Enabled) { return false; }

            // Two servers with the same Telnet port: only the first one listens there. The command must not reach it.
            if (ListenerProcess(settings.Port) != processId) { return false; }

            return Send(settings, "shutdown", 5000);
        }

        /// <summary>Logs in when the console asks for the password and sends one command. True when the console took it.</summary>
        public static bool Send(Settings settings, string command, int stepMs)
        {
            try
            {
                using (var client = new TcpClient())
                {
                    if (!client.ConnectAsync(IPAddress.Loopback, settings.Port).Wait(stepMs)) { return false; }

                    NetworkStream stream = client.GetStream();
                    if (!string.IsNullOrEmpty(settings.Password))
                    {
                        if (!ReadUntil(stream, stepMs, "password")) { return false; }
                        Write(stream, settings.Password);

                        // A wrong password is asked for again. Three wrong ones lock the console, so there is no second try.
                        if (!ReadUntil(stream, stepMs, "successful")) { return false; }
                    }
                    else
                    {
                        ReadUntil(stream, Math.Min(stepMs, 1000), "Press 'help'");
                    }

                    Write(stream, command);

                    // The server answers or closes the connection while it shuts down. Both are fine.
                    ReadUntil(stream, Math.Min(stepMs, 2000), "\n");
                    return true;
                }
            }
            catch (Exception e) when (e is SocketException || e is IOException || e is ObjectDisposedException || e is AggregateException || e is InvalidOperationException)
            {
                return false;
            }
        }

        private static void Write(NetworkStream stream, string line)
        {
            byte[] bytes = Encoding.UTF8.GetBytes(line + "\r\n");
            stream.Write(bytes, 0, bytes.Length);
            stream.Flush();
        }

        // True as soon as the text has come. False when the time is over or the other side has closed.
        private static bool ReadUntil(NetworkStream stream, int milliseconds, string text)
        {
            var seen = new StringBuilder();
            var buffer = new byte[2048];
            DateTime end = DateTime.UtcNow.AddMilliseconds(milliseconds);
            while (true)
            {
                int left = (int)(end - DateTime.UtcNow).TotalMilliseconds;
                if (left <= 0) { return false; }

                stream.ReadTimeout = left;
                int count;
                try { count = stream.Read(buffer, 0, buffer.Length); }
                catch (IOException) { return false; }
                if (count <= 0) { return false; }

                seen.Append(Encoding.UTF8.GetString(buffer, 0, count));
                if (seen.ToString().IndexOf(text, StringComparison.OrdinalIgnoreCase) >= 0) { return true; }
            }
        }

        [DllImport("iphlpapi.dll", SetLastError = true)]
        private static extern uint GetExtendedTcpTable(IntPtr table, ref int size, bool sorted, int family, int kind, uint reserved);

        private const int AF_INET = 2;
        private const int TCP_TABLE_OWNER_PID_LISTENER = 3;

        /// <summary>The process that listens on this TCP port, or -1 when nobody does or Windows doesn't say</summary>
        public static int ListenerProcess(int port)
        {
            IntPtr table = IntPtr.Zero;
            try
            {
                int size = 0;
                GetExtendedTcpTable(IntPtr.Zero, ref size, false, AF_INET, TCP_TABLE_OWNER_PID_LISTENER, 0);
                if (size <= 0) { return -1; }

                // The table can grow between the two calls
                size += 4096;
                table = Marshal.AllocHGlobal(size);
                if (GetExtendedTcpTable(table, ref size, false, AF_INET, TCP_TABLE_OWNER_PID_LISTENER, 0) != 0) { return -1; }

                // Rows of six numbers: state, local address, local port, remote address, remote port, process
                int rows = Marshal.ReadInt32(table);
                for (int i = 0; i < rows; i++)
                {
                    IntPtr row = IntPtr.Add(table, 4 + i * 24);
                    int local = (Marshal.ReadByte(row, 8) << 8) | Marshal.ReadByte(row, 9);
                    if (local == port) { return Marshal.ReadInt32(row, 20); }
                }

                return -1;
            }
            catch (Exception e) when (e is DllNotFoundException || e is EntryPointNotFoundException || e is OutOfMemoryException)
            {
                return -1; // Tests outside Windows
            }
            finally
            {
                if (table != IntPtr.Zero) { Marshal.FreeHGlobal(table); }
            }
        }
    }
}
