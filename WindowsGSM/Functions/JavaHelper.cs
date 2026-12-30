using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Threading.Tasks;

namespace WindowsGSM.Functions
{
    public class JavaHelper
    {
        private static string JreInstallFileName = $"jdk-22.0.2_windows-x64_bin.exe";
        private static string JavaAbsoluteInstallPath = Path.Combine(GetProgramFilesAbsolutePath(), "Java");
        private static string JreAbsoluteInstallPath = Path.Combine(JavaAbsoluteInstallPath, "jdk-22");
        private static string JreDownloadLink = "https://download.oracle.com/java/22/archive/jdk-22.0.2_windows-x64_bin.exe";

        public struct JREDownloadTaskResult : IEquatable<JREDownloadTaskResult>
        {
            public bool installed;
            public string error;

            public bool Equals(JREDownloadTaskResult other)
            {
                return installed == other.installed && error == other.error;
            }
        };

        public static string FindJavaExecutableAbsolutePath()
        {
            return FindNewestJavaExecutableAbsolutePath();
        }

        //just to be compatible with old wgsm it seems
        public static async Task<JREDownloadTaskResult> DownloadJREToServer(string serverID, string version = "22")
        {
            string serverFilesPath = Functions.ServerPath.GetServersServerFiles(serverID);

            //Download jre-8u231-windows-i586-iftw.exe from https://www.java.com/en/download/manual.jsp
            string jrePath = Path.Combine(serverFilesPath, JreInstallFileName);
            JREDownloadTaskResult result;
            result.installed = true;
            result.error = String.Empty;

            try
            {
                using (WebClient webClient = new WebClient())
                {
                    //Run jre-8u231-windows-i586-iftw.exe to install Java
                    await webClient.DownloadFileTaskAsync(JreDownloadLink, jrePath);
                    string installPath = Functions.ServerPath.GetServersServerFiles(serverID);
                    // Nobody can swap the file between the check and the start
                    using var locked = new FileStream(jrePath, FileMode.Open, FileAccess.Read, FileShare.Read);
                    await Task.Run(() => SignedFile.Check(jrePath, "Oracle America, Inc."));

                    ProcessStartInfo psi = new ProcessStartInfo(jrePath);
                    psi.WorkingDirectory = installPath;
                    psi.Arguments = $"INSTALL_SILENT=Enable INSTALLDIR=\"{JreAbsoluteInstallPath}\"";
                    Process p = new Process
                    {
                        StartInfo = psi,
                        EnableRaisingEvents = true
                    };
                    p.Start();

                    //wait until the java.exe can be found in the newly installed jre folder
                    DateTime giveUpAt = DateTime.UtcNow.AddMinutes(10);
                    while (FindJavaExecutableAbsolutePathInJavaRuntimeDirectory(JreAbsoluteInstallPath).Length == 0)
                    {
                        if (DateTime.UtcNow > giveUpAt) { throw new TimeoutException(); }
                        await Task.Delay(100);
                    }
                }
            }
            catch (Exception e)
            {
                result.error = String.Concat("Could not install JRE '", JreInstallFileName, "'", e is InvalidDataException ? ". " + e.Message : "");
                result.installed = false;
                return result;
            }

            return result;
        }

        public static bool IsJREInstalled()
        {
            return FindJavaExecutableAbsolutePath().Length > 0;
        }

        private static string GetProgramFilesAbsolutePath()
        {
            string programFilesAbsolutePath;
            if (Environment.Is64BitOperatingSystem && !Environment.Is64BitProcess)
            {
                // 32-bit process on 64-bit Windows: SpecialFolder.ProgramFiles gives the x86 folder, hence the workaround
                string programFilesX86AbsolutePath = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
                programFilesAbsolutePath = programFilesX86AbsolutePath.Replace(" (x86)", "");
            }
            else
            {
                programFilesAbsolutePath = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
            }

            return programFilesAbsolutePath;
        }

        private static string FindJavaExecutableAbsolutePathInJavaRuntimeDirectory(string javaRuntimeAbsolutePath)
        {
            //first check in jre_xxxx/
            string javaExecutableAbsolutePath = Path.Combine(javaRuntimeAbsolutePath, "java.exe");
            if (File.Exists(javaExecutableAbsolutePath))
            {
                // quotes in case the path has spaces
                return String.Concat("\"", javaExecutableAbsolutePath, "\"");
            }

            //then in jre_xxxx/bin/
            javaExecutableAbsolutePath = Path.Combine(javaRuntimeAbsolutePath, "bin", "java.exe");
            if (File.Exists(javaExecutableAbsolutePath))
            {
                return String.Concat("\"", javaExecutableAbsolutePath, "\"");
            }

            return string.Empty;
        }

        private static string QueryJavaVersion(string javaExecutablePath)
        {
            Process p;
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo("cmd.exe");
                psi.RedirectStandardOutput = true;
                psi.RedirectStandardError = true;
                psi.UseShellExecute = false;
                psi.CreateNoWindow = true;
                psi.Arguments = string.Join(" ", "/c", javaExecutablePath, "-version");
                p = Process.Start(psi);
                p.WaitForExit();
            }
            catch
            {
                return string.Empty;
            }

            // some java versions write to stderr by default, even when nothing is wrong
            string output = p.StandardOutput.ReadToEnd();
            if (output.Length == 0)
            {
                output = p.StandardError.ReadToEnd();
            }

