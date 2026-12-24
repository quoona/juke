using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Juke;

public enum Fault { Offline, SignedOut, Limit, NotFound, WrongKey, Other }

public class ApiProblem(Fault kind, string words) : Exception(words)
{
    public Fault Kind { get; } = kind;
}

// The Web API: lists, search, likes and other devices. Playing on this computer goes through Soloist.
public class Spotify
{
    const string Scopes = "user-read-playback-state user-modify-playback-state playlist-read-private playlist-read-collaborative user-library-read user-library-modify";
    const string Redirect = "http://127.0.0.1:8888/callback";
    static readonly string Api = Local("JUKE_API") ?? "https://api.spotify.com/v1/";
    static readonly string Accounts = Local("JUKE_ACCOUNTS") ?? "https://accounts.spotify.com/";

    readonly HttpClient http = new(new SocketsHttpHandler { PooledConnectionLifetime = TimeSpan.FromMinutes(5), AutomaticDecompression = DecompressionMethods.All }) { Timeout = TimeSpan.FromSeconds(15), MaxResponseContentBufferSize = 16 << 20 };
    readonly SemaphoreSlim renewing = new(1, 1);
    readonly Dictionary<string, DateTime> blocked = [];
    string? refresh = Store.LoadToken(), access;
    DateTime accessUntil;

    public string ClientId = "";
    public bool SignedIn => refresh != null && ClientId != "";
    public int Calls { get; private set; }

    // For tests against a pretend server, which has to be on this computer: the sign-in never goes anywhere else.
    public static string? Local(string name) => Environment.GetEnvironmentVariable(name) is string url && new Uri(url).IsLoopback ? url : null;

    public DateTime? BlockedUntil
    {
        get { lock (blocked) return blocked.Values.Where(t => t > DateTime.Now).Select(t => (DateTime?)t).Max(); }
    }

    // ---- lists

    public async Task<(List<Playlist> Lists, int Total)> Playlists(int offset)
    {
        var page = await Call(HttpMethod.Get, $"me/playlists?limit=50&offset={offset}");
        var lists = page.Get("items").Items().Where(p => p.ValueKind == JsonValueKind.Object).Select(p => new Playlist(p.Text("uri"), p.Text("id"), p.Text("name").Tidy(),
            Math.Max(p.Get("items").Number("total", 0), p.Get("tracks").Number("total", 0)), p.Get("owner").Text("id") == "spotify")).ToList();
        return (lists, page.Number("total", lists.Count));
    }

    // Count is what was on the page, some of it may not be a song.
    public record TrackPage(List<Track> Tracks, int Count, int Total);

    public Task<TrackPage> PlaylistTracks(string id, int offset) => Page($"playlists/{id}/items?limit=100&additional_types=track,episode&fields=total,items(is_local,item(uri,name,type,duration_ms,images,show(uri,name),artists(name),album(uri,name,images)))&offset={offset}");
    public Task<TrackPage> Liked(int offset) => Page($"me/tracks?limit=50&offset={offset}");

    async Task<TrackPage> Page(string path)
    {
        var page = await Call(HttpMethod.Get, path);
        var items = page.Get("items").Items().ToList();
        var tracks = items.Select(i => ParseTrack(i.Get("item").ValueKind == JsonValueKind.Object ? i.Get("item") : i.Get("track"))).OfType<Track>().ToList();
        return new TrackPage(tracks, items.Count, page.Number("total", 0));
    }

    public async Task<List<Track>> Search(string words)
    {
        var page = await Call(HttpMethod.Get, $"search?type=track&limit=10&q={Uri.EscapeDataString(words)}");
        return page.Get("tracks").Get("items").Items().Select(ParseTrack).OfType<Track>().ToList();
    }

    public async Task<bool> IsLiked(string uri) => (await Call(HttpMethod.Get, $"me/library/contains?uris={Uri.EscapeDataString(uri)}")).Items().FirstOrDefault().ValueKind == JsonValueKind.True;
    public Task Like(string uri, bool on) => Call(on ? HttpMethod.Put : HttpMethod.Delete, $"me/library?uris={Uri.EscapeDataString(uri)}");

    // ---- other devices

    public async Task<List<Device>> Devices() => (await Call(HttpMethod.Get, "me/player/devices")).Get("devices").Items().Where(d => !d.Flag("is_restricted") && d.Text("id") != "")
        .Select(d => new Device(d.Text("id"), d.Text("name").Tidy(), d.Text("type"), d.Flag("is_active"))).ToList();

    public Task<JsonElement> State() => Call(HttpMethod.Get, "me/player?additional_types=track,episode");
    public async Task<List<Queued>> Queue() => (await Call(HttpMethod.Get, "me/player/queue")).Get("queue").Items().Select(ParseTrack).OfType<Track>().Select(t => new Queued(t, false)).ToList();
    public Task MoveTo(string device, bool play) => Call(HttpMethod.Put, "me/player", new { device_ids = new[] { device }, play });
    public Task Tell(HttpMethod how, string what) => Call(how, "me/player/" + what);

