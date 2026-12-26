namespace Juke;

// The first start, and what lies on top of the main window: help, a solo, the small window.
public partial class App
{
    void DrawMini()
    {
        screen.DropImages();
        if (W < 40 || H < 9) { Text(0, 0, Cut(music.Track.Title, W), theme.Text, true); Text(0, 1, Cut(music.Track.Artist, W), theme.Dim); return; }
        if (Night) { MiniTrip(); return; }
        var x = settings.Crew ? 20 : 2;
        var w = W - x - 2 & ~1;
        if (settings.Crew) { Member(Sprites.Ga, 10, 14); Block(3, 14, 14, 1, theme.Line); }
        Text(x, 1, Cut(music.Track.Title, w - 9), theme.Text, true);
        Text(x, 2, Cut(music.Track.Artist, w - 9), theme.Dim);
        Mark(x + w, 1, 6, theme.Bg);
        var lit = music.Share * w;
        if (theme == Theme.Pandan) for (var i = 0; i < w / 2; i++) Text(x + i * 2, 4, "■", i < (int)(lit / 2) ? theme.Accent : Mix(theme.Line, theme.Dim, 0.3));
        else { Rule(x, 4, w, theme.Line); Rule(x, 4, (int)lit, theme.Accent); }
        SeekBar(x, 4, w, 1, x, w);
        Text(x, 5, Clock(music.Position), theme.Text);
        Right(x + w, 5, Clock(music.Track.Ms), theme.Dim);
        MiniLine(x, 7, w);
    }

    // Trouble has to fit in here too.
    void MiniLine(int x, int y, int w)
    {
        if (Trouble() is { } bad) { Text(x, y, Cut($"{bad.What}, {bad.Help}", w), theme.Alert); return; }
        if (NoticeWidth > 0) { Text(x, y, Cut(notice, w), theme.Accent); return; }
        var keys = $"{(music.Playing ? "Space pause" : "Space play")}   {(Resting ? CoffeeWords : "N next")}";
        if (Night) { Text(x, y, Clock(music.Position), theme.Text); Center(y, keys, theme.Dim); Right(x + w, y, Clock(music.Track.Ms), theme.Dim); }
        else { Text(x, y, keys, theme.Dim); Right(x + w, y, liked == true ? "♥" : "♡", LikeColor); }
    }

    void SoloWords()
    {
        Center(H - 3, $"{Sprites.Names[solo]} on {Sprites.Plays[solo]}", theme.Text, true);
        Center(H - 2, "← → the others   Esc back", theme.Dim);
    }

    void DrawSolo()
    {
        crewSpots.Clear();
        spots.Clear();
        screen.DropImages();
        if (Night) { SoloTrip(); return; }
        Block(0, 0, W, H * 2, theme.Bg);
        var k = Ease((now - soloAt) / 420);
        if (theme == Theme.Pandan) for (var i = 0; i < 90; i++)
        {
            var (x, y) = (i * 0.6180339 % 1, i * 0.7548777 % 1);
            Text(x * W, (int)(y * H), i % 4 == 0 ? "•" : "·", i % 6 == 0 && (Tick(1500) + (int)(x * 10)) % 2 == 1 ? theme.Line : 0x4a4038);
        }
        var (scale, feet) = (Math.Max(1, R((H * 2 - 16) / 13 * k)), H * 2 - 9);
        for (var py = 0; py < feet; py++) Block(W / 2.0 - 8 - py * 0.55, py, 16 + py * 1.1, 1, Mix(theme.Bg, theme == Theme.Pandan ? ToneOf(music.Track) : 0xe8943f, 0.16 * k));
        Block(W / 2.0 - 9, 0, 18, 1, theme.Dim);
        if (music.Playing) Play(solo, W / 2.0, feet, scale); else Rest(solo, W / 2.0, feet, scale);
        Block(W / 2.0 - 40, feet, 80, 1, theme.Line);
        if (music.Playing) { Notes(W / 2.0 - 48, feet - 26, theme.Warn, 1, 2, 14); Notes(W / 2.0 + 40, feet - 30, theme.Accent, 2, 2, 14); }
        SoloWords();
    }

