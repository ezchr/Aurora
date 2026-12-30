# Third-party components

Aureola's own code is under the [MIT License](LICENSE). These parts belong to others and keep their own licenses.

## Libraries (downloaded from NuGet when you build)

| Component | License |
|---|---|
| [NAudio](https://github.com/naudio/NAudio) | MIT |
| [Vortice.Windows](https://github.com/amerkoleci/Vortice.Windows) and [SharpGenTools](https://github.com/SharpGenTools/SharpGenTools) | MIT |
| [TagLib#](https://github.com/mono/taglib-sharp) | LGPL 2.1, used as a separate DLL you can replace |
| [ONNX Runtime](https://github.com/microsoft/onnxruntime) | MIT |
| [Microsoft Edge WebView2 SDK](https://www.nuget.org/packages/Microsoft.Web.WebView2) | Microsoft's own terms, on that page |
| [QRCoder](https://github.com/Shane32/QRCoder) | MIT |
| [Whisper.net](https://github.com/sandrohanea/whisper.net), with [whisper.cpp](https://github.com/ggml-org/whisper.cpp) inside | MIT |
| [.NET](https://github.com/dotnet/runtime) (included in the ready-to-run download) | MIT |

The installer is made with [Inno Setup](https://jrsoftware.org/isinfo.php), under its own [license](https://jrsoftware.org/files/is/license.txt).

## Models (`modelos/`)

| File | What it does | Origin and license |
|---|---|---|
| `voz.onnx` | Separates the vocals | [Spleeter](https://github.com/deezer/spleeter), Deezer Research, MIT |
| `huella.onnx` | Turns a voice into a profile | CAM++ from [3D-Speaker](https://github.com/modelscope/3D-Speaker), Apache 2.0 |
| `u2netp.onnx` | Cuts out stickers | [U²-Net](https://github.com/xuebinqin/U-2-Net), Apache 2.0 |
| `voces.bin` | Calibrates voice profiles | Made for Aureola: overall averages from short clips of 24 singers. It holds no audio and no individual profile |

`voz.onnx` and `huella.onnx` were converted to ONNX by [sherpa-onnx](https://github.com/k2-fsa/sherpa-onnx) (Apache 2.0).

**Not included:** `ggml-small-q5_1.bin`, the [Whisper](https://github.com/openai/whisper) speech model by OpenAI (MIT), in the format of [whisper.cpp](https://huggingface.co/ggerganov/whisper.cpp). Aureola downloads it (190 MB) only if you turn on lyrics by ear.

## Lyrics translation (`web/traductor/`)

| Component | License |
|---|---|
| `bergamot-translator.js` and `.wasm`: the [Firefox translation engine](https://github.com/mozilla/translations) by Mozilla and the Bergamot project, version 0.6.0, unmodified | [MPL 2.0](https://www.mozilla.org/MPL/2.0/) |
| Language models: not included. Aureola downloads each one from Mozilla the first time you use it | MPL 2.0 |

## Fonts (`fuentes/`)

From Google Fonts. Each font's license is in [`fuentes/licencias`](fuentes/licencias).

## Music in the demo (`demo/`)

The demo you see the first time uses short excerpts of the same two songs as the ads, under [CC BY 3.0](https://creativecommons.org/licenses/by/3.0/). See [`demo/LICENCIAS.txt`](demo/LICENCIAS.txt). The MIT License doesn't cover them.

## Music in the ads (`docs/ad.mp4`, `docs/anuncio.mp4`)

Both songs are under [CC BY 3.0](https://creativecommons.org/licenses/by/3.0/). They were shortened, rearranged and mixed with sound effects for the ads. The MIT License doesn't cover them.

| Ad | Song |
|---|---|
| English | [“This way >>”](https://ccmixter.org/files/scomber/45961) by ScOmBer, vocals by [Donnie Ozone](https://ccmixter.org/files/donnieozone/42767) |
| Spanish | [“Por Favor Baila Conmigo (Nc Fx House Remix) 2011”](https://ccmixter.org/files/Official_Nc_Fx/30597) by Nc Fx, vocals by [Down With Ben](https://ccmixter.org/files/cuajitoben/30146) |
