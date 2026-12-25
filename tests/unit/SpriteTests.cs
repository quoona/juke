namespace Juke.Tests;

public class SpriteTests
{
    // One pixel more or less in a single picture, and the animal jumps sideways while it plays.
    [Fact]
    public void Every_picture_of_an_animal_has_the_same_size()
    {
        for (var who = 0; who < Sprites.Band.Length; who++)
        {
            string[][] all = [.. Sprites.Band[who], .. Sprites.Between[who]];
            Assert.Equal(4, all.Length);
            Assert.All(all, rows => Assert.Equal(all[0].Length, rows.Length));
            Assert.All(all.SelectMany(rows => rows), row => Assert.Equal(all[0][0].Length, row.Length));
            Assert.All(all.SelectMany(rows => rows).SelectMany(row => row).Where(ch => ch != '.'), ch => Assert.NotEqual(0, Sprites.Colors[who][ch]));
        }
        Assert.All(Sprites.Ears, row => Assert.Equal(Sprites.Band[Sprites.Vang][0][0].Length, row.Length));
    }
}
