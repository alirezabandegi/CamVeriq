# CamVeriq

**Your Camera. Your Cloud. Your Control.**

CamVeriq is a Windows 11 toolbox for discovering your cameras, checking their local capabilities, and preparing for direct backups to personal cloud storage. The long-term architecture runs an embedded Cloud Agent on a compatible camera after a one-time desktop setup.

![CamVeriq overview in light mode](docs/images/overview.png)

## Development milestone 0.1

| Capability | Current state |
| --- | --- |
| Native Windows toolbox | WPF source with light, dark, system and high-contrast themes |
| Local discovery | Bounded ONVIF WS-Discovery over private IPv4 Wi-Fi or Ethernet |
| Manual inspection | Checks reachability of TP-Link's documented RTSP and ONVIF ports |
| Live view | Checks a C220 stream and opens an installed VLC or PotPlayer. Requires separate Camera Account and a trusted LAN. Playback unverified |
| Axis storage | Checks native remote recording interfaces over HTTPS or from a saved discovery file. [Platform findings](docs/direct-recording.md) |
| CamVeriq Inspector | Experimental ONVIF device information request using a one-time Camera Account. Tested against a simulated HTTP Digest endpoint |
| Offline firmware comparison | Compares the exact EU revision and firmware text with bundled TP-Link examples. No automatic updates or installation |
| Compatibility | TP-Link Tapo C220 V1 and V2 research with revision-specific references |
| Diagnostics | Preview and export a local JSON report containing counts and reachability flags |
| Recording storage estimate | Estimate daily, monthly and retained recording capacity from bitrate and active hours |
| Upload queue and module verification | Core primitives tested with synthetic inputs. Production agent and module distribution remain gated |
| Direct cloud upload | Unavailable. No Tapo C220 onboard installation and recovery path has been verified |
| Cloud accounts | Synthetic test-upload adapters for Google Drive and OneDrive. Account enrollment pending. Apple iCloud under research |
| Installation download | [Windows x64 development prereleases](https://github.com/alirezabandegi/CamVeriq/releases). Requires .NET 10 Desktop Runtime. Signed installer and hardware-verified release pending |

### Try the Windows toolbox

On Windows 11 x64 install the [x64 .NET 10 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/10.0), verify the ZIP checksum on the release page, extract all files and open `CamVeriq.exe`. The development packages are unsigned.

Starting with alpha 2, **Compatibility** lets you compare the label and Tapo app information offline. For an optional read-only network check, see the [C220 Inspector instructions and limitations](docs/tapo-c220.md#read-camera-details). Use only your own trusted private network. The local HTTP exchange is unencrypted.

### Build on Windows

Install the current security-patched [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0).

```powershell
dotnet restore CamVeriq.slnx
dotnet build CamVeriq.slnx -c Release --no-restore
dotnet test CamVeriq.slnx -c Release --no-build
dotnet run --project src/CamVeriq.Desktop
```

Open **Devices** and use **Discover cameras** on your own private LAN. You can also enter the camera's IPv4 address manually. The Camera Inspector distinguishes a discovery reply or open port from verified identity and exact firmware compatibility. See the [TP-Link setup guide](https://www.tp-link.com/nordic/support/faq/2680/) for the camera account used by authorized third-party clients.

- [Architecture and roadmap](docs/architecture.md)
- [Tapo C220 research](docs/tapo-c220.md)
- [Hardware test matrix and performance](docs/testing.md)
- [Cloud integration research](docs/cloud-research.md)
- [Threat model](docs/threat-model.md)
- [Security](SECURITY.md) · [Privacy](PRIVACY.md) · [Contributing](CONTRIBUTING.md) · [License](LICENSE)
