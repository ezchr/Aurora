# Aureola

Lights up the edges of your Windows screen in time with your music, and adds animated lyrics, a desktop player and live backgrounds.

**[Download for Windows or Android](https://github.com/ezchr/Aureola/releases/latest)** · [Español](README.es.md)

[![Preview of the ad: lights, lyrics, karaoke and clips](docs/ad.webp)](https://cdn.jsdelivr.net/gh/ezchr/Aurora@v1.4.0/docs/ad.mp4)

**[Watch the ad with sound](https://cdn.jsdelivr.net/gh/ezchr/Aurora@v1.4.0/docs/ad.mp4)** (52 seconds)

![Nine of the animated lyrics scenes](docs/scenes.jpg)

## Features

- **Edge light:** 28 styles that react to the sound, on one or all monitors. Colors come from the cover art or 6 palettes.
- **Animated lyrics:** 21 full-screen scenes behind your desktop icons, in each song's colors.
- **Duet:** gives each singer their own side, photo and lines. [How it works](docs/DUET.md)
- **Synced lyrics:** 38 styles, on the desktop or on top of your windows, with timing adjustment per song.
- **Karaoke:** lowers the singer in whatever is playing and shows big lyrics as they go. You choose how much voice to keep. Works best with songs that have synced lyrics.
- **Translated lyrics:** adds the translation under each line. It runs on your PC and is off by default.
- **Clips:** pick a few lines and save a vertical, square or horizontal video with animated lyrics. The song is inside, ready to post: when it comes from a streaming service, that part plays once while Aureola records it.
- **Lyrics by ear:** writes the lyrics of songs that have none published, on your PC. Off by default; it downloads 190 MB the first time.
- **Looks:** one click changes the light, player, clock, lyrics and colors together. Each look has a short code you can send to a friend.
- **Phone control:** pause, skip, change the volume, sing and read the lyrics from your phone. [See below](#on-your-phone).
- **Real lights:** keyboards, mice and motherboards through [OpenRGB](https://openrgb.org), and LED strips with [WLED](https://kno.wled.ge), follow the same light.
- **Backgrounds:** music video previews, moving cover art or your own video. Can also be shown in front of everything.
- **Player and clock:** 14 players and 7 clocks for your desktop, with volume and the previous and next songs. Drag the progress line to move through the song.
- **Quick menu:** a button on the player opens karaoke, effects, translation and clips.
- **Player menus:** two drop-down menus, styled like the player you use. One picks where music plays; the other opens what you've played, what Spotify suggests for you and your playlists.
- **Queue:** see what plays next, drag songs to reorder them, or take them out.
- **Recap:** your week, month and year in music, with an image to share. It stays on your PC.
- **Stickers:** turn any image into a desktop sticker that dances to the music. The background is removed on your PC.
- **Sound:** 10-band equalizer, 18 presets and effects such as bass, reverb, 8D, lo-fi, pitch and vocal removal, for whichever app is playing.
- **Library:** search, playlists, likes, history and most played. Copies Spotify playlists with the same songs, order and cover.
- **Extras:** English and Spanish, hide Aureola from screenshots and recordings, turn the light off in full screen, start with Windows.

![Sixteen of the light styles](docs/lights.jpg)

## Music sources

Aureola follows the music app you already use and ignores videos and other sounds. In browsers, it accepts songs that name their album. You choose which apps count in **System**.

It can also play music itself. The first time, it asks where you listen and opens the sign-in page:

- **Your files:** MP3, M4A, FLAC, WAV, WMA and AAC, with speed control.
- **YouTube Music:** search and playlists inside Aureola. An optional browser extension connects the one open in your browser.
- **Spotify:** search and playlists inside Aureola, through its web player.
- **SoundCloud, Amazon Music, Apple Music and Deezer:** through their own web players.
- **Spotify Premium:** search, playlists and queue inside Aureola, using your own Spotify Client ID. Lyrics and video are off in this mode.

## On your phone

**With the Android app.** Turn on **Phone** in Aureola's settings on the PC. In the app, open **Your PC** and tap your PC's name. Both screens show the same number; accept it on the PC. From then on they find each other by themselves, with no browser and no code. It works both ways: the PC also shows what your phone is playing and can pause it or skip.

The app does more on its own: animated lyrics, players, clocks and the edge light on the lock screen, over other apps or as a live wallpaper, following whatever your phone plays.

**On iPhone, or without the app.** Point the camera at the code in **Phone** and a page opens with the same controls.

The phone and the PC must be on the same Wi-Fi. Nothing goes through the internet.

<p><img src="docs/android_pc.png" width="230" alt="The Android app controlling the PC"> <img src="docs/android_lyrics.png" width="230" alt="The PC's lyrics on the phone"> <img src="docs/android_home.png" width="230" alt="Home screen of the Android app"></p>

## Install

**Windows.** Get one of these from [Releases](https://github.com/ezchr/Aureola/releases/latest):

- `Aureola-…-instalador.exe`: the installer, in English and Spanish.
- `Aureola-…-win-x64.zip`: no installation. Unzip it and open `Open Aureola.cmd`.

Aureola appears next to the Windows clock. It isn't code-signed, so if Windows warns you, choose **More info**, then **Run anyway**. When there's a new version, **System** tells you and can install it.

**Android.** Open `Aureola-Android-….apk` on your phone and allow the installation. It needs Android 8 or later. It's new and has only been tested on emulators so far: if something fails on your phone, please [open an issue](https://github.com/ezchr/Aureola/issues) with its model.

**On Windows it needs** 64-bit Windows 10 (2004 or later) or 11, and a DirectX 11 graphics card. You may also need:

- [Visual C++](https://aka.ms/vs/17/release/vc_redist.x64.exe) for karaoke, Duet and sticker cutouts
- [WebView2](https://developer.microsoft.com/microsoft-edge/webview2/) to play music services and translate lyrics (included in Windows 11)

Aureola uses the language of your Windows, English or Spanish. You can change it in **System**. The **Guide** tab explains everything.

<img src="docs/settings.png" width="520" alt="Settings window, showing the lyrics scenes">

## Shortcuts

| Keys | Action |
|---|---|
| Ctrl + Alt + A | Settings |
| Ctrl + Alt + B | Library |
| Ctrl + Alt + L | Light on or off |
| Ctrl + Alt + K | Lyrics on or off |
| Ctrl + Alt + F | Background in front, or back |

## Privacy

No Aureola account, ads or analytics. Sound is analyzed on your PC and never uploaded, and the microphone is never used. The only sound saved is the part you choose for a clip, inside its video.

To find lyrics, videos, covers and singers, Aureola sends song details to LRCLIB and Apple, and to Deezer when Duet is on. Apple also gets your library searches, or Spotify does if you play music from it, and Spotify gets track IDs when you use Spotify or Rustify. Translation happens on your PC; the first time you use a language, its model is downloaded from Mozilla (about 25 MB). Lyrics by ear are written on your PC; its model comes from Hugging Face (190 MB). Once a day Aureola asks GitHub whether there is a new version; you can turn this off in **System**. Phone control is off until you turn it on, works only inside your home network, and an allowed phone can control the music and nothing else. Real lights only talk to OpenRGB and to the WLED devices on your own network. The Android app sends song details only to LRCLIB, to find lyrics. Your recap is never uploaded. Two options for browsers are off by default because they send titles out: lyrics for videos (to LRCLIB and Apple) and checking whether something is a published song (to Apple and Deezer).

**Never share the `datos` folder: it holds your sign-in sessions.** It's next to the app, or in `%LOCALAPPDATA%\Aureola` if that location is read-only.

## Build

Needs the [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0).

```powershell
git clone https://github.com/ezchr/Aureola.git
cd Aureola
.\build.ps1            # app\Aureola.exe
.\build.ps1 -Release   # zip that runs on any PC, in release\ (and the installer, with Inno Setup)
```

The Android app is in [`android/`](android/README.md) and needs the .NET 10 SDK.

See the [development notes](docs/DEVELOPMENT.md) for how the code is organized.

## Good to know

You use each music service with your own account and under its terms. Two features may stop working or not be allowed by the service: playing YouTube Music in a separate Brave window with its ad blocking (you can turn this off in **Services**), and using Spotify's web player to read and play your playlists. Clips are short on purpose, up to 90 seconds: the song belongs to its owners, and each social network decides what to do with it.

Aureola isn't affiliated with any service or artist shown. Names, covers, photos, previews and lyrics belong to their owners.

Music in the ad: [“This way >>”](https://ccmixter.org/files/scomber/45961) by ScOmBer, vocals by [Donnie Ozone](https://ccmixter.org/files/donnieozone/42767), [CC BY 3.0](https://creativecommons.org/licenses/by/3.0/), edited. The songs in its playlists are made up.

## License

[MIT](LICENSE). Libraries, models and fonts keep [their own licenses](THIRD_PARTY.md).
