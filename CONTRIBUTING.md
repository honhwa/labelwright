# Contributing

Thanks for helping. The most useful contributions, in order:

1. **A label that renders differently from your printer.** Open an issue with the ZPL (remove names and addresses first), a photo or the printer's own output, and the Labelwright warnings. Real labels are how the renderer gets better.
2. **A missing command or barcode.** The [command table](README.md#supported-commands) and [barcode table](README.md#barcodes) list what is implemented, partial and unsupported. The unsupported symbologies are good first issues.
3. **Benchmarks on other labels or machines.** See [benchmarks](benchmarks/README.md).

## Setup

```
git clone https://github.com/yigitbozyaka/labelwright
cd labelwright
dotnet build
dotnet test Labelwright.sln
```

The library targets .NET 8 and has no package dependencies. Keep it that way: no image libraries, no native code, no `unsafe`.

## Rules for a pull request

- Add or update tests. Barcode encoders should be checked with an independent decoder (ZXing.Net is already used in the test projects) wherever one can read the symbology.
- Input is untrusted. Every number read from ZPL must be clamped and reported as a warning when it was out of range, and every loop needs to respect the work budget and the cancellation token.
- Anything the renderer cannot draw must produce a `RenderWarning`, never a silent skip.
- If you add or change a command, the table in `README.md` is generated from `CommandCatalog` and a test keeps them in sync.
- The README must not contain em dashes (a test checks this).
