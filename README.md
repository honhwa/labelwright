<p align="center"><img src="assets/logo.svg" width="96" height="96" alt="Labelwright logo"></p>

<h1 align="center">Labelwright</h1>

<p align="center"><b>Render ZPL labels to PNG in pure C#.</b><br>No SkiaSharp. No native libraries. No NuGet dependencies. Your labels never leave the machine.</p>

<p align="center">
<a href="https://www.nuget.org/packages/Labelwright"><img src="https://img.shields.io/nuget/v/Labelwright?label=nuget" alt="NuGet"></a>
<a href="https://www.nuget.org/packages/Labelwright"><img src="https://img.shields.io/nuget/dt/Labelwright" alt="NuGet downloads"></a>
<a href="https://github.com/yigitbozyaka/labelwright/actions/workflows/ci.yml"><img src="https://img.shields.io/github/actions/workflow/status/yigitbozyaka/labelwright/ci.yml?branch=main&label=ci" alt="CI"></a>
<a href="LICENSE"><img src="https://img.shields.io/github/license/yigitbozyaka/labelwright" alt="MIT license"></a>
</p>

<p align="center">
<a href="https://labelwright.xyz/"><b>Live demo</b></a> ·
<a href="https://labelwright.xyz/zpl-examples.html">Examples</a> ·
<a href="https://labelwright.xyz/docs.html">Docs</a> ·
<a href="benchmarks/README.md">Benchmarks</a> ·
<a href="https://labelwright.xyz/labelary-alternative.html">Labelary alternative</a>
</p>

<p align="center"><img src="assets/hero.png" alt="ZPL code on the left, the rendered 4x6 shipping label on the right" width="860"></p>

```csharp
byte[] png = Labelwright.ZplRenderer.RenderPng(zpl)[0];
```

