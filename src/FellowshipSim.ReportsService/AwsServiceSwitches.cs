using Amazon.ApiGatewayV2;
using Amazon.ApiGatewayV2.Model;
using Amazon.CloudFront;
using Amazon.CloudFront.Model;
using Amazon.CloudWatch;
using Amazon.CloudWatch.Model;

namespace FellowshipSim.ReportsService;

public sealed class AwsServiceSwitches(IAmazonApiGatewayV2 api, IAmazonCloudFront cloudFront, IAmazonCloudWatch cloudWatch,
    string apiId, string distributionId, string floodAlarm) : IServiceSwitches
{
    public Task SetApiAsync(bool open) => api.UpdateApiAsync(new UpdateApiRequest { ApiId = apiId, DisableExecuteApiEndpoint = !open });

    public async Task SetDistributionAsync(bool open)
    {
        var current = await ReadDistributionAsync();
        if (current.DistributionConfig.Enabled == open) return;
        current.DistributionConfig.Enabled = open;
        await cloudFront.UpdateDistributionAsync(new UpdateDistributionRequest { Id = distributionId, IfMatch = current.ETag, DistributionConfig = current.DistributionConfig });
    }

    public async Task<bool> IsDistributionOpenAsync() => (await ReadDistributionAsync()).DistributionConfig.Enabled == true;

    public async Task<bool> IsFloodedAsync()
    {
        var answer = await cloudWatch.DescribeAlarmsAsync(new DescribeAlarmsRequest { AlarmNames = [floodAlarm] });
        return answer.MetricAlarms?.Any(alarm => alarm.StateValue == StateValue.ALARM) == true;
    }

    private Task<GetDistributionConfigResponse> ReadDistributionAsync() =>
        cloudFront.GetDistributionConfigAsync(new GetDistributionConfigRequest { Id = distributionId });
}
