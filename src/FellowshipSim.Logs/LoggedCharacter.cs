namespace FellowshipSim.Logs;

public sealed record LoggedCharacter(int Id, string Name, IReadOnlyList<CharacterFight> Fights);
