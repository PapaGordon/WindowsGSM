using System;
using System.Globalization;
using System.IO;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;
using System.Web;

namespace WindowsGSM.Functions
{
    class DiscordWebhook
    {
        // Shown in Discord when a server didn't close in time and had to be ended
        public const string FORCED_STOP_STATUS = "Stop timed out, process ended";

        private static readonly HttpClient _httpClient = new HttpClient();
        private readonly string _webhookUrl;
        private readonly string _customMessage;
        private readonly bool _skipUserSetting;

        public DiscordWebhook(string webhookurl, string customMessage, bool skippAccountOverride = false)
        {
            _webhookUrl = webhookurl ?? string.Empty;
            _customMessage = customMessage ?? string.Empty;
            _skipUserSetting = skippAccountOverride;
        }

        public async Task<bool> Send(string serverid, string servergame, string serverstatus, string servername, string serverip, string serverport)
        {
            if (string.IsNullOrWhiteSpace(_webhookUrl))
            {
                return false;
            }

            string userData = "";
            var avatarUrl = AppInfo.LogoUrl;
            if (!_skipUserSetting)
                userData = "    \"username\": \"" + HttpUtility.JavaScriptStringEncode(AppInfo.Name) + "\",\r\n" +
                $"              \"avatar_url\": \"" + avatarUrl + "\",\r\n";

            string json = @"
            {
                " + userData + @"
                ""content"": """ + HttpUtility.JavaScriptStringEncode(_customMessage) + @""",
                ""embeds"": [
                {
                    ""type"": ""rich"",
                    ""color"": " + GetColor(serverstatus) + @",
                    ""fields"": [
                    {
                        ""name"": ""Status"",
                        ""value"": """ + GetStatusWithEmoji(serverstatus) + @""",
                        ""inline"": true
                    },
                    {
                        ""name"": ""Game Server"",
                        ""value"": """ + servergame + @""",
                        ""inline"": true
                    },
                    {
                        ""name"": ""Server IP:Port"",
                        ""value"": """ + serverip + ":" + serverport + @""",
                        ""inline"": true
                    }],
                    ""author"": {
                        ""name"": """ + HttpUtility.JavaScriptStringEncode(servername) + @""",
                        ""icon_url"": """ + GetServerGameIcon(servergame) + @"""
                    },
                    ""footer"": {
                        ""text"": """ + MainWindow.WGSM_VERSION + @" - Discord Alert"",
                        ""icon_url"": """ + avatarUrl + @"""
                    },
                    ""timestamp"": """ + DateTime.UtcNow.ToString("yyyy-MM-dd'T'HH:mm:ss.mssZ", CultureInfo.InvariantCulture) + @""",
                    ""thumbnail"": {
                        ""url"": """ + GetThumbnail(serverstatus) + @"""
                    }
                }]
            }";
            string logsDir = ServerPath.GetLogs();
            File.WriteAllText(Path.Combine(logsDir, "debugWebhook_Content.log"), json);

            var content = new StringContent(json, Encoding.UTF8, "application/json");
            File.WriteAllText(Path.Combine(logsDir, "debugWebhook_ContentAfterConversion.log"), content.ReadAsStringAsync().Result);

            try
            {
                var response = await _httpClient.PostAsync(_webhookUrl, content);
                if (response.Content != null)
                {
                    File.WriteAllText(Path.Combine(logsDir, "debugWebhook.log"), response.Content.ReadAsStringAsync().Result);
                    return true;
                }
            }
            catch
            {
                System.Diagnostics.Debug.WriteLine($"Fail to send webhook ({_webhookUrl})");
            }

            return false;
        }

        public async Task<bool> SendPlain(string customMessage)
        {
            if (string.IsNullOrWhiteSpace(_webhookUrl))
            {
                return false;
            }

            string userData = "";
            var avatarUrl = AppInfo.LogoUrl;
            if (!_skipUserSetting)
                userData = "    \"username\": \"" + HttpUtility.JavaScriptStringEncode(AppInfo.Name) + "\",\r\n" +
                $"              \"avatar_url\": \"" + avatarUrl + "\",\r\n";

            string json = @"
            {
                " + userData + @"
                ""content"": """ + HttpUtility.JavaScriptStringEncode(customMessage) + @"""
            }";

            File.WriteAllText("debugWebhook_Content.log", json);

            var content = new StringContent(json, Encoding.UTF8, "application/json");
            File.WriteAllText("debugWebhook_ContentAfterConversion.log", content.ReadAsStringAsync().Result);

            try
            {
                var response = await _httpClient.PostAsync(_webhookUrl, content);
                if (response.Content != null)
                {
                    File.WriteAllText("debugWebhook.log", response.Content.ReadAsStringAsync().Result);
                    return true;
                }
            }
            catch
            {
                System.Diagnostics.Debug.WriteLine($"Fail to send webhook ({_webhookUrl})");
            }

            return false;
        }

        private static string GetColor(string serverStatus)
        {
            if (serverStatus.Contains("Started"))
            {
                return "65280"; //Green
            }
            else if (serverStatus.Contains("Restarted"))
            {
                return "65535"; //Cyan
            }
            else if (serverStatus.Contains("Crashed") || serverStatus == FORCED_STOP_STATUS)
            {
                return "16711680"; //Red
            }
            else if (serverStatus.Contains("Updated"))
            {
                return "16564292"; //Gold
            }

            return "16711679";
        }

        private static string GetStatusWithEmoji(string serverStatus)
        {
            if (serverStatus.Contains("Started"))
            {
                return ":green_circle: " + serverStatus;
            }
            if (serverStatus.Contains("Restarted"))
            {
                return ":blue_circle: " + serverStatus;
            }
            if (serverStatus.Contains("Crashed") || serverStatus == FORCED_STOP_STATUS)
            {
                return ":red_circle: " + serverStatus;
            }
            if (serverStatus.Contains("Updated"))
            {
                return ":orange_circle: " + serverStatus;
            }

            return serverStatus;
        }

        private static string GetThumbnail(string serverStatus)
        {
            string url = AppInfo.ImageBaseUrl + "Images/Alerts/";
            if (serverStatus.Contains("Started"))
            {
                return $"{url}Started.png";
            }
            if (serverStatus.Contains("Restarted"))
            {
                return $"{url}Restarted.png";
            }
            if (serverStatus.Contains("Crashed") || serverStatus == FORCED_STOP_STATUS)
            {
                return $"{url}Crashed.png";
            }
            if (serverStatus.Contains("Updated"))
            {
                return $"{url}Updated.png";
            }

            return $"{url}Test.png";
        }

        private static string GetServerGameIcon(string serverGame)
        {
            try
            {
                string icon = GameServer.Data.Icon.ResourceManager.GetString(GameServer.Data.BuiltInServers.GetName(serverGame)) ?? "Images/WindowsGSM.png";
                return AppInfo.ImageBaseUrl + icon;
            }
            catch
            {
                return AppInfo.LogoUrl;
            }
        }
    }
}
