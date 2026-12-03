namespace FellowshipSim.Engine.Replay;

public sealed record HealthReading(double Time, double LogHp, double LogMax, double EngineHp, double EngineMax, bool Corrected)
{
    public double ShareDifference => (EngineMax > 0 ? EngineHp / EngineMax : 0) - (LogMax > 0 ? LogHp / LogMax : 0);
}