    public Task Play(string? device, string? context, string? offset, IEnumerable<string>? uris, int position = 0)
    {
        var body = new Dictionary<string, object>();
        if (context != null) body["context_uri"] = context;
        if (context != null && offset != null) body["offset"] = new { uri = offset };
        if (uris != null) body["uris"] = uris;
        if (position > 0) body["position_ms"] = position;
        return Call(HttpMethod.Put, "me/player/play" + (device == null ? "" : $"?device_id={device}"), body.Count == 0 ? null : body);
    }

    public static Track? ParseTrack(JsonElement t)
    {
        if (t.Text("uri") == "") return null;
        var (album, show) = (t.Get("album"), t.Get("show"));
        var home = album.ValueKind == JsonValueKind.Object ? album : show;
        var artist = string.Join(", ", t.Get("artists").Items().Select(a => a.Text("name")));
        var images = (t.Get("images").ValueKind == JsonValueKind.Array ? t : home).Get("images").Items().OrderBy(i => Math.Abs(i.Number("width", 300) - 300)).ToList();
        return new Track(t.Text("uri"), t.Text("name").Tidy(), (artist != "" ? artist : show.Text("name")).Tidy(), home.Text("name").Tidy(), home.Text("uri"), t.Number("duration_ms", 0), images.Count == 0 ? "" : images[0].Text("url"));
    }

    // Album art. No sign-in goes with it, the address comes from Spotify's answers.
    public async Task<byte[]> Download(string url)
    {
        if (new Uri(url) is not ({ Scheme: "https" } or { Scheme: "http", IsLoopback: true })) throw new InvalidDataException("Not a web address.");
        return await http.GetByteArrayAsync(url);
    }

    // ---- calls

    async Task<JsonElement> Call(HttpMethod method, string path, object? body = null)
    {
        // Limits are per group of endpoints. Which ones Spotify does not say, so the first two words of the path have to do.
        var group = string.Join('/', path.Split('?')[0].Split('/').Take(2));
        for (var attempt = 0; ; attempt++)
        {
            lock (blocked) if (blocked.TryGetValue(group, out var until) && until > DateTime.Now) throw new ApiProblem(Fault.Limit, "Spotify asks to wait");
            var token = await Access();
            using var request = new HttpRequestMessage(method, Api + path) { Headers = { Authorization = new AuthenticationHeaderValue("Bearer", token) } };
            if (body != null) request.Content = JsonContent.Create(body);
            else if (method != HttpMethod.Get) request.Content = new ByteArrayContent([]);
            Calls++;
            using var response = await Send(request);
            if (response.StatusCode == HttpStatusCode.Unauthorized && attempt == 0) { access = null; continue; }
            var text = await response.Content.ReadAsStringAsync();
            if (response.StatusCode == HttpStatusCode.TooManyRequests)
            {
                var wait = response.Headers.RetryAfter?.Delta ?? TimeSpan.FromSeconds(30);
                if (!text.Contains("QUOTA_EXCEEDED") && wait.TotalSeconds <= 5 && attempt < 3) { await Task.Delay(wait); continue; }
                lock (blocked) blocked[group] = DateTime.Now + wait;
                throw new ApiProblem(Fault.Limit, "Spotify asks to wait");
            }
            if (response.StatusCode == HttpStatusCode.NotFound) throw new ApiProblem(Fault.NotFound, "Spotify cannot find it");
            if (!response.IsSuccessStatusCode) throw new ApiProblem(response.StatusCode == HttpStatusCode.Unauthorized ? Fault.SignedOut : Fault.Other, Reason(text) ?? $"Spotify says {(int)response.StatusCode}");
            return Parse(text);
        }
    }

    static JsonElement Parse(string text)
    {
        try { return string.IsNullOrWhiteSpace(text) ? default : JsonDocument.Parse(text).RootElement; }
        catch (JsonException) { return default; }
    }

    static string? Reason(string text) => Parse(text).Get("error").Text("message") is { Length: > 0 } words ? words.Tidy() : null;

    async Task<HttpResponseMessage> Send(HttpRequestMessage request)
    {
        try { return await http.SendAsync(request); }
        catch (Exception problem) when (problem is HttpRequestException or TaskCanceledException) { throw new ApiProblem(Fault.Offline, "No connection"); }
    }

    // ---- signing in

    async Task<string> Access()
    {
        await renewing.WaitAsync();
        try
        {
            if (access != null && DateTime.Now < accessUntil) return access;
            if (refresh == null) throw new ApiProblem(Fault.SignedOut, "Signed out");
            await Token(new() { ["grant_type"] = "refresh_token", ["refresh_token"] = refresh, ["client_id"] = ClientId });
            return access!;
        }
        finally { renewing.Release(); }
    }

