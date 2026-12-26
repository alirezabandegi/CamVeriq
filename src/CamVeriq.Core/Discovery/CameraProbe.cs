using System.Net;
using System.Net.Sockets;

namespace CamVeriq.Core.Discovery;

public sealed record PortStatus(bool RtspReachable, bool OnvifReachable);

public static class CameraProbe
{
    public static bool TryGetAddress(string input, IReadOnlyList<LocalSubnet> subnets, out IPAddress? address)
    {
        address = null;
        if (!IPAddress.TryParse(input.Trim(), out var parsed) || parsed.ToString() != input.Trim() ||
            !subnets.Any(subnet => subnet.Contains(parsed)))
            return false;
        address = parsed;
        return true;
    }

    public static async Task<PortStatus> CheckAsync(IPAddress address, IReadOnlyList<LocalSubnet> subnets,
        CancellationToken cancellationToken)
    {
        var subnet = subnets.FirstOrDefault(candidate => candidate.Contains(address));
        if (subnet is null)
            throw new ArgumentException("Enter a camera address on a connected private IPv4 subnet.", nameof(address));

        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        deadline.CancelAfter(TimeSpan.FromSeconds(2));
        var rtsp = CheckPortAsync(subnet.Address, address, 554, deadline.Token);
        var onvif = CheckPortAsync(subnet.Address, address, 2020, deadline.Token);
        await Task.WhenAll(rtsp, onvif);
        cancellationToken.ThrowIfCancellationRequested();
        return new PortStatus(await rtsp, await onvif);
    }

    private static async Task<bool> CheckPortAsync(IPAddress local, IPAddress target, int port, CancellationToken token)
    {
        using var client = new TcpClient(new IPEndPoint(local, 0));
        try
        {
            await client.ConnectAsync(target, port, token);
            return true;
        }
        catch (SocketException)
        {
            return false;
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested)
        {
            return false;
        }
    }
}
