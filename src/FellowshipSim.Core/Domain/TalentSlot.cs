namespace FellowshipSim.Core.Domain;

public sealed record TalentSlot(int Row, int Column, int Cost, int TalentId)
{
    public string Code => $"{Row}{(char)('a' + Column - 1)}";

    public static TalentSlot[] InRow(int row, int cost, int a, int b, int c) =>
        [new(row, 1, cost, a), new(row, 2, cost, b), new(row, 3, cost, c)];

    public static TalentSlot[] Tree(params TalentSlot[][] rows) => rows.SelectMany(r => r).ToArray();
}
