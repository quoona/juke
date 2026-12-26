using System.Collections.Concurrent;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text.Json;

namespace Juke;

// The window: what it knows, its clock and its loop. What keys do is in Keys.cs, talking to Spotify is in Remote.cs.
public partial class App
{
    enum Scene { Welcome, Login, Player, Pick, Offer, Open, Main }

    record Row(string Left, string Mid, string Right, string Command, Action Go, Track? Track = null, bool Live = false);
    record Bad(string What, string Help);
    record struct Carry(int From, int To, double At);

    readonly Screen screen = new();
    readonly Stopwatch clock = Stopwatch.StartNew();
    readonly ConcurrentQueue<Action> posts = new();
    readonly AutoResetEvent wake = new(false);
    readonly Settings settings = Store.Load();
    Music music = new();
    // Only for the choice of a look: with nothing playing there would be little to see.
    readonly Music sample = new() { Track = new("", "A song goes here", "The artist", "The album", "", 200_000, ""), ContextName = "one of your playlists" };
    readonly Spotify spotify = new();
    readonly Soloist soloist;
    int guide; // It walks you in: your favourite, or another one for each opening.

    Theme theme;
    Scene scene;
    double now, sceneStart, loaded, loadedAt = Never;
    int age; // In days, when it is time to say so.
    bool quit, signedOut, moving; // moving: the page itself slides, so no album art for now.
    string title = "";

    // The list.
    static readonly string[] Tabs = ["Up next", "Playlists", "Liked", "Search", "Devices"];
    int tab = 1, row, listRoom = 10;
    readonly List<Playlist> playlists = [];
    int playlistTotal = -1;
    bool playlistsLoading;
    Playlist? opened;
    int openedRow;
    Shelf shelf = new();
    readonly Shelf likes = new();
    string query = "", found = "";
    List<Track>? results;
    double searchAt = double.MaxValue;
    bool typing, eager;
    List<Device> devices = [];

    // The small acts.
    double changed = Never, stopped, swapAt = Never, arrived = Never, mixAt = Never, heartAt = Never, hushAt = Never, woke = Never, pokedAt = Never, offAt = Never, noticeAt = Never, soloAt;
    bool wasOut, wentBack, rewind, heartUp, help;
    double oldAt, shown, road;
    int thrower, poked, solo = -1;
    (int X, int Y) pokedSpot;
    Track? before;
    Carry? carry;
    string notice = "", setupNote = "", playerNote = "", clientId = "";
    bool dashboardOpen, cameBack; // cameBack: from the browser, without a sign-in.
    bool helping;
    double pairedAt = Never;

    public App()
    {
        soloist = new Soloist(Post);
        seats = oldSeats = home;
        theme = Array.Find(Theme.All, t => t.Name == settings.Look) ?? Theme.Pandan;
        guide = Favourite >= 0 ? Favourite : Random.Shared.Next(6);
        Reseat(Never);
        if (Levels.Contains(settings.Loudness)) soloist.Loudness = settings.Loudness;
        spotify.ClientId = clientId = settings.ClientId;
        if (settings.LastTrack != null) (music.Track, music.ContextUri, music.ContextName, music.Position) = (settings.LastTrack, settings.LastContext, settings.LastContextName, settings.LastPosition);
        soloist.Volume = music.Volume = settings.Volume;
        shown = music.Share;
        if (NoApp) tab = 0;
    }

    // ---- state in words

