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
            var response = _udpClient.Receive(ref _endPoint);
#if DEBUG
            Console.WriteLine($"Got Data from UDP client: {string.Join(",", response)} , asci: {string.Join(",", response.Select((b) => (char)b))}");
#endif

            return response;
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
