using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using WindowsGSM.Functions;

// The update of WindowsGSM itself against a small server of its own. The swap with the real program is in tests/RealServers.
static class AppUpdateChecks
{
    static readonly byte[] NewExe = Encoding.UTF8.GetBytes(new string('n', 300000));

    public static void Run(string root)
    {
        string folder = Path.Combine(root, "app-update");
        Directory.CreateDirectory(folder);
        string url = $"http://localhost:{FreePort()}/";
        var pages = new Dictionary<string, byte[]>();
        using (var server = new HttpListener())
        {
            server.Prefixes.Add(url);
            server.Start();
            _ = Task.Run(async () =>
            {
                while (true)
                {
                    HttpListenerContext request;
                    try { request = await server.GetContextAsync(); } catch (Exception) { return; }
                    byte[] page;
                    lock (pages) { pages.TryGetValue(request.Request.Url.AbsolutePath, out page); }
                    if (page == null) { request.Response.StatusCode = 404; }
                    else { try { request.Response.OutputStream.Write(page); } catch (Exception) { } }
                    try { request.Response.Close(); } catch (Exception) { }
                }
            });

            string source = AppUpdate.Source;
            AppUpdate.Source = url + "latest";
            try { Checks(folder, url, pages); }
            finally { AppUpdate.Source = source; }
        }
    }

    static void Checks(string folder, string url, Dictionary<string, byte[]> pages)
    {
        string hash = Convert.ToHexString(SHA256.HashData(NewExe)).ToLowerInvariant();
        void Page(string path, string text) { lock (pages) { pages["/" + path] = Encoding.UTF8.GetBytes(text); } }
        string Release(string version, string digest, int size) =>
            "{\"tag_name\":\"v" + version + "\",\"html_url\":\"https://example.org/notes\",\"assets\":["
            + "{\"name\":\"WindowsGSM-v" + version + "-SHA256SUMS.txt\",\"size\":10,\"browser_download_url\":\"" + url + "sums\"},"
            + "{\"name\":\"WindowsGSM.exe\",\"size\":" + size + ",\"digest\":" + (digest == null ? "null" : "\"sha256:" + digest + "\"") + ",\"browser_download_url\":\"" + url + "exe\"}]}";

        lock (pages) { pages["/exe"] = NewExe; }
        Page("latest", Release("2.0.0.0", hash, NewExe.Length));
        Page("sums", hash + "  WindowsGSM.exe\n" + new string('0', 64) + "  WindowsGSM-v2.0.0.0-win-x64.zip\n");

        var release = AppUpdate.Look(new Version("1.9.9.9")).Result;
        Equal("2.0.0.0", release.Version.ToString());
        Equal("https://example.org/notes", release.Page);
        Equal(null, AppUpdate.Look(new Version("2.0.0.0")).Result);
        Equal(null, AppUpdate.Look(new Version("2.0.1.0")).Result); // never back to an older one
        Equal(null, AppUpdate.Parse("{\"tag_name\":\"v3.0.0.0\",\"assets\":[]}")); // published, files still missing
        Equal(null, AppUpdate.Parse("{\"tag_name\":\"nightly\",\"assets\":[]}"));

        string exe = AppUpdate.Exe(folder), fresh = AppUpdate.NewExe(folder);
        File.WriteAllText(exe, "old");
        AppUpdate.Load(release, folder, null, default).Wait();
        Equal(hash, AppUpdate.Hash(fresh));
        Equal("old", File.ReadAllText(exe));
        File.Delete(fresh);

        // Anything that doesn't fit: nothing stays behind
        void Refused(string expected, string sums, string digest, int size)
        {
            Page("sums", sums);
            string error = null;
            try { AppUpdate.Load(AppUpdate.Parse(Release("2.0.0.0", digest, size)), folder, null, default).Wait(); }
            catch (AggregateException e) { error = e.InnerException.Message; }
            Equal(expected, error);
            Equal("WindowsGSM.exe", string.Join(",", Array.ConvertAll(Directory.GetFiles(folder), Path.GetFileName)));
        }
        string other = new string('a', 64);
        Refused("The checksum of the download is wrong.", other + "  WindowsGSM.exe", null, NewExe.Length);
        Refused("GitHub and the checksum file don't agree about WindowsGSM.exe.", other + "  WindowsGSM.exe", hash, NewExe.Length);
        Refused("The download has the wrong size.", hash + "  WindowsGSM.exe", hash, NewExe.Length + 1);
        Refused("The release has no checksum for WindowsGSM.exe.", hash + "  Something.exe", hash, NewExe.Length);

        // canceled in the middle
        Page("sums", hash + "  WindowsGSM.exe");
        using (var cancel = new CancellationTokenSource())
        {
            bool canceled = false;
            try { AppUpdate.Load(release, folder, new Now(part => { if (part > 0.2) { cancel.Cancel(); } }), cancel.Token).Wait(); }
            catch (AggregateException e) { canceled = e.InnerException is OperationCanceledException; }
            Equal(true, canceled);
            Equal(1, Directory.GetFiles(folder).Length);
        }

        // swap and back
        File.Copy(exe, AppUpdate.OldExe(folder));
        File.WriteAllBytes(fresh, NewExe);
        bool changed = false;
        try { AppUpdate.Swap(folder, other); } catch (InvalidDataException) { changed = true; }
        Equal(true, changed);
        Equal("old", File.ReadAllText(exe));
        AppUpdate.Swap(folder, hash);
        Equal(hash, AppUpdate.Hash(exe));
        Equal(false, File.Exists(fresh));
        AppUpdate.SwapBack(folder);
        Equal("old", File.ReadAllText(exe));

        // what the next version reads
        AppUpdate.SaveState(folder, new AppUpdate.State { From = "1.0.0.0", To = "2.0.0.0", Phase = AppUpdate.Handover, Signal = "s", Running = new List<string> { "3", "15" } });
        var state = AppUpdate.ReadState(folder);
        Equal("1.0.0.0 2.0.0.0 Handover s 3,15", $"{state.From} {state.To} {state.Phase} {state.Signal} {string.Join(",", state.Running)}");
        File.WriteAllText(Path.Combine(folder, "update.json"), "{ half");
        Equal(null, AppUpdate.ReadState(folder));
        AppUpdate.DeleteState(folder);
        Equal(null, AppUpdate.ReadState(folder));
    }

    // Progress<T> reports later on another thread, too late to cancel at a certain point
    class Now : IProgress<double>
    {
        readonly Action<double> _report;
        public Now(Action<double> report) { _report = report; }
        public void Report(double value) => _report(value);
    }

    static int FreePort()
    {
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        int port = ((IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();
        return port;
    }

    static void Equal(object expected, object actual)
    {
        if (!Equals(expected, actual)) { throw new Exception($"expected {expected ?? "null"}, got {actual ?? "null"}"); }
    }
}
