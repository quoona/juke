using System.IO.Compression;
using System.Net;
using System.Net.Sockets;
using System.Net.WebSockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace JukeCheck;

public record Song(string Id, string Title, string Artist, string Album, int Ms, int Tone)
{
    public string Uri => "spotify:track:" + Id;
    public string AlbumId => "album" + Album.Replace(" ", "");
    public string AlbumUri => "spotify:album:" + AlbumId;
}

public record Mix(string Id, string Name, List<Song> Songs, string Owner = "me")
{
    public string Uri => Id == "album" ? Songs[0].AlbumUri : "spotify:playlist:" + Id;
}

// A pretend Spotify: the Web API, the sign-in and Soloist's line, all about the same music. Songs and artists are made up.
public class World
{
    public readonly List<Song> Songs = [.. new (string, string, string, int, int)[]
    {
        ("Pandan Rain", "Coc and the Puddles", "Wet Season", 228, 0x6fae6a), ("Cold Brew Sunrise", "Ga Trong", "First Light", 177, 0xe8953f), ("Slow Boat to Da Lat", "Don", "Fog Machine", 261, 0x7f9fc0),
        ("Chỉ một ly nữa thôi", "Muop", "Quán quen", 192, 0xc98a5a), ("No Merge on Friday", "The Vang Brothers", "Hotfix", 154, 0xd9574a), ("Nap Under the Desk (Extended Lunch Break Version)", "Bara", "Lunch Break", 303, 0x9a86c4),
        ("雨の夜に帰る道 ⭐", "夜更かしバンド", "真夜中", 215, 0xd95f9b), ("ฝนตกที่บ้าน", "Muop", "Quán quen", 169, 0xc98a5a), ("Last Ferry Home", "Ga Trong", "First Light", 246, 0xe8953f),
        ("Green Light at Le Loi", "The Vang Brothers", "Wet Season", 201, 0x6fae6a), ("Porch Light", "Don", "Fog Machine", 233, 0x7f9fc0), ("One More Sprint", "Bara", "Hotfix", 187, 0xd9574a)
    }.Select((s, i) => new Song($"song{i}", s.Item1, s.Item2, s.Item3, s.Item4 * 1000, s.Item5))];
    public readonly List<Mix> Mixes;
    public readonly List<Song> Liked;
    public readonly List<string> Calls = [], Commands = [];

    // What is going on.
    public string? Active; // juke, phone, tv
    public bool Playing, Shuffle, Paired = true, NetDown, Quota, SignInDead;
    public string Repeat = "off";
    public int Volume = 60, Slow = 60, Wait = 3000, Knocks;
    public string Pass = "access"; // Another one makes the old sign-in run out.
    public bool Mute; // Soloist runs and lets juke in, but says nothing.
    public bool NoCovers;
    public bool TokenDown, Stuck; // Stuck: a download starts and then nothing more comes.
    public int Busy; // How many questions get "too many, wait 2 seconds".
    string refresh = "refresh"; // Only the one handed out last is good.
    public Mix? Context;
    public List<Song> Order = [];
    public byte[] Package = [];
    // The pretend GitHub: the latest juke, its file and what it says about the file.
    public string Latest = "", Digest = "";
    public byte[] Newer = [];
    public int Asked;
    int own; // How many of them are in the context, Spotify added the rest.
    public List<Song> Hand = [];
    public Song? Current;
    public int At;
    int anchor;
    long since;
    public int Position => Current == null ? 0 : (int)Math.Min(Current.Ms, Playing ? anchor + Environment.TickCount64 - since : anchor);
    public void SetPosition(int ms) => (anchor, since) = (ms, Environment.TickCount64);

    public readonly int Port;
    readonly TcpListener door = new(IPAddress.Loopback, 0);
    readonly List<WebSocket> lines = [];
    readonly object gate = new();

