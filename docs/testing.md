# Verification record

| Check | Result |
| --- | --- |
| Roslyn compile of Core, view models and code-behind with nullable warnings as errors | Passed against the installed PowerShell .NET runtime using a generated stub in place of WPF-generated code |
| Offline source test harness | 22 cases passed using the xUnit test source with an offline assertion adapter. Standard xUnit runner pending |
| WPF runtime | Loose XAML parsed, rendered and laid out. All eight sidebar destinations displayed their corresponding section. Light, dark and high-contrast dictionaries loaded. Diagnostics preview and storage estimator commands passed |
| Live Windows LAN probe | Two eligible IPv4 bindings, zero ONVIF replies. No physical C220 identity established |
| Full .NET 10 WPF build and xUnit runner | Pending. Local Windows host has no .NET 10 SDK and the build shell could not resolve external package hosts |
| Windows CI, artifact signing and release | Workflow authored, execution and release verification pending |

## Performance

| Metric | Initial target | Observation |
| --- | --- | --- |
| Discovery duration | Around 3 seconds | 3,071 ms on a live Windows probe with no replies |
| Startup to first layout | Under 1.2 seconds cold | 441–521 ms for representative loose-XAML layout checks in the offline host. Installed-app launch still unmeasured |
| Idle CPU | Under 1% in a 30-second settled interval | Pending installed build |
| Idle working set | Under 125 MiB after settling | Pending installed build |
| Camera overhead during embedded upload | No material degradation of original features | Pending an authorized embedded-agent platform |

## Hardware matrix

| Model | Revision / region | Installed firmware | WS-Discovery, RTSP and authenticated ONVIF | Backup, recovery and Agent |
| --- | --- | --- | --- | --- |
| Tapo C220 | V1 / EU documentation | Unverified on user hardware | Public support reference only | Pending supported procedures and physical verification |
| Tapo C220 | V2 / EU documentation | Unverified on user hardware | Public support reference only | Pending supported procedures and physical verification |
| User's camera | Unknown | Unknown | Discovery produced no identified unit | Blocked |

Before stable release, verify startup, playback, updates, privacy mode and original vendor functions. Use authorized test hardware for camera reboot, network loss, interrupted installation, controlled power loss and recovery. Confirm verified uploads continue while the Windows PC is shut down. Test normal and failure flows per provider, keyboard navigation, screen-reader announcements, multiple monitors and high DPI.