    async Task Token(Dictionary<string, string> form)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, Accounts + "api/token") { Content = new FormUrlEncodedContent(form) };
        using var response = await Send(request);
        var text = await response.Content.ReadAsStringAsync();
        var answer = Parse(text);
        if (response.IsSuccessStatusCode && answer.Text("access_token") is { Length: > 0 } fresh)
        {
            (access, accessUntil) = (fresh, DateTime.Now.AddSeconds(answer.Number("expires_in", 3600) - 60));
            // The old one stops working as soon as a new one is handed out.
            if (answer.Text("refresh_token") is { Length: > 0 } next && next != refresh) Store.SaveToken(refresh = next);
            return;
        }
        // Only invalid_grant means the sign-in itself is over. Anything else can pass by itself.
        if (answer.Text("error") == "invalid_grant") { (refresh, access) = (null, null); Store.ForgetToken(); throw new ApiProblem(Fault.SignedOut, "Signed out"); }
        if (answer.Text("error") == "invalid_client") throw new ApiProblem(Fault.WrongKey, "Spotify does not know this client ID");
        throw new ApiProblem(response.StatusCode == HttpStatusCode.TooManyRequests ? Fault.Limit : Fault.Offline, "Spotify did not answer the sign-in");
    }

    // Opens the browser and waits for it to come back to this computer.
    public async Task SignIn(string clientId, CancellationToken stop)
    {
        static string Random() => Convert.ToBase64String(RandomNumberGenerator.GetBytes(48)).Replace('+', '-').Replace('/', '_');
        var (verifier, state) = (Random(), Random());
        var challenge = Convert.ToBase64String(SHA256.HashData(Encoding.ASCII.GetBytes(verifier))).Replace('+', '-').Replace('/', '_').TrimEnd('=');
        var door = new TcpListener(IPAddress.Loopback, 8888);
        try { door.Start(); } catch (SocketException) { throw new ApiProblem(Fault.Other, "Port 8888 is in use by another program"); }
        try
        {
            var query = new Dictionary<string, string> { ["client_id"] = clientId, ["response_type"] = "code", ["redirect_uri"] = Redirect, ["state"] = state, ["scope"] = Scopes, ["code_challenge_method"] = "S256", ["code_challenge"] = challenge };
            Store.Show(Accounts + "authorize?" + string.Join('&', query.Select(q => $"{q.Key}={Uri.EscapeDataString(q.Value)}")));
            var code = await WaitForCode(door, state, stop);
            ClientId = clientId;
            await Token(new() { ["grant_type"] = "authorization_code", ["code"] = code, ["redirect_uri"] = Redirect, ["client_id"] = clientId, ["code_verifier"] = verifier });
        }
        finally { door.Stop(); }
    }

    static async Task<string> WaitForCode(TcpListener door, string state, CancellationToken stop)
    {
        while (true)
        {
            using var visitor = await door.AcceptTcpClientAsync(stop);
            using var patience = CancellationTokenSource.CreateLinkedTokenSource(stop);
            patience.CancelAfter(5000);
            var stream = visitor.GetStream();
            string? line;
            try { line = await new StreamReader(stream).ReadLineAsync(patience.Token); }
            catch (Exception problem) when (problem is IOException || problem is OperationCanceledException && !stop.IsCancellationRequested) { continue; }
            // Browsers also ask for an icon, and other pages could knock: only the answer with our own state counts.
            if (line?.Split(' ') is not ["GET", var target, ..] || !target.StartsWith("/callback?")) { await Answer(stream, "404 Not Found", ""); continue; }
            var fields = target[10..].Split('&').Select(p => p.Split('=', 2)).Where(p => p.Length == 2).ToLookup(p => p[0], p => Uri.UnescapeDataString(p[1]));
            if (fields["state"].FirstOrDefault() != state) { await Answer(stream, "400 Bad Request", "This is not the page juke is waiting for."); continue; }
            var code = fields["code"].FirstOrDefault();
            await Answer(stream, "200 OK", code == null ? "Spotify said no. Go back to juke to try again." : "Signed in. You can close this page and go back to juke.");
            return code ?? throw new ApiProblem(Fault.Other, "Spotify did not allow it");
        }
    }

    static async Task Answer(NetworkStream stream, string status, string words)
    {
        var page = Encoding.UTF8.GetBytes($"<!doctype html><meta charset=utf-8><title>juke</title><body style=\"background:#15110e;color:#f5ead6;font:18px monospace;padding:3em\">{words}");
        try
        {
            await stream.WriteAsync(Encoding.ASCII.GetBytes($"HTTP/1.1 {status}\r\nContent-Type: text/html\r\nContent-Length: {page.Length}\r\nConnection: close\r\n\r\n"));
            await stream.WriteAsync(page);
        }
        catch (IOException) { }
    }
}
