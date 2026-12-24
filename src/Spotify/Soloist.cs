using System.Diagnostics;
using System.Formats.Tar;
using System.IO.Compression;
using System.Net.WebSockets;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;

namespace Juke;

// Silent: it runs, but says nothing.
public enum Health { Missing, Starting, NoKey, Unpaired, Ready, Stopped, Expired, Silent }

// Spotify's own player without a window. juke starts it, talks to it on this computer only, and takes it down when it closes.
public sealed class Soloist(Action<Action> post)
{
    public const string DeviceName = "juke";
    public static readonly string Folder = Path.Combine(Store.Folder, "soloist");
    public static readonly string FileName = Mac.On ? "soloist" : "soloist.exe";
    public static readonly string Exe = Environment.GetEnvironmentVariable("JUKE_SOLOIST") ?? Path.Combine(Store.Home, "soloist", FileName);

    readonly SemaphoreSlim sending = new(1, 1);
    readonly StringBuilder log = new();
    ClientWebSocket? socket;
    Process? process;
    TaskCompletionSource again = new();
    CancellationTokenSource hangUp = new();
    string heard = ""; // The song it spoke of last.

    public Health Health { get; private set; } = Health.Starting;
    public bool Active { get; private set; }
    public bool Buffering { get; private set; }
    public bool Here => Health == Health.Ready && Active;
    public string LastWords { get { lock (log) return log.ToString(); } }

    // All of these run on the drawing thread.
    public Action<Track, int>? OnTrack;
    public Action<bool>? OnPlaying;
    public Action<int>? OnPosition;
    public Action<int>? OnVolume;
    public Action<bool, string>? OnOptions;
    public Action<string, string>? OnContext;
    public Action<Track, int, string, string>? OnResting; // What was played last, wherever that was.
    public Action<List<Queued>, Track?>? OnQueue; // What comes next, and the one before.
    public Action<bool>? OnActive;
    public Action<string>? OnError;

    public Action? OnReady;
    public Action? OnBuffering;

    public int Volume = 40; // To start with.
    public string Loudness = ""; // Empty: as it was.
    public bool Away { get; private set; } // The music plays on another device.
    // While it is held it does not start: someone else needs its folder.
    public bool Held;
    // During setup it keeps trying, later it stays down until someone asks for it.
    public bool KeepTrying;
    public void StartAgain()
    {
        if (Health == Health.Silent) hangUp.Cancel();
        again.TrySetResult();
    }

    public async Task RunAsync()
    {
        while (true)
        {
            again = new();
            var health = Health.Missing;
            if (File.Exists(Exe) && !Held)
            {
                Set(Health.Starting);
                try { health = await LiveOnce(); }
                catch (Exception problem) { Note(problem.Message); health = Health.Stopped; }
            }
            Set(health);
            // Without a key it stops at once, and juke is the one who hears about a new key.
            await (KeepTrying && health != Health.NoKey ? Task.WhenAny(again.Task, Task.Delay(2500)) : again.Task);
        }
    }

    async Task<Health> LiveOnce()
    {
        Directory.CreateDirectory(Folder);
        var portFile = Path.Combine(Folder, "ws.port");
        if (Mac.On) EndLeftover();
        File.Delete(portFile);
        lock (log) log.Clear();
        var start = new ProcessStartInfo(Exe) { CreateNoWindow = true, RedirectStandardError = true, RedirectStandardOutput = true, RedirectStandardInput = true };
        foreach (var arg in new[] { "--device-name", DeviceName, "--ws", "127.0.0.1:0", "--data-dir", Folder, "--cache-dir", Path.Combine(Folder, "cache"), "--cache-size", "500", "--initial-volume", Volume.ToString() }) start.ArgumentList.Add(arg);
        if (Loudness != "") foreach (var arg in new[] { "--volume-normalization", Loudness }) start.ArgumentList.Add(arg);
        using var running = process = Process.Start(start)!;
        EndTogether(running);
        running.StandardInput.Close();
        running.OutputDataReceived += (_, e) => Note(e.Data);
        running.ErrorDataReceived += (_, e) => Note(e.Data);
        running.BeginOutputReadLine();
        running.BeginErrorReadLine();
        hangUp = new();
        // One that answers later than this is welcome all the same.
        _ = Task.Delay(Quiet).ContinueWith(_ => post(() => { if (process == running && Health == Health.Starting) Health = Health.Silent; }));

        var asked = Environment.TickCount64;
        while (!running.HasExited && !File.Exists(portFile) && Environment.TickCount64 - asked < 20_000) await Task.Delay(100);
        if (!running.HasExited)
        {
            var port = 0;
            for (var i = 0; i < 20 && !int.TryParse(await ReadShared(portFile), out port); i++) await Task.Delay(100);
            try { await Listen(port); }
            catch (Exception problem) { Note(problem.Message); }
        }
        socket = null;
        if (!running.HasExited)
        {
            // The line is gone but the player is not, or it never said a word: start over with a fresh one.
            running.Kill();
            await running.WaitForExitAsync();
            return Health.Stopped;
        }
        await running.WaitForExitAsync();
        return running.ExitCode switch { 10 => Health.Expired, _ when LastWords.Contains("api key", StringComparison.OrdinalIgnoreCase) || LastWords.Contains("api-key", StringComparison.OrdinalIgnoreCase) => Health.NoKey, _ => Health.Stopped };
    }

