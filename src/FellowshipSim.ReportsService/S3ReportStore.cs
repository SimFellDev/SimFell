using System.Net;
using Amazon.S3;
using Amazon.S3.Model;

namespace FellowshipSim.ReportsService;

public sealed class S3ReportStore(IAmazonS3 client, string bucket) : IReportStore
{
    private const string AnyETag = "*";

    public async Task<bool> CreateAsync(string id, byte[] gzip)
    {
        var request = new PutObjectRequest
        {
            BucketName = bucket,
            Key = KeyOf(id),
            InputStream = new MemoryStream(gzip),
            ContentType = "application/json",
            IfNoneMatch = AnyETag,
            UseChunkEncoding = false,
        };
        request.Headers.ContentEncoding = "gzip";
        request.Headers.CacheControl = "public, max-age=300";
        try
        {
            await client.PutObjectAsync(request);
            return true;
        }
        catch (AmazonS3Exception exception) when (exception.StatusCode == HttpStatusCode.PreconditionFailed)
        {
            return false;
        }
    }

    public Task DeleteAsync(string id) => client.DeleteObjectAsync(bucket, KeyOf(id));

    private static string KeyOf(string id) => $"reports/{id}.json";
}
