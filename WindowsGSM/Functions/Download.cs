// Made by PapaGordon
using System;
using System.IO;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

namespace WindowsGSM.Functions
{
    /// <summary>Downloads that either arrive completely or leave nothing behind</summary>
    internal static class Download
    {
        // Only for the time until a server answers. A big file may take as long as it needs, as long as data keeps coming.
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

        /// <summary>The file only gets its name once it has arrived completely. An existing file stays until then.</summary>
        public static async Task ToFile(string url, string path)
        {
            string part = path + ".part";
            try
            {
                using (var timeout = new CancellationTokenSource(Silence))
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
                        }

                        long? expected = response.Content.Headers.ContentLength;
                        if (expected != null && target.Length != expected)
                        {
                            throw new IOException($"The download from {new Uri(url).Host} was cut off.");
                        }
                    }
                }

                File.Move(part, path, true);
            }
            catch (OperationCanceledException) { throw NoAnswer(url); }
            finally
            {
                try { File.Delete(part); } catch (IOException) { }
            }
        }

        private static IOException NoAnswer(string url) => new IOException($"{new Uri(url).Host} does not answer.");
    }
}
