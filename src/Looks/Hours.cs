namespace Juke;

// The crew lives by the clock of this computer: late at night now and then one of them yawns, and in the morning all of them stretch once.
public partial class App
{
    const double Yawn = 1800, Reach = 1650;
    static readonly double YawnTurn = Store.Pretend ? 4000 : 40_000;
    readonly bool morning = Store.Hour is >= 5 and < 9;
    static bool Late => Store.Hour is >= 23 or < 5;

    // Each turn belongs to one of them, as with the blinking. Who sings or blows the horn has no time for it.
    double YawnT { get { var turn = Math.Floor(now / YawnTurn); return now - turn * YawnTurn - Hash(turn + 0.3) * (YawnTurn - Yawn); } }
    int Yawner
    {
        get
        {
            if (!Late || settings.Calm || Asleep || Offline || scene != Scene.Main || YawnT is < 0 or > Yawn) return -1;
            int[] sleepy = music.Playing && music.Volume > 0 ? [Sprites.Vang, Sprites.Coc, Sprites.Bara, Sprites.Muop] : [Sprites.Coc, Sprites.Ga, Sprites.Bara, Sprites.Don, Sprites.Vang, Sprites.Muop];
            var who = sleepy[Tick(YawnTurn) % sleepy.Length];
            return Startled(who) < 700 ? -1 : who;
        }
    }

    // The mouth opens after the eyes are closed. Only the rows that are in sight there.
    void Gape(int who, int x, int py, int scale = 1, int from = -1, int to = 8)
    {
        if (Yawner == who && YawnT is > 250 and < 1550) Mouth(who, x, py, scale, from, to);
    }

    void Mouth(int who, int x, int py, int scale = 1, int from = -1, int to = 8)
    {
        foreach (var (row, left, line) in Sprites.Yawns[who])
            for (var i = 0; i < line.Length && row >= from && row < to; i++) screen.Block(x + (left + i) * scale, py + row * scale, scale, scale, Sprites.Colors[who][line[i]]);
    }

    double Awake => morning && !settings.Calm ? now - loadedAt : 1e9;
    double RiseT(int who) => Awake - 900 - who * 110;
    bool Rising => Awake < 900 + 5 * 110 + Reach && !Offline;

    // Down a little, then up on the toes with both arms in the air.
    Seat Stretch(int who, double middle, int feet)
    {
        var (t, rows, colors) = (RiseT(who), Sprites.Naps[who], Sprites.Colors[who]);
        var up = t is > 260 and < 1500;
        if (up) rows = [.. rows[..7], .. rows[6..]]; else if (t > 0) rows = [.. rows[..5], .. rows[6..]];
        var (x, py) = (R(middle - 5), feet - rows.Length);
        Art(rows, who, x, py);
        if (up) foreach (var (near, far) in new[] { (-1, -2), (10, 11) })
        {
            Block(x + near, py + 6, 1, 1, colors['B']);
            Block(x + far, py + 1, 1, 5, colors['B']);
            Block(x + far, py, 1, 1, colors['S']);
        }
        if (t is > 420 and < 1350) Mouth(who, x, py);
        return new Seat(who, x, py, 10, rows.Length);
    }
}
