using System.Text;

namespace Juke;

// juke's own pixel letters, the same as on its website: small letters are 5 high, capitals 7. Marks go on top, so that names in
// Vietnamese and most of Europe have them all. Whatever has a letter that is not here stays in the letters of the terminal.
public static class Letters
{
    const string Raw = """
        a:../../.###/....#/.####/#...#/.#### b:#/#/####/#...#/#...#/#...#/#### c:../../.###/#/#/#/.### d:....#/....#/.####/#...#/#...#/#...#/.####
        e:../../.###/#...#/#####/#/.#### f:..##/.#/###/.#/.#/.#/.# g:../../.####/#...#/#...#/#...#/.####/....#/.### h:#/#/####/#...#/#...#/#...#/#...#
        i:#/./#/#/#/#/# j:..#/./..#/..#/..#/..#/..#/## k:#/#/#..#/#.#/##/#.#/#..# l:#/#/#/#/#/#/.# m:../../######/#..#..#/#..#..#/#..#..#/#..#..#
        n:../../####/#...#/#...#/#...#/#...# o:../../.###/#...#/#...#/#...#/.### p:../../####/#...#/#...#/#...#/####/#/#
        q:../../.####/#...#/#...#/#...#/.####/....#/....# r:../../#.##/##/#/#/# s:../../.####/#/.###/....#/#### t:.#/.#/###/.#/.#/.#/..##
        u:../../#...#/#...#/#...#/#...#/.#### v:../../#...#/#...#/#...#/.#.#/..# w:../../#..#..#/#..#..#/#..#..#/#..#..#/.##.##
        x:../../#...#/.#.#/..#/.#.#/#...# y:../../#...#/#...#/#...#/#...#/.####/....#/.### z:../../#####/...#/..#/.#/#####
        A:.###/#...#/#...#/#####/#...#/#...#/#...# B:####/#...#/#...#/####/#...#/#...#/#### C:.####/#/#/#/#/#/.####
        D:####/#...#/#...#/#...#/#...#/#...#/#### E:#####/#/#/####/#/#/##### F:#####/#/#/####/#/#/# G:.####/#/#/#..##/#...#/#...#/.####
        H:#...#/#...#/#...#/#####/#...#/#...#/#...# I:###/.#/.#/.#/.#/.#/### J:....#/....#/....#/....#/....#/#...#/.###
        K:#...#/#..#/#.#/##/#.#/#..#/#...# L:#/#/#/#/#/#/##### M:#.....#/##...##/#.#.#.#/#..#..#/#.....#/#.....#/#.....#
        N:#...#/##..#/#.#.#/#..##/#...#/#...#/#...# O:.###/#...#/#...#/#...#/#...#/#...#/.### P:####/#...#/#...#/####/#/#/#
        Q:.###/#...#/#...#/#...#/#.#.#/#..#/.##.# R:####/#...#/#...#/####/#.#/#..#/#...# S:.####/#/#/.###/....#/....#/####
        T:#####/..#/..#/..#/..#/..#/..# U:#...#/#...#/#...#/#...#/#...#/#...#/.### V:#...#/#...#/#...#/#...#/.#.#/.#.#/..#
        W:#.....#/#.....#/#.....#/#..#..#/#..#..#/#..#..#/.##.## X:#...#/#...#/.#.#/..#/.#.#/#...#/#...# Y:#...#/#...#/.#.#/..#/..#/..#/..#
        Z:#####/....#/...#/..#/.#/#/##### 0:.###/#...#/#...#/#...#/#...#/#...#/.### 1:.#/##/.#/.#/.#/.#/### 2:.###/#...#/....#/...#/..#/.#/#####
        3:####/....#/....#/.###/....#/....#/#### 4:#..#/#..#/#..#/#####/...#/...#/...# 5:#####/#/####/....#/....#/#...#/.###
        6:.###/#/#/####/#...#/#...#/.### 7:#####/....#/...#/..#/..#/.#/.# 8:.###/#...#/#...#/.###/#...#/#...#/.###
        9:.###/#...#/#...#/.####/....#/....#/.### .:./././././../# ,:./././././../.#/# !:#/#/#/#/#/./# ?:.###/#...#/....#/...#/..#/./..# ':#/#
        -:./././../### ::./././#/././# /:....#/....#/...#/..#/.#/#/# +:././..#/..#/#####/..#/..# (:.#/#/#/#/#/#/.# ):#/.#/.#/.#/.#/.#/#
        &:.##/#..#/#..#/.##/#.#.#/#..#/.##.# ":#.#/#.# *:././#.#/.#/#.# [:##/#/#/#/#/#/## ]:##/.#/.#/.#/.#/.#/## =:./././###/./###
        #:./.#.#/#####/.#.#/#####/.#.#
        """;