    static async Task<string> ReadShared(string file)
    {
        try { return (await File.ReadAllTextAsync(file)).Trim(); } catch (IOException) { return ""; }
    }

    async Task Listen(int port)
    {
        using var line = new ClientWebSocket();
        await line.ConnectAsync(new Uri($"ws://127.0.0.1:{port}"), hangUp.Token);
        socket = line;
        var buffer = new byte[16 * 1024];
        using var message = new MemoryStream();
        while (line.State == WebSocketState.Open)
        {
            var part = await line.ReceiveAsync(buffer.AsMemory(), hangUp.Token);
            if (part.MessageType == WebSocketMessageType.Close) return;
            message.Write(buffer, 0, part.Count);
            if (!part.EndOfMessage) continue;
            // One message it does not understand is no reason to stop the music.
            try { using var json = JsonDocument.Parse(message.GetBuffer().AsMemory(0, (int)message.Length)); Hear(json.RootElement); }
            catch (Exception problem) when (problem is JsonException or InvalidOperationException or ArgumentException or FormatException) { Note(problem.Message); }
            message.SetLength(0);
        }
    }

    void Hear(JsonElement e)
    {
        switch (e.Text("type"))
        {
            case "auth_state":
                var (signedIn, active) = (e.Flag("logged_in"), e.Flag("is_active"));
                post(() => { Health = signedIn ? Health.Ready : Health.Unpaired; SetActive(active); if (signedIn) OnReady?.Invoke(); });
                if (signedIn) Send("get_queue", ("limit", 30));
                break;
            case "device_changed":
                active = e.Flag("is_active");
                post(() => SetActive(active));
                break;
            case "playback_state":
                var (status, position, volume) = (e.Text("status"), Position(e), e.Number("volume", -1));
                var track = ParseTrack(e.Get("item"));
                var (shuffle, repeat, context, contextName) = (e.Get("options").Flag("shuffle"), e.Get("options").Text("repeat"), e.Get("context").Text("uri"), Name(e.Get("context")));
                var here = e.Flag("is_active");
                post(() =>
                {
                    SetActive(here);
                    Away = !here && status == "playing";
                    if (volume >= 0) OnVolume?.Invoke(volume);
                    if (!here) { if (track != null && status == "paused") OnResting?.Invoke(track, position, context, contextName); return; }
                    Buffering = status == "buffering";
                    if (track != null) OnTrack?.Invoke(track, position);
                    OnContext?.Invoke(context, contextName);
                    if (Buffering) OnBuffering?.Invoke(); else OnPlaying?.Invoke(status == "playing");
                    if (position >= 0) OnPosition?.Invoke(position);
                    OnOptions?.Invoke(shuffle, repeat);
                });
                if (track != null && track.Uri != heard) { heard = track.Uri; Send("get_queue", ("limit", 30)); }
                break;
            case "track_changed" when ParseTrack(e.Get("item")) is Track next:
                post(() => { if (Active) OnTrack?.Invoke(next, 0); });
                heard = next.Uri;
                Send("get_queue", ("limit", 30));
                break;
            case "playback_changed":
                status = e.Text("status");
                post(() => { Buffering = status == "buffering"; if (!Active) return; if (Buffering) OnBuffering?.Invoke(); else OnPlaying?.Invoke(status == "playing"); });
                break;
            case "position_sync":
                position = Position(e);
                post(() => { if (Active) OnPosition?.Invoke(position); });
                break;
            case "volume_changed":
                volume = e.Number("volume", 0);
                post(() => OnVolume?.Invoke(volume));
                break;
            case "options_changed":
                (shuffle, repeat) = (e.Get("options").Flag("shuffle"), e.Get("options").Text("repeat"));
                post(() => { if (Active) OnOptions?.Invoke(shuffle, repeat); });
                break;
            case "context_changed":
                (context, contextName) = (e.Get("context").Text("uri"), Name(e.Get("context")));
                post(() => { if (Active) OnContext?.Invoke(context, contextName); });
                Send("get_queue", ("limit", 30));
                break;
            case "queue_changed":
                var queue = e.Get("upcoming").Items().Select(q => (Track: ParseTrack(q.Get("item")), Source: q.Text("source"))).Where(q => q.Track != null).Select(q => new Queued(q.Track!, q.Source == "queue", q.Source == "autoplay")).ToList();
                // The one played last comes first. Without a name there is nothing to show yet.
                var before = e.Get("previous").Items().Select(q => ParseTrack(q.Get("item"))).FirstOrDefault();
                if (before?.Title == "") before = null;
                post(() => { if (Active) OnQueue?.Invoke(queue, before); });
                break;
            case "error":
                var words = e.Text("message");
                Note(words);
                post(() => OnError?.Invoke(words));
                break;
        }
    }

