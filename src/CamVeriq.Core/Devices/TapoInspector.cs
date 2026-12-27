using System.Net;
using System.Net.Sockets;
using System.Security;
using System.Text;
using System.Xml;
using System.Xml.Linq;
using CamVeriq.Core.Discovery;

namespace CamVeriq.Core.Devices;

public sealed record DeviceInformation(string Manufacturer, string Model, string Firmware, string? HardwareId)
{
    public override string ToString() => "Camera-reported device information";
}

public enum InspectionStatus { Received, InvalidInput, AccessDenied, Unsupported, InvalidResponse, Timeout, Unreachable }

public sealed record InspectionResult(InspectionStatus Status, DeviceInformation? Information = null);

public static class TapoInspector
{
    private const int MaxBytes = 32 * 1024;
    private const string Device = "http://www.onvif.org/ver10/device/wsdl";
    private const string Soap = "http://www.w3.org/2003/05/soap-envelope";
    private const string RequestXml = $"""
        <s:Envelope xmlns:s="{Soap}" xmlns:d="{Device}">
          <s:Body><d:GetDeviceInformation/></s:Body>
        </s:Envelope>
        """;

    public static async Task<InspectionResult> ReadAsync(IPAddress address, string user, SecureString password,
        CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var local = SelectSource(address, LocalSubnet.Active());
        if (local is null || !ValidAccount(user, password))
            return new(InspectionStatus.InvalidInput);

        var endpoint = new Uri($"http://{address}:2020/onvif/device_service");
        var account = new NetworkCredential(user, password);
        try
        {
            using var handler = CreateHandler(local, new IPEndPoint(address, 2020), endpoint, account);
            return await RequestAsync(handler, endpoint, token).ConfigureAwait(false);
        }
        finally
        {
            account.Password = string.Empty;
        }
    }

    internal static IPAddress? SelectSource(IPAddress address, IReadOnlyList<LocalSubnet> networks) =>
        networks.Any(network => network.Address.Equals(address)) ? null :
        networks.Where(network => LocalSubnet.IsPrivateV4(network.Address) && network.Contains(address))
            .OrderByDescending(network => network.PrefixLength).FirstOrDefault()?.Address;

    internal static bool ValidAccount(string user, SecureString password) =>
        !string.IsNullOrWhiteSpace(user) && user.Length <= 64 && password.Length is > 0 and <= 128 &&
        user.All(c => c is >= '!' and <= '~' and not ('"' or '\\' or ':' or '@'));

    internal static SocketsHttpHandler CreateHandler(IPAddress local, IPEndPoint target, Uri endpoint,
        NetworkCredential? account)
    {
        var credentials = account is null ? null : new CredentialCache { { endpoint, "Digest", account } };
        return new SocketsHttpHandler
        {
            AllowAutoRedirect = false,
            UseCookies = false,
            UseProxy = false,
            PreAuthenticate = false,
            Credentials = credentials,
            MaxResponseHeadersLength = 12,
            MaxResponseDrainSize = MaxBytes,
            ConnectTimeout = TimeSpan.FromSeconds(2),
            ConnectCallback = async (context, token) =>
            {
                if (context.DnsEndPoint.Host != target.Address.ToString() || context.DnsEndPoint.Port != target.Port)
                    throw new HttpRequestException("Unexpected camera destination.");
                var socket = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
                try
                {
                    socket.Bind(new IPEndPoint(local, 0));
                    await socket.ConnectAsync(target, token).ConfigureAwait(false);
                    return new NetworkStream(socket, ownsSocket: true);
                }
                catch
                {
                    socket.Dispose();
                    throw;
                }
            }
        };
    }

    internal static async Task<InspectionResult> RequestAsync(HttpMessageHandler handler, Uri endpoint,
        CancellationToken token)
    {
        using var client = new HttpClient(handler, disposeHandler: false) { MaxResponseContentBufferSize = MaxBytes };
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(token);
        deadline.CancelAfter(TimeSpan.FromSeconds(5));
        using var request = new HttpRequestMessage(HttpMethod.Post, endpoint)
        {
            Content = new StringContent(RequestXml, Encoding.UTF8, "application/soap+xml")
        };
        request.Content.Headers.ContentType!.Parameters.Add(new("action", $"\"{Device}/GetDeviceInformation\""));
        try
        {
            using var response = await client.SendAsync(request, deadline.Token).ConfigureAwait(false);
            if (response.StatusCode is HttpStatusCode.Forbidden or HttpStatusCode.Unauthorized)
                return new(InspectionStatus.AccessDenied);
            if (response.StatusCode != HttpStatusCode.OK)
                return new(InspectionStatus.Unsupported);

            var data = await response.Content.ReadAsByteArrayAsync(deadline.Token).ConfigureAwait(false);
            try { return Parse(data); }
            finally { Array.Clear(data); }
        }
        catch (OperationCanceledException) when (!token.IsCancellationRequested)
        {
            return new(InspectionStatus.Timeout);
        }
        catch (HttpRequestException ex) when (ex.HttpRequestError == HttpRequestError.ConfigurationLimitExceeded)
        {
            return new(InspectionStatus.InvalidResponse);
        }
        catch (Exception ex) when (ex is HttpRequestException or IOException or SocketException or FormatException)
        {
            return new(InspectionStatus.Unreachable);
        }
    }

    internal static InspectionResult Parse(byte[] data)
    {
        var invalid = new InspectionResult(InspectionStatus.InvalidResponse);
        if (data.Length is 0 or > MaxBytes)
            return invalid;
        try
        {
            using var stream = new MemoryStream(data);
            var settings = new XmlReaderSettings
            {
                XmlResolver = null, DtdProcessing = DtdProcessing.Prohibit, MaxCharactersInDocument = MaxBytes
            };
            using (var probe = XmlReader.Create(stream, settings))
                while (probe.Read())
                    if (probe.Depth > 12)
                        return invalid;

            stream.Position = 0;
            using var reader = XmlReader.Create(stream, settings);
            var root = XElement.Load(reader);
            XNamespace soap = Soap;
            XNamespace device = Device;
            if (root.Name != soap + "Envelope" || root.Elements(soap + "Body").Count() != 1)
                return invalid;
            var body = root.Element(soap + "Body")!;
            var reply = body.Elements().FirstOrDefault();
            if (reply?.Name != device + "GetDeviceInformationResponse" || body.Elements().Skip(1).Any())
                return invalid;

            string? Field(string name)
            {
                var fields = reply.Elements(device + name).ToArray();
                if (fields.Length != 1 || fields[0].HasElements)
                    return null;
                string value = fields[0].Value.Trim();
                return value.Length is > 0 and <= 96 &&
                    value.All(c => char.IsAsciiLetterOrDigit(c) || " ._()-/,+:#".Contains(c)) ? value : null;
            }

            if (Field("Manufacturer") is not { } maker || Field("Model") is not { } model ||
                Field("FirmwareVersion") is not { } firmware || reply.Elements(device + "HardwareId").Count() > 1)
                return invalid;
            // Do not expose the serial number or retain the SOAP response.
            return new(InspectionStatus.Received, new(maker, model, firmware, Field("HardwareId")));
        }
        catch (XmlException)
        {
            return invalid;
        }
    }
}
