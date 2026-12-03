using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility.Raii;
using Glasswork;
using Glasswork.Backend;

namespace StockTracker.Windows;

public sealed partial class MainWindow
{
    /// <summary>Per-list "add item" form state, so two lists expanded at once don't share one search box.</summary>
    private sealed class AddItemFormState
    {
        public string Search = string.Empty;
        public ItemChoice? Selected;
        public int TargetQuantity = 1;
    }

    private readonly Dictionary<Guid, AddItemFormState> addItemForms = new();

    private AddItemFormState FormFor(Guid listId) =>
        addItemForms.TryGetValue(listId, out var state) ? state : addItemForms[listId] = new AddItemFormState();

    /// <summary>
    /// Every saved list, each in its own Glasswork card section with a collapsible tree node for
    /// its header - makes it easy to glance over several lists at once, or fold away the ones
    /// you are not working on, rather than flipping between tabs.
    /// </summary>
    private void DrawTrackedItemsTab()
    {
        var look = plugin.GlassHost.Look;
        Gw.Text("Tracked Lists"u8, TextRole.Headline);
        Gw.Text("Target stock is the total across all of your retainers combined, not per retainer."u8, TextRole.Footnote, look.SecondaryLabel);

        if (Gw.Button("New list"u8, ButtonStyle.Tinted, icon: Icons.Plus))
        {
            var created = new TrackedList { Name = $"List {plugin.Config.Lists.Count + 1}" };
            plugin.Config.Lists.Add(created);
            plugin.SaveConfig();
        }

        TrackedList? toDelete = null;
        foreach (var list in plugin.Config.Lists.ToList())
        {
            ImGui.PushID(list.Id.ToString());

            if (Gw.BeginSection())
            {
                var trailing = list.Enabled ? $"{list.Items.Count} item(s)" : $"{list.Items.Count} item(s) - disabled";

                // Seed ImGui's own open/closed storage from the persisted value once per session;
                // ImGuiCond.Once only ever wins on the very first call for this id, so every click
                // afterwards is handled entirely by ImGui itself for the rest of the session.
                ImGui.SetNextItemOpen(list.Expanded, ImGuiCond.Once);
                var expanded = Gw.TreeNode($"{list.Name}##st_list_node", defaultOpen: list.Expanded, trailing: trailing);
                if (expanded != list.Expanded)
                {
                    list.Expanded = expanded;
                    plugin.SaveConfig();
                }

                if (expanded)
                {
                    DrawListControls(list, plugin.Config.Lists.Count > 1, () => toDelete = list);
                    DrawAddItemForm(list);
                    DrawTrackedItemsTable(list);
                    Gw.TreePop();
                }
            }

            Gw.EndSection();
            ImGui.PopID();
        }

        if (toDelete is not null)
        {
            plugin.Config.Lists.Remove(toDelete);
            plugin.SaveConfig();
            plugin.RefreshStatuses();
        }
    }

    private void DrawListControls(TrackedList list, bool canDelete, Action requestDelete)
    {
        Gw.BeginRow("Name"u8);
        var name = list.Name;
        ImGui.SetNextItemWidth(220f * Dalamud.Interface.Utility.ImGuiHelpers.GlobalScale);
        if (Gw.TextField(ref name) && name.Length > 0)
        {
            list.Name = name;
            plugin.SaveConfig();
        }

        Gw.EndRow();

        Gw.BeginRow("Tracking enabled"u8, "Disabling a list stops it being checked against retainer stock and removes it from Needs Recraft, without deleting it or its items."u8);
        var enabled = list.Enabled;
        if (Gw.Toggle(ref enabled, "##st_list_enabled"u8) && enabled != list.Enabled)
        {
            list.Enabled = enabled;
            plugin.SaveConfig();
            plugin.RefreshStatuses();
        }

        Gw.EndRow();

        Gw.BeginRow("Delete list"u8);
        ImGui.BeginDisabled(!canDelete);
        using (ImRaii.PushId("##st_list_delete"))
        {
            if (Gw.IconButton(Icons.Trash, ButtonStyle.Destructive, ButtonSize.Small,
                    canDelete ? "Delete this list"u8 : "At least one list must remain"u8))
                requestDelete();
        }

        ImGui.EndDisabled();
        Gw.EndRow();
    }

