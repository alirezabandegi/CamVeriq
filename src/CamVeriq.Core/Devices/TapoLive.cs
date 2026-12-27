using System.Net;
using System.Net.Sockets;
using System.Text;
using CamVeriq.Core.Discovery;

namespace CamVeriq.Core.Devices;

public enum StreamResponse { LoginRequired, Available, Refused, Unavailable, Unexpected }

public static class TapoLive
{
    public static Uri? Address(IPAddress target, bool highQuality, IReadOnlyList<LocalSubnet> networks) =>
        TapoInspector.SelectSource(target, networks) == null ? null :
            new Uri($"rtsp://{target}:554/{(highQuality ? "stream1" : "stream2")}");

    // DESCRIBE retrieves stream metadata only. Never follow a server-supplied location or send credentials.
    public static async Task<StreamResponse> CheckAsync(IPAddress target, bool highQuality, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var networks = LocalSubnet.Active();
        var source = TapoInspector.SelectSource(target, networks);
        var uri = Address(target, highQuality, networks);
        if (source is null || uri is null)
            return StreamResponse.Unavailable;
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(token);
        limit.CancelAfter(TimeSpan.FromSeconds(4));
        using var client = new TcpClient(new IPEndPoint(source, 0));
        try
        {
            await client.ConnectAsync(target, 554, limit.Token);
            var connection = client.GetStream();
            var request = Encoding.ASCII.GetBytes($"DESCRIBE {uri.AbsoluteUri} RTSP/1.0\r\nCSeq: 1\r\nAccept: application/sdp\r\n\r\n");
            await connection.WriteAsync(request, limit.Token);
            return await ReadStatusAsync(connection, limit.Token);
        }
        catch (OperationCanceledException) when (!token.IsCancellationRequested)
        {
            return StreamResponse.Unavailable;
        }
        catch (Exception ex) when (ex is IOException or SocketException)
        {
            return StreamResponse.Unavailable;
        }
    }

    internal static async Task<StreamResponse> ReadStatusAsync(Stream stream, CancellationToken token)
    {
        byte[] buffer = new byte[8192];
        int used = 0;
        while (used < buffer.Length)
        {
            var n = await stream.ReadAsync(buffer.AsMemory(used), token);
            if (n == 0)
                break;
            used += n;
            var end = buffer.AsSpan(0, used).IndexOf("\r\n\r\n"u8);
            if (end < 0)
                continue;
            var lines = Encoding.ASCII.GetString(buffer, 0, end).Split("\r\n");
            var sequence = lines.Where(x => x.StartsWith("CSeq:", StringComparison.OrdinalIgnoreCase)).ToArray();
            if (sequence.Length != 1 || sequence[0][5..].Trim() != "1")
                return StreamResponse.Unexpected;
            return lines[0].Split(' ', 3) switch
            {
                ["RTSP/1.0", "401", ..] => StreamResponse.LoginRequired,
                ["RTSP/1.0", "403", ..] => StreamResponse.Refused,
                ["RTSP/1.0", "200", ..] when lines.Any(line =>
                    line.Equals("Content-Type: application/sdp", StringComparison.OrdinalIgnoreCase)) => StreamResponse.Available,
                _ => StreamResponse.Unexpected
            };
        }
        return StreamResponse.Unexpected;
    }
}
