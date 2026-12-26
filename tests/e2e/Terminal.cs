using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using Microsoft.Win32.SafeHandles;

namespace JukeCheck;

// A terminal without a window: runs the app in a pseudo console and keeps the picture it draws.
public sealed class Terminal : IDisposable
{
    record struct Cell(string Ch, int Fg, int Bg, bool Bold, Tile? Tile);
    record Tile(Bitmap From, int Column, int Row);
    record Bitmap(int W, int H, int[] Pixels);

    Cell[] cells;
    int x, y, fg = 0xffffff, bg;
    bool bold;
    public int W, H, Images;
    public long Received;
    public bool Lower; // It drew with the lower half block.
    public readonly List<string> Titles = [];
    public readonly Process App;
    readonly nint console;
    readonly FileStream keys;
    readonly int file;
    readonly object gate = new();
    readonly StringBuilder pending = new(), console2 = new();
    // What other programs wrote in the same console.
    public string Console { get { lock (gate) return console2.ToString(); } }
    readonly Decoder utf8 = Encoding.UTF8.GetDecoder();

    // What it says when it is asked what it can do. The 4 stands for pictures.
    public const string Pictures = "\x1b[?61;4;6;22c", NoPictures = "\x1b[?61;6;7;14;22;42c";
    readonly string answer;

