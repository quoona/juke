<p align="center">
  <img src="docs/banner.png" alt="juke, with its crew of six on stage" width="830">
</p>

<p align="center">
  <b>A small pixel player for Spotify, in your terminal.</b><br>
  Six animals run the show. You pick the songs.
</p>

<p align="center">
  <a href="https://github.com/quoona/juke/actions/workflows/check.yml"><img src="https://github.com/quoona/juke/actions/workflows/check.yml/badge.svg?branch=main" alt="check"></a>
  <a href="https://github.com/quoona/juke/releases/latest"><img src="https://img.shields.io/github/v/release/quoona/juke?label=release&color=e8953f" alt="Latest release"></a>
  <img src="https://img.shields.io/badge/runs%20on-Windows%20%7C%20macOS-6fae6a" alt="Runs on Windows and macOS">
  <a href="LICENSE"><img src="https://img.shields.io/github/license/quoona/juke?color=7f9fc0" alt="MIT license"></a>
</p>

<p align="center">
  <a href="https://juke.l33la-01.dev">Website</a> &nbsp;·&nbsp;
  <a href="#install">Install</a> &nbsp;·&nbsp;
  <a href="#three-looks">Three looks</a> &nbsp;·&nbsp;
  <a href="#keys">Keys</a> &nbsp;·&nbsp;
  <a href="#update-and-remove">Update and remove</a> &nbsp;·&nbsp;
  <a href="#changing-it">Changing it</a>
</p>

juke is the remote. The sound comes from Soloist, Spotify's own player without a window, which juke gets from Spotify for you. Free and open source. Not made or endorsed by Spotify.

## What it knows about you

juke talks to Spotify, and once a day it asks GitHub which juke is the latest. To nobody else. Your sign-in stays on your computer: locked to your Windows account, or on a Mac in a file that only you can read. You paste the Soloist key into Soloist itself, in the same window: juke does not see it. More about this, and how to report a security problem: [SECURITY.md](SECURITY.md).

## Install

