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
        // shown in Discord when a server didn't close in time and was ended
        public const string FORCED_STOP_STATUS = "Stop timed out, process ended";

        public const string GAVE_UP_STATUS = "Crashed repeatedly, not restarted";
        public const string KEEPS_CLOSING_STATUS = "Keeps closing, not restarted";
        public const string NOT_RESPONDING_STATUS = "Not responding, process running";
        public const string RESPONDING_STATUS = "Responding again";
        public const string NOT_STARTED_STATUS = "Failed to start, server is off";
        public const string UPDATE_FAILED_STATUS = "Update failed, old version kept";

        private static readonly HttpClient _httpClient = new HttpClient { Timeout = TimeSpan.FromSeconds(10) }; // an alert must not hold up the restart after a crash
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
                        ""name"": ""Game"",
                        ""value"": """ + HttpUtility.JavaScriptStringEncode(servergame) + @""",
                        ""inline"": true
                    },
                    {
                        ""name"": ""Address"",
                        ""value"": """ + HttpUtility.JavaScriptStringEncode(serverip + ":" + serverport) + @""",
                        ""inline"": true
                    }],
                    ""author"": {
                        ""name"": """ + HttpUtility.JavaScriptStringEncode(servername) + @""",
                        ""icon_url"": """ + GetServerGameIcon(servergame) + @"""
                    },
                    ""footer"": {
                        ""text"": """ + MainWindow.WGSM_VERSION + @" - Discord alert"",
                        ""icon_url"": """ + avatarUrl + @"""
                    },
                    ""timestamp"": """ + DateTime.UtcNow.ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", CultureInfo.InvariantCulture) + @""",
                    ""thumbnail"": {
                        ""url"": """ + GetThumbnail(serverstatus) + @"""
                    }
                }]
            }";
            return await Post(json);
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

            return await Post(json);
        }

        private async Task<bool> Post(string json)
        {
            WriteDebugLog("debugWebhook_Content.log", json);
            try
            {
                using (var content = new StringContent(json, Encoding.UTF8, "application/json"))
                using (var response = await _httpClient.PostAsync(_webhookUrl, content))
                {
                    WriteDebugLog("debugWebhook.log", $"{(int)response.StatusCode} {await response.Content.ReadAsStringAsync()}");
                    return response.IsSuccessStatusCode;
                }
            }
            catch (Exception e)
            {
                // never the address, whoever has it can post in the channel
                WriteDebugLog("debugWebhook.log", e.GetType().Name);
                return false;
            }
        }

        private static void WriteDebugLog(string name, string text)
        {
            try
            {
                Directory.CreateDirectory(ServerPath.GetLogs());
                File.WriteAllText(ServerPath.GetLogs(name), text);
            }
            catch (IOException)
            {
                // Two alerts at the same time
            }
            catch (UnauthorizedAccessException)
            {
            }
        }

        private static string GetColor(string serverStatus)
        {
            if (serverStatus.Contains("Started") || serverStatus == RESPONDING_STATUS)
            {
                return "65280"; //Green
            }
            else if (serverStatus.Contains("Restarted"))
            {
                return "65535"; //Cyan
            }
            else if (serverStatus.Contains("Crashed") || serverStatus == FORCED_STOP_STATUS || serverStatus == NOT_STARTED_STATUS || serverStatus == KEEPS_CLOSING_STATUS)
            {
                return "16711680"; //Red
            }
            else if (serverStatus.Contains("Updated") || serverStatus == NOT_RESPONDING_STATUS || serverStatus == UPDATE_FAILED_STATUS)
            {
                return "16564292"; //Gold
            }

            return "16711679";
        }

        private static string GetStatusWithEmoji(string serverStatus)
        {
            if (serverStatus.Contains("Started") || serverStatus == RESPONDING_STATUS)
            {
                return ":green_circle: " + serverStatus;
            }
            if (serverStatus.Contains("Restarted"))
            {
                return ":blue_circle: " + serverStatus;
            }
            if (serverStatus.Contains("Crashed") || serverStatus == FORCED_STOP_STATUS || serverStatus == NOT_STARTED_STATUS || serverStatus == KEEPS_CLOSING_STATUS)
            {
                return ":red_circle: " + serverStatus;
            }
            if (serverStatus.Contains("Updated") || serverStatus == NOT_RESPONDING_STATUS || serverStatus == UPDATE_FAILED_STATUS)
            {
                return ":orange_circle: " + serverStatus;
            }

            return serverStatus;
        }

        private static string GetThumbnail(string serverStatus)
        {
            string url = AppInfo.ImageBaseUrl + "Images/Alerts/";
            if (serverStatus.Contains("Started") || serverStatus == RESPONDING_STATUS)
            {
                return $"{url}Started.png";
            }
            if (serverStatus.Contains("Restarted"))
            {
                return $"{url}Restarted.png";
            }
            if (serverStatus.Contains("Crashed") || serverStatus == FORCED_STOP_STATUS || serverStatus == NOT_STARTED_STATUS || serverStatus == KEEPS_CLOSING_STATUS)
            {
                return $"{url}Crashed.png";
            }
            if (serverStatus.Contains("Updated") || serverStatus == UPDATE_FAILED_STATUS)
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
