namespace FellowshipSim.Core.Domain;

/// <summary>
/// A hero's row of the "Hero To Data Map" of the protective enchants' Blueprints (<c>GA_Perk_Passive_DamageToHeal</c> of
/// The Viper, <c>GA_Perk_Passive_MaxHealthBasedAbsorb</c> of The Dragon): the ability whose commit triggers both enchants (the
/// one ability of the hero with the row's ability tag), and The Dragon's absorb as a share of max health.
/// </summary>
public sealed record PerkHeroRow(int TriggerAbilityId, double DragonMaxHealthShare);
