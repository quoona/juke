using System.ComponentModel;
using System.Diagnostics;
using System.Formats.Tar;
using System.IO.Compression;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text.Json;

namespace Juke;

// A newer juke, from the releases on GitHub. GitHub is only asked which one is the latest, nothing about the person goes along.
public static class Update
{
    const string Releases = "https://github.com/quoona/juke/releases/download/";
    static readonly string? Latest = Spotify.Local("JUKE_RELEASES") ?? (Store.Pretend ? null : "https://api.github.com/repos/quoona/juke/releases/latest");
    static readonly string Exe = Environment.ProcessPath ?? "", Folder = Path.GetDirectoryName(Exe) ?? "", Name = Mac.On ? "juke" : "juke.exe";
    static readonly string Fresh = Path.Combine(Folder, "new-" + Name);
    static readonly TimeSpan Quiet = TimeSpan.FromSeconds(20);

    record Release(string Version, string Url, string Hash, long Size);
    class Bad(string words) : Exception(words);

    // Only the single file that the install line put there can take its own place, not one that was just built.
    public static bool Here => Latest != null && Path.GetFileName(Folder) == "app" && Path.GetFileName(Exe) == Name && !File.Exists(Path.Combine(Folder, "juke.dll"));

    public static bool IsNewer(string version) => Version.TryParse(version, out var other) && other > Version.Parse(Store.Version);

    // The number of the latest one, or null when GitHub does not say.
    public static async Task<string?> Ask()
    {
        try { return (await Look()).Version; }
        catch (Exception problem) when (Expected(problem)) { return null; }
    }

    static async Task<Release> Look()
    {
        using var web = Web();
        var news = JsonDocument.Parse(await web.GetStringAsync(Latest)).RootElement;
        var file = news.Get("assets").Items().FirstOrDefault(a => a.Text("name") == (Mac.On ? "juke-mac.tar.gz" : "juke-windows.zip"));
        var (version, url, hash) = (news.Text("tag_name").TrimStart('v'), file.Text("browser_download_url"), file.Text("digest"));
        var ours = url.StartsWith(Releases) || Store.Pretend && new Uri(url).IsLoopback;
        if (!Version.TryParse(version, out _) || !ours || !hash.StartsWith("sha256:")) throw new Bad("GitHub has no file for this computer");
        return new(version, url, hash[7..], file.Long("size"));
    }

    static HttpClient Web() => new() { Timeout = Quiet, DefaultRequestHeaders = { { "User-Agent", "juke" } } };
    static bool Expected(Exception problem) => problem is Bad or HttpRequestException or OperationCanceledException or JsonException or IOException or InvalidDataException or UnauthorizedAccessException or Win32Exception or UriFormatException;

    // Gets the latest one and tries it. What went wrong comes back in words, and then this one is still as it was.
    public static string? Get()
    {
        try
        {
            var found = Look().GetAwaiter().GetResult();
            if (!IsNewer(found.Version)) return "This is the newest juke";
            Console.WriteLine($"Getting juke {found.Version} from GitHub, {found.Size / 1_000_000} MB");
            var package = Download(found.Url).GetAwaiter().GetResult();
            if (!Convert.ToHexString(SHA256.HashData(package)).Equals(found.Hash, StringComparison.OrdinalIgnoreCase)) throw new Bad("The new juke did not arrive whole");
            Unpack(package);
            if (!Works(found.Version)) throw new Bad("The new juke does not run on this computer");
            return null;
        }
        catch (Exception problem) when (Expected(problem))
        {
            Drop(Fresh);
            return problem is Bad ? problem.Message : problem is HttpRequestException or OperationCanceledException ? "GitHub did not answer" : "The new juke could not be saved";
        }
    }

    static async Task<byte[]> Download(string url)
    {
        // A slow line may take its time, one that says nothing at all may not.
        using var patience = new CancellationTokenSource(Quiet);
        using var web = Web();
        using var answer = await web.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, patience.Token);
        answer.EnsureSuccessStatusCode();
        await using var from = await answer.Content.ReadAsStreamAsync(patience.Token);
        var (buffer, all) = (new byte[128 * 1024], new MemoryStream());
        while (await from.ReadAsync(buffer, patience.Token) is > 0 and var got) { patience.CancelAfter(Quiet); all.Write(buffer, 0, got); }
        return all.ToArray();
    }

    static void Unpack(byte[] package)
    {
        Drop(Fresh);
        if (Mac.On)
        {
            using var files = new TarReader(new GZipStream(new MemoryStream(package), CompressionMode.Decompress));
            while (files.GetNextEntry() is { } file)
                if (file.DataStream != null && Path.GetFileName(file.Name) == Name) { file.ExtractToFile(Fresh, true); break; }
        }
        else
        {
            using var files = new ZipArchive(new MemoryStream(package));
            if (files.Entries.FirstOrDefault(e => e.Name == Name) is { } file) file.ExtractToFile(Fresh, true);
        }
        if (!File.Exists(Fresh)) throw new Bad("There is no juke in the new file");
        if (!OperatingSystem.IsWindows()) File.SetUnixFileMode(Fresh, (UnixFileMode)0b111_101_101);
    }

    // It has to start here and say the right number before it gets the place of this one.
    static bool Works(string version)
    {
        using var made = Process.Start(new ProcessStartInfo(Fresh, ["help"]) { CreateNoWindow = true, RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true })!;
        var words = made.StandardOutput.ReadLineAsync();
        if (words.Wait(30_000) && made.WaitForExit(5000)) return words.Result == "juke " + version;
        made.Kill();
        return false;
    }

    // Swaps the two and opens the new one in this window. This one waits until that is closed, otherwise the window would go.
    // A program that runs can get another name, but not be overwritten. Null when the old one had to come back.
    public static int? Open(string[] args, bool play)
    {
        var old = Path.Combine(Folder, $"{Store.Version}-{Environment.ProcessId}.old");
        // Ctrl+C is for the new one.
        using var interrupt = PosixSignalRegistration.Create(PosixSignal.SIGINT, signal => signal.Cancel = true);
        var start = new ProcessStartInfo(Exe, Mac.On ? args : ["here"]);
        start.Environment.Remove("JUKE_PLAY");
        if (play) start.Environment["JUKE_PLAY"] = "1";
        Console.WriteLine("Done. Opening juke.");
        try
        {
            File.Move(Exe, old);
            File.Move(Fresh, Exe);
            using var made = Process.Start(start)!;
            made.WaitForExit();
            return made.ExitCode;
        }
        catch (Exception problem) when (Expected(problem))
        {
            if (File.Exists(old)) File.Move(old, Exe, true);
            return null;
        }
    }

    // What an update left behind. One that still waits for its window stays until the next time.
    public static void Tidy()
    {
        if (!Here) return;
        Drop(Fresh);
        foreach (var old in Directory.GetFiles(Folder, "*.old")) Drop(old);
    }

    static void Drop(string file)
    {
        try { File.Delete(file); } catch (Exception problem) when (problem is IOException or UnauthorizedAccessException) { }
    }
}
