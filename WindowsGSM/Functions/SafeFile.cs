using System.Collections.Generic;
using System.IO;

namespace WindowsGSM.Functions
{
    // Writes a second file and puts it in place of the old one. A full drive or a power cut never leaves half a file.
    public static class SafeFile
    {
        public static void Write(string path, string text)
        {
            string part = path + ".new";
            File.WriteAllText(part, text);
            File.Move(part, path, true);
        }

        public static void Write(string path, IEnumerable<string> lines)
        {
            string part = path + ".new";
            File.WriteAllLines(part, lines);
            File.Move(part, path, true);
        }
    }
}
