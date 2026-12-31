using System.Text.Json;
using System.Text.Json.Nodes;
using MTM_WinUI3_Library.Workflow_Screenshots.Core.Models;
using MTM_WinUI3_Library.Workflow_Screenshots.Core.Serialization;

namespace MTM_WinUI3_Library.Workflow_Screenshots.Core.Services;

public interface IService_WorkflowScreenshotSettingsStore
{
    string SettingsFilePath { get; }

    Model_WorkflowScreenshotSettings Load();

    void Save(Model_WorkflowScreenshotSettings settings);
}

public sealed class Service_WorkflowScreenshotSettingsStore : IService_WorkflowScreenshotSettingsStore
{
    private readonly object _sync = new();

    public Service_WorkflowScreenshotSettingsStore(string? settingsFilePath = null)
    {
        SettingsFilePath = settingsFilePath ?? GetDefaultSettingsFilePath();
    }

    public string SettingsFilePath { get; }

    public static string GetDefaultSettingsFilePath()
    {
        var localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        return Path.Combine(localAppData, "MTM_WinUI3_Library", "Workflow_Screenshots", "settings.json");
    }

    public Model_WorkflowScreenshotSettings Load()
    {
        lock (_sync)
        {
            try
            {
                if (File.Exists(SettingsFilePath))
                {
                    var json = File.ReadAllText(SettingsFilePath);
                    var node = JsonNode.Parse(json);
                    if (node is JsonObject settingsObject)
                    {
                        if (settingsObject.TryGetPropertyValue("lastCaptureMode", out var modeNode))
                        {
                            var validMode = modeNode is JsonValue modeValue
                                && modeValue.TryGetValue<string>(out var modeText)
                                && Enum.TryParse<Enum_WorkflowScreenshotCaptureMode>(modeText, ignoreCase: true, out var parsedMode)
                                && Enum.IsDefined(parsedMode);
                            if (!validMode)
                            {
                                // Invalid stored mode falls back to Screenshots without discarding other settings.
                                settingsObject["lastCaptureMode"] = "screenshots";
                            }
                        }
                    }

                    var loaded = node?.Deserialize<Model_WorkflowScreenshotSettings>(WorkflowScreenshotJson.Options);
                    if (loaded is not null)
                    {
                        loaded.Normalize();
                        return loaded;
                    }
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
            {
                // Fall back to defaults when the settings file is unreadable or corrupt.
            }

            var defaults = Model_WorkflowScreenshotSettings.CreateDefault();
            defaults.Normalize();
            return defaults;
        }
    }

    public void Save(Model_WorkflowScreenshotSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        lock (_sync)
        {
            settings.Normalize();
            var directory = Path.GetDirectoryName(SettingsFilePath);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            var json = JsonSerializer.Serialize(settings, WorkflowScreenshotJson.Options);
            var tempPath = SettingsFilePath + ".tmp";
            File.WriteAllText(tempPath, json);
            File.Move(tempPath, SettingsFilePath, overwrite: true);
        }
    }
}
