namespace FellowshipSim.Core.Heroes.Sylvie.Abilities;

public partial class FluttercallProtect : SylvieAbility
{
    public const double ProtectedFlutterflyHealing = 2.0;

    public const double EmbracedFlutterflyHealing = 1.5;

    public const double EmbracedManaCost = 0.8;

    public const int ProtectEffectId = 1485;
    public const int EmbraceEffectId = 1486;

    public static readonly AuraDef Embrace = AuraDef.Internal("Fluttercall: Embrace", 0) with { KeepsOnDeath = true };

    public static readonly AuraDef Protected = AuraDef.Effect(AbilityName, ProtectEffectId);

    public PartyMember? ProtectedMember { get; private set; }

    public event Action<SimulationContext, PartyMember?>? Moved;

    public event Action<SimulationContext>? Recalled;

    public FluttercallProtect(Sylvie owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
    {
        ManaCost = Tunings.Of<Tuning>().AbilityCost;
        TargetKind = AbilityTargetKind.LivingMember;
    }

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

    internal void Recall(SimulationContext ctx)
    {
        ProtectedMember?.Actor.Auras.Remove(Protected, ctx.CurrentTime);
        ProtectedMember = null;
        Owner.Auras.Apply(Embrace, ctx.CurrentTime);
        Moved?.Invoke(ctx, null);
        Recalled?.Invoke(ctx);
    }

    public double FlutterflyHealing(PartyMember member, SimTime now)
    {
        if (Owner.Auras.HasAura(Embrace, now)) return Tuned.EmbracedFlutterflyHealing;
        return ReferenceEquals(member, ProtectedMember) ? Tuned.ProtectedFlutterflyHealing : 1.0;
    }

    public double ManaCostFactor(SimTime now) => Owner.Auras.HasAura(Embrace, now) ? Tuned.EmbracedManaCost : 1.0;
}
