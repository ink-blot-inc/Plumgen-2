# Advanced guide

[First mod](../README.md#make-a-mod) · [Import](#edit-an-existing-mod) · [Generation](#generate-a-set-of-biomes) · [Placement](#control-where-biomes-appear) · [Troubleshooting](#troubleshooting)

## Edit an existing mod

PLUMGEN can read MBIN, MXML and EXML biome files. If you exported the mod yourself, open **Source Files** in the export results. You already have editable copies there.

1. Open **Folders & About → Imports**. Copy in a mod folder, a PC `.pak` file or both. For an existing PLUMGEN export, include the biome and spawner folders to bring back the planet placements.
2. In **Build Biomes**, choose **Import BIOMES folder** (Ctrl+I). PLUMGEN checks inside folders and PAKs for paths such as `MyMod/METADATA/SIMULATION/SOLARSYSTEM/BIOMES`.
3. Review the selected folders, then choose **Continue**. If you only copied in `BIOMES`, `BIOMES2` or similar numbered folders, PLUMGEN skips this screen. Use **Choose folders…** to review them yourself.
4. Choose the game version that produced the files. Check the placements in **Spawner** before exporting.

PLUMGEN reads current HGPAK files and older PSARC 1.4 mods with zlib compression and 64 KiB blocks. For mods from July 2018 through January 2025, choose **NEXT to Worlds Part 1**. If the archive uses another format, unpack it first and import the biome folders.

### Choose what to import

Each folder or PAK directly in **Imports** gets an entry on the left. PLUMGEN preselects the biome folders it finds. It leaves model assets such as `MODELS/PLANETS/BIOMES` unchecked.

- **Custom layouts** appear first. If PLUMGEN can't find a BIOMES folder, check one or more folders containing the biome definitions. To skip a mod, leave its folders unchecked. Loose files in Imports have a separate entry.
- **Partial imports** can include a whole folder or individual branches. Expand a folder with the arrow, or type part of a path and click **Select shown** or **Clear shown**. Filtering keeps your other selections.
- **Reset to BIOMES** restores the suggestions for all mods. **Clear all** starts with nothing selected. Check the file and mod counts at the bottom before you continue.

Select up to 100,000 files per import, with a maximum of 64 MiB per file. PLUMGEN reads MBINs directly from the archive and compresses temporary object lists. The original files stay in place. **Make CSV** and **Bulk import & update** use the same folder selection.

To reimport only the biomes from a PLUMGEN export, copy the `Planets_…` folder from **Source Files** into **Imports**. Leave out the `Spawner_…` folder. Each import can include up to **10 GiB** of XML, including MXML and EXML.

PLUMGEN can read up to 3 GiB of unpacked MBINs and convert up to 16 GiB of object lists before compression. Compressed object lists have a separate 1 GiB storage limit. Allow space on the temporary drive for the XML files and any compressed lists. PLUMGEN checks that at least 256 MiB will remain free.

For current files, choose **Worlds Part 2 or later**. PLUMGEN checks the active and bundled libraries for recent MBINs. For recognized older layouts, it asks before downloading a matching libMBIN from GitHub. It verifies the download and saves it for future imports. Your export version stays the same.

For a mod from 2016 or 2017, choose **Atlas Rises or earlier**. PLUMGEN can read prop settings and planet mappings from some launch, Foundation, Pathfinder and Atlas Rises files with an identifiable compiler stamp. For custom sub-biomes from those MBINs, choose a vanilla terrain template when exporting. Coverage varies by game patch.

Some mods put most of their biomes in `OBJECTS`. If PLUMGEN asks about special objects, check how many biomes would remain. Choose **Keep all** to inspect them before deciding which to export. Review the planet types in **Spawner** if PLUMGEN warns that the list is out of date.

For an unsupported MBIN, try **Check now** in step 3 or use MXML or EXML from the mod author. Keep a backup of the original. Check the author's permissions before sharing edits.

| Goal | Method |
| --- | --- |
| Combine several mods | Put their folders or PAKs side by side in **Imports** and import once. Check for overlapping names and placements. |
| Update mods separately | Use **Bulk import & update**. Each top-level folder or PAK produces one mod, even if you selected several folders inside it. |
| Reuse one biome | Use **Save Preset** in the editor. Choose **Load presets** on the start screen to use it again. |

## Generate a set of biomes

Choose **Generate several** on the start screen and enter a count. **Blend Mode** mixes models from different themes. Use **Configure density** to choose how many props each biome starts with.

To generate variations on a mod, put its `BIOMES` folder in **Imports**. Click **Make CSV**, select the original game version and give the template a name. Choose the new CSV under **Biome template**. Enable **Only use models from this template** to restrict the models available to the generator.

A preset saves a particular biome. A CSV template supplies models and settings for generating new ones.

## Adjust scale and density

Suppose a forest looks crowded. Select a tree and change one setting at a time.

| Goal | Change |
| --- | --- |
| Keep the trees but shrink the biggest ones | Lower `MaxScale`. Keep it at or above `MinScale`. |
| Leave more open ground between patches | Lower `Coverage`. Set it to zero to hide the prop temporarily. |
| Space trees farther apart within patches | Lower `FlatDensity`. |
| Replace a model | Double-click a replacement in **Models & Suggested**. |
| Apply a change to several props | Press **Ctrl+B** and review the selected props before applying the edit. |

**Preview** simulates a sample of flat ground. Use the mouse wheel to zoom. A circle outlines a large object's footprint. The side view shows its height range against a 1.8 m figure. Click a bar to select that prop. **vs Vanilla** compares your biome's density with the game's own biomes. Check the result in game to see how the terrain affects it.

### Enlarge biome props

In **Validate All Biomes → Large biomes (VLO)**, check **Enlarge biome props**. Start with **2×** or try **4×** for taller forests and larger rock formations. The multiplier ranges from 1 to 10 and applies to every biome in the editor.

PLUMGEN uses the model measurements from Preview, including the height of the tallest possible copy with vertical stretch. The multiplier sets an upper limit. A small tree may get the full increase while a towering mushroom in the same biome grows only slightly.

- **Distant Objects and Landmarks** get the most room to grow. A prop that grows 4× spawns at half its previous density on flat ground and slopes.
- **Objects and Detail Objects** grow up to 3× at the highest setting. PLUMGEN checks how crowded each patch is across both lists and limits growth on simple meshes. Detail Objects can grow up to 1.2 m tall. Short Objects stay below eye level. PLUMGEN reduces density as the footprint grows and aims to keep at least 75% of each list’s estimated spawns.
- VLO skips grass, models without measurements and props with lights or particle effects. Other selected fixes, such as **Improved grass**, still run.

VLO takes precedence over **Bigger small trees**, **A few giant trees** and **Increase density of sparse props** on props it enlarges. **Constrain** can still limit their size.

Check **Preview** before exporting, then try the result in game to judge visibility and pop-in. Press **Ctrl+Z** in the editor to undo validation. The checkbox resets each time you open the window. Checking it again applies the multiplier to the current sizes.

### Set swap chances

In **Validate all biomes → Advanced settings**, each swap has its own percentage. For example, under **Improve misc. planet variety**, the oak swap for eligible distant HQ trees and landmarks defaults to 15%. Over many matching props, expect about 15 swaps per 100. The exact number varies. Set that rule to 0% to skip it or 100% to apply it every time it matches. Other rules can still change the same prop.

An **Otherwise** rule runs only when the preceding swap misses. PLUMGEN converts older saved multipliers automatically. For example, a saved tree multiplier of 150% changes a 15% chance to 22.5%.

## Control where biomes appear

**Auto-Place** uses the biome name and tags from its props. A name like `Forest_Lush` can match lush planets. Auto-Place adds matches and preserves existing placements. Press **Ctrl+Z** to undo the additions.

For tighter control, choose a planet type and a tile row, then use **Add →**. **Base 1** usually represents the most noticeable parts of the planet. **Universal Tile Types** apply across planets, so adding a biome to **Cave** can affect caves on many worlds.

Check **Allow duplicates** under **Your Biomes** to add a biome to the same row more than once. For example, to favor Forest over Lava, add Forest twice and Lava once. The setting applies to both **Add →** buttons, **Auto-Place** and **Add ALL Biomes**. Uncheck it to skip duplicates again. Existing entries stay in place.

In list **III** (for example, **III · Biomes in Base 1**), click entries to select or deselect them. Press **Delete** or click **Del ✕** to remove the selected placements together. The biomes stay in the project. Press **Ctrl+Z** to undo.

**Fill empty rows** applies the current selection to *all* empty planet rows. For a forest that should appear only on frozen planets, leave it out of that selection and use another biome to fill the remaining gaps.

### Planet variants

In **Spawner**, open the **Advanced** tab and select a planet type. Higher weights make a variant more common relative to the others. Standard and purple star systems have separate weights. Press **Enter** or **Save** after editing. Change one weight at a time and keep a copy of the previous export for comparison.

## Shortcuts

| Keys | Action |
| --- | --- |
| F1 | Open Quick Start |
| Ctrl+Z / Ctrl+Y | Undo or redo within the current step |
| Ctrl+I | Import from the Imports folder |
| Ctrl+D / F2 | Duplicate or rename the selected biome |
| Ctrl+F | Search model paths |
| Ctrl+A in Spawner | Select all biomes |
| Enter in a value field | Save a value or an expression such as `3*5` |

## Portable mode

By default, PLUMGEN keeps projects in `Documents/PLUMGEN` and local settings, logs and extracted game files in `%LOCALAPPDATA%/PLUMGEN Data`.

For a portable copy, extract the program to a writable folder that only you control. The portable ZIP includes an empty `portable.txt` file beside `PLUMGEN.exe`. For a standard build, create that file before launching to enable portable mode. Projects go in `Workspace` and local data in `Workspace/AppData`.

Optional library downloads stay on each PC in `%LOCALAPPDATA%/PLUMGEN/Compiler`, including in portable mode. A new PC starts with the bundled library.

When updating, close PLUMGEN and extract the new version to a fresh folder. Copy your own `portable.txt` and `Workspace` into it before starting the new version. Check your files in **Folders & About** before retiring the old copy. Keep the workspace private.

## Troubleshooting

| Symptom | What to check |
| --- | --- |
| PLUMGEN won't start | Extract the whole Windows ZIP. Keep `PLUMGEN.exe` and `App` together. |
| No biomes appear after import | Use **Choose folders…** to check which folders are selected. Confirm the files contain biome definitions and the game version matches. |
| All biomes are placed but the checklist still reports gaps | A planet row can still be empty. Review **Empty rows** and assign a biome to each gap. |
| The compiler needs verification or the game just updated | In **Export Mod**, use **Check now**. Approve a fresh download if prompted. If the included library is damaged, extract a fresh copy of PLUMGEN. |
| You need to export offline | Use the included compiler and your local game files. Turn off the automatic check before exporting. Manual checks still contact GitHub. |
| The mod doesn't appear in game | Check the export result for errors. Make sure the mod folders sit directly in `GAMEDATA/MODS` and check for other mods changing the same files. |

For a bug report, include the app, game and compiler versions, what you did and the error message. [Remove personal details](../SECURITY.md#sharing-files-and-reporting-problems) from screenshots and log excerpts first.
