using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using CamVeriq.Core.Cloud;
using CamVeriq.Core.Devices;
using CamVeriq.Core.Diagnostics;
using CamVeriq.Core.Security;
using Xunit;

namespace CamVeriq.Tests;

public sealed class SafetyTests
{
    [Fact]
    public void C220RemainsBlockedWithoutDeviceEvidence()
    {
        var capabilities = Compatibility.Inspect(true, true);
        Assert.DoesNotContain(capabilities, row => row.Status == CompatibilityStatus.Verified);
        Assert.Contains(capabilities, row =>
            row.Name == "Embedded Cloud Agent" && row.Status == CompatibilityStatus.BlockedForSafety);
    }

    [Fact]
    public void ReportHasOnlyAllowlistedValues()
    {
        using var document = JsonDocument.Parse(SafeReport.Create(3, 2, true, null));
        var entries = document.RootElement.EnumerateObject().Select(property => property.Name).ToArray();
        Assert.Equal(new[]
        {
            "Format", "OS", "EligibleNetworkInterfaces", "DiscoveredOnvifEndpoints",
            "LastRtspPortReachable", "LastOnvifPortReachable"
        }, entries);
        Assert.Equal(JsonValueKind.Null, document.RootElement.GetProperty("LastOnvifPortReachable").ValueKind);
    }

    [Fact]
    public void StorageEstimateScalesWithActivity()
    {
        var allDay = StorageCalculator.Calculate(4, 1440, 100);
        var halfDay = StorageCalculator.Calculate(4, 720, 100);
        Assert.Equal(allDay.DailyGiB, halfDay.DailyGiB * 2);
        Assert.Equal(0m, StorageCalculator.Calculate(4, 0).DailyGiB);
        Assert.Throws<ArgumentOutOfRangeException>(() => StorageCalculator.Calculate(4, 1441));
    }

    [Fact]
    public void OnlyPinnedSignedUnrevokedExactModulesPassVerification()
    {
        using var publisher = RSA.Create(3072);
        using var unknownPublisher = RSA.Create(3072);
        var target = new ModuleTarget("TP-Link", "Tapo C220", "V1", "EU", "1.4.4 Build 260515");
        byte[] package = Encoding.UTF8.GetBytes("Synthetic module bytes");
        var candidate = new ModuleManifest(1, "tapo-c220", "0.1.0", target,
            Convert.ToHexString(SHA256.HashData(package)), "Apache-2.0", "Synthetic test fixture",
            [], ["inspect"]);
        byte[] manifest = JsonSerializer.SerializeToUtf8Bytes(candidate,
            new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase });
        byte[] signature = publisher.SignData(manifest, HashAlgorithmName.SHA256, RSASignaturePadding.Pss);
        var minimum = new Version(0, 1, 0);
        var none = new HashSet<string>();

        Assert.True(ModuleVerifier.TryVerify(manifest, signature, package, publisher, target, "tapo-c220", minimum, none, out _));
        Assert.False(ModuleVerifier.TryVerify(manifest, signature, package, unknownPublisher, target, "tapo-c220", minimum, none, out _));
        Assert.False(ModuleVerifier.TryVerify(manifest, signature, [0], publisher, target, "tapo-c220", minimum, none, out _));
        Assert.False(ModuleVerifier.TryVerify(manifest, [], package, publisher, target, "tapo-c220", minimum, none, out _));
        Assert.False(ModuleVerifier.TryVerify(manifest, signature, package, publisher, target with { Revision = "V2" }, "tapo-c220", minimum, none, out _));
        Assert.False(ModuleVerifier.TryVerify(manifest, signature, package, publisher, target, "tapo-c220", new Version(0, 1, 1), none, out _));
        Assert.False(ModuleVerifier.TryVerify(manifest, signature, package, publisher, target, "tapo-c220", minimum, new HashSet<string> { "0.1.0" }, out _));

        byte[] malformed = JsonSerializer.SerializeToUtf8Bytes(candidate with { Version = "0.1" },
            new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase });
        byte[] malformedSignature = publisher.SignData(malformed, HashAlgorithmName.SHA256, RSASignaturePadding.Pss);
        Assert.False(ModuleVerifier.TryVerify(malformed, malformedSignature, package, publisher, target, "tapo-c220", minimum, none, out _));
    }
}
