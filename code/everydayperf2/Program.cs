using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Running;
using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;

BenchmarkRunner.Run<Benchmarks>();


[MemoryDiagnoser]
public class Benchmarks
{
    private List<ItemV1> _contextsV1 = null!; // DataLoader.GetData(Count);
    private List<ItemV2> _contextsV2 = null!; // DataLoader.GetData(Count);
    private Dictionary<Guid, ItemV3> _contextsV3 = null!; // DataLoader.GetData(Count);
    private Dictionary<Guid, ItemV4> _contextsV4 = null!; // DataLoader.GetData(Count);

    private Guid id = default;

    [Params(50, 500, 5000)]
    public int Count { get; set; }

    [GlobalSetup]
    public void Setup()
    {
        _contextsV1 = DataLoader.GetData(Count);
        _contextsV2 = [.. _contextsV1.Select(ItemV2.FromV1)];
        _contextsV3 = _contextsV1.Select(ItemV3.FromV1).ToDictionary(c => c.Id);
        _contextsV4 = _contextsV1.Select(ItemV4.FromV1).ToDictionary(c => c.Id);
        id = DataLoader.GetLongestChain(_contextsV1);
    }

    [Benchmark(Baseline = true)]
    public string BuildV1()
    {
        return CreatorV1.Build(id, _contextsV1, "var1", "var2", "var7", "var8", "var10");
    }

    [Benchmark]
    public string BuildV2()
    {
        return CreatorV2.Build(id, _contextsV2, "var1", "var2", "var7", "var8", "var10");
    }

    [Benchmark]
    public string BuildV3()
    {
        return CreatorV3.Build(id, _contextsV3, "var1", "var2", "var7", "var8", "var10");
    }

    [Benchmark]
    public string BuildV4()
    {
        return CreatorV4.Build(id, _contextsV4, "var1", "var2", "var7", "var8", "var10");
    }
}


