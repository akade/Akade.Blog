using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;
using System.Text;

record ItemV3(Guid Id, ImmutableList<VariableV3> Variables)
{
    public Guid? ParentId { get; init; }

    internal static ItemV3 FromV1(ItemV1 v)
    {
        return new ItemV3(v.Id, [.. v.Variables.Select(v => new VariableV3(v.Name, v.Value))])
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


record VariableV3(string Name, string Value);

record BuildContextV3(Guid Id, ImmutableList<ItemV3> DependencyChain);

static class CreatorV3
{
    public static string Build(Guid id, Dictionary<Guid, ItemV3> context, params string[] variables)
    {
        BuildContextV3 buildContext = GetContext(id, context);

        var result = new StringBuilder();
        foreach (var variable in variables)
        {
            (Guid source, string? value) = buildContext.DependencyChain.Select(e => (e.Id, e.TryGetVariableValue(variable, out string? value) ? value : null))
                                                                       .FirstOrDefault(e => e.Item2 is not null);

            result.AppendLine($"{variable}: {value} (source: {source})");
        }

        return result.ToString();
    }

    private static BuildContextV3 GetContext(Guid id, Dictionary<Guid, ItemV3> context)
    {
        List<ItemV3> dependencies = [];

        ItemV3? current = context.GetValueOrDefault(id);

        while (current is not null)
        {
            dependencies.Add(current);
            current = context.GetValueOrDefault(current.ParentId ?? Guid.Empty);
        }
        return new BuildContextV3(id, [.. dependencies]);
    }
}