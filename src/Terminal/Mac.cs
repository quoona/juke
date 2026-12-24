using System.Collections.Concurrent;
using System.Runtime.InteropServices;
using System.Text;

namespace Juke;

// What macOS does its own way: raw keys and mouse from the terminal, the window size, reading pictures.
public static class Mac
{
    public static readonly bool On = !OperatingSystem.IsWindows();
    public static Action Arrived = () => { }, Hung = () => { };

    static readonly ConcurrentQueue<(Screen.Input Input, ConsoleKeyInfo Key)> events = new();
    static readonly byte[] before = new byte[256];
    static Thread? reader;
    static volatile bool open;
    static ConsoleKeyInfo? key;
    static string rest = "";
    static (int X, int Y, long At) click;

    public static void Open()
    {
        if (tcgetattr(0, before) != 0) return;
        var raw = (byte[])before.Clone();
        cfmakeraw(raw);
        tcsetattr(0, 0, raw);
        (open, rest) = (true, "");
        reader = new Thread(Listen, 256 * 1024) { IsBackground = true, Name = "keys" };
        reader.Start();
    }

    // The keyboard is free again when this returns.
    public static void Close()
    {
        if (!open) return;
        open = false;
        reader!.Join();
        // Keys that nobody read yet are dropped.
        tcsetattr(0, 2, before);
    }

    static void Listen()
    {
        var (buffer, text, utf8) = (new byte[4096], new char[4097], Encoding.UTF8.GetDecoder());
        while (open)
        {
            if (!Ready(50)) continue;
            var got = (int)read(0, buffer, buffer.Length);
            if (got < 0 && Marshal.GetLastPInvokeError() is 4 or 35) continue;
            if (got <= 0) { Hung(); return; }
            // Esc alone is a key, with more right behind it is the start of one.
            if (buffer[got - 1] == 27 && Ready(25))
            {
                rest += new string(text, 0, utf8.GetChars(buffer, 0, got, text, 0));
                continue;
            }
            Read(new string(text, 0, utf8.GetChars(buffer, 0, got, text, 0)));
            Arrived();
        }
    }

    static bool Ready(int wait)
    {
        var ask = new Poll { Events = 1 };
        return poll(ref ask, 1, wait) > 0;
    }

    public static Screen.Input? Next()
    {
        if (!events.TryDequeue(out var next)) return null;
        if (next.Input.IsKey) key = next.Key;
        return next.Input;
    }

    public static ConsoleKeyInfo? Key() { var was = key; key = null; return was; }

    static void Read(string words)
    {
        var s = rest + words;
        rest = "";
        for (var i = 0; i < s.Length;)
        {
            if (s[i] != '\x1b' || i + 1 >= s.Length || s[i + 1] is not ('[' or 'O')) { Add(s[i++]); continue; }
            var end = i + 2;
            if (s[i + 1] == '[') while (end < s.Length && s[end] is < '@' or > '~') end++;
            if (end >= s.Length) { rest = s[i..]; return; }
            Sequence(s[(i + 2)..end], s[end]);
            i = end + 1;
        }
    }

    static void Add(char ch)
    {
        ConsoleKey key = ch switch
        {
            '\r' or '\n' => ConsoleKey.Enter, '\t' => ConsoleKey.Tab, '\x7f' or '\b' => ConsoleKey.Backspace, '\x1b' => ConsoleKey.Escape, ' ' => ConsoleKey.Spacebar,
            >= 'a' and <= 'z' => (ConsoleKey)(ch - 32), >= 'A' and <= 'Z' or >= '0' and <= '9' => (ConsoleKey)ch,
            < (char)27 => (ConsoleKey)(ch + 64), _ => 0
        };
        Add(key, ch, ch is > '\0' and < (char)27 and not ('\r' or '\n' or '\t' or '\b'));
    }

    static void Add(ConsoleKey key, char ch = '\0', bool control = false) => events.Enqueue((new Screen.Input(true), new ConsoleKeyInfo(ch, key, false, false, control)));

    static void Sequence(string text, char kind)
    {
        if (text.StartsWith('<')) { Mouse(text[1..].Split(';'), kind); return; }
        var key = kind switch
        {
            'A' => ConsoleKey.UpArrow, 'B' => ConsoleKey.DownArrow, 'C' => ConsoleKey.RightArrow, 'D' => ConsoleKey.LeftArrow, 'H' => ConsoleKey.Home, 'F' => ConsoleKey.End, 'M' => ConsoleKey.Enter,
            '~' => text.Split(';')[0] switch { "1" or "7" => ConsoleKey.Home, "4" or "8" => ConsoleKey.End, "5" => ConsoleKey.PageUp, "6" => ConsoleKey.PageDown, _ => (ConsoleKey)0 },
            _ => (ConsoleKey)0
        };
        if (key != 0) Add(key);
    }

