namespace FellowshipSim.Core.Heroes.Sylvie.Abilities;

/// <summary>
/// Ability 1055, Sylvie's Spirit ability: "Call upon Dream Flutterflies to protect up to 4 players by evenly distributing all
/// health between them every 1.5 seconds over 12 sec. Upon arriving, the Dream Flutterflies cause 6 Prickly Vines to
/// spontaneously spawn near you." Cast 1.5 s (hasted), 100 Spirit Points; it starts Spirit of Heroism. Each 1.5 s
/// (<c>SyncInterval</c>) every living member's health becomes the party's health share times its max health (effect 1439 on
/// each member; no heal event in the logs). UNVERIFIED: the evening rule.
/// </summary>
public partial class FluttercallJubilee : SylvieAbility
{
    public const int BuffEffectId = 1439;

    public static readonly AuraDef Buff = AuraDef.Effect(AbilityName, BuffEffectId, AbilityDuration);

    public FluttercallJubilee(Sylvie owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
    {
        CastTime = SimTime.FromSeconds(AbilityCastTime);
    }

    protected override bool CanCast(SimulationContext ctx, bool explain, out string? reason)
    {
        double points = Owner.ResourceAmount(Hero.SpiritPoints);
        if (points < Owner.SpiritAbilityCost)
        {
            reason = explain ? $"{Name} needs {Owner.SpiritAbilityCost:0} Spirit Points (have {points:0.#})" : null;
            return false;
        }
        return base.CanCast(ctx, explain, out reason);
    }

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        var hero = Sylvie;
        hero.Resources.Consume(Hero.SpiritPoints, Math.Min(hero.SpiritAbilityCost, hero.ResourceAmount(Hero.SpiritPoints)));
        hero.ActivateSpiritOfHeroism(ctx);
        for (int i = 0; i < Constants.NumOfTurrets; i++) hero.PricklyVine.Spawn(ctx, target);
        var party = ctx.Party;
        for (int i = 0; i < party.Count; i++) if (!party[i].Health.IsDead) party[i].Actor.Auras.Apply(Buff, ctx.CurrentTime);
        int syncs = (int)(AbilityDuration / Constants.SyncInterval);
        for (int n = 1; n <= syncs; n++) ctx.Schedule(SimTime.FromSeconds(n * Constants.SyncInterval), Even, AbilityName);
    }

    /// <summary>Each living member's health at the party's health share.</summary>
    public static void Even(SimulationContext ctx)
    {
        var party = ctx.Party;
        double current = 0, max = 0;
        for (int i = 0; i < party.Count; i++)
        {
            if (party[i].Health.IsDead) continue;
            current += party[i].Health.Current;
            max += party[i].Health.Max;
        }
        if (max <= 0) return;
        double share = current / max;
        for (int i = 0; i < party.Count; i++) if (!party[i].Health.IsDead) party[i].Health.Set(share * party[i].Health.Max, ctx);
    }
}
