namespace Juke;

// Third look: a night drive. The van is the playhead, and every album takes the crew somewhere else.
public partial class App
{
    const int Paper = 0x151b3e, Edge = 0x4a559c, Shade = 0x090c20, Road = 0x20244a, Ahead = 0x3a427d, Glow = 0xffd166, Moon = 0xf6ecc9, VanLength = 60;
    static readonly int[] NightSky = [0x0c1029, 0x11173a, 0x18204b, 0x212c5e];

    // Flat shapes on purpose: when they scroll only their edges change, so the terminal has little to redraw.
    void Land(int place, int w, double d, (int From, int To)? busy = null)
    {
        void P(int x, int py, int h, int color) => screen.Block(x, py, 1, h, color);
        var (far, mid, near) = ((int)Math.Floor(d * 0.2), (int)Math.Floor(d * 0.5), (int)Math.Floor(d));
        for (var i = 0; i < 4; i++) Block(0, new[] { 0, 6, 11, 15 }[i], w, new[] { 6, 5, 4, 6 }[i], NightSky[i]);
        for (var i = 0; i < 32; i++) if ((Tick(900) + i) % 7 != 0) P((int)(Hash(i) * w), (int)(Hash(i + 90) * 12), 1, i % 8 != 0 ? 0x3d4780 : 0xa9b0dc);
        var mx = w - 24;
        for (var j = -4; j <= 4; j++) for (var i = -4; i <= 4; i++) if (i * i + j * j < 19 && (i - 2) * (i - 2) + (j + 1) * (j + 1) > 11) P(mx + i, 6 + j, 1, Moon);
        for (var x = 0; x < w; x++)
        {
            var (f, m) = (x + far, x + mid);
            if (place == 0)
            {
                var isle = (int)Math.Max(0, 6 - Math.Abs(Mod(f, 97) - 40) / 3.0);
                P(x, 17 - isle, isle, 0x1b2852); P(x, 17, 9, 0x173458); P(x, 26, 4, 0x6b5548);
                if (Hash(Math.Floor(m / 23.0)) > 0.6 && Mod(m, 23) == 9) { P(x, 16, 1, 0x9ff0c4); P(x, 18, 1, 0x3f7f86); }
                foreach (var y in (ReadOnlySpan<int>)[19, 21, 23]) if (Hash(Math.Floor((m + y * 5) / 4.0) + y * 31) > 0.78) P(x, y, 1, 0x3b6a96);
                if (Math.Abs(x - mx) < 5 && (x + Tick(700)) % 3 == 0) foreach (var y in (ReadOnlySpan<int>)[18, 20, 22, 24]) P(x, y, 1, 0xb9b28f);
                if (Mod(m + Tick(600), 7) < 4) P(x, 25, 1, 0x8fb2cc);
            }
            else if (place == 1)
            {
                var peak = (int)Math.Floor(7 + 4 * Math.Sin(f / 13.0) + 3 * Math.Sin(f / 5.7 + 1));
                var hill = (int)Math.Floor(5 + 3 * Math.Sin(m / 11.0) + 1.5 * Math.Sin(m / 4.3));
                P(x, 21 - peak, peak + 8, 0x202d61); P(x, 28 - hill, hill, 0x1a3a50); P(x, 27, 3, 0x1c4a4b);
            }
            else if (place == 2)
            {
                var rock = (int)(Math.Pow(Math.Abs(Math.Sin(f / 12.0)), 0.4) * (6 + 5 * Hash(Math.Floor(f / (12 * Math.PI)))));
                P(x, 19 - rock, rock + 1, 0x1f2c5c);
                // Flooded paddies: water with glints, green banks, young rice.
                P(x, 20, 10, 0x1f4a49); P(x, 22, 2, 0x25507a); P(x, 25, 3, 0x25507a);
                foreach (var y in (ReadOnlySpan<int>)[22, 25, 27]) if (Hash(Math.Floor((m + y * 7) / 3.0) + y * 17) > 0.88) P(x, y, 1, 0x4f7ba6);
                foreach (var y in (ReadOnlySpan<int>)[23, 26]) if (Hash(m * 3 + y) > 0.8) P(x, y, 1, 0x37705c);
            }
            else
            {
                // Tube houses: narrow, tall, asleep but for a few windows, so the van stays the brightest thing on the road.
                var (n, at) = ((int)Math.Floor(m / 7.0), Mod(m, 7));
                var tall = 9 + (int)(Hash(n + 40) * 8);
                var color = Hash(n) < 0.5 ? 0x161d45 : 0x1a2250;
                if (at < 6) { P(x, 30 - tall, tall, color); P(x, 30 - tall, 1, Mix(color, 0xffffff, 0.08)); } else P(x, 21, 9, 0x11173a);
                if (at is 1 or 4) for (var py = 30 - tall + 2; py < 26; py += 3) if (Hash(n * 13 + py + at) > 0.78) P(x, py, 2, 0x7d6a5c);
                // The lanterns hang above everybody's head.
                var hang = near + x;
                P(x, Mod(hang, 24) is > 6 and < 19 ? 1 : 0, 1, 0x2c3568);
                if (Mod(hang, 24) < 2) P(x, 1, 2, Mod((int)Math.Floor(hang / 24.0), 2) == 0 ? 0xa8585c : 0xa87c58);
            }
        }
        const int step = 46;
        var first = (int)Math.Floor(near / (double)step) - 1;
        for (var k = first; k < first + w / step + 3; k++)
        {
            var thing = Thing.Along[place][Mod(k, Thing.Along[place].Length)];
            var x = (int)Math.Floor(k * step + Hash(k) * 14 - near);
            if (busy is not { } b || x + 12 < b.From || x > b.To) Stamp(thing.Art, x, 30 - thing.Art.Length, thing.Paint);
        }
        // Fireflies.
        if (place is 1 or 2) for (var i = 0; i < 9; i++)
        {
            var life = (now / 2400 + Hash(i)) % 1;
            if (life < 0.55) P((int)(((Hash(i + 7) * w - near * 0.8 + Math.Sin(now / 900 + i) * 3) % w + w) % w), 20 + (int)(Hash(i + 20) * 9), 1, life < 0.3 ? 0xe9f58a : 0x7f9a5a);
        }
        Block(0, 30, w, 6, Road);
    }

