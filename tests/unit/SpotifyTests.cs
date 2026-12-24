using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;

namespace Juke.Tests;

public class SpotifyTests
{
    static Track? Parse(string json) => Spotify.ParseTrack(JsonDocument.Parse(json).RootElement);

    [Theory]
    [InlineData("http://127.0.0.1:5000/", true)]
    [InlineData("http://localhost:5000/", true)]
    [InlineData("https://example.com/", false)]
    [InlineData("http://127.0.0.1.example.com/", false)]
    [InlineData("http://127.0.0.1@example.com/", false)]
    public void Another_server_has_to_be_on_this_computer(string address, bool taken)
    {
        Environment.SetEnvironmentVariable("JUKE_TEST_ADDRESS", address);

        Assert.Equal(taken ? address : null, Spotify.Local("JUKE_TEST_ADDRESS"));
    }

    [Theory]
    [InlineData("http://example.com/cover.jpg")]
    [InlineData("file:///C:/Windows/win.ini")]
    [InlineData("ftp://example.com/cover.jpg")]
    public async Task Covers_come_over_https_only(string address) =>
        await Assert.ThrowsAsync<InvalidDataException>(() => new Spotify().Download(address));

    [Fact]
    public async Task A_cover_that_never_ends_is_given_up()
    {
        using var server = new TcpListener(IPAddress.Loopback, 0);
        server.Start();
        var serving = Task.Run(async () =>
        {
            using var visitor = await server.AcceptTcpClientAsync();
            var stream = visitor.GetStream();
            await stream.ReadAsync(new byte[4096]);
            await stream.WriteAsync(Encoding.ASCII.GetBytes("HTTP/1.1 200 OK\r\nConnection: close\r\n\r\n"));
            // Four times what is allowed.
            try { for (var i = 0; i < 64; i++) await stream.WriteAsync(new byte[1 << 20]); } catch (IOException) { }
        });

        await Assert.ThrowsAsync<HttpRequestException>(() => new Spotify().Download($"http://127.0.0.1:{((IPEndPoint)server.LocalEndpoint).Port}/"));
        await serving;
    }

    [Fact]
    public void A_song_takes_the_cover_closest_to_300_pixels()
    {
        var song = Parse("""
            { "uri": "spotify:track:1", "name": "No Merge on Friday", "duration_ms": 200000, "artists": [{ "name": "The Reviewers" }, { "name": "CI" }],
              "album": { "uri": "spotify:album:1", "name": "Release Notes", "images": [{ "url": "big", "width": 640 }, { "url": "right", "width": 300 }, { "url": "small", "width": 64 }] } }
            """);

        Assert.Equal(new Track("spotify:track:1", "No Merge on Friday", "The Reviewers, CI", "Release Notes", "spotify:album:1", 200_000, "right"), song);
    }

    [Fact]
    public void An_episode_takes_its_show_as_artist_and_album()
    {
        var episode = Parse("""
            { "uri": "spotify:episode:1", "name": "Rollback", "duration_ms": 1000, "images": [{ "url": "own", "width": null }],
              "show": { "uri": "spotify:show:1", "name": "Standup", "images": [{ "url": "show", "width": 300 }] } }
            """);

        Assert.Equal(new Track("spotify:episode:1", "Rollback", "Standup", "Standup", "spotify:show:1", 1000, "own"), episode);
    }

    [Theory]
    [InlineData("null")]
    [InlineData("{}")]
    [InlineData("""{ "uri": null, "name": "Gone" }""")]
    public void What_is_not_a_song_is_left_out(string json) => Assert.Null(Parse(json));

    [Fact]
    public void A_song_with_nothing_but_an_address_still_works()
    {
        var song = Parse("""{ "uri": "spotify:local:1", "album": null, "artists": null }""");

        Assert.Equal(new Track("spotify:local:1", "", "", "", "", 0, ""), song);
    }
}
