using System.Diagnostics;
using Juke;

switch (args.FirstOrDefault())
{
    case null: return Mac.On ? Here((124, 36, false)) : Start("124,36", 124, 36);
    case "mini": return Mac.On ? Here((52, 9, true)) : Start("52,9", 0, 0);
    case "here": return Here();
    case "signout":
        using (var only = TakeTurn())
        {
            if (only == null) return Busy();
            Forget();
        }
        Console.WriteLine("Signed out. The Spotify sign-in, the Soloist key and its pairing are gone from this computer.\nTo take back the permission too: https://www.spotify.com/account/apps");
        return 0;
    default:
        Console.WriteLine($"juke {Store.Version}\n");
        Console.WriteLine(Mac.On ? """
            juke            open in this terminal, made large enough
            juke here       the same, without changing its size
            juke mini       small, for a corner of the screen
            juke signout    forget the Spotify account
            """ : """
            juke            open the window
            juke here       run in this terminal
            juke mini       a small window, for a corner of the screen
            juke signout    forget the Spotify account
            """);
        return args[0] is "help" or "--help" ? 0 : 1;
}

// In this terminal if there is room, otherwise in a window of its own.
int Start(string size, int width, int height)
{
    using (var only = TakeTurn()) if (only == null) return Busy();
    if (width > 0 && Console.WindowWidth >= width && Console.WindowHeight >= height) return Here();
    var start = new ProcessStartInfo("wt.exe") { UseShellExecute = true };
    foreach (var arg in new[] { "-w", "new", "--size", size, "new-tab", "--title", "juke", Environment.ProcessPath!, "here" }) start.ArgumentList.Add(arg);
    try { Process.Start(start)?.Dispose(); return 0; }
    catch (System.ComponentModel.Win32Exception) { return Here(); }
}

int Here((int, int, bool)? wish = null)
{
    var only = TakeTurn();
    if (only == null) return Busy();
    Update.Tidy();
    var (told, play) = ("", Environment.GetEnvironmentVariable("JUKE_PLAY") != null);
    while (true)
    {
        var app = new App { Wish = wish, Told = told, PlayOn = play };
        // Signed out from the settings it is as new, and starts over.
        if (app.Run()) { Forget(); (told, play) = ("", false); continue; }
        if (!app.Renew) { only.Dispose(); return 0; }
        // Whatever goes wrong here, this juke opens again and says what it was.
        (told, play) = (Update.Get() ?? "", app.PlayOn);
        if (told != "") continue;
        only.Dispose();
        if (Update.Open(args, play) is { } code) return code;
        told = "The new juke did not open, this is the old one";
        if ((only = TakeTurn()) == null) return Busy();
    }
}

static void Forget()
{
    Store.ForgetToken();
    var settings = Store.Load();
    (settings.ClientId, settings.PlayerReady, settings.Offered) = ("", false, false);
    (settings.LastTrack, settings.LastContext, settings.LastContextName, settings.LastPosition) = (null, "", "", 0);
    Store.Save(settings);
    // The player that was just closed may hold its files for a moment.
    for (var attempt = 0; Directory.Exists(Soloist.Folder); attempt++)
        try { Directory.Delete(Soloist.Folder, true); }
        catch (Exception problem) when (attempt < 40 && problem is IOException or UnauthorizedAccessException) { Thread.Sleep(50); }
}

static int Busy() { Console.WriteLine("juke is already open."); return 1; }

// Two of them would fight over one player.
static FileStream? TakeTurn()
{
    Directory.CreateDirectory(Store.Folder);
    try { return new FileStream(Path.Combine(Store.Folder, "open.lock"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None, 1, FileOptions.DeleteOnClose); }
    catch (IOException) { return null; }
}
