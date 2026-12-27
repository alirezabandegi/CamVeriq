# Tapo C220 research

TP-Link describes the Tapo C220 as a 2K QHD pan/tilt indoor Wi-Fi camera. The regional pages separately document the EU V1 and V2 firmware tracks. Public release-note snapshots differ. V1 lists 1.4.4 Build 260515 and V2 lists 1.3.2 Build 261029. Neither release note identifies the firmware on the user's camera.

| Capability | Evidence and consequence |
| --- | --- |
| Local stream and management | TP-Link documents RTSP on port 554 and ONVIF Profile S on port 2020 for supported models, using a distinct camera account created in the Tapo app. Physical validation is pending |
| Live stream | Optional RTSP DESCRIBE check followed by VLC or PotPlayer for stream1 or stream2. The external player controls authentication and playback. No physical video frames verified |
| Revision and region | Confirm on the physical label or in the Tapo app. A discovered model or hardware scope is an unverified claim |
| Processor, OS and flash layout | Unverified for the exact unit. No agent binary or flash assumptions |
| Configuration export and complete firmware backup | An authorized and supported method has not been verified |
| Recovery | No tested official procedure for restoring a complete image was identified. Treat factory reset as a distinct operation |
| Official updates | Follow TP-Link's documented update process for the matching revision. CamVeriq does not participate in device firmware update installation |
| Agent installation | No supported method to start an independent app on the camera was identified in the reviewed product and release documentation. SSH, USB, microSD and firmware installation remain gated |
| Direct cloud uploads | Unsupported until onboard installation, storage, credential, privacy and verified recovery prerequisites pass |

The first discovery probe ran on two eligible IPv4 bindings and returned zero ONVIF replies. That result cannot determine whether the camera was on the same subnet, configured for ONVIF, or otherwise reachable.

## Read camera details

1. Use **Compatibility** for an offline comparison. Choose EU V1 or EU V2 only after checking the exact label. Enter the version and build from Tapo. The two examples are snapshots of published releases. A match never enables writes, and a mismatch cannot establish that an update is needed.
2. On your trusted private LAN, open **Devices**. Discover the camera or manually enter its address from Tapo and select **This is my Tapo C220**.
3. Choose the C220 entry. Expand **Read model and firmware**. Confirm that the address in the prompt matches Tapo. Use a dedicated Camera Account configured under Advanced Settings, with a unique, strong password. Never use a cloud login. The reader accepts a simple printable ASCII username without spaces, email addresses, quotes, colon or backslash.
4. Choose **Read camera details**. The experimental client calls the [ONVIF GetDeviceInformation operation](https://www.onvif.org/profiles/specifications/) at the conventional device service path on port 2020. A Digest challenge is handled by .NET. A camera requiring a different path, WS-UsernameToken or another method may refuse this request. Stop after a rejection and check your account and settings.
5. Compare the returned claims with the Tapo app and physical label. Hardware ID alone cannot establish region or board revision. For a recognized model, **Use Inspector reading** copies only the firmware string to the offline comparison. Additional suffixes can prevent an exact match.

The local HTTP exchange is unencrypted. Other devices on the network could observe the username, authentication exchange and returned metadata. CamVeriq cannot authenticate the camera itself. Never forward the camera ports to the internet. This workflow has only been verified with a simulated endpoint. No device change, video request or firmware retrieval occurs.

Sources: [Retail product listing](https://www.verkkokauppa.com/fi/product/888874/TP-LINK-Tapo-C220-Pan-Tilt-AI-valvontakamera-sisakayttoon), [Nordic product information](https://www.tp-link.com/nordic/home-networking/cloud-camera/tapo-c220/), [EU V1 firmware](https://www.tp-link.com/nordic/support/download/tapo-c220/v1/), [EU V2 firmware](https://www.tp-link.com/nordic/support/download/tapo-c220/v2/), [Local interoperability guide](https://www.tp-link.com/nordic/support/faq/2680/).
