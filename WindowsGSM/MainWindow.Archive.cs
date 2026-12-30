using System;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;
using System.Windows;
using MahApps.Metro.Controls.Dialogs;
using WindowsGSM.Functions;

namespace WindowsGSM
{
    // Servers nobody needs right now. An archived server isn't in the server list, and everything that starts, updates
    // or restarts servers goes through that list, the Discord bot too. Its files and settings stay as they are.
    public partial class MainWindow
    {
        public class ArchivedServer
        {
            public string ID { get; set; }
            public string Name { get; set; }
            public string Game { get; set; }
            public string Icon { get; set; }
            public string Since { get; set; }
            public string BringBackName => $"Bring back {Name}"; // for screen readers
        }

        private readonly ObservableCollection<ArchivedServer> _archive = new ObservableCollection<ArchivedServer>();

        private void AddToArchive(string serverId, ServerConfig config)
        {
            _archive.Add(new ArchivedServer
            {
                ID = serverId,
                Name = config.ServerName,
                Game = config.ServerGame,
                Icon = GetGameIcon(config.ServerGame),
                Since = DateTime.TryParseExact(config.Archived, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime day)
                    ? $"Archived {day.ToString("MMM d, yyyy", CultureInfo.InvariantCulture)}" : "Archived"
            });
        }

        private void RefreshArchive()
        {
            if (list_Archive.ItemsSource == null) { list_Archive.ItemsSource = _archive; }
            panel_Archive.Visibility = _archive.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
            textBlock_ArchiveCount.Text = _archive.Count == 1 ? "1 server" : $"{_archive.Count} servers";
            label_select.Content = _archive.Count > 0
                ? "All servers are in the archive below."
                : "No servers yet. Install or import one in the Servers menu.";
        }

        // The list above always keeps some room
        private void List_SizeChanged(object sender, SizeChangedEventArgs e)
        {
            scrollViewer_Archive.MaxHeight = Math.Max(38, e.NewSize.Height * 0.6 - toggle_Archive.ActualHeight);
        }

        private async void Archive_Click(object sender, RoutedEventArgs e)
        {
            var server = (ServerTable)ServerGrid.SelectedItem;
            if (server == null) { return; }

            if (GetServerMetadata(server.ID).ServerStatus != ServerStatus.Stopped)
            {
                await this.ShowMessageAsync("Archive server", $"{server.Name} has to be stopped first.");
                return;
            }

            ServerConfig.SetSetting(server.ID, ServerConfig.SettingName.Archived, DateTime.Now.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
            if (string.IsNullOrEmpty(new ServerConfig(server.ID).Archived)) { return; } // not saved, the log says why

            _serverMetadata[int.Parse(server.ID)].Crashed = false;
            ServerCache.SaveState(server.ID, ServerCache.State.Stopped);
            Log(server.ID, "Moved to the archive");
            LoadServerTable();
            if (ServerGrid.SelectedItem == null && ServerGrid.Items.Count > 0) { ServerGrid.SelectedIndex = 0; }
        }

        private async void BringBack_Click(object sender, RoutedEventArgs e)
        {
            if (!((sender as FrameworkElement)?.DataContext is ArchivedServer archived)) { return; }

            ServerConfig.SetSetting(archived.ID, ServerConfig.SettingName.Archived, string.Empty);
            if (!string.IsNullOrEmpty(new ServerConfig(archived.ID).Archived)) { return; }

            Log(archived.ID, "Back from the archive");
            LoadServerTable();
            var server = ServerGrid.Items.Cast<ServerTable>().FirstOrDefault(s => s.ID == archived.ID);
            if (server == null) { return; }
            ServerGrid.SelectedItem = server;
            ServerGrid.ScrollIntoView(server);

            // Somebody else can have the port by now
            foreach (var other in ServerGrid.Items.Cast<ServerTable>().Where(s => s.ID != server.ID))
            {
                string port = new[] { server.Port, server.QueryPort }.FirstOrDefault(p => !string.IsNullOrWhiteSpace(p) && (p == other.Port || p == other.QueryPort));
                if (port == null) { continue; }
                await this.ShowMessageAsync("Port in use", $"{server.Name} and {other.Name} both use port {port}. Change it in Edit config if you want to run them at the same time.");
                return;
            }
        }
    }
}
