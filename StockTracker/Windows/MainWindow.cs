using System;
using System.Collections.Generic;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility.Raii;
using Dalamud.Interface.Windowing;
using Glasswork;
using Glasswork.Backend;
using Lumina.Excel.Sheets;

namespace StockTracker.Windows;

public sealed partial class MainWindow : Window, IDisposable
{
    private enum MainTab
    {
        Dashboard,
        TrackedItems,
        NeedsRecraft,
        Settings,
    }

    private readonly record struct ItemChoice(uint Id, string Name);

    private const float WindowRadius = 20f;

    private readonly Plugin plugin;
    private readonly List<ItemChoice> items = [];
    private readonly WindowSizeConstraints expandedConstraints;
    private MainTab activeTab = MainTab.Dashboard;
    private bool headerCollapsed;
    private bool resizeLocked;
    private IDisposable? windowStyle;
    private Vector2? manualSize;

    public MainWindow(Plugin plugin) : base("StockTracker###StockTrackerMain")
    {
        this.plugin = plugin;
        Flags |= ImGuiWindowFlags.NoTitleBar | ImGuiWindowFlags.NoScrollbar | ImGuiWindowFlags.NoScrollWithMouse
                 | ImGuiWindowFlags.NoBackground;
        expandedConstraints = new WindowSizeConstraints
        {
            MinimumSize = new Vector2(760, 560),
            MaximumSize = new Vector2(float.MaxValue, float.MaxValue),
        };
        SizeConstraints = expandedConstraints;

        // Restore the resize lock (and the size it was locked at) from last session - a locked
        // window is meant to stay put indefinitely, including across a plugin reload or game
        // restart, not just reset back to responsive sizing every time the window is recreated.
        resizeLocked = plugin.Config.WindowResizeLocked;
        if (plugin.Config.WindowLockedWidth is { } width && plugin.Config.WindowLockedHeight is { } height)
            manualSize = new Vector2(width, height);

        foreach (var item in Plugin.DataManager.GetExcelSheet<Item>())
        {
            var name = item.Name.ToString();
            if (item.ItemSearchCategory.RowId != 0 && !string.IsNullOrWhiteSpace(name))
                items.Add(new ItemChoice(item.RowId, name));
        }

        items.Sort((left, right) => StringComparer.OrdinalIgnoreCase.Compare(left.Name, right.Name));
    }

    public void Open()
    {
        IsOpen = true;
        plugin.RefreshStatuses();
    }

    public void Dispose()
    {
    }

    public override void PreDraw()
    {
        base.PreDraw();
        // Native ImGui border/corner resize must stay fully disabled, not just "not opted out of" -
        // leaving it enabled let it fight the manual resize handles below: whenever native resize
        // won a frame, the very next frame's unconditional `Size = manualSize` (needed to make our
        // own drags stick) snapped straight back to the old size. Toggling the resize lock re-primes
        // ImGui's native hit-test and made this surface reliably, but the underlying conflict was
        // always there - only our own InvisibleButton-based handles may ever change this window's size.
        // Locking also forbids moving: without NoMove, a window without a title bar is still
        // draggable by its body in plain ImGui, which "Lock position and size" must actually stop.
        Flags |= ImGuiWindowFlags.NoResize;
        Flags = resizeLocked ? Flags | ImGuiWindowFlags.NoMove : Flags & ~ImGuiWindowFlags.NoMove;
        if (headerCollapsed)
        {
            var collapsedHeight = (headerHeight + 8f) * Dalamud.Interface.Utility.ImGuiHelpers.GlobalScale;
            SizeConstraints = new WindowSizeConstraints
            {
                MinimumSize = new Vector2(320, collapsedHeight),
                MaximumSize = new Vector2(float.MaxValue, collapsedHeight),
            };
            Size = null;
        }
        else
        {
            SizeConstraints = expandedConstraints;
            if (resizeLocked && manualSize is { } locked)
            {
                SizeConstraints = new WindowSizeConstraints { MinimumSize = locked, MaximumSize = locked };
                Size = locked;
                SizeCondition = ImGuiCond.Always;
            }
            else if (manualSize is { } wanted)
            {
                Size = wanted;
                SizeCondition = ImGuiCond.Always;
            }
        }

        // Style vars must be pushed in PreDraw/popped in PostDraw, never Draw() - ImGui.Begin()
        // (which paints the window's border) runs between the two, so pushing in Draw() is one
        // call too late. See the dalamud-adt-ui-kit skill / AutoMarket's MainWindow for the
        // history. Glasswork's own glass fill is drawn inside Draw(), right after Begin returns,
        // per its "glass behind the window" guide - the rounding has to agree with that call.
        var scale = Dalamud.Interface.Utility.ImGuiHelpers.GlobalScale;
        windowStyle = ImRaii.PushStyle(ImGuiStyleVar.WindowRounding, WindowRadius * scale)
            .Push(ImGuiStyleVar.WindowBorderSize, 0f)
            .Push(ImGuiStyleVar.WindowPadding, Vector2.Zero);
    }

