---
title: "Everyday performance 2 - O-notation is not just a theoretical construct"
date: 2026-10-31
draft: true
slug: "everyday-perf-2"
---

The second post in the series is about an absolute classic, yet it's one thing that's while obvious also easy to get into.

<!--more-->

But before we look at that: I was asked if the sample code really runs as shown in production. The answer is yes and no.
No, it's based on what I observed and not a copy but has the exact same characteristics while not being easily identifiable.
In the [last entry](everyday-perf-1.md) of the series for example, the code is based on multiple versions from different
code based implementing the same pattern using uncached reflection for equality and always listing values via reflection
as well. The pattern to compare types in `Equals` is exactly as it is in one of the encountered snippets. In this post,
it is simplified to just show the characteristics.

That having said, let's get to the topic. I surprisingly often encounter the sentiment that the Big-O runtime complexity is 
"Theory", implying that in practice it does not matter. That other factors render that unimportant in most cases. While there's 
a lot more than O-notation, like database queries, downstream dependencies and they're often dominating, I argue that often,
you don't need to argue with performance for getting to reasonable scaling characteristics for your code.

In the example, we did not need to care about runtime complexity. Everything was fine for a long time. Until it wasn't. 
And it was because the product was picking up steam and we got bigger customers that made the code slow. The data can be represented
as follows:

```csharp {linenos=table}
record Variable(string Name, string Value);

record Item(Guid Id, ImmutableList<Variable> Variables)
{
    public Guid? ParentId { get; init; }

    public bool TryGetVariableValue(string name, [NotNullWhen(true)] out string? value)
    {
        value = Variables.FirstOrDefault(v => v.Name == name)?.Value;
        return value is not null;
    }
}
```

For the sake of the post, we have `item`s that can have variables. Each `item` has variables and can have a parent. For
the task at hand, **we need to have all the necessary variables from the entire chain**. If you have a feeling where that's
going, you are probably right. Here is the code:

```csharp {linenos=table}
static class Creator
{
    public static string Build(Guid id, List<Item> context, params string[] variables)
    {
        Item context2Build = context.FirstOrDefault(c => c.Id == id) // n
            ?? throw new ArgumentException($"Context with id {id} not found.");

        var result = new StringBuilder();
        foreach (var variable in variables) // v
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

    private static string? TryGetVariableValue(Guid id, List<Item> context, string variable)
    {
        Item context2Build = context.FirstOrDefault(c => c.Id == id) // n
            ?? throw new ArgumentException($"Context with id {id} not found.");

        if (!context2Build.TryGetVariableValue(variable, out string? value) // v
            && context2Build.ParentId is Guid parentId)
        {
            value = TryGetVariableValue(parentId, context, variable); // d
        }

        return value;
    }
}
```

Your gut feeling *`FirstOrDefault` leads to quadratic runtime* was right. To be specific, it's `O(v^2*d*n)` with v = #vars, d = depth of the chain aka number of parents (<= n) and n the number of items. A benchmark can easily demonstrate this (Count = n, naturally increasing d as well, v is constant for this example):

| Method   | Count | Mean        | Error     | StdDev    | Ratio |
|--------- |------ |------------:|----------:|----------:|------:|
| Baseline | 50    |  1,037.1 ns |  20.58 ns |  49.71 ns |  1.00 |
| Baseline | 500   |  2,016.7 ns |  30.89 ns |  27.38 ns |  1.00 |
| Baseline | 5000  | 39,225.9 ns | 399.00 ns | 353.70 ns |  1.00 |

It explains, even in this simplified form, why we were fine in the beginning but ran into problems when we encountered increasingly complex customers.
While in our `TryGetVariableValue`, you can instantly spot the recursion, this was not as clear cut in the real problem as the "inheritance behavior" was dependent on the variable and hence, the recursion was much less obvious.

# The debugging problem

But there was another problem that started to bug me at the same time we hit the scaling curve: Figuring out which `item`s influenced which final value was always a hassle. So let's build up a `BuildContext` that lists the actual dependencies:

```csharp {linenos=table}
record BuildContext(Guid Id, ImmutableList<Item> DependencyChain);

private static BuildContext GetContext(Guid id, List<Item> context)
{
    List<Item> dependencies = [];

    Item? current = context.FirstOrDefault(c => c.Id == id);

    while (current is not null)
    {
        dependencies.Add(current);
        current = context.FirstOrDefault(c => c.Id == current.ParentId);

    }
    return new BuildContext(id, [.. dependencies]);
}
```

Note that the `FirstOrDefault` inside a loop is painfully obvious here. Let's leave that for later but this makes the dependency chain explicit
and easy to look at during debugging. We can iterate through the dependency chain for gathering the variables:

```csharp {linenos=table}
public static string Build(Guid id, List<Item> context, params string[] variables)
{
    BuildContext buildContext = GetContext(id, context);

    var result = new StringBuilder();
    foreach (var variable in variables)
    {
        (Guid source, string? value) = buildContext.DependencyChain.Select(e => (e.Id, e.TryGetVariableValue(variable, out string? value) ? value : null))
                                                                   .FirstOrDefault(e => e.Item2 is not null);

        result.AppendLine($"{variable}: {value} (source: {source})");
    }

    return result.ToString();
}
```