    void Head(int who, int x, int py, int bob)
    {
        // Behind a window there is only room for a small hop: up, down and up.
        var up = Startled(who);
        if (up < 450 && bob < 3) bob = -R(Math.Sin(up / 150 * Math.PI));
        Art((Asleep && up > 700 ? Sprites.Naps : Sprites.Bare)[who][..Math.Max(0, 6 - bob)], who, x, py + bob);
        Gape(who, x, py + bob, 1, 0, 6 - bob);
        Gasp(who, x + 10, (py + 1) / 2);
    }

    static readonly int[] Cabin = [Sprites.Muop, Sprites.Coc, Sprites.Vang, Sprites.Bara, Sprites.Don, Sprites.Ga];

    // Who sits where, and how far down: with shuffle one ducks and another pops up in the same place.
    (int Who, int Duck) Seated(int i)
    {
        var t = MixT;
        return (Cabin[Array.IndexOf(t < 0.5 ? oldSeats : seats, i)], t >= 1 ? 0 : R((t < 0.5 ? t * 2 : 2 - t * 2) * 6));
    }

    // Four at the windows, two on the roof. Those not aboard yet leave their place empty.
    void Van(int x, int[] aboard, bool rolling)
    {
        const int body = 0xd9564b, dark = 0x9c3a38, light = 0xf08a78, cream = 0xf1e4cb;
        var top = 16 + (rolling && Tick(170) % 9 == 0 ? 1 : 0);
        if (rolling) for (var i = 1; i < 34; i++)
        {
            var h = 2 + i * 0.2;
            var from = R(top + 11 - h * 0.35);
            for (var py = from; py < from + R(h + 2); py++) screen.Glow(x + VanLength - 1 + i, py, Glow, 0.3 * (1 - i / 34.0));
        }
        // Roof, then the row of windows, a cream belt and the body with a nose.
        Block(x + 1, top, 53, 1, cream); Block(x, top + 1, 55, 1, light); Block(x, top + 2, 55, 7, body);
        for (var i = 0; i < 4; i++) Block(x + 53 + i, top + 2 + i * 2, 1, 7 - i * 2, 0x8fb8dc);
        Block(x, top + 9, VanLength - 3, 1, cream); Block(x, top + 10, VanLength - 2, 3, body); Block(x, top + 13, VanLength - 1, 1, dark);
        Block(x + VanLength - 3, top + 13, 3, 1, 0xc9cff0); Block(x - 1, top + 13, 3, 1, 0xc9cff0);
        for (var i = 0; i < 4; i++)
        {
            var ((who, duck), wx) = (Seated(i), x + 1 + i * 13);
            Block(wx, top + 2, 12, 7, 0x141a3c);
            if (aboard.Contains(who))
            {
                Head(who, wx + 1, top + 3, duck > 0 ? duck : Asleep ? 2 : rolling && Beat(who) % 4 == 1 ? 1 : 0);
                if (Asleep && i % 2 == 1) Zzz(wx + 8, top - 2, i);
                crewSpots.Add(new Seat(who, wx, (top + 2) / 2, 12, 4));
            }
            if (i > 0) Block(wx - 1, top + 10, 1, 3, dark);
        }
        Block(x + VanLength - 4, top + 11, 2, 2, rolling ? 0xfff1b8 : 0xc9b878); Block(x, top + 11, 1, 2, rolling ? 0xffb3a0 : 0xffd0c0); Block(x + 24, top + 11, 2, 1, cream);
        var spoke = rolling ? Tick(90) % 4 : 0;
        foreach (var wx in new[] { x + 7, x + 43 })
        {
            Block(wx - 1, 28, 9, 2, dark); Block(wx, 30, 7, 3, 0x0b0e22); Block(wx + 1, 29, 5, 5, 0x0b0e22); Block(wx + 2, 30, 3, 3, 0x8f96c8);
            var (sx, sy) = spoke switch { 0 => (0, 1), 1 => (1, 0), 2 => (2, 1), _ => (1, 2) };
            Block(wx + 2 + sx, 30 + sy, 1, 1, 0x1d2348);
        }
        if (rolling) for (var i = 0; i < 3; i++) { var life = (now / 900 + i / 3.0) % 1; Block(x - 3 - life * 9, 29 - life * 3, life < 0.5 ? 2 : 1, 1, Mix(0x6a70a0, Road, life)); }
        screen.Clip(0, 0, W, top);
        for (var i = 4; i < 6; i++) { var (who, duck) = Seated(i); if (aboard.Contains(who)) Member(who, x + (i == 4 ? 15 : 38), top + duck * 2); }
        screen.Unclip();
        if (Offline)
        {
            Block(x + 50, top - 9, 1, 9, 0x8f96c8);
            if (Tick(400) % 3 != 0) foreach (var side in new[] { -2, 2 }) Block(x + 50 + side, top - 11, 1, 3, theme.Alert);
        }
        // The wind takes the notes off the back of the roof.
        if (rolling && !settings.Calm) for (var i = 0; i < 2; i++)
        {
            var life = (now / 2600 + i * 0.5) % 1;
            if (life < 0.75) Stamp(NoteFor(i == 1), x - 1 - life * 18, 11 - life * 8, Mix(i == 1 ? 0xf1ecdf : Glow, NightSky[1], life * 0.9));
        }
    }

