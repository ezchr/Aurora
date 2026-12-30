# Aureola for Android

Animated lyrics, players, clocks and the edge light on the lock screen, over other apps or as a live wallpaper, plus control of Aureola on your PC. English and Spanish. Android 8 or later, with OpenGL ES 3.0.

C# with .NET 10 for Android and OpenGL ES; no third-party libraries. File, class and function names are in Spanish, as in the Windows app.

## Build

Needs the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) and its Android workload:

```
dotnet workload install android
dotnet build android/Aureola.Movil.csproj -c Release -t:SignAndroidPackage
```

Without a `firma/clave.props` file, the APK is signed with .NET's debug key, so it can't be installed over the published one.

## Where things are

| Path | Contents |
|---|---|
| `src/Inicio.cs`, `Piel.cs`, `Vistas.cs` | The app's pages and their look |
| `src/TuPC.cs` | Your PC: finding it, asking for permission, controls and lyrics |
| `src/Vigia.cs`, `Musica.cs` | What the phone is playing (notification access), covers and lyrics |
| `src/PantallaMusica.cs`, `LuzEncima.cs`, `Fondo.cs` | Lock screen, light over other apps, live wallpaper |
| `src/LetraViva.cs`, `Guion.cs`, `Escenas.cs`, `Modos.cs` | Lyrics scenes, players and clocks |
| `src/Gl.cs`, `Lienzo.cs`, `Luz.cs`, `sombras/` | Drawing |
| `src/ingles.txt` | English texts; `node herramientas/textos.mjs` checks that none is missing |

## Permissions

- **Notification access:** to know which song is playing and control it. Aureola reads only the music notification.
- **Display over other apps:** to open over the lock screen and show the light.
- **Record audio** (optional): to move with the sound the phone plays. The microphone isn't used and nothing is saved.
- **Internet:** to look for lyrics on LRCLIB, and to talk to your PC inside your home network.
