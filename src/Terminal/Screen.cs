using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;

namespace Juke;

// A cell buffer that only sends what changed. Pixels are half cells, so art is square and two pixels fit in one row.
public class Screen
{
    // Ch 0 is the right half of a wide character, below 0 is a letter with marks on it, see Marked.
    record struct Cell(int Ch, int Fg, int Bg, bool Bold);
    record struct Picture(int X, int Y, int Columns, int Rows, byte[] Code);

    // How this terminal takes pictures, if it does. On Windows it is asked once, when the screen opens.
    public enum Art { None, Sixel, Iterm, Kitty }
    static bool asked = Mac.On;
    public static Art Takes { get; private set; } = !Mac.On ? Art.None
        : Environment.GetEnvironmentVariable("TERM_PROGRAM") is "iTerm.app" or "WezTerm" ? Art.Iterm
        : Environment.GetEnvironmentVariable("TERM") is "xterm-kitty" or "xterm-ghostty" ? Art.Kitty : Art.None;
    // Older versions of the Terminal of macOS only know 256 colours.
    static readonly bool Rich = !Mac.On || Environment.GetEnvironmentVariable("COLORTERM") is "truecolor" or "24bit";

    // The Terminal of macOS leaves a thin line over the upper half block. The lower one says the same with the colours the other way round.
    static readonly bool Lower = Environment.GetEnvironmentVariable("TERM_PROGRAM") == "Apple_Terminal";

    Cell[] back = [], front = [];
    bool[] covered = [];
    List<Picture> pictures = [], shownPictures = [];
    readonly StringBuilder output = new();
    int background = -1, clipLeft, clipTop, clipRight, clipBottom;
    static readonly List<string> Marked = [];
    // The checks read along in a pipe: the console of Windows itself leaves pictures out.
    static readonly Stream Out = Environment.GetEnvironmentVariable("JUKE_SCREEN") is string pipe ? new FileStream(pipe, FileMode.Open, FileAccess.Write) : Console.OpenStandardOutput();
    static byte[] bytes = new byte[16 * 1024];
    static nint input;
    static uint inputMode;

    public static nint InputHandle => input;
    public int W { get; private set; }
    public int H { get; private set; }
    // Moves everything drawn after it, used by the small window and by panels that slide in.
    public int OffsetX, OffsetY;

    public static void Open()
    {
        if (Mac.On)
        {
            Mac.Open();
            Send("\x1b[?1049h\x1b[r\x1b[?25l\x1b[?1000h\x1b[?1006h");
            return;
        }
        Console.OutputEncoding = Encoding.UTF8;
        var handle = GetStdHandle(-11);
        if (GetConsoleMode(handle, out var mode)) SetConsoleMode(handle, mode | 4);
        // Send mouse clicks here instead of using them to select text.
        input = GetStdHandle(-10);
        // Ctrl+C is a key like any other, without 1.
        if (GetConsoleMode(input, out inputMode)) SetConsoleMode(input, inputMode & ~0x41u | 0x90);
        Send("\x1b[?1049h\x1b[r\x1b[?25l");
        if (!asked) (asked, Takes) = (true, TakesSixels() ? Art.Sixel : Art.None);
    }

    // Asks the terminal what it can do: a 4 in the answer stands for pictures. The console of Windows itself answers without one, and leaves pictures out.
    // The answer comes in as keys. What was typed meanwhile goes back in line, and who says nothing takes no pictures.
    static bool TakesSixels()
    {
        Send("\x1b[c");
        var (typed, words) = (new List<InputEvent>(), "");
        var answer = Match.Empty;
        for (var clock = Stopwatch.StartNew(); !answer.Success && clock.ElapsedMilliseconds < 1500 && PeekConsoleInputW(input, out _, 1, out var count);)
        {
            if (count == 0) { Thread.Sleep(2); continue; }
            ReadConsoleInputW(input, out var next, 1, out _);
            // Shift, Ctrl and Alt alone are 16 to 18.
            if (next.Type != 1 || next.Down == 0 || next.Key is >= 16 and <= 18) continue;
            typed.Add(next);
            words += next.Ch;
            answer = Regex.Match(words, @"\x1b\[\?([\d;]*)c$");
        }
        typed.RemoveRange(typed.Count - answer.Length, answer.Length);
        if (typed.Count > 0) WriteConsoleInputW(input, [.. typed], (uint)typed.Count, out _);
        return answer.Groups[1].Value.Split(';').Contains("4");
    }

    public static void Close()
    {
        if (Mac.On) { Send((Takes == Art.Kitty ? NoPictures : "") + "\x1b[?1006l\x1b[?1000l"); Mac.Close(); }
        else SetConsoleMode(input, inputMode);
        Send("\x1b[0m\x1b]111\x07\x1b[?25h\x1b[?1049l");
    }

