using System.Diagnostics;

namespace Juke;

// What keys, clicks and media keys do.
public partial class App
{
    void Press(char ch) => OnKey(new ConsoleKeyInfo(ch, ch == ' ' ? ConsoleKey.Spacebar : 0, false, false, false));
    void Press(ConsoleKey key) => OnKey(new ConsoleKeyInfo('\0', key, false, false, false));

    void OnMouse(Screen.Input at)
    {
        if (scene == Scene.Open) { Skip(); return; }
        if (at.Wheel != 0 && immersed) return;
        if (at.Wheel != 0 && menu && scene == Scene.Main && solo < 0 && Roomy) { OnMenuKey(at.Wheel > 0 ? ConsoleKey.UpArrow : ConsoleKey.DownArrow); return; }
        if (at.Wheel != 0) { if (scene == Scene.Main && solo < 0 && Roomy) row = Math.Clamp(row - Math.Sign(at.Wheel) * 3, 0, Math.Max(0, RowCount - 1)); return; }
        if (solo >= 0) { if (now - soloAt > 450) solo = -1; return; }
        if (help) { help = false; return; }
        var hit = crewSpots.FindIndex(a => at.X >= a.X && at.X < a.X + a.W && at.Y >= a.Y && at.Y < a.Y + a.H);
        var who = hit >= 0 ? crewSpots[hit].Who : -1;
        // The first click of the two made it jump, so it may not be under the mouse any more.
        if (at.Double && now - pokedAt < 700 && pokedSpot == (at.X, at.Y)) who = poked;
        if (at.Double && who >= 0 && scene == Scene.Main && Roomy) { (solo, soloAt) = (who, now); return; }
        var spot = spots.FindIndex(a => at.X >= a.X && at.X < a.X + a.W && at.Y >= a.Y && at.Y < a.Y + a.H);
        if (spot >= 0) spots[spot].Act(at.X);
        else if (who >= 0) (poked, pokedAt, pokedSpot) = (who, now, (at.X, at.Y));

        void Skip() { loaded = 1; loadedAt = now - 1100; }
    }

    void OnMedia(int key)
    {
        if (scene != Scene.Main) return;
        if (key == 0) PlayPause(); else if (key == 1) Next(); else if (key == 2) Back(); else if (music.Playing) PlayPause();
    }

    void OnKey(ConsoleKeyInfo info)
    {
        var (key, ch) = (info.Key, info.KeyChar);
        if (info.Modifiers.HasFlag(ConsoleModifiers.Control) && key == ConsoleKey.C) { Leave(); return; }
        if (scene is Scene.Welcome or Scene.Player) (poked, pokedAt) = (Sprites.Coc, now);
        switch (scene)
        {
            case Scene.Welcome: OnWelcomeKey(key, ch); return;
            case Scene.Login: OnLoginKey(key, ch); return;
            case Scene.Player: OnPlayerKey(key, ch); return;
            case Scene.Open: (loaded, loadedAt) = (1, now - 1100); return;
            case Scene.Pick: OnPickKey(key, ch); return;
            case Scene.Offer: if (key == ConsoleKey.Enter) MakeApp(); else if (key == ConsoleKey.Escape) Go(Scene.Main); else if (ch == ' ') PlayPause(); return;
        }
        if (solo >= 0)
        {
            if (key is ConsoleKey.LeftArrow or ConsoleKey.RightArrow) solo = Mod(solo + (key == ConsoleKey.RightArrow ? 1 : -1), 6);
            else if (ch == ' ') PlayPause();
            else if (key == ConsoleKey.Escape) solo = -1;
            return;
        }
        if (help) { help = false; return; }
        if (typing) { OnTyped(key, ch); return; }
        if (immersed && key == ConsoleKey.Enter && FixTrouble()) return;
        if (immersed && (ch == '\0' || !" nb,.+=-srlo".Contains(char.ToLowerInvariant(ch)) || ch is 'l' or 'L' && NoApp))
        {
            // What is not about the music needs the lists again, and so does a like without an app at Spotify: it asks for one.
            Surface();
            if (key is ConsoleKey.Escape or ConsoleKey.Enter || ch is 'f' or 'F') return;
        }
        if (menu && Roomy && OnMenuKey(key, ch)) return;
        if (key == ConsoleKey.Enter && FixTrouble()) return;

        var most = Math.Max(0, RowCount - 1);
        switch (key)
        {
            case ConsoleKey.DownArrow: row = Math.Min(most, row + 1); return;
            case ConsoleKey.UpArrow: row = Math.Max(0, row - 1); return;
            case ConsoleKey.PageDown: row = Math.Min(most, row + listRoom); return;
            case ConsoleKey.PageUp: row = Math.Max(0, row - listRoom); return;
            case ConsoleKey.Home: row = 0; return;
            case ConsoleKey.End: row = most; return;
            case ConsoleKey.RightArrow: OpenTab(tab + 1); return;
            case ConsoleKey.LeftArrow: OpenTab(tab - 1); return;
            case ConsoleKey.Enter: if (Inviting) MakeApp(); else if (row < RowCount) RowAt(row).Go(); return;
            case ConsoleKey.Escape: if (Inviting) OpenTab(0); else if (opened != null) (opened, row) = (null, openedRow); else menu = Roomy; return;
        }
        switch (char.ToLowerInvariant(ch))
        {
            case ' ': PlayPause(); break;
            case 'n': Next(); break;
            case 'b': Back(); break;
            case ',': SeekBy(-15_000); break;
            case '.': SeekBy(15_000); break;
            case '+' or '=': SetVolume(music.Volume + 10); break;
            case '-': SetVolume(music.Volume - 10); break;
            case 's': ToggleShuffle(); break;
            case 'r': NextRepeat(); break;
            case 'l': ToggleLike(); break;
            case 'a': AddToQueue(); break;
            case '/': OpenTab(3); (query, results) = ("", null); break;
            case '?': help = Roomy; break;
            case 'm': settings.Crew = !settings.Crew; Say(settings.Crew ? Crew || !Roomy ? "Crew is back" : "The crew needs a bigger window" : "Crew hidden"); Remember(); break;
            case 't': Wear(Theme.All[(Array.IndexOf(Theme.All, theme) + 1) % 3]); Remember(); break;
            case 'f': if (Roomy) Immerse(); else Say("That needs a bigger window"); break;
            case 'o': OpenInSpotify(); break;
            case 'u': GetNewer(); break;
            case 'k' when soloist.Health == Health.NoKey: GiveKey(); break;
            case 'q': Leave(); break;
        }
        // The other looks have a place for these, the immersive one has not.
        if (immersed && ch is '+' or '=' or '-') Say($"Volume {music.Volume}");
        if (immersed && ch is 's' or 'S') Say("SHUFFLE " + (music.Shuffle ? "ON" : "OFF"));
        if (immersed && ch is 'r' or 'R') Say(RepeatWord);
    }

