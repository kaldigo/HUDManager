# Maintained Dalamud forks

Keep upstream names and identity by default. Check the publisher's live feed
and ZIP before editing. Preserve the display name, InternalName, DLL and
manifest filenames, namespaces, configuration paths and formats, commands,
IPC endpoints, public APIs and integration identifiers. Preserve differences
between upstream feed and packaged names. A fork repository name does not
change plugin identity. Only rebrand on explicit owner instruction.

Use the custom icon in the shared collection style. Keep changes limited to
requested features, that icon and necessary build, test and release wiring.
Isolate fork code in separate files with small integration points. Prefer
packaging overrides to edits in upstream metadata. Avoid unrelated cleanup,
formatting, refactors or dependency changes. Preserve upstream Git ancestry.

Set up and verify scheduled upstream sync and checked automatic releases per
DalamudPlugins/AGENTS.md and docs/ADDING-PLUGINS.md. Use AutoRetainer,
Questionable and Stylist as precedents. Keep conflicts and sensitive changes
for manual review. Verify the built DLL, package and live feed against upstream
identity and check existing configuration compatibility before calling it done.

# Plugin release completion

Whenever a plugin release or deployed plugin update is published, update its
installation repository/feed as part of the same task. Publishing source changes,
tags, or GitHub release assets alone does not complete a plugin update.

This project's central installation repository is `kaldigo/DalamudPlugins`, with
the user-facing feed at `main/pluginmaster.json`. Follow that repository's own
`AGENTS.md` and release validation requirements.

For testing-only releases, update the plugin's candidate in
`testing-sources.json` and refresh the feed's testing version/API/download fields.
Preserve stable versions and stable install/update URLs; a testing release does
not authorize promotion to stable.

Publish and verify immutable release assets before advertising them. Run the
feed repository's required checks, publish the corresponding feed registration,
and verify the live public feed advertises the intended version and download URL.
Report a plugin release as complete only after confirming this distribution step.
