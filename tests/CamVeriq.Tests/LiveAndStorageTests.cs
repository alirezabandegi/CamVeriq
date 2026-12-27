using System.Net;
using System.Text;
using System.Text.Json;
using CamVeriq.Core.Devices;
using CamVeriq.Core.Discovery;
using Xunit;

namespace CamVeriq.Tests;

public class LiveAndStorageTests
{
    [Theory]
    [InlineData(true, "/stream1")]
    [InlineData(false, "/stream2")]
    public void StreamIsLocalAndCredentialFree(bool high, string path)
    {
        LocalSubnet[] networks = [new(IPAddress.Parse("192.168.10.5"), 24)];
        var uri = TapoLive.Address(IPAddress.Parse("192.168.10.40"), high, networks);
        Assert.NotNull(uri);
        Assert.Equal(554, uri.Port);
        Assert.Equal(path, uri.AbsolutePath);
        Assert.Empty(uri.UserInfo);
        Assert.Null(TapoLive.Address(IPAddress.Parse("203.0.113.1"), high, networks));
    }

    [Theory]
    [InlineData("RTSP/1.0 401 Unauthorized", "1", StreamResponse.LoginRequired)]
    [InlineData("RTSP/1.0 200 OK", "1", StreamResponse.Available)]
    [InlineData("RTSP/1.0 403 Forbidden", "1", StreamResponse.Refused)]
    [InlineData("RTSP/1.0 302 Found", "1", StreamResponse.Unexpected)]
    [InlineData("RTSP/1.0 200 OK", "2", StreamResponse.Unexpected)]
    [InlineData("HTTP/1.1 200 OK", "1", StreamResponse.Unexpected)]
    public async Task ValidatesReply(string status, string sequence, StreamResponse expected)
    {
        using var stream = new MemoryStream(Encoding.ASCII.GetBytes($"{status}\r\nCSeq: {sequence}\r\nContent-Type: application/sdp\r\n\r\n"));
        Assert.Equal(expected, await TapoLive.ReadStatusAsync(stream, default));
    }

    [Fact]
    public async Task BoundedRead()
    {
        using var stream = new MemoryStream(new byte[9999]);
        Assert.Equal(StreamResponse.Unexpected, await TapoLive.ReadStatusAsync(stream, default));
        Assert.Equal(8192, stream.Position);
    }

    [Fact]
    public void RequiresBothExactLocalPaths()
    {
        const string input = """
            {"remote-object-storage":{"v1":{"rest_api":"/config/rest/remote-object-storage/v1"}},
            "recording-group":{"v2":{"rest_api":"/config/rest/recording-group/v2"}}}
            """;
        Assert.Equal(new AxisStorage(true, true), AxisStorage.Parse(Encoding.UTF8.GetBytes(input)));
        Assert.Equal(new AxisStorage(false, false), AxisStorage.Parse(Encoding.UTF8.GetBytes(input.Replace("/config", "https://example.org/config"))));
        Assert.Throws<JsonException>(() => AxisStorage.Parse(new byte[262145]));
        Assert.Throws<JsonException>(() => AxisStorage.Parse("{\"a\":1,\"a\":2}"u8.ToArray()));
    }
}
