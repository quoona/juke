using System.Diagnostics;
using System.Globalization;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;

namespace Juke;

public class Settings
{
    public string ClientId { get; set; } = "";
    public string Look { get; set; } = "";
    public bool Crew { get; set; } = true;
    public bool PlayerReady { get; set; }
    public bool Offered { get; set; } // The page about an app of your own was shown.
    public Track? LastTrack { get; set; }
    public string LastContext { get; set; } = "";
    public string LastContextName { get; set; } = "";
    public int LastPosition { get; set; }
    public int Volume { get; set; } = 40; // On this computer.
    public DateTime AgeSaid { get; set; } // When juke last said that it is old.
    public string Favourite { get; set; } = ""; // One of the crew, or empty for another one each time.
    public bool Calm { get; set; }
    public bool MediaKeys { get; set; } = true;
    public bool PlayAtStart { get; set; }
    public string Loudness { get; set; } = ""; // Empty: never chosen here.
    public int Coffee { get; set; } // Minutes of music before a break, 0 for none.
    public bool Updates { get; set; } = true; // Whether juke looks for a newer one by itself.
    public DateTime Asked { get; set; } // When GitHub last said which one is the latest,
    public string Latest { get; set; } = ""; // and which that was.
    public string Ran { get; set; } = ""; // The one that was open last time.
}

public static class Store
{
    public static readonly string Computer = Mac.On ? "Mac" : "PC";
    // On a Mac the program can lie anywhere, what it keeps has a fixed place.
    public static readonly string Home = Mac.On ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Library", "Application Support", "juke") : Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, ".."));
    public static readonly string Folder = Environment.GetEnvironmentVariable("JUKE_DATA") ?? Path.Combine(Home, "data");
    // Set by the checks in tests/e2e: a pretend Spotify on this computer, and a program that gets the pages instead of the browser.
    public static readonly bool Pretend = Environment.GetEnvironmentVariable("JUKE_API") != null;
    static readonly string? Opener = Environment.GetEnvironmentVariable("JUKE_OPEN");
    // Spotify's own app on this computer, from its site or from the Store. Whether it can pick juke on the same Mac nobody has tried yet.
    public static readonly bool HasSpotify = Pretend ? Environment.GetEnvironmentVariable("JUKE_SPOTIFY") != null
        : !Mac.On && (File.Exists(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Spotify", "Spotify.exe")) || File.Exists(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Microsoft", "WindowsApps", "Spotify.exe")));
    public static readonly string Version = typeof(Store).Assembly.GetName().Version!.ToString(3);
    // The day it was built, written into it by Juke.csproj.
    public static readonly DateTime Built = DateTime.ParseExact((Pretend ? Environment.GetEnvironmentVariable("JUKE_BUILT") : null)
        ?? typeof(Store).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>().First(a => a.Key == "Built").Value!, "yyyy-MM-dd", CultureInfo.InvariantCulture);
    public static int Age => (DateTime.UtcNow - Built).Days;
    // For the checks it is noon, or the hour they ask for.
    public static int Hour => !Pretend ? DateTime.Now.Hour : int.TryParse(Environment.GetEnvironmentVariable("JUKE_HOUR"), out var hour) ? hour : 12;

    public static void Show(string page)
    {
        if (Opener != null) Run(Opener, ["open", page]);
        else if (Mac.On) Run("/usr/bin/open", [page]);
        else try { Process.Start(new ProcessStartInfo(page) { UseShellExecute = true })?.Dispose(); } catch (System.ComponentModel.Win32Exception) { }
    }

    // To the clipboard.
    public static void Copy(string words)
    {
        if (Opener != null) Run(Opener, ["copy", words]); else Run(Mac.On ? "/usr/bin/pbcopy" : "clip.exe", [], words);
    }

    // With its own input and output, otherwise .NET puts the terminal of a Mac back to normal for it.
    static void Run(string program, string[] args, string input = "")
    {
        var start = new ProcessStartInfo(program, args) { CreateNoWindow = true, RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true };
        try { using var made = Process.Start(start)!; made.StandardInput.Write(input); made.StandardInput.Close(); }
        catch (Exception problem) when (problem is System.ComponentModel.Win32Exception or IOException) { }
    }

    static string SettingsFile => Path.Combine(Folder, "settings.json");
    static string TokenFile => Path.Combine(Folder, "signin.bin");
    static readonly JsonSerializerOptions Pretty = new() { WriteIndented = true };

    public static Settings Load()
    {
        try { return JsonSerializer.Deserialize<Settings>(File.ReadAllText(SettingsFile)) ?? new(); }
        catch (Exception problem) when (problem is IOException or JsonException) { return new(); }
    }

    public static void Save(Settings settings) => Write(SettingsFile, Encoding.UTF8.GetBytes(JsonSerializer.Serialize(settings, Pretty)));

    // The sign-in is locked to this Windows account, a copy of the file is useless elsewhere. On a Mac only this account can read it.
    public static string? LoadToken()
    {
        try { return Encoding.UTF8.GetString(Crypt(File.ReadAllBytes(TokenFile), false)); }
        catch (Exception problem) when (problem is IOException or InvalidOperationException) { return null; }
    }

    public static void SaveToken(string token) => Write(TokenFile, Crypt(Encoding.UTF8.GetBytes(token), true));
    public static void ForgetToken() { if (File.Exists(TokenFile)) File.Delete(TokenFile); }

    // Written next to the old file and then swapped, so a crash never leaves half a file.
    static void Write(string file, byte[] content)
    {
        Directory.CreateDirectory(Folder);
        if (OperatingSystem.IsWindows()) File.WriteAllBytes(file + ".new", content);
        else
        {
            File.Delete(file + ".new");
            using var fresh = new FileStream(file + ".new", new FileStreamOptions { Mode = FileMode.CreateNew, Access = FileAccess.Write, UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite });
            fresh.Write(content);
        }
        // Virus scanners like to hold a fresh file for a moment.
        for (var attempt = 0; ; attempt++)
            try { File.Move(file + ".new", file, true); return; }
            catch (Exception problem) when (attempt < 5 && (problem is IOException or UnauthorizedAccessException)) { Thread.Sleep(40); }
    }

    static byte[] Crypt(byte[] content, bool protect)
    {
        if (Mac.On) return content;
        var pin = GCHandle.Alloc(content, GCHandleType.Pinned);
        try
        {
            var from = new Blob { Length = content.Length, Data = pin.AddrOfPinnedObject() };
            var done = protect ? CryptProtectData(ref from, null, 0, 0, 0, 1, out var to) : CryptUnprotectData(ref from, 0, 0, 0, 0, 1, out to);
            if (!done) throw new InvalidOperationException("Windows could not lock or unlock the sign-in.");
            var result = new byte[to.Length];
            Marshal.Copy(to.Data, result, 0, to.Length);
            LocalFree(to.Data);
            return result;
        }
        finally { pin.Free(); }
    }

    struct Blob { public int Length; public nint Data; }
    [DllImport("crypt32.dll", CharSet = CharSet.Unicode)] static extern bool CryptProtectData(ref Blob from, string? name, nint entropy, nint reserved, nint prompt, int flags, out Blob to);
    [DllImport("crypt32.dll", CharSet = CharSet.Unicode)] static extern bool CryptUnprotectData(ref Blob from, nint name, nint entropy, nint reserved, nint prompt, int flags, out Blob to);
    [DllImport("kernel32.dll")] static extern nint LocalFree(nint memory);
}
