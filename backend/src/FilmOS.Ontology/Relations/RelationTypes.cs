using FilmOS.Ontology.Kernel;

namespace FilmOS.Ontology.Relations;

/// <summary>How strongly a temporal or causal relation is asserted (spec §6).</summary>
public enum RelationStrength
{
    /// <summary>Strict: participates in acyclicity checks (PRECEDES).</summary>
    Strict,
    /// <summary>Non-strict: deliberately loose; excluded from cycle detection.</summary>
    NonStrict,
    /// <summary>Deliberately ambiguous, e.g. an unreliable narrator.</summary>
    Ambiguous,
}

public enum RelationStatus
{
    /// <summary>Suggested (AI/import) and awaiting human review.</summary>
    Proposed,
    Asserted,
    Rejected,
    Retired,
}

/// <summary>A registered link type with typed endpoints (spec §16, FR-03).</summary>
public sealed record RelationTypeDefinition(
    string Name,
    string Description,
    IReadOnlySet<ObjectType> SourceTypes,
    IReadOnlySet<ObjectType> TargetTypes,
    bool RequiresAcyclicStrictEdges = false,
    bool AllowSelf = false,
    string? InverseLabel = null)
{
    public bool Accepts(ObjectType source, ObjectType target) =>
        SourceTypes.Contains(source) && TargetTypes.Contains(target);
}

/// <summary>Registry of permitted link types. User-defined types are a later feature (spec §13).</summary>
public static class RelationTypes
{
    public const string Depicts = "DEPICTS";
    public const string Features = "FEATURES";
    public const string Precedes = "PRECEDES";
    public const string Causes = "CAUSES";
    public const string Reveals = "REVEALS";
    public const string Foreshadows = "FORESHADOWS";
    public const string Resolves = "RESOLVES";
    public const string ParticipatesIn = "PARTICIPATES_IN";
    public const string SetIn = "SET_IN";
    public const string ElaboratesTo = "ELABORATES_TO";
    public const string RelatesTo = "RELATES_TO";
    public const string BelongsTo = "BELONGS_TO";
    public const string Requires = "REQUIRES";
    public const string CoveredBy = "COVERED_BY";
    public const string Supersedes = "SUPERSEDES";
    public const string SplitFrom = "SPLIT_FROM";
    public const string MergedInto = "MERGED_INTO";
    public const string FulfilledBy = "FULFILLED_BY";
    public const string Plays = "PLAYS";
    public const string Captures = "CAPTURES";
    public const string Records = "RECORDS";

    private static HashSet<ObjectType> S(params ObjectType[] t) => [.. t];

    private static readonly ObjectType[] Dramatic =
        [ObjectType.Scene, ObjectType.Beat, ObjectType.NarrativeItem, ObjectType.StoryEvent];

    private static readonly ObjectType[] Anything = Enum.GetValues<ObjectType>();

