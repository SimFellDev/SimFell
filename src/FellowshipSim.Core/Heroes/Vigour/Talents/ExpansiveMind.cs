namespace FellowshipSim.Core.Heroes.Vigour.Talents;

public partial class ExpansiveMind : Talent
{
    public const string ProcKey = "expansive_mind";
    public const int BuffEffectId = 1294;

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
