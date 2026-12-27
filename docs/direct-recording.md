# Direct recording without a PC

The [Tapo C220 specification](https://www.tp-link.com/nordic/home-networking/cloud-camera/tapo-c220/) lists microSD and Tapo Care. Its [RTSP streams](https://www.tp-link.com/nordic/support/faq/2680/) supply a local viewer. They do not provide a documented independent app installation or personal cloud destination. CamVeriq checks a single chosen stream over private IPv4 before handing its address to the player. Close the player separately. Do not expose port 554 to the internet.

## Axis platform

The [AXIS M1075-L](https://www.axis.com/products/axis-m1075-l) is an ACAP research target. [ACAP](https://developer.axis.com/acap/) supports onboard applications. That alone does not establish support for native remote recording on any particular model or firmware.

Under Cloud Storage, enter the device address with a trusted matching HTTPS certificate, or import a saved [API discovery](https://developer.axis.com/vapix/device-configuration/device-configuration-apis/) response from /config/discover/apis. The checker accepts only the expected remote-object-storage v1 and recording-group v2 REST paths. It never follows returned links, requests credentials, writes settings or installs software.

On devices advertising both interfaces, [remote object storage](https://developer.axis.com/vapix/device-configuration/remote-object-storage-api/) defines S3 or Azure destinations and outage storage. [Recording groups](https://developer.axis.com/vapix/device-configuration/recording-group/) associate media settings and segment lengths with a destination. An authorized recording rule must also trigger recording. This is separate from Google Drive, OneDrive and iCloud.

Before enabling setup, confirm the model, OS, permissions, backup and recovery. Verify private destination policies and privacy controls, limit local failover space, test playback of recovered segments, and check remote receipts with the PC shut down. Power loss may destroy unflushed segments. No credentials or media are required for the discovery check.
