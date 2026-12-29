# Aureola

Aureola turns your music into light around the edges of your Windows screen. It also adds moving lyrics, a desktop player, live backgrounds and sound effects.

[Español](README.es.md)

![Nine of the moving-lyrics scenes](docs/scenes.jpg)

## What it does

- **Light:** 28 styles that react to the sound and take their colors from the cover art.
- **Moving lyrics:** 21 scenes that fill the desktop behind your icons, in the colors of each song.
- **Duet:** in songs by two or more artists, each singer gets a side, a photo and their own lines. [How Duet works](docs/DUET.md)
- **Player and clock:** 14 player designs and 7 clocks for your desktop. In a lyrics scene, the player moves to the corner by itself.
- **Background:** music video previews, animated cover art, your own video or lyrics. One shortcut brings it in front of everything.
- **Music:** follow whatever app is playing, or play YouTube Music, Spotify, SoundCloud, Apple Music, Deezer or your own files inside Aureola.
- **Sound:** equalizer and effects for any music app.

![Some of the light styles](docs/lights.jpg)

The buttons are in Spanish for now. The **Guía** tab has a guide in English.

## Install

1. Download `Aureola-1.0.0-win-x64.zip` from the Releases page.
2. Unzip it into a folder you can write to, such as Documents.
3. Open `Open Aureola.cmd`. Aureola appears next to the Windows clock.

The app isn't code-signed, so Windows may warn you the first time. Choose **More info**, then **Run anyway**. You can check the download against the SHA-256 on the release.

**You need:**
- Windows 10 version 2004 or later, or Windows 11, 64-bit, with a DirectX 11 graphics card.
- [Visual C++ for Windows](https://aka.ms/vs/17/release/vc_redist.x64.exe) for Duet and sticker cutouts. Most PCs already have it.
- [Microsoft Edge WebView2](https://developer.microsoft.com/microsoft-edge/webview2/) to play music services inside Aureola. Windows 11 includes it.

## Shortcuts

| Keys | Action |
|---|---|
| Ctrl + Alt + A | Settings |
| Ctrl + Alt + B | Library |
| Ctrl + Alt + L | Light on or off |
| Ctrl + Alt + K | Lyrics on or off |
| Ctrl + Alt + F | Bring the background to the front, or put it back |

## Privacy

Aureola has no account, no ads and no analytics. Settings, sign-ins and downloads stay in the `datos` folder next to the app. If that folder can't be written to, they go to `%LOCALAPPDATA%\Aureola`. **Don't share or commit `datos`: it holds your sign-in sessions.**

| Service | What it gets | Why |
|---|---|---|
| LRCLIB | Artist, title and length | Lyrics |
| Apple's iTunes Search | Artist, title and what you type in the search box | Video previews, cover art and search |
| Deezer | Artist and title, only with Duet on | Singers, photos and voice samples |
| Spotify | Track IDs, with Spotify or Rustify | Name and cover of the next song |

Sound is analyzed on your PC and never uploaded. Aureola doesn't use the microphone.

## Build it yourself

You need the [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0) on Windows.

```powershell
git clone <this repository>
cd Aureola
.\build.ps1            # builds app\Aureola.exe
.\build.ps1 -Release   # makes the zip that runs on any PC, in release\
```

If PowerShell blocks the script, run `powershell -ExecutionPolicy Bypass -File build.ps1`.

[docs/DEVELOPMENT.md](docs/DEVELOPMENT.md) explains how the code is organized. Names and comments in the code are in Spanish.

## Before you use the music services

Each service has its own terms, and you use it with your own account. Two features rely on things that could stop working or that a service may not allow:

- YouTube Music can open in a separate Brave window, which uses Brave's built-in ad blocking. You can turn this off in Library, **Plataformas**.
- With Spotify's web player, Aureola finds the next song by reading the data the page itself receives.

Aureola is not affiliated with or endorsed by any of the services or artists it shows. Names, covers, photos, previews and lyrics belong to their owners.

## License

[MIT](LICENSE). Libraries, models and fonts keep their own licenses: see [THIRD_PARTY.md](THIRD_PARTY.md).
