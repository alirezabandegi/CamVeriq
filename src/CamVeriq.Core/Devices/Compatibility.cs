namespace CamVeriq.Core.Devices;

public enum CompatibilityStatus
{
    Verified,
    PartiallySupported,
    Experimental,
    ResearchRequired,
    Unsupported,
    BlockedForSafety
}

public sealed record Capability(string Name, CompatibilityStatus Status, string Evidence);

public static class Compatibility
{
    public const string ProductGuide = "https://www.tp-link.com/nordic/home-networking/cloud-camera/tapo-c220/";
    public const string LocalProtocols = "https://www.tp-link.com/nordic/support/faq/2680/";
    public const string RevisionOne = "https://www.tp-link.com/nordic/support/download/tapo-c220/v1/";
    public const string RevisionTwo = "https://www.tp-link.com/nordic/support/download/tapo-c220/v2/";

    public static bool IsC220(string? advertisedModel) =>
        advertisedModel?.Trim().ToUpperInvariant() is "C220" or "TAPO C220" or "TP-LINK TAPO C220";

    public static IReadOnlyList<Capability> Inspect(bool isC220, bool respondsToOnvif)
    {
        return
        [
            new("Local access", isC220 || respondsToOnvif
                ? CompatibilityStatus.PartiallySupported : CompatibilityStatus.ResearchRequired,
                isC220 ? "TP-Link documents ONVIF Profile S and RTSP. Exact hardware and firmware need physical verification."
                : respondsToOnvif ? "A local endpoint responded to WS-Discovery. Its identity and supported operations are unverified."
                : "Device and protocol support still need confirmation."),
            new("Configuration backup", CompatibilityStatus.ResearchRequired,
                "No supported device configuration export has been verified."),
            new("Firmware recovery", CompatibilityStatus.ResearchRequired,
                "No full firmware backup or matching recovery procedure has been verified."),
            new("Embedded Cloud Agent", CompatibilityStatus.BlockedForSafety,
                "Agent installation requires a manufacturer-supported execution path and verified recovery."),
            new("Direct cloud recording", CompatibilityStatus.Unsupported,
                "Direct uploads require a verified onboard Cloud Agent.")
        ];
    }

    public static string StatusLabel(CompatibilityStatus status) => status switch
    {
        CompatibilityStatus.PartiallySupported => "Partially supported",
        CompatibilityStatus.ResearchRequired => "Research required",
        CompatibilityStatus.BlockedForSafety => "Blocked for safety",
        _ => status.ToString()
    };
}
