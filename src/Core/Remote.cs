using System.Text.Json;

namespace Juke;

// Everything that goes to Soloist or Spotify, and what comes back. Music on this computer goes through Soloist, on another device through the Web API.
public partial class App
{
    const string Off = "off", Context = "context", One = "track";

    Device? elsewhere; // Another device that has the music, null when it is this one or none.
    string? jukeId;
    bool netDown, asking, wrongKey, firstLook, wantPlay, goOn, looking;
    bool CanAsk => spotify.SignedIn && !netDown && !wrongKey;
    double tryAt, lookAt = double.MaxValue, volumeAt = Never, sendVolumeAt = double.MaxValue, sendSeekAt = double.MaxValue;
    bool? liked;
    string likedFor = "";
    double likedAt;
    CancellationTokenSource? signingIn;

    // After a skip Soloist still reports the songs passed on the way. Those are known already.
    readonly HashSet<string> passing = [];
    double passedAt = Never;
    bool Passing => passing.Count > 0 && now - passedAt < 3000;

    // Runs in the background, then comes back to the drawing thread.
    void Ask<T>(Func<Task<T>> call, Action<T> then, Action<Exception>? failed = null) => _ = Task.Run(async () =>
    {
        try
        {
            var answer = await call();
            Post(() => then(answer));
        }
        catch (Exception problem) { Post(() => { Note(problem); failed?.Invoke(problem); }); }
    });

    // A call to the Web API, whose answer also says that the connection is fine.
    void Call<T>(Func<Task<T>> call, Action<T> then, Action<Exception>? failed = null) => Ask(call, answer =>
    {
        Online();
        then(answer);
    }, failed);

    void Online()
    {
        if (!netDown) return;
        netDown = false;
        Say("Back online");
        if (coverFile == null) coverUrl = "";
    }

    void Tell(Func<Task> call, Action? failed = null) => Call(async () => { await call(); return true; }, _ => LookSoon(), _ => { failed?.Invoke(); LookSoon(); });

    void Note(Exception problem)
    {
        if (problem is not ApiProblem trouble) { if (problem is not (OperationCanceledException or InvalidDataException or HttpRequestException)) Say(problem.Message.Tidy()); return; }
        if (trouble.Kind == Fault.Offline)
        {
            // Without an app there is nobody to ask whether it is back, and the player says for itself what it lacks.
            if (!netDown && !NoApp) (netDown, tryAt) = (true, now + 6000);
            return;
        }
        // A no is an answer too, so the connection is fine.
        Online();
        if (trouble.Kind == Fault.WrongKey) wrongKey = true;
        // The top line says these two already.
        else if (trouble.Kind is not (Fault.SignedOut or Fault.Limit)) Say(trouble.Message);
    }

    // ---- what Soloist says

    void Listen()
    {
        soloist.OnTrack = OnTrack;
        soloist.OnPlaying = on => { if (!Passing || on == music.Playing) SetPlaying(on, soloist.Buffering); };
        soloist.OnBuffering = () => music.Play(true, true);
        soloist.OnPosition = at => { if (!Passing) music.Position = at; };
        soloist.OnVolume = volume => { if (elsewhere == null) SetHeardVolume(volume); };
        soloist.OnOptions = SetOptions;
        soloist.OnContext = (uri, name) => { if (!Passing) SetContext(uri, name); };
        soloist.OnQueue = (queue, previous) => { if (!Passing) (music.Queue, music.Before) = (queue, previous); };
        soloist.OnError = words => Say(words.Tidy());
        soloist.OnActive = active =>
        {
            if (active)
            {
                elsewhere = null;
                if (goOn) { SetPlaying(true, true); soloist.Send("play"); }
                goOn = false;
                return;
            }
            // The music left for another device, or the player is gone. Carried over from here it just goes on.
            if (carry == null) SetPlaying(false);
            LookSoon();
        };
        // Without an app this is the only one who knows what Space would go on with.
        soloist.OnResting = (track, position, uri, name) =>
        {
            if (!NoApp || music.Playing) return;
            (music.Track, music.Position) = (track, Math.Max(0, position));
            SetContext(uri, name);
        };
        soloist.OnReady = () =>
        {
            if (!wantPlay) return;
            wantPlay = false;
            if (!music.Playing) PlayPause();
        };
    }

