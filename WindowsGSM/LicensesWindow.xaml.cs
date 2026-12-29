// Made by PapaGordon
using MahApps.Metro.Controls;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows.Controls;
using System.Windows.Data;

namespace WindowsGSM
{
    /// <summary>
    /// Shows the licenses of the app, the built-in plugins, the libraries and the artwork.
    /// All texts are embedded in the EXE, so they also come with a download of the EXE alone.
    /// </summary>
    public partial class LicensesWindow : MetroWindow
    {
        private const string PREFIX = "WindowsGSM.Licenses.";
        private const string LIBRARY = "Library.";
        private const string PLUGIN = "WindowsGSM.";

        private static readonly string[] Groups = { "Program", "Built-in plugins", "Libraries", "Artwork" };

        public class LicenseEntry
        {
            public string Group { get; set; }
            public string Title { get; set; }
            public string Resource { get; set; }
        }

        public LicensesWindow()
        {
            InitializeComponent();

            var view = new ListCollectionView(GetEntries());
            view.GroupDescriptions.Add(new PropertyGroupDescription(nameof(LicenseEntry.Group)));
            listBox_Licenses.ItemsSource = view;
            listBox_Licenses.SelectedIndex = 0;
        }

        // Since .NET 10 MahApps can't move a window by itself, see WindowMover
        public override void OnApplyTemplate()
        {
            base.OnApplyTemplate();
            Functions.WindowMover.AttachWindow(this);
        }

        /// <summary>A new file in the licenses folder shows up here without a change in the code.</summary>
        public static List<LicenseEntry> GetEntries()
        {
            return Assembly.GetExecutingAssembly().GetManifestResourceNames()
                .Where(name => name.StartsWith(PREFIX, StringComparison.Ordinal))
                .Select(CreateEntry)
                .OrderBy(entry => Array.IndexOf(Groups, entry.Group))
                .ThenBy(entry => entry.Title, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }

        public static string GetText(string resource)
        {
            using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(resource))
            using (var reader = new StreamReader(stream))
            {
                return reader.ReadToEnd();
            }
        }

        private static LicenseEntry CreateEntry(string resource)
        {
            string name = resource.Substring(PREFIX.Length);
            name = name.Substring(0, name.Length - ".txt".Length);

            if (name == "LICENSE")
            {
                return new LicenseEntry { Group = Groups[0], Title = AppInfo.Name, Resource = resource };
            }

            if (name.StartsWith(LIBRARY, StringComparison.Ordinal))
            {
                return new LicenseEntry { Group = Groups[2], Title = ToTitle(name.Substring(LIBRARY.Length)), Resource = resource };
            }

            if (name.StartsWith(PLUGIN, StringComparison.Ordinal))
            {
                return new LicenseEntry { Group = Groups[1], Title = ToTitle(name), Resource = resource };
            }

            return new LicenseEntry { Group = Groups[3], Title = ToTitle(name), Resource = resource };
        }

        private static string ToTitle(string name)
        {
            switch (name)
            {
                case "DotNet": return ".NET";
                case "DotNet-ThirdPartyNotices": return ".NET third-party notices";
                case "DotNet-Packages-ThirdPartyNotices": return ".NET packages third-party notices";
                case "Fluent-UI-System-Icons": return "Fluent UI System Icons";
                case "NeoForge-art-attribution": return "NeoForge icon";
                case "NeoForge-art-CC-BY-4.0": return "CC BY 4.0 (NeoForge icon)";
                case "Native-game-artwork": return "Game artwork";
                case "Original-artwork": return "Images from WindowsGSM";
                default: return name;
            }
        }

        private void Licenses_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (listBox_Licenses.SelectedItem is LicenseEntry entry)
            {
                textBox_License.Text = GetText(entry.Resource);
                textBox_License.ScrollToHome();
            }
        }
    }
}