    void SetActive(bool active)
    {
        if (Active == active) return;
        Active = active;
        OnActive?.Invoke(active);
    }

    static int Position(JsonElement e)
    {
        var p = e.Get("position");
        if (p.ValueKind != JsonValueKind.Object) return -1;
        var since = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() - p.Long("timestamp_ms");
        return (int)(p.Long("position_ms") + (since is > 0 and < 3_600_000 ? since * p.Decimal("speed") : 0));
    }

    static string Name(JsonElement entity) => entity.Get("decorations").Get("identity").Text("name");

    static Track? ParseTrack(JsonElement entity)
    {
        var uri = entity.Text("uri");
        if (uri == "") return null;
        var d = entity.Get("decorations");
        var album = d.Get("parent").Get("entity");
        var covers = d.Get("visual_identity").Get("cover").Items().ToLookup(c => c.Text("size"), c => c.Text("url"));
        var cover = new[] { "large", "xlarge", "default", "small" }.SelectMany(size => covers[size]).FirstOrDefault(url => !string.IsNullOrEmpty(url)) ?? "";
        return new Track(uri, Name(entity).Tidy(), string.Join(", ", d.Get("creators").Items().Select(c => Name(c.Get("entity")))).Tidy(), Name(album).Tidy(), album.Text("uri"), d.Get("playback").Number("duration_ms", 0), cover);
    }

    public bool Send(string command, params (string Name, object Value)[] fields)
    {
        if (socket is not { State: WebSocketState.Open } line) return false;
        var message = new Dictionary<string, object> { ["type"] = "command", ["command"] = command };
        foreach (var (name, value) in fields) message[name] = value;
        _ = Go(line, JsonSerializer.SerializeToUtf8Bytes(message));
        return true;

        async Task Go(ClientWebSocket line, byte[] words)
        {
            await sending.WaitAsync();
            try { await line.SendAsync(words, WebSocketMessageType.Text, true, CancellationToken.None); }
            catch (Exception problem) when (problem is WebSocketException or ObjectDisposedException or InvalidOperationException) { Note(problem.Message); }
            finally { sending.Release(); }
        }
    }

    // How much of a download is here, in percent, null when there is none.
    public int? Fetching { get; private set; }
    static readonly TimeSpan Quiet = TimeSpan.FromSeconds(20);

    // Straight from Spotify: it may not be passed on by anyone else.
    static readonly string Source = Spotify.Local("JUKE_SOLOIST_FROM") ?? "https://soloist-builds.spotifycdn.com/soloist_release_" + (Mac.On ? "osx_arm64.tar.gz" : "windows_x86_64.zip");

