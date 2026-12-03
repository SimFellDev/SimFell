namespace FellowshipSim.Core.Customization.Aspects;

public partial class SapphireAurastone : Aspect
{
    public const int DamageEffectId = 2347;
    public const string DamageName = "Sapphire Aurastone Damage";
    public const double PulseSeconds = 3.0;
    public const double FirstPulseSeconds = 6.0;

    public override int Id => AspectId;
    public override string Name => AspectName;

    public override void Bind(Hero hero)
    {
        double share = ForRank(Constants.DamageAccumulationPercentageByRank);
        int logId = LogIds.Effect(DamageEffectId);
        double stored = 0.0;
        int stone = 0;
        bool active = false;

        void Pulse(SimulationContext ctx, int id)
        {
            if (!active || id != stone) return;
            var struck = stored > 0.0 ? ctx.Outcomes.SelectTargets(logId, ctx.ActiveEnemies, ctx) : [];
            if (struck.Count > 0)
            {
                double each = stored / struck.Count;
                stored = 0.0;
                foreach (var enemy in struck)
                {
                    ctx.ApplyDamage(hero, enemy, each, logId, DamageName, canCrit: false, 0.0, 1.0);
                }
            }
            ctx.Schedule(SimTime.FromSeconds(PulseSeconds), c => Pulse(c, id), DamageName);
        }

        hero.SpiritOfHeroismStarted += ctx =>
        {
            active = true;
            stored = 0.0;
            int id = ++stone;
            ctx.Schedule(SimTime.FromSeconds(FirstPulseSeconds), c => Pulse(c, id), DamageName);
        };
        hero.SpiritOfHeroismEnded += _ => active = false;
        hero.OnDamageDealt += (in dmg) =>
        {
            if (active && dmg.AbilityId != logId) stored += share * dmg.Amount;
        };
    }
}
