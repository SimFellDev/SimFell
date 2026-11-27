namespace FellowshipSim.Core.Heroes.Helena.Talents;

/// <summary>
/// Talent 219: "When your Toughness has reduced an amount of damage equal to 30% of your Maximum Health, you gain 20%
/// increased Strength for 14 sec." The buff is effect 1215 (Strength x1.2); its build-up is effect 1214. In a sim the damage
/// Toughness reduces (<see cref="Helena.ToughnessReduced"/>) adds up, and each <see cref="MaxHealthShare"/> of max health
/// gives the buff. A replay fires it at each gain of the buff in the log (a defensive proc).
/// </summary>
public partial class SecondWind : Talent
{
    public const int BuffEffectId = 1215;
    public const string ProcKey = "second_wind";

    /// <summary>The talent's description: 30% of max health. UNVERIFIED: no tuning row has it.</summary>
    public const double MaxHealthShare = 0.3;

    public static readonly AuraDef Buff = AuraDef.Effect(TalentName, BuffEffectId, Constants.ToughnessBuffDuration,
        modifiers: StatModifier.More(StatType.PrimaryAttributeMultiplier, Constants.ToughnessBuffStrengthMultiplier));

    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero)
    {
        hero.AddDefensiveProc(ProcKey, (ctx, _) => hero.Auras.Apply(Buff, ctx.CurrentTime));
        if (hero is not Helena helena) return;
        double reduced = 0.0;
        hero.FightBegun += _ => reduced = 0.0;
        helena.ToughnessReduced += (amount, ctx) =>
        {
            if (hero.FollowsLog) return;
            reduced += amount;
            double threshold = MaxHealthShare * ctx.HeroMember.Health.Max;
            if (threshold <= 0 || reduced < threshold) return;
            reduced -= threshold;
            hero.Auras.Apply(Buff, ctx.CurrentTime);
        };
    }
}