    // Enter goes to the trouble first: it is what the top line asks for.
    bool FixTrouble()
    {
        if (PlayerDown)
        {
            if (soloist.Health is Health.Unpaired or Health.NoKey) return false;
            if (soloist.Health is Health.Expired or Health.Missing) { GetPlayer(); return true; }
            Say("Starting the player");
            soloist.StartAgain();
            return true;
        }
        if (netDown) { Say("Trying now"); Probe(); return true; }
        if (signingIn != null) return true;
        if (wrongKey) { (wrongKey, clientId) = (false, ""); Go(Scene.Login); return true; }
        if (!SignedOut) return false;
        Say("Look at your browser");
        SignIn(settings.ClientId);
        return true;
    }

    void OnTyped(ConsoleKey key, char ch)
    {
        switch (key)
        {
            case ConsoleKey.Escape: typing = false; return;
            case ConsoleKey.Enter:
                typing = false;
                if (query.Trim() == "") return;
                // Not there yet: the first song plays as soon as it is.
                if (results == null || found != query.Trim()) { eager = true; searchAt = Math.Min(searchAt, now); }
                else if (row < RowCount) RowAt(row).Go();
                return;
            case ConsoleKey.LeftArrow: OpenTab(tab - 1); return;
            case ConsoleKey.RightArrow: OpenTab(tab + 1); return;
            case ConsoleKey.DownArrow: row = Math.Min(Math.Max(0, RowCount - 1), row + 1); return;
            case ConsoleKey.UpArrow: row = Math.Max(0, row - 1); return;
            case ConsoleKey.Backspace:
                if (query == "") return;
                query = query[..^(query.Length > 1 && char.IsSurrogatePair(query, query.Length - 2) ? 2 : 1)];
                break;
            default:
                if (char.IsControl(ch) || query.Length >= 100) return;
                query += ch;
                // An emoji comes in two halves, and half a letter cannot be tidied.
                if (query.EnumerateRunes().All(r => r.Value != 0xfffd)) query = query.Normalize();
                break;
        }
        row = 0;
        if (query.Trim() == "") (results, searchAt) = (null, double.MaxValue);
        else searchAt = now + 400;
    }

    void OpenTab(int next)
    {
        (tab, row, opened, eager, menu) = (Mod(next, Tabs.Length), 0, null, false, false);
        typing = tab == 3 && !NoApp;
        if (tab == 2 && likes.Total < 0) More(likes, null);
        if (tab == 4 && !NoApp) FindDevices();
    }

    // These tabs stay empty until there is an app.
    bool Inviting => NoApp && tab != 0;
    void MakeApp() { (clientId, cameBack) = ("", false); OpenForm(); Go(Scene.Login); }

    void OpenForm()
    {
        Store.Copy(Redirect);
        Store.Show(Dashboard);
        (dashboardOpen, setupNote) = (true, "");
    }

    // ---- setup

    void OnWelcomeKey(ConsoleKey key, char ch)
    {
        if (char.ToLowerInvariant(ch) == 'q') Leave();
        if (char.ToLowerInvariant(ch) == 't') Store.Show(Terms);
        if (key != ConsoleKey.Enter) return;
        // It comes while the first thing is being done.
        if (soloist.Fetching == null && (!File.Exists(Soloist.Exe) || soloist.Health == Health.Expired)) GetPlayer();
        Go(Scene.Player);
    }

