using FilmOS.Integrations.Fountain;

namespace FilmOS.Integrations.Identity;

public sealed record ExistingScene(
    Guid Id,
    string? Heading,
    string? Fingerprint,
    IReadOnlyList<string> Characters,
    string? PreviousHeading,
    string? NextHeading,
    string ContentText,
    bool Retired);

public sealed record IncomingScene(
    int Ordinal,
    string Heading,
    string Fingerprint,
    IReadOnlyList<string> Characters,
    Guid? MarkerId,
    Guid? ManifestId,
    string? PreviousHeading,
    string? NextHeading,
    string ContentText,
    Guid? RepeatOfId = null);

public enum MatchKind
{
    /// <summary>Matched to an existing canonical scene by explicit or exact evidence.</summary>
    Matched,
    /// <summary>Needs human confirmation: a reconciliation case.</summary>
    Ambiguous,
    /// <summary>No plausible candidate: create a new canonical scene.</summary>
    New,
}

public sealed record MatchCandidate(Guid SceneId, double Score, IReadOnlyList<string> Evidence);

public sealed record MatchDecision(int Ordinal, MatchKind Kind, Guid? SceneId, string Method, IReadOnlyList<MatchCandidate> Candidates, string? Reason = null);

/// <summary>
/// Conservative identity reconciliation (spec §36, ADR-0008):
/// marker → manifest → exact fingerprint → ranked candidates (never auto-merged) → new.
/// </summary>
public static class SceneMatcher
{
    public const string Version = "filmos-scene-matcher/0.1.0";
    public const double CandidateThreshold = 0.35;

    public static IReadOnlyList<MatchDecision> Match(IReadOnlyList<IncomingScene> incoming, IReadOnlyList<ExistingScene> existing)
    {
        var byId = existing.ToDictionary(e => e.Id);
        var claimed = new HashSet<Guid>();
        var decisions = new MatchDecision?[incoming.Count];

        // Pass 1: explicit identifiers, which are the strongest evidence.
        for (var i = 0; i < incoming.Count; i++)
        {
            var s = incoming[i];
            foreach (var (id, method) in new[] { (s.MarkerId, "marker"), (s.ManifestId, "manifest") })
            {
                if (id is not { } sid || !byId.ContainsKey(sid)) continue;
                if (claimed.Add(sid))
                {
                    decisions[i] = new MatchDecision(s.Ordinal, MatchKind.Matched, sid, method, []);
                }
                else
                {
                    // Two incoming scenes claim one identity: likely a split or a copy-paste. A human decides.
                    decisions[i] = new MatchDecision(s.Ordinal, MatchKind.Ambiguous, null, method,
                        [new MatchCandidate(sid, 1.0, [$"duplicate {method} id; possible scene split"])],
                        "Another scene in this file already carries the same identity marker.");
                }
                break;
            }
        }

        // Pass 1b: explicit repeated occurrences of a scene already present (e.g. teaser + full scene).
        for (var i = 0; i < incoming.Count; i++)
        {
            if (decisions[i] is not null || incoming[i].RepeatOfId is not { } rid || !byId.ContainsKey(rid)) continue;
            decisions[i] = new MatchDecision(incoming[i].Ordinal, MatchKind.Matched, rid, "repeat", []);
        }

        // Pass 2: exact content fingerprints (unique only).
        var fpIndex = existing.Where(e => e.Fingerprint is not null && !e.Retired)
            .GroupBy(e => e.Fingerprint!).ToDictionary(g => g.Key, g => g.Select(x => x.Id).ToList());
        for (var i = 0; i < incoming.Count; i++)
        {
            if (decisions[i] is not null) continue;
            var s = incoming[i];
            if (!fpIndex.TryGetValue(s.Fingerprint, out var ids)) continue;
            var free = ids.Where(id => !claimed.Contains(id)).ToList();
            if (free.Count == 1 && ids.Count == 1)
            {
                claimed.Add(free[0]);
                decisions[i] = new MatchDecision(s.Ordinal, MatchKind.Matched, free[0], "fingerprint", []);
            }
            else if (free.Count >= 1)
            {
                decisions[i] = new MatchDecision(s.Ordinal, MatchKind.Ambiguous, null, "fingerprint",
                    free.Select(id => new MatchCandidate(id, 0.95, ["identical content shared by several scenes"])).ToList(),
                    "Identical content matches more than one existing scene.");
            }
        }

        // Pass 3: ranked candidates on contextual features. Never auto-merge.
        for (var i = 0; i < incoming.Count; i++)
        {
            if (decisions[i] is not null) continue;
            var s = incoming[i];
            var candidates = existing
                .Where(e => !claimed.Contains(e.Id) && !e.Retired)
                .Select(e => Score(s, e))
                .Where(c => c.Score >= CandidateThreshold)
                .OrderByDescending(c => c.Score)
                .Take(5)
                .ToList();
            decisions[i] = candidates.Count == 0
                ? new MatchDecision(s.Ordinal, MatchKind.New, null, "none", [])
                : new MatchDecision(s.Ordinal, MatchKind.Ambiguous, null, "contextual", candidates,
                    "Similar scene found, but the evidence is not conclusive. Please confirm.");
        }

        return decisions.Select(d => d!).ToList();
    }

