namespace Plumgen.App.Help;

/// <summary>a heading and its text in the quick start guide.</summary>
public sealed record GuideSection(string Title, string Text);

public static class QuickStartGuide
{
    public static readonly IReadOnlyList<GuideSection> Sections =
    [
        new("What PLUMGEN does",
            "Create biomes for No Man’s Sky, place them on planets, then export a mod. Use Next and Back to move between steps.\n" +
            "PLUMGEN doesn’t autosave. Save individual biomes as presets or export the mod before closing."),
        new("Step 1: Build biomes",
            "Choose Generate a new biome or Load presets. Medium Density is the default. Choose Customize individual props to adjust how often each prop appears.\n\n" +
            "To edit a mod, copy its folder or .pak file into Imports and choose Import BIOMES folder. " +
            "PLUMGEN selects nested BIOMES folders for you. For a custom layout, check the folders with biome files. " +
            "Use Choose folders to import just part of a mod.\n\n" +
            "Work from left to right. Select a biome, then a prop and an attribute. Type a value in panel IV and press Enter. " +
            "The Preview tab on the right shows your changes. Double-click a model in Models & Suggested to use it.\n\n" +
            "Choose Next to open Spawner. Clear Validate all biomes to skip optional fixes. Crash fixes always run."),
        new("Step 2: Place on planets",
            "Auto-Place matches biomes to planet types by name and prop tags. Choose Select unplaced to find biomes with no placements.\n\n" +
            "To place a biome yourself, select it on the left. Under Sub-Biome Tile Types, choose a planet type and a tile row, then click Add →. " +
            "Base 1 usually represents the most noticeable parts of the planet.\n\n" +
            "Check for empty tile rows even if all biomes have placements. To fill every empty planet row, select biomes and choose Fill empty rows. " +
            "This leaves existing placements and universal tile types unchanged. Press Ctrl+Z to undo the fill."),
        new("Step 3: Export",
            "Review the checklist and enter the folder names. Use the same name for both parts to combine them. Click Export Mod. " +
            "On your first export, choose the game’s GAMEDATA/PCBANKS folder. PLUMGEN includes libMBIN. You can turn off update checks in step 3.\n\n" +
            "Each export has its own dated folder under Exports. Open Ready to Install and copy the folders inside it to GAMEDATA/MODS. " +
            "Back up any mod with the same name first. The dated folder also contains Credits.txt with sharing details and import instructions.\n\n" +
            "You’ll find editable copies in Source Files. To resume editing, copy the BIOMES folder from there into Imports."),
        new("Words you’ll see",
            "A biome is a collection of props. Each prop has a model and attributes that control its size, density and placement.\n\n" +
            "Distant Objects are visible from far away. Landmarks include large trees. Objects include bushes and rocks. " +
            "Detail Objects include grass and pebbles.\n\n" +
            "A CSV template supplies prop settings for generation and suggestions. A sub-biome defines a planet variant. " +
            "Tile types control where biomes can appear on that planet."),
        new("Shortcuts",
            "Press Ctrl+Z to undo an edit in the current step. Press Ctrl+Y or Ctrl+Shift+Z to redo it.\n" +
            "Ctrl+I imports a mod. Ctrl+D duplicates the selected biome. F2 renames it. Delete removes the selected biome or prop.\n" +
            "Ctrl+F searches model paths. Ctrl+B edits multiple props. Ctrl+A selects all biomes in Spawner.\n" +
            "In the value field, press Enter to save or use the up and down arrows to adjust a number. You can also enter expressions such as 3*5.\n" +
            "F1 opens this guide."),
        new("Tips",
            "To hide a prop without deleting it, set Coverage to 0.\n" +
            "To merge mods, put their folders or .pak files in Imports and import once. " +
            "To update each mod separately, choose Bulk import & update.\n" +
            "To create a template from an imported mod, choose Make CSV.\n" +
            "Use Folders & About to find your files or visit the project page."),
    ];
}
