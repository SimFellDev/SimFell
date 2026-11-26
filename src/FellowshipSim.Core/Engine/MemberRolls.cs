namespace FellowshipSim.Core.Engine;

/// <summary>
/// The members of an area heal in a sim (<see cref="IOutcomeSource.SelectMembers"/>), on a fight's
/// <see cref="SimulationContext.PartyRng"/>, so the hero's damage rolls on <see cref="SimulationContext.Rng"/> are the same with
/// and without its area heals.
/// </summary>
public static class MemberRolls
{
    /// <summary>
    /// The living members of <paramref name="candidates"/> an area heal with a mean of <paramref name="members"/> members heals:
    /// the whole part of <paramref name="members"/>, and one more at a roll under its fraction, each a living candidate drawn at
    /// random. With as many living candidates as that count or fewer, every living candidate, and no roll for the draw.
    /// </summary>
    public static IReadOnlyList<PartyMember> Select(SimulationRng rng, IReadOnlyList<PartyMember> candidates, double members)
    {
        var living = new List<PartyMember>(candidates.Count);
        for (int i = 0; i < candidates.Count; i++)
        {
            if (!candidates[i].Health.IsDead) living.Add(candidates[i]);
        }
        if (members <= 0.0 || living.Count == 0) return [];
        int count = (int)Math.Floor(members);
        double fraction = members - count;
        if (count >= living.Count) return living;
        if (fraction > 0.0 && rng.Roll(fraction)) count++;
        if (count >= living.Count) return living;
        // A partial Fisher-Yates shuffle: the first count places are a draw of count members without repeats.
        for (int i = 0; i < count; i++)
        {
            int j = i + (int)(rng.NextDouble() * (living.Count - i));
            if (j >= living.Count) j = living.Count - 1;
            (living[i], living[j]) = (living[j], living[i]);
        }
        living.RemoveRange(count, living.Count - count);
        return living;
    }
}
