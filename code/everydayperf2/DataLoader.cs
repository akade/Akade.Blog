internal static class DataLoader
{
    private static readonly string[] variableNames =
    [
        "var1", "var2", "var3", "var4", "var5",
        "var6", "var7", "var8", "var9", "var10"
    ];

    internal static List<ItemV1> GetData(int count)
    {
        Random r = new(42);

        List<ItemV1> contexts = [];

        for (int i = 0; i < count; i++)
        {
            Guid id = Guid.NewGuid();
            List<VariableV1> variables = [];

            foreach (string variable in variableNames)
            {
                if (r.NextDouble() < 0.5)
                {
                    variables.Add(new VariableV1(variable, $"Value_{variable}_{i} on {id}"));
                }
            }

            Guid? parentId = null;

            if (i > 0 && r.NextDouble() < 0.5)
            {
                parentId = contexts[r.Next(contexts.Count)].Id;
            }

            contexts.Add(new ItemV1(id, [..variables])
            {
                ParentId = parentId
            });
        }

        return contexts;
    }

    internal static Guid GetLongestChain(List<ItemV1> contexts)
    {
        return contexts
            .OrderByDescending(c => GetChainLength(c.Id, contexts))
            .First().Id;

        static int GetChainLength(Guid id, List<ItemV1> contexts)
        {
            int depth = 0;

            Guid? current = id;

            while (current.HasValue)
            {
                depth++;
                ItemV1 c = contexts.FirstOrDefault(c => c.Id == current.Value)
                    ?? throw new ArgumentException($"Context with id {current.Value} not found.");
                current = c.ParentId;
            }

            return depth;
        }
    }
}