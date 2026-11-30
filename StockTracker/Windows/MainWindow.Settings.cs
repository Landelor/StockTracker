using System;
using System.Linq;
using Dalamud.Bindings.ImGui;
using Glasswork;
using Glasswork.Backend;

namespace StockTracker.Windows;

public sealed partial class MainWindow
{
    // Look.BuiltInNames ships lowercase-hyphenated technical names ("clear-blue-light"); kept as
    // the persisted/lookup key, alongside a once-built "Clear Blue Light" array for display.
    private static readonly string[] LookNames = Look.BuiltInNames.ToArray();
    private static readonly string[] LookDisplayNames = LookNames.Select(FormatLookName).ToArray();

    private int lookIndex = -1;

    private static string FormatLookName(string name)
    {
        var parts = name.Split('-');
        for (var i = 0; i < parts.Length; i++)
        {
            if (parts[i].Length > 0)
                parts[i] = char.ToUpperInvariant(parts[i][0]) + parts[i][1..];
        }

        return string.Join(' ', parts);
    }

    private void DrawSettingsTab()
    {
        Gw.Text("Settings"u8, TextRole.Headline);

        if (Gw.BeginSection("Behaviour"u8))
        {
            Gw.BeginRow("Crafting Log context menu"u8,
                "Right-clicking the selected recipe in the Crafting Log (RecipeNote) adds a \"StockTracker\" entry letting you add that item to one of your lists (or a new list) without leaving the crafting window."u8);
            var contextMenuEnabled = plugin.Config.ContextMenuEnabled;
            if (Gw.Toggle(ref contextMenuEnabled, "##st_context_menu"u8))
            {
                plugin.Config.ContextMenuEnabled = contextMenuEnabled;
                plugin.SaveConfig();
            }

            Gw.EndRow();
        }

        Gw.EndSection();

        if (Gw.BeginSection("Appearance"u8, "Powered by Glasswork - https://gitlab.com/grindless/ffxiv-glasswork"u8))
        {
            if (lookIndex < 0)
            {
                lookIndex = Array.FindIndex(LookNames, n => string.Equals(n, plugin.Config.LookName, StringComparison.OrdinalIgnoreCase));
                if (lookIndex < 0)
                    lookIndex = 0;
            }

            Gw.BeginRow("Look"u8, $"One of {LookNames.Length} built-in Glasswork themes - every control, card and the window's glass draw from it.");
            ImGui.SetNextItemWidth(220f * Frame.Scale);
            if (Gw.ComboBox(ref lookIndex, LookDisplayNames, "##st_look"u8, filter: true, filterHint: "Search looks..."u8))
            {
                if (Look.TryFromName(LookNames[lookIndex], out var chosen))
                {
                    plugin.GlassHost.Look = chosen!;
                    plugin.Config.LookName = LookNames[lookIndex];
                    plugin.SaveConfig();
                }
            }

            Gw.EndRow();

            Gw.BeginRow("Glass amount"u8, "Clear glass that bends what's behind it, to a frosted and tinted pane."u8);
            var glassAmount = plugin.Config.GlassAmount;
            ImGui.SetNextItemWidth(180f * Frame.Scale);
            if (Gw.Slider(ref glassAmount, 0f, 1f, "##st_glass_amount"u8, 0.05f, "0%"))
            {
                plugin.Config.GlassAmount = glassAmount;
                plugin.SaveConfig();
            }

            Gw.EndRow();
        }

        Gw.EndSection();
    }
}