    static readonly Dictionary<string, string[]> Shapes = Raw.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).ToDictionary(s => s[..1], s => s[2..].Split('/'));

    static readonly Dictionary<char, string[]> Marks = new()
    {
        ['\u0301'] = ["..#", ".#."], ['\u0300'] = ["#..", ".#."], ['\u0309'] = ["##.", ".#."], ['\u0303'] = [".#.#", "#.#."], ['\u0302'] = [".#.", "#.#"], ['\u0306'] = ["#.#", ".#."], ['\u0308'] = ["#.#", "..."],
    };
    // Beside a circumflex or breve there is less room.
    static readonly Dictionary<char, string[]> Beside = new() { ['\u0301'] = [".#", "#."], ['\u0300'] = ["#.", ".#"], ['\u0309'] = ["##", ".#"], ['\u0303'] = [".##", "##."] };
    const char Circumflex = '\u0302', Breve = '\u0306', Horn = '\u031b', Below = '\u0323';

    static readonly Dictionary<Rune, (int Width, List<(int X, int Y)> On)?> known = [];
    static (string Words, (int Width, List<(int X, int Y)> On)? Drawn) last = ("", null);

    // The pixels of these words from the top of a capital down, and how wide they are. Null when a letter is missing.
    public static (int Width, List<(int X, int Y)> On)? Of(string words)
    {
        if (last.Words == words) return last.Drawn;
        var (x, on) = (0, new List<(int, int)>());
        last = (words, null);
        foreach (var rune in words.Normalize(NormalizationForm.FormC).EnumerateRunes())
        {
            if (rune.Value == ' ') { x += 4; continue; }
            if (!known.TryGetValue(rune, out var letter)) known[rune] = letter = Make(rune);
            if (letter is not { } l) return null;
            foreach (var (i, j) in l.On) on.Add((x + i, j));
            x += l.Width + 1;
        }
        last = (words, on.Count == 0 ? null : (x - 1, on));
        return last.Drawn;
    }

    static (int, List<(int, int)>)? Make(Rune rune)
    {
        var parts = rune.ToString().Normalize(NormalizationForm.FormD);
        var letter = parts[..1] switch { "đ" => "d", "Đ" => "D", "’" or "‘" or "`" => "'", "“" or "”" => "\"", "–" or "—" => "-", var other => other };
        if (!Shapes.TryGetValue(letter, out var rows) || parts.Skip(1).Any(m => m is not (Horn or Below) && !Marks.ContainsKey(m))) return null;
        var (hat, tone, on) = (parts.FirstOrDefault(m => m is Circumflex or Breve), parts.FirstOrDefault(m => m is not (Circumflex or Breve) && Marks.ContainsKey(m)), new List<(int, int)>());
        // An i with a mark has no dot.
        if (hat + tone != 0 && letter is "i" or "j") rows = ["", "", .. rows[2..]];
        var (inner, top) = (rows.Max(r => r.Length), char.IsLower(letter[0]) ? 2 : 0);
        var width = inner;
        void Put(string[] shape, int x, int y) { for (var j = 0; j < shape.Length; j++) for (var i = 0; i < shape[j].Length; i++) if (shape[j][i] == '#') on.Add((x + i, y + j)); }
        int Middle(int w) => (int)Math.Floor((inner - w) / 2.0);

        Put(rows, 0, 0);
        if (parts[0] == 'đ') { Put(["##.#"], inner - 3, 1); width++; }
        if (parts[0] == 'Đ') Put(["#.#"], -1, 3);
        if (hat != 0 && Beside.TryGetValue(tone, out var small)) { Put(Marks[hat], Middle(5), top - 2); Put(small, Middle(5) + 3, top - 3); }
        else if (hat != 0 || tone != 0) { var mark = Marks[hat != 0 ? hat : tone]; Put(mark, Middle(mark[0].Length), top - 3 + (hat != 0 ? 1 : 0)); }
        if (parts.Contains(Horn)) { Put(["#", "#"], inner, top - 1); width++; }
        // Under a y is its tail, so the dot stands beside it.
        if (parts.Contains(Below)) on.Add((rows.Length > 8 ? inner : Middle(1), 8));
        return (width, on);
    }
}
