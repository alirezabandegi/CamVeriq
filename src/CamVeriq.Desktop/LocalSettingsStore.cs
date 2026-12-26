using System.IO;
using System.Text.Json;

namespace CamVeriq.Desktop;

public sealed record LocalSettings(string Appearance = "System", bool ReduceMotion = false, bool WelcomeDismissed = false);

public sealed class LocalSettingsStore
{
    private readonly string _directory = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "CamVeriq");
    private string SettingsPath => Path.Combine(_directory, "settings.json");

    public LocalSettings Load()
    {
        try
        {
            var file = new FileInfo(SettingsPath);
            if (!file.Exists || file.Length > 8192)
                return new LocalSettings();
            return JsonSerializer.Deserialize<LocalSettings>(File.ReadAllText(SettingsPath)) ?? new LocalSettings();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException)
        {
            return new LocalSettings();
        }
    }

    public bool Save(LocalSettings settings)
    {
        string temporaryPath = Path.Combine(_directory, Guid.NewGuid().ToString("N") + ".tmp");
        try
        {
            Directory.CreateDirectory(_directory);
            File.WriteAllText(temporaryPath, JsonSerializer.Serialize(settings));
            File.Move(temporaryPath, SettingsPath, overwrite: true);
            return true;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return false;
        }
        finally
        {
            try { File.Delete(temporaryPath); }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException) { }
        }
    }
}
