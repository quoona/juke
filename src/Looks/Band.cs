namespace Juke;

// First look: six players on a stage. The opening and the curtain live here too.
public partial class App
{
    static double Fold(int x) => Mod(x, 6) switch { 1 or 5 => 0.12, 2 or 4 => 0.26, 3 => 0.4, _ => 0 };

    // Two halves with folds. As they open, the folds get squeezed together.
    void Curtain(double open)
    {
        var half = W / 2.0;
        var shown = R(half * (1 - open));
        for (var i = 0; i < shown; i++)
        {
            var shade = Mix(theme.Drape, 0, Fold(R(i * half / Math.Max(1, shown))) + 0.08);
            Block(i, 0, 1, H * 2, shade);
            Block(W - 1 - i, 0, 1, H * 2, shade);
            Block(i, H * 2 - 4, 1, 2, theme.Warn);
            Block(W - 1 - i, H * 2 - 4, 1, 2, theme.Warn);
        }
        if (open > 0 && shown > 1) { Block(shown - 1, 0, 1, H * 2, theme.Bg); Block(W - shown, 0, 1, H * 2, theme.Bg); }
    }

    void Word(int x, int py, int scale, double ms, int lift)
    {
        var rows = theme == Theme.Sunrise ? Sprites.WordCaps : Sprites.WordSmall;
        for (var r = 0; r < rows.Length; r++)
            for (var c = 0; c < rows[r].Length; c++)
            {
                var t = Math.Clamp((ms - c * 26 - r * 18) / 280, 0, 1);
                if (rows[r][c] != '1' || t <= 0) continue;
                var top = py + r * scale - R((1 - t) * 6) - lift;
                Block(x + c * scale + 1, top + 1, scale, scale, Night ? 0x070918 : Mix(theme.Drape, 0, 0.62));
                Block(x + c * scale, top, scale, scale, theme == Theme.Pandan ? theme.Text : Night ? r > 4 ? 0xd9564b : theme.Accent : r > 2 ? 0xb97f2c : theme.Accent);
            }
    }

    string LoadWords => Math.Min(3, (int)(loaded * 4)) switch { 0 => "Signing in", 1 => "Finding your player", 2 => "Getting your playlists", _ => Night ? "Everybody in" : "Curtain up" };

    void DrawOpening()
    {
        var (t, since) = (now - sceneStart, loadedAt == Never ? -1 : now - loadedAt);
        var open = Math.Clamp(since / 1100, 0, 1);
        if (open >= 1) { scene = Scene.Main; DrawMain(); return; }
        moving = true;
        if (Night) { OpenTrip(t, since); return; }
        if (open > 0) DrawMain();
        screen.DropImages();
        Curtain(open * open * (3 - 2 * open));
        var rows = theme == Theme.Pandan ? Sprites.WordSmall : Sprites.WordCaps;
        Word((W - rows[0].Length * 3) / 2, theme == Theme.Pandan ? 10 : 16, 3, t, R(Ease(since / 500) * 50));
        if (since >= 0) return;
        const int width = 58, bar = 24;
        var left = (W - width) / 2;
        Art(Sprites.Rest[guide], guide, R(left + loaded * (width - 16)), bar * 2 - 8 - Tick(180) % 2);
        for (var i = 0; i < width / 2; i++) Text(left + i * 2, bar, "■", i < loaded * width / 2 ? theme.Warn : Mix(theme.Drape, 0xffffff, 0.25));
        Center(bar + 2, LoadWords, theme.Text);
        // In a low window the hem of the curtain is close.
        AgeWords(Math.Min(bar + 4, H - 3), Mix(theme.Drape, 0xffffff, 0.6), H >= 32);
    }

    // For who turned the updates off, or whose juke cannot reach GitHub: every 90 days or so there may be a newer one.
    void AgeWords(int y, int color, bool where = true)
    {
        if (age == 0) return;
        Center(y, $"This juke is {age} days old. Paste the install line to look for a newer one.", color);
        if (where) Center(y + 1, "github.com/quoona/juke", color);
    }

    void Beams(int x, int w, int top, int floor)
    {
        var (sway, tone) = (settings.Calm ? 0 : R(Math.Sin(now / 2600) * 3), ToneOf(music.Track));
        for (var py = top; py < floor; py++)
            for (var i = 0; i < w; i++)
            {
                var (k, d) = (0.0, py - top);
                for (var n = 0; n < 3; n++)
                    if (Math.Abs(i - (w * (n + 1) * 0.25 + (n - 1) * d * 0.1 + sway * (n - 1) * d / 28.0)) < 2 + d * 0.42) k += 0.17 * (1 - d / (double)(floor - top) * 0.45);
                if (k > 0) screen.Pixel(x + i, py, Mix(theme.Bg, tone, Math.Min(0.34, k)));
            }
    }

    static readonly int[] StageCast = [Sprites.Don, Sprites.Bara, Sprites.Coc, Sprites.Vang, Sprites.Ga, Sprites.Muop];

