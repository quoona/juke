using System.IO.Compression;
using System.Runtime.InteropServices;
using System.Text;

namespace Juke;

// Album art for the terminal: scaled to its place, corners rounded as Spotify asks, written the way the terminal takes it.
// Windows Terminal scales sixels as if a cell were 10 x 20 pixels.
public static class Cover
{
    public static (byte[] Code, int Tone) Encode(byte[] file, int cells, int background)
    {
        var picture = Decode(file);
        if (Screen.Takes == Screen.Art.None) return ([], Tone(picture));
        var (w, h, fine) = SizeOf(cells, cells / 2);
        return (Write(Fit(picture, w, h, 4 * fine, background), w, h, cells, cells / 2), Tone(picture));
    }

    // Spotify's own mark, white, as its design rules ask on something dark: https://developer.spotify.com/documentation/design
    // Bright is where it is, dark is what lies behind it.
    const string Spotify = "iVBORw0KGgoAAAANSUhEUgAAADAAAAAwBAAAAAC3mUtaAAABvElEQVR42o1UPS9DURh+rwaL4TYqYpGKQRgwmURMDJYOJGVQIogYECT+gIjJVySE1NIJibUkTTsYxKBjB99NxEDSpFLR9PY8cs49t/ejveIZbs59n3Per/O8h0iiajSWYff7fnKgMQkBbclub8pAgu1a7bUlO8AWTXtVEhZoZpxx2PBm2GvgwIQkFpzEt26vRhkCgugrJ9KCSJYTmqgBFcBr6axEvBLRCYDi5cb0yMzaeakBeSIlA0RUowVBGZCpPIRm6ZoylpFB6oAfW6Mb4pxIUJc8oXhL/sIAshQCEBk8egLwGZ3SmS0gJ5Iy8bEsu5qnuKOClJ9IAQr0rP8/XJ2e3YlVoZ88QJF4dmxdv7T6Ob5NC/QCjPimL/OS5w2XgnixlNEmfQtX3+Sb3Tw8WO0W9yYYpgd/lOdv+g0JFB3psggRXfDcHAUCKVUQedESsOhwi7d14Jiv33v4N8ebCGzLlHxh42CWtx3gMb2CGpJEQtfCdTAGsNsVlajDUINiEToKk1JmTCV7WmxX950nomZ7unshQ4qugnOVaCUppv8eA9fBcR811+Ekj9s4uz4ARO3mk7Hzv0em/Fn6BQvS3EFhKDoxAAAAAElFTkSuQmCC";
    public const int MarkColumns = 3, MarkRows = 2;

    // 24 pixels wide, at the right edge of its cells and this many pixels from their top.
    public static byte[] Mark(int down, int background)
    {
        var (w, h, fine) = SizeOf(MarkColumns, MarkRows);
        var size = 24 * fine;
        var (shape, whole) = (Fit(Decode(Convert.FromBase64String(Spotify)), size, size, 0, 0), new int[w * h]);
        Array.Fill(whole, background);
        for (var y = 0; y < size && y + down * fine < h; y++)
            for (var x = 0; x < size; x++) whole[(y + down * fine) * w + w - size + x] = Screen.Mix(background, 0xffffff, (shape[y * size + x] & 255) / 255.0);
        return Write(whole, w, h, MarkColumns, MarkRows);
    }

    // Twice as fine for the sharp screens of Macs, and as tall as its cells really are.
    static (int W, int H, int Fine) SizeOf(int columns, int rows) => Screen.Takes == Screen.Art.Sixel ? (columns * 10, rows * 20, 1) : (columns * 20, (int)Math.Round(rows * 20 * Mac.CellShape()), 2);

    static byte[] Write(int[] pixels, int w, int h, int columns, int rows)
    {
        if (Screen.Takes == Screen.Art.Sixel) return Sixels(pixels, w, h);
        var png = Convert.ToBase64String(Png(pixels, w, h));
        return Encoding.ASCII.GetBytes(Screen.Takes == Screen.Art.Iterm ? $"\x1b]1337;File=inline=1;width={columns};height={rows};preserveAspectRatio=0;doNotMoveCursor=1:{png}\a" : Kitty(png, columns, rows));
    }