    // A coffee cart by the road when the music stops. The cat runs it, the dog is the first customer.
    void Stall(int x)
    {
        for (var i = 0; i < 18; i++) Block(x + i, 14, 1, 3 - (i % 6 < 3 ? 0 : 1), i % 6 < 3 ? 0xd9564b : 0xf1e4cb);
        Block(x + 1, 16, 1, 9, 0x8a5730); Block(x + 16, 16, 1, 9, 0x8a5730); Block(x + 2, 17, 14, 7, 0x3a2c3c); Block(x + 13, 17, 1, 1, 0xfff1b8);
        Head(Sprites.Muop, x + 3, 18, Asleep ? 1 : 0);
        if (Asleep) Zzz(x + 12, 12, 2);
        crewSpots.Add(new Seat(Sprites.Muop, x, 8, 18, 4));
        Block(x, 24, 18, 1, 0xf1e4cb); Block(x, 25, 18, 5, 0x2f7f78); Block(x + 13, 22, 3, 2, 0xc9cff0); Block(x + 14, 21, 1, 1, 0xc9cff0);
        Text(x + 6, 13, Asleep ? "closed" : "coffee", 0xf1ecdf, true);
        foreach (var wx in new[] { x + 2, x + 13 }) { Block(wx, 30, 3, 3, 0x0b0e22); Block(wx + 1, 31, 1, 1, 0x8f96c8); }
        Member(Sprites.Vang, x + 27, 33);
    }

