using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility;
using Dalamud.Interface.Utility.Raii;
using Glasswork.Backend;

namespace StockTracker.Windows;

public sealed partial class MainWindow
{
    private void DrawNavRail()
    {
        var scale = ImGuiHelpers.GlobalScale;
        var avail = ImGui.GetContentRegionAvail().X;
        const float size = 40f;

        DrawNavItem(MainTab.Dashboard, Icons.Gauge, "Dependency status and a quick summary.", avail, scale, size);
        DrawNavItem(MainTab.TrackedItems, Icons.List, "Items you craft, their target stock, and retainer.", avail, scale, size);
        DrawNavItem(MainTab.NeedsRecraft, Icons.TriangleExclamation, "Tracked items currently below target stock.", avail, scale, size);
        DrawNavItem(MainTab.Settings, Icons.Gear, "Toggle optional features.", avail, scale, size);
    }

    private void DrawNavItem(MainTab tab, string glyph, string tooltip, float avail, float scale, float size)
    {
        var box = size * scale;
        ImGui.SetCursorPosX(ImGui.GetCursorPosX() + (avail - box) * 0.5f);
        using (ImRaii.PushId($"##st_nav_{tab}"))
        {
            if (Gw.IconButton(glyph, activeTab == tab ? ButtonStyle.Prominent : ButtonStyle.Plain, ButtonSize.Large, tooltip))
                activeTab = tab;
        }

        ImGui.Dummy(new System.Numerics.Vector2(0f, 8f * scale));
    }
}
