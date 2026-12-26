namespace Juke;

// The crew. With an instrument while music plays, with coffee when it stops. One letter is one pixel: a cell wide and half a cell high.
public static class Sprites
{
    public const int Ga = 0, Vang = 1, Muop = 2, Bara = 3, Coc = 4, Don = 5;
    public static readonly string[] Names = ["ga", "vang", "muop", "bara", "coc", "don"];
    public static readonly string[] Plays = ["vocals", "guitar", "piano", "drums", "bass", "horn"];
    // Everyone keeps a rhythm of their own. It does not follow the song: Spotify does not allow visuals synced to a recording.
    public static readonly int[] Tempo = [620, 300, 240, 270, 520, 900];

    static readonly string[][] Halves =
    [
        ["..R.R", "..RRR", ".BBBB", ".BKBB", ".BKBY", "SBBBB", ".BBBB", "..Y.."],
        ["..BBL", "SSBBL", "SSKBL", "SSKBL", "S.BLK", "..BLR", ".BBLL", "..L.."],
        ["B....", "BB.SS", "BBBSS", "BKBBB", "BKBBR", "BBBLL", ".BBLL", ".L.L."],
        ["BB...", "BSBBB", ".BBBB", ".BKBB", ".BKLL", ".BBLK", "BBLLL", ".SS.."],
        [".TT..", "BTKB.", "BTKBB", "BBBBB", "BKKKK", "BBBBB", "SBLLL", "GG.B."],
        ["SS.BB", "SSBBB", "SSBBB", "SSKBL", "SSKBL", ".BBTL", ".BBBL", ".TT.L"]
    ];
    static readonly string[] Coffee = ["....M.M", "...M.M.", "", "...CCC.", "...CCCCC", "BBBCCC.C", "...CCCCC", "...CCC"];

