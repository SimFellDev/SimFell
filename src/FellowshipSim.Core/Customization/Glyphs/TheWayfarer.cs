namespace FellowshipSim.Core.Customization.Glyphs;

public partial class TheWayfarer : Glyph
{
    public const int BuffEffectId = 3184;
    public const int CooldownEffectId = 3183;
    public const double MinReductionSeconds = 0.2;
    public const double MaxReductionSeconds = 8.0;
    public const double ReductionPerCooldownSecond = 4.0 / 30.0;

    public static readonly AuraDef Buff = AuraDef.Effect(GlyphName, BuffEffectId, Constants.BuffDuration);

    public static readonly AuraDef OnCooldown = AuraDef.Effect("The Wayfarer: On Cooldown", CooldownEffectId, Constants.Cooldown) with { KeepsOnDeath = true };

    public override int Id => GlyphId;
    public override string Name => GlyphName;

    public override void Bind(Hero hero)
    {
        var buff = hero.Register(Buff.WithModifiers(StatModifier.Add(StatType.Haste, ForRank(Constants.BuffAdditionalHasteByRank))));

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
            double reduction = Math.Clamp(ability.Cooldown.TotalSeconds * ReductionPerCooldownSecond, MinReductionSeconds, MaxReductionSeconds);
            if (hero.Auras.Get(OnCooldown, now) is not { } cooldown || cooldown.ExpiresAt == SimTime.Infinite) return;
            if (cooldown.ExpiresAt - SimTime.FromSeconds(reduction) <= now) hero.Auras.Remove(OnCooldown, now);
            else hero.Auras.Extend(OnCooldown, SimTime.FromSeconds(-reduction));
        };
    }
}
