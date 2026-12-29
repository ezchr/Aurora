# Aureola

Aureola convierte tu música en luz en el borde de la pantalla de Windows. También trae letra en movimiento, un reproductor de escritorio, fondos vivos y efectos de sonido.

[English](README.md)

![Nueve de las escenas de letra en movimiento](docs/scenes.jpg)

## Qué hace

- **Luz:** 28 estilos que se mueven con el sonido y toman los colores de la portada.
- **Letra en movimiento:** 21 escenas que llenan el escritorio, detrás de los iconos, con los colores de cada canción.
- **Dueto:** en canciones de dos o más artistas, cada uno tiene su lado, su foto y su parte de la letra. [Cómo funciona, en inglés](docs/DUET.md)
- **Reproductor y reloj:** 14 reproductores y 7 relojes para el escritorio. En una escena de letra, el reproductor se va solo a la esquina.
- **Fondo:** avances de videoclips, portada animada, un video tuyo o la letra. Con un atajo pasa por delante de todo.
- **Música:** acompaña a la app que esté sonando, o toca YouTube Music, Spotify, SoundCloud, Apple Music, Deezer o tus archivos dentro de Aureola.
- **Sonido:** ecualizador y efectos para cualquier app de música.

![Algunos estilos de luz](docs/lights.jpg)

## Instalar

1. Baja `Aureola-1.0.0-win-x64.zip` de la página de Releases.
2. Descomprímelo en una carpeta donde puedas escribir, como Documentos.
3. Abre `Open Aureola.cmd`. Aureola aparece junto al reloj de Windows.

La app no está firmada, así que Windows puede avisarte la primera vez. Elige **Más información** y luego **Ejecutar de todas formas**. Puedes comparar la descarga con el SHA-256 que viene en la versión.

**Necesitas:**
- Windows 10 versión 2004 o posterior, o Windows 11, de 64 bits, con una tarjeta gráfica compatible con DirectX 11.
- [Visual C++ para Windows](https://aka.ms/vs/17/release/vc_redist.x64.exe) para Dueto y para recortar stickers. Casi todas las PC ya lo tienen.
- [Microsoft Edge WebView2](https://developer.microsoft.com/microsoft-edge/webview2/) para tocar servicios de música dentro de Aureola. Windows 11 ya lo trae.

La pestaña **Guía** de la app explica cómo se usa.

## Atajos

| Teclas | Qué hacen |
|---|---|
| Ctrl + Alt + A | Ajustes |
| Ctrl + Alt + B | Biblioteca |
| Ctrl + Alt + L | Encender o apagar la luz |
| Ctrl + Alt + K | Encender o apagar la letra |
| Ctrl + Alt + F | Traer el fondo al frente, o quitarlo |

## Privacidad

Aureola no tiene cuenta, anuncios ni estadísticas de uso. Los ajustes, las sesiones y lo que descarga se quedan en la carpeta `datos`, junto a la app. Si ahí no se puede escribir, van a `%LOCALAPPDATA%\Aureola`. **No compartas ni subas `datos`: guarda tus sesiones iniciadas.**

| Servicio | Qué recibe | Para qué |
|---|---|---|
| LRCLIB | Artista, título y duración | La letra |
| Buscador de iTunes, de Apple | Artista, título y lo que escribas en el buscador | Avances de video, portadas y búsqueda |
| Deezer | Artista y título, solo con Dueto encendido | Cantantes, fotos y muestras de voz |
| Spotify | Identificadores de canciones, con Spotify o Rustify | Nombre y portada de la que sigue |

El sonido se analiza en tu PC y nunca se sube. Aureola no usa el micrófono.

## Compilarla

Necesitas el [SDK de .NET 8](https://dotnet.microsoft.com/download/dotnet/8.0) en Windows.

```powershell
git clone <este repositorio>
cd Aureola
.\build.ps1            # deja app\Aureola.exe
.\build.ps1 -Release   # hace el zip que funciona en cualquier PC, en release\
```

Si PowerShell bloquea el script, usa `powershell -ExecutionPolicy Bypass -File build.ps1`.

## Antes de usar los servicios de música

Cada servicio tiene sus normas y lo usas con tu propia cuenta. Dos funciones dependen de cosas que pueden dejar de servir, o que el servicio puede no permitir:

- YouTube Music puede abrirse en una ventana aparte de Brave, que usa el bloqueo de anuncios que Brave trae de fábrica. Se apaga en Biblioteca, **Plataformas**.
- Con el reproductor web de Spotify, Aureola sabe qué canción sigue leyendo los datos que recibe la propia página.

Aureola no está afiliada a los servicios ni a los artistas que muestra, ni cuenta con su respaldo. Los nombres, portadas, fotos, avances y letras son de sus dueños.

## Licencia

[MIT](LICENSE). Las bibliotecas, los modelos y las fuentes conservan la suya: [THIRD_PARTY.md](THIRD_PARTY.md).
