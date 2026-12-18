# PLUMGEN 2

Build and edit biome mods for **No Man's Sky** on Windows. Start with a preset, generate new biomes or open an existing mod. You can change the size and density of trees, rocks and grass, preview their spacing, and choose which planets they appear on.

[Install](#install) · [Coming from PLUMGEN 1](#coming-from-plumgen-1) · [Make a mod](#make-a-mod) · [Find your files](#find-your-files) · [Advanced guide](docs/advanced.md) · [Build from source](docs/building.md)

**One-minute walkthrough** · [Download the video (MP4, 1080p, 9.6 MB)](docs/PLUMGEN-2-Walkthrough.mp4?raw=true)

https://github.com/user-attachments/assets/0c7e6760-e372-453c-aac7-a5fdf6eab446

![Build Biomes with a cedar selected. MaxScale is set to 2 and the map highlights the trees in pink.](docs/biome-editor.png)

## Install

You need 64-bit Windows and a PC copy of No Man's Sky to export a mod. The Windows build includes .NET 10 and [libMBIN](https://github.com/monkeyman192/MBINCompiler), the library behind MBINCompiler.

1. Extract the Windows ZIP to a new folder where you can save files. The portable release (`PLUMGEN-2.0-portable-win-x64.zip`) keeps your projects in `Workspace` beside the app.
2. Open `PLUMGEN.exe`. Leave the `App` folder beside it.

PLUMGEN runs without administrator access. If you downloaded the source ZIP or cloned this repository, follow the [build instructions](docs/building.md).

## Coming from PLUMGEN 1

PLUMGEN 2 is a C# rewrite of the Python editor. You'll still work through **Build Biomes → Spawner → Export Mod**. You can now open a supported PC `.pak` directly, pick folders from several mods at once and import MBIN, MXML and EXML files together.

| Task | PLUMGEN 1 | PLUMGEN 2.0 |
| --- | --- | --- |
| Open a packed mod | Unpack the archive and decompile MBINs to MXML or EXML. | Copy the `.pak` or mod folder into **Imports**. PLUMGEN finds nested `BIOMES` folders. |
| Combine mods | Arrange the XML folders side by side, often as `BIOMES` and `BIOMES2`. | Review all sources together. Expand folders, filter paths and select the parts you want. |
| Set up file conversion | Install .NET 8 and download MBINCompiler when prompted on first export. | The Windows ZIP includes the runtime and converter. PLUMGEN asks before downloading an extra library for older formats. |
| Find an export | Look in `__Exported Mod Files` for `MBINs_EXMLs_Use_These` and `MXMLs`. | Open **Ready to Install** or **Source Files** from the export results. |

To copy your old presets and CSV templates, choose **Folders & About → Copy from an Older PLUMGEN**. PLUMGEN skips files that already exist in the destination.

### Import and export timings

Both versions loaded **251 biomes, 4,091 props and 17 planet types** from the same 417 vanilla MXML files. The table shows median times over 10 runs per version on one Linux machine.

| Task | PLUMGEN 1 (Python) | PLUMGEN 2.0 (C#) |
| --- | ---: | ---: |
| Import 417 files | 2.75 s | 0.63 s |
| Write 251 biome object files as MXML | 0.67 s | 0.43 s |

The second row covers only the time spent writing biome objects. A full export also includes spawner files, MBIN compilation and any game files that need extracting.

<details>
<summary>Test setup, output checks and mixed formats</summary>

The comparison used Python revision `77885dc` (CPython 3.12.14, lxml 6.1.1) and C# revision `ff4cd7a` (.NET 10.0.16, Release). Both ran on the same machine with a four-CPU quota. Each process completed two warm-up runs before the 10 timed runs. The versions ran one at a time, alternating which went first.

**Import** used the same 75.6 MB `BIOMES` folder and the **Worlds Part 2 or later** setting. Timing included file discovery, temporary copies in PLUMGEN 2 and reading biome and planet data. It excluded startup and UI interactions. Both versions also loaded 103 sub-biomes.

**Export** used the same biome order, random seed and vanilla template. Each run wrote to a fresh folder. All 251 paths and per-biome prop counts matched. PLUMGEN 2 retained player collision for 20 cave props on `CAVEGRASSCLUMP` and used different capitalization for the `IsFloatingIsland` flag.

**Mixed formats** were tested separately. Both versions loaded three MXML biomes. With two custom folders selected, PLUMGEN 2 also loaded a fourth biome from a loose MBIN and a fifth from a PC HGPAK under `MyMod/METADATA/SIMULATION/SOLARSYSTEM/BIOMES`.

</details>

## Make a mod

Press **F1** to open the Quick Start guide. **PLUMGEN doesn't autosave.** Choose **Save Preset** to keep an individual biome, or export the mod to save your biomes and their planet placements together.

### 1. Build Biomes

- **Start fresh.** Choose **Generate a new biome** and try **Medium Density**. To make a batch, choose **Generate several…**.
- **Start from a preset.** Choose **Load presets** to open a bundled biome or one you've saved.
- **[Edit an existing mod](docs/advanced.md#edit-an-existing-mod).** Click **Open Imports folder** and copy a mod folder or PC `.pak` file into it. Back in PLUMGEN, choose **Import BIOMES folder**. For a custom layout, select the folders containing biome definitions.

To make trees smaller, select a tree under **Landmarks** and choose **MaxScale**. Enter a lower value, keeping it at or above **MinScale**, then press **Enter**. Use the pink circles in **Preview** to compare the size and spacing of the selected trees. Press **Ctrl+Z** to undo.

Choose **Next: Spawner**. If **Validate all biomes** is checked, you can review the optional fixes before continuing. PLUMGEN applies the required crash fixes even if you skip the optional ones.

### 2. Spawner

**Auto-Place** matches biomes to planet types using their names and props. To put a forest on frozen planets yourself, select the forest under **Your Biomes**, choose **Frozen** and **Base 1**, then click **Add →**.

Check for unplaced biomes and empty tile rows before exporting.

- **Select unplaced** highlights biomes that won't appear on any planet.
- **Empty rows** counts planet tile rows with no biomes assigned. Select the biomes you want in **every** empty row, then choose **Fill empty rows**. Rows that already have biomes stay as they are.

To make one biome more likely to appear, turn on **Allow duplicates** and add it to the same row again. See [Control where biomes appear](docs/advanced.md#control-where-biomes-appear) for examples.

### 3. Export Mod

1. Review the checklist. Give the biome and spawner folders distinct names, such as `Planets_MyBiomes` and `Spawner_MyBiomes`. The first contains the biome objects. The second tells the game where they can appear.
2. Click **Export Mod**. When prompted, select the game's `GAMEDATA/PCBANKS` folder. The first export takes longer while PLUMGEN extracts the files it needs.
3. Open **Ready to Install**. Back up your saves and any mods with matching names. Copy **both folders inside** to the game's `GAMEDATA/MODS` folder.

```text
GAMEDATA/
└── MODS/
    ├── Planets_MyBiomes/
    └── Spawner_MyBiomes/
```

**Ready to Install** contains the MBIN and EXML files for the game. Keep the editable MXMLs in **Source Files** if you want to [edit the mod again](docs/advanced.md#edit-an-existing-mod).

Each dated export includes `Credits.txt` with the PLUMGEN version, credits and instructions for reopening the mod. If you select **Export custom HQ trees**, review the sharing terms before choosing **I Agree**. The file includes those terms for reference.

## Find your files

**Folders & About** opens the folders on your PC. Each export has its own dated folder.

| What you need | Default location |
| --- | --- |
| Finished mods and editable copies | `Documents/PLUMGEN/Exports` |
| Mod folders, `BIOMES` folders or PC `.pak` files to import | `Documents/PLUMGEN/Imports` |
| Saved biomes | `Documents/PLUMGEN/Presets` |
| CSV templates | `Documents/PLUMGEN/Templates` |
| Decompiled game files | **Folders & About → Vanilla biomes** or **Vanilla models** |

[Portable mode](docs/advanced.md#portable-mode) uses the `Workspace` folder beside the app. Older workspaces may retain their original folder names.

## Updates and help

- **PLUMGEN** updates are manual. Download new versions from Nexus Mods when available. Close the app and extract the new version to a fresh folder. For portable installs, follow the [workspace transfer instructions](docs/advanced.md#portable-mode).
- **libMBIN** updates are optional. By default, PLUMGEN checks GitHub on the first export of each session. To disable automatic checks, clear **Check GitHub on the first export each session** in **Export Mod**. Click **Check now** to check manually.
- **Privacy.** PLUMGEN has no telemetry or automatic crash reporting. [Security and privacy](SECURITY.md) explains when the app goes online and what to remove from a bug report.

The [advanced guide](docs/advanced.md) covers imports, batch editing, templates, planet weights, shortcuts and troubleshooting. The [developer guide](docs/building.md) explains how to build, test and package your own version.

## License

PLUMGEN is an unofficial modding tool with no affiliation with Hello Games. No Man's Sky belongs to its respective rights holders.

PLUMGEN's C# code is licensed under [GPL-3.0-only](LICENSE). libMBIN uses LGPL v3. The [Plumgen Orbit heading font](src/Plumgen.App/Assets/Fonts/PlumgenOrbit-Regular.ttf) uses the MIT license. See [third-party notices](THIRD-PARTY-NOTICES.txt) for the full license texts.
