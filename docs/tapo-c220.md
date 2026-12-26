# Tapo C220 research

TP-Link describes the Tapo C220 as a 2K QHD pan/tilt indoor Wi-Fi camera. The regional pages separately document the EU V1 and V2 firmware tracks. Public release-note snapshots differ. V1 lists 1.4.4 Build 260515 and V2 lists 1.3.2 Build 261029. Neither release note identifies the firmware on the user's camera.

| Capability | Evidence and consequence |
| --- | --- |
| Local stream and management | TP-Link documents RTSP on port 554 and ONVIF Profile S on port 2020 for supported models, using a distinct camera account created in the Tapo app. Physical validation is pending |
| Live stream | TP-Link documents RTSP camera streams. The toolbox currently tests port reachability without opening a stream |
| Revision and region | Confirm on the physical label or in the Tapo app. A discovered model or hardware scope is an unverified claim |
| Processor, OS and flash layout | Unverified for the exact unit. No agent binary or flash assumptions |
| Configuration export and complete firmware backup | An authorized and supported method has not been verified |
| Recovery | No tested official procedure for restoring a complete image was identified. Treat factory reset as a distinct operation |
| Official updates | Follow TP-Link's documented update process for the matching revision. CamVeriq does not participate in device firmware update installation |
| Agent installation | No supported method to start an independent app on the camera was identified in the reviewed product and release documentation. SSH, USB, microSD and firmware installation remain gated |
| Direct cloud uploads | Unsupported until onboard installation, storage, credential, privacy and verified recovery prerequisites pass |

The first discovery probe ran on two eligible IPv4 bindings and returned zero ONVIF replies. That result cannot determine whether the camera was on the same subnet, configured for ONVIF, or otherwise reachable.

Sources: [Retail product listing](https://www.verkkokauppa.com/fi/product/888874/TP-LINK-Tapo-C220-Pan-Tilt-AI-valvontakamera-sisakayttoon), [Nordic product information](https://www.tp-link.com/nordic/home-networking/cloud-camera/tapo-c220/), [EU V1 firmware](https://www.tp-link.com/nordic/support/download/tapo-c220/v1/), [EU V2 firmware](https://www.tp-link.com/nordic/support/download/tapo-c220/v2/), [Local interoperability guide](https://www.tp-link.com/nordic/support/faq/2680/).
