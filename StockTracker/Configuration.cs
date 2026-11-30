using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

namespace StockTracker;

/// <summary>
/// Persisted plugin state: the player's hand-maintained lists of tracked items. Plain JSON file
/// in the plugin config directory (same pattern as AutoMarket's marketCache.json) rather than
/// Dalamud's IPluginConfiguration, since there is nothing version-sensitive here yet.
/// </summary>
public sealed class Configuration
{
    public List<TrackedList> Lists { get; set; } = [];

    /// <summary>
    /// "{ListId}:{ItemId}" keys for (list, item) pairs the player has manually dismissed from the
    /// "needs recraft" view without actually restocking. Cleared automatically once that item's
    /// total stock reaches its target again.
    /// </summary>
    public HashSet<string> DismissedKeys { get; set; } = [];

    /// <summary>
    /// When true, StockTracker adds an "Add to StockTracker list" entry to the Crafting Log's
    /// (RecipeNote) right-click context menu for the currently selected recipe. Off by default
    /// behavior is still opt-out, not opt-in - this flag exists purely so the player can disable
    /// it if they find it noisy; it starts enabled.
    /// </summary>
    public bool ContextMenuEnabled { get; set; } = true;

    /// <summary>
    /// Whether the main window's manual resize-lock was enabled, and the exact size (in UI
    /// points, pre-DPI-scale) it was locked at. Persisted because a locked window is meant to
    /// stay a fixed size indefinitely - including across a plugin reload or game restart, not
    /// just within the current session.
    /// </summary>
    public bool WindowResizeLocked { get; set; }
    public float? WindowLockedWidth { get; set; }
    public float? WindowLockedHeight { get; set; }

    /// <summary>
    /// The Glasswork (https://gitlab.com/grindless/ffxiv-glasswork) Look name driving the whole
    /// UI's theme, and the clear-to-tinted glass amount for the window body. Persisted so a
    /// player's choice on the Settings tab survives a plugin reload.
    /// </summary>
    public string LookName { get; set; } = "eorzea";
    public float GlassAmount { get; set; } = 0.5f;

    public static Configuration Load(string path)
    {
        try
        {
            if (!File.Exists(path))
                return new Configuration { Lists = [new TrackedList { Name = "Default" }] };

            var config = JsonSerializer.Deserialize<Configuration>(File.ReadAllText(path)) ?? new Configuration();
            if (config.Lists.Count == 0)
                config.Lists.Add(new TrackedList { Name = "Default" });
            return config;
        }
        catch (Exception ex)
        {
            Plugin.Log.Warning(ex, "StockTracker configuration could not be loaded; starting fresh");
            return new Configuration { Lists = [new TrackedList { Name = "Default" }] };
        }
    }

    public void Save(string path)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
        }
        catch (Exception ex)
        {
            Plugin.Log.Warning(ex, "StockTracker configuration could not be saved");
        }
    }
}
