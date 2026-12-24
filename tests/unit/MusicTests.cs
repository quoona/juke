namespace Juke.Tests;

public class MusicTests
{
    static Music Song(int position) => new() { Track = Track.None with { Ms = 200_000 }, Position = position };

    [Theory]
    [InlineData(-5_000, 0)]
    [InlineData(61_000, 61_000)]
    [InlineData(999_000, 200_000)]
    public void The_position_stays_inside_the_song(int told, int shown) => Assert.Equal(shown, Song(told).Position);

    [Fact]
    public void The_clock_runs_only_while_there_is_sound()
    {
        var (playing, waiting) = (Song(0), Song(0));
        playing.Play(true);
        waiting.Play(true, waiting: true);

        Thread.Sleep(120);

        Assert.InRange(playing.Position, 90, 5_000);
        Assert.Equal(0, waiting.Position);
    }

    [Theory]
    [InlineData(-1, 0, false, true)] // Nothing asked yet.
    [InlineData(250, 100, false, true)]
    [InlineData(250, 250, false, false)]
    [InlineData(250, 100, true, false)]
    public void A_list_knows_when_there_is_more(int total, int fetched, bool closed, bool more) => Assert.Equal(more, new Shelf { Total = total, Fetched = fetched, Closed = closed }.More);

    [Fact]
    public void A_broken_cover_is_a_problem_that_juke_expects() => Assert.Throws<InvalidDataException>(() => Cover.Encode([1, 2, 3], 10, 0));
}
