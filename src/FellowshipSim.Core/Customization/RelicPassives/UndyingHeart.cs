namespace FellowshipSim.Core.Customization.RelicPassives;

public partial class UndyingHeart : RelicPassive
{
    public const int EffectId = 3270;
    public static readonly ProcKey ProcKey = ProcKey.Of("undying_heart");

    public static readonly AuraDef Buff = AuraDef.Tuned(t => AuraDef.Effect("Dark Prophecy", EffectId, t.Of<Tuning>().BuffDuration,
        modifiers: StatModifier.Add(StatType.Haste, t.Of<Tuning>().HasteBonus)) with { IsProc = true });

    public override int Id => RelicPassiveId;
    public override string Name => RelicPassiveName;
    public override IReadOnlyList<RelicItem> Items => RelicPassiveItems;

    public override void Bind(Hero hero)
    {
        var rppm = new RealPpm(ProcKey, Tuned.RelicPassiveProcsPerMinute, usesHaste: false);
        hero.OnCastCompleted += (_, _, now) =>
        {
            if (hero.SimContext is { } ctx && rppm.Roll(hero, ctx)) hero.Auras.Apply(Buff, now);
        };
    }
}
