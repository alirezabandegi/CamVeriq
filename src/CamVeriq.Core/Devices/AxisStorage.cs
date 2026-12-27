using System.Net;
using System.Text.Json;
using CamVeriq.Core.Discovery;

namespace CamVeriq.Core.Devices;

public sealed record AxisStorage(bool RemoteObjects, bool RecordingGroups)
{
    public string Summary => (RemoteObjects, RecordingGroups) switch
    {
        (true, true) => "Both interfaces advertised. S3 or Azure recording is a candidate. No destination configured or upload verified.",
        (true, false) => "Remote storage advertised. Recording groups v2 were not reported.",
        (false, true) => "Recording groups advertised. Remote storage v1 was not reported.",
        _ => "The required recording interfaces were not advertised."
    };

    public static async Task<string> CheckAsync(string input, CancellationToken token)
    {
        var networks = LocalSubnet.Active();
        if (!CameraProbe.TryGetAddress(input, networks, out var address) || address is null ||
            TapoInspector.SelectSource(address, networks) is not { } source)
            return "Enter the local IPv4 address of your Axis camera.";
        var uri = new Uri($"https://{address}/config/discover/apis");
        using var handler = TapoInspector.CreateHandler(source, new IPEndPoint(address, 443), uri, null);
        using var client = new HttpClient(handler) { MaxResponseContentBufferSize = 262144, Timeout = TimeSpan.FromSeconds(6) };
        try
        {
            using var response = await client.GetAsync(uri, token);
            if (response.StatusCode is HttpStatusCode.Forbidden or HttpStatusCode.Unauthorized)
                return "Sign in on the trusted Axis device page and save /config/discover/apis as JSON. Open that file below.";
            if (response.StatusCode != HttpStatusCode.OK)
                return "The device did not return an API list.";
            return Parse(await response.Content.ReadAsByteArrayAsync(token)).Summary;
        }
        catch (OperationCanceledException) when (!token.IsCancellationRequested) { return "The device did not respond in time."; }
        catch (Exception ex) when (ex is HttpRequestException or JsonException or IOException)
        {
            return "Could not verify the HTTPS response. Check the trusted certificate or import the discovery JSON.";
        }
    }

    public static AxisStorage Parse(byte[] bytes)
    {
        if (bytes.Length > 262144)
            throw new JsonException();
        using var doc = JsonDocument.Parse(bytes, new JsonDocumentOptions { MaxDepth = 12, AllowDuplicateProperties = false });
        var root = doc.RootElement;
        if (root.ValueKind != JsonValueKind.Object || !root.EnumerateObject().Any())
            throw new JsonException();
        bool Has(string service, string version) =>
            root.TryGetProperty(service, out var versions) && versions.ValueKind == JsonValueKind.Object &&
            versions.TryGetProperty(version, out var entry) && entry.ValueKind == JsonValueKind.Object &&
            entry.TryGetProperty("rest_api", out var path) && path.ValueKind == JsonValueKind.String &&
            path.GetString() == $"/config/rest/{service}/{version}";
        return new(Has("remote-object-storage", "v1"), Has("recording-group", "v2"));
    }
}
