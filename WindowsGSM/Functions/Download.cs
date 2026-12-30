using System;
using System.IO;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

namespace WindowsGSM.Functions
{
    // downloads that arrive completely or leave nothing behind
    internal static class Download
    {
        // Only until a server answers. A big file can take as long as it needs while data keeps coming.
        private static readonly TimeSpan Silence = TimeSpan.FromSeconds(60);
        private static readonly HttpClient Client = CreateClient();

        private static HttpClient CreateClient()
        {
            var client = new HttpClient { Timeout = Timeout.InfiniteTimeSpan };
            client.DefaultRequestHeaders.UserAgent.ParseAdd("WindowsGSM"); // GitHub refuses requests without a name
            return client;
        }

        public static async Task<string> GetText(string url)
        {
            using (var timeout = new CancellationTokenSource(Silence))
            {
                try { return await Client.GetStringAsync(url, timeout.Token); }
                catch (OperationCanceledException) { throw NoAnswer(url); }
            }
        }

        private static CancellationTokenSource Limited(CancellationToken cancel)
        {
            var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancel);
            timeout.CancelAfter(Silence);
            return timeout;
        }

        // The file only gets its name once it's complete. An existing file stays until then.
        // check: looks at the finished download, returns what's wrong or null. Failed = thrown away.
        // progress: gets the bytes so far
        public static async Task ToFile(string url, string path, Func<string, string> check = null, Action<long> progress = null, CancellationToken cancel = default)
        {
            string part = path + ".part";
            try
            {
                using (var timeout = Limited(cancel))
                using (var response = await Client.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, timeout.Token))
                {
                    response.EnsureSuccessStatusCode();
                    using (Stream source = await response.Content.ReadAsStreamAsync(timeout.Token))
                    using (var target = new FileStream(part, FileMode.Create, FileAccess.Write, FileShare.None, 81920, true))
                    {
                        var buffer = new byte[81920];
                        int read;
                        while ((read = await source.ReadAsync(buffer, timeout.Token)) > 0)
                        {
                            await target.WriteAsync(buffer.AsMemory(0, read));
                            timeout.CancelAfter(Silence);
                            progress?.Invoke(target.Position);
                        }

                        long? expected = response.Content.Headers.ContentLength;
                        if (expected != null && target.Length != expected)
                        {
                            throw new IOException($"The download from {new Uri(url).Host} was cut off.");
                        }
                    }
                }

                string wrong = check?.Invoke(part);
                if (wrong != null) { throw new InvalidDataException(wrong); }

                File.Move(part, path, true);
            }
            catch (OperationCanceledException) when (!cancel.IsCancellationRequested) { throw NoAnswer(url); }
            finally
            {
                try { File.Delete(part); } catch (IOException) { }
            }
        }

        // A check for ToFile: the file has to contain this text near its start.
        // Catches the error or login page a moved address sends instead of the file.
        public static Func<string, string> StartsLike(string marker, string wrong, int within = 1024 * 1024)
        {
            return file =>
            {
                using (var stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.Read))
                {
                    var start = new byte[Math.Min(within, stream.Length)];
                    int read = 0, got;
                    while (read < start.Length && (got = stream.Read(start, read, start.Length - read)) > 0) { read += got; }
                    return System.Text.Encoding.Latin1.GetString(start, 0, read).Contains(marker, StringComparison.Ordinal) ? null : wrong;
                }
            };
        }

        private static IOException NoAnswer(string url) => new IOException($"{new Uri(url).Host} does not answer.");
    }
}
