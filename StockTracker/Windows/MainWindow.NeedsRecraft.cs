using System;
using System.Collections.Generic;
using System.Linq;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility.Raii;
using Glasswork;
using Glasswork.Backend;

namespace StockTracker.Windows;

public sealed partial class MainWindow
{
    private string? artisanExportStatus;
    private string? gatherBuddyExportStatus;

    private void DrawNeedsRecraftTab()
    {
        var look = plugin.GlassHost.Look;
        Gw.Text("Needs Recraft"u8, TextRole.Headline);
        Gw.Text("Tracked items whose total retainer stock has sold below their target quantity, across every list."u8,
            TextRole.Footnote, look.SecondaryLabel);

        if (!plugin.AllaganTools.IsAvailable)
        {
            Gw.TextWrapped("Allagan Tools is not loaded, so stock levels can't be checked. See the Dashboard tab."u8);
            return;
        }

        var needsRecraft = plugin.NeedsRecraft.ToList();
        if (needsRecraft.Count == 0)
        {
            Gw.TextWrapped("Nothing needs recrafting right now."u8);
            return;
        }

        DrawArtisanExportButtons(needsRecraft);

        const GwTableFlags flags = GwTableFlags.Zebra;
        if (!Gw.BeginTable("##st_recraft_table"u8, 5, flags))
            return;

        Gw.TableColumn("Item"u8, 2f);
        Gw.TableColumn("List"u8, 1f);
        Gw.TableColumn("Target"u8, 80f, stretch: false, numeric: true);
        Gw.TableColumn("Current (all retainers)"u8, 1f, numeric: true);
        Gw.TableColumn(""u8, 44f, stretch: false);
        Gw.TableHeaders();

        (Guid ListId, uint ItemId)? dismiss = null;
        var row = 0;
        foreach (var status in needsRecraft)
        {
            Gw.TableRow(row++);
            Gw.TableCell();
            Gw.TableText(status.Item.ItemName);
            Gw.TableCell();
            Gw.TableText(status.List.Name);
            Gw.TableCell();
            Gw.TableText(status.Item.TargetQuantity.ToString("N0"));
            Gw.TableCell();
            Gw.TableText(status.CurrentQuantity.ToString("N0"), color: look.Warning);
            Gw.TableCell();
            using (ImRaii.PushId($"##st_dismiss_{status.List.Id}_{status.Item.ItemId}"))
            {
                if (Gw.IconButton(Icons.Check, ButtonStyle.Plain, ButtonSize.Small,
                        "Dismiss until it sells again (doesn't change target stock)"u8))
                    dismiss = (status.List.Id, status.Item.ItemId);
            }
        }

        Gw.EndTable();

        if (dismiss is { } key)
            plugin.DismissRecraft(key.ListId, key.ItemId);
    }

    /// <summary>
    /// Copies every currently-visible "needs recraft" item to the clipboard as an Artisan-shaped
    /// crafting list (see ArtisanExport) - paste it straight into Artisan's own "Import List From
    /// Clipboard (Artisan Export)" button. Each item's craft count is its stock deficit
    /// (target - current), converted from item count to recipe-run count by ArtisanExport. The
    /// second button does the same thing but also walks each recipe's ingredients for any that
    /// are themselves craftable, adding those sub-craft recipes (and their own sub-crafts) too,
    /// in dependency order, so the imported list can be run top-to-bottom from base materials up.
    /// </summary>
    private void DrawArtisanExportButtons(List<StockStatus> needsRecraft)
    {
        IEnumerable<(uint ItemId, uint Deficit)> Deficits() => needsRecraft.Select(status => (
            status.Item.ItemId,
            Deficit: status.Item.TargetQuantity > status.CurrentQuantity
                ? status.Item.TargetQuantity - status.CurrentQuantity
                : 1u));

        if (Gw.Button("Export to Artisan"u8, ButtonStyle.Prominent))
            CopyArtisanExport(ArtisanExport.Build($"StockTracker Recraft {DateTime.Now:yyyy-MM-dd HH:mm}", Deficits()));

        ImGui.SameLine();
        if (Gw.Button("Export to Artisan with Subcrafts"u8, ButtonStyle.Tinted))
            CopyArtisanExport(ArtisanExport.BuildWithSubcrafts($"StockTracker Recraft (Subcrafts) {DateTime.Now:yyyy-MM-dd HH:mm}", Deficits()));

        ImGui.SameLine();
        if (Gw.Button("Export to GatherBuddy"u8, ButtonStyle.Tinted))
            CopyGatherBuddyExport(GatherBuddyExport.Build($"StockTracker Recraft {DateTime.Now:yyyy-MM-dd HH:mm}", Deficits()));

        if (artisanExportStatus is not null)
            Gw.Text(artisanExportStatus, TextRole.Footnote, plugin.GlassHost.Look.Success);
        if (gatherBuddyExportStatus is not null)
            Gw.Text(gatherBuddyExportStatus, TextRole.Footnote, plugin.GlassHost.Look.Success);
    }

    private void CopyArtisanExport(ArtisanExport.ExportResult result)
    {
        ImGui.SetClipboardText(result.Json);
        artisanExportStatus = result.SkippedCount > 0
            ? $"Copied {result.ExportedCount} item(s) \u2014 {result.SkippedCount} skipped (no known recipe). Paste into Artisan's \"Import List From Clipboard\" button."
            : $"Copied {result.ExportedCount} item(s) to the clipboard. Paste into Artisan's \"Import List From Clipboard (Artisan Export)\" button.";
    }

    /// <summary>
    /// Copies every currently-visible "needs recraft" item to the clipboard as a base64-encoded
    /// GatherBuddy Reborn crafting list (see GatherBuddyExport) - paste it straight into the
    /// Vulcan crafter's "Import List" button on its Crafting Lists tab. Each item's craft count
    /// is its stock deficit (target - current), converted from item count to recipe-run count by
    /// GatherBuddyExport, the same way the Artisan export does.
    /// </summary>
    private void CopyGatherBuddyExport(GatherBuddyExport.ExportResult result)
    {
        ImGui.SetClipboardText(result.Base64);
        gatherBuddyExportStatus = result.SkippedCount > 0
            ? $"Copied {result.ExportedCount} item(s) \u2014 {result.SkippedCount} skipped (no known recipe). Paste into GatherBuddy Reborn's Vulcan crafter \"Import List\" button."
            : $"Copied {result.ExportedCount} item(s) to the clipboard. Paste into GatherBuddy Reborn's Vulcan crafter \"Import List\" button.";
    }
}
