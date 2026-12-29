using System;
using System.IO;
using System.IO.Compression;
using System.Linq;

namespace WindowsGSM.Functions
{
    public static class PluginPackage
    {
        /// <summary>
        /// Copies the plugins of a ZIP file into the plugins folder. A plugin is a folder that ends in ".cs", at any depth in the ZIP file.
        /// Folders inside the plugin folder are kept. Returns how many files were copied.
        /// </summary>
        public static int Unpack(string zipFile, string pluginsFolder)
        {
            int files = 0;
            using (ZipArchive zip = ZipFile.OpenRead(zipFile))
            {
                foreach (ZipArchiveEntry entry in zip.Entries)
                {
                    string[] parts = entry.FullName.Split('/', '\\');
                    int plugin = Array.FindIndex(parts, 0, parts.Length - 1, part => part.EndsWith(".cs", StringComparison.OrdinalIgnoreCase));
                    if (string.IsNullOrEmpty(entry.Name) || plugin < 0) continue;

                    // Parts that lead out of the plugin folder are dropped
                    string root = Path.GetFullPath(Path.Combine(pluginsFolder, parts[plugin]));
                    string[] inside = parts.Skip(plugin + 1).Where(part => part.Length > 0 && part != "." && part != "..").ToArray();
                    string target = Path.GetFullPath(Path.Combine(root, Path.Combine(inside)));
                    if (!target.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)) continue;

                    Directory.CreateDirectory(Path.GetDirectoryName(target));
                    entry.ExtractToFile(target, true);
                    files++;
                }
            }

            return files;
        }
    }
}
