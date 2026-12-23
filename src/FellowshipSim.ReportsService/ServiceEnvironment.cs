using System.Globalization;

namespace FellowshipSim.ReportsService;

public static class ServiceEnvironment
{
    public const string Handler = "_HANDLER";
    public const string ReportsHandler = "reports";
    public const string SwitchHandler = "switch";

    public const string Bucket = "BUCKET";
    public const string Table = "TABLE";
    public const string ClientId = "CLIENT_ID";
    public const string UserApi = "USER_API";
    public const string ReportsPerUser = "REPORTS_PER_USER";
    public const string FavoritesPerUser = "FAVORITES_PER_USER";

    public const string ApiId = "API_ID";
    public const string DistributionId = "DISTRIBUTION_ID";
    public const string FloodAlarm = "FLOOD_ALARM";
    public const string BudgetTopic = "BUDGET_TOPIC";
    public const string FloodTopic = "FLOOD_TOPIC";

    public static string Read(string name) =>
        Environment.GetEnvironmentVariable(name) ?? throw new InvalidOperationException($"The environment has no {name}.");

    public static int ReadNumber(string name) => int.Parse(Read(name), CultureInfo.InvariantCulture);
}