    public override void PostDraw()
    {
        windowStyle?.Dispose();
        windowStyle = null;
        base.PostDraw();
    }

    public override void Draw()
    {
        plugin.GlassHost.DrawWindowBackground(WindowRadius, plugin.Config.GlassAmount, plugin.GlassHost.Look.IsLight);
        DrawContent();
        if (!headerCollapsed && !resizeLocked)
            DrawResizeHandles();
    }

    /// <summary>
    /// Three manual resize handles - right edge (width only), bottom edge (height only), and the
    /// corner (both). Native ImGui border/corner resize-drag is unreliable on this custom-chrome
    /// window (a body child covers the hit area regardless of the margin left for it - see the
    /// dalamud-adt-ui-kit skill's history), so every direction is implemented as a plain
    /// InvisibleButton + MouseDelta drag instead of relying on ImGui's own hit-test. Without the
    /// edge handles, only diagonal (corner) resizing worked - dragging the right edge alone just
    /// "snapped back" each frame because nothing was listening there at all.
    /// </summary>
    private void DrawResizeHandles()
    {
        var scale = Dalamud.Interface.Utility.ImGuiHelpers.GlobalScale;
        const float hitSize = 22f;
        var hit = hitSize * scale;
        var windowPos = ImGui.GetWindowPos();
        var windowSize = ImGui.GetWindowSize();
        var corner = windowPos + windowSize;
        var headerClearance = (headerHeight + 8f) * scale;

        DrawEdgeHandle("##st_resize_right", new Vector2(corner.X - hit, windowPos.Y + headerClearance),
            new Vector2(hit, Math.Max(1f, windowSize.Y - headerClearance - hit)), horizontal: true);
        DrawEdgeHandle("##st_resize_bottom", new Vector2(windowPos.X, corner.Y - hit),
            new Vector2(Math.Max(1f, windowSize.X - hit), hit), horizontal: false);
        DrawCornerHandle(corner, scale, hit);
    }

    private void DrawEdgeHandle(string id, Vector2 pos, Vector2 size, bool horizontal)
    {
        var scale = Dalamud.Interface.Utility.ImGuiHelpers.GlobalScale;
        ImGui.SetCursorScreenPos(pos);
        ImGui.InvisibleButton(id, size);
        var hovered = ImGui.IsItemHovered();
        var active = ImGui.IsItemActive();
        if (hovered || active)
            ImGui.SetMouseCursor(horizontal ? ImGuiMouseCursor.ResizeEw : ImGuiMouseCursor.ResizeNs);

        if (active)
        {
            var current = manualSize ?? ImGui.GetWindowSize() / scale;
            var delta = ImGui.GetIO().MouseDelta / scale;
            var next = horizontal
                ? new Vector2(current.X + delta.X, current.Y)
                : new Vector2(current.X, current.Y + delta.Y);
            manualSize = Vector2.Clamp(next, expandedConstraints.MinimumSize, expandedConstraints.MaximumSize);
        }

        if (!hovered && !active)
            return;

        var look = plugin.GlassHost.Look;
        var color = ImGui.GetColorU32(ColorVec(look.Accent, active ? 1f : 0.65f));
        var dl = ImGui.GetWindowDrawList();
        var mid = pos + size * 0.5f;
        var thickness = 2f * scale;
        if (horizontal)
        {
            var half = Math.Min(16f * scale, size.Y * 0.5f - 2f * scale);
            dl.AddLine(mid - new Vector2(0f, half), mid + new Vector2(0f, half), color, thickness);
        }
        else
        {
            var half = Math.Min(16f * scale, size.X * 0.5f - 2f * scale);
            dl.AddLine(mid - new Vector2(half, 0f), mid + new Vector2(half, 0f), color, thickness);
        }
    }

