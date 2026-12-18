using System;
using System.IO;
using System.Text.Json;

namespace HUDManager.Configuration;

/// <summary>Use the official configuration only until this identity has its own saved settings.</summary>
public static class ForkConfigMigration
{
    public static string SelectSource(string ownPath, string officialPath, int supportedVersion)
    {
        // Never replace a fork configuration with an older official copy, including an intentionally empty layout list.
        var path = File.Exists(ownPath) ? ownPath : File.Exists(officialPath) ? officialPath : ownPath;
        if (!File.Exists(path)) return path;
        using var json = JsonDocument.Parse(File.ReadAllText(path));
        if (!json.RootElement.TryGetProperty("Version", out var value) || !value.TryGetInt32(out var version) ||
            version < 1 || version > supportedVersion)
            throw new InvalidDataException("HUD Manager settings use an unsupported format. Existing settings have not been changed.");
        return path;
    }
}
