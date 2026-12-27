using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Net;
using CamVeriq.Core.Devices;
using CamVeriq.Core.Discovery;

namespace CamVeriq.Desktop;

internal static class LivePlayer
{
    public static string Open(IPAddress address, bool highQuality)
    {
        var uri = TapoLive.Address(address, highQuality, LocalSubnet.Active());
        if (uri == null)
            return "Reconnect to the camera’s private network.";
        foreach (var relative in new[] { @"VideoLAN\VLC\vlc.exe", @"DAUM\PotPlayer\PotPlayerMini64.exe", @"DAUM\PotPlayer\PotPlayerMini.exe" })
        foreach (var folder in new[] { Environment.SpecialFolder.ProgramFiles, Environment.SpecialFolder.ProgramFilesX86 })
        {
            var root = Environment.GetFolderPath(folder);
            if (!Path.IsPathFullyQualified(root))
                continue;
            var path = Path.Combine(root, relative);
            if (!File.Exists(path))
                continue;
            try
            {
                var info = new ProcessStartInfo(path) { UseShellExecute = false, WorkingDirectory = Path.GetDirectoryName(path)! };
                bool vlc = path.EndsWith("vlc.exe", StringComparison.OrdinalIgnoreCase);
                if (vlc)
                {
                    info.ArgumentList.Add("--no-qt-recentplay");
                    info.ArgumentList.Add("--rtsp-tcp");
                }
                info.ArgumentList.Add(uri.AbsoluteUri);
                using var process = Process.Start(info);
                if (process != null)
                    return $"Opened {(vlc ? "VLC" : "PotPlayer")}. Enter your Camera Account there if asked. Confirm playback in the player.";
            }
            catch (Exception ex) when (ex is Win32Exception or InvalidOperationException or IOException)
            {
                continue;
            }
        }
        return "Install VLC from VideoLAN in Program Files, then try again.";
    }
}