    static readonly (string Keys, string Words)[] Help = [("Space", "play or pause"), ("N   B", "next, back"), (",   .", "15 seconds back, forward"), ("+   -", "volume"), ("S   R", "shuffle, repeat"), ("L", "like or unlike"),
        ("A", "add the marked song to the queue"), ("/", "search"), ("← →", "tabs"), ("↑ ↓  PgUp PgDn", "move in the list"), ("Enter", "play or open what is marked"), ("F", "immersive: only the night drive"), ("M", "hide or show the crew"), ("Double-click", "one of the crew, for a solo"), ("T", "another look"), ("U", "get the newer juke, if there is one"), ("O", "open this song in Spotify"), ("Esc", "settings"), ("Q", "pause and quit")];

    void DrawHelp()
    {
        spots.Clear();
        const int w = 58;
        var covers = Screen.Takes != Screen.Art.None ? "" : Mac.On ? "Covers show in iTerm2, Ghostty, Kitty and WezTerm" : "Covers show in Windows Terminal 1.22 or newer";
        var h = Help.Length + (covers == "" ? 5 : 7);
        // Beside the album art: nothing may lie on that. The looks where there is no such place leave the art out.
        var (x, y) = (Math.Max(31, (W - w) / 2), (H - h) / 2);
        Block(x - 1, y * 2 - 1, w + 2, h * 2 + 2, theme.Bg);
        Block(x, y * 2, w, h * 2, theme.Accent);
        Block(x + 1, y * 2 + 1, w - 2, h * 2 - 2, Mix(theme.Bg, 0, 0.35));
        Text(x + 4, y + 1, "All keys", theme.Text, true);
        Right(x + w - 4, y + 1, "any key closes this", theme.Dim);
        for (var i = 0; i < Help.Length; i++) { Text(x + 4, y + 3 + i, Help[i].Keys, theme.Accent); Text(x + 21, y + 3 + i, Help[i].Words, theme.Text); }
        Text(x + 4, y + 4 + Help.Length, covers, theme.Dim);
    }

    // ---- setup

    const string Terms = "https://github.com/quoona/juke/blob/main/TERMS.md", Dashboard = "https://developer.spotify.com/dashboard", KeyPage = Dashboard + "/soloist", Redirect = "http://127.0.0.1:8888/callback";
    static readonly string Paste = Mac.On ? "Cmd+V" : "Ctrl+V";
    const int KeyRows = 6; // The strip where Soloist asks for its key.

    // Two things to do, then there is music. The app at Spotify is offered after that, and by the tabs that need it.
    static readonly string[] Things = ["The key", "Your Spotify"];

    // While the player starts, the page stays where it was.
    int playerPage = 1;
    int SetupPage => scene switch
    {
        Scene.Welcome => 0, Scene.Offer => 3, Scene.Login => 4,
        _ => playerPage = soloist.Health switch { Health.Missing or Health.Expired or Health.NoKey => 1, Health.Unpaired or Health.Ready => 2, _ => playerPage }
    };

    int left, top; // Where the words of the setup start.

    bool SetupFits => W >= 80 && H >= 22;

    void DrawSetup(bool pasting = false)
    {
        if (!SetupFits) { Text(0, 0, Cut(pasting ? "Paste the Soloist key, then press Enter" : "The setup needs a larger window", W), theme.Text); return; }
        var page = pasting ? 1 : SetupPage;
        (left, top) = (Math.Max(2, (W - 84) / 2), H < 32 ? 1 : 10 + (H - 32) / 4);
        if (H >= 32) Waiting(page, page == 2 && soloist.Health == Health.Ready ? 2 : Math.Clamp(page - 1, 0, 2));
        var room = left + 88 <= W; // For a picture beside the words.
        if (page == 0) WelcomePage(); else if (page == 1) KeyPageOf(room, pasting); else if (page == 2) TapPage(room); else if (page == 3) OfferPage(room); else AppPage(room);
    }

