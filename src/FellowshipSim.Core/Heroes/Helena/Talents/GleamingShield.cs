using FellowshipSim.Core.Customization.Gems;
using FellowshipSim.Core.Heroes.Helena.Abilities;

namespace FellowshipSim.Core.Heroes.Helena.Talents;

public partial class GleamingShield : Talent
{
    public const int BuffEffectId = 3096;

    public AuraDef Buff { get; private set; } = BuffOf(0.0);

    internal void SetArmorPerStack(Hero hero)
    {
        double stoics = hero.Gems.OfType<Diamond>().Sum(d => Diamond.StoicsTeachingsArmorAt(d.Power));
        hero.RuntimeAuras.Remove(Buff);
        Buff = hero.Register(BuffOf(Constants.AdditionalArmorPerStack * (hero.Stats.Armor - stoics)));
    }

    private static AuraDef BuffOf(double armorPerStack) => AuraDef.Effect(TalentName, BuffEffectId, TalentDuration, Constants.MaxStacks,
        StatModifier.Add(StatType.Armor, armorPerStack)) with { ExpiryRemovesOneStack = true };

    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero)
    {
        if (hero is not Helena) return;
        if (hero.GetAbility<ShieldSlam>() is { } shieldSlam) shieldSlam.ArmorDamageShare += Constants.IncreasedArmorFromAbilitiesMeleeCleaveAdditionalDamageBasedOnArmor;
        hero.OnCastCompleted += (ability, _, now) =>
        {
            if (ability is ShieldThrow or ShieldSlam or Shockwave or ShieldsUp) hero.Auras.Apply(Buff, now);
        };
    }
}