    public World()
    {
        Song More(string kind, int i) => new($"{kind}{i}", $"{kind} number {i + 1}", "Filler", "Shelf " + i % 9, 180_000 + i * 1000, 0x7f9fc0);
        Liked = [Songs[0], Songs[2], Songs[3], Songs[8], .. Enumerable.Range(0, 126).Select(i => More("Liked", i))];
        Mixes = [new("late", "Late night port", Songs[..10]), new("coffee", "Coffee first", [Songs[1], Songs[8], Songs[3], Songs[7]]), new("rainy", "Rainy commute", [Songs[0], Songs[9], Songs[2], Songs[10]]),
            new("long", "The long one", [.. Enumerable.Range(0, 250).Select(i => More("Long", i))]), new("weekly", "Discover Weekly", [Songs[11], Songs[5]], "spotify"),
            .. Enumerable.Range(0, 58).Select(i => new Mix($"m{i}", $"Mix {i + 1}", [Songs[i % 12]]))];
        door.Start();
        Port = ((IPEndPoint)door.LocalEndpoint).Port;
        _ = Task.Run(async () => { while (true) { var visitor = await door.AcceptTcpClientAsync(); _ = Task.Run(() => Serve(visitor)); } });
        _ = Task.Run(async () =>
        {
            while (true)
            {
                await Task.Delay(50);
                lock (gate) if (Playing && Current != null && Position >= Current.Ms) Skip(1, Repeat == "track");
            }
        });
    }

    public void Start(Mix context, int at, string device, bool playing = true, int position = 0)
    {
        lock (gate)
        {
            (Context, own, At, Active, Current) = (context, context.Songs.Count, at, device, context.Songs[at]);
            Order = context.Id == "album" ? [.. context.Songs, .. Songs.Except(context.Songs)] : context.Songs;
            Playing = playing;
            SetPosition(position);
            Tell(State());
        }
    }

    public void GiveTo(string? device)
    {
        lock (gate)
        {
            var was = Active;
            Active = device;
            if (was == "juke" != (device == "juke")) Tell(new { type = "device_changed", is_active = device == "juke", device_name = "juke" });
            if (device == "juke") Tell(State());
        }
    }

    void Skip(int step, bool same = false)
    {
        if (Current == null) return;
        if (!same && step > 0 && Hand.Count > 0) { Current = Hand[0]; Hand.RemoveAt(0); }
        else if (!same) { At = ((At + step) % Order.Count + Order.Count) % Order.Count; Current = Order[At]; }
        Playing = true;
        SetPosition(0);
        Tell(new { type = "track_changed", item = Entity(Current) });
        Tell(new { type = "playback_changed", status = "buffering" });
        Tell(new { type = "playback_changed", status = "playing" });
        Tell(new { type = "position_sync", position = Place() });
    }

    // ---- Soloist's line

    object Place() => new { position_ms = Position, timestamp_ms = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(), speed = Playing ? 1.0 : 0.0 };

    object Entity(Song s) => new
    {
        uri = s.Uri, entity_type = "track",
        decorations = new
        {
            identity = new { name = s.Title }, visual_identity = new { cover = new[] { new { url = CoverUrl(s), size = "large" }, new { url = CoverUrl(s) + "?small", size = "small" } } },
            parent = new { entity = new { uri = s.AlbumUri, entity_type = "album", decorations = new { identity = new { name = s.Album } } } },
            creators = new[] { new { entity = new { uri = "spotify:artist:a", entity_type = "artist", decorations = new { identity = new { name = s.Artist } } } } }, playback = new { duration_ms = s.Ms }
        }
    };

    string CoverUrl(Song s) => $"http://127.0.0.1:{Port}/cover/{s.Tone:x6}.png";

    object State() => new
    {
        type = "playback_state", status = Current == null ? "idle" : Playing ? "playing" : "paused", item = Current == null ? null : Entity(Current),
        context = Context == null ? null : new { uri = Context.Uri, entity_type = "playlist", decorations = new { identity = new { name = Context.Name } } },
        position = Place(), volume = Volume, is_active = Active == "juke", options = new { shuffle = Shuffle, repeat = Repeat, playback_speed = 1.0, modes = new { } }, available_actions = new { }
    };

    IEnumerable<Song> Coming => Order.Count == 0 ? [] : Enumerable.Range(1, 30).Select(i => Order[(At + i) % Order.Count]);

    object Queue() => new
    {
        type = "queue_changed", previous = Order.Count == 0 ? [] : Enumerable.Range(1, 5).Select(i => new { uid = "p" + i, source = "context", item = Entity(Order[(At + Order.Count * 5 - i) % Order.Count]) }).ToArray(),
        upcoming = Hand.Select((s, i) => new { uid = "h" + i, source = "queue", item = Entity(s) }).Concat(Coming.Select((s, i) => new { uid = "c" + i, source = (At + 1 + i) % Order.Count >= own ? "autoplay" : "context", item = Entity(s) })).ToArray()
    };

