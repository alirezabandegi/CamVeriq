using System.Text.Json;

namespace CamVeriq.Core.Devices;

public static class FirmwareReference
{
    private static readonly IReadOnlyDictionary<string, string> Examples = Load();

    private static Dictionary<string, string> Load()
    {
        using var stream = typeof(FirmwareReference).Assembly.GetManifestResourceStream("CamVeriq.C220.EU")
            ?? throw new InvalidOperationException("Missing firmware reference.");
        using var document = JsonDocument.Parse(stream);
        var root = document.RootElement;
        var region = root.GetProperty("region").GetString();
        return root.GetProperty("hardwareRevisions").EnumerateArray().ToDictionary(
            entry => $"{region} {entry.GetProperty("revision").GetString()}",
            entry => entry.GetProperty("documentedFirmwareExample").GetString()!,
            StringComparer.Ordinal);
    }

    public static string Compare(string variant, string firmware)
    {
        if (!Examples.TryGetValue(variant, out var example))
            return "Choose the exact region and revision. Other variants have no reference in this build.";
        if (string.IsNullOrWhiteSpace(firmware))
            return $"The {variant} example is {example}. Enter the full version and build from Tapo.";
        if (!string.Equals(firmware.Trim(), example, StringComparison.OrdinalIgnoreCase))
            return $"No exact match for {variant}. The recorded example is {example}. Check the official notes before drawing conclusions about updates.";
        return $"Matches the documented {variant} example. This does not verify installed firmware, update availability or Agent support.";
    }
}
