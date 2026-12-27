# Verification record

## 0.1.0-alpha.3

Windows Release build passed with 74 local tests. New coverage checks fixed stream paths, private address boundaries, missing or incorrect RTSP responses, buffer limits and the Axis service pair. Physical C220 playback could not be established in the restricted test environment. No Axis hardware or remote recording destination was available. See [direct recording](direct-recording.md).

## 0.1.0-alpha.2

The Windows 11 Release build with SDK 10.0.405 passed with zero compiler warnings and errors. All 64 tests passed locally, including 63 core cases and one compiled WPF smoke test. The local run used the offline package feed. The CI restore enables auditing.

The loopback fixture exercised real HTTP framing and a synthetic Digest challenge, checked that the initial request carried no credentials, and tested Basic rejection, redirect refusal and oversized responses. It did not validate a real account or establish physical compatibility. Other checks covered malformed XML, cancellation, target restrictions and EU firmware comparisons. The WPF test covered confirmation, clearing account fields on collapse, navigation and deselection, diagnostic exclusion and offline form bindings.

The repeat discovery probe on two eligible bindings took 3,016 ms and found no ONVIF replies. No real credentials were used. No firmware, hardware revision, backup, recovery or direct upload was verified.

The extracted Windows x64 binaries reached input idle in 382 ms in a hidden benchmark window with .NET Desktop Runtime 10.0.16. After 10 seconds settling, the 30-second idle sample used 0.104% of one core and finished at 117.2 MiB working set. These are single-machine observations. The final ZIP includes the same tested binaries and three text files. All eight files passed extraction and hash comparison.

The unsigned development archive is 145,354 bytes. Its SHA-256 is `9f7965f96e537d8acbb2c032670f01acb05f0c2002961d469588a7e75b004249`.

## 0.1.0-alpha.1

| Check | Result |
| --- | --- |
| Windows 11 Release build | .NET SDK 10.0.405. All four solution projects built with warnings treated as errors. Zero compiler warnings and errors |
| Standard xUnit runner | 30 passed, zero failed, zero skipped. 29 core cases and one compiled WPF smoke test |
| Compiled WPF | All eight destinations showed the assigned page. Light, dark and high-contrast resources loaded. Diagnostics preview and storage estimator commands passed |
| Provider test uploads | Mock transports passed for Google Drive multipart upload, OneDrive app-folder resolution and test upload, checksum validation, bounded malformed responses and failure statuses. Real account authorization and provider uploads remain unverified |
| Windows package | Extracted and launched the x64 development ZIP with .NET Desktop Runtime 10.0.16. ZIP contains eight files and requires the .NET 10 Desktop Runtime |
| Dependencies | All 15 test package signatures verified with NuGet against an offline revocation cache. The CI configuration requests online NuGet vulnerability auditing |
| Live Windows LAN probe | Two eligible IPv4 bindings, zero ONVIF replies. No physical C220 identity established |
| GitHub CI and release | Windows CI passed on the development branch and verification pull request. The [v0.1.0-alpha.1 prerelease](https://github.com/alirezabandegi/CamVeriq/releases/tag/v0.1.0-alpha.1) contains the verified ZIP. GitHub's published digest matches the local digest. Signing and stable release verification remain pending |
| Repository security | Main-branch protection requires a pull request and successful Windows build. CodeQL default setup, dependency graph, Dependabot alerts and updates, private vulnerability reporting, and secret push protection are enabled |

The development ZIP is 133,978 bytes. Its SHA-256 is `338583dab2cd473b81b20cde195e035c5f2fc25e589a33a7d89a4404c04b70c2`.

## Performance

| Metric | Initial target | Observation |
| --- | --- | --- |
| Discovery duration | Around 3 seconds | 3,071 ms on one live probe with no replies |
| Startup to first input idle | Under 1.2 seconds | 363 ms from the publish directory and 694 ms from a fresh extraction. Both processes were launched in a hidden benchmark window |
| Idle CPU | Under 1% of one core over 30 seconds | 1.874% after 3 seconds of settling. Rounded to 0.000% after 10 seconds on the repeat run from the extracted archive |
| Idle working set | Under 125 MiB after settling | 120.3 MiB and 116.1 MiB respectively |
| Camera overhead during embedded upload | No material degradation of original features | Pending an authorized embedded-agent platform |

## Hardware matrix

| Model | Revision / region | Installed firmware | WS-Discovery, RTSP and authenticated ONVIF | Backup, recovery and Agent |
| --- | --- | --- | --- | --- |
| Tapo C220 | V1 / EU documentation | Unverified on user hardware | Public support reference only | Pending supported procedures and physical verification |
| Tapo C220 | V2 / EU documentation | Unverified on user hardware | Public support reference only | Pending supported procedures and physical verification |
| User's camera | Unknown | Unknown | Discovery produced no identified unit | Blocked |

Before stable release, verify startup, playback, updates, privacy mode and original vendor functions. Use authorized test hardware for camera reboot, network loss, interrupted installation, controlled power loss and recovery. Confirm verified uploads continue while the Windows PC is shut down. Test normal and failure flows per provider, keyboard navigation, screen-reader announcements, multiple monitors and high DPI.