    private void DrawCornerHandle(Vector2 corner, float scale, float hit)
    {
        const float gripSize = 14f;
        const float inset = 5f;
        var grip = gripSize * scale;
        var padding = inset * scale;

        ImGui.SetCursorScreenPos(corner - new Vector2(hit, hit));
        ImGui.InvisibleButton("##st_resize_corner", new Vector2(hit, hit));
        var hovered = ImGui.IsItemHovered();
        var active = ImGui.IsItemActive();
        if (hovered || active)
            ImGui.SetMouseCursor(ImGuiMouseCursor.ResizeNwse);
        if (active)
        {
            var current = manualSize ?? ImGui.GetWindowSize() / scale;
            var next = current + ImGui.GetIO().MouseDelta / scale;
            manualSize = Vector2.Clamp(next, expandedConstraints.MinimumSize, expandedConstraints.MaximumSize);
        }

        var look = plugin.GlassHost.Look;
        var color = ImGui.GetColorU32(ColorVec(look.Accent, active ? 1f : hovered ? 0.85f : 0.45f));
        var dl = ImGui.GetWindowDrawList();
        var anchor = corner - new Vector2(padding, padding);
        for (var line = 1; line <= 3; line++)
        {
            var offset = line * grip / 3f;
            dl.AddLine(anchor - new Vector2(offset, 0f), anchor - new Vector2(0f, offset), color, 1.6f * scale);
        }
    }

    private void DrawContent()
    {
        DrawHeaderBar();
        if (headerCollapsed)
            return;

        var scale = Dalamud.Interface.Utility.ImGuiHelpers.GlobalScale;
        var bodyInset = 28f * scale;
        var bodySize = ImGui.GetContentRegionAvail() - new Vector2(bodyInset, bodyInset);

        const float railWidth = 64f;
        const float railGap = 8f;
        var rail = railWidth * scale;
        var gap = railGap * scale;

        using (ImRaii.PushStyle(ImGuiStyleVar.WindowPadding, new Vector2(8f, 14f) * scale))
        using (var nav = ImRaii.Child("##st_nav", new Vector2(rail, bodySize.Y), false))
        {
            if (nav)
                DrawNavRail();
        }

        ImGui.SameLine(0, gap);

        var contentSize = new Vector2(Math.Max(1f, bodySize.X - rail - gap), bodySize.Y);
        using (ImRaii.PushStyle(ImGuiStyleVar.WindowPadding, new Vector2(16f, 12f) * scale))
        using (var body = ImRaii.Child("##st_body", contentSize, false, ImGuiWindowFlags.AlwaysUseWindowPadding))
        {
            if (body)
                DrawBodyContent();
        }
    }

    private void DrawBodyContent()
    {
        switch (activeTab)
        {
            case MainTab.Dashboard:
                DrawDashboardTab();
                break;
            case MainTab.TrackedItems:
                DrawTrackedItemsTab();
                break;
            case MainTab.NeedsRecraft:
                DrawNeedsRecraftTab();
                break;
            case MainTab.Settings:
                DrawSettingsTab();
                break;
        }
    }

    private static void DrawPluginStatus(string name, (bool Installed, bool Loaded) state, bool required)
    {
        var look = Frame.Look;
        var (color, text) = state switch
        {
            { Loaded: true } => (look.Success, "loaded"),
            { Installed: true } => (look.Warning, "installed, disabled"),
            _ when required => (look.Destructive, "missing, required"),
            _ => (look.TertiaryLabel, "not installed, optional"),
        };
        Gw.Row(name, value: text, iconTint: color, chevron: false, id: $"##st_dep_{name}");
    }

    /// <summary>Converts a Glasswork <see cref="Color"/> token into an ImGui-friendly Vector4, with an alpha override.</summary>
    internal static Vector4 ColorVec(Color color, float? alpha = null)
        => alpha is { } a ? color.WithAlpha(a).ToVector4() : color.ToVector4();
}
