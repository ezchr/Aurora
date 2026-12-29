# Aureola

Ilumina los bordes de tu pantalla de Windows al ritmo de la música, y añade letra animada, un reproductor de escritorio y fondos vivos.

**[Descargar para Windows](https://github.com/ezchr/Aureola/releases/latest)** · [English](README.md)

[![Vista previa del anuncio: luces, letra, karaoke y clips](docs/anuncio.webp)](https://cdn.jsdelivr.net/gh/ezchr/Aurora@v1.4.0/docs/anuncio.mp4)

**[Ver el anuncio con sonido](https://cdn.jsdelivr.net/gh/ezchr/Aurora@v1.4.0/docs/anuncio.mp4)** (53 segundos)

![Nueve de las escenas de letra animada](docs/scenes.jpg)

## Funciones

- **Luz del borde:** 28 estilos que reaccionan al sonido, en una o en todas las pantallas. Los colores salen de la portada o de 6 paletas.
- **Letra en movimiento:** 21 escenas a pantalla completa detrás de los iconos, con los colores de cada canción.
- **Dueto:** cada cantante tiene su lado, su foto y su parte. [Cómo funciona, en inglés](docs/DUET.md)
- **Letra sincronizada:** 38 estilos, en el escritorio o por encima de las ventanas, con ajuste de tiempo por canción.
- **Karaoke:** baja la voz del cantante en lo que esté sonando y muestra la letra en grande según avanza. Tú eliges cuánta voz dejar. Va mejor con canciones que tienen letra sincronizada.
- **Letra traducida:** pone la traducción debajo de cada línea. Se hace en tu PC y viene apagada.
- **Clips:** elige unas líneas y guarda un video vertical, cuadrado u horizontal con la letra animada. Lleva sonido si la canción es un archivo tuyo.
- **Luces reales:** teclados, ratones y placas con [OpenRGB](https://openrgb.org), y tiras LED con [WLED](https://kno.wled.ge), siguen la misma luz.
- **Fondos:** avances de videoclips, portada en movimiento o un video tuyo. También se pueden traer al frente de todo.
- **Reproductor y reloj:** 14 reproductores y 7 relojes para el escritorio, con volumen y las canciones anterior y siguiente.
- **Menús del reproductor:** dos menús desplegables con el aspecto del reproductor que uses. Uno elige dónde suena la música; el otro abre lo que has escuchado, lo que Spotify te sugiere y tus listas.
- **Cola:** mira lo que sigue, arrastra las canciones para ordenarlas o quítalas.
- **Resumen:** tu semana, tu mes y tu año en música, con una imagen para compartir. Se queda en tu PC.
- **Stickers:** convierte cualquier imagen en un sticker que baila con la música. El fondo se quita en tu PC.
- **Sonido:** ecualizador de 10 bandas, 18 ajustes listos y efectos como graves, sala, 8D, lo-fi, tono y quitar la voz, para la app que esté sonando.
- **Biblioteca:** búsqueda, listas, me gusta, historial y lo más oído. Copia listas de Spotify con las mismas canciones, orden y portada.
- **Extras:** en español y en inglés, ocultar Aureola en capturas y grabaciones, apagar la luz a pantalla completa, iniciar con Windows.

![Dieciséis de los estilos de luz](docs/lights.jpg)

## De dónde sale la música

Aureola acompaña a la app de música que ya uses y no hace caso de videos ni de otros sonidos. Del navegador acepta las canciones que traen el nombre de su disco. Qué apps cuentan se elige en **Sistema**.

También puede tocar ella misma. La primera vez pregunta dónde escuchas música y abre la página para iniciar sesión:

- **Tus archivos:** MP3, M4A, FLAC, WAV, WMA y AAC, con control de velocidad.
- **YouTube Music:** búsqueda y listas dentro de Aureola. Una extensión opcional conecta el que tengas abierto en tu navegador.
- **Spotify:** búsqueda y listas dentro de Aureola, con su reproductor web.
- **SoundCloud, Amazon Music, Apple Music y Deezer:** con sus propios reproductores web.
- **Spotify Premium:** búsqueda, listas y cola dentro de Aureola, con tu propio Client ID de Spotify. En este modo no hay letra ni video.

## Instalar

1. Baja el zip de [Releases](https://github.com/ezchr/Aureola/releases/latest) y descomprímelo.
2. Abre `Open Aureola.cmd`. Aureola aparece junto al reloj de Windows.

La app no está firmada. Si Windows te avisa, elige **Más información** y luego **Ejecutar de todas formas**.

**Necesitas** Windows 10 (2004 o posterior) u 11 de 64 bits y una tarjeta gráfica con DirectX 11. Puede que también necesites:

- [Visual C++](https://aka.ms/vs/17/release/vc_redist.x64.exe) para el karaoke, Dueto y recortar stickers
- [WebView2](https://developer.microsoft.com/microsoft-edge/webview2/) para tocar servicios de música y traducir la letra (Windows 11 ya lo trae)

Aureola usa el idioma de tu Windows, español o inglés. Se cambia en **Sistema**. La pestaña **Guía** explica cómo se usa.

<img src="docs/settings.es.png" width="520" alt="Ventana de ajustes con las escenas de letra">

## Atajos

| Teclas | Acción |
|---|---|
| Ctrl + Alt + A | Ajustes |
| Ctrl + Alt + B | Biblioteca |
| Ctrl + Alt + L | Encender o apagar la luz |
| Ctrl + Alt + K | Encender o apagar la letra |
| Ctrl + Alt + F | Traer el fondo al frente, o quitarlo |

## Privacidad

Sin cuenta de Aureola, anuncios ni estadísticas de uso. El sonido se analiza en tu PC y nunca se sube, y el micrófono no se usa.

Para encontrar letras, videos, portadas y cantantes, Aureola envía datos de la canción a LRCLIB y a Apple, y a Deezer si Dueto está encendido. Apple también recibe lo que buscas en la biblioteca, o Spotify si tocas desde él, y Spotify recibe identificadores de canciones si usas Spotify o Rustify. La traducción se hace en tu PC; la primera vez que usas un idioma, su modelo se baja de Mozilla (unos 25 MB). Las luces reales solo hablan con OpenRGB y con los aparatos WLED de tu propia red. Tu resumen nunca se sube. Dos opciones para el navegador vienen apagadas porque envían títulos: la letra para videos (a LRCLIB y a Apple) y comprobar si algo es una canción publicada (a Apple y a Deezer).

**Nunca compartas la carpeta `datos`: guarda tus sesiones iniciadas.** Está junto a la app, o en `%LOCALAPPDATA%\Aureola` si ahí no se puede escribir.

## Compilar

Necesitas el [SDK de .NET 8](https://dotnet.microsoft.com/download/dotnet/8.0).

```powershell
git clone https://github.com/ezchr/Aureola.git
cd Aureola
.\build.ps1            # app\Aureola.exe
.\build.ps1 -Release   # zip que funciona en cualquier PC, en release\
```

Las [notas de desarrollo](docs/DEVELOPMENT.md), en inglés, explican cómo está organizado el código.

## Conviene saber

Usas cada servicio de música con tu propia cuenta y según sus normas. Dos funciones pueden dejar de servir o no estar permitidas por el servicio: tocar YouTube Music en una ventana aparte de Brave con su bloqueo de anuncios (se apaga en **Plataformas**), y usar el reproductor web de Spotify para leer y poner tus listas.

Aureola no está afiliada a ningún servicio ni artista. Los nombres, portadas, fotos, avances y letras son de sus dueños.

Música del anuncio: [«Por Favor Baila Conmigo (Nc Fx House Remix) 2011»](https://ccmixter.org/files/Official_Nc_Fx/30597) de Nc Fx, con la voz de [Down With Ben](https://ccmixter.org/files/cuajitoben/30146), [CC BY 3.0](https://creativecommons.org/licenses/by/3.0/deed.es), editada. Las canciones de sus listas son inventadas.

## Licencia

[MIT](LICENSE). Las bibliotecas, los modelos y las fuentes conservan [la suya](THIRD_PARTY.md).
