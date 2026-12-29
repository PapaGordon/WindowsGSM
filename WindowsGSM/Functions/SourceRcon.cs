// Made by PapaGordon
using System;
using System.Collections.Generic;
using System.IO;
using System.Net.Sockets;
using System.Text;

namespace WindowsGSM.Functions
{
    /// <summary>
    /// Sends one command over RCON and tells whether the server took it.
    /// Used for running servers that WindowsGSM picked up without their console.
    /// </summary>
    public static class SourceRcon
    {
        public static bool Send(string address, int port, string password, string command)
        {
            string answer;
            return Send(address, port, password, command, out answer);
        }

        /// <summary>The answer is what the server wrote back, empty when it wrote nothing or closed the connection.</summary>
        public static bool Send(string address, int port, string password, string command, out string answer)
        {
            answer = string.Empty;
            try
            {
                using (var client = new TcpClient())
                {
                    if (!client.ConnectAsync(address, port).Wait(5000))
                        return false;

                    client.ReceiveTimeout = 10000;
                    client.SendTimeout = 5000;
                    var stream = client.GetStream();

                    WritePacket(stream, 1, 3, password);
                    // Login: Source and Project Zomboid send an empty packet first, then the answer to the login,
                    // Minecraft only the answer. An ID of -1 in it means a wrong password.
                    int id, type;
                    string text;
                    do { id = ReadPacket(stream, out type, out text); } while (type != 2);
                    if (id == -1)
                        return false;

                    WritePacket(stream, 2, 2, command);
                    try
                    {
                        do { id = ReadPacket(stream, out type, out text); } while (id != 2);
                        answer = text;
                    }
                    catch (IOException) { } // A stop command may close the connection before replying
                    return true;
                }
            }
            catch (Exception)
            {
                return false;
            }
        }

        /// <summary>Uses the RCON settings from server.properties.</summary>
        public static bool SendToMinecraft(string root, string command)
        {
            if (string.IsNullOrEmpty(root))
                return false;

            Dictionary<string, string> settings = ReadSettings(Path.Combine(root, "server.properties"));
            string enabled, portText, password;
            int port;
            if (!settings.TryGetValue("enable-rcon", out enabled) || !enabled.Equals("true", StringComparison.OrdinalIgnoreCase))
                return false;
            if (!settings.TryGetValue("rcon.password", out password) || password.Length == 0)
                return false;
            if (!settings.TryGetValue("rcon.port", out portText) || !int.TryParse(portText, out port))
                port = 25575;

            // RCON listens on server-ip when it is set, otherwise on all addresses
            string host;
            return Send(settings.TryGetValue("server-ip", out host) && host.Length > 0 ? host : "127.0.0.1", port, password, command);
        }

        /// <summary>Reads key=value lines. Empty when the file is missing or locked.</summary>
        public static Dictionary<string, string> ReadSettings(string file)
        {
            var settings = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            try
            {
                if (!File.Exists(file))
                    return settings;

                foreach (string line in File.ReadAllLines(file))
                {
                    int split = line.IndexOf('=');
                    if (split > 0 && !line.TrimStart().StartsWith("#"))
                        settings[line.Substring(0, split).Trim()] = line.Substring(split + 1).Trim();
                }
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            return settings;
        }

        private static void WritePacket(Stream stream, int id, int type, string body)
        {
            byte[] text = Encoding.UTF8.GetBytes(body);
            var packet = new byte[14 + text.Length];
            BitConverter.GetBytes(10 + text.Length).CopyTo(packet, 0);
            BitConverter.GetBytes(id).CopyTo(packet, 4);
            BitConverter.GetBytes(type).CopyTo(packet, 8);
            text.CopyTo(packet, 12);
            stream.Write(packet, 0, packet.Length);
            stream.Flush();
        }

        // Returns the request ID of the next packet. Its body is the text between the type and the two closing zeros.
        private static int ReadPacket(Stream stream, out int type, out string body)
        {
            type = 0;
            body = string.Empty;
            int length = BitConverter.ToInt32(ReadExactly(stream, 4), 0);
            if (length < 10 || length > 1 << 20)
                throw new IOException("Invalid RCON packet");
            byte[] packet = ReadExactly(stream, length);
            type = BitConverter.ToInt32(packet, 4);
            body = Encoding.UTF8.GetString(packet, 8, length - 10).TrimEnd('\0');
            return BitConverter.ToInt32(packet, 0);
        }

        private static byte[] ReadExactly(Stream stream, int count)
        {
            var buffer = new byte[count];
            int read = 0;
            while (read < count)
            {
                int n = stream.Read(buffer, read, count - read);
                if (n <= 0)
                    throw new IOException("RCON connection closed");
                read += n;
            }
            return buffer;
        }
    }
}