    void OnTrack(Track track, int position)
    {
        var same = track.Uri == music.Track.Uri || track.Title == music.Track.Title && track.Artist == music.Track.Artist;
        if (!same && Passing && passing.Contains(track.Uri)) return;
        if (same) { passing.Clear(); (music.Track, music.Position) = (track.CoverUrl == "" ? track with { CoverUrl = music.Track.CoverUrl } : track, Math.Max(0, position)); Remember(); return; }
        passing.Clear();
        // The last song was over a little sooner than juke thought: this one waits until after the break.
        var over = CoffeeDue && Sound && music.Track.Ms - music.Position < 2000;
        // The first song after the start was there already, it does not get the act.
        if (scene == Scene.Main && music.Track != Track.None && firstLook) StartAct(track, goingBack && now - backAt < 3000); else music.Track = track;
        goingBack = false;
        music.Position = Math.Max(0, position);
        if (over) { TakeBreak(); SeekTo(0); }
        Remember();
    }

    void SetPlaying(bool on, bool waiting = false)
    {
        if (on != music.Playing) { if (on) { if (Asleep) WakeUp(); changed = now; } else stopped = now; }
        music.Play(on, on && waiting);
    }

    // First a start, then each to a new place.
    void WakeUp() { (woke, home) = (now, NewHome(home)); Reseat(now + 700); }

    void SetHeardVolume(int volume) { if (now - volumeAt > 1000) music.Volume = volume; }

    void SetOptions(bool shuffle, string repeat)
    {
        if (now - optionsAt < 1000) return;
        if (shuffle != music.Shuffle) { music.Shuffle = shuffle; Reseat(now); }
        music.Repeat = repeat is Context or One ? repeat : Off;
    }

    double optionsAt = Never, backAt = Never;
    bool goingBack;

    void SetContext(string uri, string name)
    {
        if (uri == "" && music.ContextUri == "" && name == "") return; // Songs sent as a plain list, the name given here still stands.
        (music.ContextUri, music.ContextName) = (uri, name != "" ? name.Tidy() : NameOf(uri));
    }

    string NameOf(string uri) => uri.EndsWith(":collection") ? "Liked songs" : uri == music.ContextUri && music.ContextName != "" ? music.ContextName : playlists.Find(p => p.Uri == uri)?.Name ?? "";

    // ---- what happens by itself

    void FirstLoad()
    {
        firstLook = NoApp;
        if (NoApp) return;
        MorePlaylists();
        Look();
    }

    void Keep()
    {
        PlayFirst();
        if (now > loudAt) NewPlayer();
        KeepRounds();
        if (netDown && !asking && now > tryAt) Probe();
        // Another device has no line to here, so juke asks. Rarely: Spotify counts every question.
        if (!soloist.Here && CanAsk && now > lookAt) Look();
        if (elsewhere != null && music.Playing && music.Position >= music.Track.Ms && lookAt > now + 1500) lookAt = now + 1500;
        // Songs that never came: ask what is really playing.
        if (passing.Count > 0 && !Passing) { passing.Clear(); if (!soloist.Send("get_state")) LookSoon(); }
        // Buffering for long is mostly the connection.
        if (!soloist.Here || !music.Playing || !music.Waiting) waitingSince = Never;
        else if (waitingSince == Never) waitingSince = now;
        else if (!NoApp && !netDown && !asking && now - waitingSince > 5000) { waitingSince = now; Probe(); }

        if (likedFor != music.Track.Uri) (likedFor, liked, likedAt) = (music.Track.Uri, null, now + 700);
        if (liked == null && now > likedAt && CanAsk && likedFor != "")
        {
            var uri = likedFor;
            likedAt = double.MaxValue;
            Call(() => spotify.IsLiked(uri), yes => { if (likedFor == uri && liked == null) liked = yes; });
        }
        if (now > sendVolumeAt)
        {
            sendVolumeAt = double.MaxValue;
            Tell(() => spotify.Tell(HttpMethod.Put, $"volume?volume_percent={music.Volume}"));
        }
        if (now > sendSeekAt)
        {
            sendSeekAt = double.MaxValue;
            var at = seekTo;
            Tell(() => spotify.Tell(HttpMethod.Put, $"seek?position_ms={at}"));
        }
        if (now > searchAt) Search();
        if (!CanAsk || now < listAt || spotify.BlockedUntil != null) return;
        if (playlistTotal < 0 && scene == Scene.Main) MorePlaylists();
        // The next page, before the end is reached.
        if (tab == 1 && opened == null && row > playlists.Count - 15 && playlists.Count < playlistTotal) MorePlaylists();
        else if (tab == 1 && opened != null && row > shelf.Tracks.Count - 20) More(shelf, opened);
        else if (tab == 2 && row > likes.Tracks.Count - 20) More(likes, null);
    }

