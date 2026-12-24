using System;
using System.Collections.Generic;
using System.Linq;

namespace LyrAh;

/// <summary>Every style in order, with the group it is listed under and one line about it.</summary>
internal static class Catalogue
{
    public readonly record struct Entry(string Id, string Name, string Group, string About);

    public const string Everyday = "Everyday", Typography = "Typography", Scenery = "Scenery";
    public static readonly string[] Groups = { Everyday, Typography, Scenery };

    private static readonly Entry[] Core =
    {
        new("lockscreen", "Lock Screen", Everyday, "Clock, live lyric and a player you can press."),
        new("notify", "Notifications", Everyday, "Every line arrives as a notification."),
        new("maps", "Maps", Everyday, "Turn-by-turn directions through the song."),
        new("wallet", "Wallet Pass", Everyday, "The song as a pass, each line a new entry."),
        new("constellation", "Star Words", Typography, "Every word a star, the line a constellation."),
        new("poster", "Poster", Typography, "Type as large as it goes, with a block of colour on the beat."),
        new("aurora", "Light Waves", Typography, "Lyrics over slow ribbons of light."),
        new("canvas", "Full Cover", Typography, "The album cover, edge to edge."),
        new("glow", "Glow", Typography, "One line in breathing light."),
        new("inkfall", "Falling Letters", Typography, "Letters drop into place."),
        new("fisheye", "Fisheye", Typography, "The current word, magnified."),
        new("editorial", "Newspaper", Everyday, "The song on the front page."),
        new("codestyle", "Code", Everyday, "The song typed into an editor."),
        new("imessage", "Messages", Everyday, "The song as a Messages thread, a bubble for every line."),
        new("urdu", "Urdu Film", Typography, "Nastaliq, like an old film title card."),
        new("stack", "Stacked Words", Typography, "Every word on its own line."),
        new("ship", "Sailing Lines", Typography, "Lines sail across at a tilt."),
        new("branches", "Tree Branch", Typography, "Words leaf along a branch."),
        new("visual", "Picture Words", Typography, "Words become pictures as they are sung."),
        new("swiss", "Colour Block", Typography, "One flat colour, one shape, very large type."),
        new("bento", "Tiles", Everyday, "The song as a dashboard of tiles."),
        new("flow", "Flow", Typography, "The whole song scrolling past, out of focus with distance."),
        new("tuner", "Radio Dial", Everyday, "Words slide along a tuning scale under the needle."),
        new("museum", "Museum Wall", Everyday, "The cover hung and lit, the lyric on the wall beside it."),
    };

    private static readonly HashSet<string> EverydayLooks = new() { "terminal", "slot", "metro" };

    public static readonly Entry[] All = Core
        .Concat(Cinema.Catalog.Select(s => new Entry(s.Id, s.Title, Scenery, s.Tagline)))
        .Concat(LyricLooks.Catalog.Select(c => new Entry(c.Id, c.Name, EverydayLooks.Contains(c.Id) ? Everyday : Typography, c.Tag)))
        .ToArray();

    /// <summary>Where someone lands if the style they had saved is no longer in the app.</summary>
    private static readonly Dictionary<string, string> Moved = new()
    {
        ["collage"] = "poster",
        ["globe"] = "glow",
        ["spiral"] = "constellation",
        ["tunnel"] = "flythrough",
        ["breath"] = "glow",
        ["chrome"] = "bigwords",
        ["codestylevisual"] = "codestyle",
        ["fisheyevisual"] = "fisheye",
        ["web"] = "constellation",
        ["shoal"] = "koi",
        ["orb"] = "glow",
        ["city"] = "manhattan",
        ["sea"] = "moonsea",
    };

    public const string Default = "constellation";

    public static bool Has(string? id) => id != null && Array.Exists(All, e => e.Id == id);

    public static string Resolve(string? id) =>
        Has(id) ? id! : id != null && Moved.TryGetValue(id, out var to) && Has(to) ? to : Default;
}
