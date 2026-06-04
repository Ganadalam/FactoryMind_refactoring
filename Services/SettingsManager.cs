using System.Text.Json;
using FactoryMind.Models;

namespace FactoryMind.Services;

public static class SettingsManager
{
    private static readonly string FilePath = Path.Combine(AppContext.BaseDirectory, "appsettings.json");
    private static AppSettings? _current;

    public static AppSettings Current
    {
        get
        {
            if (_current == null) Load();
            return _current!;
        }
    }

    public static void Load()
    {
        try
        {
            if (File.Exists(FilePath))
            {
                var json = File.ReadAllText(FilePath);
                _current = JsonSerializer.Deserialize<AppSettings>(json) ?? new AppSettings();
            }
            else
            {
                _current = new AppSettings();
                Save();
            }
        }
        catch
        {
            _current = new AppSettings();
        }
    }

    public static void Save()
    {
        try
        {
            var json = JsonSerializer.Serialize(_current, new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(FilePath, json);
        }
        catch
        {
            // Ignore save errors
        }
    }
}
