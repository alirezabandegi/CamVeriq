using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace CamVeriq.Core.Security;

public sealed record ModuleTarget(string Manufacturer, string Model, string Revision, string Region, string Firmware);
public sealed record ModuleManifest(int SchemaVersion, string ModuleId, string Version, ModuleTarget Target,
    string PackageSha256, string License, string Evidence, string[] Permissions, string[] Operations);

public static class ModuleVerifier
{
    private static readonly JsonSerializerOptions ManifestOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        MaxDepth = 8,
        AllowDuplicateProperties = false
    };
    public const int MaximumPackageBytes = 16 * 1024 * 1024;
    public const int MaximumManifestBytes = 16 * 1024;

    // The pinned key, revocation data and minimum supported version must come from the trusted application release.
    public static bool TryVerify(
        ReadOnlySpan<byte> manifestBytes, ReadOnlySpan<byte> signature, ReadOnlySpan<byte> package,
        RSA pinnedPublisher, ModuleTarget target, string expectedModuleId, Version minimumVersion,
        IReadOnlySet<string> revokedVersions, out ModuleManifest? manifest)
    {
        manifest = null;
        if (pinnedPublisher.KeySize < 3072 || signature.Length != pinnedPublisher.KeySize / 8 ||
            manifestBytes.Length is 0 or > MaximumManifestBytes ||
            package.Length is 0 or > MaximumPackageBytes)
            return false;

        try
        {
            if (!pinnedPublisher.VerifyData(manifestBytes, signature, HashAlgorithmName.SHA256, RSASignaturePadding.Pss))
                return false;

            var candidate = JsonSerializer.Deserialize<ModuleManifest>(manifestBytes, ManifestOptions);
            if (candidate is null || candidate.SchemaVersion != 1 || candidate.Target != target ||
                !IsValidTarget(target) || candidate.ModuleId != expectedModuleId || !IsIdentifier(expectedModuleId) ||
                !Version.TryParse(candidate.Version, out var version) || candidate.Version != version.ToString(3) ||
                version < minimumVersion || revokedVersions.Contains(candidate.Version) ||
                !IsBounded(candidate.License, 100) || !IsBounded(candidate.Evidence, 500) ||
                !IsList(candidate.Operations, permitEmpty: false) || !IsList(candidate.Permissions, permitEmpty: true) ||
                candidate.PackageSha256?.Length != 64)
                return false;

            byte[] expected = Convert.FromHexString(candidate.PackageSha256);
            if (!CryptographicOperations.FixedTimeEquals(expected, SHA256.HashData(package)))
                return false;

            manifest = candidate;
            return true;
        }
        catch (Exception exception) when (exception is CryptographicException or JsonException or FormatException or ArgumentException)
        {
            return false;
        }
    }

    private static bool IsValidTarget(ModuleTarget target) =>
        IsBounded(target.Manufacturer, 80) && IsBounded(target.Model, 80) &&
        IsBounded(target.Revision, 40) && IsBounded(target.Region, 40) && IsBounded(target.Firmware, 80);

    private static bool IsBounded(string? value, int maximum) =>
        !string.IsNullOrWhiteSpace(value) && value.Length <= maximum && !value.Any(char.IsControl);

    private static bool IsIdentifier(string? value) =>
        IsBounded(value, 80) && value!.All(ch => ch is >= 'a' and <= 'z' or >= '0' and <= '9' or '-');

    private static bool IsList(string[]? values, bool permitEmpty) =>
        values is { Length: <= 16 } && (permitEmpty || values.Length > 0) &&
        values.All(IsIdentifier) && values.Distinct(StringComparer.Ordinal).Count() == values.Length;
}
