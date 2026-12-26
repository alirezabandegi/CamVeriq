using System.Net;
using System.Net.Sockets;
using System.Security;
using System.Text;
using CamVeriq.Core.Devices;
using CamVeriq.Core.Discovery;
using Xunit;

namespace CamVeriq.Tests;

public sealed class TapoInspectorTests
{
    [Theory]
    [InlineData("EU V1", "1.4.4 Build 260515", true)]
    [InlineData("EU V2", "1.3.2 Build 261029", true)]
    [InlineData("EU V2", "1.4.4 Build 260515", false)]
    [InlineData("EU V1", "1.4.4 Build 2605150", false)]
    [InlineData("EU V1", "1.4.4", false)]
    [InlineData("US V1", "1.4.4 Build 260515", false)]
    [InlineData("EU V1", "", false)]
    public void ComparesOnlyExactReferenceTuples(string revision, string firmware, bool match)
    {
        var result = FirmwareReference.Compare(revision, firmware);
        Assert.Equal(match, result.StartsWith("Matches the documented", StringComparison.Ordinal));
        Assert.DoesNotContain("Verified", result);
    }

    private const string Reply = """
        <s:Envelope xmlns:s="http://www.w3.org/2003/05/soap-envelope">
        <s:Body><GetDeviceInformationResponse xmlns="http://www.onvif.org/ver10/device/wsdl">
        <Manufacturer>TP-Link</Manufacturer><Model>Tapo C220</Model>
        <FirmwareVersion>1.0 Build 000000 Rel.123</FirmwareVersion>
        <SerialNumber>private-serial</SerialNumber><HardwareId>Example</HardwareId>
        </GetDeviceInformationResponse></s:Body></s:Envelope>
        """;

    [Fact]
    public void ReadsOnlyExpectedFields()
    {
        var result = TapoInspector.Parse(Encoding.UTF8.GetBytes(Reply));
        Assert.Equal(InspectionStatus.Received, result.Status);
        Assert.Equal(new DeviceInformation("TP-Link", "Tapo C220", "1.0 Build 000000 Rel.123", "Example"), result.Information);
        Assert.DoesNotContain("private-serial", System.Text.Json.JsonSerializer.Serialize(result));
        Assert.DoesNotContain("Example", result.ToString());
    }

    [Theory]
    [InlineData("<Model>", "<Model>Duplicate</Model><Model>")]
    [InlineData("Tapo C220", "misleading\u202Etext")]
    [InlineData("TP-Link", "<Nested>TP-Link</Nested>")]
    [InlineData("http://www.onvif.org/ver10/device/wsdl", "urn:other")]
    [InlineData("<s:Envelope", "<!DOCTYPE s:Envelope><s:Envelope")]
    [InlineData("</s:Body>", "<s:Fault/></s:Body>")]
    [InlineData("</s:Envelope>", "")]
    [InlineData("</s:Envelope>", "<s:Body/></s:Envelope>")]
    public void RejectsUntrustedResponses(string before, string after)
    {
        var result = TapoInspector.Parse(Encoding.UTF8.GetBytes(Reply.Replace(before, after)));
        Assert.Equal(InspectionStatus.InvalidResponse, result.Status);
        Assert.Null(result.Information);
    }

    [Fact]
    public void RejectsOversizeAndDeepResponses()
    {
        var large = Reply.Replace("Example", new string('A', 33000));
        var deep = Reply.Replace("private-serial", string.Concat(Enumerable.Repeat("<a>", 20))
            + string.Concat(Enumerable.Repeat("</a>", 20)));
        foreach (var response in new[] { large, deep })
            Assert.Equal(InspectionStatus.InvalidResponse, TapoInspector.Parse(Encoding.UTF8.GetBytes(response)).Status);
    }

    [Theory]
    [InlineData("192.168.10.0")]
    [InlineData("192.168.10.255")]
    [InlineData("192.168.10.5")]
    [InlineData("192.168.10.6")]
    [InlineData("192.168.12.2")]
    [InlineData("127.0.0.1")]
    [InlineData("::1")]
    [InlineData("203.0.113.1")]
    public void RejectsWrongTarget(string address)
    {
        LocalSubnet[] networks = [new(IPAddress.Parse("192.168.10.5"), 24), new(IPAddress.Parse("192.168.10.6"), 24)];
        Assert.Null(TapoInspector.SelectSource(IPAddress.Parse(address), networks));
        Assert.Equal(networks[0].Address, TapoInspector.SelectSource(IPAddress.Parse("192.168.10.50"), networks));
    }

