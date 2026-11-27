namespace FellowshipSim.Core.Heroes.Vigour.Talents;

/// <summary>
/// Talent 61: "Your Dawnflare casts have a chance to grant you Expansive Mind, increasing your Spirit by 20% for 12 seconds
/// and replenishing 2% max mana every 3 seconds for the duration. (1.2 PPM)" Tuning <c>ManaRegenBuff.PPM</c> 1.2,
/// <c>Duration</c> 12, <c>StatBonusIncrease</c> 0.2, <c>ManaRegenPerTickInPercentage</c> 0.02 and <c>TickInterval</c> 3;
/// effect 1294. UNVERIFIED: the Spirit term as a multiplier of the hero's Spirit.
/// </summary>
public partial class ExpansiveMind : Talent
{
    public const string ProcKey = "expansive_mind";
    public const int BuffEffectId = 1294;
    public static readonly AuraDef Buff = AuraDef.Effect(TalentName, BuffEffectId, Constants.ManaRegenBuffDuration,
        modifiers: StatModifier.More(StatType.Spirit, 1.0 + Constants.ManaRegenBuffStatBonusIncrease)) with { IsProc = true };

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
