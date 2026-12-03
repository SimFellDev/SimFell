namespace FellowshipSim.Core.Engine;

internal readonly record struct PartyEnemy(SimTime Start, SimTime DiesAt, double MaxHealth, double HeroDamage, bool BossFight)
{
    public double HealthLost(SimTime time)
    {
        double seconds = (DiesAt - Start).TotalSeconds;
        if (seconds <= 0) return time >= DiesAt ? MaxHealth : 0;
        return MaxHealth * Math.Clamp((time - Start).TotalSeconds / seconds, 0, 1);
    }
}
