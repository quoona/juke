namespace Juke;

public record Theme(string Name, string Title, string About, int Bg, int Text, int Dim, int Line, int Select, int Accent, int Alert, int Warn, int Drape)
{
    public static readonly Theme Pandan = new("pandan", "Band on stage", "Six players, stage lights, warm and dark", 0x15110e, 0xf5ead6, 0x9a8d7b, 0x2e2620, 0x2a221c, 0xa3c76d, 0xec6f55, 0xe8b04b, 0x7d2b25);
    public static readonly Theme Sunrise = new("sunrise", "Sunrise", "One calm row, the sun follows the song", 0x14161a, 0xd6d3cb, 0x96938a, 0x33363d, 0x2a2d34, 0xe8b04b, 0xe88a7b, 0xe8b04b, 0x37435a);
    public static readonly Theme Night = new("nightdrive", "Night drive", "A van at night, every album is another place", 0x0d1128, 0xf1ecdf, 0x9aa0c9, 0x2b3368, 0x2a3270, 0xff8b74, 0xff7a6b, 0xffd166, 0x10142e);
    public static readonly Theme[] All = [Pandan, Sunrise, Night];
}

// Drawing helpers, the crew and the small acts that all three looks share.
public partial class App
{
    const double Swap = 1500, MixTime = 900, Move = 1500, Never = -99_999;

    record struct Spot(int X, int Y, int W, int H, Action<int> Act);
    record struct Seat(int Who, int X, int Y, int W, int H);
    record struct Place(double X, double Feet);

    readonly List<Spot> spots = [];
    readonly List<Seat> crewSpots = [];

    // ---- plain drawing

    int W => screen.W;
    int H => screen.H;

    static int R(double v) => (int)Math.Floor(v + 0.5);
    static int Mix(int from, int to, double amount) => Screen.Mix(from, to, amount);
    static double Ease(double t) => 1 - Math.Pow(1 - Math.Clamp(t, 0, 1), 3);
    static double Part(double t, double from, double to) => Math.Clamp((t - from) / (to - from), 0, 1);
    static double Smooth(double t) => t * t * (3 - 2 * t);
    static double Hash(double n) { var v = Math.Sin(n * 127.1 + 3.7) * 43758.5453; return v - Math.Floor(v); }
    static int Mod(int a, int b) => (a % b + b) % b;
    int Tick(double every) => (int)(now / every);

    void Text(double x, int y, string words, int color, bool bold = false, int? bg = null) => screen.Text((int)Math.Floor(x), y, words, color, bg, bold);
    void Center(int y, string words, int color, bool bold = false) => Text((W - Screen.Width(words)) / 2, y, words, color, bold);
    void Right(int x, int y, string words, int color, bool bold = false) => Text(x - Screen.Width(words), y, words, color, bold);
    void Block(double x, double py, double w, double h, int color) => screen.Block(R(x), R(py), R(w), R(h), color);
    void Fill(int x, int y, int w, int color) => Text(x, y, new string(' ', Math.Max(0, w)), color, false, color);
    void Rule(int x, int y, int w, int color) => Text(x, y, new string('─', Math.Max(0, w)), color);
    void OnClick(int x, int y, int w, int h, Action act) => spots.Add(new Spot(x, y, w, h, _ => act()));

    static string Cut(string words, int width)
    {
        if (Screen.Width(words) <= width) return words;
        var (end, used) = (0, 0);
        foreach (var rune in words.EnumerateRunes())
        {
            if ((used += Screen.Width(rune)) > width - 1) break;
            end += rune.Utf16SequenceLength;
        }
        return width < 1 ? "" : words[..end].TrimEnd() + "…";
    }

