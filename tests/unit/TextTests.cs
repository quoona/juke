namespace Juke.Tests;

// Names of songs and playlists are written by strangers, and end up in a terminal that obeys control characters.
public class TextTests
{
    // The large letters of the immersive drive. A name with one letter that is not there is written small instead.
    [Theory]
    [InlineData("No Merge on Friday (Live) #2, 50 + 1", true)]
    [InlineData("\u1ea4 \u1eb0 \u1ed4 \u1eec \u1ef8 \u0110 \u1ea5 \u1eb1 \u1ed5 \u1eef \u1ef5 \u0111 \u1ed9 \u1ec9 \u1ecb", true)] // Vietnamese.
    [InlineData("D\u00e9j\u00e0 vu, Mot\u00f6rhead, ma\u00f1ana", true)]
    [InlineData("Cafe\u0301 \u2019til \u201csix\u201d", true)]
    [InlineData("\u96e8\u306e\u591c", false)]
    [InlineData("Night \u2b50", false)]
    [InlineData("", false)]
    public void Large_letters_are_all_there_or_not_used(string name, bool large) => Assert.Equal(large, Letters.Of(name) != null);

    [Fact]
    public void Marks_stay_on_their_letter()
    {
        foreach (var letter in "\u1ea4\u1eb0\u1ed4\u1eec\u1ef8\u0110\u1ea5\u1eb1\u1ed5\u1eef\u1ef5\u0111\u1ed9\u1ec9\u1ecb\u00f6\u00f1")
        {
            var (width, on) = Letters.Of(letter.ToString())!.Value;
            Assert.All(on, dot => { Assert.InRange(dot.X, -1, width); Assert.InRange(dot.Y, -3, 8); });
            Assert.Equal(on.Count, on.Distinct().Count());
        }
    }

    [Theory]
    [InlineData("Night\u001b]0;gotcha\a Drive", "Night]0;gotcha Drive")]
    [InlineData("Night\u009b2J Drive\r\n", "Night2J Drive")]
    [InlineData("Cafe\u0301", "Caf\u00e9")]
    public void Names_cannot_steer_the_terminal(string name, string shown) => Assert.Equal(shown, name.Tidy());

    [Theory]
    [InlineData("juke", 4)]
    [InlineData("\u65e5\u672c", 4)] // Japanese, two cells each.
    [InlineData("\ud55c\uae00", 4)] // Korean.
    [InlineData("\u0e17\u0e35\u0e48", 1)] // Thai, both marks sit on the letter.
    [InlineData("\ud83c\udfb5", 2)] // A musical note.
    [InlineData("\u001b\u007f\u009b\u00ad", 0)]
    public void Text_takes_as_many_cells_as_the_terminal_gives_it(string text, int cells) => Assert.Equal(cells, Screen.Width(text));
}
