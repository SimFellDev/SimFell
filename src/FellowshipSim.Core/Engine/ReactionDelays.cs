namespace FellowshipSim.Core.Engine;

public sealed record ReactionDelays(
    double GlobalCooldownMedian, double GlobalCooldownSigma,
    double CastTimeMedian, double CastTimeSigma,
    double ChannelMedian, double ChannelSigma)
{
    private readonly record struct DelayDistribution(double Median, double Sigma);

    public static readonly ReactionDelays Measured = new(
        GlobalCooldownMedian: 0.0, GlobalCooldownSigma: 0.0,
        CastTimeMedian: 0.0, CastTimeSigma: 0.0,
        ChannelMedian: 0.171, ChannelSigma: 0.89);

    public SimTime Delay(ReactionHold hold, double firstUniform, double secondUniform)
    {
        var (median, sigma) = hold switch
        {
            ReactionHold.GlobalCooldown => new DelayDistribution(GlobalCooldownMedian, GlobalCooldownSigma),
            ReactionHold.CastTime => new DelayDistribution(CastTimeMedian, CastTimeSigma),
            _ => new DelayDistribution(ChannelMedian, ChannelSigma),
        };
        if (median <= 0) return SimTime.Zero;
        var standardNormal = Math.Sqrt(-2.0 * Math.Log(1.0 - firstUniform)) * Math.Cos(2.0 * Math.PI * secondUniform);
        return SimTime.FromSeconds(median * Math.Exp(sigma * standardNormal));
    }
}
