# Aureola

Lights up the edges of your Windows screen in time with your music, and adds animated lyrics, a desktop player and live backgrounds.

**[Download for Windows](https://github.com/ezchr/Aureola/releases/latest)** · [Español](README.es.md)

![Nine of the animated lyrics scenes](docs/scenes.jpg)

## Features

- **Edge light:** 28 styles that react to the sound, on one or all monitors. Colors come from the cover art or 6 palettes.
- **Animated lyrics:** 21 full-screen scenes behind your desktop icons, in each song's colors.
- **Duet:** gives each singer their own side, photo and lines. [How it works](docs/DUET.md)
- **Synced lyrics:** 38 styles, on the desktop or on top of your windows, with timing adjustment per song.
- **Backgrounds:** music video previews, moving cover art or your own video. Can also be shown in front of everything.
- **Player and clock:** 14 players and 7 clocks for your desktop, with volume and the previous and next songs.
- **Player menus:** two drop-down menus, styled like the player you use. One picks where music plays; the other opens what you've played, what Spotify suggests for you and your playlists.
- **Stickers:** turn any image into a desktop sticker that dances to the music. The background is removed on your PC.
- **Sound:** 10-band equalizer, 18 presets and effects such as bass, reverb, 8D, lo-fi, pitch and vocal removal, for whichever app is playing.
- **Library:** search, playlists, likes, history and most played. Copies Spotify playlists with the same songs, order and cover.
- **Extras:** hide Aureola from screenshots and recordings, turn the light off in full screen, start with Windows.

![Sixteen of the light styles](docs/lights.jpg)

## Music sources

Aureola follows the music app you already use and ignores videos and other sounds. In browsers, it accepts songs that name their album. You choose which apps count in **Sistema**.

It can also play music itself. The first time, it asks where you listen and opens the sign-in page:

- **Your files:** MP3, M4A, FLAC, WAV, WMA and AAC, with speed control.
- **YouTube Music:** search and playlists inside Aureola. An optional browser extension connects the one open in your browser.
- **Spotify:** search and playlists inside Aureola, through its web player.
- **SoundCloud, Amazon Music, Apple Music and Deezer:** through their own web players.
- **Spotify Premium:** search, playlists and queue inside Aureola, using your own Spotify Client ID. Lyrics and video are off in this mode.

## Install

1. Download the zip from [Releases](https://github.com/ezchr/Aureola/releases/latest) and unzip it.
2. Open `Open Aureola.cmd`. Aureola appears next to the Windows clock.

The app isn't code-signed. If Windows warns you, choose **More info**, then **Run anyway**.

**Requires** 64-bit Windows 10 (2004 or later) or 11, and a DirectX 11 graphics card. You may also need:

- [Visual C++](https://aka.ms/vs/17/release/vc_redist.x64.exe) for Duet and sticker cutouts
- [WebView2](https://developer.microsoft.com/microsoft-edge/webview2/) to play music services (included in Windows 11)

The buttons are in Spanish; the **Guía** tab has a full guide in English.

<img src="docs/settings.png" width="420" alt="Settings window, showing the lyrics scenes">

## Shortcuts

| Keys | Action |
|---|---|
| Ctrl + Alt + A | Settings |
| Ctrl + Alt + B | Library |
| Ctrl + Alt + L | Light on or off |
| Ctrl + Alt + K | Lyrics on or off |
| Ctrl + Alt + F | Background in front, or back |

## Privacy

No Aureola account, ads or analytics. Sound is analyzed on your PC and never uploaded, and the microphone is never used.

To find lyrics, videos, covers and singers, Aureola sends song details to LRCLIB and Apple, and to Deezer when Duet is on. Apple also gets your library searches, or Spotify does if you play music from it, and Spotify gets track IDs when you use Spotify or Rustify. Two options for browsers are off by default because they send titles out: lyrics for videos (to LRCLIB and Apple) and checking whether something is a published song (to Apple and Deezer).

**Never share the `datos` folder: it holds your sign-in sessions.** It's next to the app, or in `%LOCALAPPDATA%\Aureola` if that location is read-only.

## Build

Needs the [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0).

```powershell
git clone https://github.com/ezchr/Aureola.git
cd Aureola
.\build.ps1            # app\Aureola.exe
.\build.ps1 -Release   # zip that runs on any PC, in release\
```

See the [development notes](docs/DEVELOPMENT.md) for how the code is organized.

## Good to know

You use each music service with your own account and under its terms. Two features may stop working or not be allowed by the service: playing YouTube Music in a separate Brave window with its ad blocking (you can turn this off in **Plataformas**), and using Spotify's web player to read and play your playlists.

Aureola isn't affiliated with any service or artist shown. Names, covers, photos, previews and lyrics belong to their owners.

## License

[MIT](LICENSE). Libraries, models and fonts keep [their own licenses](THIRD_PARTY.md).
