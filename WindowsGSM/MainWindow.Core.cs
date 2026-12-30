using System;
using System.Linq;
using WindowsGSM.Core;
using WindowsGSM.Functions;

namespace WindowsGSM
{
    // The window follows what the core does with the servers
    public partial class MainWindow
    {
        public ServerCore Core { get; }

        private void ListenToCore()
        {
            Core.Logged += line => AddLine(textBox_wgsmlog, line);
            Core.BotLogged += line => AddLine(textBox_DiscordBotLog, line);
            Core.ListChanged += ShowServers;
            Core.PlayersChanged += server => RefreshSortedList();
            Core.StateChanged += server =>
            {
                RefreshSortedList();
                RefreshSummary();
                DataGrid_RefreshElements();
            };
            // Not necessarily the restart from the window, there can be more schedules
            Core.ScheduleChanged += (id, next) =>
            {
                if ((ServerGrid.SelectedItem as ServerTable)?.ID == id) { RefreshSchedule(GetServerMetadata(id).CrontabFormat, next); }
            };
        }

        private void AddLine(System.Windows.Controls.TextBox box, string line)
        {
            box.AppendText(line);
            box.Text = RemovedOldLog(box.Text);
            box.ScrollToEnd();
        }

        private void ShowServers()
        {
            string selected = (ServerGrid.SelectedItem as ServerTable)?.ID;

            ServerGrid.Items.Clear();
            foreach (ServerTable server in Core.Servers)
            {
                server.Icon = GetGameIcon(server.Game);
                ServerGrid.Items.Add(server);
                if (server.ID == selected) { ServerGrid.SelectedItem = server; }
            }

            grid_action.Visibility = ServerGrid.Items.Count != 0 ? System.Windows.Visibility.Visible : System.Windows.Visibility.Hidden;
            label_select.Visibility = ServerGrid.Items.Count != 0 ? System.Windows.Visibility.Hidden : System.Windows.Visibility.Visible;
            ShowArchive();
            RefreshSummary();
        }
    }
}