    public static MatchCandidate Score(IncomingScene s, ExistingScene e)
    {
        var evidence = new List<string>();
        double score = 0;
        var inHeading = SceneExtractor.NormalizeHeading(s.Heading);
        var exHeading = e.Heading is null ? "" : SceneExtractor.NormalizeHeading(e.Heading);
        if (inHeading == exHeading && inHeading.Length > 0)
        {
            score += 0.3;
            evidence.Add("same heading");
        }
        else
        {
            var a = SceneExtractor.ParseHeading(s.Heading).Location?.ToUpperInvariant();
            var b = e.Heading is null ? null : SceneExtractor.ParseHeading(e.Heading).Location?.ToUpperInvariant();
            if (a is not null && a == b) { score += 0.15; evidence.Add("same location"); }
        }

        var charSim = Jaccard(s.Characters, e.Characters);
        if (charSim > 0) { score += 0.15 * charSim; evidence.Add($"characters {charSim:P0}"); }

        if (s.PreviousHeading is not null && e.PreviousHeading is not null &&
            SceneExtractor.NormalizeHeading(s.PreviousHeading) == SceneExtractor.NormalizeHeading(e.PreviousHeading))
        { score += 0.05; evidence.Add("same preceding scene"); }
        if (s.NextHeading is not null && e.NextHeading is not null &&
            SceneExtractor.NormalizeHeading(s.NextHeading) == SceneExtractor.NormalizeHeading(e.NextHeading))
        { score += 0.05; evidence.Add("same following scene"); }

        var textSim = Jaccard(Tokens(s.ContentText), Tokens(e.ContentText));
        if (textSim > 0) { score += 0.45 * textSim; evidence.Add($"content {textSim:P0} similar"); }

        return new MatchCandidate(e.Id, Math.Round(Math.Min(score, 0.99), 3), evidence);
    }

    private static IReadOnlyList<string> Tokens(string text) =>
        text.ToLowerInvariant()
            .Split([' ', '\n', '\t', '.', ',', '!', '?', ';', ':', '"', '(', ')', '-'], StringSplitOptions.RemoveEmptyEntries)
            .Where(t => t.Length > 2)
            .ToList();

    private static double Jaccard(IReadOnlyCollection<string> a, IReadOnlyCollection<string> b)
    {
        if (a.Count == 0 || b.Count == 0) return 0;
        var sa = a.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var sb = b.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var inter = sa.Count(sb.Contains);
        var union = sa.Count + sb.Count - inter;
        return union == 0 ? 0 : (double)inter / union;
    }
}
