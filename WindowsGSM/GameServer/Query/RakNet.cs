// Made by PapaGordon
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Text;
using System.Threading.Tasks;
using WindowsGSM.Functions;

namespace WindowsGSM.GameServer.Query
{
    /// <summary>The question that Minecraft: Bedrock Edition asks for its server list. The answer has no player names.</summary>
    public class RakNet : QueryTemplate
    {
        private static readonly byte[] Magic = { 0x00, 0xFF, 0xFF, 0x00, 0xFE, 0xFE, 0xFE, 0xFE, 0xFD, 0xFD, 0xFD, 0xFD, 0x12, 0x34, 0x56, 0x78 };
        private const byte Ping = 0x01;
        private const byte Pong = 0x1C;
        private const int TextStart = 1 + 8 + 8 + 16 + 2; // Kind, time, server ID, magic, length

        private IPEndPoint _endPoint;
        private int _timeout;

        public void SetAddressPort(string address, int port, int timeout = 5)
        {
            _endPoint = new IPEndPoint(IPAddress.Parse(address), port);
            _timeout = timeout * 1000;
        }

        public Task<Dictionary<string, string>> GetInfo()
        {
            return Task.Run(() =>
            {
                try
                {
                    byte[] request = new[] { Ping }.Concat(new byte[8]).Concat(Magic).Concat(new byte[8]).ToArray();
                    byte[] answer;
                    using (var udp = new UdpClientHandler(_endPoint))
                    {
                        answer = udp.GetResponse(request, request.Length, _timeout, _timeout).ToArray();
                    }

                    if (answer.Length < TextStart || answer[0] != Pong) { return null; }

                    // MCPE;Name;Protocol;Version;Players;MaxPlayers;Server ID;World;...
                    int length = (answer[TextStart - 2] << 8) | answer[TextStart - 1];
                    string[] parts = Encoding.UTF8.GetString(answer, TextStart, Math.Min(length, answer.Length - TextStart)).Split(';');

                    // A name with a semicolon moves everything behind it, so nothing is better than a wrong number
                    if (parts.Length < 6 || !int.TryParse(parts[4], out _) || !int.TryParse(parts[5], out _)) { return null; }

                    return new Dictionary<string, string> { ["Name"] = parts[1], ["Version"] = parts[3], ["Players"] = parts[4], ["MaxPlayers"] = parts[5] };
                }
                catch (Exception)
                {
                    return null; // No answer
                }
            });
        }

        public async Task<string> GetPlayersAndMaxPlayers()
        {
            var info = await GetInfo();
            return info == null ? null : info["Players"] + '/' + info["MaxPlayers"];
        }

        public Task<List<PlayerData>> GetPlayersData() => Task.FromResult<List<PlayerData>>(null);
    }
}
