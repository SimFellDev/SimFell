namespace FellowshipSim.Core.Heroes.Helena.Talents;

/// <summary>
/// Talent 648: "When you are below 80% health, you gain +5% Block Chance and 20% increased Healing taken." The buff is
/// effect 3094: Block chance + 0.05 (BlockChance Additive) and healing taken × 1.2 (IncomingHealMultiplier Multiplicitive).
/// A situational aura: up all fight in a sim with no change of Helena's health, applied and removed at each crossing of
/// <see cref="HealthThreshold"/> once her health changes, and following the log in a replay.
/// </summary>
public partial class Defiance : Talent
{
    public const int BuffEffectId = 3094;

    /// <summary>The talent's description: "below 80% health". UNVERIFIED: no tuning row has it.</summary>
    public const double HealthThreshold = 0.8;

    public static readonly AuraDef Buff = AuraDef.Effect(TalentName, BuffEffectId,
        modifiers: [StatModifier.Add(StatType.BlockChance, Constants.LowHealthBuffAdditionalBlockChance),
            StatModifier.Increased(StatType.IncomingHealMultiplier, Constants.LowHealthBuffIncomingHealMultiplier)]);

    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero)
    {
        hero.SituationalAuras.Add(Buff);
        hero.OnHealthChanged += (_, ctx) =>
        {
            // A replay takes the aura from the log's events (Hero.FollowsLog).
            if (hero.FollowsLog) return;
            var health = ctx.HeroMember.Health;
            bool below = health.Max > 0 && health.Current < HealthThreshold * health.Max;
            bool up = hero.Auras.HasAura(Buff, ctx.CurrentTime);
            if (below && !up) hero.Auras.Apply(Buff, ctx.CurrentTime);
            else if (!below && up) hero.Auras.Remove(Buff, ctx.CurrentTime);
        };
    }
}