    // Lets another program ask something in the lines from y on, under what is drawn, until Open. What it writes stays in there.
    public static void Lend(int y, int rows, int fg, int bg)
    {
        if (Mac.On) { Send("\x1b[?1006l\x1b[?1000l"); Mac.Close(); } else SetConsoleMode(input, inputMode);
        Send($"\x1b[{y + 1};{y + rows}r\x1b[{y + 1};1H\x1b[0{Colour(38, fg)}{Colour(48, bg)}m\x1b[?25h");
    }

    const string NoPictures = "\x1b_Ga=d,q=2\x1b\\";

    // Terminals on macOS can be asked to be of a size. Some say no.
    public static void Wish(int w, int h, bool exactly)
    {
        var (nowW, nowH) = Mac.Size();
        if (exactly || nowW < w || nowH < h) Send($"\x1b[8;{(exactly ? h : Math.Max(h, nowH))};{(exactly ? w : Math.Max(w, nowW))}t");
    }

    public static void Title(string text) => Send($"\x1b]0;{text}\x07");

    static void Send(string text)
    {
        var size = Encoding.UTF8.GetMaxByteCount(text.Length);
        if (bytes.Length < size) bytes = new byte[size];
        Out.Write(bytes, 0, Encoding.UTF8.GetBytes(text, bytes));
        Out.Flush();
    }

    public record struct Input(bool IsKey, int X = 0, int Y = 0, int Wheel = 0, bool Double = false);

    // The next key, click or wheel turn. A key stays in the queue for Console.ReadKey, which throws mouse events away.
    public static Input? Next()
    {
        if (Mac.On) return Mac.Next();
        while (PeekConsoleInputW(input, out var next, 1, out var count) && count > 0)
        {
            // A character typed with Alt and digits arrives when Alt goes up.
            if (next.Type == 1 && (next.Down != 0 || next.Key == 18 && next.Ch != 0)) return new Input(true);
            ReadConsoleInputW(input, out next, 1, out _);
            if (next.Type != 2) continue;
            if (next.Flags == 4) return new Input(false, Wheel: next.Buttons >> 16);
            if (next.Flags is 0 or 2 && (next.Buttons & 1) != 0) return new Input(false, next.X, next.Y, Double: next.Flags == 2);
        }
        return null;
    }

    // The key that Next spoke of.
    public static ConsoleKeyInfo? Key() => Mac.On ? Mac.Key() : Console.KeyAvailable ? Console.ReadKey(true) : null;

    public void Begin(int bg)
    {
        var (w, h) = Mac.On ? Mac.Size() : (Math.Max(1, Console.WindowWidth), Math.Max(1, Console.WindowHeight));
        if (w != W || h != H || bg != background)
        {
            (W, H, background) = (w, h, bg);
            front = new Cell[w * h];
            back = new Cell[w * h];
            covered = new bool[w * h];
            shownPictures.Clear();
            Send($"\x1b]11;rgb:{bg >> 16 & 255:x2}/{bg >> 8 & 255:x2}/{bg & 255:x2}\x07\x1b[0{Colour(48, bg)}m\x1b[2J");
        }
        Array.Fill(back, new Cell(' ', bg, bg, false));
        pictures.Clear();
        (OffsetX, OffsetY) = (0, 0);
        Unclip();
    }

    // Only cells and pixels inside this box are drawn, in cells across and pixels down, until Unclip.
    public void Clip(int left, int top, int right, int bottom) => (clipLeft, clipTop, clipRight, clipBottom) = (left + OffsetX, top + OffsetY * 2, right + OffsetX, bottom + OffsetY * 2);
    public void Unclip() => (clipLeft, clipTop, clipRight, clipBottom) = (0, 0, int.MaxValue, int.MaxValue);

    bool Inside(int x, int py) => x >= 0 && x < W && py >= 0 && py < H * 2 && x >= clipLeft && x < clipRight && py >= clipTop && py < clipBottom;

    public void Text(int x, int y, string text, int fg, int? bg = null, bool bold = false)
    {
        (x, y) = (x + OffsetX, y + OffsetY);
        foreach (var rune in text.EnumerateRunes())
        {
            var width = Width(rune);
            if (width == 0)
            {
                // Scripts such as Thai put marks on the letter before.
                if (Rune.GetUnicodeCategory(rune) == UnicodeCategory.NonSpacingMark && rune.Value is < 0xfe00 or > 0xfe0f && Inside(x - 1, y * 2)) Mark(ref back[y * W + x - 1], rune);
                continue;
            }
            if (Inside(x, y * 2) && Inside(x + width - 1, y * 2))
            {
                ref var cell = ref back[y * W + x];
                Break(x, y);
                if (width == 2) Break(x + 1, y);
                cell = new Cell(rune.Value, fg, bg ?? cell.Bg, bold);
                if (width == 2) back[y * W + x + 1] = cell with { Ch = 0 };
            }
            x += width;
        }
    }

