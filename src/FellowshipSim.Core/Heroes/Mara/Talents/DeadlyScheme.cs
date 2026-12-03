using FellowshipSim.Core.Heroes.Mara.Abilities;

namespace FellowshipSim.Core.Heroes.Mara.Talents;

public partial class DeadlyScheme : Talent
{
    public const int StackEffectId = 2434;
    public const int ActiveEffectId = 2068;

    public static readonly AuraDef Stacks = AuraDef.Effect(TalentName, StackEffectId, maxStacks: Constants.MaxStack);
    public static readonly AuraDef Active = AuraDef.Effect("Deadly Scheme: Active", ActiveEffectId, Constants.BuffDuration);

    public override string Name => TalentName;
    public override int Id => TalentId;

    private double _energy;
    private SimulationContext? _fight;

    public override void Bind(Hero hero)
    {
        hero.OnResourceSpent += (resource, amount, now) =>
        {
            if (resource != Mara.Energy || amount <= 0 || hero.SimContext is not { } ctx) return;
            if (_fight != ctx)
            {
                _energy = 0;
                _fight = ctx;
            }
            _energy += amount;
            if (hero.Auras.HasAura(Active, now))
            {
                _spentWhileActive = true;
                return;
            }
            Show(hero, now);
        };
        hero.OnCastResolving += cast =>
        {
            if (cast.Ability is not (QueensFang or ArachnidAssault) || !hero.Auras.HasAura(Active, cast.Time)) return;
            _changing = true;
            hero.Auras.Remove(Active, cast.Time);
            _changing = false;
            cast.CritChance += Constants.AdditionalCritChance;
            Show(hero, cast.Time);
        };
        hero.Auras.OnRemoved += (aura, at) =>
        {
            if (_changing) return;
            if (aura.Def.Key == Stacks.Key || (aura.Def.Key == Active.Key && at < aura.ExpiresAt)) _energy = 0;
            else if (aura.Def.Key == Active.Key && HeldStacks > 0)
            {
                _changing = true;
                hero.Auras.Apply(Stacks, at, setStacks: HeldStacks);
                _changing = false;
            }
        };
        hero.Auras.OnGained += (aura, _, _) =>
        {
            if (_changing || aura.Def.Key != Stacks.Key) return;
            _fight = hero.SimContext;
            _energy = aura.Stacks * Constants.ResourcePerStack + _energy % Constants.ResourcePerStack;
        };
    }

    private bool _changing;

    private bool _spentWhileActive;

    private int HeldStacks => _spentWhileActive ? (int)(_energy / Constants.ResourcePerStack) : Constants.MaxStack;

    private void Show(Hero hero, SimTime now)
    {
        int stacks = (int)(_energy / Constants.ResourcePerStack);
        if (stacks >= Constants.MaxStack)
        {
            _energy -= Constants.MaxStack * Constants.ResourcePerStack;
            _spentWhileActive = false;
            _changing = true;
            hero.Auras.Remove(Stacks, now);
            _changing = false;
            hero.Auras.Apply(Active, now);
            return;
        }
        if (stacks == 0) return;
        _changing = true;
        hero.Auras.Apply(Stacks, now, setStacks: stacks);
        _changing = false;
    }
}