    // Two frames each. Between holds the two on the way: from the first to the second, and back.
    public static readonly string[][][] Band =
    [
        [["...R.RR.R...", "...RRRRRR...", "..BBBBBBBB..", "..BKBBBBKB..", "..BKBYYBKB..", "..BBBBHHBB..", "..BBBBHHBB..", ".SBBBBBBPBS.", ".SBBBBBBBPS.", "...BBBBBB...", "...Y....Y..."],
         ["...R.RR.R...", "...RRRRRR...", "..BBBBBBBB..", "..BKBBBBKB..", "..BKYYYYKB..", "..BBRRHHBB..", "S.BBYYHHBB..", ".SBBBBBBPBS.", "..BBBBBBBPS.", "...BBBBBB...", "...Y....Y..."]],
        [["...BBLLBB......", ".SSBBLLBBSS..UU", ".SSKBLLBKSS.VVU", ".SSKBLLBKSS.VV.", ".S.BLKKLB.SVV..", "...BLRRLB.VBB..", "...BBLLLBVVBB..", "..UUUUUUVV.....", ".UULLPPUU......", "UUUUPPUUB......", "UUUUUUU.BB.....", ".UUUULL.LL....."],
         ["...BBLLBB......", ".SSBBLLBBSS..UU", ".SSKBLLBKSS.VVU", ".SSKBLLBKSS.VV.", ".S.BLKKLB.SVV..", "...BLRRLB.VBB..", "...BBLLLBVVBB..", "..UUUUUUVV.....", ".UUUUPPUU......", "UULLPPUUB......", "UUUUUUU.BB.....", ".UUUULL.LL....."]],
        [["...B........B...", "...BB.SSSS.BB...", "...BBBSSSSBBB...", "...BKBBBBBBKB...", "...BKBBRRBBKB...", "...BBBLLLLBBB...", "...SSBLLLLB.SS..", "RRRSSRRRRRRRSSRR", "RTKSSTKTTKTKSSTR", "RTTTTTTTTTTTTTTR", "RRRRRRRRRRRRRRRR", "..D..........D.."],
         ["...B........B...", "...BB.SSSS.BB...", "...BBBSSSSBBB...", "...BKBBBBBBKB...", "...BKBBRRBBKB...", "...BBBLLLLBBB...", "..SS.BLLLLBSS...", "RRSSRRRRRRRSSRRR", "RTSSTKTKTTKSSKTR", "RTTTTTTTTTTTTTTR", "RRRRRRRRRRRRRRRR", "..D..........D.."]],
        [["....BB......BB....", "....BSBBBBBBSB....", ".O...BBBBBBBB.....", "..O..BKBBBBKB..YYY", "YYYB.BKLLLLKB...H.", ".H.BBBBLKKLBBB..H.", ".H..BBLLLLLLBBO.H.", ".RRRR.RRRRRR.OORR.", ".TTTT.RTTTTR.TTTT.", ".TTTT.RTTTTR.TTTT.", ".RRRR.RTTTTR.RRRR.", ".D..D.RRRRRR.D..D."],
         ["....BB......BB....", "....BSBBBBBBSB....", ".....BBBBBBBB...O.", ".....BKBBBBKB..OYY", "YYY..BKLLLLKB.B.H.", ".H.BBBBLKKLBBBB.H.", ".HOBBBLLLLLLBB..H.", ".RROO.RRRRRR.RRRR.", ".TTTT.RTTTTR.TTTT.", ".TTTT.RTTTTR.TTTT.", ".RRRR.RTTTTR.RRRR.", ".D..D.RRRRRR.D..D."]],
        [["............NNN.", "............NN..", ".TT....TT...NN..", "BTKB..BKTB..NN..", "BTKBBBBKTB..NN..", "BBBBBBBBBB.BBN..", "BKKKKKKKKBBBBWW.", "BBBBBBBBBB.WWPWW", "SBLLLLLLBS.WWPWW", "SBLLLLLLBBBBWPW.", "SBLLLLLLBSBBWPWW", "GG.BBBB.GG..WWW."],
         ["............NNN.", "............NN..", ".TT....TT...NN..", "BTKB..BKTB.BBN..", "BTKBBBBKTBBBBN..", "BBBBBBBBBBB.NN..", "BKKKKKKKKB..WWW.", "BLLLLLLLLB.WWPWW", "SLLLLLLLLS.WWPWW", "SBLLLLLLBS..WPW.", "SBLLLLLLBBBBWPWW", "GG.BBBB.GGBBWWW."]],
        [["SS.BBBB.SS......", "SSBBBBBBSS.....Y", "SSBBBBBBSS....YY", "SSKBBBBKSS....YO", "SSKBLLBKSS...YYO", ".BBBLLLLLLYYYYYO", ".BBTLLLLLL...YYO", ".BBBBBBBB.....YO", ".BBBBBBBB.....YY", ".TT....TT......Y"],
         ["SS.BBBB.SS.....Y", "SSBBBBBBSS....YY", "SSBBBBBBSS....YO", "SSKBBBBKSS...YYO", "SSKBLLBKLLYYYYYO", ".BBBLLLLLL...YYO", ".BBTLLLL......YO", ".BBBBBBBB.....YY", ".BBBBBBBB......Y", ".TT....TT......."]]
    ];

