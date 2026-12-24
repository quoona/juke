namespace Juke;

// Second look: one calm row. The sun is the playhead, it crosses the sky as the song goes by, behind the crew.
public partial class App
{
    void Sky(int x, int w, int top, int floor, int at, double drop, double dusk)
    {
        for (var py = top; py < floor; py++)
        {
            var low = 1 - (floor - py) / (double)(floor - top);
            Block(x, py, w, 1, Mix(theme.Bg, 0xe8943f, R(low * low * 5) / 5.0 * 0.2 * (1 - dusk * 0.75)));
            for (var i = -15; i <= 15; i++)
            {
                var down = floor - py - 0.5 + drop;
                var far = Math.Sqrt(i * i + down * down);
                if (far > 13.4 || at + i < 0 || at + i >= w) continue;
                screen.Pixel(x + at + i, py, Mix(theme.Bg, 0xb5452f, (far < 11.4 ? 0.95 : 0.4) * (Asleep || Offline ? 0.45 : music.Playing ? 1 : 0.7)));
            }
        }
    }

    // No sound: clouds over the sun, and rain.
    void Clouds(int x, int w, int top, int floor, int at)
    {
        void Blob(double cx, double cy, int rx, int ry, int color)
        {
            for (var j = -ry; j <= ry; j++)
            {
                var wide = R(rx * Math.Sqrt(1 - j * j / (ry * ry + 1.0)));
                var (from, to) = (Math.Max(x, R(cx) - wide), Math.Min(x + w, R(cx) + wide));
                if (to > from && cy + j >= top) Block(from, cy + j, to - from, 1, color);
            }
        }
        var k = Smooth(Part(now - offAt, 0, 900));
        for (var i = 0; i < 80 * k; i++) Block(x + (int)(Hash(i) * w), (int)(top + 5 + (now / 45 + Hash(i + 50) * 40) % (floor - top - 5)), 1, 1, 0x4d627a);
        foreach (var (cx, cy, r, tone) in new[] { (x + at, top + 5, 15, 0x3b414b), (x + at - 9, top + 7, 10, 0x4a515d), (x + at + 11, top + 8, 11, 0x464d58) }) Blob(cx + (1 - k) * 40, cy, r, 4, tone);
        for (var i = 0; i < 3; i++) Blob(x + (now / 500 + i * w / 3.0) % (w + 40) - 20, top + 3 + i % 2 * 2, 12, 3, 0x343a44);
    }

    static readonly int[] SkyCast = [Sprites.Muop, Sprites.Don, Sprites.Ga, Sprites.Bara, Sprites.Coc, Sprites.Vang];

