namespace FellowshipSim.Core.Domain;

public sealed record TalentSlot(int Row, int Column, int Cost, int TalentId)
{
    public const int LeftColumn = 1;

    public const int MiddleColumn = 2;

    public const int RightColumn = 3;

    public string Code => $"{Row}{(char)('a' + Column - 1)}";

    public static TalentSlot[] InRow(int row, int cost, int leftTalentId, int middleTalentId, int rightTalentId) =>
        [new(row, LeftColumn, cost, leftTalentId), new(row, MiddleColumn, cost, middleTalentId), new(row, RightColumn, cost, rightTalentId)];

    public static TalentSlot[] Tree(params TalentSlot[][] rows) => rows.SelectMany(r => r).ToArray();
}
