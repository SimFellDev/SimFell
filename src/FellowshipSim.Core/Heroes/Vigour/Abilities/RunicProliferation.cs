namespace FellowshipSim.Core.Heroes.Vigour.Abilities;

/// <summary>
/// Ability 1001: "Instantly generate 3 Radiant Runes. For the next 8 seconds, any Rune Abilities you cast are empowered,
/// increasing their effectiveness by 20%. Can be used during Global Cooldown." Cooldown 60 s, 96 Mana.
/// </summary>
public partial class RunicProliferation : VigourAbility
{
    /// <summary>Effect 1334 "Runic Proliferation": 8 seconds (tuning <c>GMMC_Vigor_InstantResourceGainBuff_Duration_C</c>).</summary>
    public const int BuffEffectId = 1334;
    public static readonly AuraDef Buff = AuraDef.Effect(AbilityName, BuffEffectId, Constants.GMMCVigorInstantResourceGainBuffDurationC);

    /// <summary>
    /// The rune abilities' effectiveness under the buff: tuning <c>Vigour.InstantResourceGain.Buff.RuneAbilityEnhancementMultiplier</c>
    /// (1.2) of abilities 994, 995 and 992 (owner effect 1334).
    /// </summary>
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