    bool Roomy => W >= 96 && H >= 30;
    bool Crew => immersed || settings.Crew && W >= 110 && H >= (Night ? 36 : 33);
    // Without a connection it has nothing to say, and that is not its fault.
    bool PlayerDown => elsewhere == null && soloist.Health is not (Health.Starting or Health.Ready) && !(netDown && soloist.Health == Health.Silent);
    // No connection only stops the show when it stops the sound.
    bool Offline => scene == Scene.Main && (PlayerDown || netDown && (!soloist.Here || waitingSince != Never && now - waitingSince > 1500));
    bool Still => !music.Playing || Offline;
    bool Asleep => !music.Playing && !Offline && now - stopped - (Resting ? BreakLength : 0) > Doze;
    bool Looking => tab == 3 && query.Trim() != "" && results == null;
    // The player makes the music by itself. Only the lists, search, likes and other devices need the user's own app at Spotify, and that can wait.
    bool NoApp => settings.ClientId == "";
    bool SignedOut => !NoApp && !spotify.SignedIn;
    bool Setup => scene is Scene.Welcome or Scene.Login or Scene.Player or Scene.Offer;
    bool Sound => soloist.Here && music.Playing && !music.Waiting;
    int NoticeWidth => now - noticeAt < noticeTime || notice != "" && notice == Why ? Screen.Width(notice) : 0;
    // The last thing a stopped player complained about. It stays in the bottom line until it runs again.
    string Why => PlayerDown && soloist.Health == Health.Stopped ? soloist.LastWords.Split('\n').LastOrDefault(line => line.Contains("error", StringComparison.OrdinalIgnoreCase))?.Tidy() ?? "" : "";
    string DeviceWords => elsewhere?.Name ?? "this " + Store.Computer;
    string FromName => music.ContextName != "" ? music.ContextName : music.Track.Album != "" ? music.Track.Album : "Spotify";
    bool IsCurrent(Device d) => elsewhere != null ? d.Id == elsewhere.Id : d.Name == Soloist.DeviceName && soloist.Here;

    void Say(string words, double time = 2500)
    {
        // What stays longer comes back when something else had to be said in between.
        if (noticeTime > 2500 && now - noticeAt < 6000 && notice != words) tell.Insert(0, notice);
        (notice, noticeAt, noticeTime) = (words, now, time);
    }

    readonly List<string> tell = []; // Said for ten seconds each, once there is a line for it.
    double noticeTime = 2500;

    // What the top line says when something is wrong, and the one key that helps.
    Bad? Trouble()
    {
        if (PlayerDown && soloist.Fetching is { } share) return new("GETTING THE PLAYER", $"from Spotify, {share} %");
        if (PlayerDown) switch (soloist.Health)
        {
            case Health.Missing: return new("PLAYER MISSING", "Enter gets it from Spotify");
            case Health.NoKey: return new("PLAYER HAS NO KEY", "K to paste your Soloist key");
            case Health.Unpaired: return new("PLAYER NOT PAIRED", "on your phone, in Spotify, pick the device juke");
            case Health.Expired: return new("PLAYER TOO OLD", "Enter gets the new one from Spotify");
            case Health.Silent: return new("PLAYER NOT ANSWERING", "Enter starts it again");
            default: return new("PLAYER STOPPED", "Enter starts it again");
        }
        if (netDown) return new("NO CONNECTION", asking ? "trying now" : $"next try in {Math.Max(1, (int)Math.Ceiling((tryAt - now) / 1000))} s, Enter now");
        if (signingIn != null) return new("SIGNED OUT", "sign in in your browser");
        if (wrongKey) return new("WRONG CLIENT ID", "Enter to type it again");
        if (SignedOut) return new("SIGNED OUT", "Enter opens the browser");
        return spotify.BlockedUntil is { } until ? new("SPOTIFY LIMIT", $"lists and search are back at {until:HH:mm}") : null;
    }

    // ---- the loop

    void Post(Action act) { posts.Enqueue(act); wake.Set(); }

    // True when the account on this computer is to be forgotten.
    public bool Run()
    {
        Listen();
        scene = !settings.PlayerReady ? Scene.Welcome : SignedOut ? Scene.Login : settings.Look == "" ? Scene.Pick : Scene.Open;
        // When GitHub was asked lately, it is known whether there is a newer one.
        if (scene == Scene.Open && Store.Age >= 90 && DateTime.UtcNow - settings.Asked > TimeSpan.FromDays(30) && DateTime.UtcNow - settings.AgeSaid > TimeSpan.FromDays(7)) age = Store.Age;
        soloist.KeepTrying = Setup;
        startPlay = (settings.PlayAtStart || PlayOn) && scene == Scene.Open;
        News();
        sample.Position = 60_000;
        sample.Play(true);
        _ = Task.Run(soloist.RunAsync);
        if (scene is Scene.Open or Scene.Pick) FirstLoad();
        HoldKeys();
        using var hangup = Mac.On ? PosixSignalRegistration.Create(PosixSignal.SIGHUP, End) : null;
        using var term = Mac.On ? PosixSignalRegistration.Create(PosixSignal.SIGTERM, End) : null;
        // Ctrl+C while Soloist asks for its key is meant for Soloist.
        using var interrupt = Mac.On ? PosixSignalRegistration.Create(PosixSignal.SIGINT, signal => signal.Cancel = true) : null;
        (Mac.Arrived, Mac.Hung) = (() => wake.Set(), () => Post(() => quit = true));
        Screen.Open();
        if (Wish is { } wish) Screen.Wish(wish.W, wish.H, wish.Exactly);
        try
        {
            while (!quit)
            {
                now = clock.Elapsed.TotalMilliseconds;
                while (posts.TryDequeue(out var act)) act();
                while (!quit && (held ?? Screen.Next()) is { } input)
                {
                    held = null;
                    if (!input.IsKey) OnMouse(input);
                    else if (Screen.Key() is { } pressed) OnKey(pressed);
                }
                var real = music;
                if (scene == Scene.Pick && !music.Playing) music = sample;
                Advance();
                Draw();
                music = real;
                Wait(Pace());
            }
        }
        finally
        {
            Remember();
            media?.Dispose();
            soloist.Close();
            Screen.Close();
        }
        return signedOut;

        // The terminal is closing: the player must not go on without a window.
        void End(PosixSignalContext signal) { signal.Cancel = true; Post(() => quit = true); }
    }