    public async Task<bool> Fetch()
    {
        if (Fetching != null) return false;
        (Fetching, Held) = (0, true);
        var fresh = Path.Combine(Path.GetDirectoryName(Exe)!, "new");
        try
        {
            if (Directory.Exists(fresh)) Directory.Delete(fresh, true);
            Directory.CreateDirectory(fresh);
            var package = Path.Combine(fresh, "package");
            // A slow line may take its time, one that says nothing at all may not.
            using var patience = new CancellationTokenSource(Quiet);
            using (var web = new HttpClient())
            using (var answer = await web.GetAsync(Source, HttpCompletionOption.ResponseHeadersRead, patience.Token))
            {
                answer.EnsureSuccessStatusCode();
                await using var from = await answer.Content.ReadAsStreamAsync();
                await using var to = File.Create(package);
                var (buffer, done, whole) = (new byte[128 * 1024], 0L, answer.Content.Headers.ContentLength ?? 11_000_000);
                while (await from.ReadAsync(buffer, patience.Token) is > 0 and var got)
                {
                    patience.CancelAfter(Quiet);
                    await to.WriteAsync(buffer.AsMemory(0, got));
                    done += got;
                    Fetching = (int)Math.Min(99, done * 100 / whole);
                }
            }
            var unpacked = Path.Combine(fresh, "files");
            Directory.CreateDirectory(unpacked);
            if (Mac.On)
            {
                await using var zip = new GZipStream(File.OpenRead(package), CompressionMode.Decompress);
                await TarFile.ExtractToDirectoryAsync(zip, unpacked, true);
            }
            else await Task.Run(() => ZipFile.ExtractToDirectory(package, unpacked));
            var player = Directory.GetFiles(unpacked, FileName, SearchOption.AllDirectories).FirstOrDefault() ?? throw new InvalidDataException("there is no player in it.");
            // The player itself goes last: once it is there, it is started.
            foreach (var file in Directory.GetFiles(Path.GetDirectoryName(player)!).OrderBy(f => f == player)) File.Move(file, Path.Combine(Path.GetDirectoryName(Exe)!, Path.GetFileName(file)), true);
            return true;
        }
        catch (OperationCanceledException) { throw new TimeoutException("nothing came for a while. Is the internet on?"); }
        finally
        {
            try { Directory.Delete(fresh, true); } catch (Exception problem) when (problem is IOException or UnauthorizedAccessException) { }
            (Fetching, Held) = (null, false);
            StartAgain();
        }
    }

    public void Close()
    {
        try { process?.Kill(); } catch (Exception problem) when (problem is InvalidOperationException or System.ComponentModel.Win32Exception) { }
    }

    void Set(Health health) => post(() => { Health = health; if (health != Health.Ready) { Buffering = false; SetActive(false); } });

    void Note(string? words)
    {
        if (string.IsNullOrWhiteSpace(words)) return;
        lock (log)
        {
            if (log.Length > 8000) log.Remove(0, 4000);
            log.AppendLine(words);
        }
    }

    // macOS does not end the player with juke when juke is killed. The next start does.
    static void EndLeftover()
    {
        try
        {
            using var old = Process.GetProcessById(int.Parse(File.ReadAllText(Path.Combine(Folder, "soloist.pid"))));
            if (old.ProcessName != "soloist") return;
            old.Kill();
            old.WaitForExit(2000);
        }
        catch (Exception problem) when (problem is IOException or FormatException or ArgumentException or InvalidOperationException or System.ComponentModel.Win32Exception) { }
    }

    // A job object: whatever happens to juke, Windows ends the player with it.
    static nint job;
    static void EndTogether(Process child)
    {
        if (Mac.On) return;
        if (job == 0)
        {
            job = CreateJobObjectW(0, null);
            var limits = new JobLimits { Flags = 0x2000 };
            SetInformationJobObject(job, 9, ref limits, Marshal.SizeOf<JobLimits>());
        }
        AssignProcessToJobObject(job, child.Handle);
    }

    // JOBOBJECT_EXTENDED_LIMIT_INFORMATION, only the flags are used.
    [StructLayout(LayoutKind.Explicit, Size = 144)]
    struct JobLimits { [FieldOffset(16)] public uint Flags; }
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern nint CreateJobObjectW(nint security, string? name);
    [DllImport("kernel32.dll")] static extern bool SetInformationJobObject(nint job, int kind, ref JobLimits limits, int size);
    [DllImport("kernel32.dll")] static extern bool AssignProcessToJobObject(nint job, nint process);
}

public static class Json
{
    public static JsonElement Get(this JsonElement e, string name) => e.ValueKind == JsonValueKind.Object && e.TryGetProperty(name, out var value) ? value : default;
    public static string Text(this JsonElement e, string name) => e.Get(name) is { ValueKind: JsonValueKind.String } value ? value.GetString()! : "";
    public static bool Flag(this JsonElement e, string name) => e.Get(name).ValueKind == JsonValueKind.True;
    public static long Long(this JsonElement e, string name) => e.Get(name) is { ValueKind: JsonValueKind.Number } value ? (long)value.GetDouble() : 0;
    public static double Decimal(this JsonElement e, string name) => e.Get(name) is { ValueKind: JsonValueKind.Number } value ? value.GetDouble() : 0;
    public static int Number(this JsonElement e, string name, int none) => e.Get(name) is { ValueKind: JsonValueKind.Number } value ? (int)value.GetDouble() : none;
    public static IEnumerable<JsonElement> Items(this JsonElement e) => e.ValueKind == JsonValueKind.Array ? e.EnumerateArray() : [];
    // One code point per letter, and nothing that could move the cursor.
    public static string Tidy(this string text) => new([.. text.Normalize().Where(c => !char.IsControl(c))]);
}
