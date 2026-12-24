# juke

A small pixel player for Spotify in the terminal, for Windows and macOS. Free and open source. Not made or endorsed by Spotify.

juke is only the remote. The sound comes from Soloist, Spotify's own player without a window, which you get from Spotify yourself.

## What you need

- Spotify Premium, and the Spotify app on your phone for the first start
- **Windows:** Windows 11, or Windows 10 with Windows Terminal from the Microsoft Store. 64-bit Intel or AMD. Album art needs Windows Terminal 1.22 or newer.
- **Mac:** Apple Silicon (M1 or newer) and macOS 13 or newer. Album art shows in iTerm2, Ghostty, Kitty and WezTerm, not in the Terminal of macOS.

## Install

Paste one line.

**Windows**, in PowerShell:

```powershell
irm https://quoona.github.io/juke-install/win.ps1 | iex
```

**Mac**, in a terminal:

```sh
curl -fsSL https://quoona.github.io/juke-install/mac.sh | sh
```

juke is downloaded, opens by itself and leads you through the rest, one page at a time:

1. Make juke known to Spotify, with a client ID of your own
2. Get Soloist, the player, straight from Spotify
3. Give it a key of your own
4. Pick `juke` once in Spotify on your phone, on the same Wi-Fi
5. Pick a look

The client ID and the key are yours: do not share them or post them in an issue. After that, `juke` in a new terminal is all it takes.

## Use

| Key | |
|---|---|
| Space, N, B | play or pause, next, back |
| Left, Right, Up, Down, Enter | tabs, list, play |
| / | search |
| L, S, R | like, shuffle, repeat |
| + and - | volume |
| T, M | change the look, hide the crew |
| ? | all keys |
| Q | close |

The play and next keys of the keyboard work on Windows only.

`juke mini` is small, for a corner of the screen. `juke here` stays in the terminal you are in. `juke signout` forgets your account on this computer.

## Update and remove

- **Update juke:** close it and paste the install line again. You stay signed in.
- **Update Soloist:** each version works for 90 days. juke says when it is time, and Enter gets the new one.
- **Remove juke**, with its sign-in, settings and Soloist: `irm https://quoona.github.io/juke-install/remove-win.ps1 | iex` on Windows, `curl -fsSL https://quoona.github.io/juke-install/remove-mac.sh | sh` on a Mac.

Something wrong? Open an issue with your system, your terminal and a screenshot.

## What it knows about you

juke talks to Spotify and to nobody else. Your sign-in stays on your computer: locked to your Windows account, or on a Mac in a file that only you can read. Your Soloist key goes straight to Soloist, juke does not see it.

## Changing it

Fork it and make it yours, or open a pull request here. Nobody but the owner writes to this repository, so every change comes in as a pull request.

You need .NET 10. `sh check/run.sh` builds juke and checks it against a pretend Spotify, on Windows (in Git Bash) and on macOS. The same checks run for each pull request.

## License

MIT, see [LICENSE](LICENSE). The downloads contain the .NET runtime, Copyright (c) .NET Foundation and Contributors, [also MIT](https://github.com/dotnet/runtime/blob/main/LICENSE.TXT). Soloist is not part of juke: it comes from Spotify, under Spotify's own terms.
