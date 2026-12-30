using System.Threading.Tasks;
using WindowsGSM.Functions;
using static WindowsGSM.MainWindow;

namespace WindowsGSM.Core
{
    // What WindowsGSM can report to Discord, each with its color, sign and picture
    public sealed class Alert
    {
        public static readonly Alert AutoStarted = Good("Started | Auto start");
        public static readonly Alert RespondingAgain = Good("Responding again");

        public static readonly Alert ClosedAndRestarted = Restarted("Restarted | Closed on its own");
        public static readonly Alert CrashedAndRestarted = Restarted("Restarted | Restart after a crash");
        public static readonly Alert HungAndRestarted = Restarted("Restarted | Restart when it hangs");
        public static readonly Alert ScheduledRestart = Restarted("Restarted | Scheduled restart");

        public static readonly Alert Crashed = Bad("Crashed");
        public static readonly Alert GaveUp = Bad("Crashed repeatedly, not restarted");
        public static readonly Alert KeepsClosing = Bad("Keeps closing, not restarted");
        public static readonly Alert NotStarted = Bad("Failed to start, server is off");
        public static readonly Alert StopTimedOut = Bad("Stop timed out, process ended"); // Didn't close in time

        public static readonly Alert AutoUpdated = Change("Updated | Auto update");
        public static readonly Alert UpdateFailed = Change("Update failed, old version kept");
        public static readonly Alert NotResponding = new Alert("Not responding, process running", "16564292", ":orange_circle: ", "Test.png");

        public static readonly Alert PublicIp = new Alert("Current public IP", "16711679", string.Empty, "Test.png");
        public static readonly Alert Test = new Alert("Test alert", "16711679", string.Empty, "Test.png");

        public readonly string Text, Color, Sign, Picture;

        private Alert(string text, string color, string sign, string picture)
        {
            Text = text;
            Color = color;
            Sign = sign;
            Picture = picture;
        }

        private static Alert Good(string text) => new Alert(text, "65280", ":green_circle: ", "Started.png");
        private static Alert Restarted(string text) => new Alert(text, "65535", ":blue_circle: ", "Restarted.png");
        private static Alert Bad(string text) => new Alert(text, "16711680", ":red_circle: ", "Crashed.png");
        private static Alert Change(string text) => new Alert(text, "16564292", ":orange_circle: ", "Updated.png");
    }

    public static class ServerAlerts
    {
        // address: only for the alert about the public IP, the others name the one from the config
        public static async Task Send(ServerTable server, Alert alert, string address = null)
        {
            await Webhook(server).Send(alert, server.Game, server.Name, address ?? server.IP, server.Port);
        }

        public static async Task SendText(ServerTable server, string text)
        {
            await Webhook(server).SendPlain(text);
        }

        private static DiscordWebhook Webhook(ServerTable server)
        {
            ServerMetadata metadata = _serverMetadata[int.Parse(server.ID)];
            return new DiscordWebhook(metadata.DiscordWebhook, metadata.DiscordMessage, metadata.SkipUserSetup);
        }
    }
}