Labelwright turns [ZPL II](https://en.wikipedia.org/wiki/Zebra_Programming_Language) (the language Zebra and compatible thermal printers speak) into PNG images, so you can preview, test and archive labels without a printer or a third-party web service. It is a library, a CLI, an HTTP server with a Labelary-compatible URL shape, and a browser viewer that renders entirely in WebAssembly.

## Why Labelwright

- **Fast.** A 4x6 shipping label renders in about 3.3 ms, roughly 12 times faster than BinaryKits.Zpl.Viewer on the same label ([benchmarks](benchmarks/README.md)).
- **Light.** The library publishes at about 0.8 MB with zero dependencies. The same app with BinaryKits.Zpl.Viewer is 14.7 MB because of SkiaSharp. The native CLI is 2.6 MB and the Docker image is 10 MB compressed.
- **Runs anywhere .NET runs.** Alpine containers, small VPS machines, Native AOT, WebAssembly. Nothing to install per platform.
- **Private.** Rendering is local. Shipping labels carry names and addresses, so they should not be pasted into a public web service.
- **Honest.** Nothing the renderer cannot draw is dropped silently. Every unsupported command, clamped value or bad barcode comes back as a typed warning with its position in the input.
- **Hardened.** Input is treated as untrusted: size, work and memory limits, no `unsafe` code, no file or network access.
- **Drop-in for Labelary.** The HTTP server accepts the same URL shape as the Labelary API, so existing integrations can switch by changing the host.
- **Broad coverage.** More than 20 barcode symbologies (verified against an independent decoder where one exists), `^FB` field blocks, `^GF` graphics, stored formats, code pages and TrueType fonts. See [Supported commands](#supported-commands).

## How it compares

| | Labelwright | Labelary web API | BinaryKits.Zpl.Viewer | labelize |
|---|---|---|---|---|
| Runs offline | yes | no, hosted service | yes | yes |
| Native dependencies | none | n/a | SkiaSharp, HarfBuzzSharp | none |
| Language | C# (.NET 8+) | web API | C# (.NET) | Rust |
| Printer languages | ZPL | ZPL, EPL and others | ZPL | ZPL, EPL, TSPL, CPCL, DPL |
| Also generates ZPL | no | converts other languages to ZPL | yes | image to ZPL |
| Source | MIT | closed | MIT | open |

Pick another tool if you need other printer languages (labelize) or want to generate ZPL from C# objects (BinaryKits). Labelwright does one thing: render ZPL, small and fast.

## Try it in 30 seconds

```
docker run --rm -p 8080:8080 ghcr.io/yigitbozyaka/labelwright
curl -X POST "http://localhost:8080/v1/render?dpmm=8&width=4in&height=6in" --data-binary @samples/shipping-label.zpl -o label.png
```

Or paste a label into the [online viewer](https://labelwright.xyz/). It runs in your browser and uploads nothing.

## Install

Library (NuGet):

```
dotnet add package Labelwright
```

Command line tool, as a .NET tool (needs the .NET 10 runtime):

```
dotnet tool install --global Labelwright.Cli
```

Command line tool, as a single native binary (no runtime needed):

```
winget install YigitBozyaka.Labelwright
scoop bucket add labelwright https://github.com/yigitbozyaka/scoop-bucket
scoop install labelwright
brew install yigitbozyaka/tap/labelwright
```

Prebuilt archives for win-x64, win-arm64, linux-x64, linux-arm64, osx-x64 and osx-arm64, with SHA256 checksums, are attached to each [GitHub release](https://github.com/yigitbozyaka/labelwright/releases). Unpack and put `labelwright` on the `PATH`.

HTTP server (Docker):

```
docker run --rm -p 8080:8080 ghcr.io/yigitbozyaka/labelwright
```

## Usage

```csharp
IReadOnlyList<byte[]> pngs = Labelwright.ZplRenderer.RenderPng(zpl);
```

One PNG is returned per `^XA ... ^XZ` label.

For diagnostics and raw pixels use `Render`:

```csharp
var options = new RenderOptions { FixedClock = new DateTime(2026, 12, 3, 9, 30, 0) };
options.SetDensity(DensityPreset.Dpmm12);
options.SetLabelSizeInches(4, 6);

RenderResult result = Labelwright.ZplRenderer.Render(zpl, options);

foreach (LabelImage label in result.Labels)
{
    ReadOnlyMemory<byte> bits = label.Bits;
    byte[] png = label.ToPng();
}

foreach (RenderWarning warning in result.Warnings)
{
    Console.WriteLine(warning);
}
```

`LabelImage` exposes `Width`, `Height`, `Stride`, the packed 1 bit per pixel `Bits` (most significant bit first, 1 is black, read-only) and `IsBlack(x, y)`, so callers can convert to any other format. `ToPng()` and `WritePng(Stream)` use the built-in encoder.

## Warnings

Nothing the renderer cannot draw is dropped silently. Every warning carries the command, its position in the input and a reason:

| Kind | Meaning |
|---|---|
| `Unsupported` | unknown command, command outside a format, or a known command that is not rendered |
| `IgnoredPrinterControl` | a device, media or network command that has no effect on an image |
| `ClampedValue` | a parameter was outside its valid range and was clamped |
| `MissingStoredObject` | a recalled format or graphic is not stored |
| `UnsupportedFont` | a font letter or font file that the text engine cannot provide, font 0 is used |
| `UnsupportedBarcode` | a symbology the barcode engine does not provide yet, nothing is drawn |
| `InvalidData` | data a symbology or graphic decoder rejected, or a failed CRC |
| `LimitedOutput` | a stored-object limit was reached, or further warnings were dropped |

## Options

- `SetDensity` with the presets 6, 8, 12 and 24 dots per millimetre (`Dpmm` accepts any value from 1 to 48).
- `SetLabelSizeDots`, `SetLabelSizeMillimetres` and `SetLabelSizeInches` give the size used when the input has no `^PW` or `^LL`.
- `FixedClock` fixes the time used by `^FC`. Without it the system clock is used.
- The limits listed under the security model.

## Supported commands

The table is generated from the catalog the interpreter uses and a test keeps it in sync.

Notes:

- Command names are matched case-insensitively (`^fo` is `^FO`). The ZPL II guide shows upper case only, and most printers and emulators accept both, so Labelwright does too. Field data keeps its case.
- Stored formats (`^DF`, `^XF`, `^FN`) and graphics (`~DG`, `^XG`, `^IM`, `^IL`, `^IS`, `^ID`) live in memory for one render call. Device letters such as `R:` and `E:` are one namespace.
- `^GF` accepts ASCII hex with Zebra run-length compression, binary, and `:Z64:` / `:B64:` payloads. A failed CRC is reported and the data is still decoded.
- `^FB` supports hanging indent, a line break written as backslash and ampersand, a soft hyphen written as backslash, open parenthesis, asterisk, close parenthesis, and a literal backslash written twice.
- `~DY` and `^DY` are accepted and nothing is stored because Labelwright has no image or font decoders.
- Barcode commands whose symbology the barcode engine does not provide are parsed completely, draw nothing and add an `UnsupportedBarcode` warning.
- Fonts `P` to `V` (proportional bitmap fonts) are rendered from the same scalable outlines as the other bitmap fonts, and `^GS` draws the registered, copyright and trademark signs.

<details>
<summary>Show the full command table</summary>

<!-- commands:start -->
| Command | Status | Description |
|---|---|---|
| `^XA` | implemented | start format |
| `^XZ` | implemented | end format |
| `^FO` | implemented | field origin with justification |
| `^FT` | implemented | field typeset (baseline) with justification |
| `^FD` | implemented | field data |
| `^FV` | implemented | field variable data |
| `^FS` | implemented | field separator |
| `^FH` | implemented | field hexadecimal indicator |
| `^FW` | implemented | field orientation and default justification |
| `^FR` | implemented | field reverse print |
| `^FB` | implemented | field block with wrapping, hanging indent and soft hyphens |
| `^FX` | implemented | comment |
| `^FN` | implemented | field number for stored formats |
| `^FP` | implemented | field parameter: direction and gap |
| `^FC` | implemented | clock indicators |
| `^SO` | implemented | secondary and tertiary clock offsets |
| `^SN` | implemented | serialization data (first value rendered) |
| `^SF` | implemented | serialization format (first value rendered) |
| `^TB` | implemented | text block |
| `^CF` | implemented | change default font |
| `^A` | implemented | scalable and bitmap fonts, including ^A@ and aliases |
| `^CW` | implemented | font identifier alias |
| `^CI` | implemented | international character set and code page |
| `^CC` | implemented | change format prefix |
| `^CT` | implemented | change control prefix |
| `^CD` | implemented | change delimiter |
| `~CC` | implemented | change format prefix |
| `~CT` | implemented | change control prefix |
| `~CD` | implemented | change delimiter |
| `^GB` | implemented | graphic box |
| `^GC` | implemented | graphic circle |
| `^GD` | implemented | graphic diagonal line |
| `^GE` | implemented | graphic ellipse |
| `^GS` | implemented | graphic symbol (registered, copyright, trademark) |
| `^GF` | implemented | graphic field: A, B, C, :Z64: and :B64: with CRC |
| `~DG` | implemented | download graphic |
| `^XG` | implemented | recall graphic with magnification |
| `^IM` | implemented | image move |
| `^IL` | implemented | image load |
| `^ID` | implemented | image delete |
| `^IS` | implemented | image save |
| `^EG` | implemented | erase downloaded graphics |
| `~EG` | implemented | erase downloaded graphics |
| `^DF` | implemented | download (store) format |
| `^XF` | implemented | recall stored format |
| `^BY` | implemented | barcode field defaults |
| `^BC` | implemented | Code 128 |
| `^B3` | implemented | Code 39 |
| `^B2` | implemented | Interleaved 2 of 5 |
| `^BQ` | implemented | QR Code |
| `^B0` | implemented | Aztec |
| `^BO` | implemented | Aztec |
| `^B1` | implemented | Code 11 |
| `^B4` | implemented | Code 49 |
| `^B5` | implemented | Planet Code |
| `^B7` | implemented | PDF417 |
| `^B8` | implemented | EAN-8 |
| `^B9` | implemented | UPC-E |
| `^BA` | implemented | Code 93 |
| `^BB` | implemented | Codablock |
| `^BD` | implemented | MaxiCode |
| `^BE` | implemented | EAN-13 |
| `^BF` | implemented | MicroPDF417 |
| `^BI` | implemented | Industrial 2 of 5 |
| `^BJ` | implemented | Standard 2 of 5 |
| `^BK` | implemented | ANSI Codabar |
| `^BL` | implemented | LOGMARS |
| `^BM` | implemented | MSI |
| `^BP` | implemented | Plessey |
| `^BR` | implemented | GS1 DataBar |
| `^BS` | implemented | UPC/EAN extension |
| `^BT` | implemented | TLC39 |
| `^BU` | implemented | UPC-A |
| `^BX` | implemented | Data Matrix |
| `^BZ` | implemented | POSTNET |
| `^PW` | implemented | print width |
| `^LL` | implemented | label length |
| `^LH` | implemented | label home |
| `^LS` | implemented | label shift |
| `^LT` | implemented | label top |
| `^LR` | implemented | label reverse print |
| `^PO` | implemented | print orientation |
| `^PM` | implemented | print mirror |
| `^MU` | implemented | set units of measurement |
| `^JM` | implemented | set dots per millimetre mode |
| `^DY` | implemented | download objects (accepted, nothing stored) |
| `~DY` | implemented | download objects (accepted, nothing stored) |
| `^PA` | warned, not rendered | advanced text properties are not applied |
| `^FM` | warned, not rendered | multiple field origin locations are not applied |
| `^TO` | warned, not rendered | object transfer is not applied |
| `~DB` | warned, not rendered | bitmap font download is not supported |
| `~DE` | warned, not rendered | encoding table download is not supported |
| `~DS` | warned, not rendered | scalable font download is not supported |
| `~DT` | warned, not rendered | TrueType font download is not supported |
| `~DU` | warned, not rendered | unbounded TrueType font download is not supported |
| `^CM` | ignored printer control | printer or device control, no effect on the image |
| `^CO` | ignored printer control | printer or device control, no effect on the image |
| `^CV` | ignored printer control | printer or device control, no effect on the image |
| `^HG` | ignored printer control | printer or device control, no effect on the image |
| `^HH` | ignored printer control | printer or device control, no effect on the image |
| `^HV` | ignored printer control | printer or device control, no effect on the image |
| `^HW` | ignored printer control | printer or device control, no effect on the image |
| `^HY` | ignored printer control | printer or device control, no effect on the image |
| `^HZ` | ignored printer control | printer or device control, no effect on the image |
| `^JB` | ignored printer control | printer or device control, no effect on the image |
| `^JC` | ignored printer control | printer or device control, no effect on the image |
| `^JD` | ignored printer control | printer or device control, no effect on the image |
| `^JE` | ignored printer control | printer or device control, no effect on the image |
| `^JF` | ignored printer control | printer or device control, no effect on the image |
| `^JG` | ignored printer control | printer or device control, no effect on the image |
| `^JH` | ignored printer control | printer or device control, no effect on the image |
| `^JI` | ignored printer control | printer or device control, no effect on the image |
| `^JJ` | ignored printer control | printer or device control, no effect on the image |
| `^JL` | ignored printer control | printer or device control, no effect on the image |
| `^JN` | ignored printer control | printer or device control, no effect on the image |
| `^JO` | ignored printer control | printer or device control, no effect on the image |
| `^JP` | ignored printer control | printer or device control, no effect on the image |
| `^JQ` | ignored printer control | printer or device control, no effect on the image |
| `^JR` | ignored printer control | printer or device control, no effect on the image |
| `^JS` | ignored printer control | printer or device control, no effect on the image |
| `^JT` | ignored printer control | printer or device control, no effect on the image |
| `^JU` | ignored printer control | printer or device control, no effect on the image |
| `^JW` | ignored printer control | printer or device control, no effect on the image |
| `^JX` | ignored printer control | printer or device control, no effect on the image |
| `^JZ` | ignored printer control | printer or device control, no effect on the image |
| `^KC` | ignored printer control | printer or device control, no effect on the image |
| `^KD` | ignored printer control | printer or device control, no effect on the image |
| `^KL` | ignored printer control | printer or device control, no effect on the image |
| `^KN` | ignored printer control | printer or device control, no effect on the image |
| `^KP` | ignored printer control | printer or device control, no effect on the image |
| `^LF` | ignored printer control | printer or device control, no effect on the image |
| `^MA` | ignored printer control | printer or device control, no effect on the image |
| `^MC` | ignored printer control | printer or device control, no effect on the image |
| `^MD` | ignored printer control | printer or device control, no effect on the image |
| `^MF` | ignored printer control | printer or device control, no effect on the image |
| `^MI` | ignored printer control | printer or device control, no effect on the image |
| `^ML` | ignored printer control | printer or device control, no effect on the image |
| `^MM` | ignored printer control | printer or device control, no effect on the image |
| `^MN` | ignored printer control | printer or device control, no effect on the image |
| `^MP` | ignored printer control | printer or device control, no effect on the image |
| `^MT` | ignored printer control | printer or device control, no effect on the image |
| `^NC` | ignored printer control | printer or device control, no effect on the image |
| `^ND` | ignored printer control | printer or device control, no effect on the image |
| `^NI` | ignored printer control | printer or device control, no effect on the image |
| `^NN` | ignored printer control | printer or device control, no effect on the image |
| `^NP` | ignored printer control | printer or device control, no effect on the image |
| `^NS` | ignored printer control | printer or device control, no effect on the image |
| `^NT` | ignored printer control | printer or device control, no effect on the image |
| `^PF` | ignored printer control | printer or device control, no effect on the image |
| `^PH` | ignored printer control | printer or device control, no effect on the image |
| `^PN` | ignored printer control | printer or device control, no effect on the image |
| `^PP` | ignored printer control | printer or device control, no effect on the image |
| `^PQ` | ignored printer control | printer or device control, no effect on the image |
| `^PR` | ignored printer control | printer or device control, no effect on the image |
| `^SC` | ignored printer control | printer or device control, no effect on the image |
| `^SD` | ignored printer control | printer or device control, no effect on the image |
| `^SE` | ignored printer control | printer or device control, no effect on the image |
| `^SL` | ignored printer control | printer or device control, no effect on the image |
| `^SP` | ignored printer control | printer or device control, no effect on the image |
| `^SQ` | ignored printer control | printer or device control, no effect on the image |
| `^SR` | ignored printer control | printer or device control, no effect on the image |
| `^SS` | ignored printer control | printer or device control, no effect on the image |
| `^SX` | ignored printer control | printer or device control, no effect on the image |
| `^SZ` | ignored printer control | printer or device control, no effect on the image |
| `^WA` | ignored printer control | printer or device control, no effect on the image |
| `^WD` | ignored printer control | printer or device control, no effect on the image |
| `^WE` | ignored printer control | printer or device control, no effect on the image |
| `^WI` | ignored printer control | printer or device control, no effect on the image |
| `^WL` | ignored printer control | printer or device control, no effect on the image |
| `^WP` | ignored printer control | printer or device control, no effect on the image |
| `^WR` | ignored printer control | printer or device control, no effect on the image |
| `^WS` | ignored printer control | printer or device control, no effect on the image |
| `^XB` | ignored printer control | printer or device control, no effect on the image |
| `~HB` | ignored printer control | printer or device control, no effect on the image |
| `~HD` | ignored printer control | printer or device control, no effect on the image |
| `~HI` | ignored printer control | printer or device control, no effect on the image |
| `~HM` | ignored printer control | printer or device control, no effect on the image |
| `~HQ` | ignored printer control | printer or device control, no effect on the image |
| `~HS` | ignored printer control | printer or device control, no effect on the image |
| `~HU` | ignored printer control | printer or device control, no effect on the image |
| `~JA` | ignored printer control | printer or device control, no effect on the image |
| `~JB` | ignored printer control | printer or device control, no effect on the image |
| `~JC` | ignored printer control | printer or device control, no effect on the image |
| `~JD` | ignored printer control | printer or device control, no effect on the image |
| `~JE` | ignored printer control | printer or device control, no effect on the image |
| `~JF` | ignored printer control | printer or device control, no effect on the image |
| `~JG` | ignored printer control | printer or device control, no effect on the image |
| `~JI` | ignored printer control | printer or device control, no effect on the image |
| `~JL` | ignored printer control | printer or device control, no effect on the image |
| `~JN` | ignored printer control | printer or device control, no effect on the image |
| `~JO` | ignored printer control | printer or device control, no effect on the image |
| `~JP` | ignored printer control | printer or device control, no effect on the image |
| `~JQ` | ignored printer control | printer or device control, no effect on the image |
| `~JR` | ignored printer control | printer or device control, no effect on the image |
| `~JS` | ignored printer control | printer or device control, no effect on the image |
| `~JX` | ignored printer control | printer or device control, no effect on the image |
| `~KB` | ignored printer control | printer or device control, no effect on the image |
| `~NC` | ignored printer control | printer or device control, no effect on the image |
| `~ND` | ignored printer control | printer or device control, no effect on the image |
| `~NR` | ignored printer control | printer or device control, no effect on the image |
| `~NT` | ignored printer control | printer or device control, no effect on the image |
| `~PH` | ignored printer control | printer or device control, no effect on the image |
| `~PP` | ignored printer control | printer or device control, no effect on the image |
| `~PR` | ignored printer control | printer or device control, no effect on the image |
| `~PS` | ignored printer control | printer or device control, no effect on the image |
| `~RO` | ignored printer control | printer or device control, no effect on the image |
| `~SD` | ignored printer control | printer or device control, no effect on the image |
| `~TA` | ignored printer control | printer or device control, no effect on the image |
| `~WC` | ignored printer control | printer or device control, no effect on the image |
| `~WQ` | ignored printer control | printer or device control, no effect on the image |
<!-- commands:end -->

</details>


## Barcodes

Every symbology is generated by Labelwright itself. Output was checked by decoding rendered labels with ZXing.Net in the test projects (four orientations each) wherever ZXing can read the symbology.

| Symbology | Commands | Status | Verified by an independent decoder |
|---|---|---|---|
| Code 128 (subsets A/B/C, UCC/EAN modes) | `^BC` | complete | yes |
| Code 39, LOGMARS | `^B3`, `^BL` | complete | yes |
| Interleaved 2 of 5 | `^B2` | complete | yes |
| EAN-13, EAN-8, UPC-A, UPC-E with long guard bars and digits | `^BE`, `^B8`, `^BU`, `^B9` | complete | yes |
| UPC/EAN add-ons (2 and 5 digits) | `^BS` | complete | encoder tests only |
| Code 93 | `^BA` | complete | yes |
| ANSI Codabar | `^BK` | complete | yes |
| MSI | `^BM` | complete | yes |
| QR Code (models 1 and 2, Kanji mode) | `^BQ` | complete | yes |
| Data Matrix (ECC 200, square and rectangular) | `^BX` | complete | yes |
| PDF417 | `^B7` | complete | yes |
| Aztec | `^B0`, `^BO` | complete | yes |
| MaxiCode (modes 2 to 5, drawn as hexagons with a bullseye, about 1 inch) | `^BD` | complete | yes for modes 4 and 5 |
| POSTNET, PLANET | `^BZ`, `^B5` | partial | no decoder available |
| Code 11 | `^B1` | partial | no decoder available |
| Industrial 2 of 5, Standard 2 of 5 | `^BI`, `^BJ` | partial | no decoder available |
| Plessey | `^BP` | partial | ZXing does not read this variant |
| MaxiCode mode 6 | `^BD` | partial | no decoder available |
| MicroPDF417 | `^BF` | not supported | |
| GS1 DataBar | `^BR` | not supported | |
| Code 49, Codablock, TLC39 | `^B4`, `^BB`, `^BT` | not supported | |

"Partial" means the encoder follows the symbology specification but no independent decoder confirmed it.

## Code pages and fonts

`^CI` selects the character set used to turn `^FH` hex bytes into text: the Zebra code pages 0 to 13 (with `^CI13,s,d,...` byte remapping), 27 (CP 1252), 28 (UTF-8), 29 and 30 (UTF-16) and the Windows pages 31, 33, 34, 35 and 36. The double-byte Asian sets (14 to 26) are not available: they add an `Unsupported` warning and UTF-8 is used.

TrueType fonts can be registered on the options and are used by `^A@` and `^CW`, by file name (with or without the drive and extension) or by a letter:

```csharp
var options = new RenderOptions();
FontRegistrationStatus status = options.RegisterFont("ARIAL.TTF", File.ReadAllBytes("arial.ttf"));
options.RegisterFont('X', File.ReadAllBytes("brand.ttf"));
options.AssignFontLetter('Z', "ARIAL.TTF");

var png = ZplRenderer.RenderPng("^XA^CWQ,E:ARIAL.TTF^FO20,20^AQN,40,40^FDHello^FS^FO20,80^A@N,40,40,E:ARIAL.TTF^FDHello^FS^XZ", options);
```

`RegisterFont` returns a `FontRegistrationStatus` (`Registered`, `InvalidName`, `Empty`, `TooLarge`, `TooManyFonts`, `TooManyGlyphs`, `UnsupportedCollection`, `UnsupportedOutlines`, `Malformed`, `InvalidMetrics`) and does not throw on bad font data. Only TrueType outlines are accepted (no collections, no CFF). A font name that was not registered adds an `UnsupportedFont` warning and font 0 is used.

## Third-party notices

The PDF417 and MaxiCode tables are derived from ZXing (Apache 2.0) and the bundled fonts are under the SIL Open Font License. See [THIRD-PARTY-NOTICES](THIRD-PARTY-NOTICES), which also ships in the NuGet package.

## Security model

Input is treated as untrusted. `RenderPng` and `Render` throw only `ZplLimitException`, and only when a configured limit is exceeded:

- input length, label count, label width, height and total pixels
- fields per label, field data length, `^GF` bytes
- stored formats and graphics (count and bytes), field variables, warnings and the memory a result may hold
- a total work budget that bounds CPU time, so repeated huge commands cannot hang the process

Every number read from the input is clamped and reported as a warning when it was out of range. `^GF` output is bounded by the clamped declared size, so decompression bombs cannot expand. Stored objects exist only for the duration of one call. There is no file, network, environment or reflection access, no recursion on input and no `unsafe` code.

## HTTP server

`src/Labelwright.Server` is an ASP.NET Core minimal API (.NET 10, Native AOT, one small binary).

| Route | Purpose |
|---|---|
| `POST /v1/render` | raw ZPL in the body. Query: `dpmm` (6, 8, 12, 24), `width` and `height` (with a `mm`, `in` or `dots` suffix, or a separate `unit`), `index` (label number, default 0). `Accept: image/png` (default) returns one PNG, `Accept: application/json` returns every label as base64 plus the warnings |
| `POST /v1/printers/{dpmm}dpmm/labels/{width}x{height}/{index}/` | same URL shape as Labelary (inches), so existing integrations can switch by changing the host |
| `GET /v1/printers/{dpmm}dpmm/labels/{width}x{height}/{index}/{zpl}` | the GET form with the ZPL in the path |
| `GET /healthz`, `GET /` | health check, name, version and limits |

```
curl -X POST "http://localhost:8080/v1/render?dpmm=8&width=4in&height=6in" --data-binary @label.zpl -o label.png
```

The hosted API is at `https://api.labelwright.xyz`:

```
curl -X POST "https://api.labelwright.xyz/v1/render?dpmm=8&width=4in&height=6in" --data-binary @label.zpl -o label.png
```

PNG responses carry `X-Total-Count` and `X-Warnings-Count`. Errors are short `application/problem+json` documents (400 bad parameters, 406, 408 timeout, 413 body too large, 422 render limit, 429 rate limit), never a stack trace.

Configuration is by environment variables, all optional:

| Variable | Default | Meaning |
|---|---|---|
| `LABELWRIGHT_MAX_BODY_BYTES` | 262144 | largest accepted request body |
| `LABELWRIGHT_TIMEOUT_MS` | 2000 | per-request render timeout, enforced through the cancellation token |
| `LABELWRIGHT_MAX_CONCURRENCY` | CPU count | renders running at once |
| `LABELWRIGHT_BODY_TIMEOUT_MS` | 5000 | total time allowed to receive a request body, 408 when exceeded. The body is read before a render slot is taken, so slow uploads never occupy one |
| `LABELWRIGHT_QUEUE_LIMIT` | 8 | requests waiting for a render slot before a 429 |
| `LABELWRIGHT_RATE_LIMIT_PER_MINUTE` | 120 | per client, 0 turns it off |
| `LABELWRIGHT_TRUSTED_PROXY_HEADER` | empty (off) | header that carries the client address (for example `Fly-Client-IP`) for rate limiting. Only safe behind a proxy that overwrites this header on every request, see the security notes below |
| `LABELWRIGHT_CORS_ORIGINS` | empty (CORS off) | comma separated origins or `*` |
| `LABELWRIGHT_MAX_LABELS`, `LABELWRIGHT_MAX_WIDTH_DOTS`, `LABELWRIGHT_MAX_HEIGHT_DOTS`, `LABELWRIGHT_MAX_TOTAL_PIXELS` | 20, 4096, 8192, 16000000 | render limits |
| `LABELWRIGHT_MAX_CONNECTIONS`, `LABELWRIGHT_MAX_REQUEST_LINE_BYTES` | 1000, 16384 | Kestrel limits |

Request bodies and URLs are never logged. Responses carry `Strict-Transport-Security`, `X-Content-Type-Options`, `Content-Security-Policy`, `Referrer-Policy`, `X-Frame-Options` and `Cache-Control: no-store`.

`ZplRenderer.Render` and `RenderPng` also take a `CancellationToken`, checked between commands and inside the drawing loops. A cancelled render throws `OperationCanceledException`.

### Server security notes

- Rate limiting is per client address. By default that is the connection address and request headers are ignored. `LABELWRIGHT_TRUSTED_PROXY_HEADER` makes the server read the client address from the named header instead, which is only safe when every request reaches the server through a proxy that overwrites that header (Fly.io does this for `Fly-Client-IP`, and `fly.toml` enables it for that reason). Never set it on a server that is reachable directly: any client could then pick its own address and bypass the limiter. A header value that is not a valid IP address is ignored and the connection address is used.
- IPv6 clients are grouped by their /64 prefix for rate limiting, since a single subscriber normally controls a whole /64.
- Request bodies are read in full, with a total deadline (`LABELWRIGHT_BODY_TIMEOUT_MS`) and a minimum data rate, before the concurrency limiter hands out a render slot. Slow or stalled uploads therefore cannot lock out rendering.
- The server project suppresses NuGet advisory GHSA-p3jp-9v83-76w9 (the .NET Brotli decoder out-of-bounds write, CVE-2026-111497). The advisory only applies to applications that decompress attacker-controlled Brotli data, for example through ASP.NET Core request decompression or HttpClient automatic decompression. This server does not: it registers no request decompression or response compression middleware, makes no outgoing HTTP calls and does not call the Brotli APIs; the only decompression in the code base is zlib for `^GF` graphic data. Revisit the suppression when the runtime packages are updated.

## Run with Docker

```
docker build -t labelwright .
docker run --rm -p 8080:8080 --read-only --cap-drop ALL labelwright
curl http://localhost:8080/healthz
```

The image is a multi-stage Native AOT build on Alpine (musl), runs as a non-root user, needs no writable filesystem and has a `HEALTHCHECK` on `/healthz`. Pass the variables above with `-e`. Tagged releases publish a multi-arch (amd64, arm64) image to GHCR through `.github/workflows/release.yml`.

## Deploy to Fly.io

`fly.toml` describes one `shared-cpu-1x` machine with 256 MB that stops when idle and starts on the first request, with the `/healthz` check, connection concurrency limits and the `Fly-Client-IP` header trusted for rate limiting.

```
fly launch --copy-config --no-deploy
fly deploy
```

Change the `app` name in `fly.toml` first, app names are global on Fly.io.

## Browser demo

`web/` is a static page where rendering runs entirely in the browser through WebAssembly: nothing is uploaded. It has sample labels, density and size controls, a live preview, the warnings and a PNG download.

```
dotnet publish web/Demo.csproj -c Release -o out
```

Serve `out/wwwroot` with any static file server. All URLs are relative, so it also works under a project path on GitHub Pages (`.github/workflows/pages.yml` publishes it).

## CLI

```
labelwright label.zpl out/label --dpmm 8 --width 812 --height 1218
```

One PNG per label is written as `out/label-1.png`, `out/label-2.png` and so on. `labelwright --help` lists the options and exit codes, `labelwright --version` prints the version. To build the native binary yourself: `dotnet publish src/Labelwright.Cli -c Release -r <rid> -p:PublishAot=true` (needs the platform C++ toolchain).

## Build

```
dotnet build
dotnet test Labelwright.sln
```

## Contributing

Issues and pull requests are welcome, see [CONTRIBUTING.md](CONTRIBUTING.md). The most useful thing you can do is share a label that renders differently from your printer.

## License

MIT (the bundled fonts keep their own OFL 1.1 licenses)

## Bundled fonts

Text is rasterized from two embedded fonts, both under the SIL Open Font License 1.1:

- IBM Plex Sans Condensed Bold (scalable font 0)
- Roboto Mono Regular (bitmap fonts A to H)

The license texts ship in the NuGet package under `licenses/` and live in `src/Labelwright/Text/Fonts/`.