    // After a list did not come, the next try waits until then.
    double listAt = Never;

    double waitingSince = Never;
    int seekTo;

    void LookSoon() { if (!soloist.Here) lookAt = Math.Min(lookAt, now + 900); }

    void Probe() { (asking, tryAt) = (true, now + 6000); Look(); }

    // Who has the music, if it is not this computer?
    void Look()
    {
        if (looking) return;
        looking = true;
        lookAt = double.MaxValue;
        Call(spotify.State, state =>
        {
            (looking, asking) = (false, false);
            lookAt = now + (Asleep ? 60_000 : 18_000);
            Take(state);
            firstLook = true;
        }, _ => { (looking, asking, firstLook) = (false, false, true); lookAt = tryAt = now + 6000; });
    }

    void Take(JsonElement state)
    {
        // What it says about the place in the song is old news while a seek is on its way.
        if (soloist.Here || sendSeekAt < double.MaxValue) return;
        var device = state.Get("device");
        if (device.Text("name") is "" or Soloist.DeviceName)
        {
            // Nobody has it. What was playing last stays, as paused.
            elsewhere = null;
            if (music.Playing && !Passing) SetPlaying(false);
            return;
        }
        elsewhere = new Device(device.Text("id"), device.Text("name").Tidy(), device.Text("type"), true);
        var track = Spotify.ParseTrack(state.Get("item"));
        var known = music.Track.Uri;
        if (track != null) OnTrack(track, state.Number("progress_ms", 0));
        SetPlaying(state.Flag("is_playing"));
        SetHeardVolume(device.Number("volume_percent", music.Volume));
        SetOptions(state.Flag("shuffle_state"), state.Text("repeat_state"));
        var context = state.Get("context").Text("uri");
        SetContext(context, context.StartsWith("spotify:album:") ? music.Track.Album : "");
        if (music.Queue.Count == 0 || music.Track.Uri != known) Call(spotify.Queue, queue => { if (elsewhere != null) music.Queue = queue; });
    }

    // ---- lists

    void MorePlaylists()
    {
        if (playlistsLoading) return;
        playlistsLoading = true;
        Call(() => spotify.Playlists(playlistFetched), page =>
        {
            playlistsLoading = false;
            playlists.AddRange(page.Lists);
            playlistFetched += 50;
            playlistTotal = page.Lists.Count == 0 ? playlists.Count : page.Total;
        }, _ => (playlistsLoading, listAt) = (false, now + 6000));
    }

    int playlistFetched;

    void OpenList(Playlist list)
    {
        (opened, openedRow, row, shelf) = (list, row, 0, new Shelf { Closed = list.BySpotify });
        More(shelf, list);
    }

    void More(Shelf into, Playlist? list)
    {
        if (into.Loading || !into.More || !spotify.SignedIn) return;
        into.Loading = true;
        Call(() => list == null ? spotify.Liked(into.Fetched) : spotify.PlaylistTracks(list.Id, into.Fetched), page =>
        {
            into.Loading = false;
            into.Tracks.AddRange(page.Tracks);
            into.Fetched += page.Count;
            into.Total = page.Count == 0 ? into.Fetched : page.Total;
        }, problem =>
        {
            (into.Loading, listAt) = (false, now + 6000);
            // Lists made by Spotify, and some of other people, can be played but not read.
            if (list != null && into.Fetched == 0 && problem is ApiProblem { Kind: Fault.NotFound or Fault.Other }) (into.Closed, noticeAt) = (true, Never);
        });
    }

