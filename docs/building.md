# Build PLUMGEN from source

[Back to the user guide](../README.md) · [Security and privacy](../SECURITY.md)

You can build the Windows x64 package on Windows or Linux. The standalone build needs the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) and access to NuGet for the initial restore. It works without Python, game files, a signing key or access to a private repository.

## Build and test

Extract the source ZIP or clone the repository. Open a terminal in the directory containing `Plumgen.slnx`. Check that `dotnet --version` selects the SDK specified in [global.json](../global.json) or a compatible patch.

```sh
dotnet msbuild build.proj
```

This restores locked dependencies, runs the tests and publishes the Windows app with its runtime. For version 2.0, look in `artifacts/` for `PLUMGEN-2.0-win-x64.zip` and its `.sha256` file. Extract the entire ZIP on Windows to try it.

| Task | Command |
| --- | --- |
| Build a portable test ZIP with an empty `Workspace/Imports` beside PLUMGEN.exe | `dotnet msbuild build.proj -p:PortableTest=true` |
| Run tests without publishing | `dotnet msbuild build.proj -t:Test` |
| Run the editor in a desktop session | `dotnet run --project src/Plumgen.App` |
| Check a downloaded ZIP in PowerShell | `Get-FileHash .\PLUMGEN-2.0-win-x64.zip -Algorithm SHA256` |
| Check both downloaded ZIPs on Linux | `sha256sum -c PLUMGEN-2.0-SHA256SUMS.txt` |

Run the checksum commands in the download directory. Compare the hash with the checksum for the exact file you downloaded. ZIP timestamps can differ between builds.

## Rebuild or replace libMBIN

The Windows package uses the unmodified [libMBIN-dotnet10.dll from v7.15.2-pre1](https://github.com/monkeyman192/MBINCompiler/releases/tag/v7.15.2-pre1), stored as `third_party/libMBIN/libMBIN.dll`. Its SHA-256 is `3f97ad733eb6fe506464784f2d4601d97a3e1afaeaa24e184b083b6a34f4e411`.

To build your own library, extract `third_party/libMBIN/libMBIN-v7.15.2-pre1-source.zip` outside this repository. From the extracted folder run `dotnet build libMBIN-DLL/libMBIN-DLL.csproj -c Release -f net10.0`. Replace the DLL in `third_party/libMBIN` with the resulting libMBIN.dll. Set `BundledDigest` in [LibMbin.cs](../src/Plumgen.GameFiles/MbinCompiler/LibMbin.cs) to the lowercase SHA-256 of your build and update `Bundled` if the version changes. Rebuild PLUMGEN as above. Keep the matching library source, license and notices with your distribution and update the source archive name in the project if necessary.

## Optional reference tests

Eight comparisons use a separate extraction of No Man's Sky files. They skip automatically when `PLUMGEN_TEST_DATA` is unset. The reference files were decompiled with MBINCompiler 7.10.0.1. Other game or compiler versions can produce different bytes.

Point the variable to the **parent** of `_Extracted Vanilla Game Files`, which must contain the `MXMLs` directory. For example, in PowerShell with the default workspace and a compatible extraction, run

```powershell
$env:PLUMGEN_TEST_DATA = Join-Path $env:LOCALAPPDATA 'PLUMGEN Data'
dotnet msbuild build.proj -t:Test
```

Keep reference files outside the repository. The Foundation cave preset intentionally preserves player collisions on five rock placements. The tests cover those placements and the full export.

## Where to make changes

| Project | Responsibilities |
| --- | --- |
| [Plumgen.App](../src/Plumgen.App) | Avalonia windows, editor, previews, placement controls and export checklist |
| [Plumgen.Core](../src/Plumgen.Core) | Biome generation, editing, placement rules and project data |
| [Plumgen.GameFiles](../src/Plumgen.GameFiles) | Imports, game archives, MBINCompiler and export files |
| [Tests](../tests) | Unit tests, headless UI tests, fixtures and reference comparisons |

Dependency versions live in [Directory.Packages.props](../Directory.Packages.props). After an intentional dependency change, run `dotnet restore Plumgen.slnx --force-evaluate -p:Configuration=Release`, review the lockfile changes and update the [third-party notices](../THIRD-PARTY-NOTICES.txt) as needed.

## Distribute a fork

1. Set the version in [Directory.Build.props](../Directory.Build.props). Update the project links, download names and [Getting Started](../Getting%20Started.txt) instructions for your release. Identify your changes and retain the applicable licenses and notices.
2. Commit your changes and build from a clean checkout. Test the packaged app on Windows with a fresh workspace and an actual game export.
3. Package the matching source. For example, in a Git checkout after building, the following command includes only files committed at `HEAD`.

   ```sh
   git archive --format=zip --prefix=Plumgen2/ --output=artifacts/source.zip HEAD
   ```

4. Extract that archive into a separate directory and run the build again. Verify the notices, keep private settings and game files out of the distribution, and publish the corresponding source alongside the Windows ZIP with checksums for both. Follow the [GPL-3.0-only terms](../LICENSE).

## Create a draft release

1. Check the version in [Directory.Build.props](../Directory.Build.props) on `main`. The [Create Release workflow](../.github/workflows/release.yml) uses that number for the downloads and tag, for example `v2.0`. An existing draft, release or tag for the same version stops the run.
2. In GitHub, open **Actions → Create Release → Run workflow**. Select **main** and click **Run workflow** once. One Linux job runs the tests and builds the self-contained Windows x64 app.
3. Follow the link in the run summary or open **Releases**. The draft contains the portable Windows ZIP, source ZIP from the same commit and SHA-256 checksums for both. Download and test the portable ZIP on Windows before publishing. Extract it to a writable folder so PLUMGEN can create files in `Workspace`.
4. Edit the release notes and click **Publish release** when ready. GitHub uses the repository’s visibility. For Nexus Mods, upload the portable ZIP and matching source separately so users can get both even if the repository is private.

## GitHub checks

[Build and test](../.github/workflows/build.yml) runs one Linux job for pull requests to `main` that change code, tests, build inputs or the workflow. Drafts wait until they’re ready for review. Documentation changes under `docs/` and direct pushes to `main` skip the automated run. A new run cancels the previous one for the same pull request.

To check a branch manually, open **Actions → Build and test → Run workflow**. Leave the Windows option off for Linux tests. Select it to test and build the Windows ZIP on a Windows runner. The workflow discards the ZIP after the check. Build locally to keep a copy.

[Dependabot](../.github/dependabot.yml) checks NuGet packages and GitHub Actions monthly. It groups minor and patch updates into one open version pull request per ecosystem. Review major upgrades and the bundled libMBIN separately. To refresh a stale update, comment `@dependabot rebase` on its pull request. GitHub manages vulnerability alerts and security updates separately in the repository settings.
