namespace FellowshipSim.Core.Domain;

public sealed class PartyActor : Actor
{
    public PartyActor(PartyMemberSpec spec, GameHeroRecord record)
    {
        Name = spec.Name;
        Role = spec.Role;
        Stats = new StatBlock
        {
            BaseHealth = record.BaseHealth,
            StaminaToMaxHealth = record.StaminaToMaxHealthMultiplier,
            Stamina = spec.Stamina,
            Armor = spec.Armor,
            PrimaryStat = spec.PrimaryStat,
            CritRating = spec.CritRating,
            HasteRating = spec.HasteRating,
            ExpertiseRating = spec.ExpertiseRating,
            SpiritRating = spec.SpiritRating,
        };
    }

    public Role Role { get; }
}