    // Half of a wide character cannot stay behind when the other half goes.
    void Break(int x, int y)
    {
        var i = y * W + x;
        if (back[i].Ch == 0 && x > 0) back[i - 1].Ch = ' ';
        if (x + 1 < W && back[i + 1].Ch == 0) back[i + 1].Ch = ' ';
    }

    static void Mark(ref Cell cell, Rune mark)
    {
        if (cell.Ch is 0 or ' ') return;
        var whole = Letter(cell.Ch) + mark;
        var at = Marked.IndexOf(whole);
        if (at < 0) { at = Marked.Count; Marked.Add(whole); }
        cell = cell with { Ch = -at - 1 };
    }

    static string Letter(int ch) => ch < 0 ? Marked[-ch - 1] : new Rune(ch).ToString();

    // How many cells a character takes. Song titles come in every script.
    public static int Width(Rune rune)
    {
        var v = rune.Value;
        if (v < 0x300) return v is < 32 or >= 0x7f and < 0xa0 or 0xad ? 0 : 1;
        if (Rune.GetUnicodeCategory(rune) is UnicodeCategory.NonSpacingMark or UnicodeCategory.EnclosingMark or UnicodeCategory.Format or UnicodeCategory.Control) return 0;
        return v is >= 0x1100 and <= 0x115f or >= 0x2e80 and <= 0x303e or >= 0x3041 and <= 0x4dbf or >= 0x4e00 and <= 0xa4cf or >= 0xac00 and <= 0xd7a3
            or >= 0xf900 and <= 0xfaff or >= 0xfe30 and <= 0xfe6f or >= 0xff00 and <= 0xff60 or >= 0xffe0 and <= 0xffe6 or >= 0x1f300 and <= 0x1f64f
            or >= 0x1f680 and <= 0x1f6ff or >= 0x1f900 and <= 0x1f9ff or >= 0x20000 and <= 0x3fffd || v is >= 0x231a and <= 0x2b55 && Signs.Contains((char)v) ? 2 : 1;
    }

    // The older signs that terminals draw as wide emoji.
    const string Signs = "\u231a\u231b\u23e9\u23ea\u23eb\u23ec\u23f0\u23f3\u25fd\u25fe\u2614\u2615\u2648\u2649\u264a\u264b\u264c\u264d\u264e\u264f\u2650\u2651\u2652\u2653\u267f\u2693\u26a1\u26aa\u26ab\u26bd\u26be\u26c4\u26c5\u26ce\u26d4\u26ea\u26f2\u26f3\u26f5\u26fa\u26fd\u2705\u270a\u270b\u2728\u274c\u274e\u2753\u2754\u2755\u2757\u2795\u2796\u2797\u27b0\u27bf\u2b1b\u2b1c\u2b50\u2b55";

    public static int Width(string text)
    {
        var width = 0;
        foreach (var rune in text.EnumerateRunes()) width += Width(rune);
        return width;
    }

    // py counts half rows.
    public void Pixel(int x, int py, int color)
    {
        (x, py) = (x + OffsetX, py + OffsetY * 2);
        if (Inside(x, py)) Paint(x, py, color);
    }

    void Paint(int x, int py, int color)
    {
        ref var cell = ref back[py / 2 * W + x];
        if (cell.Ch != '▀')
        {
            Break(x, py / 2);
            cell = new Cell('▀', cell.Bg, cell.Bg, false);
        }
        cell = py % 2 == 0 ? cell with { Fg = color } : cell with { Bg = color };
    }

    public void Block(int x, int py, int width, int height, int color)
    {
        for (var j = 0; j < height; j++) for (var i = 0; i < width; i++) Pixel(x + i, py + j, color);
    }

    // Light on what is already there.
    public void Glow(int x, int py, int color, double amount)
    {
        (x, py) = (x + OffsetX, py + OffsetY * 2);
        if (!Inside(x, py)) return;
        var cell = back[py / 2 * W + x];
        Paint(x, py, Mix(cell.Ch == '▀' && py % 2 == 0 ? cell.Fg : cell.Bg, color, amount));
    }

    // For what covers the whole window or lies on top of it.
    public void DropImages() => pictures.Clear();
    public void Redraw() => background = -1;

    public static int Mix(int from, int to, double amount)
    {
        int Channel(int shift) => (int)Math.Round((from >> shift & 255) + ((to >> shift & 255) - (from >> shift & 255)) * amount) << shift;
        return Channel(16) | Channel(8) | Channel(0);
    }