    private void DrawAddItemForm(TrackedList list)
    {
        var form = FormFor(list.Id);
        Gw.Text($"Track a new item in \"{list.Name}\"", TextRole.Subheadline);

        if (Gw.TextField(ref form.Search, "Item name..."u8, leadingIcon: Icons.MagnifyingGlass))
            form.Selected = null;

        if (form.Search.Length >= 2 && form.Selected is null)
        {
            var matches = items
                .Where(item => item.Name.Contains(form.Search, StringComparison.OrdinalIgnoreCase))
                .Take(12)
                .ToList();

            if (matches.Count > 0)
            {
                using var _ = ImRaiiListBox("##st_item_matches");
                foreach (var match in matches)
                {
                    if (ImGui.Selectable(match.Name))
                    {
                        form.Selected = match;
                        form.Search = match.Name;
                    }
                }
            }
        }

        Gw.Text($"Target quantity: {form.TargetQuantity}", TextRole.Footnote, plugin.GlassHost.Look.SecondaryLabel);
        Gw.Stepper(ref form.TargetQuantity, 1, 9999, 1, "##st_add_target_qty"u8);

        var canAdd = form.Selected is not null;
        ImGui.BeginDisabled(!canAdd);
        if (Gw.Button("Add"u8, ButtonStyle.Prominent))
        {
            list.Items.Add(new TrackedItem
            {
                ItemId = form.Selected!.Value.Id,
                ItemName = form.Selected.Value.Name,
                TargetQuantity = (uint)form.TargetQuantity,
            });
            plugin.SaveConfig();
            plugin.RefreshStatuses();
            form.Search = string.Empty;
            form.Selected = null;
            form.TargetQuantity = 1;
        }

        ImGui.EndDisabled();
    }

    private void DrawTrackedItemsTable(TrackedList list)
    {
        if (list.Items.Count == 0)
        {
            Gw.Text("Nothing tracked yet in this list."u8, TextRole.Footnote, plugin.GlassHost.Look.TertiaryLabel);
            return;
        }

        const GwTableFlags flags = GwTableFlags.Zebra;
        if (!Gw.BeginTable($"##st_tracked_table_{list.Id}", 4, flags))
            return;

        Gw.TableColumn("Item"u8, 2f);
        Gw.TableColumn("Target"u8, 150f, stretch: false);
        Gw.TableColumn("Current (all retainers)"u8, 1f);
        Gw.TableColumn(""u8, 44f, stretch: false);
        Gw.TableHeaders();

        var look = plugin.GlassHost.Look;
        TrackedItem? toRemove = null;
        var row = 0;
        foreach (var item in list.Items.ToList())
        {
            var status = plugin.Statuses.FirstOrDefault(s => s.List.Id == list.Id && s.Item == item);
            Gw.TableRow(row++);

            Gw.TableCell();
            Gw.TableText(item.ItemName);

            Gw.TableCell();
            var target = (int)item.TargetQuantity;
            if (Gw.Stepper(ref target, 1, 9999, 1, $"{target}##target_{list.Id}_{item.ItemId}"))
                SetTargetQuantity(item, (uint)target);

            Gw.TableCell();
            if (status is not null)
                Gw.TableText(status.CurrentQuantity.ToString("N0"), color: status.NeedsRecraft ? look.Warning : look.Success);
            else
                Gw.TableText("-", color: look.TertiaryLabel);

            Gw.TableCell();
            using (ImRaii.PushId($"##st_remove_{list.Id}_{item.ItemId}"))
            {
                if (Gw.IconButton(Icons.Trash, ButtonStyle.Plain, ButtonSize.Small, "Stop tracking"u8))
                    toRemove = item;
            }
        }

        Gw.EndTable();

        if (toRemove is not null)
        {
            list.Items.Remove(toRemove);
            plugin.SaveConfig();
            plugin.RefreshStatuses();
        }
    }

    private void SetTargetQuantity(TrackedItem item, uint quantity)
    {
        item.TargetQuantity = Math.Max(1u, quantity);
        plugin.SaveConfig();
        plugin.RefreshStatuses();
    }

    /// <summary>Minimal IDisposable shim so a plain ImGui.BeginListBox/EndListBox pair reads like the Raii style used elsewhere.</summary>
    private static IDisposable ImRaiiListBox(string id)
    {
        ImGui.BeginListBox(id, new Vector2(ImGui.GetContentRegionAvail().X, 140f));
        return new ListBoxScope();
    }

    private sealed class ListBoxScope : IDisposable
    {
        public void Dispose() => ImGui.EndListBox();
    }
}
