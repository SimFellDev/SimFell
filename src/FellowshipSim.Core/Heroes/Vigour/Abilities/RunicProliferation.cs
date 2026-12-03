namespace FellowshipSim.Core.Heroes.Vigour.Abilities;

public partial class RunicProliferation : VigourAbility
{
    public const int BuffEffectId = 1334;
    public static readonly AuraDef Buff = AuraDef.Effect(AbilityName, BuffEffectId, Constants.GMMCVigorInstantResourceGainBuffDurationC);

    public const double RuneAbilityEnhancement = RuneOfRenewal.Constants.InstantResourceGainBuffRuneAbilityEnhancementMultiplier;

    public RunicProliferation(Vigour owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
    {
        SetCooldown(AbilityCooldown);
        ManaCost = AbilityCost;
        IgnoresGcd = true;
    }

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        TriggerCooldown(ctx);
        PayMana(ctx);
        Vigour.GainRunes(Constants.ResourceGain, ctx);
        Vigour.Auras.Apply(Buff, ctx.CurrentTime);
    }
}
