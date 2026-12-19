using FilmOS.Ontology.Kernel;

namespace FilmOS.Ontology.Impact;

public enum ImpactClass
{
    Informational = 0,
    PotentiallyAffected = 1,
    DefinitelyStale = 2,
}

public enum TraversalDirection
{
    /// <summary>Follow source → target.</summary>
    Outgoing,
    /// <summary>Follow target → source.</summary>
    Incoming,
}

/// <summary>An edge as seen from the traversal frontier.</summary>
public sealed record ImpactEdge(Guid RelationId, string RelationType, Guid SourceId, Guid TargetId, ObjectType SourceType, ObjectType TargetType);

/// <summary>Maps (from-type, relation, direction) onto an impact classification (spec §18).
/// <paramref name="TriggerFields"/>: if set, the rule only escalates to its class when one of these fields changed;
/// otherwise it applies with <see cref="FallbackClass"/>.</summary>
public sealed record ImpactRule(
    string RuleId,
    ObjectType FromType,
    string RelationType,
    TraversalDirection Direction,
    ImpactClass Class,
    double Confidence,
    string Reason,
    IReadOnlySet<string>? TriggerFields = null,
    ImpactClass FallbackClass = ImpactClass.Informational);

public sealed record ImpactStep(Guid FromId, Guid ToId, string RelationType, Guid RelationId, string RuleId);

public sealed record ImpactedObject(
    Guid ObjectId,
    ObjectType ObjectType,
    ImpactClass Class,
    int Depth,
    double Confidence,
    string Reason,
    IReadOnlyList<ImpactStep> Path);

public sealed record ImpactReport(
    IReadOnlyList<Guid> ChangedObjects,
    IReadOnlyList<ImpactedObject> Impacted,
    bool Truncated,
    int MaxDepth);

/// <summary>Loads the edges touching a set of nodes. Batched per BFS layer to keep DB round trips bounded.</summary>
public delegate Task<IReadOnlyList<ImpactEdge>> EdgeLoader(IReadOnlyCollection<Guid> frontier, CancellationToken ct);

/// <summary>Bounded breadth-first impact traversal with visited IDs, rule IDs, paths and confidence (spec §18).</summary>
public sealed class ImpactAnalyzer(IReadOnlyList<ImpactRule> rules)
{
    public async Task<ImpactReport> AnalyzeAsync(
        IReadOnlyDictionary<Guid, ObjectType> changed,
        IReadOnlySet<string> changedFields,
        EdgeLoader loadEdges,
        int maxDepth = 3,
        int maxNodes = 500,
        CancellationToken ct = default)
    {
        var visited = new HashSet<Guid>(changed.Keys);
        var results = new Dictionary<Guid, ImpactedObject>();
        var paths = changed.Keys.ToDictionary(id => id, _ => (IReadOnlyList<ImpactStep>)[]);
        var classAt = changed.Keys.ToDictionary(id => id, _ => ImpactClass.DefinitelyStale);
        var confAt = changed.Keys.ToDictionary(id => id, _ => 1.0);
        var types = new Dictionary<Guid, ObjectType>(changed);
        var frontier = changed.Keys.ToList();
        var truncated = false;

        for (var depth = 1; depth <= maxDepth && frontier.Count > 0; depth++)
        {
            var edges = await loadEdges(frontier, ct);
            var frontierSet = frontier.ToHashSet();
            var next = new List<Guid>();
            foreach (var edge in edges)
            {
                foreach (var (from, to, fromType, toType, dir) in Orientations(edge, frontierSet))
                {
                    if (visited.Contains(to)) continue;
                    var rule = rules.FirstOrDefault(r =>
                        r.FromType == fromType && r.RelationType == edge.RelationType && r.Direction == dir);
                    if (rule is null) continue;

                    // Field triggers only matter for the first hop from the directly changed objects.
                    var cls = rule.TriggerFields is null || depth > 1 || rule.TriggerFields.Overlaps(changedFields)
                        ? rule.Class
                        : rule.FallbackClass;
                    // Never exceed the parent's classification; degrade with distance.
                    cls = (ImpactClass)Math.Min((int)cls, (int)classAt[from]);
                    if (depth >= 2 && cls == ImpactClass.DefinitelyStale) cls = ImpactClass.PotentiallyAffected;
                    if (depth >= 3) cls = ImpactClass.Informational;
                    var conf = Math.Round(confAt[from] * rule.Confidence, 3);

                    var step = new ImpactStep(from, to, edge.RelationType, edge.RelationId, rule.RuleId);
                    var path = paths[from].Append(step).ToList();
                    visited.Add(to);
                    types[to] = toType;
                    paths[to] = path;
                    classAt[to] = cls;
                    confAt[to] = conf;
                    results[to] = new ImpactedObject(to, toType, cls, depth, conf, rule.Reason, path);
                    next.Add(to);

                    if (results.Count >= maxNodes) { truncated = true; break; }
                }
                if (truncated) break;
            }
            if (truncated) break;
            frontier = next;
        }

        var ordered = results.Values
            .OrderByDescending(r => r.Class).ThenBy(r => r.Depth).ThenByDescending(r => r.Confidence)
            .ToList();
        return new ImpactReport(changed.Keys.ToList(), ordered, truncated, maxDepth);
    }

    private static IEnumerable<(Guid From, Guid To, ObjectType FromType, ObjectType ToType, TraversalDirection Dir)> Orientations(
        ImpactEdge e, HashSet<Guid> frontier)
    {
        if (frontier.Contains(e.SourceId))
            yield return (e.SourceId, e.TargetId, e.SourceType, e.TargetType, TraversalDirection.Outgoing);
        if (frontier.Contains(e.TargetId))
            yield return (e.TargetId, e.SourceId, e.TargetType, e.SourceType, TraversalDirection.Incoming);
    }
}
