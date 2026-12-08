using System.Diagnostics;
using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Running;
using BinaryKits.Zpl.Viewer;

if (args.Length > 0 && args[0] == "--dump")
{
    var b = new RenderBenchmarks();
    b.Setup();
    Directory.CreateDirectory("out");
    File.WriteAllBytes("out/labelwright.png", b.Labelwright());
    File.WriteAllBytes("out/binarykits.png", b.BinaryKits());
    Console.WriteLine("wrote out/labelwright.png and out/binarykits.png");
    return;
}

BenchmarkRunner.Run<RenderBenchmarks>(args: args);

[MemoryDiagnoser]
[SimpleJob(warmupCount: 3, iterationCount: 15)]
public class RenderBenchmarks
{
    private string zpl = string.Empty;
    private ZplAnalyzer analyzer = null!;
    private ZplElementDrawer drawer = null!;

    [GlobalSetup]
    public void Setup()
    {
        zpl = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "shipping-label.zpl"));
        var storage = new PrinterStorage();
        analyzer = new ZplAnalyzer(storage);
        drawer = new ZplElementDrawer(storage);
    }

    [Benchmark(Baseline = true, Description = "Labelwright")]
    public byte[] Labelwright()
    {
        return global::Labelwright.ZplRenderer.RenderPng(zpl)[0];
    }

    [Benchmark(Description = "BinaryKits.Zpl.Viewer (SkiaSharp)")]
    public byte[] BinaryKits()
    {
        var info = analyzer.Analyze(zpl);
        return drawer.Draw(info.LabelInfos[0].ZplElements, 101.5, 152.25, 8);
    }
}