Paste one line. It is the same line for updating later. You need [Spotify Premium](#what-you-need). By starting juke you say yes to its [terms and privacy](TERMS.md), one short page.

**Windows**, in PowerShell:

```powershell
irm https://raw.githubusercontent.com/quoona/juke/main/install/win.ps1 | iex
```

**Mac**, in a terminal:

```sh
curl -fsSL https://raw.githubusercontent.com/quoona/juke/main/install/mac.sh | sh
```

<p align="center">
  <img src="docs/demo.gif" alt="juke playing No Merge on Friday: a click makes the elephant jump, the next song, a like, back again, the other two looks, and the night drive over the whole window" width="830">
</p>

juke opens by itself and leads you through two small things, one page at a time. That is needed only once, and the player comes by itself meanwhile:

<p align="center">
  <img src="docs/setup.png" alt="Four pages of the first start: what is needed and why, the key for the player, juke picked in Spotify, and the offer to add search, likes and playlists" width="830">
</p>

1. **A key** for Soloist, the player: lets it run on your Premium account
2. **Your Spotify**: pick `juke` there once, so the player knows whose music to play. On Windows the Spotify app on the same computer does it, else the one on your phone, on the same Wi-Fi

Why the Spotify app? The player has no window, so it cannot ask you to sign in. An app where you are signed in already does that for it, once. A tablet or another computer works too, Spotify in the browser does not.

Then the music is on and you pick a look. Search, your likes and your playlists need one thing more, **your own app** at Spotify: one form, once. juke offers it right after, and again when you open one of those tabs. Until then you pick the music in Spotify.

Shown on Windows, a Mac differs a little. The key and the client ID of your app are yours: do not share them or post them in an issue. After that, `juke` in a new terminal is all it takes.

### What you need

| | What |
|---|---|
| **Spotify** | Premium, and for the first start the Spotify app, on this PC, your phone, a tablet or another computer |
| **Windows** | Windows 11, or Windows 10 with Windows Terminal. 64-bit Intel or AMD. Album art needs Windows Terminal 1.22 or newer. |
| **Mac** | Apple Silicon (M1 or newer) and macOS 13 or newer. Album art shows in iTerm2, Ghostty, Kitty and WezTerm, not in the Terminal of macOS. |

**No album art?** Then your terminal does not take pictures, like the old console window of Windows or the Terminal of macOS. juke says so in its place, and `O` opens the song in Spotify, with its cover. To see the covers in juke, start it in Windows Terminal, or on a Mac in iTerm2, Ghostty, Kitty or WezTerm.

## Three looks

`T` goes from one to the next while the music plays.

| Band on stage | Sunrise | Night drive |
|:---:|:---:|:---:|
| <a href="docs/look-stage.png"><img src="docs/look-stage.png" alt="Band on stage" width="240"></a> | <a href="docs/look-sunrise.png"><img src="docs/look-sunrise.png" alt="Sunrise" width="240"></a> | <a href="docs/look-nightdrive.png"><img src="docs/look-nightdrive.png" alt="Night drive" width="240"></a> |
| Six players, stage lights, warm and dark | One calm row, the sun follows the song | A van at night, every album is another place |

`F` gives the whole window to the night drive. The song stands on a slim strip below, and over the van one of the crew comes out as a constellation, from star to star, until the song ends.

<p align="center">
  <img src="docs/immersive.png" alt="The immersive night drive: a capybara of stars over the van, the song on a strip below" width="620">
</p>

The crew has something to do when things happen: a new song, a like, shuffle, a search, no connection. Pause in the night drive and they stop at a coffee cart, where a civet pours. Pause for five minutes and they fall asleep. Late at night one of them yawns now and then, and in the morning they all stretch. Where they stand is new each time you open juke. `M` sends them home.

## What it does

- **Plays** your playlists, liked songs, albums and what you search for, with shuffle, repeat and a queue
- **Moves** the music between your computer, phone and speakers
- **Shows** the real album art, untouched, in terminals that can draw pictures
- **Takes a coffee break** if you work in rounds: 25 minutes of music and 5 of coffee, or 50 and 10. Space starts the next round
- **Keeps working** when the Web API does not answer: play, pause, next and volume go straight to the player
- **Stays small**: juke and Soloist took about 160 MB together while playing, the Spotify app about 1 GB on the same Windows laptop. A Windows Terminal window opened only for juke adds about 170 MB.

<p align="center">
  <img src="docs/mini.png" alt="The small window" width="400"><br>
  <sub><code>juke mini</code>, for a corner of the screen</sub>
</p>

## Keys

| Key | What it does |
|---|---|
| `Space` `N` `B` | play or pause, next, back |
| `←` `→` `↑` `↓` `Enter` | tabs, list, play |
| `,` `.` | 15 seconds back, forward |
| `/` | search |
| `L` `S` `R` | like, shuffle, repeat |
| `A` | add to the queue |
| `+` `-` | volume |
| `T` `M` | change the look, hide the crew |
| `F` | immersive: only the night drive, over the whole window |
| `O` | open the song in Spotify |
| `Esc` | settings |
| `U` | get the newer juke, if there is one |
| `?` | all keys |
| `Q` | pause and quit |

The settings open while the music plays on: the look, who always stands in the middle, a calmer show, how loud, music right at the start, the coffee break, the media keys, the updates and signing out.

The mouse works too: click a tab, a song, the volume, or one of the crew. A double-click on one of them opens a solo. The play and next keys of the keyboard work on Windows only.

| Command | What it does |
|---|---|
| `juke` | opens the player |
| `juke here` | stays in the terminal you are in |
| `juke mini` | the small one |
| `juke signout` | forgets your account on this computer |

Is another program on your computer already called `juke`? It stays as it is. The install line tells you so, and this one opens with `juke-player` instead. An alias of your own in zsh it cannot see: `\juke` gets past that.

## Update and remove

- **Update juke:** when a newer one is out, juke says so. Press `U`: it closes, gets the new one from GitHub, and opens again with your song and your settings. If that does not work, the old one opens again and says why. Up to version 0.5.1, close juke and paste the install line again instead.
- **Update Soloist:** each version works for 90 days. juke says when it is time, and Enter gets the new one.
- **Remove juke**, with its sign-in, settings and Soloist. On Windows:

```powershell
irm https://raw.githubusercontent.com/quoona/juke/main/install/remove-win.ps1 | iex
```

On a Mac:

```sh
curl -fsSL https://raw.githubusercontent.com/quoona/juke/main/install/remove-mac.sh | sh
```

Something wrong? [Open an issue](https://github.com/quoona/juke/issues/new) with your system, your terminal and a screenshot.

## Changing it

[Fork it](https://github.com/quoona/juke/fork) and make it yours, or open a pull request here. Changes come in as pull requests, and the owner merges them.

You need .NET 10 and nothing else, juke uses no packages.

| Folder | What is in it |
|---|---|
| `src/Core` | the main loop, keys, what is playing, settings |
| `src/Looks` | the three looks, the crew, the setup |
| `src/Spotify` | the Web API with the sign-in, and Soloist |
| `src/Terminal` | drawing, covers, keys and mouse, what is special on a Mac |
| `tests/unit` | small parts on their own: `dotnet test tests/unit` |
| `tests/e2e` | the whole juke in a terminal, against a pretend Spotify: `sh tests/run.sh` |
| `install` | the scripts behind the install lines |

Both tests run on Windows (use Git Bash for the second) and on macOS, and again for each pull request. The songs in the pictures come from the pretend Spotify: they do not exist, sadly.

## License

MIT, see [LICENSE](LICENSE). The downloads contain the .NET runtime, Copyright (c) .NET Foundation and Contributors, [also MIT](https://github.com/dotnet/runtime/blob/main/LICENSE.TXT). Soloist is not part of juke: it comes from Spotify, under Spotify's own terms. Spotify is a trademark of Spotify AB.
