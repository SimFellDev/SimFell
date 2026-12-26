namespace FellowshipSim.Core.Heroes.Vigour.Abilities;

public partial class RunicProliferation : VigourAbility
{
    public const int BuffEffectId = 1334;
    public static readonly AuraDef Buff = AuraDef.Tuned(t => AuraDef.Effect(AbilityName, BuffEffectId,
        t.Of<Tuning>().GMMCVigorInstantResourceGainBuffDurationC));

    public double RuneAbilityEnhancement => Vigour.RuneOfRenewal.Tuned.InstantResourceGainBuffRuneAbilityEnhancementMultiplier;

    public RunicProliferation(Vigour owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
    {
        SetCooldown(AbilityCooldown);
        ManaCost = Tunings.Of<Tuning>().AbilityCost;
        IgnoresGcd = true;
    }

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        TriggerCooldown(ctx);
        PayMana(ctx);
        Vigour.GainRunes(Tuned.ResourceGain, ctx);
        Vigour.Auras.Apply(Buff, ctx.CurrentTime);
    }
}
