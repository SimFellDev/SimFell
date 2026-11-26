using FellowshipSim.Core.Customization.Augmentations;

namespace FellowshipSim.Core.Customization.ProtectiveEnchants;

/// <summary>
/// A protective enchant: the necklace's augmentation (ItemTrait.TraitCategory.Necklace). Each one is defensive or
/// utility and has no effect on the hero's damage. The enchants that change the damage the hero takes bind an aura
/// (The Shadow, The Lake, The Oak) or a handler on the hero's party member (<see cref="PartyMember.HitReductions"/> for
/// The Beetle, <see cref="PartyMember.BeforeDeath"/> for The Mountain); the others bind nothing.
/// </summary>
public abstract class ProtectiveEnchant : Augmentation
{
    /// <summary>Protective enchants a character can have at once (per the user).</summary>
    public const int MaxPerBuild = 3;

    public override void Bind(Hero hero) { }
}