    // Out of signal: whoever fits behind the van pushes, the others pull it by a rope.
    void Push(int x)
    {
        var (behind, lean) = (Math.Min(4, x / 10), Tick(260) % 2);
        if (behind < 4) Block(x + VanLength, 26, 4 + (4 - behind) * 10, 1, 0xb9b4a8);
        foreach (var (who, i) in new[] { Sprites.Bara, Sprites.Don, Sprites.Coc, Sprites.Vang }.Select((who, i) => (who, i)))
        {
            var at = Bare(who, i < behind ? x - 5 - i * 10 + lean : x + VanLength + 9 + (i - behind) * 10 + lean, 33 - (lean + i) % 2 - Hop(who));
            Gasp(who, at.X + 5, at.Y / 2 - 1);
            crewSpots.Add(at with { Y = at.Y / 2, H = 5 });
        }
    }

    // Changing the tape. Next: the dog pulls the old one out and pushes the new one in. Back: the cat winds it with a pencil.
    void Tape(int x, int py, int tone, int turn)
    {
        const int hole = 0x1d2348, reel = 0xf1e4cb;
        Block(x + 1, py, 16, 10, Mix(tone, 0, 0.4)); Block(x, py + 1, 18, 8, Mix(tone, 0, 0.4)); Block(x + 1, py + 1, 16, 7, tone);
        Block(x + 2, py + 1, 14, 2, reel); Block(x + 3, py + 4, 12, 4, hole);
        foreach (var rx in new[] { x + 3, x + 11 })
        {
            Block(rx + 1, py + 4, 2, 4, reel); Block(rx, py + 5, 4, 2, reel);
            var (tx, ty) = turn switch { 0 => (1, 0), 1 => (2, 0), 2 => (3, 1), 3 => (3, 2), 4 => (2, 3), 5 => (1, 3), 6 => (0, 2), _ => (0, 1) };
            Block(rx + tx, py + 4 + ty, 1, 1, 0x7d86c0); Block(rx + 1, py + 5, 2, 2, hole);
        }
    }

    void Deck(int x, int py, int edge)
    {
        var (t, spin) = (SwapT, Still ? 0 : Tick(140) % 8);
        Block(x - 1, py - 1, 20, 12, t is > 1050 and < 1250 ? Glow : Paper); Block(x, py, 18, 10, Shade); Block(x + 4, py + 5, 2, 2, Edge); Block(x + 12, py + 5, 2, 2, Edge);
        if (t >= Swap) { Tape(x, py, ToneOf(music.Track), spin); return; }
        screen.Clip(x - 1, 0, edge, H * 2);
        var (walk, foot) = ((1 - Ease(Part(t, 0, 200)) + Part(t, 1250, Swap)) * 11, t is < 200 or > 1250 ? Steps : 0);
        if (wentBack)
        {
            Tape(x, py, t < 750 ? OldTone : ToneOf(music.Track), t < 1150 ? 7 - Tick(45) % 8 : spin);
            Bare(Sprites.Muop, x + 20 + walk, py + 10 - foot);
            if (t is > 200 and < 1200) for (var i = 0; i < 6; i++) Block(x + 11 + i, py + 5 - (int)(i * (Steps == 1 ? 0.35 : 0.65)), 1, 1, i == 0 ? 0x15110e : i > 4 ? 0xec6f55 : 0xffd166);
        }
        else
        {
            var off = R((t < 575 ? Smooth(Part(t, 200, 550)) : 1 - Smooth(Part(t, 600, 1050))) * 27);
            Tape(x + off, py, t < 575 ? OldTone : ToneOf(music.Track), t > 1100 ? spin : 0);
            Bare(Sprites.Vang, x + 20 + walk, py + 10 - (off > 0 ? Steps : foot));
        }
        screen.Unclip();
    }

