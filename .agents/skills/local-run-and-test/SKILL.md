---
name: local-run-and-test
description: Build, test, install and debug the OpenTodo Flow Launcher plugin on the development machine - the scripts, installing into Flow and restarting it, where Flow's log and the plugin settings live, what the log lines mean, attaching the debugger, and the traps (locked DLLs, assembly version in XAML, PowerShell splatting). Use when asked to build, test, install or try the plugin, when Flow shows an error, when "check the logs" is asked, or before reporting that a change works.
---

# Run and test locally (OpenTodo plugin)

## The loop

```powershell
dotnet test OpenTodo.sln --nologo -v q                       # build + all tests (xUnit)
.\Scripts\Publish.ps1 -Configuration Debug -StopFlow         # stops Flow, publishes, copies into Flow's plugin folder
Start-Process "$env:LOCALAPPDATA\FlowLauncher\Flow.Launcher.exe"
```

- `-StopFlow` is required when Flow is running: Flow holds the plugin DLL open, and the copy fails otherwise.
- The copy to `%APPDATA%\FlowLauncher\Plugins\OpenTodo` is done by the csproj target `PostPublish`. It is skipped when `CI=true`.
- Run all three steps in one shell call. Then tell the user to try it, or try it yourself. There is no automated UI test.

VS Code tasks (`.vscode/tasks.json`):

| Task | What it does |
| --- | --- |
| `build` | `Scripts/Build.ps1` |
| `test` | `dotnet test` |
| `publish-and-install` | `Publish.ps1 -Configuration Debug -StopFlow` |
| `run-flow-launcher` | starts Flow |
| `publish-and-run-launcher` | both; preLaunch of the debug configuration |
| `release (push current-release tag)` | see skill `release-plugin` |

Debugging: use the launch configuration "Flow Launcher Debug (publish, start, attach)", or ".NET Attach" to a running `Flow.Launcher.exe`.

## Where things are

| What | Where |
| --- | --- |
| Installed plugin | `%APPDATA%\FlowLauncher\Plugins\OpenTodo` |
| Plugin settings (JSON, token encrypted) | `%APPDATA%\FlowLauncher\Settings\Plugins\Flow.Launcher.Plugin.OpenTodo\Settings.json` |
| Flow log | `%APPDATA%\FlowLauncher\Logs\<Flow version>\Flow.Launcher.<yyyy-MM-dd>.log` |
| Flow exe | `%LOCALAPPDATA%\FlowLauncher\Flow.Launcher.exe` |

Never print `Settings.json`, because it contains the encrypted token. Read single values if needed.

## Reading the log

```powershell
$log = Get-ChildItem "$env:APPDATA\FlowLauncher\Logs" -Recurse -Filter 'Flow.Launcher.*.log' | Sort-Object LastWriteTime | Select-Object -Last 1
Select-String -Path $log.FullName -Pattern 'OpenTodo' | Select-Object -Last 40 | % Line
Select-String -Path $log.FullName -Pattern 'ERROR' -Context 0,6 | Select-Object -Last 5    # then filter for OpenTodo / Main.
```

What the plugin writes (category `Main.OpenTodoClient`, exceptions under `Main`):

- `GET /api/v1/tasks -> 200 in 18 ms`: every request, with status and duration. Normal is 15–90 ms. Slow values are the signal for a persistent cache (see `opentodo-api`).
- `quick-add [de, en;q=0.9] "testing morgen" -> title "testing", chips: due=Do. 3. Dez.`: the languages sent, the line, and what the server recognised. **This is the first thing to check when a date or project is not recognised.** If the word is still in the title and no chip shows, the server did not know the word in those languages.
- `PluginManager.InitializePluginsAsync - Total init cost for <OpenTodo>`: the plugin loaded.
- ERROR lines from other plugins (for example `RDP-1.0.16 ... Didn't find config file`) are not ours.

## Traps that already happened

- **Settings panel "Could not load file or assembly ... Version=26.12.2.65535"**: WPF writes the assembly version into the XAML resource URI. A 3-part version is read back with revision 65535. The csproj therefore always builds a 4-part `AssemblyVersion` and `FileVersion` from `Version`. Do not remove that `PropertyGroup`.
- **`Publish.ps1` fails with "Switch: -"**: when splatting a one-element array, PowerShell unrolls it to a string. Build argument arrays with `$args = @(); $args += '...'`.
- **`HttpClient` not found**: WPF projects leave `System.Net.Http` out of the implicit usings. The csproj adds `<Using Include="System.Net.Http" />`.
- **A folder or namespace called `Query`** clashes with `Flow.Launcher.Plugin.Query`. That is why the router lives in `Routing`.
- **Glyph characters vanish in edits**: see skill `query-results` (write glyphs as `` escapes).

## Testing without Flow

- `FakeOpenTodoClient` (in the tests project) implements `IOpenTodoClient` in memory. It records `CreatedTasks`, `Updates`, `CreatedLabels`, `CreatedReminders` and `AddedLinks`, sets `ParseResult`, and holds `LoadGate` to keep a load pending.
- `FakeHttpHandler` tests `OpenTodoClient` itself: it records `LastRequest` and `LastBody`, and you set `Status` and `ResponseBody`.
- `QuickAddService` takes a clock (`Func<DateTime>`). Use `new Settings { DebounceMs = 0 }` in tests.
- Rows (`ResultFactory`) and `Main` need `IPublicAPI` and are not unit-tested. Move logic out of them into a service or `QueryRoute` so it can be tested.
- Against the real server, use `curl` or `Invoke-RestMethod` with the user's token **only if the user provides it for that purpose**. Reading calls (`GET`, `quick-add/parse`) are safe. Writing calls change the user's real todos, so ask first.
