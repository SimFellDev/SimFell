using System.Text.Json.Serialization;

namespace FellowshipSim.Core.Engine;

[JsonConverter(typeof(JsonStringEnumConverter<RunPart>))]
public enum RunPart { Sims, Candidates, ModifierValues, Sample, SampleChecks, WholeGain, FullResults }
