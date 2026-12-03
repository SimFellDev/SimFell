namespace FellowshipSim.Core.Engine;

public static class MemberRolls
{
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
