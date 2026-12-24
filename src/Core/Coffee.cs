namespace Juke;

// The coffee break, for those who work in rounds: so many minutes of music, the song to its end, then a pause that ends by itself.
// It counts only while music plays on this computer. A pause by hand stops the clock, and pressing play in the break starts a new round.
public partial class App
{
    // The checks have shorter minutes.
    static readonly double Minute = Store.Pretend && int.TryParse(Environment.GetEnvironmentVariable("JUKE_MINUTE"), out var ms) ? ms : 60_000;

    double worked, restAt = Never; // How much of this round is over, and since when they have coffee.
    DateTime seen;
    bool Resting => restAt != Never;
    bool CoffeeDue => settings.Coffee > 0 && !Resting && worked >= settings.Coffee * Minute;

    // No seconds: nobody should have to watch it.
    string CoffeeWords
    {
        get
        {
            if (Resting) return $"back in {Left(settings.Coffee / 5 * Minute - (now - restAt))} min";
            if (settings.Coffee == 0 || !music.Playing || !soloist.Here) return "";
            return CoffeeDue ? "coffee after this song" : $"coffee in {Left(settings.Coffee * Minute - worked)} min";
            static int Left(double length) => Math.Max(1, (int)Math.Ceiling(length / Minute));
        }
    }

    void NewRound() => (worked, restAt) = (0, Never);

    void TakeBreak()
    {
        restAt = now;
        SetPlaying(false);
        soloist.Send("pause");
    }

    void KeepRounds()
    {
        var gap = (DateTime.UtcNow - seen).TotalMilliseconds;
        seen = DateTime.UtcNow;
        if (settings.Coffee == 0) return;
        if (!Resting)
        {
            if (Sound) worked += Math.Clamp(gap, 0, 1000);
            // Just before the end: once the player says that the song is over, the next one is heard already.
            if (CoffeeDue && Sound && music.Track.Ms - music.Position < 400) TakeBreak();
        }
        // Somebody pressed play before. And after the computer slept, music out of nowhere would only startle.
        else if (music.Playing && now - restAt > 1000 || gap > 30_000) NewRound();
        else if (now - restAt > settings.Coffee / 5 * Minute)
        {
            NewRound();
            if (elsewhere == null && !soloist.Away) PlayPause();
        }
    }
}
