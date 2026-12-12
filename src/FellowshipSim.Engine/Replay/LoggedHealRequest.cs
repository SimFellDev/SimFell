namespace FellowshipSim.Engine.Replay;

internal readonly record struct LoggedHealRequest(HealRequest Request, LogHeal? Log);
