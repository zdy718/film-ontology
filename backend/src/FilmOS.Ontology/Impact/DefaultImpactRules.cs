using FilmOS.Ontology.Kernel;
using FilmOS.Ontology.Relations;

namespace FilmOS.Ontology.Impact;

/// <summary>Initial rule mapping. Rules are data so that productions can tune them later (spec §18).</summary>
public static class DefaultImpactRules
{
    /// <summary>Synthetic edge type for NarrativeItem → Scene placements (stored as columns, not relations).</summary>
    public const string Places = "PLACES";

    /// <summary>Synthetic edge type for EditorialClip → Scene/Shot references (stored as columns, not relations).</summary>
    public const string ClipUses = "CLIP_USES";

    private static readonly HashSet<string> SettingFields = ["heading", "setting", "location", "timeOfDay", "status"];
    private static readonly HashSet<string> ContentFields = ["blocks", "characters", "heading", "setting", "location", "timeOfDay", "status"];

    public static readonly IReadOnlyList<ImpactRule> All =
    [
        new("scene.requires", ObjectType.Scene, RelationTypes.Requires, TraversalDirection.Outgoing,
            ImpactClass.DefinitelyStale, 0.9, "Scene setting or status changed; location, lighting and access assumptions need review.",
            SettingFields, ImpactClass.PotentiallyAffected),
        new("scene.coveredBy", ObjectType.Scene, RelationTypes.CoveredBy, TraversalDirection.Outgoing,
            ImpactClass.DefinitelyStale, 0.85, "Planned coverage was designed for the previous scene content.",
            ContentFields, ImpactClass.PotentiallyAffected),
        new("scene.features", ObjectType.Scene, RelationTypes.Features, TraversalDirection.Outgoing,
            ImpactClass.PotentiallyAffected, 0.6, "Character participation may have changed; check casting availability.",
            new HashSet<string> { "characters", "blocks", "status" }, ImpactClass.Informational),
        new("scene.depicts", ObjectType.Scene, RelationTypes.Depicts, TraversalDirection.Outgoing,
            ImpactClass.Informational, 0.5, "The dramatization changed; story facts are unchanged unless edited."),
        new("scene.clip", ObjectType.Scene, ClipUses, TraversalDirection.Incoming,
            ImpactClass.PotentiallyAffected, 0.7, "Editorial clip in PreCut references this scene."),
        new("scene.placement", ObjectType.Scene, Places, TraversalDirection.Incoming,
            ImpactClass.Informational, 0.9, "Placed in a narrative version; runtime and ordering notes may need review."),
        new("scene.lineage", ObjectType.Scene, RelationTypes.SplitFrom, TraversalDirection.Incoming,
            ImpactClass.PotentiallyAffected, 0.7, "Split/merge lineage partner may need the same change."),
        new("shot.requires", ObjectType.Shot, RelationTypes.Requires, TraversalDirection.Outgoing,
            ImpactClass.PotentiallyAffected, 0.8, "Shot requirement depends on a changed shot."),
        new("shot.clip", ObjectType.Shot, ClipUses, TraversalDirection.Incoming,
            ImpactClass.PotentiallyAffected, 0.75, "Editorial clip in PreCut references a changed shot."),
        new("requirement.fulfilledBy", ObjectType.Requirement, RelationTypes.FulfilledBy, TraversalDirection.Outgoing,
            ImpactClass.PotentiallyAffected, 0.75, "Allocated resource was booked for the previous requirement."),
        new("requirement.requiredBy", ObjectType.Requirement, RelationTypes.Requires, TraversalDirection.Incoming,
            ImpactClass.PotentiallyAffected, 0.75, "Scene or shot depends on this requirement."),
        new("resource.fulfills", ObjectType.Resource, RelationTypes.FulfilledBy, TraversalDirection.Incoming,
            ImpactClass.DefinitelyStale, 0.85, "Requirement relies on a changed or unavailable resource."),
        new("resource.plays", ObjectType.Resource, RelationTypes.Plays, TraversalDirection.Outgoing,
            ImpactClass.PotentiallyAffected, 0.8, "Character cast with this performer may need scheduling review."),
        new("character.playedBy", ObjectType.Character, RelationTypes.Plays, TraversalDirection.Incoming,
            ImpactClass.PotentiallyAffected, 0.7, "Performer's call and contract days may change."),
        new("shot.capturedBy", ObjectType.Shot, RelationTypes.Captures, TraversalDirection.Incoming,
            ImpactClass.DefinitelyStale, 0.8, "Recorded takes were shot against the previous plan; pickups may be needed."),
        new("take.recordedIn", ObjectType.Take, RelationTypes.Records, TraversalDirection.Incoming,
            ImpactClass.Informational, 0.6, "Media recorded for an affected take."),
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
