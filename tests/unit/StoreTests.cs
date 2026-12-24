namespace Juke.Tests;

public class StoreTests
{
    static readonly string TokenFile = Path.Combine(Store.Folder, "signin.bin"), SettingsFile = Path.Combine(Store.Folder, "settings.json");

    [Fact]
    public void The_sign_in_comes_back_and_nobody_else_can_read_it()
    {
        Store.SaveToken("a secret token");

        Assert.Equal("a secret token", Store.LoadToken());
        if (OperatingSystem.IsWindows()) Assert.DoesNotContain("secret", File.ReadAllText(TokenFile));
        else Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite, File.GetUnixFileMode(TokenFile));
    }

    [Fact]
    public void A_forgotten_sign_in_is_gone()
    {
        Store.SaveToken("a secret token");
        Store.ForgetToken();

        Assert.False(File.Exists(TokenFile));
        Assert.Null(Store.LoadToken());
    }

    [Fact]
    public void A_damaged_sign_in_counts_as_signed_out()
    {
        // On a Mac the file is the token itself, there Spotify notices.
        if (!OperatingSystem.IsWindows()) return;
        Store.SaveToken("a secret token");
        File.WriteAllBytes(TokenFile, [1, 2, 3]);

        Assert.Null(Store.LoadToken());
    }

    [Theory]
    [InlineData("")]
    [InlineData("{ \"Look\": \"sta")]
    [InlineData("null")]
    public void Damaged_settings_start_fresh(string content)
    {
        Directory.CreateDirectory(Store.Folder);
        File.WriteAllText(SettingsFile, content);

        Assert.Equal(40, Store.Load().Volume);
    }

    [Fact]
    public void Settings_come_back_with_the_last_song()
    {
        var song = new Track("spotify:track:1", "No Merge on Friday", "The Reviewers", "Release Notes", "spotify:album:1", 200_000, "");
        Store.Save(new Settings { ClientId = "abc", LastTrack = song, LastPosition = 61_000 });

        var settings = Store.Load();

        Assert.Equal(("abc", song, 61_000), (settings.ClientId, settings.LastTrack, settings.LastPosition));
    }

    [Fact]
    public void Settings_from_before_never_said_how_old_juke_is()
    {
        Directory.CreateDirectory(Store.Folder);
        File.WriteAllText(SettingsFile, "{ \"Look\": \"sunrise\" }");

        Assert.Equal(default, Store.Load().AgeSaid);
    }

    [Fact]
    public void Juke_knows_its_version_and_the_day_it_was_built()
    {
        Assert.Matches(@"^\d+\.\d+\.\d+$", Store.Version);
        Assert.InRange(Store.Age, 0, 30);
    }
}