    public void Tell(object message)
    {
        var words = JsonSerializer.SerializeToUtf8Bytes(message);
        lock (gate) foreach (var line in lines.ToList())
            try { line.SendAsync(words, WebSocketMessageType.Text, true, default).Wait(); } catch { lines.Remove(line); }
    }

    public void DropLines() { lock (gate) { foreach (var line in lines) line.Abort(); lines.Clear(); } }
    public void Pair() { Paired = true; Tell(new { type = "auth_state", logged_in = true, is_active = false, device_name = "juke" }); }

    async Task Line(WebSocket line)
    {
        lock (gate)
        {
            lines.Add(line);
            if (!Mute) Tell(new { type = "auth_state", logged_in = Paired, is_active = Active == "juke", device_name = "juke" });
            if (Paired && !Mute) Tell(State());
        }
        var buffer = new byte[4096];
        try
        {
            while (true)
            {
                var got = await line.ReceiveAsync(buffer, default);
                if (got.MessageType == WebSocketMessageType.Close) break;
                var message = JsonDocument.Parse(buffer.AsMemory(0, got.Count)).RootElement;
                await Task.Delay(Slow / 3);
                lock (gate) Obey(message.GetProperty("command").GetString()!, message);
            }
        }
        catch (WebSocketException) { }
        lock (gate) lines.Remove(line);
    }

    void Obey(string command, JsonElement m)
    {
        lock (Commands) Commands.Add(command);
        if (command.StartsWith("skip") || command is "pause" or "seek") if (Active != "juke") { Tell(new { type = "error", message = "not the active device" }); return; }
        switch (command)
        {
            case "play":
                if (m.TryGetProperty("uri", out var uri))
                {
                    var name = uri.GetString()!;
                    if (Mixes.Find(x => x.Uri == name) is { } mix) Start(mix, 0, "juke"); else Start(new Mix("one", "One song", [Songs.Find(s => s.Uri == name)!]), 0, "juke");
                    return;
                }
                SetPosition(Position); Playing = true; Tell(new { type = "playback_changed", status = "playing" }); Tell(new { type = "position_sync", position = Place() });
                break;
            case "pause": var at = Position; Playing = false; SetPosition(at); Tell(new { type = "playback_changed", status = "paused" }); Tell(new { type = "position_sync", position = Place() }); break;
            case "skip_next": Skip(1); break;
            case "skip_prev": Skip(-1); break;
            case "seek": SetPosition(m.GetProperty("position_ms").GetInt32()); Tell(new { type = "position_sync", position = Place() }); break;
            case "set_volume": Volume = m.GetProperty("volume").GetInt32(); Tell(new { type = "volume_changed", volume = Volume }); break;
            case "set_shuffle": Shuffle = m.GetProperty("enabled").GetBoolean(); Tell(Options()); break;
            case "set_repeat_track": Repeat = m.GetProperty("enabled").GetBoolean() ? "track" : Repeat == "track" ? "off" : Repeat; Tell(Options()); break;
            case "set_repeat_context": Repeat = m.GetProperty("enabled").GetBoolean() ? "context" : Repeat == "context" ? "off" : Repeat; Tell(Options()); break;
            case "add_to_queue": Hand.Add(All.First(s => s.Uri == m.GetProperty("uri").GetString())); Tell(Queue()); break;
            case "get_queue": Tell(Queue()); break;
            case "get_state": Tell(State()); break;
            case "activate": GiveTo("juke"); break;
        }
    }

    object Options() => new { type = "options_changed", options = new { shuffle = Shuffle, repeat = Repeat } };
    IEnumerable<Song> All => Songs.Concat(Liked).Concat(Mixes.SelectMany(m => m.Songs));

    // ---- the Web API

