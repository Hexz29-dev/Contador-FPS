using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace FpsCounter.Settings;

public static class SettingsStore
{
    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() },
    };

    public static string DefaultPath { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "FpsCounter", "settings.json");

    /// <summary>Nunca lança: qualquer falha de leitura/parse devolve os padrões.</summary>
    public static AppSettings Load(string path)
    {
        try
        {
            var s = File.Exists(path)
                ? JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(path), Options)
                : null;
            s ??= new AppSettings();
            s.Normalize();
            return s;
        }
        catch (Exception)
        {
            return new AppSettings();
        }
    }

    /// <summary>Grava em .tmp e renomeia. Pode lançar em falha de IO; o chamador decide.</summary>
    public static void Save(AppSettings s, string path)
    {
        var dir = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
        var tmp = path + ".tmp";
        File.WriteAllText(tmp, JsonSerializer.Serialize(s, Options));
        File.Move(tmp, path, overwrite: true);
    }
}
