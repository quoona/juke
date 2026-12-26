using System.Diagnostics;
using System.Net.Http;
using JukeCheck;

// This program is also the pretend soloist.exe and the pretend browser.
if (args.Contains("setup-api-key"))
{
    Console.Write("Paste your API key and press Enter.\nInput is hidden. No characters will appear as you type or paste.\nAPI key: ");
    var key = Console.ReadLine();
    if (string.IsNullOrWhiteSpace(key)) return 1;
    Directory.CreateDirectory(args[^1]);
    File.WriteAllText(Path.Combine(args[^1], "key"), "saved");
    return 0;
}
if (args.Contains("--ws"))
{
    var data = args[Array.IndexOf(args, "--data-dir") + 1];
    if (!File.Exists(Path.Combine(data, "key"))) { Console.Error.WriteLine("error: no API key found, run setup-api-key first"); return 1; }
    if (File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "jukecheck.age")) == "old") { Console.Error.WriteLine("error: this version has expired"); return 10; }
    if (File.Exists(Path.Combine(data, "ill"))) { Console.Error.WriteLine("error: no sound device"); return 3; }
    File.WriteAllText(Path.Combine(data, "volume"), args[Array.IndexOf(args, "--initial-volume") + 1]);
    File.WriteAllText(Path.Combine(data, "loudness"), args.SkipWhile(a => a != "--volume-normalization").Skip(1).FirstOrDefault() ?? "as it was");
    File.WriteAllText(Path.Combine(data, "soloist.pid"), Environment.ProcessId.ToString());
    File.WriteAllText(Path.Combine(data, "ws.port"), Environment.GetEnvironmentVariable("JUKECHECK_PORT"));
    Thread.Sleep(Timeout.Infinite);
}
if (args is ["open" or "copy", var page])
{
    if (args[0] == "copy") page = "copy " + page;
    // Someone else knocks first, without knowing the state.
    if (page.Contains("/authorize?")) Keep($"stranger: {(int)new HttpClient().GetAsync("http://127.0.0.1:8888/callback?code=abc&state=guess").Result.StatusCode}\n");
    if (page.StartsWith("http://127.0.0.1")) new HttpClient().GetStringAsync(page).Wait();
    Keep(page + "\n");
    return 0;

    // Two of these can write at the same moment.
    static void Keep(string line)
    {
        for (var attempt = 0; ; attempt++)
            try { File.AppendAllText(Path.Combine(Environment.GetEnvironmentVariable("JUKE_DATA")!, "opened.txt"), line); return; }
            catch (IOException) when (attempt < 200) { Thread.Sleep(10); }
    }
}
Console.OutputEncoding = System.Text.Encoding.UTF8;
return new Checks(args).Run();

class Checks(string[] args)
{
    readonly World world = new();
    readonly string folder = Path.Combine(Path.GetTempPath(), "jukecheck-" + Environment.ProcessId);
    readonly string pictures = args.SkipWhile(a => a != "--pictures").Skip(1).FirstOrDefault() ?? "";
    static readonly string Root = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..")), Name = OperatingSystem.IsWindows() ? "juke.exe" : "juke";
    string app = Path.Combine(Root, "app", Name);
    string version = File.ReadAllText(Path.Combine(Root, "src", "Juke.csproj")).Split("<Version>")[1].Split('<')[0];
    static readonly bool Windows = OperatingSystem.IsWindows();
    static readonly string Player = Windows ? "soloist.exe" : "soloist";
    Terminal term = null!;
    int failed, passed;

    void Ok(bool good, string what)
    {
        if (good) { passed++; return; }
        failed++;
        Console.WriteLine($"FAIL {what}\n   {world.Active} {world.Current?.Title} playing={world.Playing} at {world.Position}\n{term.All}\n");
    }

    bool Until(Func<bool> done, int ms = 3000)
    {
        for (var clock = Stopwatch.StartNew(); clock.ElapsedMilliseconds < ms; Thread.Sleep(20)) if (done()) return true;
        return done();
    }
    void See(string words, int ms = 3000) => Ok(Until(() => term.Has(words), ms), $"should show '{words}'");
    // Spotify's mark is there, whole.
    void Marked(int x, int y, string when) => Ok(Until(() => term.ArtShown(x, y, 3, 2) == 1), "Spotify's mark " + when);
    void Never(string words, string when) => Ok(!term.Has(words), $"should not show '{words}' {when}");
    void Shot(string name) { if (pictures != "") { Thread.Sleep(150); term.Dump(Path.Combine(pictures, name + ".json")); } }
    void Key(string keys, int after = 60) { term.Type(keys); Thread.Sleep(after); }
    // The cursor position is asked for by some keys only, plain letters go one by one.
    void Type(string words) { foreach (var rune in words.EnumerateRunes()) Key(rune.ToString(), 15); }
    void Click(int x, int y, int times = 1) { for (var i = 0; i < times; i++) Key($"\x1b[<0;{x + 1};{y + 1}M\x1b[<0;{x + 1};{y + 1}m", 40); }
    const string Up = "\x1b[A", Down = "\x1b[B", RightKey = "\x1b[C", LeftKey = "\x1b[D", Enter = "\r", Esc = "\x1b";

    void Open(int w = 124, int h = 36, string answer = Terminal.Pictures) => term = new Terminal(app, "here", w, h, answer);

    void PutSoloist()
    {
        Directory.CreateDirectory(Path.Combine(folder, "soloist"));
        foreach (var file in Directory.GetFiles(AppContext.BaseDirectory, "jukecheck*")) File.Copy(file, Path.Combine(folder, "soloist", file == Environment.ProcessPath ? Player : Path.GetFileName(file)), true);
        File.WriteAllText(Path.Combine(folder, "soloist", "jukecheck.age"), "new");
    }

    // On a Mac the player outlives a juke that was killed, until the next start.
    void EndPlayer()
    {
        try { Process.GetProcessById(int.Parse(File.ReadAllText(Path.Combine(folder, "data", "soloist", "soloist.pid")))).Kill(); }
        catch (Exception problem) when (problem is IOException or ArgumentException or FormatException or InvalidOperationException or System.ComponentModel.Win32Exception) { }
    }

    int PlayerId => int.Parse(File.ReadAllText(Path.Combine(folder, "data", "soloist", "soloist.pid")));
    static bool Ended(int pid) { try { return Process.GetProcessById(pid).HasExited; } catch (ArgumentException) { return true; } }
    void DropPlayer() { Process.GetProcessById(PlayerId).Kill(); world.DropLines(); world.GiveTo(null); See("PLAYER STOPPED"); }

    // What the pretend browser and the clipboard were given.
    static bool Opened(string words) { try { return File.ReadAllText(Path.Combine(Environment.GetEnvironmentVariable("JUKE_DATA")!, "opened.txt")).Contains(words); } catch (IOException) { return false; } }

    // The pretend Soloist as Spotify packs the real one, and gone from its folder.
    void Pack()
    {
        PutSoloist();
        var (from, to) = (Path.Combine(folder, "soloist"), Path.Combine(folder, "package"));
        if (Windows) System.IO.Compression.ZipFile.CreateFromDirectory(from, to);
        else { using var zip = new System.IO.Compression.GZipStream(File.Create(to), System.IO.Compression.CompressionLevel.Fastest); System.Formats.Tar.TarFile.CreateFromDirectory(from, zip, false); }
        Directory.Delete(from, true);
        world.Package = File.ReadAllBytes(to);
    }

    public int Run()
    {
        Directory.CreateDirectory(folder);
        foreach (var (name, value) in new[] { ("JUKE_DATA", Path.Combine(folder, "data")), ("JUKE_SOLOIST", Path.Combine(folder, "soloist", Player)), ("JUKE_API", $"http://127.0.0.1:{world.Port}/v1/"), ("JUKE_ACCOUNTS", $"http://127.0.0.1:{world.Port}/"),
            ("JUKE_OPEN", Environment.ProcessPath!), ("JUKE_SOLOIST_FROM", $"http://127.0.0.1:{world.Port}/soloist"), ("JUKECHECK_PORT", world.Port.ToString()) }) Environment.SetEnvironmentVariable(name, value);
        try
        {
            var part = args.FirstOrDefault() ?? "";
            world.NetDown = part == "rough";
            if (part == "soloist") { RealSoloist(); return failed; }
            if (part == "mine") { Mine(); return failed; }
            // A line-up of its own, and nobody waits five minutes until they sleep.
            if (part == "crew" && Environment.GetEnvironmentVariable("JUKE_SEATS") == null) Environment.SetEnvironmentVariable("JUKE_SEATS", "3");
            if (part is "coffee" or "rounds") Environment.SetEnvironmentVariable("JUKE_MINUTE", part == "coffee" ? "600" : "400");
            if (part == "hours") Environment.SetEnvironmentVariable("JUKE_HOUR", "2");
            if (part == "update") PutOldOne();
            if (part == "setup") Setup(); else Ready();
            switch (part)
            {
                case "playing": Playing(); break;
                case "finding": Finding(); break;
                case "elsewhere": Elsewhere(); break;
                case "troubles": Troubles(); break;
                case "stage" or "sunrise" or "nightdrive": Look(part); break;
                case "immersive": Immersive(); break;
                case "plain": Plain(); break;
                case "crew": Crew(); break;
                case "hours": Hours(); break;
                case "settings": Menu(); break;
                case "choices": Choices(); break;
                case "coffee": Coffee(); break;
                case "rounds": Rounds(); break;
                case "restart": Restart(); break;
                case "update": Renew(); break;
                case "first": First(); break;
                case "rough": Rough(); break;
                case "cost": Cost(); break;
                case "asleep": Asleep(); break;
            }
        }
        catch (Exception problem) { failed++; Console.WriteLine(problem); }
        finally
        {
            term.Dispose();
            if (!Windows) EndPlayer();
            Thread.Sleep(300);
            try { Directory.Delete(folder, true); } catch (Exception problem) when (problem is IOException or UnauthorizedAccessException) { Console.WriteLine("left behind: " + folder); }
        }
        Console.WriteLine($"{args.FirstOrDefault()}: {passed} passed, {failed} failed, {world.Calls.Count} Web API calls");
        return failed == 0 ? 0 : 1;
    }

    void WriteSettings(string look) => File.WriteAllText(Path.Combine(folder, "data", "settings.json"), $$"""{"ClientId":"0123456789abcdef0123456789abcdef","Look":"{{look}}","PlayerReady":true,"Ran":"{{version}}"}""");

    // Set up before, the window open and the first song playing.
    void Ready()
    {
        var data = Path.Combine(folder, "data");
        PutSoloist();
        Directory.CreateDirectory(Path.Combine(data, "soloist"));
        File.WriteAllText(Path.Combine(data, "soloist", "key"), "saved");
        if (args[0] == "first") File.WriteAllText(Path.Combine(data, "settings.json"), """{"PlayerReady":true}""");
        else
        {
            WriteSettings(args[0] is "sunrise" or "nightdrive" ? args[0] : "pandan");
            File.WriteAllBytes(Path.Combine(data, "signin.bin"), Terminal.Lock("refresh"));
        }
        Open(answer: args[0] == "plain" ? Terminal.NoPictures : Terminal.Pictures);
        if (args[0] == "first") return;
        Ok(Until(() => term.Titles.Any(t => t.Contains("Nothing playing yet")), 10000), "the window opens");
        Thread.Sleep(500);
        if (args[0] != "rough") Key(LeftKey); // To up next.
    }

    // A terminal that takes no pictures: juke says so, and where the cover is. It draws nothing in its place.
    void Plain()
    {
        const string note = "[O] see the cover";
        world.Start(world.Mixes[0], 4, "juke", true, 30_000); See(world.Songs[4].Title); See(note); See("shows no covers"); Shot("plain-stage");
        See("Spotify"); Ok(term.Images == 0, "no picture is sent");
        Ok(term.Lower == (Environment.GetEnvironmentVariable("TERM_PROGRAM") == "Apple_Terminal"), "the lower half block is only for the Terminal of macOS");
        Key("o"); Ok(Until(() => Opened("https://open.spotify.com/track/" + world.Songs[4].Id)), "O opens the song, with its cover");
        Key("?", 200); See("All keys"); See(Windows ? "Covers show in Windows Terminal 1.22 or newer" : "Covers show in iTerm2, Ghostty, Kitty and WezTerm"); Shot("plain-help"); Key("?", 200);
        foreach (var look in new[] { "sunrise", "nightdrive", "stage" })
        {
            Key("t", 900); See(note); See("Spotify"); if (look != "stage") Shot("plain-" + look);
            foreach (var (w, h) in new[] { (96, 30), (110, 30), (150, 45), (124, 36) }) { term.Resize(w, h); Thread.Sleep(500); See("[O] "); See("cover"); if (w != 124) Shot($"plain-{look}-{w}"); }
            Key("m", 700); See("cover"); Shot($"plain-{look}-alone"); Key("m", 700);
        }
        Key("f", 700); See("[O] cover"); See("Spotify"); Shot("plain-immersive"); Key("f", 300);
        Ok(term.Images == 0, "still no picture");
        if (!Windows) return; // There juke goes by the name of the terminal and asks nothing.
        Key("q"); Ok(Until(() => term.App.HasExited), "Q closes it"); term.Dispose(); Open(answer: ""); See(note, 12_000); Ok(term.Images == 0, "one that says nothing gets no pictures");
        Key("q"); Ok(Until(() => term.App.HasExited), "and closes"); term.Dispose(); File.Delete(Path.Combine(folder, "data", "settings.json"));
        Open(answer: "\r" + Terminal.NoPictures); Ok(Until(() => term.All.Length > 500 && !term.Has("Two small things"), 6000), "a key typed before the answer counts"); Shot("plain-early");
    }

    void Setup()
    {
        world.Paired = false;
        Environment.SetEnvironmentVariable("JUKE_SPOTIFY", "1");
        Open();
        const string asks = "API key:";
        See("Two small things", 5000); See("Have ready"); See("Spotify on this computer, where you are signed in"); Shot("setup0"); Key("t", 200); Ok(Until(() => Opened("/TERMS.md")), "T opens the terms"); See("Have ready"); term.Resize(80, 24); See("when you want them"); term.Resize(124, 36); See("Have ready");
        if (term.App.HasExited) throw new InvalidOperationException("It does not start.");
        // The player comes by itself. This time it gets stuck on the way.
        world.Stuck = true; Key(Enter); See("Get a key for the player");
        See("still on its way, 37 %"); See("nothing came for a while", 25_000); See("The player did not come"); world.Stuck = false;
        Key(Enter, 300); See("The download did not work"); See("Press Enter to try again");
        Pack(); Key(Enter); See("Press Enter to open the key page", 15000); See("✓ Player is here"); Shot("setup2");
        Ok(!Directory.Exists(Path.Combine(folder, "soloist", "new")), "nothing of the download stays behind");
        Key(Enter, 300);
        Ok(Until(() => term.Console.Contains(asks), 5000), "asks for the key"); Ok(Until(() => Opened("https://developer.spotify.com/dashboard/soloist\n")), "opens the page for keys");
        See("Paste the key down here"); See("Ctrl+C goes back"); See("juke never sees it"); Shot("setup2-key");
        Key(Enter); See("No key was saved", 5000);
        var ill = Path.Combine(folder, "data", "soloist", "ill"); Directory.CreateDirectory(Path.GetDirectoryName(ill)!); File.WriteAllText(ill, "");
        Key(Enter, 300); Ok(Until(() => term.Console.Split(asks).Length > 2, 5000), "asks for the key again");
        Type("secret"); Key(Enter); See("The player stopped: error: no sound device", 8000); Shot("setup2-stopped");
        // It tries again by itself after 2.5 s, Enter is faster.
        File.Delete(ill); Ok(Until(() => term.Has("The player stopped"), 5000), "still down"); Key(Enter);
        See("Spotify is on this computer", 8000); See("Waiting for you to click juke", 5000); See("✓ The key");
        // With Spotify on this computer no phone is needed.
        Never("On your phone", "with Spotify here"); Shot("setup3"); Ok(!Opened("spotify:\n"), "Spotify opens only when asked");
        Key(Enter, 200); Ok(Until(() => Opened("spotify:\n")), "Enter opens Spotify"); See("Waiting for you to click juke");
        Key("h", 200); See("It has to be the app"); See("Click this icon, bottom right"); Shot("setup3-help"); Key("h", 200); Never("It has to be the app", "after H again");
        // The other way, and back. The steps stay under the help.
        Key("p", 200); See("On your phone, open Spotify"); See("Waiting for you to tap juke"); See("P use this computer"); Never("Press Enter, Spotify opens", "on the page of the phone"); Shot("setup3-phone");
        Key("h", 200); See("Guest Wi-Fi"); See("Tap this icon, at the bottom"); Shot("setup3-phone-help");
        foreach (var (w, h) in new[] { (80, 22), (90, 24), (100, 40) }) { term.Resize(w, h); See("Guest Wi-Fi"); See("Waiting for you to tap juke"); See("H close this"); Shot($"setup3-phone-{w}"); }
        Key("p", 200); See("Spotify is on this computer"); Never("Guest Wi-Fi", "after P");
        foreach (var (w, h) in new[] { (90, 24), (80, 22), (100, 40) }) { term.Resize(w, h); See("Waiting for you to click juke"); See("Enter open Spotify"); Shot($"setup3-{w}"); }
        term.Resize(124, 36); See("Click juke");
        Key("k", 300); Ok(Until(() => term.Console.Split(asks).Length > 3, 5000), "K asks for the key again");
        world.Mute = true; world.DropLines(); Type("secret"); Key(Enter); See("Starting the player", 8000); See("The player does not answer", 25_000); See("Spotify is on this computer"); Shot("setup3-silent");
        world.Mute = false; Key(Enter); See("Waiting for you to click juke", 8000);
        world.Pair(); See("as soon as a song plays in Spotify"); See("✓ Your Spotify"); Shot("setup3-quiet"); Thread.Sleep(2600); See("Enter go on"); Never("Pick a look", "before there is music");
        world.Start(world.Mixes[0], 0, "juke"); See("Got it. The player knows you now"); Shot("setup3-found");
        See("Pick a look"); See("Pandan Rain"); See("PLAYING FROM Late night port"); Shot("pick");
        Key(Enter); See("Want to pick the next song here?"); See("Your music is on. One form at Spotify"); See("▶ Pandan Rain, Coc and the Puddles"); See("✓ The key");
        Ok(Until(() => term.ArtShown(82, 12, 22, 11) == 1), "the offer shows the cover"); Marked(101, 24, "beside the cover of the offer"); Shot("offer");
        Ok(world.Playing, "the music goes on under the offer");
        Key(Esc); See("UP NEXT"); Same("after the setup"); See("Slow Boat"); Shot("first"); Never("PLAYER", "when all is well"); Never("SIGNED OUT", "before there is an app");
        Ok(world.Calls.Count == 0, "the first song needs no Web API");
    }

    // The player is paired but there is no app at Spotify yet: the music plays, and the empty tabs say how to get the rest.
    void First()
    {
        const string good = "0123456789abcdef0123456789abcdef", here = "your own app at Spotify", offer = "Want to pick the next song here?";
        // Nothing plays yet: the look is shown with a song of its own, and the offer does not speak of music.
        See("Pick a look", 5000); See("A song goes here"); Key(RightKey, 300); See("One calm row"); Key(RightKey, 300); See("A van at night"); Key(LeftKey); Key(LeftKey, 300); See("Six players");
        Key(Enter); See(offer); See("Press Enter to open the form"); Never("Your music is on", "without music"); Shot("offer-quiet"); Key(Esc);
        See("Play a song in Spotify"); See("pick juke there"); Shot("first-nothing");
        Key(" ", 400); See("Nothing playing yet");
        world.Start(world.Mixes[0], 0, "juke"); Same("without an app"); See("PLAYING FROM Late night port"); See("♡ Like"); Never("Not liked", "when juke cannot know");
        Ok(Until(() => term.ArtShown(3, 2, 22, 11) == 1), "with its cover");
        Key("n"); Ok(Until(() => world.Current == world.Songs[1]), "next"); Same("after next");
        Key("b"); Ok(Until(() => world.Current == world.Songs[0]), "back"); Same("after back"); Thread.Sleep(3200);
        Key(Down); Key(Down); Key(Enter); Ok(Until(() => world.Current == world.Songs[3]), $"Enter plays a song further down, plays {world.Current?.Title}"); Same("from the queue"); Thread.Sleep(3200);
        Key(" "); Ok(Until(() => !world.Playing), "pauses"); Key(" "); Ok(Until(() => world.Playing), "goes on");
        Key("s"); Ok(Until(() => world.Shuffle), "shuffle"); Key("s"); Key("r"); Ok(Until(() => world.Repeat == "context"), "repeat"); Key("-"); Ok(Until(() => world.Volume == 50), "volume");
        foreach (var what in new[] { "Your playlists need ", "Likes need ", "Search needs ", "Other devices need " }) { Key(RightKey, 200); See(what + here); }
        Key("/", 200); See("Search needs " + here); See("> /search"); Type("x"); Never("Type a song", "without an app"); Shot("first-search"); Key(Esc, 200); See("> /play"); Never(here, "after Esc");
        Key("l", 200); See("Likes need " + here); Click(68, 27); See("> /play"); Key("l", 200);
        Key("t", 300); See(here); Shot("first-likes-sunrise"); Key("t", 300); See(here); Shot("first-likes-night"); Key("t", 300);
        world.NetDown = true; Key("n"); Thread.Sleep(2500); Never("NO CONNECTION", "for a cover that did not come"); world.NetDown = false;
        Ok(world.Calls.Count == 0, $"all that without the Web API: {string.Join(", ", world.Calls)}");
        // The next start: no offer any more, and the player knows by itself where it stopped, here or on the phone.
        world.Start(world.Mixes[1], 1, "phone", false, 70_000); term.Dispose(); world.DropLines(); world.GiveTo(null); Thread.Sleep(500); Open(); See("UP NEXT", 9000); Never(offer, "for the second time"); Never("SIGNED OUT", "without an app");
        Same("that was played on the phone last"); See("Space goes on where you stopped"); See("Coffee first, same song, same second"); See("1:10"); Shot("first-nextday");
        Key(" "); Ok(Until(() => world.Active == "juke" && world.Playing && world.Current == world.Mixes[1].Songs[1] && world.Position is > 70_000 and < 75_000, 5000), $"goes on where it stopped, at {world.Position}"); See("PLAYING FROM Coffee first");
        Ok(world.Calls.Count == 0, "still without the Web API"); var last = world.Current;
        // Now the app.
        Key(RightKey, 200); See("Your playlists need " + here); Key(Enter); See("Make your own app"); Key(Esc, 300); See("Your playlists need " + here); Key("/"); See("Search needs " + here); Key(Enter);
        See("Make your own app"); Ok(world.Playing, "the music goes on meanwhile"); See("The page is open in your browser");
        Ok(Until(() => Opened("https://developer.spotify.com/dashboard\n") && Opened("copy http://127.0.0.1:8888/callback\n")), "opens the page, with the redirect URI ready to paste");
        Never("Web API", "Spotify's form does not ask for it any more"); Shot("setup-app");
        Type("123"); Key(Enter); See("this has 3");
        Type("bad" + good[3..]); See("Does it show an error instead?"); Key(Esc, 200); See("Check the Client ID"); See("the click on Add");
        Type(good); See("Type a song or an artist", 8000); Never(here, "with an app"); Shot("first-app"); Type("rain"); See("Pandan Rain", 3000); Key(Esc, 100);
        Ok(Until(() => Opened("stranger: 400\n")), "an answer without the right state does not sign in");
        See("PLAYLISTS 63", 8000); Ok(world.Playing && world.Current == last, "the music never stopped"); See("♥ Liked");
        // In a small window there is no choice of a look, the offer comes all the same, once. In the smallest there is no room for it.
        foreach (var (w, h, asked) in new[] { (60, 12, false), (90, 26, true), (90, 26, false) })
        {
            term.Dispose(); world.DropLines(); if (!asked && w == 60) File.WriteAllText(Path.Combine(folder, "data", "settings.json"), """{"PlayerReady":true}""");
            Open(w, h); See(asked ? offer : "Space p", 6000); if (!asked) { Never(offer, $"in {w} x {h}"); continue; }
            Shot("offer-small"); Key(Esc); See("Space p");
        }
        // Signing out forgets what was played, too.
        term.Dispose(); Thread.Sleep(500); using (var bye = Process.Start(new ProcessStartInfo(app, "signout") { RedirectStandardOutput = true, CreateNoWindow = true })!) bye.WaitForExit();
        var left = File.ReadAllText(Path.Combine(folder, "data", "settings.json")); Ok(!left.Contains("spotify:") && !left.Contains("Coffee first"), "nothing of Spotify stays after signing out: " + left); Open(); See("Two small things", 5000); See("Spotify on your phone, on the same Wi-Fi");
    }

    // What the app says and what really plays have to be the same thing.
    void Same(string when) => Ok(Until(() => world.Current != null && term.Has(world.Current.Title.Split(' ')[0]) && term.Titles[^1].Contains(world.Current.Title), 2500), $"shows {world.Current?.Title} {when}, title '{term.Titles[^1]}'");
    // Every title once: no jumping back to a song that was passed.
    void NoFlicker(int from, string when) { var seen = term.Titles.Skip(from).Select(t => t.TrimStart('▶', 'Ⅱ', ' ')).ToList(); var turns = seen.Where((t, i) => i == 0 || t != seen[i - 1]).ToList(); Ok(turns.Count == turns.Distinct().Count(), $"titles jump {when}: {string.Join(" / ", turns)}"); }

    void Playing()
    {
        Key(RightKey, 200); See("Late night port"); See("Coffee first"); Shot("playlists");
        See("1 song"); Never("1 songs", "for a list with one song");
        Key(Enter); See("Slow Boat", 3000);
        Key(Down); Key(Enter);
        Ok(Until(() => world.Active == "juke" && world.Current == world.Songs[1] && world.Playing), "plays the second song of the list");
        Same("after Enter"); See("PLAYING FROM Late night port");
        Thread.Sleep(1800);
        Ok(Until(() => term.ArtShown(3, 2, 22, 11) == 1), $"album art is whole ({term.ArtShown(3, 2, 22, 11):0.00}, {term.Images} images)");
        Shot("stage");
        var from = term.Titles.Count;
        Key("n", 100); Ok(term.Has("Slow Boat"), "next shows at once"); Shot("stage-next"); Same("after next");
        Thread.Sleep(1600); NoFlicker(from, "after one skip");
        from = term.Titles.Count;
        for (var i = 0; i < 5; i++) Key("n", 70);
        Ok(Until(() => world.Current == world.Songs[7]), "five quick skips");
        Same("after five skips"); Thread.Sleep(3500); Same("a while later"); NoFlicker(from, "after five skips");
        Ok(Until(() => world.Position > 3500, 5000), "music goes on");
        Key("b", 300); Ok(world.Current == world.Songs[7] && world.Position < 1500, "back starts the song again"); Shot("stage-back");
        from = term.Titles.Count; Key("b", 100); Ok(Until(() => world.Current == world.Songs[6]), "back again goes to the one before"); Same("after back"); Thread.Sleep(1700); NoFlicker(from, "after back");
        Ok(term.Has("雨の夜に帰る道"), "Japanese title is whole"); Shot("stage-cjk");
        Key(" "); Ok(Until(() => !world.Playing, 500), "space pauses"); See("coffee break"); Shot("stage-paused");
        string Clock() => term.All.Split('\n').First(l => l.Contains("SHUFFLE")); var shown = Clock(); Thread.Sleep(1300); Ok(Clock() == shown, "clock stands still");
        Key(" "); Ok(Until(() => world.Playing, 500), "space plays");
        var at = world.Position; Key(".", 200); Ok(world.Position > at + 14000, "forward 15 s"); Key(",", 200); Ok(world.Position < at + 5000, "back 15 s");
        Key("+", 150); Ok(world.Volume == 70, "louder"); Key("-"); Key("-", 150); Ok(world.Volume == 50, "softer");
        for (var i = 0; i < 6; i++) Key("-", 30);
        Thread.Sleep(150); Ok(world.Volume == 0, "silent"); Shot("stage-mute"); for (var i = 0; i < 6; i++) Key("+", 30);
        Key("s", 200); Ok(Until(() => world.Shuffle, 1000), "shuffle on"); Shot("stage-shuffle"); Key("s", 200); Ok(Until(() => !world.Shuffle, 1000), "shuffle off");
        Key("r", 200); Ok(Until(() => world.Repeat == "context", 1000), "repeat"); Key("r", 200); Ok(Until(() => world.Repeat == "track", 1000), "repeat one"); See("REPEAT ONE"); Key("r", 200); Ok(Until(() => world.Repeat == "off", 1000), "repeat off");
        See("Not liked"); Key("l", 250); Shot("stage-heart"); Ok(Until(() => world.Liked.Any(s => s.Uri == world.Current!.Uri)), "liked"); See("♥ Liked"); Thread.Sleep(1300);
        Key("l", 250); Ok(Until(() => world.Liked.All(s => s.Uri != world.Current!.Uri)), "unliked"); See("Not liked");
        world.SetPosition(world.Current!.Ms - 400); Key(" "); Key(" ");
        Ok(Until(() => world.Current == world.Songs[7], 3000), "the song ends"); Same("when the next song comes by itself"); Thread.Sleep(500);
        Ok(term.Has("ฝนตกที่บ้าน"), "Thai title with its marks");
        Key(LeftKey, 300); Shot("stage-queue"); Key(Down); Key(Down); Key(Enter);
        Ok(Until(() => world.Current == world.Songs[0] || world.Current == world.Songs[10 % 10]), "plays from up next"); Same("from up next");
    }

    void Finding()
    {
        world.Start(world.Mixes[0], 5, "juke"); Thread.Sleep(300);
        Key("/", 100); Type("chi\u0309"); Key("\x7f", 30); Type("i"); Thread.Sleep(150); Shot("stage-search-wait");
        See("Chỉ một ly nữa thôi"); Key(Enter);
        Ok(Until(() => world.Current == world.Songs[3]), "search plays"); Same("from search"); See("PLAYING FROM Quán quen");
        Key("/", 100); Type("ferry"); Key(Enter);
        Ok(Until(() => world.Current == world.Songs[8]), "Enter before the results came"); Same("after a hasty Enter");
        Key("/", 100); Type("zz\U0001f3b5zz"); See("zz\U0001f3b5"); See("Nothing found for zz"); Key(Esc, 200);
        Key("/", 100); Type("chi"); See("Chỉ một ly nữa thôi"); Key(Enter); Ok(Until(() => world.Current == world.Songs[3]), "search plays again"); Thread.Sleep(300);
        for (var i = 0; i < 3; i++) Key(LeftKey, 100); See("Pandan Rain"); Key(Down, 50); Key(Enter); Ok(Until(() => world.Current == world.Songs[0]), "plays a song that Spotify added by itself"); Same("after an added song");
        for (var i = 0; i < 3; i++) Key(RightKey, 100); Key(Esc, 100);
        Key(LeftKey, 400); See("LIKED 130"); See("Pandan Rain");
        for (var i = 0; i < 8; i++) Key("\x1b[<65;60;28M", 40); See("Liked number 20"); for (var i = 0; i < 9; i++) Key("\x1b[<64;60;28M", 40); See("Pandan Rain");
        Key("\x1b[F", 100); Ok(Until(() => { Key("\x1b[F", 50); return term.Has("Liked number 126"); }, 4000), "scrolls to the last liked song"); Shot("stage-liked");
        Key("a", 150); Ok(Until(() => world.Hand.Count == 1), "queued"); Key("n"); Ok(Until(() => world.Current!.Title == "Liked number 126"), "the queue goes first"); Same("after the queue");
        Key(LeftKey, 200); for (var i = 0; i < 4; i++) Key(Down, 30); Key(Enter, 300); See("Spotify keeps this list to itself"); Shot("stage-weekly"); Key(Enter);
        Ok(Until(() => world.Context!.Name == "Discover Weekly"), "a list by Spotify plays"); Same("from a list by Spotify");
        Key(Esc, 150); See("Coffee first"); Key(Up, 60); Key(Enter, 300); See("Long number 1 "); for (var i = 0; i < 20; i++) Key("\x1b[6~", 60);
        Ok(Until(() => { Key("\x1b[F", 50); return term.Has("Long number 250"); }, 5000), "a long list is read to its end"); Key(Enter);
        Ok(Until(() => world.Current!.Title == "Long number 250"), "plays the last of a long list");
        Key(Esc, 100);
    }

    void Elsewhere()
    {
        world.Start(world.Mixes[0], 2, "juke"); Thread.Sleep(300);
        Key(LeftKey, 400); See("My phone"); See("playing here"); Shot("stage-devices");
        Key(Down); Key(Enter, 300); for (var i = 0; i < 12; i++) { if (term.Has("PAUSED")) break; Thread.Sleep(100); } Never("PAUSED", "while the music moves"); Shot("stage-moving"); Ok(Until(() => world.Active == "phone"), "moved to the phone"); See("Playing on My phone"); Thread.Sleep(1800);
        Ok(world.Playing, "still playing"); Never("PLAYER", "while the phone plays");
        Key("n", 200); Ok(Until(() => world.Current == world.Songs[3]), "next on the phone"); Same("on the phone");
        Key(" "); Ok(Until(() => !world.Playing), "pause on the phone"); Key(" "); Ok(Until(() => world.Playing), "play on the phone");
        Key("+"); Ok(Until(() => world.Volume == 70, 1500), "volume on the phone");
        var calls = world.Calls.Count; var place = world.Position; for (var i = 0; i < 12; i++) Key(i < 9 ? "." : ",", 30); Thread.Sleep(900);
        Ok(world.Calls.Count - calls < 5 && Math.Abs(world.Position - place - 90_000) < 4000, $"a held key seeks once ({world.Calls.Count - calls} calls, {world.Position - place} ms)");
        Key("/", 100); Type("cold"); See("Cold Brew Sunrise"); Key(Enter); Ok(Until(() => world.Active == "phone" && world.Current == world.Songs[1]), "search plays on the phone"); for (var i = 0; i < 3; i++) Key(LeftKey, 100);
        See("PLAYING FROM First Light", 4000); See("Pandan Rain", 4000); Key(Down, 50); Key(Enter); Ok(Until(() => world.Current == world.Songs[0] && world.Active == "phone"), "plays an added song on the phone"); Same("an added song on the phone"); Key(LeftKey, 300);
        world.Start(world.Mixes[1], 1, "phone");
        var clock = Stopwatch.StartNew(); Ok(Until(() => term.Titles[^1].Contains("Last Ferry Home"), 20000), "sees a change made on the phone within 20 s"); Console.WriteLine($"phone change seen after {clock.ElapsedMilliseconds} ms");
        Key(Up, 60); Key(Enter); Ok(Until(() => world.Active == "juke"), "moved back here"); Thread.Sleep(1800); Same("back here");
        world.GiveTo("phone"); Thread.Sleep(2500); Key("n", 100); Ok(Until(() => world.Current == world.Songs[3]), "taken over by the phone, next still works"); Same("after the phone took over");
        world.GiveTo("juke"); Thread.Sleep(400);
        world.NetDown = true; world.Tell(new { type = "playback_changed", status = "buffering" }); See("NO CONNECTION", 9000); world.NetDown = false; world.Tell(new { type = "playback_changed", status = "playing" });
        Ok(Until(() => !term.Has("NO CONNECTION"), 9000), "comes back by itself");
    }

    void Troubles()
    {
        world.Start(world.Mixes[0], 0, "juke"); Thread.Sleep(1800); Same("again");
        world.NetDown = true; Key("l", 400); See("NO CONNECTION", 5000); Never("technical break", "while the player still has sound"); Thread.Sleep(1000);
        world.Tell(new { type = "playback_changed", status = "buffering" }); See("technical break", 3000); Thread.Sleep(900); Shot("stage-offline");
        Key(" ", 200); Ok(!world.Playing, "space works without a connection");
        var song = world.Current; Key("n", 60); Key("n", 300); Ok(world.Current == world.Songs[(world.Songs.IndexOf(song!) + 2) % 10], "next twice without a connection"); Never("technical break", "for a quick skip"); Key("s", 200); Ok(world.Shuffle, "shuffle without a connection"); Key("s", 100); Key(" ", 200); Ok(!world.Playing, "and pause again");
        world.NetDown = false; Key(Enter); Ok(Until(() => !term.Has("NO CONNECTION")), "Enter tries again"); See("Back online"); Key(" ", 200); Ok(world.Playing, "and plays on");
        var pid = int.Parse(File.ReadAllText(Path.Combine(folder, "data", "soloist", "soloist.pid")));
        Process.GetProcessById(pid).Kill(); world.DropLines(); world.GiveTo(null); See("PLAYER STOPPED"); Thread.Sleep(900); Shot("stage-stopped");
        var ill = Path.Combine(folder, "data", "soloist", "ill"); File.WriteAllText(ill, ""); Key(Enter); See("error: no sound device", 6000); Thread.Sleep(3000); See("error: no sound device"); See("PLAYER STOPPED"); Shot("stage-why"); File.Delete(ill);
        Key(Enter, 300); Ok(Until(() => !term.Has("PLAYER STOPPED"), 6000), "Enter starts the player again"); Never("no sound device", "once it runs"); Thread.Sleep(1200);
        Key(" "); Ok(Until(() => world.Active == "juke" && world.Playing, 6000), "space picks the song up here"); Same("picked up");
        pid = int.Parse(File.ReadAllText(Path.Combine(folder, "data", "soloist", "soloist.pid"))); Process.GetProcessById(pid).Kill(); world.DropLines(); world.GiveTo(null); See("PLAYER STOPPED"); Pack();
        Key(Enter); See("PLAYER MISSING", 5000); Key(Enter); Ok(Until(() => !term.Has("PLAYER MISSING") && !term.Has("GETTING THE PLAYER") && !term.Has("PLAYER STOPPED"), 15000), "Enter gets a player that is gone"); Thread.Sleep(1200);
        Key(" "); Ok(Until(() => world.Active == "juke" && world.Playing, 6000), "and it plays");
        // Too old: it ends with 10, and Enter gets the new one.
        DropPlayer(); File.WriteAllText(Path.Combine(folder, "soloist", "jukecheck.age"), "old"); Key(Enter); See("PLAYER TOO OLD", 6000); See("Enter gets the new one"); Shot("stage-expired");
        Key(Enter); Ok(Until(() => !term.Has("PLAYER TOO OLD") && !term.Has("GETTING THE PLAYER") && !term.Has("PLAYER STOPPED"), 15000), "Enter gets the new player"); Thread.Sleep(1200);
        Key(" "); Ok(Until(() => world.Active == "juke" && world.Playing, 6000), "and the new one plays");
        // It runs but does not answer: Enter ends that one and starts another.
        DropPlayer(); world.Mute = true; Key(Enter, 300); Ok(Until(() => !term.Has("PLAYER STOPPED"), 6000), "it starts"); Thread.Sleep(15000); Never("NOT ANSWERING", "too early");
        See("PLAYER NOT ANSWERING", 8000); See("Enter starts it again"); Shot("stage-silent");
        var hung = PlayerId; Ok(!Ended(hung), "it still runs"); world.Mute = false; Key(Enter); Ok(Until(() => Ended(hung), 5000), "Enter ends the one that hangs"); Ok(Until(() => !term.Has("PLAYER NOT ANSWERING") && !term.Has("PLAYER STOPPED"), 6000), "and starts another"); Thread.Sleep(1200);
        Key(" "); Ok(Until(() => world.Active == "juke" && world.Playing, 6000), "which plays"); Ok(PlayerId != hung, "it is a fresh one");
        (world.Quota, world.Wait) = (true, 4); Key("/", 60); Type("rain"); See("SPOTIFY LIMIT"); Key(Esc, 100); Key(" ", 200); Ok(!world.Playing, "the player does not care about the limit"); Key(" ", 100); world.Quota = false; Ok(Until(() => !term.Has("SPOTIFY LIMIT"), 9000), "the limit passes");
        // A no from Spotify says too that the connection is back.
        world.NetDown = true; Key("l", 400); See("NO CONNECTION", 5000); world.Quota = true; world.NetDown = false; Key(Enter); See("SPOTIFY LIMIT"); Never("NO CONNECTION", "when Spotify answers with a limit"); See("Back online"); world.Quota = false; Ok(Until(() => !term.Has("SPOTIFY LIMIT"), 9000), "that one passes too");
        world.NetDown = true; Key("l", 400); See("NO CONNECTION", 5000); (world.Pass, world.SignInDead) = ("another", true); world.NetDown = false; Key(Enter); See("SIGNED OUT"); Never("NO CONNECTION", "when Spotify answers that the sign-in ran out");
    }

    void Look(string look)
    {
        world.Start(world.Mixes[0], 0, "juke", true, 60_000); Thread.Sleep(2500);
        Shot(look); Same("in " + look); Marked(look == "nightdrive" ? 51 : look == "stage" ? 118 : 119, look == "nightdrive" ? 20 : 1, "in " + look);
        Key("n", 350); Shot(look + "-next1"); Thread.Sleep(350); Shot(look + "-next2"); Same("next in " + look); Thread.Sleep(1500);
        world.Start(world.Mixes[0], 1, "juke", true, 88_000); Thread.Sleep(900); Shot(look + "-half");
        Key("b", 100); Key("b", 400); Shot(look + "-back"); Thread.Sleep(1600);
        Key(" ", 900); Shot(look + "-paused"); Key(" ", 300);
        Key("s", 400); Shot(look + "-shuffle"); Key("s", 1000);
        Key("l", 350); Shot(look + "-heart"); Key("l", 700); Shot(look + "-unheart"); Thread.Sleep(900);
        Key("m", 800); See("Crew hidden"); Shot(look + "-quiet"); Key("m", 900); See("Crew is back");
        world.Slow = 1500; Key("/", 60); Type("a"); Thread.Sleep(900); Shot(look + "-search"); world.Slow = 60; Thread.Sleep(1200); Key(Esc, 100);
        Key(RightKey, 700); Shot(look + "-devices"); Key(LeftKey); Key(LeftKey); Key(LeftKey, 500); Shot(look + "-playlists");
        Key("?", 200); See("All keys"); Shot(look + "-help"); var song = world.Current; Key("n", 200); Never("All keys", "after a key"); Ok(world.Current == song, "closing the help does nothing else");
        world.NetDown = true; world.Tell(new { type = "playback_changed", status = "buffering" }); Key("b", 100); Key("l", 2500); Ok(Until(() => term.All.Contains("no connection", StringComparison.OrdinalIgnoreCase)), "says there is no connection"); Shot(look + "-offline"); world.NetDown = false; Key(Enter, 900); world.Tell(new { type = "playback_changed", status = "playing" });
        Ok(Until(() => !term.All.Contains("no connection", StringComparison.OrdinalIgnoreCase)), "back online"); Thread.Sleep(900);
        term.Resize(52, 9); Thread.Sleep(700); See("Space pause"); Marked(47, look == "nightdrive" ? 5 : 1, "in the small window of " + look); Shot(look + "-mini");
        term.Resize(120, 30); Thread.Sleep(700); Same(look + " at 120 x 30"); Ok(Until(() => term.All.Contains("all keys", StringComparison.OrdinalIgnoreCase)), "still offers all keys"); Shot(look + "-small");
        term.Resize(96, 30); Thread.Sleep(700); Ok(Until(() => term.All.Contains("all keys", StringComparison.OrdinalIgnoreCase)), "still offers all keys"); Shot(look + "-narrow");
        term.Resize(150, 45); Thread.Sleep(700); Same(look + " at 150 x 45"); Shot(look + "-big");
        term.Resize(124, 36); Thread.Sleep(700);
        if (look == "nightdrive") for (var i = 0; i < 4; i++) { world.Start(world.Mixes[0], new[] { 0, 1, 2, 4 }[i], "juke", true, 30_000); Thread.Sleep(2600); Shot("nightdrive-place" + i); }
        var at = look == "stage" ? (77, 13) : look == "sunrise" ? (45, 11) : (0, 0);
        if (at.Item1 > 0) { Click(at.Item1, at.Item2, 2); See("the others"); Thread.Sleep(600); Shot(look + "-solo"); Key(RightKey, 300); Key(Esc, 200); Never("the others", "after Esc"); }
        var (x, y) = look == "stage" ? (33 + 44, 18) : look == "sunrise" ? (62, 14) : (57, 15);
        Click(x, y); Thread.Sleep(200); Ok(Math.Abs(world.Position / (double)world.Current!.Ms - 0.5) < 0.05, $"a click on the bar seeks ({world.Position / (double)world.Current.Ms:0.00})");
        string Shown() => term.Has("@juke >") ? "stage" : term.Has("Volume ") ? "sunrise" : "nightdrive";
        string[] looks = ["stage", "sunrise", "nightdrive"];
        for (var i = 1; i < 4; i++) { Key("t", 700); var next = looks[(Array.IndexOf(looks, look) + i) % 3]; Ok(Shown() == next, "T goes to " + next); }
        Same("after trying all looks");
    }

    // F: the night drive over the whole window. The music keys work in there, the others lead back out.
    void Immersive()
    {
        world.Start(world.Mixes[0], 0, "juke", true, 60_000); Thread.Sleep(1500);
        bool Shown() => !term.Has("UP NEXT") && !term.Has("@juke >") && !term.Has("all keys");
        Key("f", 700); Ok(Shown(), "F leaves only the drive"); See("Pandan Rain"); See("Coc and the Puddles"); See("F goes back"); Shot("immersive");
        Ok(Until(() => term.ArtShown(3, 29, 12, 6) == 1), "with the whole cover"); Marked(18, 33, "in the immersive drive"); See("next  " + world.Songs[1].Title); See(" / 3:48");
        Key("n", 900); Same("next in the immersive drive"); Shot("immersive-next"); Ok(Shown(), "next stays in there");
        Key("+", 200); See("Volume 70"); Ok(Shown(), "volume too");
        Key("s", 200); See("SHUFFLE ON"); Key("s", 200); See("SHUFFLE OFF"); Key("l", 300); See("Added to Liked"); Ok(Shown(), "shuffle and a like");
        Thread.Sleep(900); var don = term.Spot(0x9fb3cc, 28); Never("!", "before a click"); Click((int)don.X, (int)don.Y / 2); See("!", 400); Shot("immersive-jump"); Thread.Sleep(600);
        var (x, y) = (62, 26); Click(x, y); Thread.Sleep(200); Ok(Math.Abs(world.Position / (double)world.Current!.Ms - 0.5) < 0.05, $"a click on the kerb seeks ({world.Position / (double)world.Current.Ms:0.00})");
        Key(" ", 700); Ok(!world.Playing && Shown(), "Space pauses"); Shot("immersive-rolls"); Thread.Sleep(2600); Shot("immersive-paused");
        Key(" ", 1500); Ok(world.Playing && Shown(), "and plays on"); Shot("immersive-on"); Key(" ", 300); Key(" ", 300);
        foreach (var (w, h) in new[] { (96, 30), (110, 32), (200, 60), (124, 36) }) { term.Resize(w, h); Thread.Sleep(600); var strip = w == 200 ? 9 : 6; See(world.Current!.Artist); Ok(term.Has(world.Current.Title) == (w != 200), $"the name in plain letters, or in large ones, at {w} x {h}"); Ok(Until(() => term.ArtShown(3, h - strip - 1, strip * 2, strip) == 1), $"the cover at {w} x {h}"); if (w != 124) Shot($"immersive-{w}"); }
        // Every song has a sign in the sky. Its last lines are there just before the end.
        for (var i = 0; i < 6; i++)
        {
            var song = world.Mixes[0].Songs[i]; world.Start(world.Mixes[0], i, "juke", true, 1000); See(song.Artist); Thread.Sleep(500); var before = term.Spot(0x7d89cc, 24).Count;
            world.Start(world.Mixes[0], i, "juke", true, song.Ms * 95 / 100); Ok(before == 0 && Until(() => term.Spot(0x7d89cc, 24).Count > 40, 2500), $"{song.Title}: the sign is whole at the end"); Shot($"immersive-sign{i}");
        }
        // In a large window the name is large, with all its marks.
        world.Start(world.Mixes[0], 3, "juke", true, 178_500); term.Resize(200, 60); See("Muop"); Ok(Until(() => !term.Has(world.Songs[3].Title)), "a name with marks in large letters"); Thread.Sleep(1500); Shot("immersive-large"); term.Resize(124, 36);
        world.Start(world.Mixes[0], 1, "juke", true, 60_000); Thread.Sleep(900);
        // A cover that did not come is asked for again.
        world.NoCovers = true; Key("n", 1500); Ok(term.ArtShown(3, 29, 12, 6) == 0, "no cover"); world.NoCovers = false; Ok(Until(() => term.ArtShown(3, 29, 12, 6) == 1, 10_000), "it comes with the second try");
        Key("f", 700); See("@juke >"); Same("back on the stage"); Ok(Until(() => term.ArtShown(3, 2, 22, 11) == 1), "with its cover");
        Key("f", 500); Key(Esc, 500); See("@juke >"); Never("/set ", "Esc only goes back"); Key("f", 500); Key("/", 300); Type("rain"); See("Pandan Rain"); See("> /search"); Key(Esc, 200); Key(LeftKey); Key(LeftKey); Key(LeftKey, 300);
        Key("f", 500); Key("t", 700); Ok(term.Has("Volume "), "T changes the look it came from"); Key("t", 500);
        // Paused before F: the cart is there already. A window that gets too small shows the small one, and nothing is lost.
        Key(" ", 1200); Key("f", 400); Shot("immersive-parked"); term.Resize(52, 9); See("Space play"); term.Resize(124, 36); See("UP NEXT"); Key(" ", 300);
        Key("f", 500); var died = PlayerId; Process.GetProcessById(died).Kill(); world.DropLines(); world.GiveTo(null); See("PLAYER STOPPED"); Ok(Shown(), "says so in there"); Thread.Sleep(900); Shot("immersive-stopped");
        Key(Enter, 300); Ok(Until(() => !term.Has("PLAYER STOPPED"), 6000), "Enter starts the player again"); Ok(Shown(), "and stays in there");
        var saved = File.ReadAllText(Path.Combine(folder, "data", "settings.json")); Ok(saved.Contains("\"Look\": \"nightdrive\""), "keeps the look that was chosen: " + saved);
    }

    // Who stands where, and what happens when somebody is clicked. Everyone is known by a colour that no one else has.
    void Crew()
    {
        int[] coats = [0x9fb3cc, 0x7d5231, 0xa3c76d, 0xa86f3c, 0xe9d9bd];
        const int rows = 18, eye = 0x15110e;
        (double X, double Y)[] Places() => [.. coats.Select(c => { var at = term.Spot(c, rows); return (at.X, at.Y); })];
        int Moved((double X, double Y)[] from, (double X, double Y)[] to) => from.Zip(to).Count(p => Math.Abs(p.First.X - p.Second.X) + Math.Abs(p.First.Y - p.Second.Y) > 6);
        void ClickOn(string words, int right = 0) { See(words); var (x, y) = term.Find(words); Click(x + right, y); }

        world.Start(world.Mixes[0], 0, "juke", true, 60_000); Thread.Sleep(2500);
        var home = Places(); Shot("crew-stage");
        Key("s", 1300); Ok(Moved(home, Places()) == 5, "shuffle sends everyone to another place"); Shot("crew-stage-mixed");
        Key("s", 1300); Ok(Moved(home, Places()) == 0, "without shuffle all are home again");
        Key("n", 2000); Ok(Moved(home, Places()) == 0, "another song leaves everyone where they are");
        var don = ((int)home[0].X, (int)home[0].Y / 2);
        Never("!", "before a click"); Click(don.Item1, don.Item2); See("!", 400); Shot("crew-stage-jump"); Never("the others", "after one click"); Ok(Until(() => !term.Has("!"), 1500), "and down again");
        Thread.Sleep(600); Click(don.Item1, don.Item2, 2); See("don on horn"); Key(Esc, 200);
        ClickOn("VOL ■", 4 + 2); Ok(Until(() => world.Volume == 30), "a click on the third square is volume 30"); ClickOn("[- +]", 3); Ok(Until(() => world.Volume == 40), "and + one more");
        ClickOn("♡ Not liked", 3); Ok(Until(() => world.Liked.Any(s => s.Uri == world.Current!.Uri)), "a click on Not liked likes"); See("♥ Liked"); Thread.Sleep(600); ClickOn("♥ Liked"); Ok(Until(() => world.Liked.All(s => s.Uri != world.Current!.Uri)), "and back");

        Key("t", 800); Shot("crew-sunrise"); Ok(Moved(home, Places()) > 0, "the look changed");
        ClickOn("Shuffle off"); Ok(Until(() => world.Shuffle), "Shuffle can be clicked"); Thread.Sleep(1300); Shot("crew-sunrise-mixed"); ClickOn("Shuffle on"); Ok(Until(() => !world.Shuffle), "and off");
        ClickOn("Repeat off"); Ok(Until(() => world.Repeat == "context"), "Repeat can be clicked"); ClickOn("Repeat on"); Thread.Sleep(600); ClickOn("Repeat one"); Ok(Until(() => world.Repeat == "off"), "and off");
        ClickOn("- +"); Ok(Until(() => world.Volume == 30), "- can be clicked"); Thread.Sleep(600); ClickOn("- +", 2); Ok(Until(() => world.Volume == 40), "+ too");
        ClickOn("♡ Not liked"); Ok(Until(() => world.Liked.Any(s => s.Uri == world.Current!.Uri)), "and Not liked");
        Thread.Sleep(1500); Key(" ", 700);
        // With coffee nothing moves but the steam, so a blink is two dark pixels less.
        var (open, low, seen) = (0, int.MaxValue, 0);
        for (var clock = Stopwatch.StartNew(); clock.ElapsedMilliseconds < 5000; Thread.Sleep(10)) { var n = term.Spot(eye, 14).Count; open = Math.Max(open, n); if (n < low && n > 0) { low = n; if (pictures != "") term.Dump(Path.Combine(pictures, "crew-blink.json")); } if (n == open - 2) seen++; }
        Ok(low == open - 2 && seen > 0, $"one of them blinks, never two at once (dark pixels {low} to {open})");

        Key("t", 900); Shot("crew-night-coffee"); Key(" ", 1500); Shot("crew-nightdrive"); var van = Places(); Key("s", 1300); Shot("crew-nightdrive-mixed"); Ok(Moved(van, Places()) == 5, "all change places in the van"); Key("s", 1300);
        var bara = Places()[1]; Click((int)bara.X, (int)bara.Y / 2); See("!", 400); Shot("crew-nightdrive-jump"); Thread.Sleep(900); Click((int)bara.X, (int)bara.Y / 2, 2); See("bara on drums"); Key(Esc, 200);

        Key("t", 800); home = Places(); Key(" "); See("dozed off", 9000); Shot("crew-asleep");
        Click((int)term.Spot(coats[0], rows).X, (int)term.Spot(coats[0], rows).Y / 2); See("!", 400); See("dozed off");
        Key(" ", 150); See("!", 600); Shot("crew-awake"); Thread.Sleep(2200); Ok(Moved(home, Places()) == 5, "after a sleep everyone has a new place"); Shot("crew-new");
        term.Resize(52, 9); Thread.Sleep(700); Click(10, 4); See("!", 400); Shot("crew-mini-jump"); term.Resize(124, 36); Thread.Sleep(700);
        Same("after all that");
    }

    // The settings on Esc. The music never stops for them.
    string Saved() { try { return File.ReadAllText(Path.Combine(folder, "data", "settings.json")); } catch (IOException) { return ""; } }
    void Kept(string words, string what) => Ok(Until(() => Saved().Contains(words)), $"{what} is kept: {Saved()}");

    void Menu()
    {
        double Middle(int coat) => term.Spot(coat, 18).X;
        const int don = 0x9fb3cc;
        world.Start(world.Mixes[0], 0, "juke", true, 60_000); Thread.Sleep(1500); See("[ESC] SETTINGS"); See("[?] ALL KEYS"); See("[O] OPEN IN SPOTIFY");
        // An opened playlist closes first.
        Key(LeftKey); Key(LeftKey); Key(LeftKey); Key(LeftKey, 200); See("Late night port"); Key(Enter, 400); See("Esc back"); Key(Esc, 200); Never("Esc close", "while a playlist was open"); Key(RightKey); Key(LeftKey);
        Key(Esc, 200); See("SETTINGS   "); See("Esc close"); See("SHOW"); See("MUSIC"); See("JUKE"); See("[ESC] CLOSE SETTINGS"); See("Change ↵"); See("> /set look stage"); See("The band on a stage."); Never("Up next", "under the settings"); Shot("settings");
        if (Windows) See("Media keys"); else Never("Media keys", "on a Mac");
        Key(Down); See("> /set crew shown"); Key(RightKey, 200); See("Hidden"); See("SHOW CREW"); Key(Down); See("For when the crew is shown."); Shot("settings-hidden"); Key("m", 300); See("HIDE CREW"); See("Surprise me");
        // Don gets the middle and the last line, and keeps both with shuffle and in every look.
        Key(LeftKey, 1400); See("don@juke > /set favourite don"); Ok(Math.Abs(Middle(don) - 78) < 4, $"Don stands in the middle: {Middle(don):0}"); Shot("settings-don"); Key("s", 1400); Ok(Math.Abs(Middle(don) - 78) < 4, $"with shuffle too: {Middle(don):0}"); Key("s", 1200);
        Kept("\"Favourite\": \"don\"", "the favourite");
        Key("t", 900); See("Settings   "); See("Don always stands"); Ok(Middle(don) is > 40 and < 85, $"and in Sunrise: {Middle(don):0}"); Shot("settings-sunrise"); Key("t", 900); See("Don always stands"); Shot("settings-night"); Key("t", 900);
        Key(Down, 100); See("> /set motion full"); Key(Enter, 200); See("/set motion calm"); Kept("\"Calm\": true", "motion"); Shot("settings-calm"); Key(Enter, 200);
        if (Windows) { Key(Down, 100); Key(Enter, 100); Kept("\"MediaKeys\": false", "media keys"); Key(Enter, 100); }
        Key(Down, 100); See("Forgets your Spotify account"); Key(Enter, 100); See("Sure? Enter"); Shot("settings-sure"); Key(Up, 100); Never("Sure?", "after moving on");
        // The mouse: on the left arrow back, anywhere else on.
        var (x, y) = term.Find("On start"); Click(x + 5, y); See("/set on start play"); Kept("\"PlayAtStart\": true", "the start"); Click(x + 14, y); See("/set on start wait"); Click(x + 5, y); See("/set on start play");
        Ok(world.Playing && world.Current == world.Songs[0], "the music went on all the time"); Never("not running", "all the while");
        Key("/", 200); See("Type a song"); Key(Esc, 100); Key(LeftKey); Key(LeftKey); Key(LeftKey);
        foreach (var (w, h) in new[] { (96, 30), (120, 33), (52, 9), (150, 45) })
        {
            term.Resize(w, h); Thread.Sleep(500);
            if (w == 52) { Key(Esc, 200); Never("Esc close", "in the small window"); continue; }
            for (var look = 0; look < 3; look++)
            {
                Key(Esc, 200); See("↑ ↓"); var seen = new HashSet<string>();
                for (var i = 0; i < 10; i++) { Key(Down, 40); foreach (var name in new[] { "Look", "Crew", "Favourite", "Motion", "On start", "Loudness", "Coffee break", "Sign out" }) if (term.Has(name)) seen.Add(name); }
                Ok(seen.Count == 8, $"all choices can be reached at {w} x {h}: {string.Join(", ", seen)}"); Shot($"settings-{w}-{look}"); Key(Esc, 100); Never("↑ ↓", "after Esc"); Key("t", 700);
            }
        }
        Same("after all that");
    }

    // The choices that do more than to show something else.
    void Choices()
    {
        world.Start(world.Mixes[0], 0, "juke", true, 60_000); Thread.Sleep(1000);
        // Only the last choice starts a new player, and the song goes on where it was.
        var pid = PlayerId; var loud = Path.Combine(folder, "data", "soloist", "loudness"); Ok(File.ReadAllText(loud) == "as it was", "until it is chosen the player keeps its level");
        Key(Esc, 100); for (var i = 0; i < 9 && !term.Has("/set loudness"); i++) Key(Down, 100);
        See("/set loudness auto"); See("Left to the player"); Key(RightKey, 200); Key(RightKey, 200); var at = world.Position; Key(RightKey, 100); See("/set loudness loud"); Ok(PlayerId == pid, "not at each step");
        Ok(Until(() => Ended(pid), 6000), "the old player goes"); world.DropLines(); world.GiveTo(null); world.Playing = false; world.SetPosition(at + 1000);
        Ok(Until(() => PlayerId != pid && File.ReadAllText(loud) == "loud", 6000), "a new one got the level"); Kept("\"Loudness\": \"loud\"", "the level");
        Ok(Until(() => world.Active == "juke" && world.Playing && world.Current == world.Songs[0] && world.Position is > 60_000 and < 80_000, 8000), $"the song goes on: {at} to {world.Position}"); Shot("settings-loud"); Never("Auto", "once a level was chosen"); See("On start");
        // Paused, the new player stays quiet.
        Key(" ", 200); pid = PlayerId; Key(LeftKey, 100); See("/set loudness normal"); Ok(Until(() => Ended(pid), 6000), "the old player goes"); world.DropLines(); world.GiveTo(null); Ok(Until(() => PlayerId != pid && File.ReadAllText(loud) == "normal", 6000), "a new one"); Thread.Sleep(1500); Ok(!world.Playing, "and no music");
        Key(Up, 100); See("/set on start wait"); Key(Enter, 100); See("/set on start play"); Kept("\"PlayAtStart\": true", "the start"); Key(Esc, 100);

        // The next start plays by itself, but takes nothing away from the phone.
        void Again() { term.Dispose(); world.DropLines(); Open(); }
        world.Start(world.Mixes[0], 3, "juke", true, 40_000); Thread.Sleep(900); Key("q"); Ok(Until(() => term.App.HasExited), "closed"); world.GiveTo(null); Again(); Ok(Until(() => world.Active == "juke" && world.Playing && world.Current == world.Songs[3] && world.Position >= 39_000, 12_000), $"goes on by itself: {world.Current?.Title} at {world.Position}"); Same("after the start");
        Ok(File.ReadAllText(loud) == "normal", "as loud as chosen");
        world.Start(world.Mixes[1], 1, "phone"); Thread.Sleep(500); Again(); See("UP NEXT", 9000); Thread.Sleep(2500); Ok(world.Active == "phone" && world.Playing, "the phone keeps its music");

        Key(Esc, 200); Key(Up, 100); if (!term.Has("Forgets your")) for (var i = 0; i < 9 && !term.Has("Forgets your"); i++) Key(Down, 60); Key(Enter, 100); See("Sure? Enter"); Key(Enter);
        See("Two small things", 8000); Ok(!Directory.Exists(Path.Combine(folder, "data", "soloist")) || !File.Exists(Path.Combine(folder, "data", "soloist", "key")), "the key is gone"); Ok(!File.Exists(Path.Combine(folder, "data", "signin.bin")), "the sign-in too");
        Ok(!Saved().Contains("spotify:") && !Saved().Contains("0123456789abcdef"), "and nothing of Spotify stays"); Ok(!term.App.HasExited, "juke starts over by itself");
    }

    // The coffee break. A minute is 600 ms here: 25 of them are 15 seconds, the break is 3.
    void Coffee()
    {
        var length = world.Songs[0].Ms;
        world.Start(world.Mixes[0], 0, "juke", true, length - 17_500); Thread.Sleep(700); Never("coffee", "without the setting");
        CoffeeRow(); See("/set coffee break off"); See("the pomodoro way"); Shot("coffee-off"); var clock = Stopwatch.StartNew(); Key(RightKey, 100); See("/set coffee break 25 + 5 min"); See("coffee in 25 min"); See("has coffee for 5"); Shot("coffee-on"); Kept("\"Coffee\": 25", "the break"); Key(Esc, 100);
        // A pause by hand stops the clock, and says nothing.
        Thread.Sleep(3000); Key(" ", 300); Ok(!world.Playing, "paused by hand"); Never("coffee in", "in a pause by hand"); Thread.Sleep(3000); Key(" ", 300); See("coffee in 1", 1500); Ok(term.Has("coffee in 18 min") || term.Has("coffee in 19 min") || term.Has("coffee in 17 min") || term.Has("coffee in 16 min"), "the clock stood still");
        foreach (var name in new[] { "sunrise", "night" }) { Key("t", 900); See("coffee in"); Shot("coffee-" + name); } Key("t", 300);
        // The round is over in the middle of a song. That one is played to its end, and nothing is heard of the next.
        world.Start(world.Mixes[0], 0, "juke", true, length - 14_000);
        See("coffee after this song", 13_000); Ok(world.Playing, "still playing"); Shot("coffee-due");
        Ok(Until(() => !world.Playing, 12_000), "then it stops"); Ok(world.Current == world.Songs[0] && length - world.Position is >= 0 and < 700, $"at the end of the song: {length - world.Position} ms left"); See("back in 5 min"); See("coffee break"); Shot("coffee-break");
        See("break is over", 5000); Shot("coffee-over"); Thread.Sleep(1500); Ok(!world.Playing, "nothing plays by itself"); Key(" ", 200); Ok(world.Playing, "until Space"); See("coffee in 2"); Ok(Until(() => world.Current == world.Songs[1], 3000), "with the next song"); Never("break is over", "after the break");
        CoffeeRow(); Key(LeftKey, 100); See("/set coffee break off"); Kept("\"Coffee\": 0", "off"); Never("coffee in", "without the setting");
    }

    void CoffeeRow() { Key(Esc, 100); for (var i = 0; i < 10 && !term.Has("/set coffee break"); i++) Key(Down, 80); }

    // How a break ends, and what else can come in between. Even shorter: 10 seconds of music, 2 of coffee.
    void Rounds()
    {
        var length = world.Songs[0].Ms;
        world.Start(world.Mixes[0], 0, "juke", true, 60_000); CoffeeRow(); Key(RightKey, 100); Key(Esc, 100);
        // The other way round: the next song came sooner than juke thought. It waits, from its first second.
        void Due(int left) { Ok(Until(() => term.Has("coffee after this song"), 25_000), "the round is over"); world.Start(world.Mixes[0], 0, "juke", true, length - left); Thread.Sleep(600); }
        Due(2300); world.SetPosition(length); Ok(Until(() => world.Current == world.Songs[1], 1500), "the next song"); Ok(Until(() => !world.Playing, 1500), "stops at once"); Ok(Until(() => world.Position == 0, 1000), $"at its start: {world.Position}"); See("back in");
        // Play in the break: a new round. Next as well, and so does the phone.
        Key(" ", 200); Ok(world.Playing, "plays on"); See("coffee in 25 min"); Never("back in", "after Space"); Thread.Sleep(3500); Ok(world.Playing, "and nothing stops it");
        // In the small window the last line says it.
        Due(2000); term.Resize(52, 9); See("Space play   back in"); Shot("coffee-small"); Never("N next", "in the break"); See("Space play   break is over", 5000); term.Resize(124, 36); Key(" ", 200); Ok(world.Playing, "on again");
        // The phone took the music in the break: it is left alone.
        Due(1500); See("back in"); world.GiveTo("phone"); world.Playing = true; Thread.Sleep(4500); Ok(world.Active == "phone" && world.Playing, "the phone keeps its music"); Never("coffee in", "on another device"); Never("back in", "on another device");
    }

    // The crew lives by the clock: they yawn at night and stretch in the morning.
    void Hours()
    {
        void At(string hour, string look = "pandan") { term.Dispose(); world.DropLines(); world.GiveTo(null); Environment.SetEnvironmentVariable("JUKE_HOUR", hour); WriteSettings(look); Open(); }
        // Shut eyes and an open mouth change how many pixels are dark. A blink is over long before a yawn.
        List<long> Yawns(int ms, string name)
        {
            const int dark = 0x15110e;
            var (all, since, still, clock) = (new List<long>(), -1L, 0, Stopwatch.StartNew());
            for (; clock.ElapsedMilliseconds < 600; Thread.Sleep(10)) still = Math.Max(still, term.Spot(dark, 14).Count);
            for (clock.Restart(); clock.ElapsedMilliseconds < ms; Thread.Sleep(10))
            {
                var same = term.Spot(dark, 14).Count == still;
                if (same) { if (since >= 0 && clock.ElapsedMilliseconds - since > 600) all.Add(clock.ElapsedMilliseconds - since); since = -1; continue; }
                if (since < 0) since = clock.ElapsedMilliseconds;
                else if (clock.ElapsedMilliseconds - since is > 800 and < 840) Shot(name + all.Count);
            }
            return all;
        }
        world.Start(world.Mixes[0], 0, "juke", true, 60_000); Thread.Sleep(1500); Never("good morning", "at night");
        for (var i = 0; i < 4; i++) { Thread.Sleep(1900); Shot("hours-night-stage" + i); }
        Key("t"); Key(" ", 800);
        var seen = Yawns(24_500, "hours-yawn"); Ok(seen.Count is >= 4 and <= 7 && seen.All(ms => ms < 2300), $"at night they yawn, one at a time: {string.Join(" ", seen)} ms");
        Key("t", 1500); Shot("hours-night-van");

        // Up on the toes, each of them with both arms in the air for more than a second.
        void Rise(string name)
        {
            See("good morning", 9000);
            int[] coats = [0xf5ead6, 0xd9a05b, 0xe9d9bd, 0xa9744a, 0xa3c76d, 0x9fb3cc], most = new int[6];
            for (var clock = Stopwatch.StartNew(); clock.ElapsedMilliseconds < 3500; Thread.Sleep(10))
            {
                if (pictures != "" && most[5] == 0) term.Dump(Path.Combine(pictures, name + ".json"));
                for (var i = 0; i < 6; i++) most[i] = Math.Max(most[i], term.Arms(coats[i], 18));
            }
            Ok(Until(() => !term.Has("good morning")), "once"); Thread.Sleep(600);
            var left = coats.Select(c => term.Arms(c, 18)).ToArray(); Ok(most.Zip(left).All(n => n.First >= n.Second + 2), $"all of them stretch: {string.Join(" ", most)} arms in the air, then {string.Join(" ", left)}");
        }
        At("7"); Rise("hours-morning"); See("coffee break");
        At("8", "sunrise"); Rise("hours-morning-sunrise");
        At("8", "nightdrive"); Thread.Sleep(5500); Shot("hours-morning-van");
        At("9", "sunrise"); See("Paused, from", 9000); Thread.Sleep(1500); Never("good morning", "at nine");
        seen = Yawns(9000, "hours-day"); Ok(seen.Count == 0, $"by day nobody yawns: {string.Join(" ", seen)} ms");
    }

    // An old juke and a newer one, each a single file as the install line brings it. The old one stands in a folder of its own.
    string One(string number) => Path.Combine(Root, "tests", "e2e", "bin", "one", number, Name);
    void PutOldOne()
    {
        (app, version) = (Path.Combine(folder, "app", Name), "0.0.1");
        Directory.CreateDirectory(Path.Combine(folder, "app")); File.Copy(One(version), app);
        Environment.SetEnvironmentVariable("JUKE_RELEASES", $"http://127.0.0.1:{world.Port}/latest");
        world.Latest = "9.9.9"; Release(File.ReadAllBytes(One("9.9.9")));
    }

    void Release(byte[] juke)
    {
        var made = new MemoryStream();
        if (Windows) { using var zip = new System.IO.Compression.ZipArchive(made, System.IO.Compression.ZipArchiveMode.Create, true); using var to = zip.CreateEntry("juke/app/juke.exe").Open(); to.Write(juke); }
        else
        {
            using var zip = new System.IO.Compression.GZipStream(made, System.IO.Compression.CompressionLevel.Fastest, true); using var tar = new System.Formats.Tar.TarWriter(zip);
            tar.WriteEntry(new System.Formats.Tar.PaxTarEntry(System.Formats.Tar.TarEntryType.RegularFile, "juke") { DataStream = new MemoryStream(juke) });
        }
        (world.Newer, world.Digest) = (made.ToArray(), Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(made.ToArray())).ToLowerInvariant());
    }

    // A newer juke: it says so once, U gets it, and whatever goes wrong the old one is there again.
    void Renew()
    {
        const string news = "juke 9.9.9 is out. Press U to update.";
        bool Is(string number) => File.ReadAllBytes(app).AsSpan().SequenceEqual(File.ReadAllBytes(One(number)));
        void Again() { Key("q"); Ok(Until(() => term.App.HasExited), "Q closes it"); term.Dispose(); world.DropLines(); Open(); See("UP NEXT", 12_000); }
        world.Start(world.Mixes[0], 0, "juke", true, 20_000);
        See(news, 5000); Shot("update-news"); Ok(world.Asked == 1, "GitHub is asked once"); Ok(Until(() => Saved().Contains("\"Latest\": \"9.9.9\"")), "and remembered");
        Key("m", 300); Never(news, "over other words"); Key("m", 300); See(news, 5000); Never("Updated to", "in the same juke");
        Again(); See(news, 5000); Ok(world.Asked == 1, "not asked again on the same day");
        Again(); See(news, 5000); Key("m", 200); Key("f", 600); Thread.Sleep(2800); See("F goes back"); Never(news, "in the immersive drive"); Key("f", 300); See(news, 4000);
        Key("\x1b", 300); for (var i = 0; i < 12 && !term.Has("/set updates"); i++) Key(Down, 80); See("Tell me"); Shot("update-settings"); Key(RightKey, 200); See("/set updates off"); Ok(Until(() => Saved().Contains("\"Updates\": false")), "it can be turned off"); Key("\x1b", 200);
        // Whatever goes wrong, the old one opens again, says why, and the music goes on.
        world.Start(world.Mixes[0], 1, "juke", true, 30_000); Thread.Sleep(400);
        void Fails(string why, string what) { Key("u"); See(why, 20_000); Ok(Is("0.0.1"), "the old juke stays: " + what); Ok(Until(() => world.Playing, 6000), "the music goes on: " + what); Ok(Directory.GetFiles(Path.GetDirectoryName(app)!).Length == 1, "nothing is left behind: " + what); Ok(!term.App.HasExited, "it is still open"); }
        var (good, sum) = (world.Newer, world.Digest);
        world.Digest = sum.Replace(sum[0], sum[0] == 'a' ? 'b' : 'a'); Fails("The new juke did not arrive whole", "another sum"); Shot("update-broken"); world.Digest = sum;
        Release([1, 2, 3]); Fails(Windows ? "The new juke could not be saved" : "The new juke", "not a program"); (world.Newer, world.Digest) = (good, sum);
        Release(File.ReadAllBytes(One("0.0.1"))); Fails("The new juke does not run on this computer", "another number"); (world.Newer, world.Digest) = (good, sum);
        world.Latest = ""; Fails("GitHub did not answer", "no answer"); world.Latest = "9.9.9";
        // And now for real.
        Key("u"); Ok(Until(() => term.Console.Contains("Getting juke 9.9.9 from GitHub") && term.Console.Contains("Done. Opening juke."), 20_000), "says what it does"); See("Updated to 9.9.9.", 20_000); Shot("update-done");
        Ok(Is("9.9.9"), "the new juke has the place of the old one"); Ok(Until(() => world.Playing, 6000), "the music goes on in the new one"); Ok(Saved().Contains("0123456789abcdef"), "the settings are kept");
        Never("Press U", "in the newest one"); Key("t", 400); Key("t", 400); Key("t", 400); Key("n", 500); See(world.Current!.Title); Key("q"); Ok(Until(() => term.App.HasExited, 6000), "one Q closes both"); Ok(term.App.ExitCode == 0, "without a complaint " + term.App.ExitCode + term.Console[^Math.Min(1500, term.Console.Length)..]);
        // Turned off it asks nobody, however long ago it was, until U.
        var before = world.Asked; term.Dispose(); world.DropLines(); File.WriteAllText(Path.Combine(folder, "data", "settings.json"), System.Text.RegularExpressions.Regex.Replace(Saved(), "\"Asked\": \"[^\"]*\"", "\"Asked\": \"2020-01-01T00:00:00Z\""));
        Open(); See("UP NEXT", 12_000); Ok(Directory.GetFiles(Path.GetDirectoryName(app)!).Length == 1, "the old file is gone at the next start");
        Thread.Sleep(800); Ok(world.Asked == before, "off is off");
        world.Latest = "9.9.8"; Key("u"); See("This is the newest juke"); Ok(world.Asked == before + 1, "U asks"); world.Latest = ""; Key("u"); See("GitHub did not answer");
    }

    void Restart()
    {
        world.Start(world.Mixes[0], 4, "juke", true, 70_000); Thread.Sleep(600);
        var pid = int.Parse(File.ReadAllText(Path.Combine(folder, "data", "soloist", "soloist.pid")));
        Key("+", 100); Key("+", 200); Ok(world.Volume == 80, "louder");
        Key("q"); Ok(Until(() => term.App.HasExited), "Q closes it"); Ok(!world.Playing, "and stops the music first");
        Ok(Until(() => { try { return Process.GetProcessById(pid).HasExited; } catch (ArgumentException) { return true; } }), "the player goes with it");
        world.DropLines(); world.GiveTo(null); world.Current = null; world.Playing = false;
        var secret = Path.Combine(folder, "data", "signin.bin"); Ok(OperatingSystem.IsWindows() ? !File.ReadAllText(secret).Contains("refresh") : File.GetUnixFileMode(secret) == (UnixFileMode.UserRead | UnixFileMode.UserWrite), "the sign-in is not readable for others");
        var built = (int days) => Environment.SetEnvironmentVariable("JUKE_BUILT", DateTime.UtcNow.AddDays(-days).ToString("yyyy-MM-dd"));
        const string line = "days old. Paste the install line to look for a newer one.";
        built(91); term.Dispose(); Open();
        See("This juke is 91 " + line, 5000); See("github.com/quoona/juke"); Shot("open-old-stage"); Thread.Sleep(2500); Ok(term.Has(line), "long enough to read it");
        See("UP NEXT", 9000); Ok(File.ReadAllText(Path.Combine(folder, "data", "soloist", "volume")) == "80", "as loud as it was");
        world.Volume = 30; world.Tell(new { type = "volume_changed", volume = 30 }); See("■ 30");
        See("No Merge on Friday"); See("PAUSED IN Late night port"); See("1:1");
        Thread.Sleep(1200); Key("-"); Ok(Until(() => world.Volume == 20), "volume before anything plays"); Key(" "); Ok(Until(() => world.Current == world.Songs[4] && world.Context!.Name == "Late night port" && world.Position > 65_000, 5000), "goes on where it stopped"); Same("after a restart"); Never("SIGNED OUT", "with the sign-in that was saved last");
        DropPlayer(); world.Mute = true; Key(Enter, 300); See("PLAYER NOT ANSWERING", 28000); world.Mute = false; world.Pair(); Ok(Until(() => !term.Has("NOT ANSWERING")), "one that answers late is welcome"); Key(" "); Ok(Until(() => world.Active == "juke" && world.Playing, 6000), "and plays");
        pid = int.Parse(File.ReadAllText(Path.Combine(folder, "data", "soloist", "soloist.pid"))); term.App.Kill(); if (!Windows) { Ok(Until(() => term.App.HasExited), "killed"); term.Dispose(); Open(); } Ok(Until(() => { try { return Process.GetProcessById(pid).HasExited; } catch (ArgumentException) { return true; } }, 8000), "the player ends when the window is closed");
        if (!Windows)
        {
            See("UP NEXT", 9000); Thread.Sleep(1200); pid = int.Parse(File.ReadAllText(Path.Combine(folder, "data", "soloist", "soloist.pid")));
            Pty.Hangup(term.App.Id); Ok(Until(() => term.App.HasExited), "juke ends with its window"); Ok(Until(() => { try { return Process.GetProcessById(pid).HasExited; } catch (ArgumentException) { return true; } }), "and the player with it");
        }
        term.Dispose(); Open(); Ok(!Until(() => term.Has(line) || term.Has("UP NEXT"), 9000) || !term.Has(line), "says it once a week");
        foreach (var look in new[] { "sunrise", "nightdrive" })
        {
            term.Dispose(); WriteSettings(look); Open(); See("This juke is 91 " + line, 5000); See("github.com/quoona/juke"); Thread.Sleep(1200); Shot("open-old-" + look);
            Key("x"); Ok(Until(() => !term.Has(line), 1000), "any key goes on, in " + look);
        }
        using (var help = Process.Start(new ProcessStartInfo(app, "help") { RedirectStandardOutput = true, CreateNoWindow = true })!) Ok(System.Text.RegularExpressions.Regex.IsMatch(help.StandardOutput.ReadToEnd(), @"^juke \d+\.\d+\.\d+\r?\n"), "juke help says its version");
        built(89); term.Dispose(); WriteSettings("pandan"); Open(); Ok(!Until(() => term.Has(line) || term.Has("UP NEXT"), 9000) || !term.Has(line), "nothing to say before 90 days");
    }

    // Started without a connection, then a limit, then signed out by Spotify.
    void Rough()
    {
        See("NO CONNECTION", 9000);
        See("Waiting for Spotify"); Key(RightKey, 200); See("Waiting for Spotify");
        var knocks = world.Knocks; Thread.Sleep(4000); Ok(world.Knocks - knocks < 8, $"asks rarely without a connection ({world.Knocks - knocks} in 4 s)");
        world.NetDown = false; See("Back online", 8000); See("LIKED 130", 9000); See("PLAYLISTS 63", 9000); See("Pandan Rain");
        world.NetDown = true; Key(LeftKey, 200); Key(Enter, 300); See("NO CONNECTION"); Never("keeps this list to itself", "when only the connection is gone");
        world.NetDown = false; See("Pandan Rain", 14000); See("Coc and the Puddles");
        world.Start(world.Mixes[0], 1, "juke"); Same("after a bad start"); Ok(Until(() => term.Images > 0), "with its cover");
        (world.Quota, world.Wait) = (true, 7); Key(Esc, 100); Key(Down, 50); Key(Enter, 300); See("SPOTIFY LIMIT"); See("Waiting for Spotify");
        knocks = world.Knocks; Thread.Sleep(3000); Ok(world.Knocks - knocks < 3, $"stops asking at the limit ({world.Knocks - knocks} in 3 s)"); world.Quota = false;
        See("Last Ferry Home", 12000); Never("SPOTIFY LIMIT", "after the wait");
        (world.Pass, world.SignInDead) = ("another", true); Key("l", 100); See("SIGNED OUT"); Ok(world.Playing, "the music goes on, signed out"); Key("n", 300); Same("skipping while signed out");
        knocks = world.Knocks; Thread.Sleep(2500); Ok(world.Knocks - knocks < 3, $"does not ask while signed out ({world.Knocks - knocks})");
        Key(Enter, 200); See("Signed in", 8000); Ok(Until(() => !term.Has("SIGNED OUT")), "signed in again"); Key("l", 300); Ok(Until(() => world.Liked.Any(s => s.Uri == world.Current!.Uri)), "and likes work");
        world.SignInDead = false; world.Pass = "third"; Key("n", 300); Same("a song later"); Key("l", 300); Ok(Until(() => world.Liked.Any(s => s.Uri == world.Current!.Uri)), "a sign-in that ran out is renewed"); Never("SIGNED OUT", "after renewing");
        world.Pass = "fourth"; world.TokenDown = true; Key("n", 1200); See("NO CONNECTION", 6000); Never("SIGNED OUT", "when only the sign-in server is ill"); Ok(world.Playing, "the music does not mind"); world.TokenDown = false; Ok(Until(() => !term.Has("NO CONNECTION"), 9000), "and that passes");
        world.Busy = 1; Key(Esc, 100); Key("\x1b[H", 40); Key(Down, 40); Key(Down, 40); Key(Enter, 100); See("Porch Light", 6000); Never("SPOTIFY LIMIT", "for a short wait");
    }

    // Not in run.sh by itself: gets the real Soloist from Spotify, as far as it goes without a key.
    void RealSoloist()
    {
        Environment.SetEnvironmentVariable("JUKE_SOLOIST_FROM", null);
        Open(); See("Two small things", 5000); Key(Enter);
        See("Get a key for the player", 8000); See("Press Enter to open the key page", 60_000);
        Thread.Sleep(500); var players = Process.GetProcessesByName("soloist").Select(p => p.Id).ToHashSet(); var starts = 0; for (var i = 0; i < 80; i++) { starts += Process.GetProcessesByName("soloist").Count(p => players.Add(p.Id)); Thread.Sleep(100); }
        Ok(starts == 0, $"does not start again and again without a key ({starts})");
        Key(Enter, 300); Ok(Until(() => term.Console.Contains("API key", StringComparison.OrdinalIgnoreCase), 5000), "Soloist asks for its key"); Thread.Sleep(500);
        Console.WriteLine(string.Join('\n', System.Text.RegularExpressions.Regex.Replace(term.Console, "\x1b\\[[0-9;?]*[A-Za-z]", "").Split('\n').Where(l => l.Trim() != "").TakeLast(6)));
        Key("\x03", 1500); Ok(!term.App.HasExited, "Ctrl+C at the key does not take juke along");
        Console.WriteLine(term.App.HasExited ? "juke is gone" : term.All);
    }

    // Not in run.sh: the real thing with the real sign-in, without playing anything. Says what happens, not what is in the lists.
    void Mine()
    {
        foreach (var name in new[] { "JUKE_DATA", "JUKE_SOLOIST", "JUKE_API", "JUKE_ACCOUNTS", "JUKE_OPEN" }) Environment.SetEnvironmentVariable(name, null);
        var (clock, port, last) = (Stopwatch.StartNew(), Path.GetFullPath(Path.Combine(app, "..", "..", "data", "soloist", "ws.port")), "");
        File.Delete(port);
        Open();
        void Note(string what) => Console.WriteLine($"{clock.ElapsedMilliseconds,6} ms  {what}");
        _ = Task.Run(async () =>
        {
            while (!File.Exists(port)) await Task.Delay(20);
            Note("ws.port is there");
            await Task.Delay(50);
            using var line = new System.Net.WebSockets.ClientWebSocket();
            await line.ConnectAsync(new Uri("ws://127.0.0.1:" + File.ReadAllText(port).Trim()), default);
            var (buffer, all) = (new byte[1 << 20], new MemoryStream());
            while (true)
            {
                var got = await line.ReceiveAsync(buffer, default);
                all.Write(buffer, 0, got.Count);
                if (!got.EndOfMessage) continue;
                var e = System.Text.Json.JsonDocument.Parse(all.ToArray()).RootElement; all.SetLength(0);
                Note("Soloist: " + string.Join(", ", e.EnumerateObject().Select(f => f.Name is "type" or "status" or "is_active" or "logged_in" or "volume" or "position" or "options" or "command" or "success" ? $"{f.Name}={f.Value.GetRawText()}" : f.Name is "upcoming" or "previous" ? $"{f.Name}[{f.Value.GetArrayLength()}]" : f.Name)));
            }
        });
        while (clock.ElapsedMilliseconds < 14_000)
        {
            var words = string.Join(" ", new[] { "PLAYER NOT PAIRED", "PLAYER STOPPED", "PLAYER HAS NO KEY", "NO CONNECTION", "SIGNED OUT", "SPOTIFY LIMIT", "WRONG CLIENT ID", "PLAYING FROM", "PAUSED IN", "UP NEXT", "Nothing playing yet" }.Where(term.Has));
            if (words != last) Note("screen: " + (last = words));
            Thread.Sleep(50);
        }
        foreach (var name in new[] { "juke", "soloist" }) foreach (var p in Process.GetProcessesByName(name)) Note($"{name}: working set {p.WorkingSet64 / 1048576} MB, private {p.PrivateMemorySize64 / 1048576} MB, {p.TotalProcessorTime.TotalMilliseconds:0} ms cpu so far");
        for (var i = 0; i < 3; i++) Key(RightKey, 100); Thread.Sleep(2000);
        if (args.Length > 1) Key(args[1], 700);
        foreach (var row in term.All.Split('\n').Where(l => l.Contains("VOL ") || l.Contains("SHUFFLE"))) Note("row: " + System.Text.RegularExpressions.Regex.Replace(row, "[ ■]+", " ").Trim());
        foreach (var row in term.All.Split('\n').SkipWhile(l => !l.Contains("UP NEXT")).Skip(1).Take(8)) Note("devices: " + string.Join("", row.Skip(30)).Trim().Replace("▀", ""));
        Note("album art " + term.ArtShown(3, 2, 22, 11));
        Key("q"); Ok(Until(() => term.App.HasExited, 4000), "Q closes it"); Note("closed");
        Thread.Sleep(500); Note("soloist left: " + Process.GetProcessesByName("soloist").Length);
    }

    void Cost()
    {
        world.Start(world.Mixes[0], 0, "juke"); Thread.Sleep(3000);
        void Measure(string what, int seconds)
        {
            term.App.Refresh();
            var (cpu, bytes, clock) = (term.App.TotalProcessorTime, term.Received, Stopwatch.StartNew());
            Thread.Sleep(seconds * 1000);
            term.App.Refresh();
            Console.WriteLine($"{what,-22} cpu {(term.App.TotalProcessorTime - cpu).TotalMilliseconds / clock.ElapsedMilliseconds * 100,5:0.0}% of one core, working set {term.App.WorkingSet64 / 1048576} MB, private {term.App.PrivateMemorySize64 / 1048576} MB, {(term.Received - bytes) / 1024 / seconds} KB/s to the terminal");
        }
        foreach (var look in new[] { "stage", "sunrise", "nightdrive" }) { Measure(look + ", playing", 8); Key(" ", 2500); Measure(look + ", paused", 5); Key(" ", 200); Key("m", 2500); Measure(look + ", crew hidden", 5); Key("m"); Key("t", 2500); }
    }

    void Asleep()
    {
        world.Start(world.Mixes[0], 0, "juke"); Thread.Sleep(3000);
        Key(" ", 1000); Thread.Sleep(302_000); See("dozed off"); Shot("asleep");
        var (cpu, clock) = (term.App.TotalProcessorTime, Stopwatch.StartNew());
        Thread.Sleep(20_000); term.App.Refresh();
        Console.WriteLine($"asleep: cpu {(term.App.TotalProcessorTime - cpu).TotalMilliseconds / clock.ElapsedMilliseconds * 100:0.0}% of one core, {term.App.WorkingSet64 / 1048576} MB, {world.Calls.Count} calls");
        Key(" ", 300); Ok(world.Playing, "space wakes them"); Shot("awake");
    }
}
