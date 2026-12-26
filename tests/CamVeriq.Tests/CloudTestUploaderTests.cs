using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text.Json;
using CamVeriq.Core.Cloud;
using Xunit;

namespace CamVeriq.Tests;

public sealed class CloudTestUploaderTests
{
    [Fact]
    public async Task GoogleUsesMultipartAndVerifiesContentChecksum()
    {
        using var api = CloudTestUploader.WithTestTransport(new TestHandler(async request =>
        {
            Assert.Equal(HttpMethod.Post, request.Method);
            Assert.Equal("www.googleapis.com", request.RequestUri!.Host);
            Assert.Equal("Bearer", request.Headers.Authorization!.Scheme);
            Assert.True(request.Content is MultipartContent);
            var media = ((MultipartContent)request.Content!).Last();
            byte[] bytes = await media.ReadAsByteArrayAsync();
            return Json(HttpStatusCode.OK, new
            {
                id = "test-object", size = bytes.Length.ToString(System.Globalization.CultureInfo.InvariantCulture),
                sha256Checksum = Convert.ToHexString(SHA256.HashData(bytes))
            });
        }));

        Assert.Equal(CloudTestResult.Verified,
            await api.UploadAsync(CloudProvider.GoogleDrive, "test-fixture", CancellationToken.None));
    }

    [Fact]
    public async Task OneDriveUsesAppFolderAndDoesNotTreatSizeAsChecksum()
    {
        using var api = CloudTestUploader.WithTestTransport(new TestHandler(async request =>
        {
            Assert.Equal("graph.microsoft.com", request.RequestUri!.Host);
            if (request.Method == HttpMethod.Get)
            {
                Assert.Equal("/v1.0/me/drive/special/approot", request.RequestUri.AbsolutePath);
                return Json(HttpStatusCode.OK, new { id = "app-folder", parentReference = new { driveId = "drive" } });
            }
            Assert.Equal(HttpMethod.Put, request.Method);
            Assert.StartsWith("/v1.0/drives/drive/items/app-folder:/", request.RequestUri.AbsolutePath, StringComparison.Ordinal);
            byte[] bytes = await request.Content!.ReadAsByteArrayAsync();
            return Json(HttpStatusCode.Created, new { id = "test-object", size = bytes.Length });
        }));

        Assert.Equal(CloudTestResult.AcceptedWithoutChecksum,
            await api.UploadAsync(CloudProvider.OneDrive, "test-fixture", CancellationToken.None));
    }

    [Theory]
    [InlineData(401, CloudTestResult.AuthorizationRequired)]
    [InlineData(429, CloudTestResult.RetryLater)]
    [InlineData(507, CloudTestResult.QuotaExceeded)]
    [InlineData(302, CloudTestResult.Unverified)]
    public async Task RemoteFailureRemainsUnverified(int code, CloudTestResult expected)
    {
        using var api = CloudTestUploader.WithTestTransport(new TestHandler(_ =>
            Task.FromResult(Json((HttpStatusCode)code, new { error = "test" }))));
        Assert.Equal(expected, await api.UploadAsync(CloudProvider.OneDrive, "test-fixture", CancellationToken.None));
    }

    [Fact]
    public async Task MalformedPayloadIsRejected()
    {
        using var api = CloudTestUploader.WithTestTransport(new TestHandler(_ =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(new string('x', 16_385)) })));
        Assert.Equal(CloudTestResult.Unverified,
            await api.UploadAsync(CloudProvider.GoogleDrive, "test-fixture", CancellationToken.None));
    }

    private static HttpResponseMessage Json(HttpStatusCode code, object value) => new(code)
    {
        Content = new StringContent(JsonSerializer.Serialize(value))
    };

    private sealed class TestHandler(Func<HttpRequestMessage, Task<HttpResponseMessage>> send) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            send(request);
    }
}