            // version string should be 'java version "x.x.x_xxx"'
            int javaVersionStart = output.IndexOf('\"');
            if (javaVersionStart == -1)
            {
                return string.Empty;
            }

            javaVersionStart += 1;

            int javaVersionEnd = output.IndexOf('\"', javaVersionStart);
            if (javaVersionEnd == -1)
            {
                return string.Empty;
            }

            string javaVersion = output.Substring(javaVersionStart, javaVersionEnd - javaVersionStart);
            return javaVersion;
        }

        // by number, so 9 is older than 21. Parts are split at dots, _ and +.
        internal static readonly Comparer<string> VersionOrder = Comparer<string>.Create((left, right) =>
        {
            int[] a = GetVersionNumbers(left), b = GetVersionNumbers(right);
            for (int i = 0; i < Math.Max(a.Length, b.Length); i++)
            {
                int difference = (i < a.Length ? a[i] : 0).CompareTo(i < b.Length ? b[i] : 0);
                if (difference != 0) { return difference; }
            }
            return 0;
        });

        private static int[] GetVersionNumbers(string version)
        {
            return System.Text.RegularExpressions.Regex.Matches(version, "\\d+").Select(number => int.TryParse(number.Value, out int value) ? value : int.MaxValue).ToArray();
        }

        private class JavaExecutable : IComparable<JavaExecutable>
        {
            public readonly string javaExecutableAbsolutePath;
            public readonly string javaVersionString;

            public JavaExecutable(string javaExecutableAbsolutePath, string javaVersionString)
            {
                this.javaExecutableAbsolutePath = javaExecutableAbsolutePath;
                this.javaVersionString = javaVersionString;
            }

            public int CompareTo(JavaExecutable other)
            {
                return VersionOrder.Compare(javaVersionString, other.javaVersionString);
            }

            public override bool Equals(object obj)
            {
                var other = obj as JavaExecutable;
                if (ReferenceEquals(other, null))
                {
                    return false;
                }
                return CompareTo(other) == 0;
            }

            public override int GetHashCode()
            {
                return javaVersionString.GetHashCode();
            }

            public static bool operator ==(JavaExecutable left, JavaExecutable right)
            {
                return left.javaVersionString == right.javaVersionString;
            }

            public static bool operator !=(JavaExecutable left, JavaExecutable right)
            {
                return left.javaVersionString != right.javaVersionString;
            }

            public static bool operator <(JavaExecutable left, JavaExecutable right)
            {
                return left.CompareTo(right) < 0;
            }

            public static bool operator >(JavaExecutable left, JavaExecutable right)
            {
                return left.CompareTo(right) > 0;
            }

            public static bool operator <=(JavaExecutable left, JavaExecutable right)
            {
                return left.CompareTo(right) <= 0;

            }

            public static bool operator >=(JavaExecutable left, JavaExecutable right)
            {
                return left.CompareTo(right) >= 0;

            }
        };

        private static string FindJavaExecutableAbsolutePath(string javaDirectoryAbsolutePath)
        {
            if (!Directory.Exists(javaDirectoryAbsolutePath))
            {
                return string.Empty;
            }

            List<string> javaRuntimeDirectories = new List<string>(Directory.EnumerateDirectories(javaDirectoryAbsolutePath));
            if (javaRuntimeDirectories.Count == 0)
            {
                return string.Empty;
            }

            List<JavaExecutable> javaExecutables = new List<JavaExecutable>();
            foreach (string javaRuntimePath in javaRuntimeDirectories)
            {
                string javaExecutableAbsolutePath = FindJavaExecutableAbsolutePathInJavaRuntimeDirectory(javaRuntimePath);
                if (javaExecutableAbsolutePath.Length > 0)
                {
                    JavaExecutable javaExecutable = new JavaExecutable(javaExecutableAbsolutePath, QueryJavaVersion(javaExecutableAbsolutePath));
                    if (javaExecutable.javaVersionString.Length == 0)
                    {
                        continue;
                    }

                    javaExecutables.Add(javaExecutable);
                }
            }

            if (javaExecutables.Count == 0)
            {
                return string.Empty;
            }

            // newest version first
            javaExecutables.Sort();
            javaExecutables.Reverse();

            return javaExecutables[0].javaExecutableAbsolutePath;
        }

        private static string FindNewestJavaExecutableAbsolutePath()
        {
            string javaDirectoryAbsolutePath = Environment.GetEnvironmentVariable("JAVA_HOME");
            if (javaDirectoryAbsolutePath == null)
            {
                javaDirectoryAbsolutePath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Java");
            }
            string javaRuntimeAbsolutePath = FindJavaExecutableAbsolutePath(javaDirectoryAbsolutePath);

            if (javaRuntimeAbsolutePath.Length > 0)
            {
                return javaRuntimeAbsolutePath;
            }

            if (!Environment.Is64BitOperatingSystem)
            {
                return string.Empty;
            }

            // GetProgramFilesAbsolutePath in case this is an x86 process on an x64 OS
            javaDirectoryAbsolutePath = Path.Combine(GetProgramFilesAbsolutePath(), "Java");
            return FindJavaExecutableAbsolutePath(javaDirectoryAbsolutePath);
        }
    }
}
