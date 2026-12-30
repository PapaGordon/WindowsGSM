// Made by PapaGordon
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using WindowsGSM.Functions;

namespace WindowsGSM.GameServer.Engine
{
    // keeps SRCDS on a real console and follows only this start's log output
    internal sealed class SourceConsoleLog
    {
        private readonly LogFile[] files;

        // Before each start the old console.log gets its own dated name, so it can expire by age.
        // SRCDS locks the file while it runs, only a stopped server lets go of it.
        internal static string Rotate(string directory)
        {
            string path = Path.Combine(directory, "console.log");
            try
            {
                var info = new FileInfo(path);
                if (!info.Exists || info.Length == 0) return null;
                string stamp = info.LastWriteTime.ToString("yyyyMMdd-HHmmss");
                string target = Path.Combine(directory, $"console-{stamp}.log");
                for (int i = 2; File.Exists(target); i++) target = Path.Combine(directory, $"console-{stamp}-{i}.log");
                File.Move(path, target);
                return target;
            }
            catch (IOException) { return null; }
            catch (UnauthorizedAccessException) { return null; }
        }

        internal SourceConsoleLog(string directory)
        {
            files = new[] { "console.log", "console.txt" }.Select(name => new LogFile(Path.Combine(directory, name))).ToArray();
            foreach (var file in files) file.Snapshot();
        }

        private SourceConsoleLog(LogFile[] files)
        {
            this.files = files;
        }

        // the log of a server that's already running, null if it writes none
        internal static SourceConsoleLog Resume(string directory, DateTime serverStartUtc)
        {
            var paths = new[] { "console.log", "console.txt" }.Select(name => Path.Combine(directory, name)).Where(path => LogTail.WasWrittenSince(path, serverStartUtc)).ToArray();
            if (paths.Length == 0) return null;

            var files = paths.Select(path => new LogFile(path)).ToArray();
            foreach (var file in files) file.Snapshot(true);
            return new SourceConsoleLog(files);
        }

        // who joined in the part of the log that doesn't get shown anymore
        internal List<string> EarlierPlayers()
        {
            return files.SelectMany(file => file.EarlierPlayers()).ToList();
        }

        internal async Task Follow(Process process, Action<string> output)
        {
            bool ended = false;
            bool warned = false;
            DateTime warnAt = DateTime.UtcNow.AddSeconds(15);
            try
            {
                while (true)
                {
                    foreach (var file in files) file.Read(output);
                    if (!warned && DateTime.UtcNow >= warnAt && files.All(file => !file.ReceivedOutput))
                    {
                        output("[WindowsGSM] Waiting for Source console log output. Check -condebug and any custom con_logfile setting.");
                        warned = true;
                    }
                    // one last pass after the exit for the last flushed lines
                    if (ended) break;
                    try { ended = process.HasExited; }
                    catch (InvalidOperationException) { ended = true; }
                    await Task.Delay(250);
                }
                foreach (var file in files) file.Flush(output);
            }
            catch (InvalidOperationException)
            {
                // closing WGSM must not touch the server process
            }
        }

        private sealed class LogFile
        {
            private readonly string path;
            private readonly Decoder decoder = Encoding.UTF8.GetDecoder();
            private readonly StringBuilder pending = new StringBuilder();
            private readonly byte[] bytes = new byte[8192];
            private readonly char[] chars = new char[Encoding.UTF8.GetMaxCharCount(8192)];
            private long offset;
            private DateTime created;
            private byte[] boundary = Array.Empty<byte>();
            internal bool ReceivedOutput;

            internal LogFile(string path) { this.path = path; }

            internal void Snapshot(bool withLastLines = false)
            {
                try
                {
                    using (var stream = Open())
                    {
                        created = File.GetCreationTimeUtc(path);
                        offset = withLastLines ? LogTail.GetStart(stream) : stream.Length;
                        boundary = ReadBoundary(stream);
                    }
                }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }

            internal List<string> EarlierPlayers()
            {
                const long most = 32 * 1024 * 1024;
                var names = new List<string>();
                try
                {
                    using (var stream = Open())
                    using (var reader = new StreamReader(stream, Encoding.UTF8))
                    {
                        long left = Math.Min(most, offset);
                        stream.Position = offset - left;
                        string line;
                        while (left > 0 && (line = reader.ReadLine()) != null)
                        {
                            left -= Encoding.UTF8.GetByteCount(line) + 1;
                            string name = ConsoleRules.PlayerIn(line);
                            if (name != null) names.Add(name);
                        }
                    }
                }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
                return names;
            }

            private FileStream Open() => new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);

            private byte[] ReadBoundary(FileStream stream)
            {
                var result = new byte[(int)Math.Min(64, offset)];
                stream.Position = offset - result.Length;
                stream.ReadExactly(result);
                return result;
            }

            internal void Read(Action<string> output)
            {
                try
                {
                    using (var stream = Open())
                    {
                        DateTime newCreated = File.GetCreationTimeUtc(path);
                        // Also detect a cleared log that has already grown past our old offset.
                        if (newCreated != created || stream.Length < offset || !ReadBoundary(stream).SequenceEqual(boundary))
                        {
                            offset = 0;
                            created = newCreated;
                            decoder.Reset();
                            pending.Clear();
                        }
                        stream.Position = offset;
                        int read;
                        int remaining = 1024 * 1024;
                        while (remaining > 0 && (read = stream.Read(bytes, 0, Math.Min(bytes.Length, remaining))) > 0)
                        {
                            ReceivedOutput = true;
                            int count = decoder.GetChars(bytes, 0, read, chars, 0, false);
                            for (int i = 0; i < count; i++)
                            {
                                if (chars[i] == '\n') Flush(output);
                                else if (chars[i] != '\uFEFF') pending.Append(chars[i]);
                                // a broken addon must not build an endless line in memory
                                if (pending.Length >= 16384) Flush(output);
                            }
                            offset = stream.Position;
                            remaining -= read;
                        }
                        boundary = ReadBoundary(stream);
                    }
                }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }

            internal void Flush(Action<string> output)
            {
                if (pending.Length == 0) return;
                output(pending.ToString().TrimEnd('\r'));
                pending.Clear();
            }
        }
    }
}
