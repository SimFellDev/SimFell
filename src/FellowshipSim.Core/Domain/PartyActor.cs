namespace FellowshipSim.Core.Domain;

/// <summary>
/// A party member other than the hero: its name, Stamina, Armor and hero record from its <see cref="PartyMemberSpec"/>.
/// It casts nothing.
/// </summary>
public sealed class PartyActor : Actor
{
    public PartyActor(PartyMemberSpec spec, GameHeroRecord record)
    {
        Name = spec.Name;
        Stats = new StatBlock { Record = record, Stamina = spec.Stamina, Armor = spec.Armor };
    }
}
