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
    private const float HeaderPadX = 22f;
    private const float HeaderPadY = 14f;
    private const float HeaderRowGap = 5f;
    private const float HeaderButtonSize = 32f;
    private const float HeaderButtonGap = 8f;

    /// <summary>
    /// The header's real, measured height in logical (pre-scale) points, updated every time it is
    /// drawn. Read by <see cref="PreDraw"/> (collapsed sizing) and the resize handles, one frame
    /// behind - the same "settle over a frame or two" pattern Glasswork's own row layout uses for
    /// trailing content it cannot know the size of up front.
    /// </summary>
    private float headerHeight = 84f;

    private void DrawHeaderBar()
    {
        var scale = ImGuiHelpers.GlobalScale;
        var look = plugin.GlassHost.Look;
        var padX = HeaderPadX * scale;
        var padY = HeaderPadY * scale;
        var rowGap = HeaderRowGap * scale;
        var avail = ImGui.GetContentRegionAvail().X;
        var pos = ImGui.GetCursorScreenPos();
        var drawList = ImGui.GetWindowDrawList();

        // A soft wash behind the whole header, rounded to match the window, so it reads as a
        // distinct bar sitting on the glass rather than text floating over whatever is behind it.
        var washHeight = headerHeight * scale;
        drawList.AddRectFilled(pos, pos + new Vector2(avail, washHeight), ColorU32(look.Fill, 0.55f),
            WindowRadius * scale, ImDrawFlags.RoundCornersTop);

        // Row 1: title on the left, the window actions on the right, both vertically centred on
        // this row alone (not the header block as a whole) - the conventional app-header anchor.
        ImGui.SetCursorScreenPos(new Vector2(pos.X + padX, pos.Y + padY));
        Gw.Text("StockTracker"u8, TextRole.Title);
        var titleHeight = ImGui.GetItemRectSize().Y;
        var row1MidY = pos.Y + padY + titleHeight * 0.5f;

        DrawHeaderButtons(new Vector2(pos.X + avail, pos.Y), row1MidY, padX, scale);

        // Row 2: a status badge plus a one-line summary, truncated to the space left before the
        // button cluster so it never runs under them.
        var row2Top = pos.Y + padY + titleHeight + rowGap;
        var buttonsWidth = HeaderButtonSize * 3f * scale + HeaderButtonGap * 2f * scale;
        var row2Right = pos.X + avail - padX - buttonsWidth - 12f * scale;

        ImGui.SetCursorScreenPos(new Vector2(pos.X + padX, row2Top));
        var (statusWord, statusColor, summary) = BuildHeaderSummary();
        Gw.Badge(statusWord, statusColor);
        var badgeRight = ImGui.GetItemRectMax().X;
        var row2Height = ImGui.GetItemRectSize().Y;

        var summaryLeft = badgeRight + 10f * scale;
        if (summaryLeft < row2Right)
        {
            ImGui.SetCursorScreenPos(new Vector2(summaryLeft, row2Top + (row2Height - ImGui.GetTextLineHeight()) * 0.5f));
            Gw.Text(Truncate(summary, row2Right - summaryLeft), TextRole.Footnote, look.SecondaryLabel);
        }

        var bottom = row2Top + row2Height + padY;
        headerHeight = (bottom - pos.Y) / scale;

        drawList.AddLine(new Vector2(pos.X, bottom), new Vector2(pos.X + avail, bottom), ColorU32(look.Separator), 1f);
        ImGui.SetCursorScreenPos(new Vector2(pos.X, bottom + 10f * scale));
    }

    private void DrawHeaderButtons(Vector2 topRight, float midY, float padX, float scale)
    {
        var buttonSize = HeaderButtonSize * scale;
        var stride = buttonSize + HeaderButtonGap * scale;
        var top = midY - buttonSize * 0.5f;

        ImGui.SetCursorScreenPos(new Vector2(topRight.X - padX - buttonSize, top));
        using (ImRaii.PushId("##st_header_close"))
            if (Gw.IconButton(Icons.Close, ButtonStyle.Plain, ButtonSize.Regular, "Close"u8))
                IsOpen = false;

        ImGui.SetCursorScreenPos(new Vector2(topRight.X - padX - buttonSize - stride, top));
        using (ImRaii.PushId("##st_header_collapse"))
            if (Gw.IconButton(headerCollapsed ? Icons.ChevronDown : Icons.ChevronUp, ButtonStyle.Plain, ButtonSize.Regular,
                    headerCollapsed ? "Restore"u8 : "Minimize"u8))
                headerCollapsed = !headerCollapsed;

        ImGui.SetCursorScreenPos(new Vector2(topRight.X - padX - buttonSize - stride * 2f, top));
        using (ImRaii.PushId("##st_header_resize_lock"))
        {
            if (Gw.IconButton(resizeLocked ? Icons.Lock : Icons.LockOpen, resizeLocked ? ButtonStyle.Tinted : ButtonStyle.Plain,
                    ButtonSize.Regular, resizeLocked ? "Unlock position and size"u8 : "Lock position and size"u8))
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

    private static string Truncate(string text, float maxWidth)
    {
        if (maxWidth <= 0f)
            return string.Empty;

        if (ImGui.CalcTextSize(text).X <= maxWidth)
            return text;

        const string ellipsis = "...";
        var low = 0;
        var high = text.Length;
        while (low < high)
        {
            var mid = (low + high + 1) / 2;
            if (ImGui.CalcTextSize(text[..mid] + ellipsis).X <= maxWidth)
                low = mid;
            else
                high = mid - 1;
        }

        return low <= 0 ? string.Empty : text[..low] + ellipsis;
    }

    private static uint ColorU32(Color color, float? alpha = null) => ImGui.GetColorU32(ColorVec(color, alpha));
}
