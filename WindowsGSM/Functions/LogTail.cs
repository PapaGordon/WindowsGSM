// Made by PapaGordon
using System;
using System.IO;

namespace WindowsGSM.Functions
{
    // where to start reading a log file that's already long
    internal static class LogTail
    {
        private const int Size = 32 * 1024;

        // start of the first complete line in the last part of the file
        internal static long GetStart(Stream stream)
        {
            long start = Math.Max(0, stream.Length - Size);
            if (start == 0) { return 0; }

            stream.Position = start;
            int value;
            while ((value = stream.ReadByte()) != -1)
            {
                if (value == '\n') { return stream.Position; }
            }

            return start;
        }

        // files from an earlier start of the server don't count
        internal static bool WasWrittenSince(string path, DateTime startUtc)
        {
            // Windows can show an old time as long as the program keeps the file open
            var info = new FileInfo(path);
            return info.Exists && (info.LastWriteTimeUtc >= startUtc || info.CreationTimeUtc >= startUtc.AddSeconds(-5));
        }
    }
}
