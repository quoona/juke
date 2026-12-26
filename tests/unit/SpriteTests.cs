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

    // The sky over the van has room for 32 by 22 pixels.
    [Fact]
    public void Every_sign_in_the_sky_is_closed_and_fits()
    {
        Assert.Equal(6, Sprites.Signs.Length);
        Assert.All(Sprites.Signs, sign =>
        {
            Assert.Equal(sign.Stars[..2], sign.Stars[^2..]);
            foreach (var part in new[] { sign.Stars, sign.Eyes, sign.More })
            {
                Assert.Equal(0, part.Length % 2);
                Assert.All(part.Where((_, i) => i % 2 == 0), x => Assert.InRange(x, 0, 32));
                Assert.All(part.Where((_, i) => i % 2 == 1), y => Assert.InRange(y, 0, 21));
            }
        });
    }

    [Fact]
    public void Songs_share_the_six_signs_evenly()
    {
        var signs = Enumerable.Range(0, 6000).GroupBy(i => new Track($"spotify:track:{i * 7919}", "", "", "", "", 1, "").Sign).ToDictionary(g => g.Key, g => g.Count());
        Assert.Equal([0, 1, 2, 3, 4, 5], signs.Keys.Order());
        Assert.All(signs.Values, count => Assert.InRange(count, 800, 1200));
    }
}