    static List<string> Wrap(string words, int width, int max)
    {
        List<string> lines = [];
        var line = "";
        foreach (var word in words.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            if (line != "" && Screen.Width(line) + 1 + Screen.Width(word) > width) { lines.Add(line); line = word; }
            else line = line == "" ? word : line + " " + word;
        lines.Add(line);
        if (lines.Count > max) { lines[max - 1] += " " + string.Join(' ', lines.Skip(max)); lines.RemoveRange(max, lines.Count - max); }
        return [.. lines.Select(l => Cut(l, width))];
    }

    static string Clock(int ms) => $"{ms / 60000}:{ms / 1000 % 60:00}";

    void Stamp(string[] rows, double x, double py, Func<char, int> color)
    {
        for (var r = 0; r < rows.Length; r++)
            for (var c = 0; c < rows[r].Length; c++)
                if (rows[r][c] != '.' && color(rows[r][c]) is >= 0 and var paint) screen.Pixel(R(x) + c, R(py) + r, paint);
    }
    void Stamp(string[] rows, double x, double py, int color) => Stamp(rows, x, py, _ => color);

    // ---- the crew

    void Art(string[] rows, int who, int x, int py, int scale = 1)
    {
        var (drift, colors, winks) = (Tick(700) % 2, Sprites.Colors[who], Winks(who) || Yawner == who);
        for (var r = 0; r < rows.Length; r++)
            for (var c = 0; c < rows[r].Length; c++)
                if (rows[r][c] is not '.' and var ch && !(ch == 'M' && (r + drift) % 3 == 0))
                    screen.Block(x + c * scale, py + r * scale, scale, scale, colors[winks && ch == 'K' && r + 1 < rows.Length && rows[r + 1][c] == 'K' ? 'B' : ch]);
    }

    // Now and then one of them blinks. Each turn belongs to one, so it is never two at once, and it has nothing to do with the music.
    const double Turn = 2400, Wink = 150;
    double WinkAt { get { var turn = Math.Floor(now / Turn); return (turn + Hash(turn) * 0.9) * Turn; } }
    bool Winks(int who) => now >= WinkAt && now < WinkAt + Wink && who == (int)(Hash(Math.Floor(now / Turn) + 0.5) * 6);
    double NextWink => now < WinkAt ? WinkAt - now : now < WinkAt + Wink ? WinkAt + Wink - now : Turn - now % Turn;

    double BeatLength(int who) => Sprites.Tempo[who] * (music.Volume > 0 ? 1 : 2) * (settings.Calm ? 2.5 : 1);
    double Pulse(int who) => now / BeatLength(who) + who * 0.4;
    int Beat(int who) => (int)Pulse(who);
    static int WidthOf(int who) => Sprites.Band[who][0][0].Length;

    Seat Play(int who, double middle, int feet, int scale = 1)
    {
        var (beat, length) = (Beat(who), BeatLength(who));
        var (into, air) = ((Pulse(who) - beat) * length, Math.Min(length, 360));
        var rows = into < Math.Clamp(length * 0.35, 80, 150) ? Sprites.Between[who][1 - beat % 2] : Sprites.Band[who][beat % 2];
        // Whoever sits at something heavy stays down.
        var hops = beat % 4 == 1 && who is not (Sprites.Bara or Sprites.Muop or Sprites.Coc);
        var hop = hops && into < air ? R(Math.Sin(into / air * Math.PI) * (settings.Calm ? 1 : 2) * scale) : 0;
        if (who == Sprites.Vang && hops && into > air / 2 && into < air + 90) rows = [.. Sprites.Ears, .. rows[Sprites.Ears.Length..]];
        // The chicken bends its knees before a hop and after it.
        if (who == Sprites.Ga && (hops && into >= air && into < air + 90 || beat % 4 == 0 && length - into < 90)) rows = [.. rows.Where((_, r) => r != 9)];
        var (x, py) = (R(middle - WidthOf(who) * scale / 2.0), feet - rows.Length * scale - hop);
        Art(rows, who, x, py, scale);
        Gape(who, x + Sprites.Heads[who].X * scale, py + Sprites.Heads[who].Y * scale, scale, -1, 7);
        return new Seat(who, x, py, WidthOf(who) * scale, rows.Length * scale);
    }

    Seat Rest(int who, double middle, int feet, int scale = 1)
    {
        var (x, py) = (R(middle - 7 * scale), feet - 8 * scale);
        Art(Sprites.Rest[who], who, x, py, scale);
        Gape(who, x, py, scale);
        return new Seat(who, x, py, 16 * scale, 8 * scale);
    }

    Seat Bare(int who, double middle, double feet)
    {
        var (x, py) = (R(middle - 5), R(feet) - 8);
        Art(Sprites.Bare[who], who, x, py);
        Gape(who, x, py);
        return new Seat(who, x, py, 10, 8);
    }

    Seat Nap(int who, double middle, int feet)
    {
        var low = (int)(now / 1700 + who * 0.4) % 2 == 1;
        var rows = low ? [.. Sprites.Naps[who].Where((_, r) => r != 5)] : Sprites.Naps[who];
        var (x, py) = (R(middle - 5), feet - rows.Length);
        Art(rows, who, x, py);
        if (who is Sprites.Bara or Sprites.Don) Zzz(x + 9, py - 3, who);
        return new Seat(who, x, py, 10, rows.Length);
    }

    // Volume at zero: the instruments are gone, the gestures stay.
    Seat Mime(int who, double middle, int feet) => Bare(who, middle + (Beat(who) % 4) switch { 1 => 1, 3 => -1, _ => 0 }, feet - Beat(who) % 2);

    void Zzz(double x, double py, int seed)
    {
        var life = (now / 3400 + seed * 0.31) % 1;
        if (life < 0.8) Stamp(Sprites.Zed, x + life * 5, py - life * 8, Mix(theme.Text, theme.Bg, life * 0.9));
    }

    void Notes(double x, double py, int color, int seed, int scale = 1, int rise = 9)
    {
        if (settings.Calm) return;
        for (var i = 0; i < (rise < 8 ? 1 : 2); i++)
        {
            var life = (now / 2600 + seed * 0.37 + i * 0.5) % 1;
            if (life > 0.8) continue;
            var (rows, tone) = (NoteFor((i + seed) % 2 == 1), Mix(color, theme.Bg, life * 0.9));
            var (nx, ny) = (R(x + i * 5 * scale + Math.Sin(life * 7 + seed) * 1.5 * scale), R(py - life * rise * scale));
            for (var r = 0; r < rows.Length; r++)
                for (var c = 0; c < rows[r].Length; c++) if (rows[r][c] == 'T') screen.Block(nx + c * scale, ny + r * scale, scale, scale, tone);
        }
    }

    string[] NoteFor(bool pair) => music.Volume == 0 ? Sprites.Hush : pair ? Sprites.Pair : Sprites.Note;
    int Steps => Tick(90) % 2;

    // How long ago something made it jump: the music came back, or a click.
    double Startled(int who) => now - Math.Max(woke, who == poked ? pokedAt : Never);
    int Hop(int who) => Startled(who) is < 450 and var up ? R(Math.Sin(up / 450 * Math.PI) * (Roomy ? 4 : 2)) : 0;
    void Gasp(int who, double x, int y) { if (Startled(who) < 700) Text(x, y, "!", theme.Warn, true); }

    void Member(int who, double middle, int feet)
    {
        var (up, threw) = (Startled(who), now - heartAt);
        var jump = up < 450 ? Hop(who) : who == thrower && threw < 350 ? R(Math.Sin(threw / 350 * Math.PI) * 3) : 0;
        var at = Rising && RiseT(who) < Reach ? Stretch(who, middle, feet) : Asleep && up > 700 ? Nap(who, middle, feet) : Still ? Rest(who, middle, feet - jump) : music.Volume > 0 ? Play(who, middle, feet - jump) : Mime(who, middle, feet - jump);
        Gasp(who, at.X + at.W / 2, at.Y / 2 - 1);
        if (who == Sprites.Ga && music.Volume == 0 && !Still && now - hushAt < 1600) Text(middle - 1, at.Y / 2 - 1, "shh", theme.Text, true);
        crewSpots.Add(at with { Y = at.Y / 2, H = (at.H + 1) / 2 + 1 });
    }

    // The places are new at each start and after each sleep, the instruments stay. The checks always get the same places,
    // or with JUKE_SEATS those of that number, and then the crew dozes off within seconds.
    static readonly int? Seed = !Store.Pretend ? null : int.TryParse(Environment.GetEnvironmentVariable("JUKE_SEATS"), out var number) ? number : 0;
    static readonly Random Dice = Seed is { } seed ? new(seed) : new();
    static readonly double Doze = Seed > 0 ? 6000 : 300_000;

    // home: the place of each without shuffle. seats: where they are now. oldSeats: where they were before the last move.
    int[] home = NewHome([]), seats, oldSeats;

    static int[] NewHome(int[] old)
    {
        int[] places = [0, 1, 2, 3, 4, 5];
        if (Seed != 0) do Dice.Shuffle(places); while (old.Where((place, i) => place == places[i]).Any());
        return places;
    }

    // Shuffle sends everyone to somebody else's place, turning it off brings them home. A favourite always gets the middle.
    void Reseat(double at)
    {
        int[] places = [.. home.Select(place => music.Shuffle ? (place + 3) % 6 : place)];
        if (Favourite >= 0)
        {
            var (its, there) = (Array.IndexOf(Night ? Cabin : theme == Theme.Sunrise ? SkyCast : StageCast, Favourite), Array.IndexOf(places, Night ? 5 : theme == Theme.Sunrise ? 2 : 4));
            (places[its], places[there]) = (places[there], places[its]);
        }
        (oldSeats, seats, mixAt) = (seats, places, at);
    }
    double MixT => Math.Clamp((now - mixAt) / MixTime, 0, 1);

    void Troupe(int[] cast, Func<int[], Place[]> places, int away)
    {
        var t = MixT;
        var to = places(seats);
        var from = t < 1 ? places(oldSeats) : to;
        var k = Smooth(t);
        foreach (var (who, x, feet) in cast.Select((who, j) =>
        {
            var b = to[seats[j]];
            var a = t < 1 ? from[oldSeats[j]] : b;
            return (who, X: a.X + (b.X - a.X) * k, Feet: R(a.Feet + (b.Feet - a.Feet) * k));
        }).OrderBy(m => m.Feet))
        {
            if (who == away) continue;
            if (t is 0 or 1) { Member(who, x, feet); continue; }
            var at = Bare(who, x, feet - R(Math.Abs(Math.Sin(t * Math.PI * 4)) * 3));
            crewSpots.Add(at with { Y = at.Y / 2, H = 5 });
        }
    }

    // ---- small acts for what just happened. None of them holds a key back, and all of them stay away while the crew is hidden.

    double SwapT => Crew ? now - swapAt : 1e9;
    int OldTone => ToneOf(before ?? music.Track);

    void Disc(double cx, double cy, int r, int tone, double turn)
    {
        for (var j = -r; j <= r; j++)
            for (var i = -r; i <= r; i++)
            {
                var far = Math.Sqrt(i * i + j * j);
                if (far > r + 0.3) continue;
                var shine = Math.Cos(2 * (Math.Atan2(j, i) - turn)) > 0.93;
                screen.Pixel(R(cx + i), R(cy + j), far < r / 3.0 ? tone : Mix(theme.Line, theme.Dim, shine ? 0.5 : R(far) % 2 == 1 ? 0.28 : 0.2));
            }
    }

    // Slides out of the sleeve when music plays, goes back when it stops. For another song the old one goes in first.
    void Record(int x, int py, int size = 22)
    {
        var (since, r, t) = (now - Math.Max(changed, stopped), R(size * 0.41), SwapT);
        var (sleeve, tone, turn) = (Still ? 1 - Ease(since / 400) : Ease((now - changed - 150) / 500), ToneOf(music.Track), Still ? 0 : Tick(settings.Calm ? 400 : 130) * 0.32);
        if (t < Swap && rewind && theme != Theme.Pandan) { sleeve = 1; if (t < 900) turn = -Tick(45) * 0.32; }
        else if (t < Swap)
        {
            sleeve = t < 250 ? wasOut ? 1 - Ease(t / 250) : 0 : Still ? 0 : Ease((t - 1100) / 400);
            if (t < 250) tone = OldTone;
        }
        Disc(x + size - r - 2 + (r * 0.55 + 1) * sleeve, py + size / 2, r, tone, turn);
    }

    // Album art stays as Spotify made it. While the page around it still moves, and until it has arrived, there is a plain card.
    void CoverArt(int x, int y, int cells)
    {
        if (!moving && CoverFor(cells) is byte[] sixel) { screen.Image(x, y, cells, cells / 2, sixel); return; }
        if (Screen.Takes == Screen.Art.None && tones.ContainsKey(music.Track.CoverUrl)) { Sleeve(x, y, cells); return; }
        var (py, card, blank) = (y * 2, Mix(theme.Line, ToneOf(music.Track), 0.18), music.Track.CoverUrl == "");
        Block(x + 1, py, cells - 2, cells, card);
        Block(x, py + 1, cells, cells - 2, card);
        if (!blank) return;
        var scale = Math.Max(1, cells / 11);
        for (var r = 0; r < Sprites.Pair.Length; r++)
            for (var c = 0; c < Sprites.Pair[r].Length; c++)
                if (Sprites.Pair[r][c] == 'T') Block(x + (cells - Sprites.Pair[r].Length * scale) / 2 + c * scale, py + (cells - Sprites.Pair.Length * scale) / 2 + r * scale, scale, scale, Mix(card, ToneOf(music.Track), 0.45));
    }

    // Where the terminal takes no pictures: a sleeve of juke's own, the same one for an album each time. Only its colour is from the cover,
    // because Spotify wants the cover as it is or not at all. The last line says where to see it.
    void Sleeve(int x, int y, int cells)
    {
        const int night = 0x0b0a12;
        var (py, tone, scale, who, ground) = (y * 2, ToneOf(music.Track), Math.Max(1, (cells - 2) / 10), music.Track.Sleeve % 6, music.Track.Sleeve / 6);
        var (deep, lit, floor) = (Mix(tone, night, 0.62), Mix(tone, night, 0.3), cells - 2);
        for (var j = 0; j < cells; j++)
            for (var i = 0; i < cells; i++)
            {
                if (i % (cells - 1) == 0 && j % (cells - 1) == 0) continue;
                // The grounds are drawn for 22 by 22: the sun, stripes, the moon and stars, a hill.
                var (u, v) = (i * 22.0 / cells, j * 22.0 / cells);
                var on = ground switch { 0 => double.Hypot(u - 10.5, v - 8.5) < 8.6, 1 => (i + j) % 6 < 3, 2 => (i * 7 + j * 13) % 23 == 0 || double.Hypot(u - 17.5, v - 3) < 2.4, _ => v > 9 + Math.Sin(u / 3) * 2 };
                screen.Pixel(x + i, py + j, j >= floor ? night : on ? lit : deep);
            }
        var rows = Sprites.Bare[who];
        Art(rows, who, x + (cells - rows[0].Length * scale) / 2, py + Math.Max(0, floor - rows.Length * scale - 1), scale);
        if (scene != Scene.Main) return;
        var words = cells < 20 ? "[O] cover" : "[O] see the cover";
        Text(x + (cells - words.Length) / 2, y + cells / 2 - 1, words, Mix(tone, 0xf5ead6, 0.55));
    }

    readonly Dictionary<(int, int), byte[]> marks = [];

    // Whose songs and covers these are: Spotify's mark, or its name where the terminal takes no pictures. x is where it ends.
    void Mark(int x, int y, int down, int background)
    {
        if (Screen.Takes == Screen.Art.None) { Right(x, y, "Spotify", theme.Dim); return; }
        // Not on a page that slides, and nothing may lie on it.
        if (moving || help && Night) return;
        if (!marks.TryGetValue((down, background), out var code)) marks[(down, background)] = code = Cover.Mark(down, background);
        screen.Image(x - Cover.MarkColumns, y, Cover.MarkColumns, Cover.MarkRows, code);
    }

    // Liking a song throws a heart up, taking it back lets one fall and break.
    void HeartAct()
    {
        var t = now - heartAt;
        if (!Crew || t > 1300 || crewSpots.Count == 0) return;
        var who = crewSpots.Find(a => a.Who == thrower) is { W: > 0 } found ? found : crewSpots[0];
        var (x, top, k) = (who.X + who.W / 2 - 3, who.Y * 2 - 5, t / 1300);
        if (heartUp)
        {
            Stamp(Sprites.Heart, x + Math.Sin(k * 9) * 2, top - Ease(k) * Math.Min(17, top - 1), Mix(theme.Alert, theme.Bg, k > 0.7 ? (k - 0.7) * 2.4 : 0));
            return;
        }
        // It falls beside them, or in front of the van, so it never lands on a face.
        var (fall, gap, tone) = (Part(t, 0, 420), Part(t, 420, 700) * 4, Mix(theme.Alert, theme.Bg, 0.3 + Part(t, 700, 1300) * 0.6));
        var py = Night ? 25 + fall * fall * 5 : theme == Theme.Sunrise ? 20 + fall * fall * 2 : top + 4 + fall * fall * (who.H * 2 - 7);
        var side = theme != Theme.Pandan ? x : who.X + who.W + 5;
        Stamp([.. Sprites.Heart.Select(r => r[..3])], side - gap, py, tone);
        Stamp([.. Sprites.Heart.Select(r => r[3..])], side + 3 + gap, py, tone);
    }

    // Waiting for search results: the dog goes through the shelves with a torch.
    void Torch(int x, int y, int w, int room)
    {
        var (under, feet, span) = (Night ? Paper : theme.Bg, (y + room) * 2, w - 16);
        var lap = (int)(now / 38) % (span * 2);
        var right = lap < span;
        var (middle, hand) = (x + 8 + (right ? lap : span * 2 - lap), feet - 5);
        var (hx, lean) = (middle + (right ? 6 : -6), (right ? 1 : -1) * (0.5 + Math.Sin(now / 420) * 0.35));
        bool Lit(int at, int py) => Math.Abs(at - hx - (hand - py) * lean) < 1.5 + (hand - py) * 0.42;
        for (var py = y * 2; py < hand; py++) for (var i = 0; i < w; i++) if (Lit(x + i, py)) screen.Pixel(x + i, py, Mix(under, theme.Warn, 0.14));
        for (var r = 0; r < room; r++)
            foreach (var (from, wide) in new[] { (3, 12 + (int)(Hash(r + 3) * 14)), ((int)(w * 0.52), 7 + (int)(Hash(r + 60) * 8)) })
                for (var i = from; i < from + wide; i++)
                {
                    var py = (y + r) * 2 + 1;
                    screen.Pixel(x + i, py, py < hand && Lit(x + i, py) ? Mix(under, theme.Warn, 0.75) : Mix(under, theme.Dim, 0.18));
                }
        Bare(Sprites.Vang, middle, feet - Steps);
        Block(hx - (right ? 2 : 1), hand, 4, 2, 0xb9b4a8);
        Block(hx + (right ? 2 : -2), hand, 1, 2, 0xfff1b8);
    }

    // Moving the music to another device: two of the crew carry the speaker over.
    void Haul(int x, int w, int feet)
    {
        const int speaker = 13;
        string[][] icons = [.. devices.Select(d => d.Kind.ToLowerInvariant() switch { "computer" => Sprites.Laptop, "smartphone" or "tablet" => Sprites.Phone, _ => Sprites.Shelf })];
        var gap = (w - 2 - speaker - icons.Sum(i => i[0].Length)) / (icons.Length + 1.0);
        if (gap < 1) return;
        // Where each one stands when the speaker is next to number at. The last place is the speaker's.
        double[] Places(int at)
        {
            var (left, places) = (x + 1 + gap, new double[icons.Length + 1]);
            for (var i = 0; i < icons.Length; i++)
            {
                places[i] = left;
                left += icons[i][0].Length + gap;
                if (i == at) { places[^1] = left - gap + 5; left += speaker; }
            }
            return places;
        }
        var here = devices.FindIndex(IsCurrent);
        var (stand, k) = (Places(here), carry is { } go ? Smooth(Part(now - go.At, 100, Move - 100)) : 0);
        if (carry is { } way)
        {
            var goal = Places(way.To);
            if (way.From >= 0) stand = [.. Places(way.From).Zip(goal, (a, b) => a + (b - a) * k)]; else stand = goal;
        }
        Block(x + 1, feet, w - 2, 1, Mix(theme.Line, theme.Dim, 0.3));
        for (var i = 0; i < icons.Length; i++) Stamp(icons[i], stand[i], feet - icons[i].Length, Mix(theme.Line, theme.Dim, i == here && carry == null ? 1 : 0.45));
        var px = stand[^1];
        static int Paint(char ch) => ch switch { 'T' => 0xb5713d, 'O' => 0x2a1c18, _ => 0xe8b04b };
        if (carry == null)
        {
            if (here < 0) return;
            Stamp(Sprites.Speaker, px - 3, feet - 8, Paint);
            if (!Still && music.Volume > 0) for (var i = 0; i < 2; i++) if ((Tick(260) + i) % 3 != 0) Block(R(px) + 5 + i * 2, feet - 6 - i, 1, 3 + i * 2, theme.Warn);
            return;
        }
        Bare(Sprites.Don, px - 7, feet - Steps);
        Bare(Sprites.Bara, px + 8, feet - 1 + Steps);
        Stamp(Sprites.Speaker, px - 3, feet - 10, Paint);
    }

    // ---- what all looks have in common

    bool Night => theme == Theme.Night;
    static string Dots(double now) => "⠋⠙⠹⠸⠼⠴⠦⠧⠇⠏"[(int)(now / 80) % 10].ToString();
    bool Blink => Tick(500) % 2 == 0;
    string LikeWords => liked == true ? "♥ Liked" : NoApp ? "♡ Like" : "♡ Not liked";
    int LikeColor => liked == true ? theme.Alert : theme.Dim;

    // What looks like a button is one.
    void Like(int x, int y)
    {
        Text(x, y, LikeWords, LikeColor);
        OnClick(x, y, LikeWords.Length, 1, ToggleLike);
    }

    string RepeatWord => "REPEAT " + (music.Repeat switch { "off" => "OFF", "track" => "ONE", _ => "ON" });

    // The everyday keys, the same in every look. The rest is behind ?.
    List<(string Key, string Name, Action Press)> Hints()
    {
        if (typing) return [("Enter", "play", () => Press(ConsoleKey.Enter)), ("↑ ↓", "choose", () => Press(ConsoleKey.DownArrow)), ("Esc", "close", () => Press(ConsoleKey.Escape))];
        (string, string, Action) Key(string key, string name) => (key, name, () => Press(key == "Space" ? ' ' : char.ToLowerInvariant(key[0])));
        List<(string, string, Action)> all = [Key("Space", music.Playing ? "pause" : "play"), Key("N", "next"), Key("B", "back"), Key("/", "search"), Key("A", "queue"), Key("L", liked == true ? "unlike" : "like"),
            Key("M", settings.Crew ? "hide crew" : "show crew"), Key("O", "open in Spotify"), Key("?", "all keys"), ("Esc", !menu ? "settings" : theme == Theme.Pandan ? "close settings" : "close", () => (menu, sure) = (!menu, false))];
        if (settings.Crew && !Crew) all.RemoveAt(6);
        return all;
    }

    // What does not fit is left out, but never the last two: they show all the others.
    List<(string Key, string Name, Action Press)> Hints(int room, Func<string, int> size)
    {
        var all = Hints();
        while (all.Count > 2 && all.Sum(h => size(h.Key + h.Name)) > room) all.RemoveAt(all.Count - 3);
        return all;
    }

    void Times(int x, int y, int w)
    {
        Text(x, y, Clock(music.Position), theme.Text);
        Right(x + w, y, Clock(music.Track.Ms), theme.Dim);
        var mid = x + w / 2;
        Right(mid - 2, y, "[S] SHUFFLE " + (music.Shuffle ? "ON" : "OFF"), music.Shuffle ? theme.Accent : theme.Dim);
        Text(mid + 2, y, "[R] " + RepeatWord, music.Repeat != "off" ? theme.Accent : theme.Dim);
        OnClick(mid - 17, y, 15, 1, ToggleShuffle);
        OnClick(mid + 2, y, 14, 1, NextRepeat);
    }

    void Volume(int x, int y, int lit, bool number = false)
    {
        Text(x, y, "VOL", theme.Dim);
        for (var i = 0; i < 10; i++) Text(x + 4 + i, y, "■", i < music.Volume / 10.0 ? lit : theme.Line);
        var zero = x + 3;
        spots.Add(new Spot(x + 4, y, 10, 1, cx => SetVolume((cx - zero) * 10)));
        if (number) { Text(x + 15, y, music.Volume.ToString(), theme.Dim); x += 4; }
        Text(x + 15, y, "[- +]", theme.Dim);
        OnClick(x + 16, y, 1, 1, () => SetVolume(music.Volume - 10));
        OnClick(x + 18, y, 1, 1, () => SetVolume(music.Volume + 10));
    }

    void SeekBar(int x, int y, int w, int h, int left, int wide) => spots.Add(new Spot(x, y, w, h, cx => SeekTo((int)(Math.Clamp((cx - left) / (double)wide, 0, 0.999) * music.Track.Ms))));

    // What is missing here, and the one key that gets it.
    void Invite(int x, int y, int w, int room)
    {
        var (what, then) = tab switch
        {
            1 => ("Your playlists need", "Then all of them are here."), 2 => ("Likes need", "Then L keeps the song you hear."),
            3 => ("Search needs", "Then type any song or artist here."), _ => ("Other devices need", "Then the music moves to any of them.")
        };
        var keys = Words(x, y, w, room, what + " your own app at Spotify", "One form, once. " + then) + 1;
        if (keys < y + room)
        {
            Text(x, keys, " Enter ", theme.Bg, true, theme.Accent);
            Text(x + 8, keys, "open the form", theme.Text);
            Text(x + 25, keys, " Esc ", theme.Text, false, Mix(theme.Bg, theme.Accent, 0.34));
            Text(x + 31, keys, "back", theme.Text);
            OnClick(x, keys, 21, 1, MakeApp);
            OnClick(x + 25, keys, 10, 1, () => OpenTab(0));
        }
        if (!Crew || w < 80 || room < 10) return;
        // Vang waits at the empty record shelf.
        var (left, floor) = (x + w - 17, (y + room) * 2 - 2);
        for (var i = 0; i < 3; i++) Block(left, floor - 17 + i * 6, 16, 1, 0x7a4c2a);
        foreach (var post in new[] { left, left + 15 }) Block(post, floor - 17, 1, 17, 0x4a3020);
        Block(left - 15, floor, 32, 1, theme.Line);
        Bare(Sprites.Vang, left - 8, floor);
    }

    // Nothing in the list, and without an app nobody to ask for one.
    void Alone(int x, int y, int w, int room)
    {
        if (music.Track == Track.None) Words(x, y, w, room, "Play a song on your phone", "and pick juke there, with the devices icon next to the song.");
        else Words(x, y, w, room, "Space goes on where you stopped", FromName + ", same song, same second. No phone needed.");
    }

    // In place of a list. Gives back the line below.
    int Words(int x, int y, int w, int room, string title, string more)
    {
        var end = y + room;
        if (room > 5) y++;
        Text(x, y++, Cut(title, w), theme.Text, true);
        foreach (var line in Wrap(more, w, 2)) if (y < end) Text(x, y++, line, theme.Dim);
        return y;
    }

    // The open tab.
    void List(int x, int y, int w, int room)
    {
        if (room < 1) return;
        var all = RowCount;
        row = Math.Clamp(row, 0, Math.Max(0, all - 1));
        listRoom = room;
        if (Looking)
        {
            if (Crew && room > 5) Torch(x, y, w, room); else Text(x + 1, y, "Looking...", theme.Dim);
            return;
        }
        if (Inviting) { Invite(x + 3, y, w - 6, room); return; }
        if (all == 0 && tab == 0 && NoApp && !soloist.Here) { Alone(x + 3, y, w - 6, room); return; }
        if (all == 0) { Text(x + 1, y, Cut(EmptyWords, w - 2), theme.Dim); return; }
        var (first, artist) = (Math.Clamp(row - room / 2, 0, Math.Max(0, all - room)), (int)(w * 0.52));
        for (var i = first; i < Math.Min(all, first + room); i++)
        {
            var (line, on, yy, at) = (RowAt(i), i == row, y + i - first, i);
            if (on) Fill(x, yy, w, theme.Select);
            Text(x + 1, yy, on ? Night ? "▶" : "›" : line.Live ? "•" : " ", theme.Accent);
            Text(x + 3, yy, Cut(line.Left, artist - 5), line.Live ? theme.Accent : theme.Text);
            Text(x + artist, yy, Cut(line.Mid, w - artist - Screen.Width(line.Right) - 3), theme.Dim);
            Right(x + w - 1, yy, line.Right, theme.Dim);
            OnClick(x, yy, w, 1, () => { if (row == at) line.Go(); else row = at; });
        }
        if (tab == 4 && Crew && devices.Count is > 0 and < 6 && room - all >= 6) Haul(x, w, (y + room) * 2 - 2);
    }
}
