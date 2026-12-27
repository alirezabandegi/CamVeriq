# Privacy

CamVeriq sends no telemetry and uses no analytics or CamVeriq account. The development toolbox opens outbound connections only when you start local discovery, check a selected local address, or open a support link in your browser.

Local preferences are stored under the Windows profile in LocalAppData/CamVeriq. Camera rows and firmware comparison inputs are session-only. The app does not stream footage, upload recordings or store private camera backups.

Reading device information is optional and requires confirmation of the selected address. CamVeriq uses your separate Camera Account for one local HTTP Digest operation. It clears the form and does not persist the credentials. The unencrypted exchange can expose the username, authentication exchange and device metadata to others on the network. The ONVIF response may include a serial number. CamVeriq omits that field from the displayed result. It keeps the reported manufacturer, model, firmware and optional hardware ID in memory until a new reading, a selection change or exit. No camera data is sent to GitHub by the Inspector.

The diagnostic preview is generated from a fixed schema. It contains interface and discovery counts and optional port-reachability flags. It excludes device names, network addresses, identifiers, account data and file paths. Reports remain local unless you separately share them.

Live view sends the selected private stream address to an external player. That player handles credentials and footage, may retain history, and continues separately until closed. CamVeriq does not pass passwords to the player. RTSP is unencrypted. The Axis check uses a user-specified local HTTPS endpoint without credentials or a locally selected JSON file. Neither result is included in diagnostic reports.

Future direct uploads require explicit user authorization and a documented camera-to-provider data path.
