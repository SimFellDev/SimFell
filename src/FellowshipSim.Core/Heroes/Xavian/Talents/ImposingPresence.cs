using FellowshipSim.Core.Heroes.Xavian.Abilities;

namespace FellowshipSim.Core.Heroes.Xavian.Talents;

public partial class ImposingPresence : Talent
{
    public const int DebuffEffectId = 2657;

    public static readonly AuraDef Debuff = AuraDef.Tuned(t => AuraDef.Effect(TalentName, DebuffEffectId,
        modifiers: StatModifier.More(StatType.AttackSpeed, t.Of<Tuning>().DroppedPulseAoeTalentDroppedPulseAoeDebuffsTargetsAttackSpeedScaler)));

    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero)
    {
        if (hero.GetAbility<ShiningHalo>() is not { } halo) return;
        halo.Placed += Impose;
        halo.Pulsed += (ctx, _) => Impose(ctx);
        halo.Ended += Lift;
    }

    private static void Impose(SimulationContext ctx)
    {
        foreach (var enemy in ctx.ActiveEnemies) enemy.ApplyDebuff(Debuff, ctx.CurrentTime);
    }

    private static void Lift(SimulationContext ctx)
    {
        foreach (var enemy in ctx.AllEnemies) enemy.Auras.Remove(Debuff, ctx.CurrentTime);
    }
}