This will scale slightly better as we now have `O(v^2*d + d*n)` but we have a bigger constant factor and now always walk the entire dependency chain,
which has a worse best-case. Depending on the data, performance is comparable or better at larger counts:

| Method   | Count | Mean        | Error     | StdDev    | Ratio |
|--------- |------ |------------:|----------:|----------:|------:|
| Baseline | 50    |  1,037.1 ns |  20.58 ns |  49.71 ns |  1.00 |
| V2       | 50    |  1,633.2 ns |  31.22 ns |  59.40 ns |  1.58 |
|          |       |             |           |           |       |
| Baseline | 500   |  2,016.7 ns |  30.89 ns |  27.38 ns |  1.00 |
| V2       | 500   |  3,079.1 ns |  12.94 ns |  11.47 ns |  1.53 |
|          |       |             |           |           |       |
| Baseline | 5000  | 39,225.9 ns | 399.00 ns | 353.70 ns |  1.00 |
| V2       | 5000  | 36,004.2 ns | 391.44 ns | 366.15 ns |  0.92 |


# Low-hanging fruits

In `GetContext`, it is super obvious that we would benefit from a speedier lookup - the same happened in the real-world example. So let's do that with a dictionary:

```csharp {linenos=table}
private static BuildContext GetContext(Guid id, Dictionary<Guid, Item> context)
{
    List<Item> dependencies = [];

    Item? current = context.GetValueOrDefault(id);

    while (current is not null)
    {
        dependencies.Add(current);
        current = context.GetValueOrDefault(current.ParentId ?? Guid.Empty);
    }
    return new BuildContext(id, [.. dependencies]);
}
```

Note how the code does not get any more complex by the optimization. Let's run this:

| Method   | Count | Mean        | Error     | StdDev    | Ratio |
|--------- |------ |------------:|----------:|----------:|------:|
| Baseline | 50    |  1,037.1 ns |  20.58 ns |  49.71 ns |  1.00 |
| V2       | 50    |  1,633.2 ns |  31.22 ns |  59.40 ns |  1.58 |
| V3       | 50    |  1,491.0 ns |  28.21 ns |  47.90 ns |  1.44 |
|          |       |             |           |           |       |
| Baseline | 500   |  2,016.7 ns |  30.89 ns |  27.38 ns |  1.00 |
| V2       | 500   |  3,079.1 ns |  12.94 ns |  11.47 ns |  1.53 |
| V3       | 500   |  1,451.8 ns |  12.39 ns |  11.59 ns |  0.72 |
|          |       |             |           |           |       |
| Baseline | 5000  | 39,225.9 ns | 399.00 ns | 353.70 ns |  1.00 |
| V2       | 5000  | 36,004.2 ns | 391.44 ns | 366.15 ns |  0.92 |
| V3       | 5000  |  2,809.8 ns |  55.84 ns | 104.89 ns |  0.07 |

Now we're talking, this is now `O(v^2*d + d)`. To be complete, the dictionary is cached the same way the we kept the list of `Item`s in memory. 
If you have to construct it on the fly and d << n, measure whether the cost of constructing the dictionary is offset by the speedy lookup.

As a final step, let's make the variables simpler and store them in a dictionary as well:

```csharp {linenos=table}
record ItemV4(Guid Id, ImmutableDictionary<string, string> Variables)
{
    public Guid? ParentId { get; init; }

    public bool TryGetVariableValue(string name, [NotNullWhen(true)] out string? value)
    {
        return Variables.TryGetValue(name, out value);
    }
}
```

With that, we have removed the quadratic scaling with respect to v as well, leading to `O(v*d + d)` and resulting in the following measurements:
| Method   | Count | Mean        | Error     | StdDev    | Ratio |
|--------- |------ |------------:|----------:|----------:|------:|
| Baseline | 50    |  1,037.1 ns |  20.58 ns |  49.71 ns |  1.00 |
| V2       | 50    |  1,633.2 ns |  31.22 ns |  59.40 ns |  1.58 |
| V3       | 50    |  1,491.0 ns |  28.21 ns |  47.90 ns |  1.44 |
| V4       | 50    |    724.0 ns |  14.18 ns |  15.17 ns |  0.70 |
|          |       |             |           |           |       |
| Baseline | 500   |  2,016.7 ns |  30.89 ns |  27.38 ns |  1.00 |
| V2       | 500   |  3,079.1 ns |  12.94 ns |  11.47 ns |  1.53 |
| V3       | 500   |  1,451.8 ns |  12.39 ns |  11.59 ns |  0.72 |
| V4       | 500   |    823.1 ns |   7.29 ns |   6.82 ns |  0.41 |
|          |       |             |           |           |       |
| Baseline | 5000  | 39,225.9 ns | 399.00 ns | 353.70 ns |  1.00 |
| V2       | 5000  | 36,004.2 ns | 391.44 ns | 366.15 ns |  0.92 |
| V3       | 5000  |  2,809.8 ns |  55.84 ns | 104.89 ns |  0.07 |
| V4       | 5000  |    993.7 ns |  16.45 ns |  18.28 ns |  0.03 |

## Conclusion

With more or less the same number of lines and no arcane code, we got ~39x speedup!