    // The colour that stands out most, for the label of the record, the tape and the stage lights.
    static int Tone(Picture picture)
    {
        var sums = new double[24, 4];
        for (var i = 0; i < picture.Pixels.Length; i += 7)
        {
            var (r, g, b) = (picture.Pixels[i] >> 16 & 255, picture.Pixels[i] >> 8 & 255, picture.Pixels[i] & 255);
            double most = Math.Max(r, Math.Max(g, b)), span = most - Math.Min(r, Math.Min(g, b));
            if (span < 24) continue;
            var hue = most == r ? (g - b) / span + 6 : most == g ? (b - r) / span + 2 : (r - g) / span + 4;
            var weight = span * span / most;
            foreach (var (c, v) in new[] { r, g, b, 1.0 }.Select((v, c) => (c, v))) sums[(int)(hue * 4) % 24, c] += v * weight;
        }
        // Two neighbours together, a colour can lie on the border between them.
        double Weight(int h) => sums[h, 3] + sums[(h + 1) % 24, 3];
        var best = Enumerable.Range(0, 24).MaxBy(Weight);
        if (Weight(best) < picture.Pixels.Length / 7 * 2) return Plain;
        var color = new double[3];
        for (var c = 0; c < 3; c++) color[c] = (sums[best, c] + sums[(best + 1) % 24, c]) / Weight(best);
        // Bright enough for a dark window.
        var lift = 205 / color.Max();
        return color.Aggregate(0, (sum, v) => sum << 8 | (int)Math.Clamp(v * lift, 50, 255));
    }

    public const int Plain = 0xc9b48a;

    record Picture(int Width, int Height, int[] Pixels);

    // In pieces of 4096 characters.
    static string Kitty(string png, int columns, int rows) => string.Concat(png.Chunk(4096).Select((piece, i) => $"\x1b_G{(i == 0 ? $"a=T,f=100,q=2,C=1,c={columns},r={rows}," : "")}m={((i + 1) * 4096 < png.Length ? 1 : 0)};{new string(piece)}\x1b\\"));

    static byte[] Png(int[] pixels, int w, int h)
    {
        var rows = new byte[h * (w * 3 + 1)];
        for (var y = 0; y < h; y++)
            for (var x = 0; x < w; x++)
                for (var c = 0; c < 3; c++) rows[y * (w * 3 + 1) + 1 + x * 3 + c] = (byte)(pixels[y * w + x] >> 16 - c * 8);
        using var packed = new MemoryStream();
        using (var zip = new ZLibStream(packed, CompressionLevel.Fastest, true)) zip.Write(rows);
        using var file = new MemoryStream();
        file.Write([0x89, (byte)'P', (byte)'N', (byte)'G', 13, 10, 26, 10]);
        Part("IHDR", [.. Number(w), .. Number(h), 8, 2, 0, 0, 0]);
        Part("IDAT", packed.ToArray());
        Part("IEND", []);
        return file.ToArray();

        static byte[] Number(int n) => [(byte)(n >> 24), (byte)(n >> 16), (byte)(n >> 8), (byte)n];
        void Part(string kind, byte[] body)
        {
            byte[] whole = [.. Encoding.ASCII.GetBytes(kind), .. body];
            var sum = uint.MaxValue;
            foreach (var b in whole) { sum ^= b; for (var k = 0; k < 8; k++) sum = (sum & 1) == 1 ? sum >> 1 ^ 0xedb88320 : sum >> 1; }
            file.Write(Number(body.Length));
            file.Write(whole);
            file.Write(Number((int)~sum));
        }
    }

