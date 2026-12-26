namespace Juke;

// The settings, like the pause menu of a game, but the music plays on. A change shows at once, there is nothing to save.
public partial class App
{
    // The first of All is how juke comes, unless Changed says otherwise.
    record Choice(string Group, string Name, string[] All, int At, Action<int> Set, string Says, bool OfCrew = false, bool? Changed = null);

    const int ChoiceWidth = 42;
    const string SignOut = "Sign out";
    static readonly string[] Levels = ["quiet", "normal", "loud", "off"];
    bool menu, sure, columns;
    string chosen = "Look";

    static string Capital(string word) => char.ToUpperInvariant(word[0]) + word[1..];

    // From top to bottom, as they are read.
    List<Choice> Choices()
    {
        var (look, pet, level) = (Array.IndexOf(Theme.All, theme), Favourite + 1, Array.IndexOf(Levels, settings.Loudness));
        const string even = "All songs about as loud as each other";
        List<Choice> all =
        [
            new("SHOW", "Look", ["Stage", "Sunrise", "Night drive"], look, i => Wear(Theme.All[i]), look switch
            {
                0 => "The band on a stage. The key T changes the look too.", 1 => "Six friends and a sky full of morning. The key T changes the look too.", _ => "A van, a road and a long night. The key T changes the look too."
            }),
            new("SHOW", "Crew", ["Shown", "Hidden"], settings.Crew ? 0 : 1, i => settings.Crew = i == 0, settings.Crew ? "Six animals keep you company. The key M hides them." : "Only your music, and more room for the list. The key M brings them back."),
            new("SHOW", "Favourite", ["Surprise me", .. Sprites.Names.Select(Capital)], pet, SetFavourite, pet == 0 ? "Somebody else opens the show every time you open juke." : Capital(Sprites.Names[pet - 1]) + " always stands in the middle and opens the show.", true),
            new("SHOW", "Motion", ["Full", "Calm"], settings.Calm ? 1 : 0, i => settings.Calm = i == 1, settings.Calm ? "A slower band and no notes in the air. For when it takes your eyes off your work." : "The band plays and notes fly.", true),
            new("MUSIC", "On start", ["Wait", "Play"], settings.PlayAtStart ? 1 : 0, i => settings.PlayAtStart = i == 1, settings.PlayAtStart ? "Your last song goes on by itself as soon as juke is open." : "Your last song is there, paused. You press play."),
            // The player keeps the level it was given last, so there is no way back to not having chosen one.
            level < 0 ? new("MUSIC", "Loudness", ["Auto", .. Levels.Select(Capital)], 0, i => SetLoudness(Levels[i - 1]), "Left to the player. A level that you choose here stays until you choose another.")
                : new("MUSIC", "Loudness", [.. Levels.Select(Capital)], level, i => SetLoudness(Levels[i]), level switch { 0 => even + ", on the quiet side.", 1 => even + ".", 2 => even + ", on the loud side.", _ => "Every song as loud as it was made. Some will jump out at you." }, false, true),
            new("MUSIC", "Coffee break", ["Off", "25 + 5 min", "50 + 10 min"], settings.Coffee / 25, i => { settings.Coffee = i * 25; NewRound(); }, settings.Coffee == 0 ? "Music until you pause it. Turn this on to work in rounds, the pomodoro way."
                : $"Pomodoro. The band plays {settings.Coffee} minutes, ends its song, then has coffee for {settings.Coffee / 5}. Take a break too, then press Space."),
            new("JUKE", SignOut, [sure ? "Sure? Enter" : "Enter"], 0, _ => { }, "Forgets your Spotify account on this computer.")
        ];
        // macOS gives the media keys only to apps with a window.
        if (!Mac.On) all.Insert(all.Count - 1, new("JUKE", "Media keys", ["On", "Off"], settings.MediaKeys ? 0 : 1, i => { settings.MediaKeys = i == 0; HoldKeys(); },
            settings.MediaKeys ? "Play and next on your keyboard work juke, even when another window is in front." : "juke leaves play and next on your keyboard to your other programs."));
        if (Update.Here) all.Insert(all.Count - 1, new("JUKE", "Updates", ["Tell me", "Off"], settings.Updates ? 0 : 1, i => settings.Updates = i == 0, Update.IsNewer(settings.Latest) ? NewerWords
            : settings.Updates ? "Once a day juke asks GitHub if there is a newer one. The key U gets it." : "juke does not look for a newer one by itself. The key U does it now."));
        // In two columns the left one goes first.
        return columns ? [.. all.OrderBy(c => c.Group == "MUSIC")] : all;
    }

    void Change(Choice choice, int by)
    {
        (chosen, sure) = (choice.Name, false);
        if (choice.All.Length > 1) choice.Set(Mod(choice.At + by, choice.All.Length));
        Remember();
    }

    // Forgetting everything cannot be taken back, so it asks once more.
    void AskSignOut() { if (sure) { Leave(); signedOut = true; } else (chosen, sure) = (SignOut, true); }

    bool OnMenuKey(ConsoleKey key, char ch = '\0')
    {
        if (char.ToLowerInvariant(ch) == 'a') return true; // Nothing is marked for the queue.
        var all = Choices();
        var at = Math.Max(0, all.FindIndex(c => c.Name == chosen));
        switch (key)
        {
            case ConsoleKey.Escape: (menu, sure) = (false, false); return true;
            case ConsoleKey.DownArrow or ConsoleKey.UpArrow: (chosen, sure) = (all[Mod(at + (key == ConsoleKey.DownArrow ? 1 : -1), all.Count)].Name, false); return true;
            case ConsoleKey.Enter when all[at].Name == SignOut: AskSignOut(); return true;
            case ConsoleKey.RightArrow or ConsoleKey.Enter: Change(all[at], 1); return true;
            case ConsoleKey.LeftArrow: Change(all[at], -1); return true;
            case ConsoleKey.PageUp or ConsoleKey.PageDown or ConsoleKey.Home or ConsoleKey.End: return true; // These are for the list.
        }
        return false;
    }