    public static readonly string[][][] Between =
    [
        [["...R.RR.R...", "...RRRRRR...", "..BBBBBBBB..", "..BKBBBBKB..", "..BKBYYBKB..", "..BBYYHHBB..", "..BBBBHHBB..", "SSBBBBBBPBS.", "..BBBBBBBPS.", "...BBBBBB...", "...Y....Y..."],
         ["...R.RR.R...", "...RRRRRR...", "..BBBBBBBB..", "..BKBBBBKB..", "..BKBYYBKB..", "..BBYYHHBB..", "..BBBBHHBB..", "SSBBBBBBPBS.", "..BBBBBBBPS.", "...BBBBBB...", "...Y....Y..."]],
        [["...BBLLBB......", ".SSBBLLBBSS..UU", ".SSKBLLBKSS.VVU", ".SSKBLLBKSS.VV.", ".S.BLKKLB.SVV..", "...BLRRLB.VBB..", "...BBLLLBVVBB..", "..UUUUUUVV.....", ".UULUPPUU......", "UUULPPUUB......", "UUUUUUU.BB.....", ".UUUULL.LL....."],
         ["...BBLLBB......", ".SSBBLLBBSS..UU", ".SSKBLLBKSS.VVU", ".SSKBLLBKSS.VV.", ".S.BLKKLB.SVV..", "...BLRRLB.VBB..", "...BBLLLBVVBB..", "..UUUUUUVV.....", ".UULUPPUU......", "UUULPPUUB......", "UUUUUUU.BB.....", ".UUUULL.LL....."]],
        [["...B........B...", "...BB.SSSS.BB...", "...BBBSSSSBBB...", "...BKBBBBBBKB...", "...BKBBRRBBKB...", "..SSBBLLLLBBB...", "..SS.BLLLLBSS...", "RRRRRRRRRRRSSRRR", "RTKTTKTKTTKSSKTR", "RTTTTTTTTTTTTTTR", "RRRRRRRRRRRRRRRR", "..D..........D.."],
         ["...B........B...", "...BB.SSSS.BB...", "...BBBSSSSBBB...", "...BKBBBBBBKB...", "...BKBBRRBBKB...", "...BBBLLLLBBSS..", "...SSBLLLLB.SS..", "RRRSSRRRRRRRRRRR", "RTKSSTKTTKTKTKTR", "RTTTTTTTTTTTTTTR", "RRRRRRRRRRRRRRRR", "..D..........D.."]],
        [["....BB......BB....", "....BSBBBBBBSB....", ".....BBBBBBBB.....", ".....BKBBBBKB..YYY", "YYY..BKLLLLKB...H.", ".OOBBBBLKKLBBBBOO.", ".H..BBLLLLLLBB..H.", ".RRRR.RRRRRR.RRRR.", ".TTTT.RTTTTR.TTTT.", ".TTTT.RTTTTR.TTTT.", ".RRRR.RTTTTR.RRRR.", ".D..D.RRRRRR.D..D."],
         ["....BB......BB....", "....BSBBBBBBSB....", ".....BBBBBBBB.....", ".....BKBBBBKB..YYY", "YYY..BKLLLLKB...H.", ".OOBBBBLKKLBBBBOO.", ".H..BBLLLLLLBB..H.", ".RRRR.RRRRRR.RRRR.", ".TTTT.RTTTTR.TTTT.", ".TTTT.RTTTTR.TTTT.", ".RRRR.RTTTTR.RRRR.", ".D..D.RRRRRR.D..D."]],
        [["............NNN.", "............NN..", ".TT....TT...NN..", "BTKB..BKTB..NN..", "BTKBBBBKTB.BBN..", "BBBBBBBBBBBBBN..", "BKKKKKKKKB..WWW.", "BBLLLLLLBB.WWPWW", "SBLLLLLLBS.WWPWW", "SBLLLLLLBBB.WPW.", "SBLLLLLLBBB.WPWW", "GG.BBBB.GG..WWW."],
         ["............NNN.", "............NN..", ".TT....TT...NN..", "BTKB..BKTB..NN..", "BTKBBBBKTB.BBN..", "BBBBBBBBBBBBBN..", "BKKKKKKKKB..WWW.", "BBLLLLLLBB.WWPWW", "SBLLLLLLBS.WWPWW", "SBLLLLLLBBB.WPW.", "SBLLLLLLBBB.WPWW", "GG.BBBB.GG..WWW."]],
        [["SS.BBBB.SS.....Y", "SSBBBBBBSS....YY", "SSBBBBBBSS....YO", "SSKBBBBKSS...YYO", "SSKBLLBKSS..YYYO", ".BBBLLLLLLYY.YYO", ".BBTLLLLLL....YO", ".BBBBBBBB.....YY", ".BBBBBBBB......Y", ".TT....TT......."],
         ["SS.BBBB.SS......", "SSBBBBBBSS.....Y", "SSBBBBBBSS....YY", "SSKBBBBKSS....YO", "SSKBLLBKLLYY.YYO", ".BBBLLLLLL..YYYO", ".BBTLLLL.....YYO", ".BBBBBBBB.....YO", ".BBBBBBBB.....YY", ".TT....TT......Y"]]
    ];
    // The dog comes down from a hop, and its ears come later.
    public static readonly string[] Ears = [".SSBBLLBBSS....", ".SSBBLLBBSS..UU", ".SSKBLLBKSS.VVU", ".S.KBLLBK.S.VV.", "...BLKKLB..VV.."];

