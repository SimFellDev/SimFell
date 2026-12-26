using FellowshipSim.Core.Customization.Gems;
using FellowshipSim.Core.Heroes.Helena.Abilities;

namespace FellowshipSim.Core.Heroes.Helena.Talents;

public partial class GleamingShield : Talent
{
    public const int BuffEffectId = 3096;

    public const double StackLossLagSeconds = 0.005;

    public AuraDef Buff { get => field ??= BuffOf(0.0); private set; }

    public AuraDef LoggedBuff { get => field ??= BuffOf(0.0) with { Duration = SimTime.Infinite }; private set; }

    internal void SetArmorPerStack(Hero hero)
    {
        var stoics = hero.Gems.OfType<Diamond>().Sum(d => Diamond.StoicsTeachingsArmorAt(d.Power, d));
        hero.RuntimeAuras.Remove(Buff);
        hero.LoggedSituationalAuras.Remove(LoggedBuff);
        Buff = hero.Register(BuffOf(Tuned.AdditionalArmorPerStack * (hero.Stats.Armor - stoics)));
        LoggedBuff = Buff with { Duration = SimTime.Infinite };
        hero.LoggedSituationalAuras.Add(LoggedBuff);
    }

    private AuraDef BuffOf(double armorPerStack) => AuraDef.Effect(TalentName, BuffEffectId, Tuned.TalentDuration, Tuned.MaxStacks,
        StatModifier.Add(StatType.Armor, armorPerStack)) with { ExpiryRemovesOneStack = true, ReapplyKeepsExpiry = true, ExpiryLagSeconds = Tuned.StackLossLagSeconds };

    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero)
    {
        if (hero is not Helena) return;
        if (hero.GetAbility<ShieldSlam>() is { } shieldSlam) shieldSlam.ArmorDamageShare += Tuned.IncreasedArmorFromAbilitiesMeleeCleaveAdditionalDamageBasedOnArmor;
        hero.OnCastCompleted += (ability, _, now) =>
        {
            if (hero.FollowsLog && hero.TakesLoggedHealth) return;
            if (ability is ShieldThrow or ShieldSlam or Shockwave or ShieldsUp) hero.Auras.Apply(Buff, now);
        };
    }
}
