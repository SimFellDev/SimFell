using FellowshipSim.Core.Customization.Gems;
using FellowshipSim.Core.Heroes.Helena.Abilities;

namespace FellowshipSim.Core.Heroes.Helena.Talents;

/// <summary>
/// Talent 641: "Each time you use Shield Throw, Shield Slam, Shockwave, and Shields Up, you gain 3.0% increased Armor for 3
/// seconds, stacking up to 10 times. Upon expiration, 1 stack is lost. Your Shield Slam deals additional damage to all
/// targets hit equal to 10% of your total Armor value." The buff is effect 3096; game data
/// Helena.Talent.IncreasedArmorFromAbilities.MeleeCleave.AdditionalDamageBasedOnArmor 0.1. Shield Slam's add is 10% of
/// Helena's Armor.
/// </summary>
public partial class GleamingShield : Talent
{
    public const int BuffEffectId = 3096;

    /// <summary>
    /// The buff of the bound hero: each stack adds 0.03 of the Armor attribute's base value (effect 3096, Armor Additive by
    /// SetByCaller of <c>GetFloatAttributeBase(Armor)</c> × 0.03, set at the first application,
    /// <c>GA_Warmaster_Passive_Talent_IncreasedArmorFromAbilities</c> ubergraph 429 to 693). The base value is the gear's
    /// Armor: Stoic's Teachings is an Additive modifier of effects 1923 and 1924, outside it. An Additive term comes before
    /// the Multiplicitive ones, so The Oak's 1.25 multiplies it. In exact replay Helena's hits with the Armor flag at 10 stacks
    /// read the log's at (gear + 0.3 × gear + Stoic's) × The Oak: with The Oak and no Stoic's (Prvc4XmbdHBaVRKy fight 12,
    /// X82J6bGRNBracxLg fight 7), with The Oak and Stoic's 120 (mThk4v1f8WGbBd7Q fight 1, YFXWfABdbaMRPV6Q fight 6), without
    /// either (HrNZ6wQfFKGxybDR fight 1, XQHxvNmwRp8TcMJG fight 3).
    /// </summary>
    public AuraDef Buff { get; private set; } = BuffOf(0.0);

    /// <summary>
    /// The buff's Armor a stack from the bound build (<see cref="Helena.FinalizeBuild"/>): 0.03 × (the Armor base −
    /// Stoic's Teachings of the Diamond gems).
    /// </summary>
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