    static Picture Decode(byte[] file)
    {
        if (Mac.On) { var (w, h, pixels) = Mac.Decode(file); return new Picture(w, h, pixels); }
        if (token == 0)
        {
            var start = new Startup { Version = 1 };
            Check(GdiplusStartup(out token, ref start, 0));
        }
        var stream = SHCreateMemStream(file, file.Length);
        nint bitmap = 0;
        try
        {
            Check(GdipCreateBitmapFromStream(stream, out bitmap));
            Check(GdipGetImageWidth(bitmap, out var width));
            Check(GdipGetImageHeight(bitmap, out var height));
            var area = new Area { Width = width, Height = height };
            Check(GdipBitmapLockBits(bitmap, ref area, 1, 0x26200a, out var locked));
            var pixels = new int[width * height];
            for (var y = 0; y < height; y++) Marshal.Copy(locked.Scan0 + y * locked.Stride, pixels, y * width, width);
            GdipBitmapUnlockBits(bitmap, ref locked);
            return new Picture(width, height, pixels);
        }
        finally
        {
            if (bitmap != 0) GdipDisposeImage(bitmap);
            Marshal.Release(stream);
        }
    }

    // The whole picture, never cropped. One that is not square keeps its shape.
    static int[] Fit(Picture picture, int wide, int tall, int corner, int background)
    {
        var scale = Math.Max(picture.Width / (double)wide, picture.Height / (double)tall);
        var (w, h) = (Math.Clamp((int)Math.Round(picture.Width / scale), 1, wide), Math.Clamp((int)Math.Round(picture.Height / scale), 1, tall));
        var (left, top) = ((wide - w) / 2, (tall - h) / 2);
        var across = Weights(picture.Width, w);
        var down = Weights(picture.Height, h);
        var half = new float[w * picture.Height * 3];
        for (var y = 0; y < picture.Height; y++)
            for (var x = 0; x < w; x++)
                foreach (var (from, weight) in across[x])
                {
                    var pixel = picture.Pixels[y * picture.Width + from];
                    for (var c = 0; c < 3; c++) half[(y * w + x) * 3 + c] += (pixel >> 16 - c * 8 & 255) * weight;
                }
        var result = new int[wide * tall];
        Array.Fill(result, background);
        for (var y = 0; y < h; y++)
            for (var x = 0; x < w; x++)
            {
                double dx = Math.Max(0, Math.Max(corner - 0.5 - x, x - (w - corner - 0.5))), dy = Math.Max(0, Math.Max(corner - 0.5 - y, y - (h - corner - 0.5)));
                if (dx * dx + dy * dy > corner * corner) continue;
                var color = 0;
                for (var c = 0; c < 3; c++)
                {
                    var sum = 0f;
                    foreach (var (from, weight) in down[y]) sum += half[(from * w + x) * 3 + c] * weight;
                    color = color << 8 | Math.Clamp((int)(sum + 0.5f), 0, 255);
                }
                result[(top + y) * wide + left + x] = color;
            }
        return result;
    }

    static (int From, float Weight)[][] Weights(int from, int to)
    {
        var step = from / (double)to;
        var reach = Math.Max(1, step);
        return [.. Enumerable.Range(0, to).Select(i =>
        {
            var middle = (i + 0.5) * step - 0.5;
            var near = Enumerable.Range((int)Math.Ceiling(middle - reach), (int)(2 * reach) + 2).Where(j => j >= 0 && j < from && Math.Abs(j - middle) < reach).Select(j => (From: j, Weight: 1 - Math.Abs(j - middle) / reach)).ToArray();
            var sum = near.Sum(n => n.Weight);
            return near.Select(n => (n.From, (float)(n.Weight / sum))).ToArray();
        })];
    }

