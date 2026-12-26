namespace FellowshipSim.Core.Customization.Glyphs;

public partial class TheWayfarer : Glyph
{
    public const int BuffEffectId = 3184;
    public const int CooldownEffectId = 3183;
    public const double MinReductionSeconds = 0.2;
    public const double MaxReductionSeconds = 8.0;
    public const double ReductionPerCooldownSecond = 4.0 / 30.0;

    public static readonly AuraDef Buff = AuraDef.Tuned(t => AuraDef.Effect(GlyphName, BuffEffectId, t.Of<Tuning>().BuffDuration));

    public static readonly AuraDef OnCooldown = AuraDef.Tuned(t => AuraDef.Effect("The Wayfarer: On Cooldown", CooldownEffectId,
        t.Of<Tuning>().Cooldown) with { KeepsOnDeath = true });

    public override int Id => GlyphId;
    public override string Name => GlyphName;

    public override void Bind(Hero hero)
    {
        var buff = hero.Register(hero.Tunings.Aura(Buff).WithModifiers(
            StatModifier.Add(StatType.Haste, ForRank(Tuned.BuffAdditionalHasteByRank))));

        void Grant(SimTime now)
        {
            hero.Auras.Apply(buff, now);
            hero.Auras.Apply(OnCooldown, now);
        }

        hero.Auras.OnRemoved += (aura, at) =>
        {
            if (aura.LogId == OnCooldown.LogId && hero.SimContext is { } ctx) Grant(at > ctx.CurrentTime ? at : ctx.CurrentTime);
        };
        hero.OnCastStarted += (_, _, now) =>
        {
            if (!hero.Auras.HasAura(OnCooldown, now)) Grant(now);
        };
        hero.OnCastCompleted += (ability, _, now) =>
        {
            if (ability.Category != AbilityCategory.Core) return;
            var reduction = Math.Min(Tuned.MaxReductionSeconds,
                Math.Max(Tuned.MinReductionSeconds, ability.Cooldown.TotalSeconds * Tuned.ReductionPerCooldownSecond));
            if (hero.Auras.Get(OnCooldown, now) is not { } cooldown || cooldown.ExpiresAt == SimTime.Infinite) return;
            if (cooldown.ExpiresAt - SimTime.FromSeconds(reduction) <= now) hero.Auras.Remove(OnCooldown, now);
            else hero.Auras.Extend(OnCooldown, SimTime.FromSeconds(-reduction));
        };
    }
}