    void Panel(int x, int y, int w, int h)
    {
        var py = y * 2;
        Block(x + 1, py + 1, w, h * 2, Shade);
        Block(x + 1, py, w - 2, h * 2, Edge); Block(x, py + 1, w, h * 2 - 2, Edge); Block(x + 1, py + 1, w - 2, h * 2 - 2, Paper);
    }

    void DrawTrip(double rise = 1, double drive = 1)
    {
        var (bar, drop, track) = (Crew ? 17 : 3, R((1 - rise) * 20), music.Track);
        if (Crew)
        {
            var x = R(1 + Math.Clamp(shown, 0, 1) * drive * (W - VanLength - 11)) + (Offline && Tick(260) % 4 == 0 ? 1 : 0);
            var (wipe, parked) = (Math.Clamp((now - arrived) / 800, 0, 1), !music.Playing && !Offline);
            var edge = R(W * (wentBack ? Ease(wipe) : 1 - Ease(wipe)));
            var at = shown < 0.5 ? x + VanLength + 3 : x - 38;
            Land(track.Place, W, road, Offline ? (x - 42, x + VanLength + 44) : parked ? (at, at + 36) : null);
            if (wipe < 1 && before != null)
            {
                screen.Clip(wentBack ? edge : 0, 0, wentBack ? W : edge, H * 2);
                Land(before.Place, W, road);
                screen.Unclip();
                Block(edge, 0, 1, 30, 0xf1ecdf);
            }
            // The kerb is the progress bar, the van drives along it to the flag.
            Block(0, 30, W, 1, Ahead);
            Block(0, 30, R(music.Share * (W - 9)), 1, Glow);
            if (!parked || at + 36 < W - 10)
            {
                Block(W - 9, 15, 1, 15, 0xc9cff0);
                for (var i = 0; i < 24; i++) Block(W - 8 + i % 6, 15 + i / 6, 1, 1, (i + i / 6) % 2 == 1 ? 0x1d2348 : 0xf1ecdf);
            }
            if (parked) Stall(at);
            var helper = SwapT < Swap ? wentBack ? Sprites.Muop : Sprites.Vang : -1;
            Van(x, Offline ? [Sprites.Muop, Sprites.Ga] : parked ? [Sprites.Coc, Sprites.Bara, Sprites.Don, Sprites.Ga] : [.. Cabin.Where(who => who != helper)], !Still);
            if (Offline) Push(x);
            SeekBar(0, 14, W, 3, 0, W - 9);
        }
        else
        {
            Block(2, 5, W - 4, 1, Ahead);
            Block(2, 5, R(music.Share * (W - 4)), 1, Glow);
            SeekBar(2, 2, W - 4, 1, 2, W - 4);
        }
        Times(2, bar, W - 4);
        Right(W - 9, bar, CoffeeWords, Resting ? theme.Text : theme.Dim);
        if (drop >= 18) return;
        if (Crew && drop > 0) Block(0, (18 + drop) * 2, W, H * 2, theme.Bg);
        screen.OffsetY = drop;
        var left = Crew ? 54 : Math.Clamp(W - 70, 36, 54);
        var (y, h) = (bar + 2, H - 4 - bar);
        Panel(2, y, left, h);
        Panel(left + 5, y, W - left - 8, h);
        var bad = Trouble();
        var label = bad?.What ?? (music.Playing ? "PLAYING FROM" : "PAUSED IN");
        Text(5, y + 1, label, bad != null ? theme.Alert : theme.Dim);
        Text(6 + label.Length, y + 1, Cut(bad?.Help ?? FromName, left - 14 - label.Length), bad != null ? theme.Text : theme.Dim);
        Mark(left, y + 1, 2, Paper);
        if (Crew)
        {
            const int tx = 30, tw = 24;
            CoverArt(5, y + 3, 22);
            var (yy, title) = (y + 3, Wrap(track.Title, tw, 2).ToList());
            foreach (var line in title) Text(tx, yy++, line, theme.Text, true);
            Text(tx, yy++, Cut(title.Count > 1 && track.Album != "" ? $"{track.Artist}, {track.Album}" : track.Artist, tw), theme.Text);
            if (title.Count < 2) Text(tx, yy++, Cut(track.Album, tw), theme.Dim);
            Like(tx, yy);
            Volume(tx, y + 7, Glow);
            Deck(tx, (y + 9) * 2, 55);
        }
        else
        {
            // No scene: a big cover and a long list, nothing else moves.
            var tight = left < 46;
            var size = Math.Clamp((h - (tight ? 9 : 8)) * 2, 10, Math.Min(40, left - 6)) & ~1;
            if (!help) CoverArt(2 + (left - size) / 2, y + 3, size);
            var (tx, yy) = (Math.Min(9, 2 + (left - size) / 2), y + 4 + size / 2);
            Text(tx, yy++, Cut(track.Title, left - tx), theme.Text, true);
            Text(tx, yy++, Cut(track.Album == "" ? track.Artist : $"{track.Artist}, {track.Album}", left - tx), theme.Dim);
            Like(tx, yy);
            if (tight) Volume(tx, yy + 1, Glow); else Volume(left - 21, yy, Glow);
        }
        var bx = left + 7;
        var (bw, sx) = (W - bx - 5, bx + 1);
        var gap = Math.Clamp((bw - 2 - Enumerable.Range(0, Tabs.Length).Sum(i => Tabs[i].Length + CountOf(i).Length)) / (Tabs.Length - 1), 1, 3);
        if (menu) { MenuHead(sx, y + 1, bw - 2); Menu(bx + 1, y + 3, bw - 2, h - 4); }
        else for (var i = 0; i < Tabs.Length; i++)
        {
            var (words, on, open) = (Tabs[i].ToUpperInvariant() + CountOf(i), i == tab, i);
            if (on) Fill(gap > 1 ? sx - 1 : sx, y + 1, words.Length + (gap > 1 ? 2 : 0), theme.Accent);
            Text(sx, y + 1, words, on ? theme.Bg : theme.Dim, on);
            OnClick(sx, y + 1, words.Length, 1, () => OpenTab(open));
            sx += words.Length + gap;
        }
        if (!menu)
        {
            var ly = y + 3;
            if (tab == 1 && opened != null) Text(bx + 1, ly++, Cut(opened.Name, bw - 13) + "   Esc back", theme.Dim);
            if (tab == 3) { Text(bx + 1, ly, "Find", theme.Dim); TypedQuery(bx + 6, ly++, bw - 8, Glow); }
            List(bx, ly, bw, y + h - 1 - ly);
        }
        var kx = 2;
        foreach (var (key, name, press) in Hints(W - 4 - NoticeWidth, words => words.Length + 5))
        {
            Text(kx, H - 1, $" {key.ToUpperInvariant()} ", theme.Text, true, 0x353f7c);
            Text(kx + key.Length + 3, H - 1, name, theme.Dim);
            OnClick(kx, H - 1, key.Length + name.Length + 3, 1, press);
            kx += key.Length + name.Length + 5;
        }
        if (NoticeWidth > 0) Right(W - 2, H - 1, Cut(notice, W - 4), Glow);
        screen.OffsetY = 0;
    }