    void Search()
    {
        var words = query.Trim();
        searchAt = double.MaxValue;
        if (words == "" || words == found && results != null) return;
        Call(() => spotify.Search(words), tracks =>
        {
            if (query.Trim() != words) return;
            (results, found) = (tracks, words);
            if (!eager) return;
            eager = false;
            if (tab == 3 && RowCount > 0) RowAt(0).Go();
        }, _ => { if (query.Trim() == words) (results, found, eager) = ([], "", false); });
    }

    void FindDevices() => Call(spotify.Devices, Take);

    void Take(List<Device> all)
    {
        if (carry != null) return;
        jukeId = all.Find(d => d.Name == Soloist.DeviceName)?.Id;
        devices = [new Device(jukeId ?? "", Soloist.DeviceName, "Computer", false), .. all.Where(d => d.Name != Soloist.DeviceName)];
    }

    // ---- playing

    bool Lost()
    {
        // The player here does what it is told without the Web API.
        if (soloist.Here || !Offline) return false;
        Say(PlayerDown ? "The player is not running" : "No connection");
        return true;
    }

    // Skipping fast: the old record is already gone, so only the last song gets the full act.
    void StartAct(Track next, bool back)
    {
        var busy = now - swapAt < 1000 && !rewind;
        if (!busy) (wasOut, oldAt) = (music.Playing, shown);
        (swapAt, wentBack, rewind) = (busy ? now - 450 : now, back, false);
        if (!back) shown = 0;
        (before, music.Track, arrived, changed) = (music.Track, next, now, now);
        music.Position = 0;
        if (tab == 0) row = 0;
    }

    // Shown right away, confirmed by the player a moment later.
    void Expect(Track next, bool back)
    {
        passing.Add(music.Track.Uri);
        passing.Remove(next.Uri);
        passedAt = now;
        StartAct(next, back);
        music.Play(true, true);
    }

    void PlayPause()
    {
        if (PlayerDown) { Lost(); return; }
        if (soloist.Here)
        {
            SetPlaying(!music.Playing);
            soloist.Send(music.Playing ? "play" : "pause");
        }
        else if (elsewhere is { } device)
        {
            SetPlaying(!music.Playing);
            var on = music.Playing;
            Tell(() => on ? spotify.Play(device.Id, null, null, null) : spotify.Tell(HttpMethod.Put, "pause"));
        }
        else if (soloist.Health is Health.Starting or Health.Silent) { wantPlay = true; Say("The player is starting"); }
        else PickUp();
    }

    // Nobody has the music: go on here with the song from last time.
    void PickUp()
    {
        var (track, context, at) = (music.Track, music.ContextUri, music.Position);
        // The player remembers the song, its list and the second by itself.
        if (NoApp) { if (!(goOn = soloist.Send("activate"))) Say("The player is not running"); return; }
        if (track == Track.None) { if (!soloist.Send("activate") || !soloist.Send("play")) Say("Pick a song first"); return; }
        SetPlaying(true, true);
        passing.Add(track.Uri);
        passedAt = now;
        PlayAt(track, context, null, at);
    }

    void PlaySong(Track track, string context, string name, IEnumerable<Track>? rest = null)
    {
        if (Lost()) return;
        Expect(track, false);
        (music.ContextUri, music.ContextName) = (context, name);
        PlayAt(track, context, rest?.Select(t => t.Uri).ToArray(), 0);
        ForgetQueue();
    }

    // Another device does not say that its queue changed. Empty, it is asked for again.
    void ForgetQueue() { if (elsewhere != null) music.Queue = []; }

    void PlayAt(Track track, string context, string[]? uris, int position)
    {
        var target = elsewhere?.Id;
        if ((netDown || NoApp) && target == null && soloist.Send("play", ("uri", track.Uri))) return;
        // Only an album or a playlist can be started at one of its songs.
        var whole = context.StartsWith("spotify:album:") || context.StartsWith("spotify:playlist:");
        Tell(async () =>
        {
            try
            {
                var device = target ?? await JukeId();
                try { await Start(device, whole); }
                // The song is not in there, such as one that Spotify added after the end.
                catch (ApiProblem problem) when (whole && problem.Kind is Fault.NotFound or Fault.Other) { await Start(device, false); }
            }
            catch (ApiProblem) when (target == null)
            {
                jukeId = null;
                // Without the Web API there is still this one song.
                if (!soloist.Send("play", ("uri", track.Uri))) throw;
            }
        });
        Task Start(string device, bool inside) => inside ? spotify.Play(device, context, track.Uri, null, position) : spotify.Play(device, null, null, uris ?? [track.Uri], position);
    }