    void DrawSunrise()
    {
        const int half = 53;
        var (w, t) = (W - 4, SwapT);
        var (line, turning) = ((int)(music.Share * w), t < Swap && !wentBack);
        // Next song: the sun goes down where it was, the rooster calls, a new one comes up on the left. Back: it runs back along the sky.
        var falling = turning && t < 600;
        var (at, crow) = ((int)((falling ? oldAt : shown) * w), turning && t > 500 && t < 1300);
        var dusk = Offline ? 0.8 : !turning ? 0 : falling ? Part(t, 0, 600) : 1 - Ease(Part(t, 800, 1400));
        Text(2, 1, "Juke", theme.Accent, true);
        Right(W - 11, 1, CoffeeWords, Resting ? theme.Text : theme.Dim);
        Mark(W - 2, 1, 1, theme.Bg);
        var bad = Trouble();
        Text(2, 2, Cut(bad != null ? $"{bad.What[0]}{bad.What[1..].ToLowerInvariant()}, {bad.Help}" : $"{(music.Playing ? "Playing from" : "Paused, from")} {FromName} on {DeviceWords}", w - 9), bad != null ? theme.Alert : theme.Dim);
        var floor = 5;
        if (Crew)
        {
            floor = 14;
            Sky(2, w, 8, floor * 2, at, turning ? dusk * 14 : 0, dusk);
            if (Offline) Clouds(2, w, 8, floor * 2, at);
            var gap = (w - 6 - SkyCast.Sum(WidthOf)) / 5.0;
            Place[] Places(int[] taken)
            {
                var (x, places) = (5.0, new Place[6]);
                for (var i = 0; i < 6; i++)
                {
                    var wide = WidthOf(SkyCast[Array.IndexOf(taken, i)]);
                    places[i] = new Place(R(x + wide / 2.0), floor * 2);
                    x += wide + gap;
                }
                return places;
            }
            Troupe(SkyCast, Places, crow ? Sprites.Ga : -1);
            if (Awake < 3300) Center(5, "good morning", theme.Accent, true);
            var now2 = Places(seats);
            if (crow)
            {
                var mx = now2[seats[Array.IndexOf(SkyCast, Sprites.Ga)]].X;
                Member(Sprites.Ga, mx, floor * 2 - 2);
                Text(mx - 9, 6, "cock-a-doodle-doo!", theme.Accent, true);
            }
            else if (!Still) for (var i = 0; i < 6; i += 2) Notes(now2[i].X + 9, floor * 2 - 15, i == 2 ? theme.Text : 0xf0c878, i, 1, 5);
        }
        // The crew stands on the song's progress line.
        Block(2, floor * 2, w, 1, Mix(theme.Line, theme.Dim, 0.3));
        Block(2, floor * 2, line, 1, theme.Accent);
        Block(2 + line, floor * 2, 1, 1, 0xfff0c8);
        Text(2, floor + 1, Clock(music.Position), theme.Text);
        Right(W - 2, floor + 1, Clock(music.Track.Ms), theme.Dim);
        SeekBar(2, floor, w, 1, 2, w);
        var (y, tx) = (floor + 3, 2);
        if (menu) MenuHead(tx, y, half - 2);
        else for (var i = 0; i < Tabs.Length; i++)
        {
            var open = i;
            Text(tx, y, Tabs[i], i == tab ? theme.Accent : theme.Dim, i == tab);
            OnClick(tx, y, Tabs[i].Length, 1, () => OpenTab(open));
            tx += Tabs[i].Length + 3;
        }
        var top = y + 2;
        if (menu) Menu(2, top, half - 2, H - 4 - top);
        else
        {
            if (tab == 1 && opened != null) Text(3, top++, Cut(opened.Name, half - 4), theme.Text, true);
            List(2, top, half - 2, H - 4 - top);
        }
        for (var yy = y; yy < H - 4; yy++) Text(half + 1, yy, "│", theme.Line);
        // Without the crew there is room for a bigger cover, with the title under it.
        var size = Math.Clamp((Crew ? H - 4 - y : H - 8 - y) * 2, 10, Math.Clamp(W - half - 33, 10, Crew ? 40 : 36)) & ~1;
        var (cx, side) = (half + 4, half + 4 + size + 9);
        if (!help) { Record(cx, y * 2, size); CoverArt(cx, y, size); }
        var (under, ty) = Crew ? (side, y) : (cx, y + size / 2 + 1);
        foreach (var words in Wrap(music.Track.Title, W - 2 - under, Crew ? 3 : 1)) Text(under, ty++, words, theme.Text, true);
        Text(under, ty++, Cut(music.Track.Artist, W - 2 - under), theme.Text);
        Text(under, ty++, Cut(music.Track.Album, W - 2 - under), theme.Dim);
        ty = Crew ? ty + 1 : y;
        Like(side, ty++);
        var volume = $"Volume {music.Volume}%   ";
        OnClick(side + volume.Length, ty, 1, 1, () => SetVolume(music.Volume - 10));
        OnClick(side + volume.Length + 2, ty, 1, 1, () => SetVolume(music.Volume + 10));
        Text(side, ty++, volume + "- +", theme.Dim);
        OnClick(side, ty, 15, 1, ToggleShuffle);
        OnClick(side, ty + 1, 15, 1, NextRepeat);
        Text(side, ty++, $"Shuffle {(music.Shuffle ? "on " : "off")}   S", music.Shuffle ? theme.Accent : theme.Dim);
        Text(side, ty, $"Repeat {music.Repeat switch { "off" => "off", "track" => "one", _ => "on " }}    R", music.Repeat != "off" ? theme.Accent : theme.Dim);
        Rule(2, H - 3, w, theme.Line);
        if (typing)
        {
            Text(2, H - 2, "Search", theme.Accent);
            TypedQuery(9, H - 2, w - 55, theme.Accent);
            Right(W - 2, H - 2, string.Join("   ", Hints().Select(h => h.Key + " " + h.Name)), theme.Dim);
            return;
        }
        var kx = 2;
        foreach (var (key, name, press) in Hints(W - 3 - NoticeWidth, words => words.Length + 4))
        {
            Text(kx, H - 2, key, theme.Accent);
            Text(kx + key.Length + 1, H - 2, name, theme.Dim);
            OnClick(kx, H - 2, key.Length + name.Length + 1, 1, press);
            kx += key.Length + name.Length + 4;
        }
        if (NoticeWidth > 0) Right(W - 2, H - 2, Cut(notice, w), theme.Accent);
    }
}
