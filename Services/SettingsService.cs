using System;
using System.IO;
using System.Text.Json;
using x_pad.Models;

namespace x_pad.Services;

public class SettingsService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    private readonly string _settingsPath;
    private AppSettings _settings = new();

    public SettingsService() : this(null)
    {
    }

    public SettingsService(string? settingsPath)
    {
        _settingsPath = string.IsNullOrWhiteSpace(settingsPath)
            ? AppPaths.SettingsPath
            : settingsPath;

        var dir = Path.GetDirectoryName(_settingsPath);
        if (!string.IsNullOrEmpty(dir))
            Directory.CreateDirectory(dir);

        Load();
    }

    public string SettingsPath => _settingsPath;

    public AppSettings Current => _settings;

    public event Action? Changed;

    public void Load()
    {
        try
        {
            if (!File.Exists(_settingsPath))
            {
                _settings = new AppSettings();
                return;
            }

            var json = File.ReadAllText(_settingsPath);
            _settings = JsonSerializer.Deserialize<AppSettings>(json, JsonOptions) ?? new AppSettings();
        }
        catch
        {
            _settings = new AppSettings();
        }
    }

    public void Save()
    {
        try
        {
            var json = JsonSerializer.Serialize(_settings, JsonOptions);
            File.WriteAllText(_settingsPath, json);
            Changed?.Invoke();
        }
        catch
        {
            // Ignore persistence failures for MVP
        }
    }

    public void Update(Action<AppSettings> mutate)
    {
        mutate(_settings);
        Save();
    }
}
