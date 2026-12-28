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
        /// Returns how many files were copied.
        /// </summary>
        public static int Unpack(string zipFile, string pluginsFolder)
        {
            int files = 0;
            using (ZipArchive zip = ZipFile.OpenRead(zipFile))
            {
                foreach (ZipArchiveEntry entry in zip.Entries)
                {
                    string[] parts = entry.FullName.Split('/', '\\');
                    string folder = parts.Take(parts.Length - 1).FirstOrDefault(part => part.EndsWith(".cs", StringComparison.OrdinalIgnoreCase));
                    if (string.IsNullOrEmpty(entry.Name) || folder == null) continue;

                    string target = Path.Combine(pluginsFolder, folder);
                    Directory.CreateDirectory(target);
                    entry.ExtractToFile(Path.Combine(target, entry.Name), true);
                    files++;
                }
            }

            return files;
        }
    }
}