    void OpenTrip(double t, double since)
    {
        // Everybody hops in as things get ready, then the van pulls out and the panels come up.
        if (since >= 0)
        {
            crewSpots.Clear();
            DrawTrip(Ease(since / 1100), Ease(since / 1100));
            var lift = R(Ease(since / 500) * 60);
            if (lift < 40) Word((W - 60) / 2, 42, 3, t, -lift);
            return;
        }
        int[] order = [Sprites.Bara, Sprites.Coc, Sprites.Muop, Sprites.Vang, Sprites.Don, Sprites.Ga];
        var (seats, part) = ((int)(loaded * 6.2), loaded * 6.2 % 1);
        Land(music.Track.Place, W, road, (0, W));
        Block(0, 30, W, 1, Ahead);
        Van(1, [.. order.Take(seats)], false);
        for (var i = 0; i < 3 && seats + i < 6; i++) Rest(order[seats + i], 1 + VanLength + 12 + i * 18 - (i == 0 ? R(part * 9) : 0), 32 - (i == 0 ? R(Math.Sin(part * Math.PI) * 6) : 0));
        if (Crew) { Word((W - 60) / 2, 42, 3, t, 0); Center(34, LoadWords, theme.Dim); } else Center(H - 3, LoadWords, theme.Dim);
        AgeWords(18, theme.Dim);
    }

