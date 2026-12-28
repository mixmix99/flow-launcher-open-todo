# OpenTodo for Flow Launcher

A [Flow Launcher](https://www.flowlauncher.com) plugin for [OpenTodo](https://open-todo.app). Add todos with the app's own
quick-add syntax, and list, search, complete, reschedule, edit, move and trash them without leaving the keyboard.

Keyword: `todo`

## Usage

| You type | You get |
|---|---|
| `todo` | **Add new todo**, **Open OpenTodo** (opens the web app), then your list (default: today and overdue) |
| `todo Auto abholen morgen #Privat p1` | **Add: Auto abholen** with the preview `📅 morgen · #Privat · ❗ p1`, then existing todos matching "Auto abholen" |
| `todo edit:<id> freitag @auto` | **Update: …**, changes only what you typed (title, date, project, labels, priority …) |
| `todo move:<id> priv` | the projects matching "priv" to move the task to |
| `todo edit: auto` / `todo move: auto` | no id yet: the tasks matching "auto" to pick from; Enter continues with that task |

The add row is always first. Press Enter to create the task.

On a task row:

| Key | Action |
|---|---|
| Enter | complete (or reopen a finished task); recurring tasks move to their next date |
| Ctrl+Enter | open the task in the OpenTodo web app |
| Shift+Enter | context menu: Complete/Reopen, Today, Tomorrow, Next week, No date, Priority p1–p4, Edit…, Move to project…, Move to trash, Open in browser, Copy title |

### Quick add

The line is parsed by your OpenTodo server (`POST /api/v1/quick-add/parse`). The plugin therefore understands exactly
what the app understands, in all of your account's languages (`heute`, `morgen`, `übermorgen`, `nächsten Mittwoch um 15 Uhr`,
`in 3 Tagen`, `12.11.`, `every weekday`, `#project`, `@label`, `p1`, `+30m`, `remind me 30 min before`, links …). See
[Quick add](https://open-todo.app/docs/quick-add/).

- Labels that do not exist yet are created, as in the app. Reminders and links are added after the task is created.
- The parser allows 60 calls per minute per account. The plugin waits until you stop typing for a moment (the
  "Preview delay" setting, 300 ms by default) and caches results, so normal typing stays far below that limit.
- Time spent (`30m/2h`) is not recorded yet. Use the app for that.

## Setup

1. Install the plugin (see [Install](#install)).
2. In OpenTodo, open **Settings → Integrations → API tokens → New token** and choose scope **full**. A `read` token
   can only list and search.
3. In Flow Launcher, open **Settings → Plugins → OpenTodo**. Enter your server URL (for example
   `https://todo.example.com`) and the token, then click **Test connection**.

The token is stored encrypted with Windows DPAPI for your Windows user.

### Settings

| Setting | Default | Meaning |
|---|---|---|
| Quick-add languages | empty = Windows display and format languages + English | Language codes the line is read in, for example `de, en`. They are sent as `Accept-Language`. The server adds your account's language unless that is set to "system". Without them only English is active, and `morgen` stays in the title |
| List without search | Today and overdue | Also available: Upcoming 7 days, All open, Inbox |
| Finished tasks | off, 3 days | Show recently finished tasks below the open ones |
| Include finished tasks in the search | off | |
| Keep Flow open after adding or changing a task | on | Lets you add or complete several tasks in a row |
| Maximum rows | 30 | |
| Reload tasks after (s) | 30 | The task list is kept in memory this long. An older list is still shown at once while a fresh one loads in the background |
| Preview delay (ms) | 300 | Wait after the last keystroke before the line is parsed |

## Install

The plugin is not in the Flow plugin store yet. Until it is, install a release by URL from the Flow search bar:

```
pm install https://github.com/mixmix99/flow-launcher-open-todo/releases/latest/download/Flow.Launcher.Plugin.OpenTodo.zip
```

Flow's confirmation dialog then says "Flow.Launcher.Plugin.OpenTodo by Unknown Author". Flow shows that for every install from a URL, because it takes the name from the file name and does not read the plugin's details before downloading. After the install, the plugin list shows the real name and author.

Once it is listed in the store, `pm install OpenTodo` works and Flow updates it automatically.

## How it works

- `GET /api/v1/tasks` returns all tasks; the API has no filters or search. The plugin loads tasks, projects and labels
  once, keeps them in memory (`InMemoryTaskRepository`) and filters and searches on the client with Flow's fuzzy search.
  Each request is logged with its duration in Flow's log (`%APPDATA%\FlowLauncher\Logs`). If loading turns out to be too
  slow for large accounts, a persistent local cache can replace the repository behind `ITaskRepository`.
- Changes use `PATCH /api/v1/tasks/{id}` (`completed_at`, `due`, `priority`, `project_id`), `DELETE` (trash, can be
  restored in the app), and `POST /api/v1/tasks` with an `Idempotency-Key`, so pressing Enter twice creates the task once.

## Development

Requirements: Windows, .NET 9 SDK, Flow Launcher.

| VS Code task | What it does |
|---|---|
| `build` | `Scripts/Build.ps1` (plugin and tests) |
| `test` | `dotnet test` |
| `publish-and-install` | stops Flow, publishes Debug to `%APPDATA%\FlowLauncher\Plugins\OpenTodo` |
| `publish-and-run-launcher` | the above, then starts Flow (used by the debug configuration to attach) |
| `release (push current-release tag)` | moves the tag `current-release` to HEAD and pushes it |

Project layout:

```
Flow.Launcher.Plugin.OpenTodo/
  Main.cs                 plugin entry: queries, context menu, settings panel
  Api/                    REST client and DTOs
  Services/               repository (cache), filter, search, quick add, task actions, formatting
  Routing/QueryRoute.cs   empty / free text / edit:<id> / move:<id>
  Results/                result rows and context menu
  View/, ViewModel/       settings panel
Flow.Launcher.Plugin.OpenTodo.Tests/   xUnit tests
Scripts/                  build, publish, package, release version
```

## Release

See [docs/release.md](docs/release.md). In short: `git tag -f current-release && git push -f origin current-release`.

## License

Free to use for everyone, privately and at work. Selling it, or publishing copies, modified versions or forks, is not allowed. See [LICENSE](LICENSE).
The included libraries keep their own licenses, see [THIRD-PARTY-NOTICES.txt](THIRD-PARTY-NOTICES.txt).