    [Theory]
    [InlineData("name@example.org")]
    [InlineData("user\r\nanother")]
    [InlineData("")]
    [InlineData("u\"ser")]
    public void RejectsInvalidAccounts(string user)
    {
        using var secret = new SecureString();
        Assert.False(TapoInspector.ValidAccount("camera", secret));
        secret.AppendChar('x');
        Assert.False(TapoInspector.ValidAccount(user, secret));
        Assert.True(TapoInspector.ValidAccount("camera", secret));
    }

    [Fact]
    public async Task RespectsCancellation()
    {
        using var secret = new SecureString();
        using var source = new CancellationTokenSource();
        source.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            TapoInspector.ReadAsync(IPAddress.Loopback, "camera", secret, source.Token));
    }

    // Only the test harness uses loopback. Exercise the actual .NET challenge handler and HTTP framing.
    [Theory]
    [InlineData("Digest", InspectionStatus.Received)]
    [InlineData("Basic", InspectionStatus.AccessDenied)]
    [InlineData("Redirect", InspectionStatus.Unsupported)]
    [InlineData("Oversize", InspectionStatus.InvalidResponse)]
    public async Task LocalHttpExchange(string challenge, InspectionStatus expected)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        var token = timeout.Token;
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var target = (IPEndPoint)listener.LocalEndpoint;
        var endpoint = new Uri($"http://{target}/onvif/device_service");
        var sentinel = Guid.NewGuid().ToString("N");
        using var handler = TapoInspector.CreateHandler(IPAddress.Loopback, target, endpoint,
            new NetworkCredential("testcamera", sentinel));
        Assert.False(handler.UseProxy || handler.UseCookies || handler.AllowAutoRedirect || handler.PreAuthenticate);
        var operation = TapoInspector.RequestAsync(handler, endpoint, token);
        using var socket = await listener.AcceptTcpClientAsync(token);
        await using var stream = socket.GetStream();
        using var reader = new StreamReader(stream, Encoding.ASCII, leaveOpen: true);

        async Task<string> ReadPost()
        {
            var headers = new StringBuilder();
            int length = 0;
            Assert.Equal("POST /onvif/device_service HTTP/1.1", await reader.ReadLineAsync(token));
            while (await reader.ReadLineAsync(token) is { Length: > 0 } line)
            {
                headers.AppendLine(line);
                if (line.StartsWith("Content-Length:", StringComparison.OrdinalIgnoreCase))
                    length = int.Parse(line.Split(':')[1], System.Globalization.CultureInfo.InvariantCulture);
            }
            Assert.InRange(length, 1, 2000);
            var buffer = new char[length];
            Assert.Equal(length, await reader.ReadBlockAsync(buffer.AsMemory(), token));
            var body = new string(buffer);
            Assert.Contains("<d:GetDeviceInformation/>", body);
            Assert.DoesNotContain("testcamera", body);
            Assert.DoesNotContain(sentinel, body + headers);
            return headers.ToString();
        }

        Assert.DoesNotContain("Authorization:", await ReadPost());
        var first = challenge switch
        {
            "Redirect" => $"307 Temporary Redirect\r\nLocation: {endpoint}other",
            "Oversize" => "200 OK",
            "Basic" => "401 Unauthorized\r\nWWW-Authenticate: Basic realm=\"camera\"",
            _ => "401 Unauthorized\r\nWWW-Authenticate: Digest realm=\"camera\", nonce=\"testnonce\", algorithm=SHA-256, qop=\"auth\""
        };
        var size = challenge == "Oversize" ? 35000 : 0;
        await stream.WriteAsync(Encoding.ASCII.GetBytes($"HTTP/1.1 {first}\r\nContent-Length: {size}\r\n\r\n"), token);
        if (challenge == "Digest")
        {
            Assert.Contains("Authorization: Digest ", await ReadPost());
            await stream.WriteAsync(Encoding.ASCII.GetBytes(
                $"HTTP/1.1 200 OK\r\nContent-Length: {Reply.Length}\r\n\r\n{Reply}"), token);
        }
        var result = await operation;
        Assert.Equal(expected, result.Status);
        Assert.Equal(expected == InspectionStatus.Received, result.Information is not null);
        Assert.False(listener.Pending());
    }
}
