# Threat model

| Risk | Current boundary | Gate for expanded support |
| --- | --- | --- |
| Malicious or spoofed camera response | Ignore advertised endpoints, correlate replies, require same private subnet, parse bounded XML with DTDs prohibited | Authenticate supported device metadata and revalidate the exact identity before writes |
| Traffic outside the local network | Multicast TTL 1 with a bounded interface count and no address sweep. Direct checks use a selected private IPv4 endpoint and a bound source | Review each adapter's transport, authentication and local failure behavior |
| Module supply-chain tampering | Verification primitive checks application-supplied pinned RSA key, detached signature, SHA-256 digest, exact target, release floor and revocations | Establish reviewed release signing and verified download, extraction and loader boundaries before trusting modules |
| Credential theft and inappropriate access | One-shot local Camera Account prompt, no persisted passwords, HTTP Digest only, no proxy, redirects, Basic or default Windows credentials. Network observers can see the username, challenge response and metadata | Restrict use to trusted networks. Verify secure transport and device identity before expanded operations. Require secure storage and provider revocation tests before cloud enrollment |
| Device damage or stale firmware | No device write, downgrade or firmware installation paths are present | Document original functionality, verify device-specific recovery and test secure updates on physical hardware |
| Media loss or false protection | UI reports direct uploads as unavailable | Verify remote receipt and recover resumable sessions. Test unexpected power, theft simulation, full quota, and repeated reboots |
| Privacy mode or inappropriate recording | Toolbox opens no footage | Establish authoritative privacy-state signal and fail closed during uncertainty |
| Diagnostic disclosure | Export uses typed, allowlisted counts and booleans. The user previews export before saving | Review all new fields before enabling export |
| Shared infrastructure exposure | No telemetry, centralized recordings, or mandatory accounts | Maintain independent camera-to-provider transfers and documented egress |

## Legal review

CamVeriq uses independently developed code and documented interfaces. Check vendor license terms and Finnish and EU obligations before new camera adapters, storage or distribution. Seek a qualified Finnish review before publishing anything that depends on a software-interoperability exception or could affect privacy beyond personal household use. Use appropriate safeguards, deletion controls and scope for recordings.

[EU software protection directive](https://eur-lex.europa.eu/legal-content/EN/TXT/?uri=CELEX%3A32009L0024) · [EDPB video surveillance guidance via Finland's Data Protection Ombudsman](https://www.tietosuoja.fi/app/uploads/sites/25/2026/09/edpb_guidelines_201903_videosurveillance.pdf)
