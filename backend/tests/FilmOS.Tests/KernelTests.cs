using FilmOS.Ontology.Impact;
using FilmOS.Ontology.Kernel;
using FilmOS.Ontology.Ordering;
using FilmOS.Ontology.Relations;
using FilmOS.Ontology.Temporal;
using FsCheck.Xunit;

namespace FilmOS.Tests;

public class OrderKeyTests
{
    [Fact]
    public void Between_start_and_end_is_valid()
    {
        var k = OrderKeys.Between(null, null);
        Assert.True(OrderKeys.IsValid(k));
    }

    [Theory]
    [InlineData(null, "1")]
    [InlineData("1", "2")]
    [InlineData("z", null)]
    [InlineData("A", "A1")]
    [InlineData("01", "02")]
    [InlineData("A5", "B")]
    [InlineData(null, "01")]
    public void Between_produces_strictly_ordered_valid_key(string? a, string? b)
    {
        var k = OrderKeys.Between(a, b);
        Assert.True(OrderKeys.IsValid(k), k);
        if (a is not null) Assert.True(OrderKeys.Compare(a, k) < 0, $"{a} < {k}");
        if (b is not null) Assert.True(OrderKeys.Compare(k, b) < 0, $"{k} < {b}");
    }

    [Fact]
    public void Rejects_unordered_bounds()
    {
        Assert.Throws<ArgumentException>(() => OrderKeys.Between("b", "a"));
        Assert.Throws<ArgumentException>(() => OrderKeys.Between("a", "a"));
    }

    /// <summary>Property: arbitrary insertion sequences keep a strictly ordered, valid list (spec §28 property-based tests).</summary>
    [Property(MaxTest = 300)]
    public bool Random_insertions_preserve_total_order(int[] positions)
    {
        var list = new List<string>();
        foreach (var p in positions.Take(200))
        {
            var idx = list.Count == 0 ? 0 : Math.Abs(p % (list.Count + 1));
            var before = idx > 0 ? list[idx - 1] : null;
            var after = idx < list.Count ? list[idx] : null;
            list.Insert(idx, OrderKeys.Between(before, after));
        }
        for (var i = 1; i < list.Count; i++)
            if (OrderKeys.Compare(list[i - 1], list[i]) >= 0) return false;
        return list.All(OrderKeys.IsValid);
    }

    [Property(MaxTest = 100)]
    public bool Evenly_spaced_keys_are_sorted_unique_and_valid(byte n)
    {
        var keys = OrderKeys.EvenlySpaced(n);
        return keys.Count == n && keys.All(OrderKeys.IsValid) &&
               keys.Zip(keys.Skip(1), (a, b) => OrderKeys.Compare(a, b) < 0).All(x => x);
    }

    [Fact]
    public void Evenly_spaced_large_lists_stay_short()
    {
        var keys = OrderKeys.EvenlySpaced(5000);
        Assert.All(keys, k => Assert.True(k.Length <= 4));
        Assert.Equal(5000, keys.Distinct().Count());
    }
}

public class TemporalGraphTests
{
    private static readonly Guid E0 = Guid.NewGuid(), E1 = Guid.NewGuid(), E2 = Guid.NewGuid(), E4 = Guid.NewGuid();

    [Fact]
    public void Detects_cycle_through_reverse_path()
    {
        var adj = TemporalGraph.BuildAdjacency([(E0, E1), (E1, E2), (E2, E4)]);
        // Adding E4 → E0 would close a cycle iff E0 reaches E4.
        var path = TemporalGraph.FindPath(E0, E4, adj);
        Assert.NotNull(path);
        Assert.Equal([E0, E1, E2, E4], path);
        Assert.False(TemporalGraph.PathExists(E4, E0, adj));
    }

    [Fact]
    public void Topological_order_is_a_possible_order_and_reports_cycles()
    {
        var (order, cycle) = TemporalGraph.TopologicalOrder([E0, E1, E2, E4], [(E0, E1), (E1, E2), (E2, E4)]);
        Assert.Equal([E0, E1, E2, E4], order);
        Assert.Empty(cycle);

        var (_, withCycle) = TemporalGraph.TopologicalOrder([E0, E1, E2], [(E0, E1), (E1, E2), (E2, E0)]);
        Assert.Equal(3, withCycle.Count);
    }
}

public class RelationRegistryTests
{
    [Fact]
    public void Accepts_valid_endpoints()
    {
        var def = RelationTypes.ValidateEndpoints("depicts", ObjectType.Scene, ObjectType.StoryEvent, false);
        Assert.Equal(RelationTypes.Depicts, def.Name);
    }

