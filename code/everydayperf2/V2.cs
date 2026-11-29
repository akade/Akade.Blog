using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;
using System.Text;

record ItemV2(Guid Id, ImmutableList<VariableV2> Variables)
{
    public Guid? ParentId { get; init; }

    internal static ItemV2 FromV1(ItemV1 v)
    {
        return new ItemV2(v.Id, [.. v.Variables.Select(v => new VariableV2(v.Name, v.Value))])
        {
            ParentId = v.ParentId
        };
    }

    public bool TryGetVariableValue(string name, [NotNullWhen(true)] out string? value)
    {
        value = Variables.FirstOrDefault(v => v.Name == name)?.Value;
        return value is not null;
    }
}


record VariableV2(string Name, string Value);

record BuildContextV2(Guid id, ImmutableList<ItemV2> DependencyChain);

static class CreatorV2
{
    public static string Build(Guid id, List<ItemV2> context, params string[] variables)
    {
        BuildContextV2 buildContext = GetContext(id, context);

        var result = new StringBuilder();
        foreach (var variable in variables)
        {
            (Guid source, string? value) = buildContext.DependencyChain.Select(e => (e.Id, e.TryGetVariableValue(variable, out string? value) ? value : null))
                                                                       .FirstOrDefault(e => e.Item2 is not null);

            result.AppendLine($"{variable}: {value} (source: {source})");
        }

        return result.ToString();
    }

    private static BuildContextV2 GetContext(Guid id, List<ItemV2> context)
    {
        List<ItemV2> dependencies = [];

        ItemV2? current = context.FirstOrDefault(c => c.Id == id);

        while (current is not null)
        {
            dependencies.Add(current);
            current = context.FirstOrDefault(c => c.Id == current.ParentId);

        }
        return new BuildContextV2(id, [.. dependencies]);
    }
}