    public static readonly IReadOnlyDictionary<string, RelationTypeDefinition> All =
        new[]
        {
            new RelationTypeDefinition(Depicts, "A scene dramatizes a story event (many-to-many).",
                S(ObjectType.Scene, ObjectType.NarrativeItem, ObjectType.Shot), S(ObjectType.StoryEvent), InverseLabel: "depicted by"),
            new RelationTypeDefinition(Features, "A scene features a character.",
                S(ObjectType.Scene, ObjectType.Beat, ObjectType.Shot), S(ObjectType.Character), InverseLabel: "appears in"),
            new RelationTypeDefinition(Precedes, "Fictional chronology: source happens before target.",
                S(ObjectType.StoryEvent), S(ObjectType.StoryEvent), RequiresAcyclicStrictEdges: true, InverseLabel: "follows"),
            new RelationTypeDefinition(Causes, "Causal link; implies no temporal order without explicit PRECEDES.",
                S(ObjectType.StoryEvent), S(ObjectType.StoryEvent), InverseLabel: "caused by"),
            new RelationTypeDefinition(Reveals, "An occurrence discloses a knowledge fact to the audience or a character.",
                S(ObjectType.NarrativeItem, ObjectType.Scene, ObjectType.Beat), S(ObjectType.KnowledgeFact), InverseLabel: "revealed by"),
            new RelationTypeDefinition(Foreshadows, "Setup for a later payoff. Intentionally unresolved links are allowed.",
                S(Dramatic), S(Dramatic), InverseLabel: "foreshadowed by"),
            new RelationTypeDefinition(Resolves, "Payoff of an earlier setup.",
                S(Dramatic), S(Dramatic), InverseLabel: "resolved by"),
            new RelationTypeDefinition(ParticipatesIn, "A character takes part in a story event.",
                S(ObjectType.Character), S(ObjectType.StoryEvent), InverseLabel: "participant"),
            new RelationTypeDefinition(SetIn, "Takes place in a fictional location.",
                S(ObjectType.Scene, ObjectType.StoryEvent), S(ObjectType.StoryLocation), InverseLabel: "setting of"),
            new RelationTypeDefinition(ElaboratesTo, "Progressive elaboration: an idea became this object.",
                S(ObjectType.Idea), S(ObjectType.StoryEvent, ObjectType.Scene, ObjectType.Character, ObjectType.Beat, ObjectType.Sequence, ObjectType.StoryLocation),
                InverseLabel: "elaborated from"),
            new RelationTypeDefinition(RelatesTo, "Provisional, untyped note-level connection.",
                S(Anything), S(Anything), InverseLabel: "related to"),
            new RelationTypeDefinition(BelongsTo, "Membership in a sequence or group.",
                S(ObjectType.Scene, ObjectType.NarrativeItem, ObjectType.Idea, ObjectType.StoryEvent, ObjectType.Sequence), S(ObjectType.Sequence),
                RequiresAcyclicStrictEdges: true, InverseLabel: "contains"),
            new RelationTypeDefinition(Requires, "A scene or shot needs a production requirement.",
                S(ObjectType.Scene, ObjectType.Shot), S(ObjectType.Requirement), InverseLabel: "required by"),
            new RelationTypeDefinition(CoveredBy, "A scene is covered by a planned shot.",
                S(ObjectType.Scene), S(ObjectType.Shot), InverseLabel: "covers"),
            new RelationTypeDefinition(Supersedes, "Revision lineage.",
                S(ObjectType.ScreenplayRevision, ObjectType.NarrativeVersion), S(ObjectType.ScreenplayRevision, ObjectType.NarrativeVersion),
                RequiresAcyclicStrictEdges: true, InverseLabel: "superseded by"),
            new RelationTypeDefinition(SplitFrom, "Scene split lineage (spec §36).",
                S(ObjectType.Scene), S(ObjectType.Scene), RequiresAcyclicStrictEdges: true, InverseLabel: "split into"),
            new RelationTypeDefinition(MergedInto, "Scene merge lineage (spec §36).",
                S(ObjectType.Scene), S(ObjectType.Scene), RequiresAcyclicStrictEdges: true, InverseLabel: "merged from"),
            new RelationTypeDefinition(FulfilledBy, "A requirement is met by an allocated resource.",
                S(ObjectType.Requirement), S(ObjectType.Resource), InverseLabel: "fulfils"),
            new RelationTypeDefinition(Plays, "A cast resource (performer) plays a character.",
                S(ObjectType.Resource), S(ObjectType.Character), InverseLabel: "played by"),
            new RelationTypeDefinition(Captures, "A recorded take captures a planned shot.",
                S(ObjectType.Take), S(ObjectType.Shot), InverseLabel: "captured by"),
            new RelationTypeDefinition(Records, "A media asset records a take (or derives from another asset).",
                S(ObjectType.MediaAsset), S(ObjectType.Take, ObjectType.MediaAsset), InverseLabel: "recorded in"),
        }.ToDictionary(d => d.Name, StringComparer.Ordinal);

    public static RelationTypeDefinition Get(string name) =>
        All.TryGetValue(name.Trim().ToUpperInvariant(), out var def)
            ? def
            : throw new DomainValidationException("unknown_relation_type", $"Relation type '{name}' is not registered.")
                .With("allowed", All.Keys.ToArray());

    /// <summary>Validates endpoint types; throws a 422 domain error when invalid.</summary>
    public static RelationTypeDefinition ValidateEndpoints(string name, ObjectType source, ObjectType target, bool selfLink)
    {
        var def = Get(name);
        if (selfLink && !def.AllowSelf)
            throw new DomainValidationException("self_relation", $"{def.Name} cannot link an object to itself.");
        if (!def.Accepts(source, target))
            throw new DomainValidationException("invalid_endpoints",
                    $"{def.Name} does not accept {source} → {target}.")
                .With("allowedSources", def.SourceTypes.Select(t => t.ToString()).ToArray())
                .With("allowedTargets", def.TargetTypes.Select(t => t.ToString()).ToArray());
        return def;
    }
}