    string MenuWords => Choices().Find(c => c.Name == chosen) is { Name: not SignOut } on ? $"/set {on.Name} {on.All[on.At]}".ToLowerInvariant() : "/signout";

    // ---- drawing it, in place of the tabs and the list

    void MenuHead(int x, int y, int w)
    {
        Text(x, y, theme == Theme.Sunrise ? "Settings" : "SETTINGS", theme == Theme.Pandan ? theme.Text : theme.Accent, true);
        var at = x + w - 33;
        foreach (var (key, what) in new[] { ("↑ ↓", "choose"), ("← →", "change"), ("Esc", "close") }) { Text(at, y, key, theme.Text); Text(at + 4, y, what, theme.Dim); at += what.Length + 6; }
    }

    void Menu(int x, int y, int w, int room)
    {
        if (room < 1) return;
        columns = w >= 2 * ChoiceWidth + 2 && room >= 10;
        var all = Choices();
        var at = Math.Max(0, all.FindIndex(c => c.Name == chosen));
        var says = all[at].OfCrew && !settings.Crew ? "For when the crew is shown." : all[at].Says;
        if (columns)
        {
            var (left, right) = (0, 0);
            var second = x + w - ChoiceWidth;
            foreach (var group in all.GroupBy(c => c.Group))
            {
                var music = group.Key == "MUSIC";
                if (group.Key == "JUKE") left++;
                Text((music ? second : x) + 2, y + (music ? right++ : left++), group.Key, theme.Warn);
                foreach (var choice in group) Line(choice, music ? second : x, y + (music ? right++ : left++));
            }
            Words(second + 2, y + 6, ChoiceWidth - 2, room - 6);
            return;
        }
        var below = room > 7 ? 3 : room > 4 ? 2 : 0;
        var rows = Math.Min(all.Count, room - below);
        var first = Math.Clamp(at - rows / 2, 0, all.Count - rows);
        for (var i = 0; i < rows; i++) Line(all[first + i], x, y + i);
        Words(x + 2, y + Math.Min(rows + 1, room - below), w - 4, below);

        void Words(int x, int y, int w, int room)
        {
            if (room > 0) foreach (var line in Wrap(says, w, room)) Text(x, y++, line, theme.Dim);
        }

        void Line(Choice choice, int x, int y)
        {
            var (here, off, value, last) = (choice.Name == all[at].Name, choice.OfCrew && !settings.Crew, choice.All[choice.At], choice.Name == SignOut);
            if (here) { Fill(x, y, ChoiceWidth, theme.Select); Text(x, y, Night ? "▶" : "›", theme.Accent); }
            Text(x + 2, y, choice.Name, off ? theme.Dim : theme.Text, here);
            // What you chose yourself stands out.
            Text(x + 17 + (23 - value.Length) / 2, y, value, off ? theme.Dim : last ? sure ? theme.Alert : theme.Dim : choice.Changed ?? choice.At > 0 ? theme.Accent : theme.Text, here);
            if (last) { OnClick(x, y, ChoiceWidth, 1, () => { if (here) AskSignOut(); else (chosen, sure) = (SignOut, false); }); return; }
            Text(x + 16, y, "‹", here ? theme.Text : theme.Dim);
            Text(x + 40, y, "›", here ? theme.Text : theme.Dim);
            OnClick(x + 14, y, 5, 1, () => Change(choice, -1));
            OnClick(x, y, ChoiceWidth, 1, () => Change(choice, 1));
        }
    }

    // ---- what the choices do

    int Favourite => Array.IndexOf(Sprites.Names, settings.Favourite);

    // Whoever stood in the middle takes the place that gets free.
    void SetFavourite(int pet)
    {
        settings.Favourite = pet == 0 ? "" : Sprites.Names[pet - 1];
        guide = pet == 0 ? (guide + 1 + Random.Shared.Next(5)) % 6 : pet - 1;
        if (pet == 0) home = NewHome(home);
        Reseat(now);
    }

    void Wear(Theme look)
    {
        (theme, settings.Look) = (look, look.Name);
        Reseat(Never); // Each look has a middle of its own.
    }

    double loudAt = double.MaxValue;

    // The player takes this only at its start. It gets a new one when the choice is made, not at each step on the way.
    void SetLoudness(string level) => (settings.Loudness, soloist.Loudness, loudAt) = (level, level, now + 1200);

    void NewPlayer()
    {
        loudAt = double.MaxValue;
        if (soloist.Health != Health.Ready) return;
        wantPlay = soloist.Here && music.Playing;
        Say("The player starts again with that");
        soloist.Close();
        soloist.StartAgain();
    }

    MediaKeys? media;

    void HoldKeys()
    {
        media?.Dispose();
        media = Store.Pretend || Mac.On || !settings.MediaKeys ? null : new MediaKeys(key => Post(() => OnMedia(key)));
    }

    bool startPlay;

    // The song from last time goes on by itself, but it is not taken away from another device.
    void PlayFirst()
    {
        if (!startPlay || scene != Scene.Main || !firstLook || soloist.Health is Health.Starting) return;
        startPlay = false;
        if (soloist.Health == Health.Ready && !music.Playing && elsewhere == null && !soloist.Away && music.Track != Track.None) PlayPause();
    }
}