    // The crew waits in the dark, only the toad is up already. It hops at every key, and the others peek.
    // Each thing that is done brings three of them into the light.
    void Waiting(int page, int done)
    {
        for (var i = 0; i < W; i++) Block(i, 0, 1, i % 6 < 4 ? 3 : 2, Mix(theme.Drape, 0, Fold(i)));
        var x = left - 6;
        Block(x + 3, 14, 90, 1, theme.Line);
        for (var who = 0; who < 6; who++)
        {
            var at = x + 11 + who * 15;
            if (who >= done * 3 && who != Sprites.Coc) { Shadow(Sprites.Bare[who], at - 5); continue; }
            if (done == 0) for (var y = 4; y < 14; y++) for (var i = -4 - y / 4; i < 4 + y / 4; i++) screen.Glow(at + i, y, theme.Warn, 0.22);
            Block(at - 6, 14, 12, 1, Mix(theme.Bg, theme.Warn, 0.5));
            Bare(who, at, 14 - Beat(who) % 2 - Hop(who));
        }
        for (var i = 0; i < 2 && page < 4; i++)
        {
            var words = (i < done ? "✓ " : i + 1 + " ") + Things[i];
            Text(x + 26 + i * 45 - words.Length / 2.0, 8, words, i < done ? theme.Accent : i == page - 1 ? theme.Text : theme.Dim, i == page - 1);
        }

        void Shadow(string[] rows, int left)
        {
            for (var r = 0; r < rows.Length; r++)
                for (var c = 0; c < rows[r].Length; c++)
                    if (rows[r][c] != '.') screen.Pixel(left + c, 6 + r, now - pokedAt < 1500 && rows[r][c] == 'K' && r < 7 && rows[r + 1][c] == 'K' ? theme.Text : Mix(theme.Bg, theme.Dim, 0.3));
        }
    }

    void Heading(string title, params string[] why)
    {
        Text(left, top, title, theme.Text, true);
        for (var i = 0; i < why.Length; i++) Text(left, top + 1 + i, why[i], theme.Dim);
    }

    // Done, to do now, or later.
    void Todo(int y, int number, string words, int at)
    {
        Text(left, top + y, number < at ? "✓" : number.ToString(), number <= at ? theme.Accent : theme.Dim);
        Text(left + 3, top + y, words, number < at ? theme.Dim : number == at ? theme.Text : Mix(theme.Dim, theme.Text, 0.5));
    }

    void Status((string Words, int Color, string Hint) state, int y = 15)
    {
        Text(left, top + y, Cut(state.Words, W - left - 1), state.Color);
        Text(left, top + y + 1, Cut(state.Hint, W - left - 1), theme.Dim);
    }

    // The keys that work, and how far the player is.
    void Bar(string keys, bool player = true)
    {
        var (rows, y) = H < 32 ? (1, H - 1) : (3, H - 2);
        Block(0, (H - rows) * 2, W, rows * 2, theme.Line);
        Text(left, y, keys, theme.Text, false, theme.Line);
        if (!player) return;
        if (scene is Scene.Offer or Scene.Login)
        {
            var song = Cut($"▶ {music.Track.Title}, {music.Track.Artist}", 40);
            if (music.Playing) Text(W - left - Screen.Width(song), y, song, theme.Accent, false, theme.Line);
            return;
        }
        var (words, color) = soloist.Fetching is { } share ? ($"{Dots(now)} Getting the player, {share} %", theme.Dim)
            : playerNote != "" ? ("The player did not come", theme.Alert)
            : soloist.Health is Health.Missing or Health.Expired ? ("", theme.Dim) : ("✓ Player is here", theme.Accent);
        Text(W - left - Screen.Width(words), y, words, color, false, theme.Line);
    }

