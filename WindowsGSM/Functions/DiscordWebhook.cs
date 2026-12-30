using System;
using System.Globalization;
using System.IO;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;
using System.Web;
using WindowsGSM.Core;

namespace WindowsGSM.Functions
{
    class DiscordWebhook
    {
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

        public async Task<bool> Send(Alert alert, string servergame, string servername, string serverip, string serverport)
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
                    ""color"": " + alert.Color + @",
                    ""fields"": [
                    {
                        ""name"": ""Status"",
                        ""value"": """ + alert.Sign + alert.Text + @""",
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
                        ""url"": """ + AppInfo.ImageBaseUrl + "Images/Alerts/" + alert.Picture + @"""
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
