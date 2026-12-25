namespace Juke;

public record Track(string Uri, string Title, string Artist, string Album, string AlbumUri, int Ms, string CoverUrl)
{
    public string Id => Uri[(Uri.LastIndexOf(':') + 1)..];
    // Every album gets one of the four roads of the night drive, always the same one.
    public int Place { get; } = Math.Abs(Hash(AlbumUri + Album)) % 4;
    // The sleeve juke draws for it where the terminal takes no pictures: one of the crew on one of four grounds.
    public int Sleeve { get; } = Hash(AlbumUri + Album) / 31 % 24;
    public int Tone { get; } = Tones[Math.Abs(Hash(AlbumUri + Album) / 7) % Tones.Length];

    static readonly int[] Tones = [0x6fae6a, 0xe8953f, 0x7f9fc0, 0xc98a5a, 0xd9574a, 0x9a86c4, 0xd95f9b];
    public static readonly Track None = new("", "Nothing playing yet", "Pick one, or press Space", "", "", 1, "");
    static int Hash(string text) => text.Aggregate(17, (sum, c) => unchecked(sum * 31 + c)) & 0x7fffffff;
}

public record Playlist(string Uri, string Id, string Name, int Count, bool BySpotify);
// Added: by Spotify itself, after the end of the album or playlist.
public record Queued(Track Track, bool ByHand, bool Added = false);
public record Device(string Id, string Name, string Kind, bool Active);

// Tracks that arrive page by page.
public class Shelf
{
    public readonly List<Track> Tracks = [];
    public int Total = -1;
    public bool Loading, Closed;
    public bool More => !Closed && (Total < 0 || Fetched < Total);
    public int Fetched;
}

// What is playing, from Soloist when the music is here, from the Web API when it is on another device.
public class Music
{
    public Track Track = Track.None;
    public bool Playing, Waiting, Shuffle; // Waiting: on, but the sound is not there yet.
    public int Volume = 40;
    public string Repeat = "off"; // or context, or track
    public string ContextUri = "", ContextName = "";
    public List<Queued> Queue = [];
    public Track? Before;
    int anchor;
    long anchorAt;

    public int Position
    {
        get
        {
            var at = Playing && !Waiting ? anchor + Environment.TickCount64 - anchorAt : anchor;
            return (int)Math.Clamp(at, 0, Track.Ms);
        }
        set => (anchor, anchorAt) = (value, Environment.TickCount64);
    }

    public double Share => Position / Math.Max(1.0, Track.Ms);
    public void Play(bool on, bool waiting = false) => (Position, Playing, Waiting) = (Position, on, waiting);
}
