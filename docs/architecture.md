# Architecture and roadmap

CamVeriq Desktop owns WPF, MVVM commands, diagnostic preview and local appearance preferences. CamVeriq.Core owns private-network policy, discovery parsing, fixed-port checks, capability mapping, diagnostics, storage estimates, signed-module verification and an independent queue primitive. The toolbox starts no background service and stores no cloud tokens.

## Data flow

The Windows toolbox initiates local discovery and prepares configuration. On a future supported device, a separately built agent will receive configuration through a manufacturer-authorized installer. It will consume recordings through documented local interfaces and upload them directly over TLS to the user's provider. The desktop is outside the runtime video path.

Over the LAN, WS-Discovery replies are correlated by message identifier, accepted only from directly connected private IPv4 subnets, parsed with DTDs prohibited, and bounded by deadline, datagram size, XML nesting and response count. Advertised network destinations are ignored. Direct checks contact only ports 554 and 2020 on a user-selected same-subnet IP and send no application request.

After separate confirmation, TapoInspector sends only GetDeviceInformation to the selected private address on port 2020. A fresh .NET HTTP handler pins the socket destination and local interface, disables proxy, redirects and cookies, and scopes credentials to Digest authentication. The total deadline is five seconds. Headers are limited to 12 KiB, the buffered body to 32 KiB and XML depth to 12. The interface treats all returned fields as claims. An unauthenticated success can also supply metadata. The offline firmware lookup uses the embedded compatibility registry and cannot enable writes.

The future stable module loader must use exact device identity, signed reviewed release artifacts, pinned keys, rollback and revocation policy, and bounded package validation. The current verifier handles signature, version, exact module and device identity, and package hash. It does not download, load, extract or execute modules.

The development queue stores synthetic job metadata only. It supports a single worker, exclusive process ownership, atomic ledger replacement, delayed retries, idempotency for queued identifiers, and receipt digest comparison. A tested camera filesystem, persistent recording spool, provider-specific resumable sessions, durable remote identity and remote checksum evidence are required before the queue can protect real footage.

## Roadmap

| Milestone | Work and release evidence |
| --- | --- |
| Foundation | Native shell, safe local discovery, tests, CI and documentation. Verify a Windows SDK build and public repository workflow |
| C220 inspection | Verify the experimental Digest reader, exact firmware and device tuple on V1/V2 hardware |
| Cloud infrastructure | Register native clients, verify OAuth and test uploads, add account lifecycle, restricted destinations and resumable transfer |
| Embedded agent | Require supported installation, protected credential store, privacy-mode controls and physical recovery testing. Evaluate Rust or Go once platform constraints are known |
| Update compatibility | Verify agent fail-safe behavior and original camera functionality across official firmware updates |
| Expansion | Evaluate additional hardware/providers, device modules and optional client-side encryption through audited libraries |
| Stable release | Ship signed artifacts and SBOM after end-to-end cold-start, outage, recovery and PC-off direct upload tests pass |

The architecture intentionally stages network inspectors, cloud components, signed module distribution and agent runtime behind separate boundaries. Keep the desktop package small and split device-specific adapters into independently maintained modules when supported deployment exists.
