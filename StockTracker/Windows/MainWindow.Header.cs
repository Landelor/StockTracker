using System.Linq;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility;
using Dalamud.Interface.Utility.Raii;
using Glasswork;
using Glasswork.Backend;

namespace StockTracker.Windows;

public sealed partial class MainWindow
{
    private const float HeaderHeight = 52f;
    private const float HeaderPadX = 16f;
    private const float HeaderButtonSize = 30f;
    private const float HeaderButtonGap = 6f;

    private void DrawHeaderBar()
    {
        var scale = ImGuiHelpers.GlobalScale;
        var height = HeaderHeight * scale;
        var padX = HeaderPadX * scale;
        var avail = ImGui.GetContentRegionAvail().X;
        var pos = ImGui.GetCursorScreenPos();
        var look = plugin.GlassHost.Look;

        ImGui.GetWindowDrawList().AddLine(new Vector2(pos.X, pos.Y + height), new Vector2(pos.X + avail, pos.Y + height),
            ImGui.GetColorU32(ColorVec(look.Separator)), 1f);

        ImGui.SetCursorScreenPos(new Vector2(pos.X + padX, pos.Y));
        using (ImRaii.Group())
        {
            ImGui.Dummy(new Vector2(0f, height));
            ImGui.SetCursorScreenPos(new Vector2(pos.X + padX, pos.Y + height * 0.5f - 10f * scale));
            Gw.Heading("StockTracker"u8);
            ImGui.SameLine();
            ImGui.AlignTextToFramePadding();

            var (statusWord, statusColor, summary) = BuildHeaderSummary();
            Gw.Badge(statusWord, statusColor);
            ImGui.SameLine();
            Gw.Text(summary, TextRole.Footnote, look.SecondaryLabel);
        }

        DrawHeaderButtons(pos + new Vector2(avail, 0f), pos.Y + height * 0.5f);
        ImGui.SetCursorScreenPos(new Vector2(pos.X, pos.Y + height + 8f * scale));
    }

    private void DrawHeaderButtons(Vector2 topRight, float midY)
    {
        var scale = ImGuiHelpers.GlobalScale;
        var padX = HeaderPadX * scale;
        var buttonSize = HeaderButtonSize * scale;
        var stride = buttonSize + HeaderButtonGap * scale;
        var top = midY - buttonSize * 0.5f;

        ImGui.SetCursorScreenPos(new Vector2(topRight.X - padX - buttonSize, top));
        using (ImRaii.PushId("##st_header_close"))
            if (Gw.IconButton(Icons.Close, ButtonStyle.Plain, ButtonSize.Small, "Close"u8))
                IsOpen = false;

        ImGui.SetCursorScreenPos(new Vector2(topRight.X - padX - buttonSize - stride, top));
        using (ImRaii.PushId("##st_header_collapse"))
            if (Gw.IconButton(headerCollapsed ? Icons.ChevronDown : Icons.ChevronUp, ButtonStyle.Plain, ButtonSize.Small,
                    headerCollapsed ? "Restore"u8 : "Minimize"u8))
                headerCollapsed = !headerCollapsed;

        ImGui.SetCursorScreenPos(new Vector2(topRight.X - padX - buttonSize - stride * 2f, top));
        using (ImRaii.PushId("##st_header_resize_lock"))
        {
            if (Gw.IconButton(resizeLocked ? Icons.Lock : Icons.LockOpen, resizeLocked ? ButtonStyle.Tinted : ButtonStyle.Plain,
                    ButtonSize.Small, resizeLocked ? "Unlock resizing"u8 : "Lock resizing"u8))
            {
                resizeLocked = !resizeLocked;
                if (resizeLocked)
                    manualSize ??= ImGui.GetWindowSize() / ImGuiHelpers.GlobalScale;

                plugin.Config.WindowResizeLocked = resizeLocked;
                plugin.Config.WindowLockedWidth = manualSize?.X;
                plugin.Config.WindowLockedHeight = manualSize?.Y;
                plugin.SaveConfig();
            }
        }
    }

    /// <summary>
    /// Status word/colors/summary driven entirely by real plugin state: Allagan Tools dependency
    /// readiness first (nothing else can be trusted without it), then how many tracked items
    /// currently need recrafting.
    /// </summary>
    private (string Word, Color Accent, string Summary) BuildHeaderSummary()
    {
        var look = plugin.GlassHost.Look;
        if (!plugin.AllaganTools.IsAvailable)
            return ("SETUP NEEDED", look.Destructive, "Allagan Tools is required but not loaded");

        var needsRecraft = plugin.NeedsRecraft.Count();
        if (needsRecraft > 0)
            return ("ACTION NEEDED", look.Warning, $"{needsRecraft:N0} item(s) need recrafting");

        var tracked = plugin.Config.Lists.Sum(list => list.Items.Count);
        if (tracked == 0)
            return ("IDLE", look.TertiaryLabel, "No items tracked yet");

        return ("STOCKED", look.Success, $"All {tracked:N0} tracked item(s) fully stocked");
    }
}
