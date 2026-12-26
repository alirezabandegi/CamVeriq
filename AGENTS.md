# CamVeriq development rules

- Build the C#/.NET 10 WPF Windows 11 toolbox and keep the future embedded agent independent.
- Read manufacturer and provider documentation. Use authorized interfaces. Require exact hardware, region, installed firmware and evidence before marking a camera operation Verified.
- Treat camera packets, cloud responses, downloaded manifests and packages as untrusted. Bind discovery to permitted local interfaces, use fixed bounded operations, validate inputs and support cancellation.
- Require a trusted signed module, a documented installation method, verified backup and tested recovery, safe camera resources, and explicit authorization before device modification. Never bypass signatures, startup protections, access controls or manufacturer update behavior.
- Keep secrets out of logs, diagnostics, URLs and commits. Use Windows DPAPI or Credential Manager for any production desktop credentials. Keep diagnostics local and previewable. Preserve zero telemetry.
- Keep official updates available. Gate agent reactivation on health and compatibility checks. Use only provider-approved cloud authorization and the least available privileges.
- Use Bash or PowerShell only for development automation where useful. Ordinary users run the WPF app with its Windows runtime.
- Keep the interface original, minimal, keyboard-accessible and readable in light, dark and high contrast. Treat hardware, provider and build claims as evidence-dependent.
- Run relevant tests and document failures, any simulated behavior, and hardware or release gates before reporting completion. Keep compatibility and changelog current.
- Keep private recordings, backups, proprietary firmware, private device identifiers and credentials out of Git and public issues.
