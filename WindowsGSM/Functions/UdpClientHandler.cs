using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Sockets;

namespace WindowsGSM.Functions
{
    public sealed class UdpClientHandler : IDisposable
    {
        private IPEndPoint _endPoint;
        private readonly UdpClient _udpClient;
        private bool _disposed;

        public UdpClientHandler(IPEndPoint endPoint)
        {
            this._endPoint = endPoint ?? throw new ArgumentNullException(nameof(endPoint));
            this._udpClient = new UdpClient();
            this._udpClient.Connect(_endPoint);
        }

        public IEnumerable<byte> GetResponse(IEnumerable<byte> requestData, int length, int sendTimeout, int receiveTimeout)
        {
            if (_disposed)
            {
                throw new ObjectDisposedException(nameof(UdpClient));
            }
            else if (sendTimeout <= 0)
            {
                throw new ArgumentException($"{nameof(sendTimeout)} must be more than zero.");
            }
            else if (receiveTimeout <= 0)
            {
                throw new ArgumentException($"{nameof(receiveTimeout)} must be more than zero.");
            }

            _udpClient.Client.SendTimeout = sendTimeout;
            _udpClient.Client.ReceiveTimeout = receiveTimeout;
            _udpClient.Send(requestData.ToArray(), length);
#if DEBUG
            Console.WriteLine($"Started GetResponse from address {_endPoint.Address} and port {_endPoint.Port}");
#endif
            var response = ReceiveWhole();
#if DEBUG
            Console.WriteLine($"Got Data from UDP client: {string.Join(",", response)} , asci: {string.Join(",", response.Select((b) => (char)b))}");
#endif

            return response;
        }

        // With many players the answer comes in several packets: FE FF FF FF, id, how many, which one, then the part.
        // Old games count in one byte and leave out the size, so the first part shows where the answer begins.
        private byte[] ReceiveWhole()
        {
            byte[] packet = _udpClient.Receive(ref _endPoint);
            if (packet.Length < 14 || BitConverter.ToInt32(packet, 0) != -2) { return packet; }

            int id = BitConverter.ToInt32(packet, 4);
            int start = new[] { 9, 10, 12 }.Where(i => i + 4 <= packet.Length && BitConverter.ToInt32(packet, i) == -1).DefaultIfEmpty(12).First();
            int count = start == 9 ? packet[8] & 0x0F : packet[8];
            var parts = new SortedDictionary<int, byte[]>();
            while (true)
            {
                if (packet.Length >= start && BitConverter.ToInt32(packet, 0) == -2 && BitConverter.ToInt32(packet, 4) == id)
                {
                    parts[start == 9 ? packet[8] >> 4 : packet[9]] = packet.Skip(start).ToArray();
                }

                if (parts.Count >= count) { return parts.Values.SelectMany(part => part).ToArray(); }
                packet = _udpClient.Receive(ref _endPoint);
            }
        }

        public void Dispose()
        {
            Dispose(true);
            GC.SuppressFinalize(this);
        }

        private void Dispose(bool disposing)
        {
            if (_disposed)
            {
                return;
            }

            if (disposing)
            {
            }

            _udpClient.Dispose();
            _disposed = true;
        }

        ~UdpClientHandler()
        {
            Dispose(false);
        }
    }
}
