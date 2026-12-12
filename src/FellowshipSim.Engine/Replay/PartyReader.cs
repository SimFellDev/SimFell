using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Engine;
using FellowshipSim.Core.Import;

namespace FellowshipSim.Engine.Replay;

public static class PartyReader
{
    public const int MinClassHits = 200;

    public const int MinSustainHits = 200;

    private const int ShareDigits = 4;

    public static IReadOnlyList<PartyMemberLine> FromFight(ReadOnlyMemory<byte> wholeFight, int playerId)
    {
        var party = FightParty.Read(wholeFight);
        if (party.Members.All(m => m.ActorId != playerId)) throw new ArgumentException($"The fight has no player with actor ID {playerId}.");
        return Lines(wholeFight, party, playerId);
    }

    private static IReadOnlyList<PartyMemberLine> Lines(ReadOnlyMemory<byte> wholeFight, FightParty party, int playerId)
    {
        var others = party.Members.Where(m => m.ActorId != playerId).ToList();
        var self = party.Members.Single(m => m.ActorId == playerId);
        if (GameHeroData.ByName(self.Hero)?.Role != Role.Healer || !PatternReader.HasDamageScale(wholeFight)) return [.. others.Select(Line)];
        var levels = PartyLevels.Read(wholeFight, playerId, MemberDamageTakenAuras.All).Members.ToDictionary(m => m.ActorId);
        return [.. others.Select(m => WithTerms(Line(m), levels[m.ActorId]))];
    }

    private static PartyMemberLine WithTerms(PartyMemberLine line, MemberLevels member)
    {
        double? sustain = member.HitCount >= MinSustainHits && member.BeforeAbsorbs > 0 && member.Answered / member.BeforeAbsorbs is >= 0 and <= 1 and var answered
            ? Math.Round(answered, ShareDigits) : null;
        if (line.Role != Role.Tank || TankMemberShares.For(GameHeroData.ByName(member.Hero)) is not { } hero) return line with { Sustain = sustain };
        double Share(DamageTakenClass damageClass, double fallback) => member.LandedOutside[(int)damageClass] >= MinClassHits && member.UnmitigatedOutside[(int)damageClass] > 0
            ? Math.Round(member.BeforeAbsorbsOutside[(int)damageClass] / member.UnmitigatedOutside[(int)damageClass], ShareDigits) : fallback;
        var shares = new DamageTakenShares(Share(DamageTakenClass.PhysicalAutoAttack, hero.PhysicalAutoAttack), Share(DamageTakenClass.Physical, hero.Physical), Share(DamageTakenClass.Magic, hero.Magic));
        return line with { DamageTaken = shares == hero ? null : shares, Sustain = sustain };
    }

    public static IReadOnlyList<PartyMemberLine> FromFight(ReadOnlyMemory<byte> wholeFight, string player)
    {
        var party = FightParty.Read(wholeFight);
        var self = party.Members.FirstOrDefault(m => m.Name.Equals(player, StringComparison.OrdinalIgnoreCase))
            ?? throw new ArgumentException($"The fight has no player named {player}.");
        return Lines(wholeFight, party, self.ActorId);
    }

    private static PartyMemberLine Line(FightPartyMember member)
    {
        var record = GameHeroData.ByName(member.Hero) ?? throw new ArgumentException($"{member.Name}'s hero {member.Hero} has no hero record.");
        if (!member.HasCombatantInfo)
            return new PartyMemberLine(member.Name, record.Role, record.Name, member.MaxHealth > record.BaseHealth ? StaminaOf(member, record) : null);
        return new PartyMemberLine(member.Name, record.Role, record.Name, StaminaOf(member, record), member.Armor, PrimaryStat: member.PrimaryStat,
            CritRating: member.CritRating, HasteRating: member.HasteRating, ExpertiseRating: member.ExpertiseRating, SpiritRating: member.SpiritRating);
    }

    public static double StaminaOf(FightPartyMember member, GameHeroRecord record) =>
        member.MaxHealth > record.BaseHealth && record.StaminaToMaxHealthMultiplier > 0
            ? Math.Round((member.MaxHealth / StatBlock.InstanceMaxHealthMultiplier - record.BaseHealth) / record.StaminaToMaxHealthMultiplier)
            : member.Stamina;
}
