namespace Plumgen.App.PlaceOnPlanets;

/// <summary>contextual help for spawner controls.</summary>
public static class PlaceOnPlanetsHelp
{
    private const string AddBiomes = "Select one or more biomes on the left, then click Add → to assign them to this tile type. " +
                                     "Click a selected biome to deselect it. Ctrl+A selects all biomes.";

    private static readonly Dictionary<string, string> Texts = new(StringComparer.Ordinal)
    {
        ["empty"] = "An empty tile row can cause a crash. Select one or more biomes, then choose Fill empty rows to assign them " +
                    "to every empty row. To fill just one row, select it and use Add →.",
        ["addall"] = "Add every biome to the first tile row of every planet type, regardless of theme. " +
                     "Check Allow duplicates to add another copy of each biome. Press Ctrl+Z to undo.",
        ["autoplace"] = "Auto-Place matches biomes to planet types using prop tags and the biome name. " +
                        "A tag counts if at least 15% of the props share it. A name like Biome 4_Lush also matches Lush planets.\n\n" +
                        "With Allow duplicates checked, each run adds another copy of every match. Press Ctrl+Z to undo.",
        ["biomes"] = "Select biomes here, then click Add → beside the tile type you want. Select unplaced finds biomes with no placements. " +
                     "For deep water, choose Underwater in Universal Tile Types.",
        ["tiletypefiles"] = "Click biomes to select or deselect them. Shift-click to select a range. Press Delete or click Del ✕ to remove their placements. Press Ctrl+Z to undo. " +
                            "Removing game files such as crystals, plants or LEVELONEOBJECTS can affect gameplay.",
        ["add"] = AddBiomes,
        ["duplicates"] = "Enables duplicate biomes in Tile Types. To make e.g. Biome 1_Forest more likely to spawn than Biome 2_Lava, " +
                         "add Biome 1_Forest twice and Biome 2_Lava once to the same row.",
        ["remove"] = "Remove the selected placements from this row. The biomes stay in your project. Press Ctrl+Z to undo.",
        ["removeuniversal"] = "Remove the biome from this universal tile type. The biome stays in your project.",
        ["universal"] = "Universal tile types apply to all planets. A biome assigned to Cave can appear in any planet’s caves. " +
                        "For Underwater, set MinHeight to -128 so the props can appear.\n\n" +
                        "Additional universal tile types can slow the game or cause crashes.",
        ["newtiletype"] = "Enter the exact tile type name and weight, for example Cave3 0.5.",
        ["deletetiletype"] = "Remove this universal tile type and all its placements. The game requires the original tile types.",
        ["weights"] = "Each file defines a planet variant, including weather, colors and terrain. Higher weights make a variant more common. " +
                      "We recommend a total weight of at least 1.0 per planet type.\n\n" +
                      "Select a file, edit its weights and press Enter or Save. To add or remove files, edit BIOMES/BIOMELISTPERSTARTYPE.MBIN.",
        ["weight"] = "How often this variant appears in standard star systems. Press Enter to save.",
        ["purpleweight"] = "How often this variant appears in purple star systems. Press Enter to save.",
        ["startplanets"] = "A new save can start on any planet type listed here. Use the exact names from the Advanced tab.",
        ["addstart"] = "Allow new saves to start on this planet type.",
        ["removestart"] = "Remove this planet type from the possible starting locations for new saves.",
        ["purple"] = "These moon types can appear in purple star systems. Edit BIOMEFILENAMES to change the list.",
        ["giant"] = "These planet types can appear as giants. Edit BIOMEFILENAMES to change the list.",
        ["reset"] = "Restore the game’s default planet settings. Your biome list is preserved. Assign your biomes to planets again or press Ctrl+Z to undo the reset.",
        ["next"] = "Review the export checklist and choose your mod’s folder names.",
        ["back"] = "Return to the biome editor without losing your placement changes.\n\nBefore deleting a biome, remove its placements here. " +
                   "When you rename a biome, PLUMGEN asks whether to update its placements.",
        ["planettypes"] = "Each planet type has tile types for terrain such as ground, caves and mountains. Select a planet type, then a row to see its biomes.",
        ["subbiomes"] = "Select a planet type to see its tile rows.",
        ["tiletypes"] = "Select a row to see its biomes on the right. Base 1 usually represents the most noticeable parts of the planet. " +
                        "To add a biome, select it on the left then click Add →.\n" +
                        "Note: some biome mods might add extra 'Base' tile types and combine them for variety's sake " +
                        "but at the expense of mod compatibility (these are not vanilla-compatible). " +
                        "Doing this is a bit beyond the scope of this program. Instead, create a new biome template " +
                        "(with the mod in the import folder, etc.), then select the new template and generate new biomes!",
    };

    /// <summary>returns help for a control's tag without the help: prefix, or null for an unknown key.</summary>
    public static string? For(string key) => Texts.GetValueOrDefault(key);
}
