# Release

## Start a release

```powershell
git tag -f current-release
git push -f origin current-release
```

The VS Code task `release (push current-release tag)` runs the same two commands.

[`.github/workflows/release.yml`](../.github/workflows/release.yml) then runs on `windows-latest`. It does the following:

1. It works out the version with [`Scripts/Get-ReleaseVersion.ps1`](../Scripts/Get-ReleaseVersion.ps1). The version is `yy.M.d` of today (Europe/Berlin), for example `26.12.2`. A second release on the same day gets `.1`, `.2` and so on (`26.12.2.1`).
2. It builds with `-p:Version=<version>`, runs the tests and publishes `win-x64` (framework-dependent).
3. It writes the version into the published `plugin.json` and zips the publish folder into `Flow.Launcher.Plugin.OpenTodo.zip`. `plugin.json` sits at the root of the zip.
4. It checks the zip (`plugin.json`, the DLL, the icon, and the version) and creates the GitHub release `v<version>` with generated notes, marked as latest.

To run the same build as a dry run, start the workflow by hand (**Actions → Release → Run workflow**) with `publish` turned off. The zip is uploaded as a workflow artifact, and no release is created.

## Why the versions and tags look like this

- **No leading zeros.** Flow Launcher compares plugin versions with semver (`SemanticVersioning.Version`) and only falls back to string comparison. `26.12.02` is not valid semver; `26.12.2` is.
- **Tag `v<version>`, not `release/v…`.** The updater of the Flow plugin manifest (`Flow.Launcher.PluginsManifest/ci/src/updater.py`) runs every 3 hours. It reads `https://api.github.com/repos/<repo>/releases/latest`, takes the version from the tag name minus `v`, and only accepts download URLs matching `releases/download/<[A-Za-z0-9.]+>/<file>.zip`. A tag with a slash is rejected.
- **`current-release` is only a trigger.** It is a lightweight tag that is moved and force-pushed. It never becomes a GitHub release itself.

## GitHub Actions minutes

The repository is public. Standard GitHub-hosted runners, including `windows-latest`, are free for public repositories, so no self-hosted runner is needed. GitHub advises against self-hosted runners on public repositories, because pull requests from forks could run code on them.

## Listing the plugin in the Flow plugin store (later)

Open a pull request to [Flow-Launcher/Flow.Launcher.PluginsManifest](https://github.com/Flow-Launcher/Flow.Launcher.PluginsManifest) that adds `plugins/OpenTodo-C0F1604A-8C72-4945-9EF4-5E8196E153EA.json`:

```json
{
  "ID": "C0F1604A-8C72-4945-9EF4-5E8196E153EA",
  "Name": "OpenTodo",
  "Description": "Add todos with OpenTodo's quick-add syntax, list, search, complete and edit them",
  "Author": "Frederic Beckmann",
  "Version": "<current version>",
  "Language": "csharp",
  "Website": "https://github.com/mixmix99/flow-launcher-open-todo",
  "UrlDownload": "https://github.com/mixmix99/flow-launcher-open-todo/releases/download/v<current version>/Flow.Launcher.Plugin.OpenTodo.zip",
  "UrlSourceCode": "https://github.com/mixmix99/flow-launcher-open-todo",
  "IcoPath": "https://cdn.jsdelivr.net/gh/mixmix99/flow-launcher-open-todo@main/Flow.Launcher.Plugin.OpenTodo/Images/icon.png"
}
```

After the pull request is merged, every new release is picked up automatically. The manifest requires the release to be built by a GitHub Actions workflow, which this repository already does.
