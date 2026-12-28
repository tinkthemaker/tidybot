namespace AutocleanerBot.Core;

public enum DockCandidateKind
{
    AssignedHome = 0,
    DockPad = 1,
    PoweredCorner = 2,
    SafeAreaCell = 3
}

public readonly record struct DockCandidate(
    int X,
    int Z,
    int Floor,
    DockCandidateKind Kind,
    bool InRequiredArea,
    bool IsPowered,
    int DistanceSq);

public static class DockScoring
{
    /// <summary>
    /// Selects the best dock/shelter candidate while strictly enforcing Allowed/Shelter Area membership.
    /// Priority: AssignedHome &gt; DockPad &gt; PoweredCorner &gt; SafeAreaCell, then powered, then nearest.
    /// </summary>
    public static DockCandidate? SelectBest(IEnumerable<DockCandidate> candidates, bool requireArea)
    {
        DockCandidate? best = null;
        int bestScore = int.MaxValue;

        foreach (DockCandidate candidate in candidates)
        {
            if (requireArea && !candidate.InRequiredArea)
            {
                continue;
            }

            int score = Score(candidate);
            if (score < bestScore || (score == bestScore && best.HasValue && candidate.DistanceSq < best.Value.DistanceSq))
            {
                bestScore = score;
                best = candidate;
            }
        }

        return best;
    }

    private static int Score(DockCandidate c)
    {
        int kindRank = (int)c.Kind * 10;
        int areaPenalty = c.InRequiredArea ? 0 : 100;
        int powerPenalty = c.IsPowered ? 0 : 5;
        return areaPenalty + kindRank + powerPenalty;
    }
}
