using System.Collections.Generic;
using Glasswork.Backend;

namespace StockTracker.Windows;

/// <summary>
/// FontAwesome 6 Solid glyphs looked up by name from <see cref="FontAwesomeIcons.Solid"/> (the
/// set Glasswork's Dalamud host already binds to <c>TextRole.Icon</c>) once, cached, instead of
/// hand-typed codepoints that could silently point at the wrong glyph.
/// </summary>
internal static class Icons
{
    private static readonly Dictionary<string, string> Cache = BuildCache();

    public static readonly string Close = Get("xmark");
    public static readonly string ChevronUp = Get("chevron-up");
    public static readonly string ChevronDown = Get("chevron-down");
    public static readonly string Lock = Get("lock");
    public static readonly string LockOpen = Get("lock-open");
    public static readonly string Plus = Get("plus");
    public static readonly string Minus = Get("minus");
    public static readonly string Trash = Get("trash");
    public static readonly string Check = Get("check");
    public static readonly string Gauge = Get("gauge");
    public static readonly string List = Get("list");
    public static readonly string TriangleExclamation = Get("triangle-exclamation");
    public static readonly string Gear = Get("gear");
    public static readonly string MagnifyingGlass = Get("magnifying-glass");

    private static Dictionary<string, string> BuildCache()
    {
        var cache = new Dictionary<string, string>();
        foreach (var choice in FontAwesomeIcons.Solid)
            cache[choice.Name] = choice.Glyph;
        return cache;
    }

    private static string Get(string name) => Cache.TryGetValue(name, out var glyph) ? glyph : string.Empty;
}