    public static readonly string[][] Bare = [.. Halves.Select(half => half.Select(Whole).ToArray())];
    public static readonly string[][] Rest = [.. Halves.Select(half => half.Select((row, y) => WithCoffee(Whole(row).PadRight(16, '.').ToCharArray(), Coffee[y])).ToArray())];
    // Eyes are two pixels high. Closed, only the lower one is left.
    public static readonly string[][] Naps = [.. Bare.Select(rows => rows.Select((row, y) => new string([.. row.Select((ch, x) => ch == 'K' && y + 1 < rows.Length && rows[y + 1][x] == 'K' ? 'B' : ch)])).ToArray())];
    // A yawn on the face: row, column, colours. While they play, the head is a little further to the right or down.
    public static readonly (int Row, int Left, string Line)[][] Yawns =
    [
        [(4, 3, "YYYY"), (5, 4, "RR"), (6, 4, "YY")], [(5, 3, "KKKK"), (6, 3, "KRRK"), (7, 4, "KK")], [(5, 3, "KKKK"), (6, 3, "KRRK")],
        [(6, 3, "KRRK"), (7, 3, "KKKK")], [(4, 1, "KKKKKKKK"), (5, 1, "KRRRRRRK"), (6, 2, "KKKKKK")], [(-1, 4, "LL"), (0, 4, "LL"), (1, 4, "LL"), (2, 4, "LL"), (5, 3, "TKKT"), (6, 4, "RR"), (7, 4, "BB")]
    ];
    public static readonly (int X, int Y)[] Heads = [(1, 0), (1, 0), (3, 0), (4, 0), (0, 2), (0, 0)];
    public static readonly int[][] Colors =
    [
        Paint(0xf5ead6, 0xa9744a, 0xffffff, 0xa3c76d), Paint(0xd9a05b, 0xa86f3c, 0xf5ead6), Paint(0xe9d9bd, 0xa9744a, 0xfffaf0, 0xa3c76d),
        Paint(0xa9744a, 0x7d5231, 0xdcb88d), Paint(0xa3c76d, 0x7b9c4c, 0xdbe8b0), Paint(0x9fb3cc, 0x6f86a3, 0xcbd8e8)
    ];

    public static readonly string[] Note = [".TT", ".T.", "TT.", "TT."], Pair = [".TTTT", ".T..T", ".T..T", "TT.TT", "TT.TT"], Hush = ["T.T.T"];
    public static readonly string[] Heart = [".TT.TT.", "TTTTTTT", "TTTTTTT", ".TTTTT.", "..TTT..", "...T..."];
    public static readonly string[] Zed = ["TTTT", "..T.", ".T..", "TTTT"];
    public static readonly string[] Speaker = ["TTTTTTT", "TTTOTTT", "TTOOOTT", "TTTOTTT", "TOOOOOT", "TOOYOOT", "TOOOOOT", "TTTTTTT"];
    public static readonly string[] Laptop = ["TTTTTTTTTTTT", "T..........T", "T..........T", "T..........T", "TTTTTTTTTTTT", ".....TT.....", "...TTTTTT..."];
    public static readonly string[] Phone = ["TTTTT", "T...T", "T...T", "T...T", "T...T", "T.T.T", "TTTTT"];
    public static readonly string[] Shelf = ["..TTTTTTTTTT..", "..TTTTTTTTTT..", "TTTTTTTTTTTTTT", "TTTTTTTTTTTTTT", "TTTTTTTTTTTTTT", ".T..........T."];
    public static readonly string[] Minivan = [".wwwwwwwwwww..", ".rbbrbbrbbrbb.", "rrrrrrrrrrrrrr", "rrrrrrrrrrrrry", ".kkk....kkk...", ".kmk....kmk..."];