    void Stage(int x, int w, int top, int floor)
    {
        var (t, back) = (SwapT, floor - 12);
        var (rolling, hidden) = (t < Swap, Offline && now - offAt > 700);
        if (!Still) Beams(x, w, top + 2, floor);
        Block(x + 13, back, w - 26, 1, Mix(theme.Line, theme.Dim, 0.35));
        Block(x + 13, back + 1, w - 26, 2, theme.Line);
        Block(x, floor, w, 1, Mix(theme.Line, theme.Dim, 0.35));
        screen.Clip(x, top, x + w, H * 2);
        if (!hidden) Troupe(StageCast, _ => [new(x + w * 0.29, back), new(x + w * 0.5, back), new(x + w * 0.71, back), new(x + w * 0.17, floor), new(x + w * 0.51, floor), new(x + w * 0.83, floor)], rolling ? Sprites.Coc : -1);
        screen.Unclip();
        if (rolling)
        {
            // The toad rolls the record past the band: the new one on its way to the sleeve, or the old one back out.
            var k = Part(t, 150, 1150);
            var cx = wentBack ? x - 6 + k * (w + 22) : x + w + 6 - k * (w + 22);
            screen.Clip(x, 0, x + w, H * 2);
            Disc(cx, floor - 6, 6, wentBack ? OldTone : ToneOf(music.Track), cx / 6);
            Bare(Sprites.Coc, cx - (wentBack ? 11 : -11), floor - Steps);
            screen.Unclip();
        }
        if (Offline) TechnicalBreak(x, w, top, floor);
        if (!Still) { Notes(x + 8, back - 5, theme.Warn, 1, 1, 8); Notes(x + w - 19, back - 5, theme.Text, 3, 1, 8); }
        for (var i = 0; i < w; i++) Block(x + i, top, 1, 2 + (i % 6 < 3 ? 1 : 0), Mix(theme.Drape, 0, Fold(i)));
        for (var i = 0; i < 6; i++) foreach (var px in new[] { x + i, x + w - 1 - i }) Block(px, top, 1, floor - top - (i > 3 ? 14 - (6 - i) * 2 : 0), Mix(theme.Drape, 0, Fold(i) + 0.05));
        // In the back row a jump ends at the curtain, which must not hide the mark.
        foreach (var at in crewSpots) Gasp(at.Who, at.X + at.W / 2, Math.Max(top / 2, at.Y - 1));
    }

    // No sound: the curtain comes down and two of them look for the right plug.
    void TechnicalBreak(int x, int w, int top, int floor)
    {
        var k = Smooth(Part(now - offAt, 0, 700));
        var (half, mid) = (R(w / 2.0 * k), R(x + w / 2.0));
        for (var i = 0; i < half; i++) foreach (var px in new[] { x + i, x + w - 1 - i }) { Block(px, top, 1, floor - top, Mix(theme.Drape, 0, Fold(i) + 0.08)); Block(px, floor - 2, 1, 1, theme.Warn); }
        if (k < 1) return;
        Block(mid - 9, top, 1, 5, theme.Dim);
        Block(mid + 8, top, 1, 5, theme.Dim);
        Block(mid - 13, top + 4, 26, 6, theme.Warn);
        Text(mid - 7, (top + 6) / 2, "technical break", theme.Bg, true, theme.Warn);
        var beat = now / 1700 % 1;
        var gap = beat < 0.6 ? 6 * (1 - Smooth(beat / 0.6)) : beat < 0.72 ? 0 : 6 * Smooth(Part(beat, 0.72, 0.9));
        foreach (var (who, side) in new[] { (Sprites.Don, -1), (Sprites.Ga, 1) })
        {
            var at = Bare(who, mid + side * (17 + gap / 2), floor - (beat is > 0.62 and < 0.75 ? 2 : 0) - Hop(who));
            crewSpots.Add(at with { Y = at.Y / 2, H = 5 });
        }
        var (left, far, slack) = (R(mid - 2 - gap), R(mid + 2 + gap), R(gap / 2));
        Block(mid - 13 - slack, floor - 4, left - mid + 13 + slack, 1, 0xb9b4a8);
        Block(left - 3, floor - 5, 3, 3, 0xf5ead6);
        Block(left, floor - 5, 1, 1, 0xf5ead6);
        Block(left, floor - 3, 1, 1, 0xf5ead6);
        Block(far + 3, floor - 4, mid + 12 + slack - far - 3, 1, 0xb9b4a8);
        Block(far, floor - 6, 3, 5, 0x6a5b4e);
        if (beat is > 0.6 and < 0.72) foreach (var (i, j) in new[] { (0, -9), (-3, -8), (3, -8), (-5, -6), (5, -6) }) Block(mid + i, floor + j, 1, 1, 0xfff1b8);
    }

