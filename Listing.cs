using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using RedLoader;
using RedLoader.Utils;
using Sons.Multiplayer;
using SonsSdk;
using Steamworks;

namespace LauncherServer;

/// <summary>
/// Keeps this server (or this player's hosted game) in the sotf-mods.com server directory: a heartbeat every
/// minute while it is hosted, its picture and icon when they change, and a DELETE when it stops.
/// </summary>
internal static class Listing
{
    const string Api = "https://sotf-mods.com/api/v2";
    const string Version = "1.0.1";
    const string Agent = "LauncherServer/" + Version;
    const string ProbeKey = "sotfm_probe";

    static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(20) };
    static readonly JsonSerializerOptions Json = new() { IncludeFields = true, WriteIndented = true, PropertyNamingPolicy = JsonNamingPolicy.CamelCase, ReadCommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true };

    internal class Settings
    {
        public bool Enabled = true;
        public bool ListHostedGames = true;
        public string Name = "";
        public string Title = "";
        public string Motd = "";
        public string Description = "";
        public List<string> Languages = new();
        public List<string> Tags = new();
        public string Discord = "";
        public string Website = "";
        public string Image = "image.png";
        public string Icon = "icon.png";
        public bool ShowPlayerNames = true;
        public List<string> OptionalMods = new();
        public List<string> HiddenMods = new();
    }

    class Saved
    {
        public string Id;
        public string Token;
    }

    static string Dir => Path.Combine(LoaderEnvironment.ModsDirectory, "LauncherServer");
    static string ConfigFile => Path.Combine(Dir, "server.json");
    static string StateFile => Path.Combine(Dir, "state.json");

    static Settings cfg = new();
    static Saved saved = new();
    static bool setup, started, busy, live, paused;
    static long nextAt;
    static string lastBad, lastReason = "", status = "not hosting";
    static bool? lastListed;
    static List<(string id, string version, bool required)> mods;
    static (string name, string mode) dsConfig;

    public static void Init()
    {
        try
        {
            Directory.CreateDirectory(Dir);
            if (File.Exists(ConfigFile)) cfg = JsonSerializer.Deserialize<Settings>(File.ReadAllText(ConfigFile), Json) ?? new();
            else File.WriteAllText(ConfigFile, JsonSerializer.Serialize(cfg, Json));
            if (File.Exists(StateFile)) saved = JsonSerializer.Deserialize<Saved>(File.ReadAllText(StateFile), Json) ?? new();
        }
        catch (Exception e)
        {
            RLog.Error("[LauncherServer] server.json: " + e.Message + " (fix it; the server is not listed until then)");
            cfg = new Settings { Enabled = false };
        }
    }

    public static void Setup()
    {
        if (setup) return;
        setup = true;
        GlobalEvents.OnUpdate.Subscribe(Tick);
        SdkEvents.OnSonsSceneInitialized.Subscribe(s =>
        {
            if (s != ESonsScene.Title) return;
            started = false;
            Stop(false);
        });
    }

    public static void Started()
    {
        if (started) return;
        started = true;
        mods = null;
        nextAt = Environment.TickCount64 + 5000;
        if (LoaderEnvironment.IsDedicatedServer) dsConfig = ReadDsConfig();
        RLog.Msg($"[LauncherServer] {Agent}: {(cfg.Enabled ? "the server goes on sotf-mods.com while it is hosted" : "off in server.json")}");
    }

    public static void SendSoon() { paused = false; nextAt = 0; }

    public static void Pause()
    {
        paused = true;
        Stop(false);
        RLog.Msg("[LauncherServer] off the list until listing_now or a restart");
    }

    public static void LogStatus() =>
        RLog.Msg($"[LauncherServer] {status}; id {saved.Id ?? "none"}; listed {lastListed?.ToString() ?? "?"} {lastReason}; private probe {probe}");

    static void Tick()
    {
        if (!started || !cfg.Enabled || paused) return;
        if (probe == ProbeState.Asked) CheckProbe();
        if (busy || Environment.TickCount64 < nextAt) return;
        nextAt = Environment.TickCount64 + 60000;
        try { Beat(); }
        catch (Exception e) { Once("heartbeat: " + e.Message); }
    }

    // ---------------------------------------------------------------- what is hosted now

    class Hosted
    {
        public string Kind, Name, Mode, LobbyId, SteamId;
        public int Players, Max, GamePort, QueryPort;
        public bool Password;
        public List<string> Names = new();
    }

    static Hosted Gather()
    {
        if (LoaderEnvironment.IsDedicatedServer)
        {
            var h = new Hosted
            {
                Kind = "dedicated",
                Name = dsConfig.name,
                Mode = dsConfig.mode,
                SteamId = DsSteamId().ToString(),
                GamePort = GameServerManager.GamePort,
                QueryPort = GameServerManager.QueryPort,
                Max = GameServerManager.MaxPlayers,
                Password = GameServerManager.IsPasswordProtected,
            };
            var clients = GameServerManager._clientConnectionInfo;
            if (clients != null)
            {
                h.Players = clients.Count;
                foreach (var kv in clients)
                    if (!string.IsNullOrEmpty(kv.Value.Item1)) h.Names.Add(kv.Value.Item1);
            }
            return h;
        }
        if (!cfg.ListHostedGames || !CoopLobbyManager.IsInLobby() || !CoopLobbyManager.ActiveIsOwner()) return null;
        var lobby = CoopLobbyManager.ActiveLobbyId();
        if (lobby.m_SteamID == 0) return null;
        var g = new Hosted
        {
            Kind = "lobby",
            LobbyId = lobby.m_SteamID.ToString(),
            Name = Strip(CoopLobbyManager.ActiveName()),
            Mode = SteamMatchmaking.GetLobbyData(lobby, CoopLobby.LobbyPchKeyGameMode) ?? "",
            Players = SteamMatchmaking.GetNumLobbyMembers(lobby),
            Max = SteamMatchmaking.GetLobbyMemberLimit(lobby),
        };
        for (int i = 0; i < g.Players; i++)
        {
            var n = SteamFriends.GetFriendPersonaName(SteamMatchmaking.GetLobbyMemberByIndex(lobby, i));
            if (!string.IsNullOrEmpty(n)) g.Names.Add(n);
        }
        return g;
    }

    // the game's own copy (GameServerManager.ServerId) stays 0 on a dedicated server: Steam's game server API has it
    static ulong DsSteamId()
    {
        try { if (SteamGameServer.BLoggedOn()) return SteamGameServer.GetSteamID().m_SteamID; }
        catch (Exception e) { Once("Steam id: " + e.Message); }
        return GameServerManager.ServerId.m_SteamID;
    }

    static string Strip(string s) => System.Text.RegularExpressions.Regex.Replace(s ?? "", "<[^<>]*>", "").Trim();

    static bool dsLanOnly;
    static long idWaitSince;

    // the dedicated server's own settings (name, mode): dedicatedserver.cfg in its user data folder
    static (string, string) ReadDsConfig()
    {
        try
        {
            var args = Environment.GetCommandLineArgs();
            var at = Array.FindIndex(args, a => a.Equals("-userdatapath", StringComparison.OrdinalIgnoreCase));
            var dir = at >= 0 && at + 1 < args.Length ? args[at + 1]
                : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "AppData", "LocalLow", "Endnight", "SonsOfTheForestDS");
            var file = Path.Combine(dir, "dedicatedserver.cfg");
            if (!File.Exists(file)) return ("", "");
            using var doc = JsonDocument.Parse(File.ReadAllText(file), new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });
            string S(string n) => doc.RootElement.TryGetProperty(n, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() ?? "" : "";
            dsLanOnly = doc.RootElement.TryGetProperty("LanOnly", out var lan) && lan.ValueKind == JsonValueKind.True;
            return (S("ServerName"), S("GameMode"));
        }
        catch (Exception e)
        {
            Once("dedicatedserver.cfg: " + e.Message);
            return ("", "");
        }
    }

    // the mods this game runs (manifest id and version), libraries too; server.json can hide some or make them optional
    static List<(string id, string version, bool required)> Mods()
    {
        if (mods != null) return mods;
        var loaded = ModBase.RegisteredMelons.Select(m => m.ID).Where(x => !string.IsNullOrEmpty(x)).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var found = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var libs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var root in new[] { LoaderEnvironment.ModsDirectory, Path.Combine(LoaderEnvironment.GameRootDirectory, "Libs") })
        {
            if (!Directory.Exists(root)) continue;
            foreach (var dir in Directory.GetDirectories(root))
            {
                var file = Path.Combine(dir, "manifest.json");
                if (!File.Exists(file)) continue;
                try
                {
                    using var doc = JsonDocument.Parse(File.ReadAllText(file));
                    var r = doc.RootElement;
                    var id = r.TryGetProperty("id", out var i) ? i.GetString() : null;
                    if (string.IsNullOrEmpty(id)) continue;
                    var lib = r.TryGetProperty("type", out var t) && t.GetString() == "Library";
                    if (!lib && !File.Exists(dir + ".dll")) continue;
                    if (lib) libs.Add(id);
                    found[id] = r.TryGetProperty("version", out var v) ? v.GetString() ?? "" : "";
                }
                catch (Exception e) { Once($"{Path.GetFileName(dir)}/manifest.json: {e.Message}"); }
            }
        }
        // only what really loaded (a client-only mod is skipped by a dedicated server), when that can be told
        if (found.Keys.Any(loaded.Contains))
            foreach (var id in found.Keys.ToList())
                if (!loaded.Contains(id) && !libs.Contains(id)) found.Remove(id);
        mods = found
            .Where(x => !cfg.HiddenMods.Contains(x.Key, StringComparer.OrdinalIgnoreCase) && !x.Key.Equals("LauncherServer", StringComparison.OrdinalIgnoreCase))
            .OrderBy(x => x.Key, StringComparer.OrdinalIgnoreCase)
            .Take(200)
            .Select(x => (x.Key, Clip(x.Value, 32), !cfg.OptionalMods.Contains(x.Key, StringComparer.OrdinalIgnoreCase)))
            .ToList();
        return mods;
    }

    // ---------------------------------------------------------------- is a hosted game public? (friends-only and private games are never listed)

    enum ProbeState { Unknown, Asked, Public, Private }
    static ProbeState probe;
    static long probeAt;
    static SteamAPICall_t probeCall;
    static CSteamID probeLobby;

    // Steam's lobby search only finds public lobbies: the game's own lobby is looked for by a value only it has.
    static void StartProbe(CSteamID lobby)
    {
        var nonce = Guid.NewGuid().ToString("N")[..16];
        SteamMatchmaking.SetLobbyData(lobby, ProbeKey, nonce);
        SteamMatchmaking.AddRequestLobbyListStringFilter(ProbeKey, nonce, ELobbyComparison.k_ELobbyComparisonEqual);
        SteamMatchmaking.AddRequestLobbyListDistanceFilter(ELobbyDistanceFilter.k_ELobbyDistanceFilterWorldwide);
        probeCall = SteamMatchmaking.RequestLobbyList();
        probeLobby = lobby;
        probeAt = Environment.TickCount64;
        probe = ProbeState.Asked;
    }

    static void CheckProbe()
    {
        try
        {
            if (!SteamUtils.IsAPICallCompleted(probeCall, out var failed))
            {
                if (Environment.TickCount64 - probeAt > 15000) { probe = ProbeState.Unknown; Once("Steam did not answer whether the game is public"); }
                return;
            }
            var found = false;
            if (!failed)
                for (int i = 0; i < 50; i++)
                {
                    var l = SteamMatchmaking.GetLobbyByIndex(i);
                    if (l.m_SteamID == 0) break;
                    if (l.m_SteamID == probeLobby.m_SteamID) { found = true; break; }
                }
            var was = probe;
            probe = failed ? ProbeState.Unknown : found ? ProbeState.Public : ProbeState.Private;
            if (probe == ProbeState.Private && was != ProbeState.Private)
                RLog.Msg("[LauncherServer] this game is friends-only or private: it is not listed on sotf-mods.com");
            nextAt = 0;
        }
        catch (Exception e)
        {
            probe = ProbeState.Unknown;
            Once("public check: " + e.Message);
        }
    }

    // ---------------------------------------------------------------- the heartbeat

    static void Beat()
    {
        var h = Gather();
        if (h != null && h.Kind == "lobby")
        {
            var lobby = CoopLobbyManager.ActiveLobbyId();
            if (probe is ProbeState.Unknown || probeLobby.m_SteamID != lobby.m_SteamID || Environment.TickCount64 - probeAt > 300000)
            {
                StartProbe(lobby);
                nextAt = Environment.TickCount64 + 60000;
                return;
            }
            if (probe != ProbeState.Public) h = null;
        }
        if (h == null)
        {
            if (live) Stop(false);
            status = "not hosting";
            return;
        }
        // a LAN-only server gets a Steam id too, but nobody outside its network can join it: never listed
        if (h.Kind == "dedicated" && dsLanOnly)
        {
            if (live) Stop(false);
            status = "not listed: LanOnly is true in dedicatedserver.cfg";
            Once("\"LanOnly\": true in dedicatedserver.cfg, so the server is not listed on sotf-mods.com (players outside your network could not join it). Set it to false and restart the server to list it.");
            nextAt = Environment.TickCount64 + 60000;
            return;
        }
        if (h.Kind == "dedicated" && (h.SteamId == "0" || h.QueryPort == 0))
        {
            status = "waiting for Steam to give the server its id";
            if (idWaitSince == 0) idWaitSince = Environment.TickCount64;
            // say why once, in words the owner can act on
            if (Environment.TickCount64 - idWaitSince > 120000)
                Once("no Steam id after 2 minutes: the server is not logged on to Steam (check its ports and internet); it is listed as soon as it is.");
            nextAt = Environment.TickCount64 + 15000;
            return;
        }

        var name = Clip(cfg.Name != "" ? cfg.Name : h.Name, 64);
        if (name.Trim() == "") name = h.Kind == "dedicated" ? "Sons Of The Forest server" : "Sons Of The Forest game";
        var image = Picture(cfg.Image, 4 << 20);
        var icon = Picture(cfg.Icon, 1 << 20);
        var body = new JsonObject
        {
            ["id"] = saved.Id != null && saved.Token != null ? saved.Id : null,
            ["token"] = saved.Id != null && saved.Token != null ? saved.Token : null,
            ["kind"] = h.Kind,
            ["name"] = name,
            ["title"] = cfg.Title ?? "",
            ["motd"] = cfg.Motd ?? "",
            ["description"] = cfg.Description ?? "",
            ["languages"] = new JsonArray(cfg.Languages.Select(l => (JsonNode)l.Trim().ToLowerInvariant()).Take(3).ToArray()),
            ["tags"] = new JsonArray(cfg.Tags.Select(Tag).Where(t => t != "").Distinct().Take(8).Select(t => (JsonNode)t).ToArray()),
            ["mode"] = Clip(h.Mode ?? "", 32),
            ["players"] = Math.Clamp(h.Players, 0, 64),
            ["maxPlayers"] = Math.Clamp(h.Max, 0, 64),
            ["playerNames"] = new JsonArray(cfg.ShowPlayerNames ? h.Names.Select(n => (JsonNode)Clip(n, 32)).Take(64).ToArray() : Array.Empty<JsonNode>()),
            ["password"] = h.Password,
            ["gameVersion"] = Application.version,
            ["loaderVersion"] = LoaderVersion(),
            ["agent"] = Agent,
            ["imageHash"] = image?.hash,
            ["iconHash"] = icon?.hash,
            ["mods"] = new JsonArray(Mods().Select(m => (JsonNode)new JsonObject { ["id"] = m.id, ["version"] = m.version, ["required"] = m.required }).ToArray()),
        };
        if (h.Kind == "lobby") body["lobbyId"] = h.LobbyId;
        else
        {
            body["steamId"] = h.SteamId;
            body["gamePort"] = h.GamePort;
            body["queryPort"] = h.QueryPort;
        }
        if (!string.IsNullOrWhiteSpace(cfg.Discord)) body["discord"] = cfg.Discord.Trim();
        if (!string.IsNullOrWhiteSpace(cfg.Website)) body["website"] = cfg.Website.Trim();
        var text = body.ToJsonString();
        // a body the API refused is not sent again as it is
        if (text == lastBad) { status = "refused by sotf-mods.com: fix server.json"; return; }
        busy = true;
        Task.Run(() => Send(text, image, icon));
    }

    static void Send(string text, (byte[] bytes, string hash, string type)? image, (byte[] bytes, string hash, string type)? icon)
    {
        try
        {
            using var req = new HttpRequestMessage(HttpMethod.Post, Api + "/servers/heartbeat") { Content = new StringContent(text, Encoding.UTF8, "application/json") };
            req.Headers.UserAgent.ParseAdd(Agent);
            using var r = Http.Send(req);
            var answer = r.Content.ReadAsStringAsync().GetAwaiter().GetResult();
            var code = (int)r.StatusCode;
            if (code == 200)
            {
                using var doc = JsonDocument.Parse(answer);
                var root = doc.RootElement;
                var id = root.TryGetProperty("id", out var i) ? i.GetString() : null;
                var token = root.TryGetProperty("token", out var t) && t.ValueKind == JsonValueKind.String ? t.GetString() : null;
                if (id != null && (id != saved.Id || token != null))
                {
                    saved.Id = id;
                    if (token != null) saved.Token = token;
                    Save();
                }
                var next = root.TryGetProperty("next", out var n) && n.ValueKind == JsonValueKind.Number ? n.GetInt32() : 60;
                nextAt = Environment.TickCount64 + Math.Max(20, next) * 1000L;
                var listed = !root.TryGetProperty("listed", out var l) || l.ValueKind != JsonValueKind.False;
                var reason = root.TryGetProperty("reason", out var why) && why.ValueKind == JsonValueKind.String ? why.GetString() : "";
                if (lastListed != listed || reason != lastReason)
                    RLog.Msg(listed ? $"[LauncherServer] listed on sotf-mods.com (id {id})" : $"[LauncherServer] sent, but not listed: {reason}");
                lastListed = listed;
                lastReason = reason;
                live = true;
                status = listed ? "listed" : "not listed: " + reason;
                if (root.TryGetProperty("upload", out var up) && up.ValueKind == JsonValueKind.Array)
                    foreach (var u in up.EnumerateArray())
                    {
                        var what = u.GetString();
                        if (what == "image" && image != null) Upload("image", image.Value);
                        else if (what == "icon" && icon != null) Upload("icon", icon.Value);
                    }
            }
            else if (code == 401)
            {
                RLog.Msg("[LauncherServer] sotf-mods.com did not know this server's id: registering it again");
                saved = new Saved();
                Save();
                nextAt = Environment.TickCount64 + 21000;
            }
            else if (code == 429)
            {
                var wait = r.Headers.RetryAfter?.Delta?.TotalSeconds ?? 60;
                nextAt = Environment.TickCount64 + (long)(Math.Max(wait, 20) * 1000);
                Once($"too many requests: waiting {wait:0} s");
            }
            else if (code >= 400 && code < 500)
            {
                lastBad = text;
                status = $"refused ({code})";
                RLog.Error($"[LauncherServer] sotf-mods.com refused the server's details ({code}): {Clip(answer, 1500)}");
            }
            else Once($"sotf-mods.com answered {code}: trying again in a minute");
        }
        catch (Exception e)
        {
            Once("sotf-mods.com cannot be reached: " + (e.InnerException ?? e).Message);
        }
        finally { busy = false; }
    }

    static void Upload(string what, (byte[] bytes, string hash, string type) pic)
    {
        try
        {
            using var req = new HttpRequestMessage(HttpMethod.Put, $"{Api}/servers/{saved.Id}/{what}") { Content = new ByteArrayContent(pic.bytes) };
            req.Content.Headers.ContentType = new MediaTypeHeaderValue(pic.type);
            req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", saved.Token);
            req.Headers.UserAgent.ParseAdd(Agent);
            using var r = Http.Send(req);
            var answer = r.Content.ReadAsStringAsync().GetAwaiter().GetResult();
            if (r.IsSuccessStatusCode) RLog.Msg($"[LauncherServer] {what} uploaded");
            else Once($"the {what} was refused ({(int)r.StatusCode}): {Clip(answer, 500)}");
        }
        catch (Exception e) { Once($"{what} upload: " + (e.InnerException ?? e).Message); }
    }

    /// <summary>Takes the server off the list now (quit, back to the title, or no longer hosting).</summary>
    public static void Stop(bool quitting)
    {
        if (!live || saved.Id == null || saved.Token == null) return;
        live = false;
        lastListed = null;
        status = "not hosting";
        var id = saved.Id;
        var token = saved.Token;
        var t = Task.Run(() =>
        {
            try
            {
                using var req = new HttpRequestMessage(HttpMethod.Delete, $"{Api}/servers/{id}");
                req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
                req.Headers.UserAgent.ParseAdd(Agent);
                using var r = Http.Send(req);
                RLog.Msg((int)r.StatusCode is 204 or 200 or 404 ? "[LauncherServer] off the list" : $"[LauncherServer] leaving the list: {(int)r.StatusCode}");
            }
            catch (Exception e) { Once("leaving the list: " + (e.InnerException ?? e).Message); }
        });
        if (quitting) t.Wait(3000);
    }

    // ---------------------------------------------------------------- helpers

    static (byte[] bytes, string hash, string type)? Picture(string file, int max)
    {
        if (string.IsNullOrWhiteSpace(file)) return null;
        var path = Path.IsPathRooted(file) ? file : Path.Combine(Dir, file);
        if (!File.Exists(path)) return null;
        var ext = Path.GetExtension(path).ToLowerInvariant();
        var type = ext switch { ".png" => "image/png", ".jpg" or ".jpeg" => "image/jpeg", ".webp" => "image/webp", _ => null };
        if (type == null) { Once($"{file}: only png, jpg or webp"); return null; }
        var bytes = File.ReadAllBytes(path);
        if (bytes.Length > max) { Once($"{file} is bigger than {max >> 20} MB"); return null; }
        return (bytes, Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant(), type);
    }

    static string Tag(string t) => new string((t ?? "").Trim().ToLowerInvariant().Replace(' ', '-').Where(c => c is >= 'a' and <= 'z' or >= '0' and <= '9' or '-').Take(16).ToArray());

    static string Clip(string s, int n) => s == null ? "" : s.Length > n ? s[..n] : s;

    static string LoaderVersion()
    {
        var v = typeof(ModBase).Assembly.GetName().Version;
        return v == null ? "" : $"{v.Major}.{v.Minor}.{v.Build}";
    }

    static void Save()
    {
        try { File.WriteAllText(StateFile, JsonSerializer.Serialize(saved, Json)); }
        catch (Exception e) { Once("state.json: " + e.Message); }
    }

    static readonly HashSet<string> seen = new();

    static void Once(string what)
    {
        lock (seen)
            if (!seen.Add(what)) return;
        RLog.Warning("[LauncherServer] " + what);
    }
}
