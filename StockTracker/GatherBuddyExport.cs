using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.Json;
using Lumina.Excel.Sheets;

namespace StockTracker;

/// <summary>
/// Builds a base64-encoded JSON payload shaped like GatherBuddy Reborn's own
/// <c>CraftingListDefinition</c>/<c>CraftingListItem</c>/<c>ListItemOptions</c> classes
/// (FFXIV-CombatReborn/GatherBuddyReborn, <c>GatherBuddy/Crafting/CraftingListDefinition.cs</c> and
/// <c>GatherBuddy/Crafting/CraftingQueue.cs</c>), so it can be pasted straight into the Vulcan
/// crafter's "Import List" button on its Crafting Lists tab - that button base64-decodes the
/// clipboard text and JSON-deserializes it directly into a <c>CraftingListDefinition</c>. Property
/// names/casing below are copied verbatim from those classes: GatherBuddy's import has no
/// tolerance for a differently-shaped or differently-cased payload. Every field GatherBuddy
/// doesn't strictly need to build a usable list (Consumables, PrecraftOptions, solver overrides,
/// etc.) is simply omitted and picked up from <c>CraftingListDefinition</c>'s own defaults on
/// deserialize.
///
/// Like Artisan (see <see cref="ArtisanExport"/>), a <c>CraftingListItem.RecipeId</c> is a RECIPE
/// id, not an item id, and its <c>Quantity</c> is a craft COUNT (how many times to run the
/// recipe), not a target item count. So each tracked item's stock deficit is converted here the
/// same way: look up the recipe that produces that item, then divide the deficit by the recipe's
/// own yield (<c>AmountResult</c>, usually 1 but not always) and round up.
/// </summary>
public static class GatherBuddyExport
{
    public sealed record ExportResult(string Base64, int ExportedCount, int SkippedCount);

    public static ExportResult Build(string listName, IEnumerable<(uint ItemId, uint Deficit)> itemDeficits)
    {
        var recipeSheet = Plugin.DataManager.GetExcelSheet<Recipe>();
        var recipes = new List<object>();
        var skipped = 0;

        foreach (var (itemId, deficit) in itemDeficits)
        {
            var recipe = recipeSheet.FirstOrDefault(row => row.ItemResult.RowId == itemId);
            if (recipe.RowId == 0)
            {
                skipped++;
                continue;
            }

            var amountResult = Math.Max((uint)1, recipe.AmountResult);
            var crafts = Math.Max(1, (int)Math.Ceiling(Math.Max(1u, deficit) / (double)amountResult));
            recipes.Add(RecipeEntry(recipe.RowId, crafts));
        }

        return new ExportResult(Serialize(listName, recipes), recipes.Count, skipped);
    }

    private static object RecipeEntry(uint recipeId, int quantity) => new
    {
        RecipeId = recipeId,
        Quantity = Math.Max(1, quantity),
        Options = new { Skipping = false, NQOnly = false },
        IsOriginalRecipe = true,
    };

    private static string Serialize(string listName, List<object> recipes)
    {
        var payload = new
        {
            Name = listName,
            Recipes = recipes,
        };

        var json = JsonSerializer.Serialize(payload);
        return Convert.ToBase64String(Encoding.UTF8.GetBytes(json));
    }
}