    [Fact]
    public void Rejects_invalid_endpoints_with_allowed_types() // FR-03
    {
        var ex = Assert.Throws<DomainValidationException>(() =>
            RelationTypes.ValidateEndpoints(RelationTypes.Precedes, ObjectType.Scene, ObjectType.StoryEvent, false));
        Assert.Equal("invalid_endpoints", ex.Code);
        Assert.True(ex.Details.ContainsKey("allowedSources"));
    }

    [Fact]
    public void Rejects_unknown_types_and_self_links()
    {
        Assert.Equal("unknown_relation_type", Assert.Throws<DomainValidationException>(() => RelationTypes.Get("LOVES")).Code);
        Assert.Equal("self_relation", Assert.Throws<DomainValidationException>(() =>
            RelationTypes.ValidateEndpoints(RelationTypes.Precedes, ObjectType.StoryEvent, ObjectType.StoryEvent, true)).Code);
    }
}

public class ImpactAnalyzerTests
{
    [Fact]
    public async Task Setting_change_marks_requirements_stale_and_degrades_with_depth()
    {
        var scene = Guid.NewGuid();
        var req = Guid.NewGuid();
        var shot = Guid.NewGuid();
        var shotReq = Guid.NewGuid();
        var edges = new List<ImpactEdge>
        {
            new(Guid.NewGuid(), RelationTypes.Requires, scene, req, ObjectType.Scene, ObjectType.Requirement),
            new(Guid.NewGuid(), RelationTypes.CoveredBy, scene, shot, ObjectType.Scene, ObjectType.Shot),
            new(Guid.NewGuid(), RelationTypes.Requires, shot, shotReq, ObjectType.Shot, ObjectType.Requirement),
        };
        var analyzer = new ImpactAnalyzer(DefaultImpactRules.All);
        var report = await analyzer.AnalyzeAsync(
            new Dictionary<Guid, ObjectType> { [scene] = ObjectType.Scene },
            new HashSet<string> { "heading", "setting", "timeOfDay" },
            (frontier, _) => Task.FromResult<IReadOnlyList<ImpactEdge>>(edges.Where(e => frontier.Contains(e.SourceId) || frontier.Contains(e.TargetId)).ToList()));

        var byId = report.Impacted.ToDictionary(i => i.ObjectId);
        Assert.Equal(ImpactClass.DefinitelyStale, byId[req].Class);
        Assert.Equal("scene.requires", byId[req].Path.Single().RuleId);
        Assert.Equal(ImpactClass.DefinitelyStale, byId[shot].Class);
        Assert.Equal(ImpactClass.PotentiallyAffected, byId[shotReq].Class);
        Assert.Equal(2, byId[shotReq].Depth);
        Assert.Equal(2, byId[shotReq].Path.Count);
    }

    [Fact]
    public async Task Dialogue_only_change_does_not_escalate_setting_rules()
    {
        var scene = Guid.NewGuid();
        var req = Guid.NewGuid();
        var analyzer = new ImpactAnalyzer(DefaultImpactRules.All);
        var report = await analyzer.AnalyzeAsync(
            new Dictionary<Guid, ObjectType> { [scene] = ObjectType.Scene },
            new HashSet<string> { "blocks" },
            (_, _) => Task.FromResult<IReadOnlyList<ImpactEdge>>([new(Guid.NewGuid(), RelationTypes.Requires, scene, req, ObjectType.Scene, ObjectType.Requirement)]));
        Assert.Equal(ImpactClass.PotentiallyAffected, report.Impacted.Single().Class);
    }

    [Fact]
    public async Task Traversal_is_bounded_and_visits_each_node_once()
    {
        // A cycle of CAUSES edges must terminate.
        var a = Guid.NewGuid(); var b = Guid.NewGuid(); var c = Guid.NewGuid();
        var edges = new List<ImpactEdge>
        {
            new(Guid.NewGuid(), RelationTypes.Causes, a, b, ObjectType.StoryEvent, ObjectType.StoryEvent),
            new(Guid.NewGuid(), RelationTypes.Causes, b, c, ObjectType.StoryEvent, ObjectType.StoryEvent),
            new(Guid.NewGuid(), RelationTypes.Causes, c, a, ObjectType.StoryEvent, ObjectType.StoryEvent),
        };
        var report = await new ImpactAnalyzer(DefaultImpactRules.All).AnalyzeAsync(
            new Dictionary<Guid, ObjectType> { [a] = ObjectType.StoryEvent }, new HashSet<string>(),
            (f, _) => Task.FromResult<IReadOnlyList<ImpactEdge>>(edges.Where(e => f.Contains(e.SourceId) || f.Contains(e.TargetId)).ToList()), maxDepth: 10);
        Assert.Equal(2, report.Impacted.Count);
        Assert.DoesNotContain(report.Impacted, i => i.ObjectId == a);
    }
}
