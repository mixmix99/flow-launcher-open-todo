---
name: release-plugin
description: Releasing the OpenTodo Flow plugin - date versions (yy.Mdd.N, valid semver), the current-release tag that starts the GitHub workflow, what the workflow checks and publishes, a dry run, installing a release by URL, and the later Flow plugin store (PluginsManifest) listing with its constraints on tags and versions. Use when asked to release, publish, bump or check the version, change the release or build workflow, or list the plugin in the Flow store.
---

# Release (OpenTodo plugin)

Details and reasons: [docs/release.md](../../../docs/release.md). This is the short recipe.

## Start a release

Only when the user asks. Everything must be committed and pushed to `main` first.

```powershell
git tag -f current-release
git push -f origin current-release
```

The same is available as the VS Code task `release (push current-release tag)`. `.github/workflows/release.yml` (windows-latest) then does the rest:

1. Version: `Scripts/Get-ReleaseVersion.ps1` gives `yy.Mdd.N` in German time: `26.1202.0` for the first release on 2 December 2026, then `26.1202.1` and so on. The script fails if the result is not a valid 3-part semver.
2. Build, test, then `Scripts/Publish.ps1 -Configuration Release -Version $VERSION`. It checks that the DLL has that version.
3. `Scripts/Package.ps1 -Version $VERSION`: writes the version into the published `plugin.json` and zips it to `Flow.Launcher.Plugin.OpenTodo.zip`. It checks that the zip has `plugin.json`, the DLL and `Images/icon.png`.
4. `gh release create v$VERSION ... --generate-notes --latest`.

Dry run: run the workflow by hand (`workflow_dispatch`) with `publish = false`. It builds and uploads the zip as a workflow artifact, with no release.

```powershell
gh workflow run release.yml -f publish=false
gh run watch
```

Install a release in Flow (until the plugin is in the store):

```text
pm install https://github.com/mixmix99/flow-launcher-open-todo/releases/latest/download/Flow.Launcher.Plugin.OpenTodo.zip
```

The install dialog then shows "Flow.Launcher.Plugin.OpenTodo by Unknown Author". That is hard-coded in Flow (`PluginsManager.InstallFromWeb`): the name comes from the zip file name and the author is always "Unknown Author" for URL installs. `plugin.json` cannot change it. After the install and in the store, the `plugin.json` / manifest author (`mixmix99`) is shown.

## Rules that must not be broken

- **Author is `mixmix99`** (the GitHub user name) in `plugin.json`, the csproj and the store manifest. Never the owner's full name.
- **Versions are `yy.Mdd.N`, always exactly three numeric parts without leading zeros.** Flow (`PluginsManager.IsUpdateAvailable`) compares two versions as semver only if both parse; otherwise it compares the text, which misses updates such as `26.12.9.1` → `26.12.10`. Never add a fourth part or a leading zero. `Mdd` = month × 100 + day keeps the order across months and years.
- **Release tags are `v<version>`, with no slash.** The store's updater takes the version from `/releases/latest` and only accepts download URLs matching `releases/download/<[A-Za-z0-9.]+>/<file>.zip`, so `release/v...` would be rejected.
- `plugin.json` in the repo keeps `"Version": "0.0.0"`. The real version is written only into the package.
- Local builds take today's date as the version (csproj default). The csproj derives a 4-part `AssemblyVersion`; keep it (see `local-run-and-test`).
- `build.yml` runs on pull requests and pushes to `main`. GitHub-hosted runners are free for this public repo, so no self-hosted runner is needed.

## Flow plugin store (later, when the user says everything works)

A one-time PR to `Flow-Launcher/Flow.Launcher.PluginsManifest` adds `plugins/OpenTodo-C0F1604A-8C72-4945-9EF4-5E8196E153EA.json`. The JSON template is in `docs/release.md`. Checklist (from the manifest README and Flow's plugin schema):

- `plugin.json` validates against `https://www.flowlauncher.com/schemas/plugin.schema.json`: `ActionKeywords` is an array, the ID is a UUID, `IcoPath` is a `.png`, and `csharp` goes with a `.dll`.
- The manifest file copies `ID`, `Name`, `Description`, `Author`, `Version` and `Language`/`Website` from the **latest release**, and adds `UrlDownload` (that release's zip), `UrlSourceCode`, `IcoPath` (jsDelivr URL, check that it answers 200) and `MinimumAppVersion` `2.0.0` (.NET 9).
- The release comes from a GitHub Actions workflow and the plugin follows the store policy.
- After the merge, mirrors take days up to a week to show it. Later releases are picked up every 3 hours; Description, Author, Language and Website are refreshed from the zip's `plugin.json`, and users get updates automatically. Ask before opening that PR: it is public and outward-facing.