    public static readonly string[] WordSmall = ["001 00000 1000 00000", "000 00000 1000 00000", "001 10001 1001 01110", "001 10001 1010 10001", "001 10001 1100 11111", "001 10001 1010 10000", "001 01111 1001 01111", "110 00000 0000 00000"];
    public static readonly string[] WordCaps = ["0011 1001 1001 1111", "0001 1001 1010 1000", "0001 1001 1100 1110", "1001 1001 1010 1000", "0110 0110 1001 1111"];

    // The civet keeps the coffee cart in the night drive. It is not in the band. A is its apron, Tail and Cup are what only one side has.
    public static readonly string[] Civet = [.. new[] { ".SS...", ".SSBLL", ".BBBLL", ".BSSBL", ".SKSBL", ".SKSBB", ".LLSSR", "..LLLL", "..BAAA", ".BBAAA", ".BBAAA", "..BAAA", "...S.." }.Select(Whole)];
    public static readonly string[] Tail = [".SS...", "SS....", "LL....", "SS....", "LLL...", ".SSSSS"], Cup = ["PPP..", "TTTTT", "TTT.T", "TTTT."];
    public static int CivetPaint(char letter) => letter switch { 'B' => 0xcdbba6, 'S' => 0x6b5146, 'L' => 0xfaf1e2, 'R' => 0xe58a7a, 'K' => 0x15110e, 'A' => 0x2f7f78, 'T' => 0xf1e4cb, _ => 0x6a3b22 };

    // The crew as constellations, for the immersive drive: the stars from the first to the last, the eyes, and what comes at the very end.
    public static readonly (int Width, int[] Stars, int[] Eyes, int[] More)[] Signs =
    [
        (30, [0, 8, 4, 5, 5, 1, 8, 3, 10, 0, 12, 4, 13, 9, 20, 11, 25, 3, 29, 5, 27, 14, 21, 18, 13, 18, 7, 14, 4, 9, 0, 8], [7, 6], [15, 18, 15, 21, 13, 21]),
        (30, [8, 2, 15, 1, 22, 2, 26, 4, 29, 10, 28, 17, 24, 14, 22, 9, 21, 16, 17, 20, 13, 20, 9, 16, 8, 9, 6, 14, 2, 17, 1, 10, 4, 4, 8, 2], [11, 9, 19, 9], [13, 13, 17, 13, 15, 15, 13, 13]),
        (26, [1, 8, 3, 0, 9, 5, 17, 5, 23, 0, 25, 8, 24, 15, 18, 21, 8, 21, 2, 15, 1, 8], [8, 11, 18, 11], [11, 16, 13, 17, 15, 16]),
        (32, [0, 10, 1, 5, 6, 2, 8, 0, 11, 1, 12, 4, 20, 2, 28, 4, 31, 9, 31, 16, 29, 21, 25, 21, 24, 16, 14, 16, 13, 21, 9, 21, 8, 15, 3, 14, 0, 10], [6, 6], [1, 11, 4, 11]),
        (32, [1, 12, 4, 7, 5, 2, 9, 1, 12, 5, 20, 5, 23, 1, 27, 2, 28, 7, 31, 12, 29, 18, 22, 21, 10, 21, 3, 18, 1, 12], [8, 5, 24, 5], [7, 13, 16, 15, 25, 13]),
        (32, [0, 20, 3, 15, 4, 8, 8, 3, 14, 1, 24, 2, 30, 6, 32, 12, 31, 21, 26, 21, 25, 15, 17, 15, 16, 21, 11, 21, 10, 14, 7, 12, 5, 19, 0, 20], [8, 7], [13, 3, 17, 9, 12, 11]),
    ];