    // Album art in full colour. Whatever else is drawn in its cells is left out.
    public void Image(int x, int y, int columns, int rows, byte[] code)
    {
        (x, y) = (x + OffsetX, y + OffsetY);
        if (x >= 0 && y >= 0 && x + columns <= W && y + rows < H) pictures.Add(new Picture(x, y, columns, rows, code));
    }

    public void Flush()
    {
        output.Clear();
        // In Kitty and Ghostty a picture stays until it is taken away.
        if (Takes == Art.Kitty && shownPictures.Exists(p => !pictures.Contains(p))) { Send(NoPictures); shownPictures.Clear(); }
        Array.Clear(covered);
        foreach (var p in pictures)
            for (var row = 0; row < p.Rows; row++) Array.Fill(covered, true, (p.Y + row) * W + p.X, p.Columns);
        Cell pen = default;
        var next = -1;
        for (var i = 0; i < back.Length; i++)
        {
            if (covered[i]) { front[i] = default; continue; }
            if (back[i] == front[i]) continue;
            var cell = back[i];
            front[i] = cell;
            if (cell.Ch == 0) continue;
            if (Lower && cell.Ch == '▀') cell = cell with { Ch = '▄', Fg = cell.Bg, Bg = cell.Fg };
            if (i != next || i % W == 0) output.Append("\x1b[").Append(i / W + 1).Append(';').Append(i % W + 1).Append('H');
            if (pen == default || pen.Fg != cell.Fg || pen.Bg != cell.Bg || pen.Bold != cell.Bold)
            {
                output.Append(cell.Bold ? "\x1b[1" : "\x1b[22");
                output.Append(Colour(38, cell.Fg)).Append(Colour(48, cell.Bg)).Append('m');
            }
            var plain = cell.Ch is > 0 and < 0x300 or >= 0x2000 and < 0x2600;
            if (plain) output.Append((char)cell.Ch); else output.Append(Letter(cell.Ch));
            // Terminals disagree about how wide the rest is, so what follows gets its own place.
            (pen, next) = (cell, plain ? i + 1 : -1);
        }
        // Asks the terminal to show the frame in one go.
        if (output.Length > 0) Send(output.Insert(0, "\x1b[?2026h").Append("\x1b[?2026l").ToString());
        foreach (var p in pictures)
        {
            if (shownPictures.Contains(p)) continue;
            Send($"\x1b[{p.Y + 1};{p.X + 1}H");
            Out.Write(p.Code);
            Out.Flush();
        }
        (pictures, shownPictures) = (shownPictures, pictures);
    }

    static string Colour(int kind, int color) => Rich ? $";{kind};2;{color >> 16 & 255};{color >> 8 & 255};{color & 255}" : $";{kind};5;{Nearest(color)}";

    // From the cube of 6 x 6 x 6 colours or the 24 greys, whichever is closer.
    static readonly Dictionary<int, int> near = [];
    static int Nearest(int color)
    {
        if (near.TryGetValue(color, out var known)) return known;
        int[] c = [color >> 16 & 255, color >> 8 & 255, color & 255];
        var steps = c.Select(v => v < 48 ? 0 : v < 115 ? 1 : (v - 35) / 40).ToArray();
        var grey = Math.Clamp((int)Math.Round((c.Average() - 8) / 10), 0, 23);
        var cubeOff = c.Zip(steps, (v, s) => Math.Pow(v - (s == 0 ? 0 : 55 + s * 40), 2)).Sum();
        var greyOff = c.Sum(v => Math.Pow(v - (8 + grey * 10), 2));
        if (near.Count > 5000) near.Clear();
        return near[color] = greyOff < cubeOff ? 232 + grey : 16 + steps[0] * 36 + steps[1] * 6 + steps[2];
    }

    [DllImport("kernel32.dll")] static extern nint GetStdHandle(int id);
    [DllImport("kernel32.dll")] static extern bool GetConsoleMode(nint handle, out uint mode);
    [DllImport("kernel32.dll")] static extern bool SetConsoleMode(nint handle, uint mode);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern bool PeekConsoleInputW(nint handle, out InputEvent next, uint length, out uint count);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern bool ReadConsoleInputW(nint handle, out InputEvent next, uint length, out uint count);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern bool WriteConsoleInputW(nint handle, InputEvent[] events, uint length, out uint count);

    // INPUT_RECORD: Type 1 is a key, 2 is the mouse.
    [StructLayout(LayoutKind.Explicit, Size = 20, CharSet = CharSet.Unicode)]
    struct InputEvent
    {
        [FieldOffset(0)] public ushort Type;
        [FieldOffset(4)] public int Down;
        [FieldOffset(10)] public ushort Key;
        [FieldOffset(14)] public char Ch;
        [FieldOffset(4)] public short X;
        [FieldOffset(6)] public short Y;
        [FieldOffset(8)] public int Buttons;
        [FieldOffset(16)] public uint Flags;
    }
}
