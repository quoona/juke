namespace Juke.Tests;

// Names of songs and playlists are written by strangers, and end up in a terminal that obeys control characters.
public class TextTests
{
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
