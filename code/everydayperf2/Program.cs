using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Running;
using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;
using System.Text;

BenchmarkRunner.Run<Benchmarks>();


public class Benchmarks
{
    private List<ItemV1> _contexts = null!; // DataLoader.GetData(count: 10);
    private Guid id = default;

    [Params(50, 500, 5000)]
    public int Count { get; set; }

    [GlobalSetup]
    public void Setup()
    {
        _contexts = DataLoader.GetData(Count);
        id = DataLoader.GetLongestChain(_contexts);
    }

    [Benchmark]
    public string BuildV1()
    {
        return CreatorV1.Build(id, _contexts, "var1", "var2", "var7", "var8", "var10");
    }
}

record VariableV1(string Name, string Value);

record ItemV1(Guid Id, ImmutableList<VariableV1> Variables)
{
    public Guid? ParentId { get; init; }

    public bool TryGetVariableValue(string name, [NotNullWhen(true)] out string? value)
    {
        value = Variables.FirstOrDefault(v => v.Name == name)?.Value;
        return value is not null;
    }
}

static class CreatorV1
{
    public static string Build(Guid id, List<ItemV1> context, params string[] variables)
    {
        ItemV1 context2Build = context.FirstOrDefault(c => c.Id == id)
            ?? throw new ArgumentException($"Context with id {id} not found.");

        var result = new StringBuilder();
        foreach (var variable in variables)
        {
            if (!context2Build.TryGetVariableValue(variable, out string? value)
                && context2Build.ParentId is Guid parentId)
            {
                value = TryGetVariableValue(parentId, context, variable);
            }
            result.AppendLine($"{variable}: {value ?? "null"}");
        }
        return result.ToString();
    }

    private static string? TryGetVariableValue(Guid id, List<ItemV1> context, string variable)
    {
        ItemV1 context2Build = context.FirstOrDefault(c => c.Id == id)
            ?? throw new ArgumentException($"Context with id {id} not found.");

        if (!context2Build.TryGetVariableValue(variable, out string? value)
            && context2Build.ParentId is Guid parentId)
        {
            value = TryGetVariableValue(parentId, context, variable);
        }

        return value;
    }
}