namespace FellowshipSim.Core.Heroes.Helena.Talents;

public partial class Defiance : Talent
{
    public const int BuffEffectId = 3094;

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
            if (hero.FollowsLog) return;
            var health = ctx.HeroMember.Health;
            bool below = health.Max > 0 && health.Current < HealthThreshold * health.Max;
            bool up = hero.Auras.HasAura(Buff, ctx.CurrentTime);
            if (below && !up) hero.Auras.Apply(Buff, ctx.CurrentTime);
            else if (!below && up) hero.Auras.Remove(Buff, ctx.CurrentTime);
        };
    }
}