    void WelcomePage()
    {
        Heading("Two small things, then music", "juke is the remote. Spotify's own player makes the sound, and Spotify wants", "two things from you before it plays. Only this once.");
        (string What, string Why)[] things = [("A key", "lets the player run on your Premium account"), ("Your Spotify", "tells the player whose music to play")];
        for (var i = 0; i < 2; i++)
        {
            Text(left, top + 4 + i * 2, (i + 1).ToString(), theme.Accent);
            Text(left + 3, top + 4 + i * 2, things[i].What, theme.Text, true);
            Text(left + 19, top + 4 + i * 2, things[i].Why, theme.Text);
        }
        Text(left + 3, top + 8, "Later", theme.Dim);
        Text(left + 19, top + 8, "your playlists, likes and search, when you want them", theme.Dim);
        Text(left, top + 11, "Have ready", theme.Warn);
        Text(left + 19, top + 11, "Spotify Premium", theme.Text);
        Text(left + 19, top + 12, Store.HasSpotify ? "Spotify on this computer, where you are signed in" : "Spotify on your phone, on the same Wi-Fi as this computer", theme.Text);
        Status(("Press Enter to start.", theme.Accent, "juke gets the player from Spotify meanwhile, about 10 MB."));
        Text(left, top + 17, "Enter also says yes to juke's terms and privacy. T opens them.", theme.Dim);
        Bar("Enter start    T terms and privacy    Q quit", false);
    }

    void OfferPage(bool room)
    {
        if (!settings.Offered) { settings.Offered = true; Remember(); }
        Heading("Want to pick the next song here?", (music.Playing ? "Your music is on. " : "") + "One form at Spotify, and juke has");
        (string What, string Why)[] things = [("Search", "any song or artist"), ("Your likes", "and L to like the song you hear"), ("Your playlists", "all of them, in one list")];
        for (var i = 0; i < things.Length; i++)
        {
            Text(left, top + 3 + i * 2, things[i].What, theme.Text, true);
            Text(left + 18, top + 3 + i * 2, things[i].Why, theme.Text);
        }
        Text(left, top + 10, "The form is on the site where you made the key.", theme.Dim);
        if (music.Playing) Text(left, top + 11, "The music goes on while you fill it in.", theme.Dim);
        if (room && music.Track != Track.None)
        {
            CoverArt(left + 62, top + 1, 22);
            Text(left + 62, top + 13, Cut(music.Track.Title, 18), theme.Text, true);
            Text(left + 62, top + 14, Cut(music.Track.Artist, 18), theme.Dim);
            Mark(left + 84, top + 13, 1, theme.Bg);
        }
        Status(("Press Enter to open the form.", theme.Accent, "Esc leaves it for later."));
        Bar("Enter open the form    Esc later");
    }