    async Task Serve(TcpClient visitor)
    {
        using (visitor)
        {
            try
            {
                var stream = visitor.GetStream();
                while (await ReadHead(stream) is { } head)
                {
                    var lines = head.Split("\r\n");
                    var (method, target) = (lines[0].Split(' ')[0], lines[0].Split(' ')[1]);
                    string Header(string name) => lines.FirstOrDefault(l => l.StartsWith(name + ":", StringComparison.OrdinalIgnoreCase))?[(name.Length + 1)..].Trim() ?? "";
                    if (Header("Upgrade").Equals("websocket", StringComparison.OrdinalIgnoreCase))
                    {
                        var accept = Convert.ToBase64String(SHA1.HashData(Encoding.ASCII.GetBytes(Header("Sec-WebSocket-Key") + "258EAFA5-E914-47DA-95CA-C5AB0DC85B11")));
                        await stream.WriteAsync(Encoding.ASCII.GetBytes($"HTTP/1.1 101 Switching Protocols\r\nUpgrade: websocket\r\nConnection: Upgrade\r\nSec-WebSocket-Accept: {accept}\r\n\r\n"));
                        await Line(WebSocket.CreateFromStream(stream, new WebSocketCreationOptions { IsServer = true }));
                        return;
                    }
                    var body = new byte[int.TryParse(Header("Content-Length"), out var length) ? length : 0];
                    if (Header("Transfer-Encoding") == "chunked") body = await ReadChunks(stream); else await stream.ReadExactlyAsync(body);
                    Interlocked.Increment(ref Knocks);
                    if (NetDown) return;
                    await Task.Delay(Slow);
                    if (Stuck && target == "/soloist")
                    {
                        await stream.WriteAsync(Encoding.ASCII.GetBytes("HTTP/1.1 200 X\r\nContent-Length: 1000\r\n\r\n" + new string('x', 370)));
                        while (Stuck) await Task.Delay(100);
                        return;
                    }
                    var (status, type, answer) = Answer(method, target, Encoding.UTF8.GetString(body), Header("Authorization"));
                    var extra = status == 429 ? $"Retry-After: {(Quota ? Wait : 2)}\r\n" : status == 302 ? $"Location: {Encoding.UTF8.GetString(answer)}\r\n" : "";
                    if (status is 204 or 302) answer = [];
                    await stream.WriteAsync(Encoding.ASCII.GetBytes($"HTTP/1.1 {status} X\r\nContent-Type: {type}\r\n{extra}Content-Length: {answer.Length}\r\n\r\n"));
                    await stream.WriteAsync(answer);
                }
            }
            catch (Exception problem) when (problem is IOException or SocketException) { }
        }
    }

    static async Task<string?> ReadHead(Stream stream)
    {
        var (head, one) = (new List<byte>(), new byte[1]);
        while (await stream.ReadAsync(one) == 1)
        {
            head.Add(one[0]);
            if (head.Count > 3 && head[^1] == 10 && head[^2] == 13 && head[^3] == 10) return Encoding.UTF8.GetString([.. head]).TrimEnd();
        }
        return null;
    }

    static async Task<byte[]> ReadChunks(Stream stream)
    {
        var all = new List<byte>();
        while (true)
        {
            var (line, one) = ("", new byte[1]);
            while (!line.EndsWith("\r\n")) { await stream.ReadExactlyAsync(one); line += (char)one[0]; }
            var chunk = new byte[Convert.ToInt32(line.Trim(), 16) + 2];
            await stream.ReadExactlyAsync(chunk);
            if (chunk.Length == 2) return [.. all];
            all.AddRange(chunk[..^2]);
        }
    }

