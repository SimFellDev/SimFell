namespace FellowshipSim.Core.Customization.RelicPassives;

public partial class DragonboneDice : RelicPassive
{
    public const int BuffEffectId = 3268;
    public static readonly ProcKey ProcKey = ProcKey.Of("dragonbone_dice");

    public static readonly AuraDef Buff = AuraDef.Tuned(t => AuraDef.Effect("Draconic Might", BuffEffectId,
        t.Of<Tuning>().BuffDuration,
        modifiers: StatModifier.More(StatType.PrimaryAttributeMultiplier, t.Of<Tuning>().PowerIncreaseFactor)) with { IsProc = true });

    public override int Id => RelicPassiveId;
    public override string Name => RelicPassiveName;
    public override IReadOnlyList<RelicItem> Items => RelicPassiveItems;

    public override void Bind(Hero hero)
    {
        var rppm = new RealPpm(ProcKey, Tuned.RelicPassiveProcsPerMinute, usesHaste: false, rateScale: now => 1.0 + hero.CritChance(now));
        hero.OnDamageDealt += (in dmg) =>
        {
            if (dmg.IsCrit && dmg.SimContext is { } ctx && rppm.Roll(hero, ctx)) hero.Auras.Apply(Buff, ctx.CurrentTime);
        };
    }
}
