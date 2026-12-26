using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Xml;
using System.Xml.Linq;

namespace CamVeriq.Core.Discovery;

public sealed record DiscoveredCamera(IPAddress Address, string? Manufacturer, string? Model, string? HardwareClaim);

public sealed class OnvifDiscovery
{
    private static readonly IPEndPoint Multicast = new(IPAddress.Parse("239.255.255.250"), 3702);
    private static readonly XNamespace Soap = "http://www.w3.org/2003/05/soap-envelope";
    private static readonly XNamespace Addressing = "http://schemas.xmlsoap.org/ws/2004/08/addressing";
    private static readonly XNamespace Discovery = "http://schemas.xmlsoap.org/ws/2005/04/discovery";
    private const int MaxDatagramBytes = 8192;
    private const int MaxResponsesPerInterface = 64;

    public async Task<IReadOnlyList<DiscoveredCamera>> DiscoverAsync(
        IReadOnlyList<LocalSubnet> subnets, CancellationToken cancellationToken)
    {
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        deadline.CancelAfter(TimeSpan.FromSeconds(3));
        var responses = await Task.WhenAll(subnets.Take(4).Select(subnet => ProbeAsync(subnet, deadline.Token)));
        cancellationToken.ThrowIfCancellationRequested();
        return responses.SelectMany(result => result)
            .DistinctBy(camera => camera.Address)
            .OrderBy(camera => camera.Address.ToString(), StringComparer.Ordinal)
            .ToArray();
    }

    private static async Task<IReadOnlyList<DiscoveredCamera>> ProbeAsync(LocalSubnet subnet, CancellationToken cancellationToken)
    {
        var cameras = new List<DiscoveredCamera>();
        string messageId = "urn:uuid:" + Guid.NewGuid().ToString();
        try
        {
            using var socket = new UdpClient(new IPEndPoint(subnet.Address, 0));
            socket.Client.SetSocketOption(SocketOptionLevel.IP, SocketOptionName.MulticastInterface,
                subnet.Address.GetAddressBytes());
            socket.Client.SetSocketOption(SocketOptionLevel.IP, SocketOptionName.MulticastTimeToLive, 1);
            byte[] payload = CreateProbe(messageId);
            await socket.SendAsync(payload.AsMemory(), Multicast, cancellationToken);

            for (int i = 0; i < MaxResponsesPerInterface; i++)
            {
                UdpReceiveResult packet = await socket.ReceiveAsync(cancellationToken);
                if (!subnet.Contains(packet.RemoteEndPoint.Address))
                    continue;

                var camera = ParseResponse(packet.Buffer, packet.RemoteEndPoint.Address, messageId);
                if (camera is not null)
                    cameras.Add(camera);
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // Keep responses received before the shared deadline.
        }
        catch (SocketException)
        {
            // Other interfaces can still return useful results.
            return cameras;
        }
        return cameras;
    }



    private static byte[] CreateProbe(string messageId)
    {
        var message = new XElement(Soap + "Envelope",
            new XAttribute(XNamespace.Xmlns + "dn", "http://www.onvif.org/ver10/network/wsdl"),
            new XElement(Soap + "Header",
                new XElement(Addressing + "MessageID", messageId),
                new XElement(Addressing + "To", "urn:schemas-xmlsoap-org:ws:2005:04:discovery"),
                new XElement(Addressing + "Action", Discovery.NamespaceName + "/Probe")),
            new XElement(Soap + "Body",
                new XElement(Discovery + "Probe",
                    new XElement(Discovery + "Types", "dn:NetworkVideoTransmitter"))));
        return Encoding.UTF8.GetBytes(message.ToString(SaveOptions.DisableFormatting));
    }

    public static DiscoveredCamera? ParseResponse(byte[] datagram, IPAddress source, string messageId)
    {
        if (datagram.Length is 0 or > MaxDatagramBytes || !LocalSubnet.IsPrivateV4(source))
            return null;

        try
        {
            using var stream = new MemoryStream(datagram, writable: false);
            using var reader = XmlReader.Create(stream, new XmlReaderSettings
            {
                DtdProcessing = DtdProcessing.Prohibit,
                XmlResolver = null,
                MaxCharactersInDocument = MaxDatagramBytes
            });
            // Bound nesting before materializing untrusted XML.
            while (reader.Read())
            {
                if (reader.Depth > 24)
                    return null;
            }
            stream.Position = 0;
            using var bounded = XmlReader.Create(stream, reader.Settings!);
            var envelope = XDocument.Load(bounded).Root;
            if (envelope?.Name != Soap + "Envelope")
                return null;

            var header = envelope.Element(Soap + "Header");
            if ((string?)header?.Element(Addressing + "RelatesTo") != messageId ||
                (string?)header?.Element(Addressing + "Action") != Discovery.NamespaceName + "/ProbeMatches")
                return null;

            var matches = envelope.Element(Soap + "Body")?.Element(Discovery + "ProbeMatches");
            foreach (var match in matches?.Elements(Discovery + "ProbeMatch") ?? [])
            {
                string scopes = (string?)match.Element(Discovery + "Scopes") ?? "";
                string[] entries = scopes.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
                if (!entries.Any(entry => entry.StartsWith("onvif://www.onvif.org/", StringComparison.Ordinal)) &&
                    !IsOnvifTransmitter(match.Element(Discovery + "Types")))
                    continue;

                string? hardware = ScopeValue(entries, "hardware");
                return new DiscoveredCamera(source, ScopeValue(entries, "manufacturer"),
                    ScopeValue(entries, "name"), hardware);
            }
        }
        catch (XmlException)
        {
            // Invalid discovery replies are ignored.
        }
        return null;
    }

    private static bool IsOnvifTransmitter(XElement? types)
    {
        return types?.Value.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Any(type =>
        {
            int colon = type.IndexOf(':');
            if (colon < 1 || type[(colon + 1)..] != "NetworkVideoTransmitter")
                return false;
            string prefix = type[..colon];
            return types.GetNamespaceOfPrefix(prefix)?.NamespaceName == "http://www.onvif.org/ver10/network/wsdl";
        }) == true;
    }

    private static string? ScopeValue(string[] entries, string key)
    {
        string prefix = "onvif://www.onvif.org/" + key + "/";
        string? scope = entries.FirstOrDefault(entry => entry.StartsWith(prefix, StringComparison.Ordinal));
        if (scope is null)
            return null;

        string value = Uri.UnescapeDataString(scope[prefix.Length..]).Trim();
        return value.Length is > 0 and <= 80 && value.All(ch =>
            char.IsLetterOrDigit(ch) || ch is ' ' or '-' or '_' or '.') ? value : null;
    }
}