    void OnLoginKey(ConsoleKey key, char ch)
    {
        if (signingIn != null) { if (key == ConsoleKey.Escape) signingIn.Cancel(); return; }
        if (key == ConsoleKey.Escape) { Go(Scene.Main); return; }
        if (key == ConsoleKey.Backspace) { if (clientId != "") clientId = clientId[..^1]; }
        else if (char.IsAsciiHexDigit(ch))
        {
            // Pasted again, after one that was not right.
            if (clientId.Length == 32 || setupNote != "") clientId = "";
            clientId += char.ToLowerInvariant(ch);
            if (clientId.Length == 32) { (setupNote, cameBack) = ("", false); SignIn(clientId); return; }
        }
        else if (key == ConsoleKey.Enter)
        {
            if (clientId == "") { OpenForm(); return; }
            if (clientId.Length == 32) { (setupNote, cameBack) = ("", false); SignIn(clientId); return; }
            setupNote = $"A Client ID has 32 letters and digits, this has {clientId.Length}. Copy it again.";
            return;
        }
        setupNote = "";
    }

    void OnPlayerKey(ConsoleKey key, char ch)
    {
        if (soloist.Fetching != null) return;
        setupNote = "";
        if (key == ConsoleKey.Enter) switch (soloist.Health)
        {
            case Health.Missing or Health.Expired: GetPlayer(); break;
            case Health.NoKey: GiveKey(); break;
            case Health.Stopped or Health.Silent: soloist.StartAgain(); break;
            case Health.Unpaired when Here: Store.Show("spotify:"); break;
            case Health.Ready: PlayerDone(); break;
        }
        else if (char.ToLowerInvariant(ch) == 'h' && soloist.Health == Health.Unpaired) helping = !helping;
        else if (char.ToLowerInvariant(ch) == 'p' && soloist.Health == Health.Unpaired && Store.HasSpotify) (byPhone, helping) = (!byPhone, false);
        else if (char.ToLowerInvariant(ch) == 'f')
        {
            var folder = Path.GetDirectoryName(Soloist.Exe)!;
            Directory.CreateDirectory(folder);
            Store.Show(folder);
        }
        else if (char.ToLowerInvariant(ch) == 'k') GiveKey();
    }

    void PlayerDone()
    {
        soloist.KeepTrying = false;
        settings.PlayerReady = true;
        Remember();
        FirstLoad();
        if (settings.Look == "") Go(Scene.Pick); else AfterLook();
    }

    // Once, when the band has been seen: what an app of your own brings.
    void AfterLook() => Go(NoApp && !settings.Offered ? Scene.Offer : Scene.Open);

    void OnPickKey(ConsoleKey key, char ch)
    {
        if (key is ConsoleKey.LeftArrow or ConsoleKey.RightArrow) theme = Theme.All[Mod(Array.IndexOf(Theme.All, theme) + (key == ConsoleKey.RightArrow ? 1 : -1), 3)];
        else if (ch is >= '1' and <= '3') theme = Theme.All[ch - '1'];
        else if (key == ConsoleKey.Enter) { Wear(theme); Remember(); AfterLook(); }
        else if (ch == ' ') PlayPause();
    }

    void GetPlayer()
    {
        playerNote = "";
        Ask(soloist.Fetch, _ => { }, problem => { playerNote = "The download did not work: " + problem.Message.Tidy(); Say(playerNote); });
    }

    // The key goes from the keyboard straight to Soloist, which asks for it in the strip at the bottom. juke never sees it.
    void GiveKey()
    {
        if (!File.Exists(Soloist.Exe)) return;
        soloist.Held = true;
        soloist.Close();
        (setupNote, helping) = ("", false);
        Store.Show(KeyPage);
        screen.Begin(theme.Bg);
        DrawSetup(true);
        screen.Flush();
        Screen.Lend(Math.Max(1, H - KeyRows + 1), Math.Min(H - 1, KeyRows - 2), theme.Text, theme.Line);
        try
        {
            using var ask = Process.Start(new ProcessStartInfo(Soloist.Exe, ["setup-api-key", "--data-dir", Soloist.Folder]) { UseShellExecute = false });
            ask!.WaitForExit();
            if (ask.ExitCode != 0) setupNote = "No key was saved.";
        }
        catch (System.ComponentModel.Win32Exception problem) { setupNote = problem.Message.Tidy(); }
        if (setupNote != "") Say(setupNote);
        Screen.Open();
        screen.Redraw();
        soloist.Held = false;
        soloist.StartAgain();
    }

    void OpenInSpotify()
    {
        var parts = music.Track.Uri.Split(':');
        if (parts.Length != 3) return;
        Store.Show($"https://open.spotify.com/{parts[1]}/{parts[2]}");
        Say("Opened in your browser");
    }

    void Leave()
    {
        // The player needs a moment to stop the sound before it goes too.
        if (soloist.Here && music.Playing && soloist.Send("pause")) Thread.Sleep(250);
        quit = true;
    }
}