    static void Mouse(string[] parts, char kind)
    {
        if (kind != 'M' || parts.Length != 3 || !int.TryParse(parts[0], out var button) || !int.TryParse(parts[1], out var x) || !int.TryParse(parts[2], out var y)) return;
        // Shift, Option and Ctrl are 4, 8 and 16.
        button &= ~28;
        if (button is 64 or 65) { events.Enqueue((new Screen.Input(false, Wheel: button == 64 ? 1 : -1), default)); return; }
        if (button != 0) return;
        var now = Environment.TickCount64;
        var twice = click.X == x && click.Y == y && now - click.At < 450;
        click = (x, y, twice ? 0 : now);
        events.Enqueue((new Screen.Input(false, x - 1, y - 1, Double: twice), default));
    }

    // ioctl takes a varying number of arguments. Apple Silicon wants those on the stack, so the registers before them are filled up.
    static WinSize Window() => ioctl(1, 0x40087468, 0, 0, 0, 0, 0, 0, out var size) == 0 ? size : default;
    public static (int W, int H) Size() { var size = Window(); return size.Columns == 0 ? (80, 24) : (size.Columns, size.Rows); }

    // How much taller than wide a cell is. Not every terminal says.
    public static double CellShape()
    {
        var size = Window();
        return size.X == 0 || size.Y == 0 || size.Columns == 0 || size.Rows == 0 ? 2 : Math.Clamp((double)size.Y / size.Rows / ((double)size.X / size.Columns), 1.5, 3);
    }

    public static (int Width, int Height, int[] Pixels) Decode(byte[] file)
    {
        nint data = 0, source = 0, image = 0, name = 0, space = 0, context = 0;
        try
        {
            data = Some(CFDataCreate(0, file, file.Length));
            source = Some(CGImageSourceCreateWithData(data, 0));
            image = Some(CGImageSourceCreateImageAtIndex(source, 0, 0));
            var (w, h) = ((int)CGImageGetWidth(image), (int)CGImageGetHeight(image));
            name = Some(CFStringCreateWithCString(0, "kCGColorSpaceSRGB", 0x08000100));
            space = Some(CGColorSpaceCreateWithName(name));
            var pixels = new int[w * h];
            var pin = GCHandle.Alloc(pixels, GCHandleType.Pinned);
            try
            {
                // No alpha, 32 bits with blue first.
                context = Some(CGBitmapContextCreate(pin.AddrOfPinnedObject(), w, h, 8, w * 4, space, 6 | 2 << 12));
                CGContextDrawImage(context, new Box { X = 0, Y = 0, W = w, H = h }, image);
                return (w, h, pixels);
            }
            finally { if (context != 0) CFRelease(context); pin.Free(); }
        }
        finally { foreach (var thing in new[] { space, name, image, source, data }) if (thing != 0) CFRelease(thing); }

        static nint Some(nint thing) => thing != 0 ? thing : throw new InvalidDataException("The cover could not be read.");
    }

    struct Poll { public int File; public short Events, Got; }
    struct WinSize { public ushort Rows, Columns, X, Y; }
    struct Box { public double X, Y, W, H; }
    const string Graphics = "/System/Library/Frameworks/CoreGraphics.framework/CoreGraphics", Foundation = "/System/Library/Frameworks/CoreFoundation.framework/CoreFoundation", Pictures = "/System/Library/Frameworks/ImageIO.framework/ImageIO";
    [DllImport("libc")] static extern int tcgetattr(int file, byte[] mode);
    [DllImport("libc")] static extern int tcsetattr(int file, int when, byte[] mode);
    [DllImport("libc")] static extern void cfmakeraw(byte[] mode);
    [DllImport("libc")] static extern int poll(ref Poll files, uint count, int wait);
    [DllImport("libc", SetLastError = true)] static extern nint read(int file, byte[] buffer, nint size);
    [DllImport("libc")] static extern int ioctl(int file, nint what, nint a, nint b, nint c, nint d, nint e, nint f, out WinSize size);
    [DllImport(Foundation)] static extern nint CFDataCreate(nint allocator, byte[] bytes, nint size);
    [DllImport(Foundation)] static extern nint CFStringCreateWithCString(nint allocator, string words, uint encoding);
    [DllImport(Foundation)] static extern void CFRelease(nint thing);
    [DllImport(Pictures)] static extern nint CGImageSourceCreateWithData(nint data, nint options);
    [DllImport(Pictures)] static extern nint CGImageSourceCreateImageAtIndex(nint source, nint index, nint options);
    [DllImport(Graphics)] static extern nint CGImageGetWidth(nint image);
    [DllImport(Graphics)] static extern nint CGImageGetHeight(nint image);
    [DllImport(Graphics)] static extern nint CGColorSpaceCreateWithName(nint name);
    [DllImport(Graphics)] static extern nint CGBitmapContextCreate(nint pixels, nint width, nint height, nint bits, nint stride, nint space, uint info);
    [DllImport(Graphics)] static extern void CGContextDrawImage(nint context, Box place, nint image);
}