    public (int W, int H, bool Exactly)? Wish;
    public string Told = ""; // What there is to say at the start.
    public bool PlayOn, Renew; // Renew: closed to get the newer juke.

    Screen.Input? held;

    // Sleeps until the next picture is due, a key is pressed or news comes in.
    void Wait(int length)
    {
        var until = clock.ElapsedMilliseconds + length;
        while (posts.IsEmpty && until - clock.ElapsedMilliseconds is > 0 and var left)
        {
            if (Mac.On) { if ((held = Screen.Next()) != null) return; wake.WaitOne((int)left); continue; }
            if (WaitForMultipleObjects(2, [Screen.InputHandle, wake.SafeWaitHandle.DangerousGetHandle()], false, (int)left) == 0 && (held = Screen.Next()) != null) return;
        }
    }

    [DllImport("kernel32.dll")] static extern int WaitForMultipleObjects(int count, nint[] handles, bool all, int milliseconds);

    // Only as many pictures as there is to see.
    int Pace()
    {
        var latest = Math.Max(Math.Max(Math.Max(swapAt, arrived), Math.Max(changed, stopped)), Math.Max(Math.Max(heartAt, mixAt), Math.Max(Math.Max(woke, pokedAt), offAt)));
        if (scene == Scene.Open || solo >= 0 || Rising || carry != null || Looking || now - latest < 1600 || Math.Abs(music.Share - shown) > 0.004) return 33;
        if (typing || Setup) return 100;
        if (!Roomy || !Crew) return music.Playing ? 200 : 400;
        return Offline ? 80 : music.Playing ? Night ? 90 : 75 : Asleep ? 350 : (int)Math.Clamp(NextWink + 1, 15, 200);
    }

    // ---- a newer juke

    void News()
    {
        var known = settings.Ran == Store.Version;
        settings.Ran = Store.Version;
        if (scene != Scene.Open) return;
        if (Told != "") tell.Add(Told);
        // What is best in this one, for whoever comes from an older one.
        else if (!known) tell.Add($"Updated to {Store.Version}." + (Store.Version == "0.6.0" ? " F opens immersive mode." : ""));
        if (!Update.Here || !settings.Updates) return;
        if (DateTime.UtcNow - settings.Asked > TimeSpan.FromDays(1)) LookForNewer(false);
        else if (Update.IsNewer(settings.Latest)) tell.Add(NewerWords);
    }

    string NewerWords => $"juke {settings.Latest} is out. Press U to update.";

    // By itself at most once a day, and then it says nothing when there is nothing new.
    void LookForNewer(bool asked) => Task.Run(async () =>
    {
        var latest = await Update.Ask();
        Post(() =>
        {
            if (latest == null) { if (asked) Say("GitHub did not answer"); return; }
            (settings.Asked, settings.Latest) = (DateTime.UtcNow, latest);
            Remember();
            if (Update.IsNewer(latest)) tell.Add(NewerWords); else if (asked) Say("This is the newest juke");
        });
    });

    void GetNewer()
    {
        if (!Update.Here) return;
        if (!Update.IsNewer(settings.Latest)) { Say("Looking for a newer juke"); LookForNewer(true); return; }
        (PlayOn, Renew) = (soloist.Here && music.Playing, true);
        Leave();
    }

