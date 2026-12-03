namespace FellowshipSim.Engine;

public sealed class SimEngineException(string message, Exception? inner = null) : Exception(message, inner);