    static string Whole(string half) => half + new string([.. half.Reverse()]);

    static string WithCoffee(char[] row, string cup)
    {
        for (var x = 0; x < cup.Length; x++) if (cup[x] != '.' && row[8 + x] == '.') row[8 + x] = cup[x];
        return new string(row);
    }

    static int[] Paint(int body, int second, int light, int cup = 0xf5ead6)
    {
        var colors = new int[128];
        foreach (var (letter, color) in new[] { ('K', 0x15110e), ('T', 0xf5ead6), ('C', cup), ('M', 0x9a8d7b), ('R', 0xec6f55), ('Y', 0xe8b04b), ('G', 0x7b9c4c), ('H', 0xb9b4a8), ('D', 0x6a5b4e), ('W', 0xb5713d),
            ('N', 0x8a5730), ('P', 0x5a3018), ('O', 0xc98a2e), ('U', 0x5f9fc8), ('V', 0x3f6f95), ('B', body), ('S', second), ('L', light) }) colors[letter] = color;
        return colors;
    }
}

// What stands along the road in the night drive.
public record Thing(string[] Art, params (char Letter, int Color)[] Colors)
{
    public int Paint(char letter) { foreach (var (l, color) in Colors) if (l == letter) return color; return -1; }

    static readonly Thing Palm = new(["..gg..ggg..", ".ggggGgggg.", "gg.gGtGg.gg", "g..gGt.gg.g", ".....t..g..", ".....t.....", "....t......", "....t......", "....t......", "....t......", "....t......", "....t......", "....t......", "...tt......", "...tt......", "...tt......", "...tt......"], ('g', 0x2a7a68), ('G', 0x1c5a52), ('t', 0x5a4a4e));
    static readonly Thing Pine = new(["....g....", "...gG....", "..gggG...", "...gG....", "..gggG...", ".ggggGG..", "..gggG...", ".ggggGG..", "gggggGGG.", "....t....", "....t...."], ('g', 0x2b7362), ('G', 0x1b5049), ('t', 0x4a3c44));
    static readonly Thing Hay = new(["...hh...", "..hhhH..", ".hhhhHH.", "hhhhhHHH", "hhhhhHHH"], ('h', 0xa98a45), ('H', 0x7d6638));
    // The white and red kilometre stones along Vietnamese roads.
    static readonly Thing Stone = new([".rr.", "rrrr", "wwww", "wkkw", "wwww"], ('r', 0xd9564b), ('w', 0xcfcbd8), ('k', 0x4a4f7a));
    static readonly Thing Hut = new(["...rrrrr...", "..rrrrrrr..", ".rrrrrrrrr.", "..wwwwwww..", "..wyywddw..", "..wyywddw..", "..wwwwddw.."], ('r', 0x7a3f4a), ('w', 0x3e4678), ('y', 0xffd166), ('d', 0x262c56));
    static readonly Thing Lamp = new(["lll...", ".yp...", "..p...", "..p...", "..p...", "..p...", "..p...", "..p...", "..p...", "..p...", "..p...", "..p..."], ('l', 0x6f76ad), ('y', 0xffe9a8), ('p', 0x4c5488));
    static readonly Thing Buffalo = new(["h..h......", ".hh.......", "bbbbbbbbb.", "bkbbbbbbbb", "bbbbbbbbbb", "..bb..bb.b", "..b...b..."], ('h', 0xcfcbd8), ('b', 0x6f6a86), ('k', 0x15110e));
    static readonly Thing Bush = new(["..gg.g.", ".gggGgg", "ggGgggG"], ('g', 0x2a6a5c), ('G', 0x1b4c47));

    // The sea, the hills, the paddies, the town.
    public static readonly Thing[][] Along = [[Palm, Stone, Palm, Bush, Palm], [Pine, Pine, Hut, Pine, Stone], [Buffalo, Hay, Stone, Hut], [Lamp, Bush, Lamp, Stone, Lamp]];
}
