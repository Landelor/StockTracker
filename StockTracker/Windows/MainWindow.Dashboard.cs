using System.Linq;
using Dalamud.Bindings.ImGui;
using Glasswork.Backend;

namespace StockTracker.Windows;

public sealed partial class MainWindow
{
    private void DrawDashboardTab()
    {
        var look = plugin.GlassHost.Look;

        if (Gw.BeginSection("Dependencies"u8))
        {
            DrawPluginStatus("Allagan Tools", Plugin.GetPluginState("InventoryTools"), required: true);
            if (!plugin.AllaganTools.IsAvailable)
            {
                Gw.TextWrapped(
                    "Allagan Tools (InventoryTools) is required: StockTracker reads each item's total " +
                    "retainer market listing quantity (summed across all your retainers) from it to know " +
                    "whether it has sold below target. Install or enable it, then return here - StockTracker " +
                    "detects it automatically.", color: look.SecondaryLabel);
            }
        }

        Gw.EndSection();

        var lists = plugin.Config.Lists.Count;
        var tracked = plugin.Config.Lists.Sum(list => list.Items.Count);
        var needsRecraft = plugin.NeedsRecraft.Count();

        if (Gw.BeginSection("Overview"u8))
        {
            Gw.BeginRow("Lists"u8);
            Gw.Badge(lists.ToString("N0"));
            Gw.EndRow();

            Gw.BeginRow("Tracked Items"u8);
            Gw.Badge(tracked.ToString("N0"));
            Gw.EndRow();

            Gw.BeginRow("Needs Recraft"u8);
            Gw.Badge(needsRecraft.ToString("N0"), needsRecraft > 0 ? look.Warning : look.Success);
            Gw.EndRow();
        }

        Gw.EndSection();

        if (needsRecraft > 0)
            Gw.TextWrapped($"{needsRecraft} tracked item(s) have sold below their target stock and are waiting to be recrafted. See the Needs Recraft tab.");
        else if (tracked == 0)
            Gw.TextWrapped("Add items you craft and sell on the Tracked Items tab to start monitoring them."u8);
        else
            Gw.TextWrapped("Every tracked item currently meets its target stock across your retainers."u8);
    }
}
