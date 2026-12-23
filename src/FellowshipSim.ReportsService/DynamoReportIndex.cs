using System.Globalization;
using System.Text.Json;
using Amazon.DynamoDBv2;
using Amazon.DynamoDBv2.Model;
using FellowshipSim.ReportContracts;

namespace FellowshipSim.ReportsService;

public sealed class DynamoReportIndex(IAmazonDynamoDB client, string table) : IReportIndex
{
    private const string UserId = "userId";
    private const string ReportId = "reportId";
    private const string SavedAt = "savedAt";
    private const string Favorite = "favorite";
    private const string Title = "title";
    private const string Summary = "summary";
    private const string ExpiresAt = "expiresAt";

    private const string UserValue = ":userId";
    private const string FavoriteValue = ":favorite";
    private const string TitleValue = ":title";

    private const string RoundTripFormat = "O";

    public async Task<IReadOnlyList<OnlineReport<JsonElement>>> ListAsync(long userId)
    {
        var reports = new List<OnlineReport<JsonElement>>();
        var request = new QueryRequest
        {
            TableName = table,
            ConsistentRead = true,
            KeyConditionExpression = $"{UserId} = {UserValue}",
            ExpressionAttributeValues = new Dictionary<string, AttributeValue> { [UserValue] = NumberOf(userId) },
        };
        do
        {
            var page = await client.QueryAsync(request);
            reports.AddRange((page.Items ?? []).Select(ReportOf));
            request.ExclusiveStartKey = page.LastEvaluatedKey;
        }
        while (request.ExclusiveStartKey is { Count: > 0 });
        return reports;
    }

    public async Task<bool> AddAsync(long userId, OnlineReport<JsonElement> report, DateTimeOffset expires)
    {
        var row = KeyOf(userId, report.Id);
        row[SavedAt] = new AttributeValue { S = report.SavedAt.ToString(RoundTripFormat, CultureInfo.InvariantCulture) };
        row[Favorite] = new AttributeValue { BOOL = report.Favorite };
        row[Title] = new AttributeValue { S = report.Title };
        row[Summary] = new AttributeValue { S = report.Summary.GetRawText() };
        row[ExpiresAt] = NumberOf(expires.ToUnixTimeSeconds());
        try
        {
            await client.PutItemAsync(new PutItemRequest { TableName = table, Item = row, ConditionExpression = $"attribute_not_exists({ReportId})" });
            return true;
        }
        catch (ConditionalCheckFailedException)
        {
            return false;
        }
    }

    public async Task<OnlineReport<JsonElement>?> EditAsync(long userId, string id, OnlineReportEdit edit)
    {
        var assignments = new List<string>();
        var values = new Dictionary<string, AttributeValue>();
        if (edit.Title is { } title)
        {
            assignments.Add($"{Title} = {TitleValue}");
            values[TitleValue] = new AttributeValue { S = title };
        }
        if (edit.Favorite is { } favorite)
        {
            assignments.Add($"{Favorite} = {FavoriteValue}");
            values[FavoriteValue] = new AttributeValue { BOOL = favorite };
        }
        try
        {
            var answer = await client.UpdateItemAsync(new UpdateItemRequest
            {
                TableName = table,
                Key = KeyOf(userId, id),
                UpdateExpression = $"SET {string.Join(", ", assignments)}",
                ConditionExpression = $"attribute_exists({ReportId})",
                ExpressionAttributeValues = values,
                ReturnValues = ReturnValue.ALL_NEW,
            });
            return ReportOf(answer.Attributes);
        }
        catch (ConditionalCheckFailedException)
        {
            return null;
        }
    }

    public Task RemoveAsync(long userId, string id) => client.DeleteItemAsync(new DeleteItemRequest { TableName = table, Key = KeyOf(userId, id) });

    private static Dictionary<string, AttributeValue> KeyOf(long userId, string id) => new()
    {
        [UserId] = NumberOf(userId),
        [ReportId] = new AttributeValue { S = id },
    };

    private static AttributeValue NumberOf(long value) => new() { N = value.ToString(CultureInfo.InvariantCulture) };

    private static OnlineReport<JsonElement> ReportOf(Dictionary<string, AttributeValue> row) => new(
        row[ReportId].S,
        DateTime.Parse(row[SavedAt].S, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind),
        row[Favorite].BOOL == true,
        row[Title].S,
        JsonElement.Parse(row[Summary].S));
}
