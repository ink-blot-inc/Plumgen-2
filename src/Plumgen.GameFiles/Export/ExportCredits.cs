namespace Plumgen.GameFiles.Export;

/// <summary>sharing terms for custom trees and a credit block for every exported mod.</summary>
public static class ExportCredits
{
    public const string TreePrompt = """
        ink-blot-inc also uses these custom HQ trees in their own mods. If you share a mod that includes them, enable these permissions on Nexus Mods or wherever you publish it.

        • Modification
        • Asset use
        • Forks and parallel versions

        Credit ink-blot-inc on the mod page and in a README in the archive. See Credits.txt in the export folder for the full terms.
        """;

    private const string TreePermissions = """
        CUSTOM HQ TREES
        ===============

        If you share a mod that includes these trees, apply these permissions on
        Nexus Mods or list the same terms wherever you publish it.

        Allowed with credit
        • Modification, including bug fixes and improvements
        • Asset use in other mods without asking first
        • Forks and parallel versions, including unofficial updates

        Other permissions
        • Donations and Nexus Mods Donation Points are allowed.
        • Do not reupload this mod to other sites or convert it for other games.
        • Do not use these assets in mods or files sold for money.
        • Ask ink-blot-inc before using generative AI to modify the custom models
          or using them to train generative AI models.
        • Only include assets you own or have permission to share. Check the
          terms for any assets from other authors.

        Giving credit
        • Credit ink-blot-inc for the custom HQ trees on the mod page and in a
          README inside the archive. When sharing an edited mod, credit its
          original author in both places as well.
        • ink-blot-inc used HGPAKtool by monkeyman192 to create the custom trees.

        """;

    internal static string ForMod(bool customHqTrees)
    {
        string credits = $"""
            MOD CREDITS
            ===========

            This mod was made with PLUMGEN {AppInfo.Version} for No Man's Sky.
            If you share it, please include these credits.

            • PLUMGEN by ink-blot-inc
            • MBINCompiler by monkeyman192

            PLUMGEN links
            • Nexus Mods  https://www.nexusmods.com/nomanssky/mods/4901
            • GitHub      https://github.com/ink-blot-inc/Plumgen-2

            Open this mod in PLUMGEN
            • In Build Biomes, click Open Imports folder.
            • Copy the mod folder or .pak file directly into Imports. If the
              spawner is separate, include it to keep the planet placements.
            • Click Import BIOMES folder. If prompted, review the selected BIOMES
              folders and click Continue.
            """;
        return customHqTrees ? TreePermissions + Environment.NewLine + credits : credits;
    }
}
