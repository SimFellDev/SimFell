using Amazon.ApiGatewayV2;
using Amazon.CloudFront;
using Amazon.CloudWatch;
using Amazon.DynamoDBv2;
using Amazon.Lambda.RuntimeSupport;
using Amazon.S3;
using FellowshipSim.ReportsService;

var handler = ServiceEnvironment.Read(ServiceEnvironment.Handler) switch
{
    ServiceEnvironment.ReportsHandler => Reports(),
    ServiceEnvironment.SwitchHandler => Switch(),
    var other => throw new InvalidOperationException($"No function has the handler {other}."),
};
using var wrapper = HandlerWrapper.GetHandlerWrapper(handler);
using var bootstrap = new LambdaBootstrap(wrapper);
await bootstrap.RunAsync();

static Func<Stream, Task<Stream>> Reports()
{
    var users = new FellowshipLogsUsers(new HttpClient(), new Uri(ServiceEnvironment.Read(ServiceEnvironment.UserApi)), ServiceEnvironment.Read(ServiceEnvironment.ClientId));
    var index = new DynamoReportIndex(new AmazonDynamoDBClient(), ServiceEnvironment.Read(ServiceEnvironment.Table));
    var store = new S3ReportStore(new AmazonS3Client(), ServiceEnvironment.Read(ServiceEnvironment.Bucket));
    var limits = new UserLimits(ServiceEnvironment.ReadNumber(ServiceEnvironment.ReportsPerUser), ServiceEnvironment.ReadNumber(ServiceEnvironment.FavoritesPerUser));
    return new ReportsFunction(users, new ReportLibrary(index, store, limits, TimeProvider.System), Console.WriteLine).HandleAsync;
}

static Func<Stream, Task<Stream>> Switch()
{
    var switches = new AwsServiceSwitches(new AmazonApiGatewayV2Client(), new AmazonCloudFrontClient(), new AmazonCloudWatchClient(),
        ServiceEnvironment.Read(ServiceEnvironment.ApiId), ServiceEnvironment.Read(ServiceEnvironment.DistributionId), ServiceEnvironment.Read(ServiceEnvironment.FloodAlarm));
    return new SwitchFunction(switches, ServiceEnvironment.Read(ServiceEnvironment.BudgetTopic), ServiceEnvironment.Read(ServiceEnvironment.FloodTopic), Console.WriteLine).HandleAsync;
}
