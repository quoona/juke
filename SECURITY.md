# Security

## Report a problem

Please do not open a public issue for something that could harm the people who use juke. [Report it privately](https://github.com/quoona/juke/security/advisories/new) instead: only you and the owner can read it. Tell what happens, how to make it happen, and your version of Windows or macOS.

Only the latest release gets fixes. To get them, press `U` in juke, or paste the install line again.

## What juke does with your account

- **Your Spotify password:** juke never sees it. You sign in on Spotify's own page, and the answer comes back to `127.0.0.1` with a code that works once and only for this copy of juke (OAuth with PKCE and a state).
- **The sign-in it keeps:** on Windows it is encrypted for your Windows account (DPAPI). On a Mac it is a file that only your user can read. Signing out in the settings, or `juke signout`, deletes it.
- **What the sign-in allows:** read your playlists and liked songs, see what is playing and on which of your devices, like and unlike, and control the player. It cannot change your playlists, your password or your plan.
- **The Soloist key:** you type it into Soloist itself, juke does not store it.
- **Where it connects:** to Spotify and GitHub over HTTPS, and to Soloist on your own computer. GitHub is asked at most once a day which version is the latest, and only gets to see the address of your network. You can turn that off in the settings. There is no server of juke, no statistics and no ads.
- **Soloist:** juke gets it straight from Spotify's own download server.

## How releases are made

GitHub builds the files from the code in this repository, in the same run that checks it on Windows and macOS. The owner publishes them only when both are green. juke uses no packages from others, only the unit tests do, and those run after the files are packed. Only the owner can change `main`, everybody else opens a pull request.

The files are not signed with a developer certificate. To compare a download, each file of a [release](https://github.com/quoona/juke/releases) shows its SHA-256 there. When you press `U`, juke does that by itself: it takes only a file from the releases of this repository, compares the SHA-256 that GitHub gives for it, and tries whether it runs, before it takes the place of the old one.
