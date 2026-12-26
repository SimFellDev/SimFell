using FellowshipSim.Core.Overrides;

namespace FellowshipSim.Core.Customization.CommonAbilities;

public partial class RestoreMana : RelicPower
{
    public const int AbilityId = 188;
    public const string AbilityName = "Restore Mana";
    public const double CooldownSeconds = 120.0;

    public const double MaxManaFraction = 0.4;

    public const string ManaName = "mana";

    public sealed partial class Tuning : RecordTuning;

    public Tuning Tuned => field ??= Tunings.Of<Tuning>();

    public RestoreMana(Hero owner) : base(owner, AbilityId, AbilityName, CooldownSeconds)
    {
        IgnoresGcd = true;
        TargetKind = AbilityTargetKind.Hero;
    }

    private ResourceDef? _mana;

    private bool _manaResolved;

    private ResourceDef? Mana
    {
        get
        {
            if (_manaResolved) return _mana;
            _mana = Owner.FindResource(ManaName);
            _manaResolved = true;
            return _mana;
        }
    }

    protected override bool CanCast(SimulationContext ctx, bool explain, out CastRefusal refusal)
    {
        if (Mana == null)
        {
            refusal = new(CastRefusalKind.Requirement, explain ? $"{Owner.Name} has no Mana" : null);
            return false;
        }
        return base.CanCast(ctx, explain, out refusal);
    }

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        TriggerCooldown(ctx);
        if (Mana is { } mana) Owner.GainResource(mana, Owner.Resources.Get(mana).Max * Tuned.MaxManaFraction, ctx);
    }
}
