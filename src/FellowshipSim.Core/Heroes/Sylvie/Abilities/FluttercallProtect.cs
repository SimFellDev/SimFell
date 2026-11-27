namespace FellowshipSim.Core.Heroes.Sylvie.Abilities;

/// <summary>
/// Ability 1079: "Send your Blue Flutterfly to protect target ally. While your Blue Flutterfly is attached to an ally, that
/// player receives 100% increased healing from your Flutterfly Healing effects. While the Blue Flutterfly is on you, Your
/// Flutterfly Healing on all allies is increased by 50% and all your abilities have 20% reduced mana cost." The Blue
/// Flutterfly is on Sylvie at the pull: combat logs show Fluttercall: Embrace (1001486) among her <c>combatantinfo</c> auras
/// (xkGbdm8aNDwTcgjF fight 17, p8VJDcBdxa7ghqG3 fight 124). Fluttercall: Embrace (ability 1080) calls it back.
/// </summary>
public partial class FluttercallProtect : SylvieAbility
{
    /// <summary>Ability 1079 and 1080 text: "100% increased healing from your Flutterfly Healing effects" on the protected ally.</summary>
    public const double ProtectedFlutterflyHealing = 2.0;

    /// <summary>Ability 1080 text and effect 1486: "all Flutterfly Healing you do is increased by 50%" while on Sylvie.</summary>
    public const double EmbracedFlutterflyHealing = 1.5;

    /// <summary>Effect 1486: "Your abilities have 20% reduced Mana cost" while on Sylvie.</summary>
    public const double EmbracedManaCost = 0.8;

    public const int ProtectEffectId = 1485;
    public const int EmbraceEffectId = 1486;

    /// <summary>
    /// Effect 1486 on Sylvie (infinite, <c>EffectLogic.System</c>), logged as 1001486. The aura has no log ID: it is up from the
    /// pull, where the log has it in <c>combatantinfo</c> alone, so a fight with no event of it (HrNZ6wQfFKGxybDR fight 1,
    /// kYCNMwGW6cRKngr2 fight 2, v8rhNxVc3PwDqzBA fight 4) reads as absent in the log's aura state. Fluttercall: Protect and
    /// Fluttercall: Embrace casts move it in a replay.
    /// </summary>
    public static readonly AuraDef Embrace = AuraDef.Internal("Fluttercall: Embrace", 0) with { KeepsOnDeath = true };

    /// <summary>Effect 1485 on the protected ally.</summary>
    public static readonly AuraDef Protected = AuraDef.Effect(AbilityName, ProtectEffectId);

    /// <summary>The ally the Blue Flutterfly follows; null while it is on Sylvie.</summary>
    public PartyMember? ProtectedMember { get; private set; }

    /// <summary>Raised as the Blue Flutterfly goes to an ally (the member) or back to Sylvie (null) (Bluey's Gambit).</summary>
    public event Action<SimulationContext, PartyMember?>? Moved;

    public FluttercallProtect(Sylvie owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
    {
        ManaCost = AbilityCost;
        TargetKind = AbilityTargetKind.LivingMember;
    }

    /// <summary>The Blue Flutterfly starts on Sylvie.</summary>
    internal void BeginFight(SimulationContext ctx)
    {
        ProtectedMember = null;
        Owner.Auras.Apply(Embrace, ctx.CurrentTime);
        Moved?.Invoke(ctx, null);
    }

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        PayMana(ctx);
        var member = CastTargetMember(ctx);
        if (member.IsHero)
        {
            Recall(ctx);
            return;
        }
        ProtectedMember?.Actor.Auras.Remove(Protected, ctx.CurrentTime);
        Owner.Auras.Remove(Embrace, ctx.CurrentTime);
        ProtectedMember = member;
        member.Actor.Auras.Apply(Protected, ctx.CurrentTime);
        Moved?.Invoke(ctx, member);
    }

    /// <summary>The Blue Flutterfly comes back to Sylvie (Fluttercall: Embrace).</summary>
    internal void Recall(SimulationContext ctx)
    {
        ProtectedMember?.Actor.Auras.Remove(Protected, ctx.CurrentTime);
        ProtectedMember = null;
        Owner.Auras.Apply(Embrace, ctx.CurrentTime);
        Moved?.Invoke(ctx, null);
    }

    /// <summary>The Blue Flutterfly's factor of Flutterfly Healing on <paramref name="member"/>.</summary>
    public double FlutterflyHealing(PartyMember member, SimTime now)
    {
        if (Owner.Auras.HasAura(Embrace, now)) return EmbracedFlutterflyHealing;
        return ReferenceEquals(member, ProtectedMember) ? ProtectedFlutterflyHealing : 1.0;
    }

    /// <summary>The Blue Flutterfly's factor of every Mana cost.</summary>
    public double ManaCostFactor(SimTime now) => Owner.Auras.HasAura(Embrace, now) ? EmbracedManaCost : 1.0;
}
