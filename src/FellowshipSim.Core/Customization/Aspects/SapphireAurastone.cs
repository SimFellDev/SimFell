namespace FellowshipSim.Core.Customization.Aspects;

public partial class SapphireAurastone : Aspect
{
    public const int DamageEffectId = 2347;
    public const string DamageName = "Sapphire Aurastone Damage";
    private static readonly TallyName DamageTallyName = TallyName.Of(DamageName);
    public const double PulseSeconds = 3.0;
    public const double FirstPulseSeconds = 6.0;

    public override int Id => AspectId;
    public override string Name => AspectName;

    public override void Bind(Hero hero)
    {
        var share = ForRank(Tuned.DamageAccumulationPercentageByRank);
        var logId = LogIds.Effect(DamageEffectId);
        var stored = 0.0;
        var stone = 0;
        var active = false;

        void Pulse(SimulationContext ctx, int id)
        {
            if (!active || id != stone) return;
            var struck = stored > 0.0 ? ctx.Outcomes.SelectTargets(logId, ctx.ActiveEnemies, ctx) : [];
            if (struck.Count > 0)
            {
                var each = stored / struck.Count;
                stored = 0.0;
                foreach (var enemy in struck)
                {
                    ctx.ApplyDamage(hero, enemy, each, logId, DamageTallyName, canCrit: false, 0.0, 1.0);
                }
            }
            ctx.Schedule(SimTime.FromSeconds(Tuned.PulseSeconds), c => Pulse(c, id), DamageName);
        }

        hero.SpiritOfHeroismStarted += ctx =>
        {
            active = true;
            stored = 0.0;
            var id = ++stone;
            ctx.Schedule(SimTime.FromSeconds(Tuned.FirstPulseSeconds), c => Pulse(c, id), DamageName);
        };
        hero.SpiritOfHeroismEnded += _ => active = false;
        hero.OnDamageDealt += (in dmg) =>
        {
            if (active && dmg.AbilityId != logId) stored += share * dmg.Amount;
        };
    }
}
