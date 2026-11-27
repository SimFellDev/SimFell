namespace FellowshipSim.Core.Heroes.Vigour.Talents;

/// <summary>
/// Talent 61: "Your Dawnflare casts have a chance to grant you Expansive Mind, increasing your Spirit by 20% for 12 seconds
/// and replenishing 2% max mana every 3 seconds for the duration. (1.2 PPM)" Tuning <c>ManaRegenBuff.PPM</c> 1.2,
/// <c>Duration</c> 12, <c>StatBonusIncrease</c> 0.2, <c>ManaRegenPerTickInPercentage</c> 0.02 and <c>TickInterval</c> 3;
/// effect 1294.
/// </summary>
public partial class ExpansiveMind : Talent
{
    public const string ProcKey = "expansive_mind";
    public const int BuffEffectId = 1294;

    /// <summary>
    /// Spirit +0.2 for the buff's duration: effect 1292 "Expansive Mind", modifier Spirit Additive 0.2 (the log has 1001294 and
    /// no 1001292). Combat logs: Spirit Refunds per Mana-spending cast with the buff and without, X82J6bGRNBracxLg fight 7 0.506
    /// and 0.194, YFXWfABdbaMRPV6Q fight 6 0.352 and 0.157; ×1.2 of the hero's Spirit raises them by less than a fifth.
    /// </summary>
    public static readonly AuraDef Buff = AuraDef.Effect(TalentName, BuffEffectId, Constants.ManaRegenBuffDuration,
        modifiers: StatModifier.Add(StatType.Spirit, Constants.ManaRegenBuffStatBonusIncrease)) with { IsProc = true };

    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero)
    {
        var vigour = (Vigour)hero;
        var ppm = new RealPpm(ProcKey, Constants.ManaRegenBuffPPM);
        int application = 0;
        vigour.Dawnflare.Cast += ctx =>
        {
            if (!ppm.Roll(hero, ctx)) return;
            hero.Auras.Apply(Buff, ctx.CurrentTime);
            // The Mana each tick of the latest application, on its own unhasted clock. UNVERIFIED: a refresh's tick timing.
            int mine = ++application;
            for (double t = Constants.ManaRegenBuffTickInterval; t <= Constants.ManaRegenBuffDuration + 1e-9; t += Constants.ManaRegenBuffTickInterval)
            {
                ctx.Schedule(SimTime.FromSeconds(t), c =>
                {
                    if (mine == application) vigour.GainMana(Constants.ManaRegenBuffManaRegenPerTickInPercentage * Vigour.HeroMaxMana, c);
                }, TalentName);
            }
        };
    }
}