    void AppPage(bool room)
    {
        var at = signingIn != null || clientId.Length == 32 ? 4 : clientId != "" ? 3 : dashboardOpen ? 2 : 1;
        Heading("Make your own app at Spotify", "With it juke can show your playlists, your likes and search.");
        Todo(3, 1, "Press Enter, Spotify's page opens. Sign in there", at);
        Todo(4, 2, "Click Create app and fill it in like this:", at);
        (string Field, string Words)[] form = [("App name", "juke"), ("Description", "anything you like"), ("Website", "leave it empty"), ("Redirect URI", Redirect), ("", $"copied for you: {Paste}, then click Add"), ("Terms", "tick the box, then click Save")];
        for (var i = 0; i < form.Length; i++)
        {
            Text(left + 3, top + 5 + i, form[i].Field, theme.Dim);
            Text(left + 18, top + 5 + i, form[i].Words, form[i].Field == "" ? theme.Accent : theme.Text);
        }
        Todo(11, 3, $"Copy the Client ID and paste it here with {Paste}", at);
        Text(left + 3, top + 13, "Client ID", theme.Dim);
        Fill(left + 14, top + 13, 36, Mix(theme.Line, theme.Dim, 0.25));
        Text(left + 15, top + 13, clientId, theme.Text);
        if (signingIn == null && Blink) Text(left + 15 + clientId.Length, top + 13, "█", theme.Accent);
        if (room)
        {
            // The form, with its buttons lit when it is their turn.
            var (x, py, off, lit) = (left + 62, (top + 3) * 2 + 1, Mix(theme.Bg, theme.Dim, 0.3), at is 2 or 3 ? theme.Accent : Mix(theme.Bg, theme.Dim, 0.3));
            Block(x, py, 24, 17, Mix(theme.Line, theme.Dim, 0.25)); Block(x + 1, py + 3, 22, 13, theme.Bg);
            Block(x + 1, py + 1, 1, 1, theme.Alert); Block(x + 3, py + 1, 1, 1, theme.Warn); Block(x + 5, py + 1, 17, 1, theme.Line);
            foreach (var (y, w) in new[] { (4, 12), (6, 18), (8, 18), (10, 12) }) Block(x + 3, py + y, w, 1, off);
            Block(x + 17, py + 10, 4, 1, lit); Block(x + 3, py + 13, 1, 1, lit); Block(x + 5, py + 13, 8, 1, off); Block(x + 16, py + 12, 5, 3, lit);
        }
        Status(signingIn != null ? (Dots(now) + " Your browser is open. Say yes there, then come back.", theme.Accent, "Does it show an error instead? Press Esc and check the Client ID.")
            : setupNote != "" ? (setupNote, theme.Alert, "")
            : clientId == "" ? (dashboardOpen ? "The page is open in your browser. Come back with the Client ID." : "Press Enter to open the page.", theme.Accent, "")
            : clientId.Length < 32 ? ("It stays on this computer.", theme.Dim, "")
            : cameBack ? ("Check the Client ID, or press Enter to try again.", theme.Accent, "Is the Redirect URI above in the list at Spotify? It needs the click on Add.")
            : ("Press Enter to sign in.", theme.Accent, ""));
        Bar(signingIn != null ? "Esc change the Client ID" : clientId == "" ? "Enter open the page    Esc later" : "Enter sign in    Esc later");
    }

    static readonly string[] KeyArt = [".TTTTT..............", "TT...TT.............", "T.....TTTTTTTTTTTTTT", "T.....TTTTTTTTTTTTTT", "TT...TT......TT..TT.", ".TTTTT.......TT..TT."];

    void KeyPageOf(bool room, bool pasting)
    {
        var at = pasting ? 3 : soloist.Health is Health.Starting or Health.Stopped or Health.Silent ? 4 : 1;
        Heading("Get a key for the player", "It shows Spotify that the player may run on your Premium account.");
        Todo(3, 1, "Press Enter, the key page opens. Sign in there", at);
        Todo(4, 2, "Accept the terms if it asks, make a key and copy it", at);
        Todo(5, 3, $"Paste it here with {Paste} and press Enter", at);
        Text(left + 3, top + 8, "Nothing shows while you paste, that is how it should be:", pasting ? theme.Warn : theme.Dim);
        Text(left + 3, top + 9, "the player reads the key itself, juke never sees it.", pasting ? theme.Warn : theme.Dim);
        if (room) { Stamp(KeyArt, left + 64, (top + 5) * 2 - Tick(500) % 2, theme.Warn); Block(left + 62, (top + 9) * 2, 24, 1, theme.Line); }
        if (!pasting) { Status(PlayerState()); Bar(soloist.Health switch { Health.NoKey => "Enter open the page", Health.Stopped or Health.Silent => "Enter start it again    K another key", Health.Missing or Health.Expired when soloist.Fetching == null => "Enter get the player    F open its folder", _ => "" }); return; }
        Status(("Paste the key down here, then press Enter.", theme.Accent, "Ctrl+C goes back."), 12); // Above the strip, in the smallest window too.
        Block(0, (H - KeyRows) * 2, W, KeyRows * 2, theme.Line);
    }

    static readonly string[] DevicesIcon = ["TTTTTTTT...", "T......T...", "T...TTTTTTT", "T...T.....T", "T...T.TTT.T", "TTT.T.T.T.T", "....T.TTT.T", ".TT.TTTTTTT"];

    // Where juke is picked: in Spotify on this computer if it is here, else on the phone. P changes that.
    bool byPhone;
    bool Here => Store.HasSpotify && !byPhone;

