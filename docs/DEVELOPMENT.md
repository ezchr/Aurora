# Development notes

Aureola is a C# / .NET 8 Windows Forms app that draws with Direct3D 11, Direct2D and DirectComposition. File, class and function names are in Spanish.

## Where things are

| Path | Contents |
|---|---|
| `src/Program.cs` | Startup, windows, shortcuts and tray menu |
| `src/Motor.cs` | The render thread. It draws every window and rebuilds everything if the graphics device is lost |
| `src/Luz.cs`, `luz.hlsl` | Edge light styles |
| `src/LetraViva.cs`, `Escenas.cs`, `Tipos.cs`, `viva.hlsl` | Moving-lyrics scenes and the letter atlas |
| `src/Voz.cs`, `Voces.cs` | Duet: vocal separation, voice profiles, and who sings each line |
| `src/Escritorio.cs`, `Cristal.cs`, `cristal.hlsl` | Player and clock designs, and the glass effect |
| `src/Letrero.cs`, `letra.hlsl` | Floating lyrics |
| `src/Fondo.cs`, `fondo.hlsl` | Backgrounds and video previews |
| `src/Musica.cs`, `SoloApp.cs`, `Sonido.cs`, `Efectos.cs` | What is playing, per-app audio capture, analysis and effects |
| `src/Web.cs`, `Spotify.cs`, `Brave.cs`, `Servicio.cs`, `web/` | Music services inside the app |
| `src/Turno.cs`, `web/pide_spotify.js` | Spotify playlists: search, play song by song, and copy a whole playlist |
| `src/Menus.cs`, `Traje.cs`, `Fuente.cs` | The two menus that open from the player, their look for each player design, and the service icons |
| `src/Filtro.cs` | Which apps and browser tabs count as music |
| `src/Inicio.cs`, `web/cuenta.js` | First-run screens: pick a service, sign in, choose a few songs |
| `src/Puente.cs`, `extension/` | Browser extension for YouTube Music, and the local bridge it talks to |
| `src/Hojas.cs`, `Paginas.cs` | Settings and library windows |
| `src/SinVoz.cs`, `Karaoke.cs` | Karaoke: live vocal removal and the full-screen lyrics |
| `src/Clipes.cs` | Saves clips with animated lyrics. For songs from another app, it records that part while it plays and lines it up with the lyrics |
| `src/Cola.cs` | The queue: order, remove and jump |
| `src/Historial.cs`, `Resumen.cs` | Listening history and recap |
| `src/Luces.cs` | Real lights: OpenRGB and WLED |
| `src/Traductor.cs`, `web/traductor/` | Lyrics translation on the PC |
| `src/Aspecto.cs`, `Rapido.cs` | Looks with codes, and the quick menu on the player |
| `src/Telefono.cs`, `web/telefono.html` | Phone control: a small server on the home network, pairing with the Android app, and the page for other phones |
| `src/Oreja.cs` | Lyrics by ear, with Whisper in a separate process |
| `src/Novedades.cs`, `Demo.cs` | New versions, and the first-run demo |
| `src/Guardado.cs`, `Gasto.cs` | Reuses drawings that did not change, and measures the cost of each part |
| `android/` | The Android app |
| `src/Idioma.cs`, `ingles.txt` | English texts |
| `src/Ensayo.cs`, `EnsayoB.cs`, `Fotos.cs` | Automated runs and test renders |

## Rules worth knowing

- A scene is a pure function of the song's time in seconds, so seeking and pausing always show the same frame.
- Anything a page keeps from Direct2D or Direct3D must be released in its `Soltar()`. Otherwise it breaks again after the graphics device is rebuilt.
- Cover images (`Bitmap`) are shared between threads. Read them only inside `lock (bitmap)`.
- Scene coordinates are pixels on a 1080-high screen, with the origin in the center. `encoge` shrinks them on narrower screens.

- The music page in `Web.cs` is told it is hidden only after it has started playing, and shown again before searching or opening anything in it. A page that has never been visible can't start sound, and its lists only fill while visible.
- Windows can take back the memory of every browser process except the one that is playing: trimming that one cuts the sound for 80 ms.

### Phone protocol

`Telefono.cs` listens on ports 47841 to 47843, only on private addresses. Every request carries `X-Aureola: 1`. `GET /hola` says which PC it is. `POST /pareja` asks for permission and returns a number that both screens show; `GET /pareja?b=…` returns the key once it is accepted. With the key in the cookie: `/estado`, `/letra`, `/foto`, `/efectos`, `POST /orden` and `POST /mio` (what the phone is playing). `/estado` also brings what the PC asks the phone to do.

### Adding a text

Write it in Spanish inside `Di("…")`, or `Dif($"… {value}")` when it has values. Then add its English version to `src/ingles.txt` as `Spanish => English`, with `{0}` in place of each value. A text without a translation is shown in Spanish.

### Adding a lyrics scene

1. Add its name at the end of `Escenas` in `LetraViva.cs`.
2. Write its method in `Escenas.cs`, and add it to `Coreografia`, `Pide` (the letters it needs) and `CuantasLineas` (how many lyric lines it covers).
3. Write its background in `viva.hlsl` and add it to `PF`, using the scene's index as `modo`.

## Test modes

These run without touching your settings. Set `AUREOLA_DATOS` to an empty folder first.

| Command | What it does |
|---|---|
| `Aureola.exe --prueba-viva OUT COVER SCENE FROM TO FPS [LRC]` | Renders lyric frames as JPG. `SCENE` is 1 to 21, or 0 for all. `COVER` is an image, or `0` or `1` for a drawn one |
| `Aureola.exe --prueba-luz OUT` | Renders every light style |
| `Aureola.exe --prueba-buscaletra OUT LIST` | Checks which songs have timed lyrics. One `artist\|title\|seconds` per line |
| `Aureola.exe --vida SECONDS OUT SCRIPT oculto` | Runs the whole app off-screen with a script from `Ensayo.cs`, such as `viva`, `dueto`, `acomodo` or `tropiezo` |

With `--vida`, `AUREOLA_FINGE="App|Artist|Title"` pretends that song is playing, `AUREOLA_SINTETICA=1` feeds it a synthetic beat, and `AUREOLA_CALLADA=1` keeps it silent.
