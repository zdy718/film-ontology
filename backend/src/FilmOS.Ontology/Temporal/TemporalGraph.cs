namespace FilmOS.Ontology.Temporal;

/// <summary>Precision of a fictional or production time boundary (spec §6 time modeling).</summary>
public enum TimePrecision
{
    Unknown,
    Era,
    Year,
    Month,
    Day,
    PartOfDay,
    Hour,
    Minute,
    Exact,
    /// <summary>Only meaningful relative to another event (see RelativeAnchorEventId).</summary>
    Relative,
}

/// <summary>Directed-graph utilities for strict precedence edges. Topological order is "a possible order",
/// never an artistic recommendation (spec §6).</summary>
public static class TemporalGraph
{
    /// <summary>True when <paramref name="to"/> is reachable from <paramref name="from"/>.
    /// Adding edge (a → b) creates a cycle iff PathExists(b, a).</summary>
    public static bool PathExists(Guid from, Guid to, IReadOnlyDictionary<Guid, List<Guid>> adjacency) =>
        FindPath(from, to, adjacency) is not null;

    /// <summary>Returns the node path from → to (inclusive), or null. BFS so the reported cycle is shortest.</summary>
    public static IReadOnlyList<Guid>? FindPath(Guid from, Guid to, IReadOnlyDictionary<Guid, List<Guid>> adjacency)
    {
        if (from == to) return [from];
        var parent = new Dictionary<Guid, Guid> { [from] = from };
        var queue = new Queue<Guid>();
        queue.Enqueue(from);
        while (queue.Count > 0)
        {
            var node = queue.Dequeue();
            if (!adjacency.TryGetValue(node, out var next)) continue;
            foreach (var n in next)
            {
                if (!parent.TryAdd(n, node)) continue;
                if (n == to)
                {
                    var path = new List<Guid> { to };
                    var cur = to;
                    while (cur != from) { cur = parent[cur]; path.Add(cur); }
                    path.Reverse();
                    return path;
                }
                queue.Enqueue(n);
            }
        }
        return null;
    }

    public static Dictionary<Guid, List<Guid>> BuildAdjacency(IEnumerable<(Guid From, Guid To)> edges)
    {
        var adj = new Dictionary<Guid, List<Guid>>();
        foreach (var (from, to) in edges)
        {
            if (!adj.TryGetValue(from, out var list)) adj[from] = list = [];
            list.Add(to);
        }
        return adj;
    }

    /// <summary>Kahn's algorithm with a stable tie-break. Nodes in cycles are returned separately.</summary>
    public static (IReadOnlyList<Guid> Order, IReadOnlyList<Guid> InCycle) TopologicalOrder(
        IEnumerable<Guid> nodes, IEnumerable<(Guid From, Guid To)> edges, IComparer<Guid>? tieBreak = null)
    {
        var nodeSet = nodes.ToHashSet();
        var indegree = nodeSet.ToDictionary(n => n, _ => 0);
        var adj = new Dictionary<Guid, List<Guid>>();
        foreach (var (f, t) in edges)
        {
            if (!nodeSet.Contains(f) || !nodeSet.Contains(t)) continue;
            if (!adj.TryGetValue(f, out var l)) adj[f] = l = [];
            l.Add(t);
            indegree[t]++;
        }
        var ready = new SortedSet<Guid>(indegree.Where(kv => kv.Value == 0).Select(kv => kv.Key), tieBreak ?? Comparer<Guid>.Default);
        var order = new List<Guid>();
        while (ready.Count > 0)
        {
            var n = ready.Min;
            ready.Remove(n);
            order.Add(n);
            if (!adj.TryGetValue(n, out var next)) continue;
            foreach (var m in next)
                if (--indegree[m] == 0) ready.Add(m);
        }
        var inCycle = indegree.Where(kv => kv.Value > 0).Select(kv => kv.Key).ToList();
        return (order, inCycle);
    }
}