    void TapPage(bool room)
    {
        var (found, x) = (soloist.Health == Health.Ready, left + 46);
        if (Here) Heading("Spotify is on this computer, use that", "No phone needed. Only this once.");
        else Heading("On your phone, open Spotify", "Same Wi-Fi as this computer. Only this once.");
        string[] steps = Here ? ["Press Enter, Spotify opens", "Play any song", "Click this icon, bottom right", "Click juke"] : ["Play any song", "Tap this icon, at the bottom", "Tap juke"];
        for (var i = 0; i < steps.Length; i++)
        {
            // The icon is the step that people miss, so it is lit from the start. The steps never go away.
            var (y, lit) = (top + 4 + i * 2, !found && i == steps.Length - 2);
            Text(left, y, found ? "✓" : (i + 1).ToString(), lit ? theme.Warn : theme.Accent, lit);
            Text(left + 3, y, steps[i], found ? theme.Dim : lit ? theme.Warn : theme.Text, lit);
            if (lit) Text(left + 4 + steps[i].Length, y, new string('─', 39 - steps[i].Length) + "→", theme.Warn);
        }
        if (helping && !found)
        {
            string[] help = Here ? ["Grey? Close Spotify and open it again", "In the browser? It has to be the app", "VPN or firewall? Let soloist through"]
                : ["Guest Wi-Fi often keeps devices apart", "VPN on? Turn it off for a moment", "iPhone? Settings: allow local network", "A firewall asks? Let soloist through", "No phone? A tablet or another computer"];
            var y = top + (Here ? 12 : 10);
            Text(left, y, "juke is not there?", theme.Warn, true);
            for (var i = 0; i < help.Length; i++) { Text(left, y + 1 + i, "·", theme.Warn); Text(left + 3, y + 1 + i, help[i], theme.Text); }
        }
        if (Here) ThisScreen(x, Math.Min(42, W - x - 1)); else Phones(x, room);
        Status(PlayerState(), 17);
        Bar(soloist.Health switch
        {
            Health.Unpaired => (Here, helping) switch
            {
                (true, false) => "Enter open Spotify    P use the phone    H help",
                (true, true) => "H close this    P use the phone    K paste the key again",
                (false, false) => "H juke is not there, or no phone" + (Store.HasSpotify ? "    P use this computer" : ""),
                _ => "H close this    K paste the key again"
            },
            Health.Stopped or Health.Silent => "Enter start it again    K paste the key again", Health.Ready when !Sound => "Enter go on", _ => ""
        });
    }

    int Faint => Mix(theme.Bg, theme.Dim, 0.3);
    void Frame(int x, int py, int w, int h) { Block(x, py, w, h, theme.Dim); Block(x + 1, py + 1, w - 2, h - 2, theme.Bg); }
    void Picked(int x, int y, int w) { var color = Blink ? theme.Accent : Mix(theme.Accent, theme.Bg, 0.18); Fill(x, y, w, color); Text(x + 1, y, "juke", theme.Bg, true, color); }

    // The song with the icon at its foot, and the list that comes then.
    void Phones(int x, bool room)
    {
        var py = (top + 2) * 2;
        Text(x + 9, top + 1, "2", theme.Warn, true);
        Frame(x, py, 19, 34);
        Block(x + 4, py + 3, 11, 9, Mix(0xe8953f, theme.Bg, 0.35));
        foreach (var (y, w) in new[] { (14, 9), (16, 6), (19, 13) }) Block(x + 3, py + y, w, 1, Faint);
        Stamp(DevicesIcon, x + 2, py + 24, Blink ? theme.Warn : theme.Text);
        Block(x + 15, py + 29, 1, 1, Faint); Block(x + 15, py + 31, 1, 1, Faint);
        if (!room) return;
        x += 23;
        Text(x + 9, top + 1, "3", theme.Accent, true);
        Frame(x, py, 19, 34);
        Block(x + 3, py + 3, 6, 1, Faint);
        Picked(x + 1, top + 5, 17);
        foreach (var (y, w) in new[] { (13, 9), (17, 12), (21, 7), (25, 10) }) Block(x + 3, py + y, w, 1, Faint);
    }

