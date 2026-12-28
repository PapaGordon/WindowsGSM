// Made by PapaGordon
// A stand-in for Discord: answers the web requests of Discord.Net and plays the gateway. Nothing leaves the computer.
using Discord.Net.Rest;
using Discord.Net.WebSockets;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

class FakeDiscord : IRestClient, IWebSocketClient
{
    public const string APP = "111111111111111111";
    const string BOT = "{\"id\":\"" + APP + "\",\"username\":\"bot\",\"discriminator\":\"0001\",\"avatar\":null,\"bot\":true}";

    public readonly List<(string Method, string Endpoint, string Body)> Requests = new List<(string, string, string)>();
    public bool RefuseCommands;
    public bool RefuseMessageContent; // The switch in the Developer Portal is off
    public bool Offline, RefuseToken;
    private int _nextId;

    public event Func<byte[], int, int, Task> BinaryMessage { add { } remove { } }
    public event Func<string, Task> TextMessage;
    public event Func<Exception, Task> Closed;

    public void SetHeader(string key, string value) { }
    public void SetCancelToken(CancellationToken cancelToken) { }
    public void Dispose() { }
    public Task DisconnectAsync(int closeCode = 1000) => Task.CompletedTask;

    public Task ConnectAsync(string host)
    {
        _ = Task.Run(() => Send("{\"op\":10,\"d\":{\"heartbeat_interval\":40000}}"));
        return Task.CompletedTask;
    }

    private Task Send(string json) => TextMessage?.Invoke(json) ?? Task.CompletedTask;

    public Task Event(string name, string data) => Send($"{{\"op\":0,\"s\":1,\"t\":\"{name}\",\"d\":{data}}}");

    public Task Ready() => Event("READY", $"{{\"v\":10,\"user\":{BOT},\"guilds\":[],\"private_channels\":[],\"relationships\":[],\"session_id\":\"s\",\"resume_gateway_url\":\"wss://localhost\",\"application\":{{\"id\":\"{APP}\",\"flags\":0}}}}");

    public Task SendAsync(byte[] data, int index, int count, bool isText)
    {
        string text = Encoding.UTF8.GetString(data, index, count);
        using (var json = JsonDocument.Parse(text))
        {
            int op = json.RootElement.GetProperty("op").GetInt32();
            if (op == 2)
            {
                bool wantsContent = (json.RootElement.GetProperty("d").GetProperty("intents").GetInt32() & (1 << 15)) != 0;
                if (RefuseMessageContent && wantsContent) { _ = Task.Run(() => Closed?.Invoke(new Discord.Net.WebSocketClosedException(4014, "Disallowed intent(s)."))); }
                else { _ = Task.Run(Ready); }
            }
            if (op == 1) { _ = Task.Run(() => Send("{\"op\":11}")); }
        }
        return Task.CompletedTask;
    }

    public Task<RestResponse> SendAsync(string method, string endpoint, CancellationToken c, bool h = false, string r = null, IEnumerable<KeyValuePair<string, IEnumerable<string>>> q = null) => Answer(method, endpoint, "");
    public Task<RestResponse> SendAsync(string method, string endpoint, string json, CancellationToken c, bool h = false, string r = null, IEnumerable<KeyValuePair<string, IEnumerable<string>>> q = null) => Answer(method, endpoint, json);
    public Task<RestResponse> SendAsync(string method, string endpoint, IReadOnlyDictionary<string, object> parts, CancellationToken c, bool h = false, string r = null, IEnumerable<KeyValuePair<string, IEnumerable<string>>> q = null) =>
        Answer(method, endpoint, parts.TryGetValue("payload_json", out var body) ? body.ToString() : "");

    private Task<RestResponse> Answer(string method, string endpoint, string body)
    {
        if (Offline) { throw new System.Net.Http.HttpRequestException("No such host is known."); }
        lock (Requests) { Requests.Add((method, endpoint, body)); }

        string json = "{}";
        var status = HttpStatusCode.OK;
        if (endpoint.StartsWith("users/@me/channels") || (method == "GET" && endpoint.StartsWith("channels/")))
        {
            json = Channel(true);
        }
        else if (endpoint.StartsWith("users/@me")) { json = BOT; }
        else if (endpoint.StartsWith("gateway") && RefuseToken) { status = HttpStatusCode.Unauthorized; json = "{\"message\":\"401: Unauthorized\",\"code\":0}"; }
        else if (endpoint.StartsWith("gateway")) { json = "{\"url\":\"wss://localhost\",\"shards\":1,\"session_start_limit\":{\"total\":1000,\"remaining\":999,\"reset_after\":1,\"max_concurrency\":1}}"; }
        else if (endpoint.Contains("/commands"))
        {
            if (RefuseCommands) { status = HttpStatusCode.Forbidden; json = "{\"message\":\"Missing Access\",\"code\":50001}"; }
            else { json = Registered(body); }
        }
        else if (endpoint.EndsWith("/callback") || endpoint.Contains("/callback?")) { status = HttpStatusCode.NoContent; json = ""; }
        else if (endpoint.StartsWith("webhooks/") || endpoint.Contains("/messages"))
        {
            json = $"{{\"id\":\"{900000000000000000 + Interlocked.Increment(ref _nextId)}\",\"type\":0,\"channel_id\":\"5\",\"author\":{BOT},\"content\":\"\",\"timestamp\":\"2026-01-01T00:00:00+00:00\",\"embeds\":[],\"attachments\":[],\"mentions\":[],\"mention_roles\":[],\"components\":[],\"pinned\":false,\"tts\":false,\"mention_everyone\":false,\"flags\":0}}";
        }

        return Task.FromResult(new RestResponse(status, new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase), new MemoryStream(Encoding.UTF8.GetBytes(json))));
    }

    // Discord returns the commands with an ID each
    private static string Registered(string body)
    {
        using (var json = JsonDocument.Parse(body))
        {
            int id = 700;
            return "[" + string.Join(",", json.RootElement.EnumerateArray().Select(command =>
                $"{{\"id\":\"{++id}\",\"application_id\":\"{APP}\",\"version\":\"1\"," + command.GetRawText().TrimStart().Substring(1))) + "]";
        }
    }

    public static string Channel(bool direct) => direct
        ? "{\"id\":\"5\",\"type\":1,\"recipients\":[{\"id\":\"200\",\"username\":\"owner\",\"discriminator\":\"0\",\"avatar\":null}]}"
        : "{\"id\":\"6\",\"type\":0,\"name\":\"bot\",\"guild_id\":\"7\",\"permission_overwrites\":[]}";
}
