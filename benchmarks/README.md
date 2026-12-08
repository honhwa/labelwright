# Benchmarks

Labelwright against the most used .NET ZPL renderer, [BinaryKits.Zpl.Viewer](https://www.nuget.org/packages/BinaryKits.Zpl.Viewer) 1.3.1 (SkiaSharp based), and for the command line tool against [labelize](https://github.com/GOODBOY008/labelize) 1.13.0 (Rust).

All numbers below were measured on one machine, run them yourself before quoting them.

- CPU: AMD Ryzen 5 5600, 6 cores
- OS: Windows 11
- Runtime: .NET 8.0.23, BenchmarkDotNet 0.15.8, 3 warmup and 15 measured iterations
- Label: [`samples/shipping-label.zpl`](../samples/shipping-label.zpl), a 4x6 inch label at 8 dots per mm with text, boxes, a reversed field, a Code 128 barcode and a QR code

## Render time (in process)

| Library | Mean | Std dev | Managed allocations per render |
|---|---:|---:|---:|
| Labelwright | 3.26 ms | 0.11 ms | 187 KB |
| BinaryKits.Zpl.Viewer 1.3.1 | 38.51 ms | 1.20 ms | 440 KB |

Labelwright is about 11.8 times faster on this label. The allocation column counts managed memory only: SkiaSharp allocates native memory that BenchmarkDotNet does not see, so the real gap in memory is larger than shown.

Both timings include everything needed to go from a ZPL string to PNG bytes (analysis, drawing and PNG encoding). The PNG is 8.4 KB from Labelwright and 44.9 KB from BinaryKits.

## Deployment size

A framework-dependent `dotnet publish -r linux-x64` of a console app that references the library:

| Library | Files | Published size | Largest file |
|---|---:|---:|---|
| Labelwright | 7 | 0.8 MB | `Labelwright.dll`, 617 KB |
| BinaryKits.Zpl.Viewer 1.3.1 | 14 | 14.7 MB | `libSkiaSharp.so`, 8.8 MB |

Labelwright has no package dependencies. The NuGet package is 332 KB. BinaryKits.Zpl.Viewer pulls in SkiaSharp, HarfBuzzSharp, ZXing.Net and `BinaryKits.Zpl.Label`, with native libraries per platform.

## Command line tool

| Tool | Executable | Release archive | Process start to PNG (median of 60 runs) |
|---|---:|---:|---:|
| labelwright 1.0.0 (Native AOT) | 2.6 MB | 1.3 MB | 16.5 ms |
| labelize 1.13.0 (Rust) | 15.7 MB | 6.8 MB | 17.5 ms |

Both are windows-x64 release binaries. Start-up time is dominated by process creation, so treat it as a tie. The size difference is real.

The Docker image on GHCR is 10 MB compressed (linux/amd64).

## Reproduce

```
dotnet run -c Release --project benchmarks/Labelwright.Benchmarks -- --filter "*"
```

To see what each library draws for the same label (written to `benchmarks/Labelwright.Benchmarks/out/`):

```
dotnet run -c Release --project benchmarks/Labelwright.Benchmarks -- --dump
```

## What this does not measure

- One realistic label. Labels with large `^GF` graphics or many barcodes will shift the ratio.
- Output fidelity. Fonts and text rasterization differ between the libraries (Labelwright embeds IBM Plex Sans Condensed and Roboto Mono, BinaryKits draws text through SkiaSharp), so the images are close but not pixel identical. If a label renders differently from your printer, [open an issue](https://github.com/yigitbozyaka/labelwright/issues/1).
- Throughput under concurrency.

Pull requests with other libraries, labels or machines are welcome.