    static byte[] Sixels(int[] pixels, int w, int h)
    {
        static int Key(int color) => color >> 9 & 0x7c00 | color >> 6 & 0x3e0 | color >> 3 & 31;
        var counts = new int[32768];
        foreach (var pixel in pixels) counts[Key(pixel)]++;
        // Median cut: the box with the most to gain is halved until there are 256.
        List<int[]> boxes = [[.. Enumerable.Range(0, counts.Length).Where(k => counts[k] > 0)]];
        while (boxes.Count < 256)
        {
            var (best, worth, shift) = (-1, 0L, 0);
            for (var i = 0; i < boxes.Count; i++)
                foreach (var channel in new[] { 10, 5, 0 })
                {
                    var (low, high, many) = (31, 0, 0L);
                    foreach (var key in boxes[i]) { var v = key >> channel & 31; low = Math.Min(low, v); high = Math.Max(high, v); many += counts[key]; }
                    if (high > low && (high - low) * many > worth) (best, worth, shift) = (i, (high - low) * many, channel);
                }
            if (best < 0) break;
            var box = boxes[best].OrderBy(key => key >> shift & 31).ToArray();
            var (total, seen, cut) = (box.Sum(key => (long)counts[key]), 0L, 0);
            while (cut < box.Length - 1 && (seen += counts[box[cut]]) * 2 < total) cut++;
            cut = Math.Clamp(cut, 1, box.Length - 1);
            boxes[best] = box[..cut];
            boxes.Add(box[cut..]);
        }
        var paletteOf = new byte[32768];
        for (var i = 0; i < boxes.Count; i++) foreach (var key in boxes[i]) paletteOf[key] = (byte)i;
        var sums = new long[boxes.Count, 4];
        foreach (var pixel in pixels)
        {
            var i = paletteOf[Key(pixel)];
            sums[i, 0] += pixel >> 16 & 255; sums[i, 1] += pixel >> 8 & 255; sums[i, 2] += pixel & 255; sums[i, 3]++;
        }

        var text = new StringBuilder($"\x1bP0;1q\"1;1;{w};{h}", w * h);
        for (var i = 0; i < boxes.Count; i++)
        {
            int Percent(int channel) => (int)Math.Round(sums[i, channel] / (double)sums[i, 3] * 100 / 255);
            text.Append('#').Append(i).Append(";2;").Append(Percent(0)).Append(';').Append(Percent(1)).Append(';').Append(Percent(2));
        }
        // Six rows of pixels at a time, one pass for each colour in them.
        var bits = new byte[256 * w];
        for (var top = 0; top < h; top += 6)
        {
            Array.Clear(bits);
            var used = new bool[256];
            for (var y = top; y < Math.Min(h, top + 6); y++)
                for (var x = 0; x < w; x++)
                {
                    var i = paletteOf[Key(pixels[y * w + x])];
                    used[i] = true;
                    bits[i * w + x] |= (byte)(1 << y - top);
                }
            for (var i = 0; i < 256; i++)
            {
                if (!used[i]) continue;
                text.Append('#').Append(i);
                for (var x = 0; x < w;)
                {
                    var (mark, run) = (bits[i * w + x], 1);
                    while (x + run < w && bits[i * w + x + run] == mark) run++;
                    if (mark == 0 && x + run == w) break;
                    if (run > 3) text.Append('!').Append(run).Append((char)(63 + mark)); else text.Append((char)(63 + mark), run);
                    x += run;
                }
                text.Append('$');
            }
            text.Append('-');
        }
        text.Length--;
        return Encoding.ASCII.GetBytes(text.Append("\x1b\\").ToString());
    }

    static void Check(int status) { if (status != 0) throw new InvalidDataException($"The cover could not be read, GDI+ says {status}."); }

    static nint token;
    struct Startup { public int Version; public nint Callback; public int NoThread, NoCodecs; }
    struct Area { public int X, Y, Width, Height; }
    struct Locked { public int Width, Height, Stride, Format; public nint Scan0, Reserved; }
    [DllImport("shlwapi.dll")] static extern nint SHCreateMemStream(byte[] data, int size);
    [DllImport("gdiplus.dll")] static extern int GdiplusStartup(out nint token, ref Startup input, nint output);
    [DllImport("gdiplus.dll")] static extern int GdipCreateBitmapFromStream(nint stream, out nint bitmap);
    [DllImport("gdiplus.dll")] static extern int GdipGetImageWidth(nint image, out int width);
    [DllImport("gdiplus.dll")] static extern int GdipGetImageHeight(nint image, out int height);
    [DllImport("gdiplus.dll")] static extern int GdipBitmapLockBits(nint bitmap, ref Area area, int read, int format, out Locked locked);
    [DllImport("gdiplus.dll")] static extern int GdipBitmapUnlockBits(nint bitmap, ref Locked locked);
    [DllImport("gdiplus.dll")] static extern int GdipDisposeImage(nint image);
}
