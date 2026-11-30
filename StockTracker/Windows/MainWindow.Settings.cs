using System;
using Dalamud.Bindings.ImGui;
using Glasswork;
using Glasswork.Backend;

namespace StockTracker.Windows;

public sealed partial class MainWindow
{
    private int lookIndex = -1;

    private void DrawSettingsTab()
    {
        var look = plugin.GlassHost.Look;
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
                var names = Look.BuiltInNames;
                for (var i = 0; i < names.Length; i++)
                {
                    if (string.Equals(names[i], plugin.Config.LookName, StringComparison.OrdinalIgnoreCase))
                    {
                        lookIndex = i;
                        break;
                    }
                }

                if (lookIndex < 0)
                    lookIndex = 0;
            }

            Gw.BeginRow("Look"u8, "The theme every control, card and the window's glass draw from."u8);
            if (Gw.ComboBox(ref lookIndex, Look.BuiltInNames, "##st_look"u8))
            {
                var names = Look.BuiltInNames;
                if (Look.TryFromName(names[lookIndex], out var chosen))
                {
                    plugin.GlassHost.Look = chosen!;
                    plugin.Config.LookName = names[lookIndex];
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
