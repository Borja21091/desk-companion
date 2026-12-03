using System.Text.Json;
using System.Text.Json.Serialization;

namespace DeskCompanion.Core.Profiles;

/// <summary>Reads and writes the settings file and the state file. Writes are atomic; a damaged file is kept beside the new one.</summary>
public sealed class SettingsStore(string path)
{
    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true, Converters = { new JsonStringEnumConverter() } };

    public string Path { get; } = path;

    public static string DefaultPath => System.IO.Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData, Environment.SpecialFolderOption.Create), "DeskCompanion", "settings.json");

    /// <summary>Needs and statistics, beside the settings file.</summary>
    public string StatePath => System.IO.Path.Combine(System.IO.Path.GetDirectoryName(Path)!, "state.json");

    public Settings Load() => (Read<Settings>(Path) ?? new Settings()).Sanitized();
    public SavedState LoadState() => (Read<SavedState>(StatePath) ?? new SavedState()).Sanitized();
    public void Save(Settings s) => Write(Path, s);
    public void SaveState(SavedState s) => Write(StatePath, s);

    private static T? Read<T>(string path) where T : class
    {
        try
        {
            return File.Exists(path) ? JsonSerializer.Deserialize<T>(File.ReadAllText(path), Json) : null;
        }
        catch (JsonException)
        {
            File.Copy(path, path + ".damaged", true);
            return null;
        }
    }

    private static void Write<T>(string path, T value)
    {
        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path)!);
        string tmp = path + ".tmp";
        File.WriteAllText(tmp, JsonSerializer.Serialize(value, Json));
        File.Move(tmp, path, true);
    }

    public static string Export(CompanionProfile p) => JsonSerializer.Serialize(p, Json);

    /// <summary>Reads an exported profile as a new profile; returns null when the text is not one.</summary>
    public static CompanionProfile? Import(string json)
    {
        try
        {
            var p = JsonSerializer.Deserialize<CompanionProfile>(json, Json);
            return p is null ? null : p.Sanitized() with { Id = Guid.NewGuid().ToString("N") };
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
