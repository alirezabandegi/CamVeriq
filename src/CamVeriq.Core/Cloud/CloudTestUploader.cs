using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace CamVeriq.Core.Cloud;

public enum CloudProvider
{
    GoogleDrive,
    OneDrive
}

public enum CloudTestResult
{
    Verified,
    AcceptedWithoutChecksum,
    AuthorizationRequired,
    QuotaExceeded,
    RetryLater,
    Unverified
}

// The separate desktop/agent enrollment flow will supply a short-lived access token.
// Only synthetic text is uploaded by this API.
public sealed class CloudTestUploader : IDisposable
{
    private const int MaxResponseBytes = 16_384;
    private readonly HttpClient _client;

    public CloudTestUploader() : this(new SocketsHttpHandler { AllowAutoRedirect = false })
    {
    }

    private CloudTestUploader(HttpMessageHandler handler)
    {
        _client = new HttpClient(handler) { Timeout = Timeout.InfiniteTimeSpan };
    }

    internal static CloudTestUploader WithTestTransport(HttpMessageHandler handler) => new(handler);

    public async Task<CloudTestResult> UploadAsync(CloudProvider provider, string accessToken, CancellationToken token)
    {
        if (string.IsNullOrWhiteSpace(accessToken) || accessToken.Length > 8192 ||
            accessToken.Any(ch => ch <= 32 || ch >= 127))
            return CloudTestResult.AuthorizationRequired;

        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(token);
        deadline.CancelAfter(TimeSpan.FromSeconds(15));

        byte[] content = Encoding.UTF8.GetBytes("CamVeriq synthetic upload verification. ID: " + Guid.NewGuid().ToString("N"));
        string name = "CamVeriq-test-" + Guid.NewGuid().ToString("N") + ".txt";
        try
        {
            string? oneDriveDestination = null;
            if (provider == CloudProvider.OneDrive)
            {
                using var folderRequest = new HttpRequestMessage(HttpMethod.Get,
                    "https://graph.microsoft.com/v1.0/me/drive/special/approot?$select=id,parentReference");
                folderRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
                using var folderResponse = await _client.SendAsync(folderRequest,
                    HttpCompletionOption.ResponseHeadersRead, deadline.Token);
                if (!folderResponse.IsSuccessStatusCode)
                    return Classify(folderResponse.StatusCode);

                using var folder = await ReadJsonAsync(folderResponse.Content, deadline.Token);
                oneDriveDestination = OneDriveDestination(folder.RootElement, name);
                if (oneDriveDestination is null)
                    return CloudTestResult.Unverified;
            }

            using var request = CreateRequest(provider, oneDriveDestination, name, content);
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
            using var response = await _client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, deadline.Token);
            if (!response.IsSuccessStatusCode)
                return Classify(response.StatusCode);

            using var document = await ReadJsonAsync(response.Content, deadline.Token);
            return Verify(provider, document.RootElement, content);
        }
        catch (OperationCanceledException) when (!token.IsCancellationRequested)
        {
            return CloudTestResult.RetryLater;
        }
        catch (Exception exception) when (exception is HttpRequestException or IOException)
        {
            return CloudTestResult.RetryLater;
        }
        catch (JsonException)
        {
            return CloudTestResult.Unverified;
        }
    }

    private static HttpRequestMessage CreateRequest(CloudProvider provider, string? oneDriveDestination, string name, byte[] bytes)
    {
        var media = new ByteArrayContent(bytes);
        media.Headers.ContentType = new MediaTypeHeaderValue("text/plain");
        switch (provider)
        {
            case CloudProvider.GoogleDrive:
                var parts = new MultipartContent("related");
                parts.Add(new StringContent(JsonSerializer.Serialize(new { name }), Encoding.UTF8, "application/json"));
                parts.Add(media);
                return new HttpRequestMessage(HttpMethod.Post,
                    "https://www.googleapis.com/upload/drive/v3/files?uploadType=multipart&fields=id%2Csize%2Csha256Checksum")
                {
                    Content = parts
                };
            case CloudProvider.OneDrive:
                return new HttpRequestMessage(HttpMethod.Put, oneDriveDestination)
                {
                    Content = media
                };
            default:
                media.Dispose();
                throw new ArgumentOutOfRangeException(nameof(provider));
        }
    }

    private static CloudTestResult Verify(CloudProvider provider, JsonElement response, byte[] expected)
    {
        if (response.ValueKind != JsonValueKind.Object || !response.TryGetProperty("id", out var id) ||
            id.ValueKind != JsonValueKind.String || string.IsNullOrWhiteSpace(id.GetString()) ||
            !response.TryGetProperty("size", out var size))
            return CloudTestResult.Unverified;

        string? check = null;
        bool sizeMatches;
        if (provider == CloudProvider.GoogleDrive)
        {
            sizeMatches = size.ValueKind == JsonValueKind.String &&
                long.TryParse(size.GetString(), System.Globalization.NumberStyles.None,
                    System.Globalization.CultureInfo.InvariantCulture, out long reported) && reported == expected.Length;
            if (response.TryGetProperty("sha256Checksum", out var hash))
            {
                if (hash.ValueKind != JsonValueKind.String)
                    return CloudTestResult.Unverified;
                check = hash.GetString();
            }
        }
        else
        {
            sizeMatches = size.ValueKind == JsonValueKind.Number &&
                size.TryGetInt64(out long reported) && reported == expected.Length;
        }

        if (!sizeMatches)
            return CloudTestResult.Unverified;
        if (check is null)
            return CloudTestResult.AcceptedWithoutChecksum;
        if (check.Length != 64 || !check.All(Uri.IsHexDigit))
            return CloudTestResult.Unverified;

        return CryptographicOperations.FixedTimeEquals(Convert.FromHexString(check), SHA256.HashData(expected))
            ? CloudTestResult.Verified : CloudTestResult.Unverified;
    }

    private static string? OneDriveDestination(JsonElement folder, string name)
    {
        if (folder.ValueKind != JsonValueKind.Object || !folder.TryGetProperty("id", out var folderId) ||
            !folder.TryGetProperty("parentReference", out var parent) || parent.ValueKind != JsonValueKind.Object ||
            !parent.TryGetProperty("driveId", out var driveId) || !IsGraphId(folderId) || !IsGraphId(driveId))
            return null;

        return $"https://graph.microsoft.com/v1.0/drives/{driveId.GetString()}/items/{folderId.GetString()}:/{name}:/content";
    }

    private static bool IsGraphId(JsonElement value) => value.ValueKind == JsonValueKind.String &&
        value.GetString() is { Length: > 0 and <= 200 } id &&
        id.All(ch => char.IsAsciiLetterOrDigit(ch) || ch is '-' or '_' or '!');

    private static async Task<JsonDocument> ReadJsonAsync(HttpContent content, CancellationToken token)
    {
        using var stream = await content.ReadAsStreamAsync(token);
        byte[] bytes = new byte[MaxResponseBytes + 1];
        int count = await stream.ReadAtLeastAsync(bytes.AsMemory(), bytes.Length, throwOnEndOfStream: false, token);
        if (count > MaxResponseBytes)
            throw new JsonException("Cloud test response exceeds its size limit.");
        return JsonDocument.Parse(bytes.AsMemory(0, count), new JsonDocumentOptions { MaxDepth = 8, AllowDuplicateProperties = false });
    }

    private static CloudTestResult Classify(HttpStatusCode code) => code switch
    {
        HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden => CloudTestResult.AuthorizationRequired,
        HttpStatusCode.InsufficientStorage => CloudTestResult.QuotaExceeded,
        HttpStatusCode.TooManyRequests or HttpStatusCode.RequestTimeout => CloudTestResult.RetryLater,
        _ when (int)code >= 500 => CloudTestResult.RetryLater,
        _ => CloudTestResult.Unverified
    };

    public void Dispose() => _client.Dispose();
}