    // Spotify's window, with the icon in its corner and the list above that.
    void ThisScreen(int x, int w)
    {
        var (py, dark) = ((top + 2) * 2, Mix(theme.Bg, theme.Dim, 0.14));
        Frame(x, py, w, 34);
        Block(x + 1, py + 1, w - 2, 2, Faint); Block(x + 1, py + 3, 9, 21, dark); Block(x + 1, py + 24, w - 2, 9, dark);
        for (var i = 0; i * 7 + 18 <= w; i++) Block(x + 12 + i * 7, py + 5, 5, 5, Mix(0xe8953f, theme.Bg, 0.35 + 0.15 * i));
        Block(x + 3, py + 26, 4, 4, 0xe8953f); Block(x + 9, py + 27, 6, 1, Faint); Block(x + 9, py + 29, 4, 1, Faint);
        Stamp(DevicesIcon, x + w - 13, py + 25, Blink ? theme.Warn : theme.Text);
        Frame(x + w - 20, py + 12, 18, 12);
        Picked(x + w - 19, top + 9, 16);
        Block(x + w - 17, py + 18, 9, 1, Faint); Block(x + w - 17, py + 21, 7, 1, Faint);
    }

    (string, int, string) PlayerState() => soloist.Fetching is { } share ? ($"{Dots(now)} The player is still on its way, {share} %.", theme.Accent, "")
        : soloist.Health switch
        {
            Health.Missing or Health.Expired when playerNote != "" => (playerNote, theme.Alert, $"Press Enter to try again, or F and put {Soloist.FileName} in the folder yourself."),
            Health.Expired => ("The player is too old. Press Enter for the new one.", theme.Alert, ""),
            Health.Missing => ("Press Enter to get the player from Spotify, about 10 MB.", theme.Accent, ""),
            Health.Stopped => ("The player stopped" + (soloist.LastWords.Trim() is { Length: > 0 } last ? ": " + last.Split('\n')[^1].Tidy() : "."), theme.Alert, "Press Enter to start it again."),
            Health.Silent => ("The player does not answer.", theme.Alert, "Press Enter to start it again."),
            Health.NoKey => setupNote != "" ? (setupNote, theme.Alert, "Press Enter to open the key page again.") : ("Press Enter to open the key page.", theme.Accent, ""),
            Health.Unpaired => ($"{Dots(now)} Waiting for you to {(Here ? "click" : "tap")} juke.", theme.Accent, "juke goes on by itself."),
            Health.Ready when !Sound => ($"{Dots(now)} Got it. The music starts here as soon as a song plays in Spotify.", theme.Accent, "Or press Enter and go on without."),
            Health.Ready => (Here ? "Got it. The player knows you now." : "Got it. You can put the phone away.", theme.Accent, ""),
            _ => (Dots(now) + " Starting the player.", theme.Dim, "")
        };

    // The whole window is the preview, live, with a small strip to choose from.
    void DrawPick()
    {
        DrawMain();
        crewSpots.Clear();
        spots.Clear();
        var (y, back, tx) = (H - 3, Mix(theme.Bg, theme.Accent, 0.16), 16);
        for (var i = 0; i < 3; i++) Fill(0, y + i, W, back);
        Text(2, y, "Pick a look", theme.Text, true);
        Right(W - 2, y, "The band is complete", theme.Dim);
        for (var i = 0; i < 3; i++)
        {
            var look = Theme.All[i];
            var (words, on) = ($" {i + 1} {look.Title} ", look == theme);
            Text(tx, y, words, on ? theme.Bg : theme.Text, on, on ? theme.Accent : back);
            OnClick(tx, y, words.Length, 1, () => theme = look);
            tx += words.Length + 2;
        }
        Text(16, y + 1, theme.About, theme.Text);
        Text(16, y + 2, "← → try them    Enter keep this one    T changes it any time", theme.Dim);
    }
}