    public Terminal(string program, string argument, int w, int h, string answer = Pictures)
    {
        (W, H, cells, this.answer) = (w, h, new Cell[w * h], answer);
        Array.Fill(cells, new Cell(" ", 0, 0, false, null));
        if (!OperatingSystem.IsWindows())
        {
            foreach (var (what, value) in new[] { ("TERM", "xterm-256color"), ("TERM_PROGRAM", answer == Pictures ? "iTerm.app" : "Apple_Terminal"), ("COLORTERM", "truecolor") }) Environment.SetEnvironmentVariable(what, value);
            (App, file) = Pty.Start(program, argument, w, h);
            keys = new FileStream(new SafeFileHandle(file, false), FileAccess.Write, 0);
            var both = new FileStream(new SafeFileHandle(file, true), FileAccess.Read, 0);
            new Thread(() =>
            {
                var (buffer, text) = (new byte[65536], new char[65537]);
                try
                {
                    while (both.Read(buffer) is > 0 and var got)
                        lock (gate)
                        {
                            Received += got;
                            var many = utf8.GetChars(buffer, 0, got, text, 0);
                            pending.Append(text, 0, many);
                            console2.Append(text, 0, many);
                            Take();
                        }
                }
                catch (Exception problem) when (problem is IOException or ObjectDisposedException) { }
            }) { IsBackground = true }.Start();
            return;
        }
        var name = $"jukecheck-{Environment.ProcessId}-{Environment.TickCount64}";
        // Two ends: after an update the newer juke draws in the same window while the old one waits.
        var screens = new[] { 1, 2 }.Select(_ => new System.IO.Pipes.NamedPipeServerStream(name, System.IO.Pipes.PipeDirection.In, 2, System.IO.Pipes.PipeTransmissionMode.Byte, System.IO.Pipes.PipeOptions.None, 65536, 65536)).ToArray();
        Environment.SetEnvironmentVariable("JUKE_SCREEN", @"\\.\pipe\" + name);
        CreatePipe(out var inRead, out var inWrite, 0, 0);
        CreatePipe(out var outRead, out var outWrite, 0, 0);
        Check(CreatePseudoConsole(w | h << 16, inRead, outWrite, 0, out console) == 0);
        nint size = 0;
        InitializeProcThreadAttributeList(0, 1, 0, ref size);
        var list = Marshal.AllocHGlobal(size);
        Check(InitializeProcThreadAttributeList(list, 1, 0, ref size));
        Check(UpdateProcThreadAttribute(list, 0, 0x20016, console, nint.Size, 0, 0));
        var start = new Startup { Size = Marshal.SizeOf<Startup>(), Attributes = list, Flags = 0x100 };
        Check(CreateProcessW(null, new StringBuilder($"\"{program}\" {argument}"), 0, 0, false, 0x80000, 0, null, ref start, out var made));
        App = Process.GetProcessById(made.Id);
        _ = App.Handle;
        inRead.Dispose();
        outWrite.Dispose();
        keys = new FileStream(inWrite, FileAccess.Write);
        var output = new FileStream(outRead, FileAccess.Read);
        new Thread(() =>
        {
            var buffer = new byte[65536];
            try { while (output.Read(buffer) is > 0 and var got) lock (gate) console2.Append(Encoding.UTF8.GetString(buffer, 0, got)); } catch (IOException) { }
        }) { IsBackground = true }.Start();
        foreach (var screen in screens) new Thread(() =>
        {
            var (buffer, text, utf8) = (new byte[65536], new char[65536], Encoding.UTF8.GetDecoder());
            try
            {
                screen.WaitForConnection();
                while (screen.Read(buffer) is > 0 and var got)
                    lock (gate)
                    {
                        Received += got;
                        pending.Append(text, 0, utf8.GetChars(buffer, 0, got, text, 0));
                        Take();
                    }
            }
            catch (IOException) { }
        }) { IsBackground = true }.Start();
    }

    void Send(string text) { keys.Write(Encoding.UTF8.GetBytes(text)); keys.Flush(); }
    // One key as Windows Terminal sends it: virtual key, scan code, letter, down, state, times.
    static string Pressed(int key, char ch) => $"\x1b[{key};0;{(int)ch};1;0;1_";
    // Having seen such a key, the console waits for more after an Esc alone.
    public void Type(string text) => Send(text == "\x1b" && OperatingSystem.IsWindows() ? Pressed(27, '\x1b') : text);
    public void Resize(int w, int h)
    {
        lock (gate) { (W, H, cells, x, y) = (w, h, new Cell[w * h], Math.Min(x, w - 1), Math.Min(y, h - 1)); Array.Fill(cells, new Cell(" ", 0, 0, false, null)); }
        if (!OperatingSystem.IsWindows()) { Pty.Size(file, w, h); return; }
        ResizePseudoConsole(console, w | h << 16);
    }

    public string Line(int row) { lock (gate) return string.Concat(cells.Skip(row * W).Take(W).Select(c => c.Ch)); }
    public string All { get { lock (gate) return string.Join('\n', Enumerable.Range(0, H).Select(r => string.Concat(cells.Skip(r * W).Take(W).Select(c => c.Ch)).TrimEnd())); } }
    public bool Has(string words) => All.Contains(words);

    // The cell where these words begin. Wide and combined letters make a line of text shorter or longer than its cells.
    public (int X, int Y) Find(string words)
    {
        lock (gate) for (var i = 0; i < cells.Length; i++)
            if (cells[i].Ch != "" && string.Concat(cells.Skip(i).Take(Math.Min(words.Length, W - i % W)).Select(c => c.Ch)).StartsWith(words, StringComparison.Ordinal)) return (i % W, i / W);
        return (-1, -1);
    }

    // Pixels of one colour in the upper rows: how many, and their middle.
    public (int Count, double X, double Y) Spot(int color, int rows)
    {
        var (n, sx, sy) = (0, 0.0, 0.0);
        lock (gate) for (var i = 0; i < rows * W; i++)
        {
            var (c, half) = (cells[i], cells[i].Ch is "▀" or "█");
            foreach (var (tone, down) in new[] { (half ? c.Fg : c.Bg, 0), (c.Ch == "█" ? c.Fg : c.Bg, 1) }) if (tone == color) { n++; sx += i % W; sy += i / W * 2 + down; }
        }
        return (n, sx / Math.Max(1, n), sy / Math.Max(1, n));
    }

    // Arms in the air: five pixels of one colour above each other, with none of it on either side.
    public int Arms(int color, int rows)
    {
        lock (gate)
        {
            bool Is(int x, int y) { if (x < 0 || x >= W || y < 0) return false; var c = cells[y / 2 * W + x]; return (c.Ch == "█" || (c.Ch == "▀" && y % 2 == 0) ? c.Fg : c.Bg) == color; }
            bool Lone(int x, int y) => Is(x, y) && !Is(x - 1, y) && !Is(x + 1, y);
            return Enumerable.Range(0, W * (rows * 2 - 4)).Count(i => Enumerable.Range(i / W, 5).All(y => Lone(i % W, y)) && !Is(i % W, i / W - 1));
        }
    }

    public void Dump(string file)
    {
        lock (gate) File.WriteAllText(file, JsonSerializer.Serialize(new
        {
            W, H, Cells = cells.Select(c => new object?[] { c.Ch, c.Fg, c.Bg, c.Bold, c.Tile == null ? null : Pixels(c.Tile) })
        }));
        static int[] Pixels(Tile t)
        {
            var all = new int[200];
            for (var j = 0; j < 20; j++) for (var i = 0; i < 10; i++) { var (px, py) = (t.Column * 10 + i, t.Row * 20 + j); all[j * 10 + i] = px < t.From.W && py < t.From.H ? t.From.Pixels[py * t.From.W + px] : 0; }
            return all;
        }
    }

    // ---- reading what the app writes

    void Take()
    {
        var s = pending.ToString();
        var i = 0;
        while (i < s.Length)
        {
            if (s[i] != '\x1b') { if (char.IsHighSurrogate(s[i]) && i + 1 >= s.Length) break; var rune = Rune.GetRuneAt(s, i); Put(rune); i += rune.Utf16SequenceLength; continue; }
            if (i + 1 >= s.Length) break;
            if (s[i + 1] == '[')
            {
                var end = i + 2;
                while (end < s.Length && s[end] is < '@' or > '~') end++;
                if (end >= s.Length) break;
                Control(s[(i + 2)..end], s[end]);
                i = end + 1;
            }
            else if (s[i + 1] is ']' or 'P')
            {
                var (bell, stop) = (s[i + 1] == ']' ? s.IndexOf('\a', i) : -1, s.IndexOf("\x1b\\", i + 2, StringComparison.Ordinal));
                var end = bell < 0 ? stop : stop < 0 ? bell : Math.Min(bell, stop);
                if (end < 0) break;
                var words = s[(i + 2)..end];
                if (s[i + 1] == 'P') Sixel(words); else if (words.StartsWith("1337;File=")) Inline(words); else if (words.StartsWith("0;") || words.StartsWith("2;")) Titles.Add(words[2..]);
                i = end + (end == bell ? 1 : 2);
            }
            else i += 2;
        }
        pending.Clear().Append(s, i, s.Length - i);
    }

    void Put(Rune rune)
    {
        if (rune.Value == '\r') { x = 0; return; }
        if (rune.Value == '\n') { y = Math.Min(H - 1, y + 1); return; }
        if (rune.Value == '\b') { x = Math.Max(0, x - 1); return; }
        if (rune.Value < 32) return;
        if (Rune.GetUnicodeCategory(rune) == System.Globalization.UnicodeCategory.NonSpacingMark) { if (x > 0) cells[y * W + x - 1].Ch += rune; return; }
        if (x >= W) { x = 0; y = Math.Min(H - 1, y + 1); }
        // The lower half block with the colours the other way round is the same picture.
        if (rune.Value == '▄') Lower = true;
        cells[y * W + x] = rune.Value == '▄' ? new Cell("▀", bg, fg, bold, null) : new Cell(rune.ToString(), fg, bg, bold, null);
        x++;
        if (rune.Value is >= 0x1100 and <= 0x115f or >= 0x2e80 and <= 0xa4cf or >= 0xac00 and <= 0xd7a3 or >= 0xff00 and <= 0xff60 or >= 0x1f300 and <= 0x1f9ff or 0x2b50 && x < W) { cells[y * W + x] = new Cell("", fg, bg, bold, null); x++; }
    }

    void Control(string text, char kind)
    {
        if (text.StartsWith('?') || text.StartsWith('>')) return;
        var n = text.Split(';').Select(v => int.TryParse(v, out var k) ? k : 0).ToArray();
        int N(int i, int none) => i < n.Length && n[i] > 0 ? n[i] : none;
        switch (kind)
        {
            // The console of Windows keeps an answer to itself, so there it goes in key by key.
            case 'c': Send(OperatingSystem.IsWindows() ? string.Concat(answer.Select(ch => Pressed(ch == '\r' ? 13 : 0, ch))) : answer); break;
            case 'H': (y, x) = (Math.Min(H, N(0, 1)) - 1, Math.Min(W, N(1, 1)) - 1); break;
            case 'A': y = Math.Max(0, y - N(0, 1)); break;
            case 'B': y = Math.Min(H - 1, y + N(0, 1)); break;
            case 'C': x = Math.Min(W - 1, x + N(0, 1)); break;
            case 'D': x = Math.Max(0, x - N(0, 1)); break;
            case 'G': x = N(0, 1) - 1; break;
            case 'X': for (var i = x; i < Math.Min(W, x + N(0, 1)); i++) cells[y * W + i] = new Cell(" ", fg, bg, false, null); break;
            case 'K': for (var i = n[0] == 0 ? x : 0; i < W; i++) cells[y * W + i] = new Cell(" ", fg, bg, false, null); break;
            case 'J': Array.Fill(cells, new Cell(" ", fg, bg, false, null)); break;
            case 'm':
                for (var i = 0; i < n.Length; i++)
                    if (n[i] == 0) (fg, bg, bold) = (0xffffff, 0, false);
                    else if (n[i] == 1) bold = true; else if (n[i] == 22) bold = false;
                    else if (n[i] is 38 or 48 && i + 4 < n.Length && n[i + 1] == 2) { var c = n[i + 2] << 16 | n[i + 3] << 8 | n[i + 4]; if (n[i] == 38) fg = c; else bg = c; i += 4; }
                break;
        }
    }

    // The way of iTerm2. Only where it lies and that it is a whole PNG.
    void Inline(string text)
    {
        int Size(string name) => int.Parse(text.Split(name + "=")[1].Split(';')[0]);
        var file = Convert.FromBase64String(text[(text.IndexOf(':') + 1)..]);
        if (file[1] != 'P' || !file.AsSpan()[^8..^4].SequenceEqual("IEND"u8)) throw new InvalidDataException("Not a PNG.");
        Images++;
        var tile = new Tile(new Bitmap(0, 0, []), 0, 0);
        for (var r = 0; r < Size("height"); r++) for (var c = 0; c < Size("width"); c++) if (y + r < H && x + c < W) cells[(y + r) * W + x + c] = new Cell("", 0, 0, false, tile);
    }

    void Sixel(string text)
    {
        var at = text.IndexOf('q');
        if (at < 0) return;
        Images++;
        var (palette, pixels, color, px, top, i, w, h) = (new int[256], (int[]?)null, 0, 0, 0, at + 1, 0, 0);
        int[] Numbers()
        {
            var from = ++i;
            while (i < text.Length && (char.IsDigit(text[i]) || text[i] == ';')) i++;
            return [.. text[from..i].Split(';').Select(int.Parse)];
        }
        void Draw(int bits, int many)
        {
            for (var k = 0; k < many; k++, px++) for (var b = 0; b < 6; b++) if ((bits >> b & 1) == 1) if (px >= w || top + b >= h) throw new InvalidDataException("A sixel outside its picture."); else pixels![(top + b) * w + px] = palette[color];
        }
        while (i < text.Length)
            switch (text[i])
            {
                case '"': var size = Numbers(); (w, h) = (size[2], size[3]); pixels = new int[w * h]; break;
                case '#':
                    var n = Numbers();
                    color = n[0];
                    if (n.Length == 5) palette[color] = n[2] * 255 / 100 << 16 | n[3] * 255 / 100 << 8 | n[4] * 255 / 100;
                    break;
                case '!': var run = Numbers()[0]; Draw(text[i++] - 63, run); break;
                case '$': px = 0; i++; break;
                case '-': px = 0; top += 6; i++; break;
                default: Draw(text[i++] - 63, 1); break;
            }
        var picture = new Bitmap(w, h, pixels!);
        for (var r = 0; r * 20 < h; r++) for (var c = 0; c * 10 < w; c++) if (y + r < H && x + c < W) cells[(y + r) * W + x + c] = new Cell("", 0, 0, false, new Tile(picture, c, r));
    }

    // What a part of the screen looks like, to compare.
    public string Look(int fromX, int fromY, int columns, int rows)
    {
        lock (gate) return string.Join('|', Enumerable.Range(0, rows).SelectMany(r => cells.Skip((fromY + r) * W + fromX).Take(columns)).Select(c => $"{c.Ch}{c.Fg:x}{c.Bg:x}"));
    }

    // How much of the picture's area is there, 1 when nothing was drawn over it.
    public double ArtShown(int fromX, int fromY, int columns, int rows)
    {
        lock (gate) return Enumerable.Range(0, rows).Sum(r => Enumerable.Range(0, columns).Count(c => cells[(fromY + r) * W + fromX + c].Tile != null)) / (double)(columns * rows);
    }

    public void Dispose()
    {
        if (!App.HasExited) App.Kill();
        if (OperatingSystem.IsWindows()) ClosePseudoConsole(console);
        keys.Dispose();
    }

    // The sign-in as the app stores it: locked to this Windows account.
    public static byte[] Lock(string words)
    {
        var bytes = Encoding.UTF8.GetBytes(words);
        if (!OperatingSystem.IsWindows()) return bytes;
        var from = new Blob { Length = bytes.Length, Data = Marshal.AllocHGlobal(bytes.Length) };
        Marshal.Copy(bytes, 0, from.Data, bytes.Length);
        Check(CryptProtectData(ref from, null, 0, 0, 0, 1, out var to));
        var done = new byte[to.Length];
        Marshal.Copy(to.Data, done, 0, done.Length);
        return done;
    }
    struct Blob { public int Length; public nint Data; }
    [DllImport("crypt32.dll", SetLastError = true, CharSet = CharSet.Unicode)] static extern bool CryptProtectData(ref Blob from, string? name, nint a, nint b, nint c, int flags, out Blob to);

    static void Check(bool ok) { if (!ok) throw new System.ComponentModel.Win32Exception(); }
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct Startup { public int Size; public nint A, B, C; public int X, Y, W, H, Cw, Ch, Fill, Flags; public short Show, R2; public nint R3, In, Out, Err, Attributes; }
    struct Made { public nint Process, Thread; public int Id, ThreadId; }
    [DllImport("kernel32.dll")] static extern bool CreatePipe(out SafeFileHandle read, out SafeFileHandle write, nint security, int size);
    [DllImport("kernel32.dll")] static extern int CreatePseudoConsole(int size, SafeFileHandle input, SafeFileHandle output, int flags, out nint console);
    [DllImport("kernel32.dll")] static extern int ResizePseudoConsole(nint console, int size);
    [DllImport("kernel32.dll")] static extern void ClosePseudoConsole(nint console);
    [DllImport("kernel32.dll", SetLastError = true)] static extern bool InitializeProcThreadAttributeList(nint list, int count, int flags, ref nint size);
    [DllImport("kernel32.dll", SetLastError = true)] static extern bool UpdateProcThreadAttribute(nint list, int flags, nint attribute, nint value, nint size, nint previous, nint returned);
    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)] static extern bool CreateProcessW(string? app, StringBuilder command, nint a, nint b, bool inherit, int flags, nint env, string? folder, ref Startup start, out Made made);
}
