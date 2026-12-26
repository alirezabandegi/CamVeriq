# Cloud integration research

## Google Drive

Use Google's documented desktop OAuth flow with a system browser, local loopback redirect, state and S256 PKCE. Use the per-file Drive scope and application-created items. Register a Google OAuth client, confirm production publishing requirements, and use resumable uploads with protected session URLs. Verify size and the provider's available checksum before marking media as protected. Test refresh expiration, revocation, retries, quotas and account changes.

[Google native OAuth](https://developers.google.com/identity/protocols/oauth2/native-app) · [Google Drive upload guide](https://developers.google.com/workspace/drive/api/guides/manage-uploads)

## Microsoft OneDrive

Evaluate delegated Graph Files.ReadWrite.AppFolder for personal accounts. Use a properly registered public client and a system-browser authorization code flow with PKCE. Start with the dedicated app folder, explicit account selection, disconnect, and provider-approved resumable transfers. Verify provider-specific checksum support and behavior when the app folder is edited through OneDrive.

[Microsoft Graph app folder](https://learn.microsoft.com/en-us/graph/onedrive-sharepoint-appfolder)

## Apple iCloud+

The owner has an existing iCloud+ subscription. CloudKit's documented private database is inside an app container and requires user sign-in. Apple's documented server-to-server key supports its public database. These are separate from iCloud Drive and HomeKit Secure Video. No approved path for unattended camera uploads to this user's private iCloud Drive storage was established.

Before any Apple integration claim, confirm developer membership and terms, authentication lifetime and refresh, asset sizes, quotas, private access, and playback/export behavior using an approved integration. Do not use a CloudKit public database for private recordings.

[CloudKit JS](https://developer.apple.com/documentation/CloudKitJS) · [CloudKit database access](https://developer.apple.com/documentation/cloudkitjs/cloudkit.database)

## Test upload foundation

CamVeriq.Core can send an explicitly requested synthetic test upload using a caller-supplied scoped token. Mock tests exercise Google multipart checksum verification and the OneDrive app-folder lookup and upload. The desktop does not enroll accounts or submit these test uploads yet. OneDrive acceptance without a verified checksum remains a separate result.

## Credential and retention decisions

Windows tokens require DPAPI or Credential Manager. A compatible agent needs a supported secure token store, supervised enrollment and explicit account revocation. Select quotas, schedules, segment lengths and bandwidth limits only after device and provider capabilities are known. Any optional cleanup must require explicit consent and stable CamVeriq-managed remote object identity. Store neither footage nor credentials on CamVeriq infrastructure.