    void MiniTrip()
    {
        if (settings.Crew)
        {
            Block(0, 0, W, 9, NightSky[1]);
            for (var i = 0; i < 14; i++) if ((Tick(900) + i) % 7 != 0) Block((int)(Hash(i) * W), (int)(Hash(i + 90) * 5), 1, 1, 0x6b76b0);
            for (var x = 0; x < W; x++) { var h = 3 + (int)Math.Floor(2 * Math.Sin((x + (int)(road * 0.3)) / 6.0)); Block(x, 9 - h, 1, h, 0x202d61); }
            Stamp(Sprites.Minivan, 1 + R(shown * (W - 16)), 3, ch => ch switch { 'w' => 0xf1e4cb, 'b' => 0xffd48a, 'r' => 0xd9564b, 'y' => 0xfff1b8, 'k' => 0x0b0e22, _ => 0x8f96c8 });
        }
        Block(0, 9, W, 1, Ahead);
        Block(0, 9, R(music.Share * W), 1, Glow);
        Text(2, 5, Cut(music.Track.Title, W - 14), theme.Text, true);
        Mark(W - 2, 5, 5, theme.Bg);
        Right(W - (Screen.Takes == Screen.Art.None ? 10 : 6), 5, liked == true ? "♥" : "♡", LikeColor);
        Text(2, 6, Cut(music.Track.Artist, W - 14), theme.Dim);
        MiniLine(2, 7, W - 4);
    }

    void SoloTrip()
    {
        // Old poster rays, turning slowly behind whoever has the solo.
        var k = Ease((now - soloAt) / 420);
        var (feet, cx, cy, scale) = (H * 2 - 10, W / 2.0, 34, Math.Max(1, R(Math.Min(4, (H * 2 - 16) / 13) * k)));
        for (var py = 0; py < feet; py++)
            for (var x = 0; x < W; x++)
            {
                double dx = x - cx, dy = py - cy;
                var on = (int)Math.Floor((Math.Atan2(dy, dx) + now / 9000) / (Math.PI / 9) + 100) % 2 == 1;
                screen.Pixel(x, py, dx * dx + dy * dy < 529 * k * k ? 0x3a3f86 : on ? 0x1d2556 : 0x141a40);
            }
        Block(0, feet, W, 10, theme.Bg);
        Block(0, feet, W, 1, Glow);
        if (music.Playing) Play(solo, cx, feet, scale); else Rest(solo, cx, feet, scale);
        if (music.Playing) { Notes(cx - 50, feet - 24, Glow, 1, 2, 14); Notes(cx + 38, feet - 28, theme.Accent, 2, 2, 14); }
        SoloWords();
    }
}
