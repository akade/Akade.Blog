using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;
using System.Text;

record ItemV4(Guid Id, ImmutableDictionary<string, string> Variables)
{
    public Guid? ParentId { get; init; }

    internal static ItemV4 FromV1(ItemV1 v)
    {
        return new ItemV4(v.Id, v.Variables.ToImmutableDictionary(x => x.Name, x => x.Value))
        {
            ParentId = v.ParentId
        };
    }

    public bool TryGetVariableValue(string name, [NotNullWhen(true)] out string? value)
    {
        return Variables.TryGetValue(name, out value);
    }
}


record VariableV4(string Name, string Value);

record BuildContextV4(Guid Id, ImmutableList<ItemV4> DependencyChain);

static class CreatorV4
{
    public static string Build(Guid id, Dictionary<Guid, ItemV4> context, params string[] variables)
    {
        BuildContextV4 buildContext = GetContext(id, context);

        var result = new StringBuilder();
        foreach (var variable in variables)
        {
            (Guid source, string? value) = buildContext.DependencyChain.Select(e => (e.Id, e.TryGetVariableValue(variable, out string? value) ? value : null))
                                                                       .FirstOrDefault(e => e.Item2 is not null);

            result.AppendLine($"{variable}: {value} (source: {source})");
        }

        return result.ToString();
    }

    private static BuildContextV4 GetContext(Guid id, Dictionary<Guid, ItemV4> context)
    {
        List<ItemV4> dependencies = [];

        ItemV4? current = context.GetValueOrDefault(id);

        while (current is not null)
        {
            dependencies.Add(current);
            current = context.GetValueOrDefault(current.ParentId ?? Guid.Empty);

        }
        return new BuildContextV4(id, [.. dependencies]);
    }
}