    double last;

    void Advance()
    {
        var step = Math.Clamp(now - last, 0, 200);
        last = now;
        moving = false;
        if (scene == Scene.Open) AdvanceOpening(step);
        if (scene == Scene.Player) AdvancePlayer();
        if (scene is Scene.Main or Scene.Pick)
        {
            Keep();
            if (tell.Count > 0 && scene == Scene.Main && !immersed && !help && now - noticeAt > noticeTime) { var words = tell[0]; tell.RemoveAt(0); Say(words, 10_000); }
            if (!Still) road += step * 0.011; else if (immersed) RollOut(step);
        }
        if (Offline != wasOffline)
        {
            wasOffline = Offline;
            if (wasOffline) { offAt = now; if (Why != "") Say(Why); }
            else if (scene == Scene.Main) woke = changed = now;
        }
        // The van and the sun glide to where the song is, so going back is something to see.
        var gap = music.Share - shown;
        if (Math.Abs(gap) < 0.004) shown += gap;
        else
        {
            shown += gap * (1 - Math.Exp(-step / (gap < 0 ? 330 : 150)));
            if (gap < 0) road -= step * 0.03;
        }
        if (carry is { } way && now - way.At > Move) carry = null;
    }

    bool wasOffline;

    // As fast as Spotify answers, but the opening gets its two seconds, and after eight it goes on without waiting. Words about the age need four.
    void AdvanceOpening(double step)
    {
        if (loadedAt != Never) return;
        var ready = 1 + (soloist.Health is Health.Starting ? 0 : 1) + (playlistsLoading ? 0 : 1) + (firstLook ? 1 : 0);
        var goal = now - sceneStart > 8000 ? 1 : Math.Min((now - sceneStart) / 2150, ready / 4.0 + 0.001);
        loaded = Math.Min(1, loaded + Math.Clamp(goal - loaded, 0, step / 700));
        if (loaded >= 1 && (age == 0 || !Roomy || now - sceneStart > 4000)) loadedAt = now;
        if (age == 0 || !Roomy || settings.AgeSaid > DateTime.UtcNow.AddDays(-7)) return;
        settings.AgeSaid = DateTime.UtcNow;
        Remember();
    }

    // Spotify does the last thing, so nobody has to press anything here. It goes on when there is music, and after long enough to read that it worked.
    void AdvancePlayer()
    {
        if (!Sound) pairedAt = Never;
        else if (pairedAt == Never) pairedAt = now;
        else if (now - pairedAt > 2200) PlayerDone();
    }

    void Go(Scene next) => (scene, sceneStart) = (next, now);

    void Draw()
    {
        screen.Begin(theme.Bg);
        spots.Clear();
        crewSpots.Clear();
        if (immersed && !Roomy) Surface();
        if (scene == Scene.Offer && !SetupFits) Go(Scene.Main);
        if (Setup) DrawSetup();
        else if (!Roomy) { if (scene == Scene.Pick) AfterLook(); if (scene == Scene.Open) Go(Scene.Main); DrawMini(); }
        else if (scene == Scene.Open) DrawOpening();
        else if (scene == Scene.Pick) DrawPick();
        else { DrawMain(); if (solo >= 0) DrawSolo(); else if (help) DrawHelp(); }
        screen.Flush();
        var words = scene != Scene.Main ? "juke" : $"{(PlayerDown ? "Player stopped - " : netDown ? "No connection - " : music.Playing ? "▶ " : "Ⅱ ")}{music.Track.Title} - {music.Track.Artist}";
        if (words != title) Screen.Title(title = words);
    }

    void DrawMain()
    {
        if (immersed) { DrawImmersive(); return; }
        if (Night) DrawTrip(); else if (theme == Theme.Pandan) DrawPandan(); else DrawSunrise();
        HeartAct();
    }

    // The next start picks up here.
    void Remember()
    {
        if (music.Track != Track.None) (settings.LastTrack, settings.LastContext, settings.LastContextName, settings.LastPosition) = (music.Track, music.ContextUri, music.ContextName, music.Position);
        if (elsewhere == null) soloist.Volume = settings.Volume = music.Volume;
        try { Store.Save(settings); } catch (Exception problem) when (problem is IOException or UnauthorizedAccessException) { }
    }

    // ---- album art

