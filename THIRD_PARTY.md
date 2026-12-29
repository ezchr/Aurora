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
| [.NET](https://github.com/dotnet/runtime) (included in the ready-to-run download) | MIT |

## Models (`modelos/`)

| File | What it does | Origin and license |
|---|---|---|
| `voz.onnx` | Separates the vocals | [Spleeter](https://github.com/deezer/spleeter), Deezer Research, MIT |
| `huella.onnx` | Turns a voice into a profile | CAM++ from [3D-Speaker](https://github.com/modelscope/3D-Speaker), Apache 2.0 |
| `u2netp.onnx` | Cuts out stickers | [U²-Net](https://github.com/xuebinqin/U-2-Net), Apache 2.0 |
| `voces.bin` | Calibrates voice profiles | Made for Aureola: overall averages from short clips of 24 singers. It holds no audio and no individual profile |

`voz.onnx` and `huella.onnx` were converted to ONNX by [sherpa-onnx](https://github.com/k2-fsa/sherpa-onnx) (Apache 2.0).

## Fonts (`fuentes/`)

From Google Fonts. Each font's license is in [`fuentes/licencias`](fuentes/licencias).
