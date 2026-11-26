using FellowshipSim.Core.Heroes.Helena.Abilities;

namespace FellowshipSim.Core.Heroes.Helena.Talents;

/// <summary>
/// Talent 644: "Your Successful Blocks have a 6% chance to grant you 2 stacks of Punishing Strikes. Punishing Strikes causes
/// your next Measured Strike to deal 100% increased damage and have 100% increased Veteran of War." The buff is effect 3095.
/// A block is a defensive proc: a replay fires it at each gain of the buff in the log. UNVERIFIED: no log has
/// the talent.
/// </summary>
public partial class PunishingStrikes : Talent
{
    public const int BuffEffectId = 3095;
    public const string ProcKey = "punishing_strikes";

    public static readonly AuraDef Buff = AuraDef.Effect(TalentName, BuffEffectId, maxStacks: Constants.MaxStacks);

    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero)
    {
        if (hero is not Helena helena) return;
        hero.AddDefensiveProc(ProcKey, (ctx, _) => hero.Auras.Apply(Buff, ctx.CurrentTime, setStacks: Constants.StacksAtProc));
        // A sim's trigger: each block rolls the 6% (tuning ProcChance). A replay fires it at the log's buff.
        hero.OnDamageTaken += (taken, hit, ctx) =>
        {
            if (hero.FollowsLog || taken.Outcome != IncomingHitOutcome.Block || !ctx.Outcomes.RollProc(ProcKey, Constants.ProcChance, ctx, hit.Enemy)) return;
            hero.Auras.Apply(Buff, ctx.CurrentTime, setStacks: Constants.StacksAtProc);
        };
        bool empowered = false;
        hero.OnCastResolving += cast =>
        {
            empowered = cast.Ability is MeasuredStrike && hero.Auras.HasAura(Buff, cast.Time);
            if (!empowered) return;
            hero.Auras.ConsumeStack(Buff, cast.Time);
            cast.DamageMultiplier *= Constants.DamageMultiplier;
        };
        helena.VeteranOfWarMultipliers.Add((_, source) => source is MeasuredStrike && empowered ? Constants.CooldownReducementMultiplier : 1.0);
    }
}
