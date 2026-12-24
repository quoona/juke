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
        if (at.Wheel != 0) { if (scene == Scene.Main && solo < 0 && Roomy) row = Math.Clamp(row - Math.Sign(at.Wheel) * 3, 0, Math.Max(0, RowCount - 1)); return; }
        if (solo >= 0) { if (now - soloAt > 450) solo = -1; return; }
        if (help) { help = false; return; }
        if (at.Double && scene == Scene.Main && Roomy)
        {
            var hit = crewSpots.FindIndex(a => at.X >= a.X && at.X < a.X + a.W && at.Y >= a.Y && at.Y < a.Y + a.H);
            if (hit >= 0) { (solo, soloAt) = (crewSpots[hit].Who, now); return; }
        }
        var spot = spots.FindIndex(a => at.X >= a.X && at.X < a.X + a.W && at.Y >= a.Y && at.Y < a.Y + a.H);
        if (spot >= 0) spots[spot].Act(at.X);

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
        switch (scene)
        {
            case Scene.Login: OnLoginKey(key, ch); return;
            case Scene.Player: OnPlayerKey(key, ch); return;
            case Scene.Open: (loaded, loadedAt) = (1, now - 1100); return;
            case Scene.Pick: OnPickKey(key, ch); return;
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
            case ConsoleKey.Enter: if (row < RowCount) RowAt(row).Go(); return;
            case ConsoleKey.Escape: if (opened != null) { (opened, row) = (null, openedRow); } return;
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
            case 't': theme = Theme.All[(Array.IndexOf(Theme.All, theme) + 1) % 3]; settings.Look = theme.Name; Remember(); break;
            case 'o': OpenInSpotify(); break;
            case 'k' when soloist.Health == Health.NoKey: GiveKey(); break;
            case 'q': Leave(); break;
        }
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
        (tab, row, opened, eager) = (Mod(next, Tabs.Length), 0, null, false);
        typing = tab == 3;
        if (tab == 2 && likes.Total < 0) More(likes, null);
        if (tab == 4) FindDevices();
    }

    // ---- setup

    void OnLoginKey(ConsoleKey key, char ch)
    {
        if (signingIn != null) { if (key == ConsoleKey.Escape) signingIn.Cancel(); return; }
        if (key == ConsoleKey.Escape && settings.ClientId != "" && settings.PlayerReady) { Go(Scene.Main); return; }
        if (key == ConsoleKey.Backspace) { if (clientId != "") clientId = clientId[..^1]; }
        else if (char.IsAsciiHexDigit(ch) && clientId.Length < 32) clientId += char.ToLowerInvariant(ch);
        else if (key == ConsoleKey.Enter)
        {
            if (clientId == "")
            {
                Store.Copy(Redirect);
                Store.Show(Dashboard);
                (dashboardOpen, setupNote) = (true, "");
                return;
            }
            if (clientId.Length == 32) { setupNote = ""; SignIn(clientId); return; }
            setupNote = $"A client ID has 32 letters and digits, this has {clientId.Length}.";
            return;
        }
        setupNote = "";
    }

    void OnPlayerKey(ConsoleKey key, char ch)
    {
        if (soloist.Fetching != null) return;
        setupNote = "";
        if (key == ConsoleKey.Enter && soloist.Health is Health.Missing or Health.Expired) GetPlayer();
        else if (key == ConsoleKey.Enter && soloist.Health == Health.NoKey) GiveKey();
        else if (key == ConsoleKey.Enter && soloist.Health == Health.Ready)
        {
            soloist.KeepTrying = false;
            settings.PlayerReady = true;
            Remember();
            FirstLoad();
            Go(settings.Look == "" ? Scene.Pick : Scene.Open);
        }
        else if (char.ToLowerInvariant(ch) == 'f')
        {
            var folder = Path.GetDirectoryName(Soloist.Exe)!;
            Directory.CreateDirectory(folder);
            Store.Show(folder);
        }
        else if (char.ToLowerInvariant(ch) == 'k') GiveKey();
    }

    void OnPickKey(ConsoleKey key, char ch)
    {
        if (key is ConsoleKey.LeftArrow or ConsoleKey.RightArrow) theme = Theme.All[Mod(Array.IndexOf(Theme.All, theme) + (key == ConsoleKey.RightArrow ? 1 : -1), 3)];
        else if (ch is >= '1' and <= '3') theme = Theme.All[ch - '1'];
        else if (key == ConsoleKey.Enter) { settings.Look = theme.Name; Remember(); Go(Scene.Open); }
        else if (ch == ' ') PlayPause();
    }

    void GetPlayer() => Ask(soloist.Fetch, _ => { }, problem => { setupNote = "The download did not work: " + problem.Message.Tidy(); Say(setupNote); });

    // The key goes from the keyboard straight to Soloist. juke never sees it.
    void GiveKey()
    {
        if (!File.Exists(Soloist.Exe)) { setupNote = "First the player, press Enter."; return; }
        soloist.Held = true;
        soloist.Close();
        Store.Show(KeyPage);
        Screen.Close();
        Console.WriteLine($"\x1b[2J\x1b[HYour browser opens {KeyPage}\nMake a key there, copy it, paste it here with {Paste} and press Enter.\nNothing shows while you paste. The player asks for it itself, juke does not see it.\n");
        try
        {
            using var ask = Process.Start(new ProcessStartInfo(Soloist.Exe, ["setup-api-key", "--data-dir", Soloist.Folder]) { UseShellExecute = false });
            ask!.WaitForExit();
            if (ask.ExitCode != 0) { Console.WriteLine("\nThat did not work. Press Enter to go back to juke."); Console.ReadLine(); }
        }
        catch (System.ComponentModel.Win32Exception problem) { setupNote = problem.Message.Tidy(); }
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
