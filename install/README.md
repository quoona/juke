# juke-install

[![juke, with its crew of six on stage](https://raw.githubusercontent.com/quoona/juke/main/docs/banner.png)](https://github.com/quoona/juke)

The install scripts of [juke](https://github.com/quoona/juke), a small pixel player for Spotify in the terminal.

Windows, in PowerShell:

```powershell
irm https://quoona.github.io/juke-install/win.ps1 | iex
```

Mac with Apple Silicon, in a terminal:

```sh
curl -fsSL https://quoona.github.io/juke-install/mac.sh | sh
```

To remove juke: the same with `remove-win.ps1` or `remove-mac.sh`.

Another program called `juke` is left alone, this one then opens with `juke-player`.

juke is a remote for Soloist, the player by Spotify. It is not made or endorsed by Spotify.
