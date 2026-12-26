using System.Net;
using System.Text;
using CamVeriq.Core.Discovery;
using Xunit;

namespace CamVeriq.Tests;

public sealed class DiscoveryTests
{
    private static readonly IPAddress Source = IPAddress.Parse("192.168.10.24");
    private const string MessageId = "urn:uuid:a333a356-3b1e-4318-8ba0-085d477dd3f2";
    private const string Reply = """
        <s:Envelope xmlns:s="http://www.w3.org/2003/05/soap-envelope" xmlns:a="http://schemas.xmlsoap.org/ws/2004/08/addressing"
          xmlns:d="http://schemas.xmlsoap.org/ws/2005/04/discovery" xmlns:o="http://www.onvif.org/ver10/network/wsdl">
          <s:Header>
            <a:RelatesTo>urn:uuid:a333a356-3b1e-4318-8ba0-085d477dd3f2</a:RelatesTo>
            <a:Action>http://schemas.xmlsoap.org/ws/2005/04/discovery/ProbeMatches</a:Action>
          </s:Header>
          <s:Body><d:ProbeMatches><d:ProbeMatch>
            <d:Types>o:NetworkVideoTransmitter</d:Types>
            <d:Scopes>onvif://www.onvif.org/name/Tapo%20C220 onvif://www.onvif.org/hardware/C220</d:Scopes>
            <d:XAddrs>http://203.0.113.1/onvif/device_service</d:XAddrs>
          </d:ProbeMatch></d:ProbeMatches></s:Body>
        </s:Envelope>
        """;

    [Fact]
    public void CorrelatedReplyUsesPacketSourceAndNeverAdvertisedEndpoint()
    {
        var result = OnvifDiscovery.ParseResponse(Encoding.UTF8.GetBytes(Reply), Source, MessageId);
        Assert.NotNull(result);
        Assert.Equal(Source, result.Address);
        Assert.Equal("Tapo C220", result.Model);
        Assert.Equal("C220", result.HardwareClaim);
    }

    [Fact]
    public void WrongMessageIdIsIgnored()
    {
        Assert.Null(OnvifDiscovery.ParseResponse(Encoding.UTF8.GetBytes(Reply), Source, "urn:uuid:wrong"));
    }

    [Fact]
    public void NonLocalPacketSourceIsIgnored()
    {
        Assert.Null(OnvifDiscovery.ParseResponse(Encoding.UTF8.GetBytes(Reply), IPAddress.Parse("203.0.113.1"), MessageId));
    }

    [Fact]
    public void DocumentTypeAndOversizePacketsAreIgnored()
    {
        const string dtd = "<!DOCTYPE s:Envelope [<!ENTITY junk 'value'>]>";
        Assert.Null(OnvifDiscovery.ParseResponse(Encoding.UTF8.GetBytes(dtd + Reply), Source, MessageId));
        Assert.Null(OnvifDiscovery.ParseResponse(new byte[8193], Source, MessageId));
    }

    [Fact]
    public void ExcessiveNestingIsIgnored()
    {
        string nested = string.Concat(Enumerable.Repeat("<a>", 30)) + string.Concat(Enumerable.Repeat("</a>", 30));
        string input = Reply.Replace("<d:Types>", nested + "<d:Types>", StringComparison.Ordinal);
        Assert.Null(OnvifDiscovery.ParseResponse(Encoding.UTF8.GetBytes(input), Source, MessageId));
    }

    [Theory]
    [InlineData("192.168.10.24", true)]
    [InlineData("192.168.11.24", false)]
    [InlineData("192.168.10.0", false)]
    [InlineData("192.168.10.255", false)]
    [InlineData("192.168.10.5", false)]
    [InlineData("192.168.10.024", false)]
    [InlineData("https://192.168.10.24", false)]
    [InlineData("::ffff:192.168.10.24", false)]
    [InlineData("8.8.8.8", false)]
    public void ManualInputRequiresCanonicalPrivateAddressOnTheConnectedSubnet(string input, bool expected)
    {
        LocalSubnet[] subnets = [new(IPAddress.Parse("192.168.10.5"), 24)];
        Assert.Equal(expected, CameraProbe.TryGetAddress(input, subnets, out _));
    }

    [Fact]
    public async Task OutOfScopeProbeIsRejectedBeforeOpeningSockets()
    {
        LocalSubnet[] subnets = [new(IPAddress.Parse("192.168.10.5"), 24)];
        await Assert.ThrowsAsync<ArgumentException>(() =>
            CameraProbe.CheckAsync(IPAddress.Parse("203.0.113.1"), subnets, CancellationToken.None));
    }

    [Fact]
    public async Task DiscoveryHonorsCallerCancellation()
    {
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => new OnvifDiscovery().DiscoverAsync([], cancellation.Token));
    }
}