    void PlayList(Playlist list)
    {
        if (Lost()) return;
        var target = elsewhere?.Id;
        (music.ContextUri, music.ContextName) = (list.Uri, list.Name);
        Say("Starting " + list.Name);
        if (target == null && soloist.Send("activate") && soloist.Send("play", ("uri", list.Uri))) return;
        ForgetQueue();
        Tell(async () => await spotify.Play(target ?? await JukeId(), list.Uri, null, null));
    }

    async Task<string> JukeId()
    {
        for (var attempt = 0; attempt < 3; attempt++)
        {
            if (jukeId is { Length: > 0 } known) return known;
            var id = (await spotify.Devices()).Find(d => d.Name == Soloist.DeviceName)?.Id;
            if (id != null) { Post(() => jukeId = id); return id; }
            soloist.Send("activate");
            await Task.Delay(700);
        }
        throw new ApiProblem(Fault.NotFound, "Spotify does not see juke yet, try again");
    }

    void PlayQueued(int i)
    {
        if (Lost()) return;
        var next = music.Queue[i];
        if ((next.ByHand || next.Added || NoApp) && soloist.Here)
        {
            for (var k = 0; k <= i; k++) soloist.Send("skip_next");
            for (var k = 0; k < i; k++) passing.Add(music.Queue[k].Track.Uri);
            Expect(next.Track, false);
            music.Queue.RemoveRange(0, i + 1);
        }
        else PlaySong(next.Track, music.ContextUri, music.ContextName, music.Queue.Skip(i).Select(q => q.Track).ToList());
    }

    void Next()
    {
        if (Lost()) return;
        if (!soloist.Here && elsewhere == null) { Say("Nothing is playing"); return; }
        if (music.Queue.Count > 0)
        {
            Expect(music.Queue[0].Track, false);
            music.Queue.RemoveAt(0);
        }
        if (soloist.Here) soloist.Send("skip_next"); else Tell(() => spotify.Tell(HttpMethod.Post, "next"));
    }

    void Back()
    {
        if (Lost()) return;
        if (!soloist.Here && elsewhere == null) { Say("Nothing is playing"); return; }
        if (music.Position > 3000)
        {
            (wasOut, before, swapAt, wentBack, rewind) = (!Still, music.Track, now, true, true);
            SeekTo(0);
            return;
        }
        (goingBack, backAt) = (true, now);
        if (music.Before is { } previous) { Expect(previous, true); music.Before = null; }
        if (soloist.Here) soloist.Send("skip_prev"); else Tell(() => spotify.Tell(HttpMethod.Post, "previous"));
    }

    void SeekBy(int ms) => SeekTo(Math.Clamp(music.Position + ms, 0, Math.Max(0, music.Track.Ms - 1000)));

    void SeekTo(int at)
    {
        if (Lost()) return;
        music.Position = at;
        if (soloist.Here) soloist.Send("seek", ("position_ms", at));
        else if (elsewhere != null) (seekTo, sendSeekAt) = (at, now + 300); // A held key counts once.
    }

    void SetVolume(int volume)
    {
        volume = Math.Clamp(volume, 0, 100);
        if (volume == 0 && music.Volume > 0) hushAt = now;
        (music.Volume, volumeAt) = (volume, now);
        if (elsewhere == null || soloist.Here) soloist.Send("set_volume", ("volume", volume));
        else sendVolumeAt = now + 300;
    }

    void ToggleShuffle()
    {
        if (Lost()) return;
        (music.Shuffle, optionsAt) = (!music.Shuffle, now);
        Reseat(now);
        if (soloist.Here) { soloist.Send("set_shuffle", ("enabled", music.Shuffle)); soloist.Send("get_queue", ("limit", 30)); }
        else if (elsewhere != null) { var on = music.Shuffle; Tell(() => spotify.Tell(HttpMethod.Put, "shuffle?state=" + (on ? "true" : "false"))); ForgetQueue(); }
    }