    void DrawPandan()
    {
        const int left = 30, x = left + 3;
        var w = W - x - 3;
        for (var yy = 0; yy < H; yy++) Text(left, yy, "│", theme.Line);
        Record(3, 4);
        CoverArt(3, 2, 22);
        var y = 14;
        foreach (var line in Wrap(music.Track.Title, 25, 2)) Text(3, y++, line, theme.Text, true);
        Text(3, y++, Cut(music.Track.Artist, 25), theme.Dim);
        Text(3, y++, Cut(music.Track.Album, 25), theme.Dim);
        Like(3, ++y);
        Volume(3, ++y, theme.Text, true);
        var hint = Math.Max(y + 2, H - 15);
        foreach (var (key, name, press) in Hints(H - 4 - hint, _ => 1))
        {
            var label = $"[{key.ToUpperInvariant()}]";
            Text(3, hint, label, theme.Dim);
            Text(4 + label.Length, hint, name.ToUpperInvariant(), theme.Text);
            OnClick(3, hint++, 24, 1, press);
        }
        var marked = row < RowCount ? RowAt(row) : null;
        Text(3, H - 3, menu ? "  Change ↵  " : Inviting || marked != null && !marked.Command.StartsWith("/play") ? "  Open ↵    " : "  Play ↵    ", theme.Bg, false, theme.Text);
        OnClick(3, H - 3, 12, 1, () => Press(ConsoleKey.Enter));

        var bad = Trouble();
        var (state, coffee) = (bad?.What ?? (music.Playing ? "PLAYING FROM" : "PAUSED IN"), bad == null ? CoffeeWords : "");
        Text(x, 1, state, bad != null ? theme.Alert : theme.Dim);
        Text(x + state.Length + 1, 1, Cut(bad?.Help ?? FromName, w - state.Length - 11 - (coffee == "" ? 0 : coffee.Length + 2)), theme.Text);
        Right(x + w - 9, 1, coffee, Resting ? theme.Text : theme.Dim);
        Mark(x + w, 1, 1, theme.Bg);
        var bar = 3;
        if (Crew)
        {
            Stage(x, w, 6, 35);
            bar = 18;
            if (!music.Playing && !Offline)
            {
                var words = Asleep ? "shh, they dozed off" : Awake < 3300 ? "good morning" : "coffee break";
                Text(x + (w - words.Length) / 2, 12, words, theme.Text, false, theme.Line);
            }
        }
        var (lamps, lit) = (w / 2, music.Share * (w / 2));
        for (var i = 0; i < lamps; i++) Text(x + i * 2, bar, "■", i < (int)lit ? theme.Accent : i == (int)lit && music.Playing && !Blink ? theme.Text : Mix(theme.Line, theme.Dim, 0.3));
        SeekBar(x, bar, w, 1, x, w);
        Times(x, bar + 1, w);
        Rule(x, bar + 2, w, theme.Line);
        var tx = x;
        if (menu) MenuHead(x, bar + 3, w);
        else for (var i = 0; i < Tabs.Length; i++)
        {
            var (label, open) = (Tabs[i].ToUpperInvariant() + CountOf(i), i);
            Text(tx, bar + 3, label, i == tab ? theme.Text : theme.Dim, i == tab);
            OnClick(tx, bar + 3, label.Length, 1, () => OpenTab(open));
            tx += label.Length + 3;
        }
        if (!menu) Right(x + w, bar + 3, tab == 1 && opened != null ? "Esc back" : "← →", theme.Dim);
        Rule(x, bar + 4, w, theme.Line);
        var top = bar + 5;
        if (menu) Menu(x, top, w, H - 3 - top);
        else
        {
            if (tab == 1 && opened != null) Text(x + 1, top++, Cut(opened.Name, w - 2), theme.Text, true);
            List(x, top, w, H - 3 - top);
        }
        Rule(x, H - 3, w, theme.Line);

        var name2 = Sprites.Names[guide] + "@juke";
        Text(x, H - 2, name2, theme.Text, true);
        Text(x + name2.Length + 1, H - 2, ">", theme.Dim);
        var at = x + name2.Length + 3;
        if (typing) { Text(at, H - 2, "/search ", theme.Dim); TypedQuery(at + 8, H - 2, w - 40, theme.Accent); }
        else Text(at, H - 2, Cut(menu ? MenuWords : Inviting ? "/" + Tabs[tab].ToLowerInvariant() : marked?.Command ?? (music.Playing ? "/pause" : "/play"), w - 40), theme.Dim);
        if (NoticeWidth > 0) Right(x + w, H - 2, Cut(notice, w - 30), theme.Accent);
    }

    void TypedQuery(int x, int y, int room, int cursor)
    {
        // The end of a long query stays in sight.
        var shown = query;
        while (Screen.Width(shown) > room) shown = shown[(char.IsSurrogatePair(shown, 0) ? 2 : 1)..];
        Text(x, y, shown, theme.Text);
        if (Blink && typing) Text(x + Screen.Width(shown), y, "█", cursor);
    }
}
