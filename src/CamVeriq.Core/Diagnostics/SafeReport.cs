using System.Text.Json;

namespace CamVeriq.Core.Diagnostics;

public static class SafeReport
{
    public static string Create(int discoveredCount, int eligibleInterfaceCount, bool? rtsp, bool? onvif) =>
        JsonSerializer.Serialize(new
        {
            Format = "CamVeriq diagnostics 1",
            OS = "Windows",
            EligibleNetworkInterfaces = eligibleInterfaceCount,
            DiscoveredOnvifEndpoints = discoveredCount,
            LastRtspPortReachable = rtsp,
            LastOnvifPortReachable = onvif
        }, new JsonSerializerOptions { WriteIndented = true });
}