    (int, string, byte[]) Answer(string method, string target, string body, string sign)
    {
        const string json = "application/json";
        (int, string, byte[]) Say(int status, object? answer = null) => (status, json, answer == null ? [] : JsonSerializer.SerializeToUtf8Bytes(answer));
        var (path, fields) = (target.Split('?')[0], target.Split('?').Skip(1).SelectMany(q => q.Split('&')).Select(p => p.Split('=', 2)).Where(p => p.Length == 2).ToDictionary(p => p[0], p => Uri.UnescapeDataString(p[1])));
        if (path.StartsWith("/cover/") && NoCovers) return (500, "text/plain", []);
        if (path.StartsWith("/cover/")) return (200, "image/png", Picture(Convert.ToInt32(path[7..13], 16)));
        if (path == "/soloist") return (200, "application/octet-stream", Package);
        if (path == "/newer") return (200, "application/octet-stream", Newer);
        if (path == "/latest")
        {
            Asked++;
            return Latest == "" ? Say(403) : Say(200, new { tag_name = "v" + Latest, assets = new[] { "juke-windows.zip", "juke-mac.tar.gz" }.Select(name => new { name, size = Newer.Length, digest = "sha256:" + Digest, browser_download_url = $"http://127.0.0.1:{Port}/newer" }) });
        }
        // The page that says INVALID_CLIENT leads nowhere.
        if (path == "/authorize" && fields["client_id"].StartsWith("bad")) return (200, "text/plain", []);
        if (path == "/authorize") return (302, "text/plain", Encoding.UTF8.GetBytes($"{fields["redirect_uri"]}?code=abc&state={Uri.EscapeDataString(fields["state"])}"));
        if (path == "/api/token")
        {
            if (TokenDown) return Say(500);
            if (body.Contains("grant_type=refresh_token") && (SignInDead || !body.Split('&').Contains("refresh_token=" + refresh))) return Say(400, new { error = "invalid_grant" });
            return Say(200, new { access_token = Pass, token_type = "Bearer", expires_in = 3600, refresh_token = refresh = "refresh" + Random.Shared.Next() });
        }
        lock (Calls) Calls.Add($"{method} {target}");
        if (sign != "Bearer " + Pass) return Say(401, new { error = new { status = 401, message = "no token" } });
        if (Busy > 0) { Busy--; return Say(429, new { error = new { status = 429, message = "API rate limit exceeded" } }); }
        if (Quota) return Say(429, new { error = new { status = 429, message = "Too many requests", reason = "QUOTA_EXCEEDED" } });
        lock (gate) return Api(method, path.Replace("/v1/", ""), fields, body, Say);
    }

    (int, string, byte[]) Api(string method, string path, Dictionary<string, string> f, string body, Func<int, object?, (int, string, byte[])> say)
    {
        object Full(Song s) => new
        {
            uri = s.Uri, id = s.Id, name = s.Title, type = "track", duration_ms = s.Ms, artists = new[] { new { name = s.Artist } },
            album = new { uri = s.AlbumUri, name = s.Album, images = new[] { new { url = CoverUrl(s) + "?big", width = 640, height = 640 }, new { url = CoverUrl(s), width = 300, height = 300 } } }
        };
        int Field(string name, int none) => f.TryGetValue(name, out var v) ? int.Parse(v) : none;
        object Device(string id) => new { id, name = id switch { "juke" => "juke", "phone" => "My phone", _ => "Living room" }, type = id switch { "juke" => "Computer", "phone" => "Smartphone", _ => "Speaker" }, is_active = Active == id, is_restricted = false, volume_percent = Volume };
        var (offset, limit) = (Field("offset", 0), Field("limit", 20));
        switch (method + " " + path)
        {
            case "GET me/playlists": return say(200, new { total = Mixes.Count, items = Mixes.Skip(offset).Take(limit).Select(m => new { uri = m.Uri, id = m.Id, name = m.Name, owner = new { id = m.Owner }, items = new { total = m.Songs.Count } }) });
            case "GET me/tracks": return say(200, new { total = Liked.Count, items = Liked.Skip(offset).Take(limit).Select(s => new { track = Full(s) }) });
            case "GET search":
                static string Plain(string v) => string.Concat(v.Normalize(NormalizationForm.FormD).Where(c => c is < '\u0300' or > '\u036f')).ToLowerInvariant();
                return say(200, new { tracks = new { items = Songs.Where(s => Plain(s.Title + " " + s.Artist).Contains(Plain(f["q"]))).Take(limit).Select(Full) } });
            case "GET me/library/contains": return say(200, new[] { Liked.Any(s => s.Uri == f["uris"]) });
            case "PUT me/library": Liked.Insert(0, All.First(s => s.Uri == f["uris"])); return say(200, null);
            case "DELETE me/library": Liked.RemoveAll(s => s.Uri == f["uris"]); return say(200, null);
            case "GET me/player/devices": return say(200, new { devices = (Paired ? new[] { "juke", "phone", "tv" } : ["phone", "tv"]).Select(Device) });
            case "GET me/player/queue": return say(200, new { currently_playing = (object?)null, queue = Coming.Take(20).Select(Full) });
            case "GET me/player":
                if (Active == null) return say(204, null);
                return say(200, new { device = Device(Active), is_playing = Playing, progress_ms = Position, shuffle_state = Shuffle, repeat_state = Repeat, item = Current == null ? null : Full(Current), context = Context == null ? null : new { uri = Context.Uri, type = "playlist" } });
            case "PUT me/player": var to = JsonDocument.Parse(body).RootElement; GiveTo(to.GetProperty("device_ids")[0].GetString()); return say(204, null);
            case "PUT me/player/play":
                if (body != "") return Begin(JsonDocument.Parse(body).RootElement);
                SetPosition(Position); Playing = true; return say(204, null);
            case "PUT me/player/pause": var at = Position; Playing = false; SetPosition(at); return say(204, null);
            case "POST me/player/next": Skip(1); return say(204, null);
            case "POST me/player/previous": Skip(-1); return say(204, null);
            case "PUT me/player/seek": SetPosition(Field("position_ms", 0)); return say(204, null);
            case "PUT me/player/volume": Volume = Field("volume_percent", 0); return say(204, null);
            case "PUT me/player/shuffle": Shuffle = f["state"] == "true"; return say(204, null);
            case "PUT me/player/repeat": Repeat = f["state"]; return say(204, null);
            case "POST me/player/queue": Hand.Add(All.First(s => s.Uri == f["uri"])); return say(204, null);
        }
        if (path.StartsWith("playlists/") && Mixes.Find(m => m.Id == path.Split('/')[1]) is { } mix)
            return mix.Owner == "spotify" ? say(404, new { error = new { status = 404, message = "Not found" } }) : say(200, new { total = mix.Songs.Count, items = mix.Songs.Skip(offset).Take(limit).Select(s => new { is_local = false, item = Full(s) }) });
        return say(404, new { error = new { status = 404, message = "No such thing: " + path } });

        (int, string, byte[]) Begin(JsonElement what)
        {
            var device = f.GetValueOrDefault("device_id") ?? Active ?? "juke";
            var position = what.TryGetProperty("position_ms", out var p) ? p.GetInt32() : 0;
            if (what.TryGetProperty("context_uri", out var c))
            {
                var context = Mixes.Find(m => m.Uri == c.GetString()) ?? new Mix("album", "", [.. All.Where(s => s.AlbumUri == c.GetString()).DistinctBy(s => s.Uri)]);
                var first = what.TryGetProperty("offset", out var o) ? context.Songs.FindIndex(s => s.Uri == o.GetProperty("uri").GetString()) : 0;
                if (first < 0) return say(400, new { error = new { status = 400, message = "Can't find that item in the context" } });
                Start(context, first, device, true, position);
            }
            else Start(new Mix("list", "", [.. what.GetProperty("uris").EnumerateArray().Select(u => All.First(s => s.Uri == u.GetString()))]), 0, device, true, position);
            return say(204, null);
        }
    }

