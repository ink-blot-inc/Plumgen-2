# Security and privacy

PLUMGEN runs with your Windows account's permissions. Use a folder that only you can change. Keep the app and its App folder together. Never use someone else's portable workspace or settings. Import only the mod files, presets or templates you need.

## What goes online

PLUMGEN has no telemetry, automatic crash reporting or self-updater. Step 3 checks GitHub for MBINCompiler on the first export of a session by default. Turn off automatic checks before exporting to use the included compiler offline. **Check now** makes a request even if automatic checks are off.

An older mod may need a compatibility download. PLUMGEN asks first, including when automatic checks are off. It contacts GitHub for that library only if you agree.

GitHub and its download servers can see your IP address and request information, including the PLUMGEN app identifier. PLUMGEN does not send your projects, game files, settings or logs. Website links open in your browser. Windows, your browser, cloud sync tools and MBINCompiler have their own privacy settings and behavior.

## What runs

PLUMGEN uses the included .NET runtime. Conversions run in a separate PLUMGEN process with a time limit. The converter receives file contents through a pipe. Importing a .pak only stages supported files under BIOMES in temporary storage. PLUMGEN never loads libraries from a mod or a portable workspace.

The bundled library and supported older releases have SHA-256 checksums built into PLUMGEN. Optional updates come from the upstream MBINCompiler GitHub release with your approval. PLUMGEN verifies the download location, size and SHA-256, checks the library API and saves updates under `%LOCALAPPDATA%/PLUMGEN/Compiler`. Each converter process hashes the bytes it loads. If an update is missing or fails verification, PLUMGEN falls back to its bundled library.

The update checksum comes from GitHub. It cannot establish that an upstream release is safe or protect against someone who can change both the cached library and its checksum. The converter runs with your account’s permissions. Keep a backup of your work and avoid running PLUMGEN as administrator.

## Sharing files and reporting problems

- Share only the mod folders you intend to distribute. Check author names, paths and filenames before sharing.
- For a security problem, contact the maintainer privately. Use GitHub's **Report a vulnerability** if available. Include your PLUMGEN version and a short description. Leave personal files and sensitive details out of public issues.
