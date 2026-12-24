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
        Text(x, 1, Cut(music.Track.Title, w), theme.Text, true);
        Text(x, 2, Cut(music.Track.Artist, w), theme.Dim);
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
        var keys = $"{(music.Playing ? "Space pause" : "Space play")}   N next";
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
        ("A", "add the marked song to the queue"), ("/", "search"), ("← →", "tabs"), ("↑ ↓  PgUp PgDn", "move in the list"), ("Enter", "play or open what is marked"), ("M", "hide or show the crew"), ("T", "another look"), ("O", "open this song in Spotify"), ("Q", "pause and quit")];

    void DrawHelp()
    {
        spots.Clear();
        const int w = 58;
        var h = Help.Length + 5;
        // Beside the album art: nothing may lie on that. The looks where there is no such place leave the art out.
        var (x, y) = (Math.Max(31, (W - w) / 2), (H - h) / 2);
        Block(x - 1, y * 2 - 1, w + 2, h * 2 + 2, theme.Bg);
        Block(x, y * 2, w, h * 2, theme.Accent);
        Block(x + 1, y * 2 + 1, w - 2, h * 2 - 2, Mix(theme.Bg, 0, 0.35));
        Text(x + 4, y + 1, "All keys", theme.Text, true);
        Right(x + w - 4, y + 1, "any key closes this", theme.Dim);
        for (var i = 0; i < Help.Length; i++) { Text(x + 4, y + 3 + i, Help[i].Keys, theme.Accent); Text(x + 21, y + 3 + i, Help[i].Words, theme.Text); }
    }

    // ---- setup

    const string Dashboard = "https://developer.spotify.com/dashboard", KeyPage = Dashboard + "/soloist", Redirect = "http://127.0.0.1:8888/callback";
    static readonly string Paste = Mac.On ? "Cmd+V" : "Ctrl+V";

    // One thing to do on each page. Soloist, Spotify's own player without a window, makes the sound.
    static readonly (string Title, string[] Lines)[] Pages =
    [
        ("Make juke known to Spotify", ["Press Enter. Spotify's page opens, sign in there", "Create app: call it juke, write anything, tick Web API", "Redirect URI, already copied: " + Redirect, $"Save, copy the Client ID, paste it here with {Paste}"]),
        ("Get the player", ["Press Enter. juke gets Soloist from Spotify, about 10 MB", "That is all, the next page comes by itself"]),
        ("Give the player a key", ["Press Enter. Spotify's page for keys opens", "Make a key there and copy it", $"Come back here, paste it with {Paste} and press Enter"]),
        ("Pick juke on your phone", ["Open Spotify on your phone, on the same Wi-Fi", "Play any song, then tap the sign for devices", "Pick the device called juke. Only this once", "Not there, or no connection? Press K, paste the key again"]),
    ];

    void DrawSetup()
    {
        var (x, y, edge, accent) = ((W - 66) / 2, 13, (W + 66) / 2, theme.Accent);
        if (Night && H >= 35)
        {
            var (px, w) = ((W - 96) / 2, 96);
            Land(0, W, 0);
            Block(0, 30, W, 1, Ahead);
            Van((W - VanLength) / 2, [0, 1, 2, 3, 4, 5], false);
            Panel(px, 19, w, 15);
            Block(px + 3, 42, 18, 18, 0x222a57);
            Art(Sprites.Rest[Sprites.Ga], Sprites.Ga, px + 4, 50);
            Text(px + 11, 31, "ga", Glow, true);
            (x, y, edge, accent) = (px + 25, 21, px + w - 3, Glow);
        }
        else { Play(Sprites.Ga, x + 7, 28); Block(x, 28, 66, 1, theme.Line); y = 16; }

        var (heading, lines) = Pages[SetupPage - 1];
        Text(x, y, heading, theme.Text, true);
        Right(edge, y, $"{SetupPage} of 5", theme.Dim);
        for (var i = 0; i < lines.Length; i++)
        {
            Text(x, y + 2 + i, (i + 1).ToString(), accent);
            Text(x + 3, y + 2 + i, lines[i], theme.Text);
        }
        if (scene == Scene.Login)
        {
            var (words, color) = signingIn != null ? (Dots(now) + " Your browser is open. Sign in there, then come back.", accent)
                : setupNote != "" ? (setupNote, theme.Alert)
                : dashboardOpen && clientId == "" ? ("The page is open in your browser. Come back with the Client ID.", accent)
                : clientId.Length == 32 ? ("Press Enter to sign in.", accent) : ("It stays on this computer.", theme.Dim);
            Text(x, y + 9, Cut(words, edge - x), color);
            Text(x, y + 7, "Client ID", theme.Dim);
            Fill(x + 11, y + 7, 36, Mix(theme.Line, theme.Dim, 0.25));
            Text(x + 12, y + 7, clientId, theme.Text);
            if (signingIn == null && Blink) Text(x + 12 + clientId.Length, y + 7, "█", accent);
            return;
        }
        var health = soloist.Health;
        var (state, tint) = health == Health.Ready ? ("Found it. Press Enter to go on.", accent)
            : soloist.Fetching is { } share ? ($"{Dots(now)} Getting it from Spotify, {share} %", accent)
            : setupNote != "" ? (setupNote, theme.Alert)
            : health == Health.Stopped && soloist.LastWords.Trim() is { Length: > 0 } last ? ("It stopped: " + last.Split('\n')[^1].Tidy(), theme.Alert)
            : health == Health.Expired ? ("The player is too old. Press Enter for the new one.", theme.Alert)
            : health == Health.Missing ? ("Press Enter to get it.", accent)
            : health == Health.NoKey ? ("Press Enter to make the key.", accent)
            : health == Health.Unpaired ? (Dots(now) + " Waiting for your phone, no need to press anything.", theme.Dim)
            : (Dots(now) + " Starting the player.", theme.Dim);
        Text(x, y + 7, Cut(state, edge - x), tint);
        Text(x, y + 9, Cut(SetupPage switch
        {
            2 => $"Or press F and put {Soloist.FileName} in the folder yourself.",
            4 when !Mac.On => "If Windows asks about a firewall, allow private networks.",
            _ => "juke is only the remote. Soloist, by Spotify, makes the sound."
        }, edge - x), theme.Dim);
    }

    // While the player starts, the page stays where it was.
    int playerPage = 2;
    int SetupPage => scene == Scene.Login ? 1 : playerPage = soloist.Health switch { Health.Missing or Health.Expired => 2, Health.NoKey => 3, Health.Unpaired or Health.Ready => 4, _ => playerPage };

    // The whole window is the preview, live, with a small strip to choose from.
    void DrawPick()
    {
        DrawMain();
        crewSpots.Clear();
        spots.Clear();
        var (y, back, tx) = (H - 3, Mix(theme.Bg, theme.Accent, 0.16), 16);
        for (var i = 0; i < 3; i++) Fill(0, y + i, W, back);
        Text(2, y, "Pick a look", theme.Text, true);
        Right(W - 2, y, "5 of 5", theme.Dim);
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
