using System.Reflection;
using System.Text.Json.Serialization;
using FellowshipSim.Core;
using FellowshipSim.Core.Import;

namespace FellowshipSim.Engine;

public sealed record SimProfileReportRow(
    string Hero,
    [property: JsonConverter(typeof(JsonStringEnumConverter<Role>))] Role Role,
    string Color,
    string Portrait,
    string ProfileName,
    string Profile,
    int Iterations,
    double Dps,
    double DpsMargin,
    double? Hps = null,
    double? Dtps = null,
    double? MitigatedShare = null,
    double? Ehrps = null,
    int Overrides = 0)
{
    public static SimProfileReportRow Of(string profile, SimProfile sim, SimResult result)
    {
        var name = Catalog.Heroes.Keys.FirstOrDefault(h => h.Equals(sim.Profile.Build.Hero, StringComparison.OrdinalIgnoreCase))
            ?? throw new SimEngineException($"{sim.Profile.Build.Hero} is no hero of the engine ({string.Join(", ", Catalog.Heroes.Keys.Order(StringComparer.Ordinal))}).");
        var role = GameHeroData.ByName(name)?.Role ?? throw new SimEngineException($"{name} has no hero record.");
        var hero = Catalog.Heroes[name];
        var tank = role is Role.Tank ? result.Dtps : null;
        return new SimProfileReportRow(name, role, Constant(hero, "HeroColor"), Constant(hero, "HeroPortrait"), sim.Profile.Build.Name, profile,
            result.Iterations, result.MeanDps, result.Margin,
            role is Role.Tank or Role.Healer ? result.MeanHps : null,
            tank?.Dtps, tank?.MitigatedShare, tank?.Ehrps, result.Overrides?.Count ?? 0);
    }

    private static string Constant(Type hero, string name) =>
        hero.GetField(name, BindingFlags.Public | BindingFlags.Static)?.GetRawConstantValue() as string
        ?? throw new SimEngineException($"{hero.Name} has no {name}.");
}