    // A cover as a PNG: bands of colour with a round window.
    static byte[] Picture(int tone)
    {
        const int size = 300;
        var raw = new byte[size * (size * 3 + 1)];
        for (var y = 0; y < size; y++) for (var x = 0; x < size; x++)
        {
            var k = Math.Sqrt((x - 150) * (x - 150) + (y - 150) * (y - 150)) < 90 ? 1.3 : 0.35 + y / 500.0;
            for (var c = 0; c < 3; c++) raw[y * (size * 3 + 1) + 1 + x * 3 + c] = (byte)Math.Clamp((tone >> 16 - c * 8 & 255) * k + (x + y) % 40 / 4, 0, 255);
        }
        var packed = new MemoryStream();
        using (var zip = new ZLibStream(packed, CompressionLevel.Fastest, true)) zip.Write(raw);
        var png = new MemoryStream();
        png.Write([0x89, 0x50, 0x4e, 0x47, 0x0d, 0x0a, 0x1a, 0x0a]);
        void Chunk(string name, byte[] data)
        {
            byte[] all = [.. Encoding.ASCII.GetBytes(name), .. data];
            png.Write(Big(data.Length)); png.Write(all); png.Write(Big((int)Crc(all)));
        }
        Chunk("IHDR", [.. Big(size), .. Big(size), 8, 2, 0, 0, 0]);
        Chunk("IDAT", packed.ToArray());
        Chunk("IEND", []);
        return png.ToArray();
    }
    public static byte[] Big(int v) => [(byte)(v >> 24), (byte)(v >> 16), (byte)(v >> 8), (byte)v];
    public static uint Crc(byte[] data) { var crc = ~0u; foreach (var b in data) { crc ^= b; for (var i = 0; i < 8; i++) crc = crc >> 1 ^ ((crc & 1) != 0 ? 0xedb88320 : 0); } return ~crc; }
}
