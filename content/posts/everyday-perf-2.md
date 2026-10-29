---
title: "Everyday performance 2 - O-notation is not just a theoretical construct"
date: 2026-10-31
draft: true
slug: "everyday-perf-2"
---

The second post in the series focus on an absolute classic, yet it's one thing that's while obvious also easy to get into.

<!--more-->

But before we look at that: I was asked if the sample code really runs as shown in production. The answer is yes and no.
No, it's based on what I observed and not a copy but has the exact same characteristics while not being easily identifyable.
In the [last entry](everyday-perf-1.md) of the series for example, the code is based on multiple versions from different
code based implementing the same pattern using uncached reflection for equality and alaways listing values via reflection
as well. The pattern to compare types in `Equals` is exactly as it is in one of the encounted snippets. In this post,
it is simplified to just show the characteristics.

That having said, let's get to the topic. I suprisingly often encounter the sentiment that the Big-O runtime complexity is 
"Theory", implying that in practice it does not matter. Other factors render that uninmportant in most cases. While there's 
a lot more than O-notation, like database queries, downstream dependencies and they're often dominating, I argue that often,
you don't need to argue with performance for getting to reasonable scaling characteristics for your code.

In the example, I'm thinking of, we did not have any remote calls and everything was fine. Until it wasn't. And it wasn't
because the product was picking up steam and we got bigger customers that made the code fail. The data can be represented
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

For the sake of the post, we have `item`s that can have variables. Each `item` has variables and can hava a parent. For
the task at hand, we need to have all the necessary variables from the entire chain. If you have a feeling where that's
going, you are probably right. Here is the code:

```csharp {linenos=table}
static class Creator
{
    public static string Build(Guid id, List<Item> context, params string[] variables)
    {
        Item context2Build = context.FirstOrDefault(c => c.Id == id)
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

    private static string? TryGetVariableValue(Guid id, List<Item> context, string variable)
    {
        Item context2Build = context.FirstOrDefault(c => c.Id == id)
            ?? throw new ArgumentException($"Context with id {id} not found.");

        if (!context2Build.TryGetVariableValue(variable, out string? value)
            && context2Build.ParentId is Guid parentId)
        {
            value = TryGetVariableValue(parentId, context, variable);
        }

        return value;
    }
}
```

So if your gut feeling was `FirstOrDefault` leading to quadratic runtime, to be specific O(v*d*n) where v = #vars, d = depth and n the number of items, you're right. A benchmark can easily demonstrate this (Count = n, naturally increasing d as well, v is constant for this example):

| Method  | n     | Mean      | Error     | StdDev    |
|-------- |------ |----------:|----------:|----------:|
| Build   | 50    |  1.677 us | 0.0329 us | 0.0576 us |
| Build   | 500   |  2.381 us | 0.0449 us | 0.0420 us |
| Build   | 5000  | 11.135 us | 0.1815 us | 0.1698 us |

It explains, even in this simplified form, why were fine in the beginning but ran into problems when those graphs (directed acyclic graph) became increasingly complex. While in our `TryGetVariableValue`, you can instantly spot the recursion, this was
not as clear cut in the real problem as the "inheritance behavior" was dependent on the variable and hence, the recursion was much less obvious.

# The debugging problem

But there was another problem that started to bug me a bit before we hit the scaling curve: Figuring out which `item`s influenced which final value was always a hassle.