    string coverUrl = "";
    byte[]? coverFile;
    double coverAgain = double.MaxValue; // When to ask for it once more.
    (string Url, int Cells, int Bg) coverKey;
    byte[]? coverCode;
    readonly Dictionary<string, int> tones = [];

    // The colour of its cover. Without one, each album gets its own.
    int ToneOf(Track track) => track.CoverUrl == "" ? track.Tone : tones.GetValueOrDefault(track.CoverUrl, Cover.Plain);

    byte[]? CoverFor(int cells)
    {
        var url = music.Track.CoverUrl;
        if (url != coverUrl || now > coverAgain)
        {
            (coverUrl, coverFile, coverAgain) = (url, null, double.MaxValue);
            if (url != "") Ask(() => spotify.Download(url), file => { if (coverUrl == url) coverFile = file; }, _ => { tones.TryAdd(url, music.Track.Tone); if (coverUrl == url) coverAgain = now + 8000; });
        }
        // The cover lies on the panel in the night drive, on the bare window in the others.
        var key = (url, cells, immersed ? Road : Night ? Paper : theme.Bg);
        if (coverFile != null && key != coverKey)
        {
            (coverKey, coverCode) = (key, null);
            var file = coverFile;
            Ask(() => Task.Run(() => Cover.Encode(file, cells, key.Item3)), done => { tones[url] = done.Tone; if (coverKey == key) coverCode = done.Code.Length > 0 ? done.Code : null; }, _ => { });
        }
        return key == coverKey ? coverCode : null;
    }

    // ---- the rows of the open tab: what each says and what Enter does

    string CountOf(int i) => i switch
    {
        1 when playlistTotal >= 0 => $" {playlistTotal}", 2 when likes.Total >= 0 => $" {likes.Total}", 4 when devices.Count > 0 => $" {devices.Count}", _ => ""
    };

    int RowCount => tab switch
    {
        0 => music.Queue.Count, 1 => opened == null ? playlists.Count : shelf.Closed ? 1 : shelf.Tracks.Count, 2 => likes.Tracks.Count, 3 => query.Trim() == "" ? 0 : results?.Count ?? 0, _ => devices.Count
    };

    Row RowAt(int i)
    {
        switch (tab)
        {
            case 0:
                var next = music.Queue[i];
                return Song(next.Track, () => PlayQueued(i)) with { Right = (next.ByHand ? "queued " : "") + Clock(next.Track.Ms), Live = false };
            case 1 when opened == null:
                var list = playlists[i];
                return new Row(list.Name, music.ContextUri == list.Uri ? "playing" : "", list.BySpotify ? "by Spotify" : list.Count == 1 ? "1 song" : $"{list.Count} songs", "/open " + list.Name, () => OpenList(list), null, music.ContextUri == list.Uri);
            case 1 when shelf.Closed:
                return new Row("Play it from the start", "Spotify keeps this list to itself", "", "/play " + opened!.Name, () => PlayList(opened));
            case 1:
                return Song(shelf.Tracks[i], () => PlaySong(shelf.Tracks[i], opened!.Uri, opened.Name));
            case 2:
                return Song(likes.Tracks[i], () => PlaySong(likes.Tracks[i], "", "Liked songs", likes.Tracks.Skip(i).Take(100)));
            case 3:
                return Song(results![i], () => PlaySong(results[i], results[i].AlbumUri, results[i].Album));
            default:
                var device = devices[i];
                var at = carry is { } way ? i == way.To ? "moving here" : "" : IsCurrent(device) ? "playing here" : "";
                return new Row(device.Name == Soloist.DeviceName ? "This " + Store.Computer : device.Name, device.Name == Soloist.DeviceName ? "juke" : device.Kind, at, "/device " + device.Name, () => MoveTo(i), null, IsCurrent(device));
        }
        Row Song(Track t, Action go) => new(t.Title, t.Artist, Clock(t.Ms), "/play " + t.Title, go, t, t.Uri == music.Track.Uri);
    }

    string LoadingWords => CanAsk && spotify.BlockedUntil == null ? "Getting them..." : "Waiting for Spotify";
    string EmptyWords => tab switch
    {
        1 when (opened == null ? playlistTotal : shelf.Total) < 0 => LoadingWords,
        2 when likes.Total < 0 => LoadingWords,
        3 => query.Trim() == "" ? "Type a song or an artist" : "Nothing found for " + query, _ => "Nothing here yet"
    };
}