    void NextRepeat()
    {
        if (Lost()) return;
        (music.Repeat, optionsAt) = (music.Repeat switch { Off => Context, Context => One, _ => Off }, now);
        var mode = music.Repeat;
        if (soloist.Here)
        {
            // One of the two is switched off before the other goes on.
            if (mode == One) { soloist.Send("set_repeat_context", ("enabled", false)); soloist.Send("set_repeat_track", ("enabled", true)); }
            else { soloist.Send("set_repeat_track", ("enabled", false)); soloist.Send("set_repeat_context", ("enabled", mode == Context)); }
        }
        else if (elsewhere != null) Tell(() => spotify.Tell(HttpMethod.Put, "repeat?state=" + mode));
    }

    void ToggleLike()
    {
        if (Lost() || music.Track == Track.None) return;
        if (NoApp) { OpenTab(2); return; }
        if (SignedOut) { Say("Sign in first"); return; }
        var (track, on) = (music.Track, liked != true);
        (liked, likedFor, heartAt, heartUp, thrower) = (on, track.Uri, now, on, Night ? Sprites.Vang : Sprites.Ga);
        Say(on ? "Added to Liked" : "Removed from Liked");
        if (likes.Total >= 0)
        {
            var had = likes.Tracks.RemoveAll(t => t.Uri == track.Uri);
            if (on) likes.Tracks.Insert(0, track);
            var step = (on ? 1 : 0) - had;
            (likes.Total, likes.Fetched) = (likes.Total + step, likes.Fetched + step);
        }
        Tell(() => spotify.Like(track.Uri, on), () => { Say("Spotify did not save that"); if (likedFor == track.Uri) liked = !on; });
    }

    void AddToQueue()
    {
        if (row >= RowCount || RowAt(row).Track is not { } track || Lost()) return;
        if (soloist.Here && track.Uri.StartsWith("spotify:track:")) soloist.Send("add_to_queue", ("uri", track.Uri));
        else if (soloist.Here || elsewhere != null) Tell(() => spotify.Tell(HttpMethod.Post, $"queue?uri={Uri.EscapeDataString(track.Uri)}"));
        else { Say("Play something first"); return; }
        music.Queue.Insert(music.Queue.TakeWhile(q => q.ByHand).Count(), new Queued(track, true));
        Say("Added to the queue");
        if (tab == 0) row++;
    }

    void MoveTo(int i)
    {
        var (to, from) = (devices[i], devices.FindIndex(IsCurrent));
        if (carry != null || i == from) return;
        if (netDown) { Say("No connection"); return; }
        if (to.Name == Soloist.DeviceName && soloist.Health != Health.Ready) { Say("The player is not running"); return; }
        carry = new Carry(from, i, now);
        var on = music.Playing;
        Call(async () => { await spotify.MoveTo(to.Name == Soloist.DeviceName ? await JukeId() : to.Id, on); return true; }, _ =>
        {
            if (to.Name != Soloist.DeviceName) { elsewhere = to; SetPlaying(on); }
            Say("Playing on " + (to.Name == Soloist.DeviceName ? "this " + Store.Computer : to.Name));
            lookAt = now + 900;
        }, _ => carry = null);
    }

    // ---- signing in

    void SignIn(string id)
    {
        if (signingIn != null) return;
        var stop = signingIn = new CancellationTokenSource(TimeSpan.FromMinutes(5));
        Call(async () => { await spotify.SignIn(id, stop.Token); return true; }, _ =>
        {
            (signingIn, wrongKey, cameBack, settings.ClientId, setupNote) = (null, false, false, id, "");
            Remember();
            Say("Signed in");
            if (scene != Scene.Login) { FirstLoad(); return; }
            FirstLoad();
            // Back to the tab that asked for it.
            OpenTab(Math.Max(1, tab));
            Go(Scene.Main);
        }, problem =>
        {
            (signingIn, cameBack) = (null, true);
            setupNote = problem is OperationCanceledException ? "" : problem.Message.Tidy();
            if (problem is OperationCanceledException && scene == Scene.Main) Say("Not signed in");
        });
    }
}
