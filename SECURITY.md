# Security policy

CamVeriq is under active development. Submit vulnerabilities through [GitHub private vulnerability reporting](https://github.com/alirezabandegi/CamVeriq/security/advisories/new) once available. Include the affected commit, scope, reproducibility details and impact. Keep camera credentials, tokens, private addresses and recordings confidential.

The toolbox performs local read-only discovery, fixed-port reachability and optional ONVIF information requests. Treat camera identity and metadata as untrusted. The experimental HTTP Digest client has no encrypted channel or server authentication. Use a strong, unique camera password on a trusted LAN only. Never expose the camera ports to the internet. The toolbox does not expose a server, install firmware or enroll cloud accounts.

Read the [threat model](docs/threat-model.md) for boundaries and release gates.
