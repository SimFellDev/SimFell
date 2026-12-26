using FellowshipSim.Core.Heroes.Sylvie.Abilities;

namespace FellowshipSim.Core.Heroes.Sylvie.Talents;

public partial class RowdyRootsap : Talent
{
    public const int DebuffEffectId = 2309;

    public static readonly AuraDef Debuff = AuraDef.Tuned(t => AuraDef.Effect(TalentName, DebuffEffectId, t.Of<EnfeeblingRootsap.Tuning>().TurretChannelDuration,
        modifiers: StatModifier.Divided(StatType.AttackSpeed, t.Of<Tuning>().AttackSpeedDivider)));

    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero)
    {
        if (hero.GetAbility<EnfeeblingRootsap>() is not { } rootsap) return;
        rootsap.Sapped += (ctx, _) =>
        {
            foreach (var enemy in ctx.ActiveEnemies) enemy.ApplyDebuff(Debuff, ctx.CurrentTime);
        };
        hero.OnEnemyDefeated += Defeated;
    }

    private static void Defeated(SimulationContext ctx, EnemyTarget defeated)
    {
        var now = ctx.CurrentTime;
        if (!defeated.Auras.HasAura(EnfeeblingRootsap.Debuff, now)) return;
        foreach (var enemy in ctx.ActiveEnemies)
        {
            if (enemy != defeated && enemy.Auras.HasAura(EnfeeblingRootsap.Debuff, now)) return;
        }
        foreach (var enemy in ctx.AllEnemies) enemy.Auras.Remove(Debuff, now);
    }
}
