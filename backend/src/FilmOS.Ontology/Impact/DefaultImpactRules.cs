using FilmOS.Ontology.Kernel;
using FilmOS.Ontology.Relations;

namespace FilmOS.Ontology.Impact;

/// <summary>Initial rule mapping. Rules are data so that productions can tune them later (spec §18).</summary>
public static class DefaultImpactRules
{
    /// <summary>Synthetic edge type for NarrativeItem → Scene placements (stored as columns, not relations).</summary>
    public const string Places = "PLACES";

    private static readonly HashSet<string> SettingFields = ["heading", "setting", "location", "timeOfDay"];
    private static readonly HashSet<string> ContentFields = ["blocks", "characters", "heading", "setting", "location", "timeOfDay"];

    public static readonly IReadOnlyList<ImpactRule> All =
    [
        new("scene.requires", ObjectType.Scene, RelationTypes.Requires, TraversalDirection.Outgoing,
            ImpactClass.DefinitelyStale, 0.9, "Scene setting changed; location, lighting and access assumptions need review.",
            SettingFields, ImpactClass.PotentiallyAffected),
        new("scene.coveredBy", ObjectType.Scene, RelationTypes.CoveredBy, TraversalDirection.Outgoing,
            ImpactClass.DefinitelyStale, 0.85, "Planned coverage was designed for the previous scene content.",
            ContentFields, ImpactClass.PotentiallyAffected),
        new("scene.features", ObjectType.Scene, RelationTypes.Features, TraversalDirection.Outgoing,
            ImpactClass.PotentiallyAffected, 0.6, "Character participation may have changed; check casting availability.",
            new HashSet<string> { "characters", "blocks" }, ImpactClass.Informational),
        new("scene.depicts", ObjectType.Scene, RelationTypes.Depicts, TraversalDirection.Outgoing,
            ImpactClass.Informational, 0.5, "The dramatization changed; story facts are unchanged unless edited."),
        new("scene.occurrence", ObjectType.Scene, RelationTypes.Depicts, TraversalDirection.Incoming,
            ImpactClass.PotentiallyAffected, 0.7, "Narrative occurrence or shot depicting this scene may be outdated."),
        new("scene.placement", ObjectType.Scene, Places, TraversalDirection.Incoming,
            ImpactClass.Informational, 0.9, "Placed in a narrative version; runtime and ordering notes may need review."),
        new("scene.lineage", ObjectType.Scene, RelationTypes.SplitFrom, TraversalDirection.Incoming,
            ImpactClass.PotentiallyAffected, 0.7, "Split/merge lineage partner may need the same change."),
        new("shot.requires", ObjectType.Shot, RelationTypes.Requires, TraversalDirection.Outgoing,
            ImpactClass.PotentiallyAffected, 0.8, "Shot requirement depends on a changed shot."),
        new("shot.clip", ObjectType.Shot, RelationTypes.Depicts, TraversalDirection.Incoming,
            ImpactClass.PotentiallyAffected, 0.6, "Editorial placeholder references a changed shot."),
        new("event.precedes", ObjectType.StoryEvent, RelationTypes.Precedes, TraversalDirection.Outgoing,
            ImpactClass.Informational, 0.5, "Later event in fictional chronology."),
        new("event.causes", ObjectType.StoryEvent, RelationTypes.Causes, TraversalDirection.Outgoing,
            ImpactClass.PotentiallyAffected, 0.6, "Causally dependent event may no longer follow."),
        new("event.depictedBy", ObjectType.StoryEvent, RelationTypes.Depicts, TraversalDirection.Incoming,
            ImpactClass.PotentiallyAffected, 0.75, "Scene dramatizing a changed story event."),
        new("character.appearsIn", ObjectType.Character, RelationTypes.Features, TraversalDirection.Incoming,
            ImpactClass.PotentiallyAffected, 0.6, "Scene featuring a changed character."),
        new("setup.payoff", ObjectType.Scene, RelationTypes.Foreshadows, TraversalDirection.Outgoing,
            ImpactClass.PotentiallyAffected, 0.6, "Payoff of a changed setup."),
        new("payoff.setup", ObjectType.Scene, RelationTypes.Resolves, TraversalDirection.Outgoing,
            ImpactClass.PotentiallyAffected, 0.6, "Setup resolved by a changed scene."),
    ];
}
