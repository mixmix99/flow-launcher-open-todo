# Repository AGENTS

This file is the agent-neutral guidance for the whole repository.

## What this is

A [Flow Launcher](https://www.flowlauncher.com) plugin (C#, .NET 9, WPF) for [OpenTodo](https://open-todo.app). Keyword `todo`. It adds tasks with OpenTodo's own quick-add syntax, which the server parses, and it lists, searches, completes, reschedules, edits, moves and trashes them. The goal is speed: the add row is always first, the list is held in memory, and nothing waits for the network if a stale list can be shown instead.

- Users: see [Readme.md](Readme.md). Releases: see [docs/release.md](docs/release.md).
- OpenTodo API: <https://open-todo.app/docs/api/> (raw: `https://raw.githubusercontent.com/OpenTodoApp/OpenTodo/main/docs/api.md`, `.../docs/openapi.json`).
- Flow plugin API: <https://www.flowlauncher.com/docs/#/develop-dotnet-plugins>. The package is `Flow.Launcher.Plugin` 5.1.0.

## Agent guidance

- Guidance for AI agents lives **only** in this `AGENTS.md` and in the project skills under `.agents/skills/`.
- Do not add files for a specific tool or vendor (`CLAUDE.md`, `.github/copilot-instructions.md`, `.cursor/`, ...), and no shims that point to this file.
- The one exception: `.claude/skills` is a symbolic link to `.agents/skills`, so Claude Code sees the same skills. Never put skills into `.claude/skills` directly; add them to `.agents/skills/`. On Windows the link needs `git config core.symlinks true` and Developer Mode or an elevated shell.
- Used prompts of work on issues go to `.agents/used-prompts/` (archive: `.agents/used-prompts/.done/`). Plans are saved next to the prompt as `.agents/used-prompts/<promptName>.plan.md`.

## Skills

Project skills live in `.agents/skills/`, one folder with a `SKILL.md` each. **Read the skill before doing the work it covers.** They describe how this repository does things, with recipes and traps, and reading them is faster than working it out from the code again.

| Skill | Read it when |
| --- | --- |
| [`local-run-and-test`](.agents/skills/local-run-and-test/SKILL.md) | building, running the tests, installing into Flow, restarting Flow, reading Flow's log, debugging, **before reporting that a change works** |
| [`query-results`](.agents/skills/query-results/SKILL.md) | changing what a query shows: a new row, a new `prefix:` route, a context menu entry, a key on a row, scores and order, icons and glyphs |
| [`opentodo-api`](.agents/skills/opentodo-api/SKILL.md) | calling a new OpenTodo endpoint, changing a DTO, quick add (parse, create, update, languages), the in-memory repository and cache |
| [`plugin-settings`](.agents/skills/plugin-settings/SKILL.md) | adding or changing a setting, the settings panel (dark mode), stored secrets |
| [`release-plugin`](.agents/skills/release-plugin/SKILL.md) | versions, the release workflow, the `current-release` tag, the Flow plugin store listing |

When you learn something the next agent would otherwise have to find out again (a convention, a trap, a recipe that finally worked), add it to the fitting skill in the same change. A new kind of work gets a new skill; list it here.

## Layout

```text
Flow.Launcher.Plugin.OpenTodo/
  Main.cs                 entry: InitAsync wires everything, QueryAsync routes, context menu, settings panel
  plugin.json             ID, keyword "todo", Version "0.0.0" (CI writes the real one)
  Api/                    OpenTodoClient (HTTP, JSON, errors, logging), IOpenTodoClient, Dtos/
  Services/               InMemoryTaskRepository + TaskSnapshot (cache), TaskFilter, TaskSearch, TaskFormatter,
                          QuickAddService + QuickAddMapper, TaskActions (complete, reschedule, priority, move, trash)
  Routing/QueryRoute.cs   empty / free text / edit:<id> / move:<id>
  Results/                ResultFactory (rows), ContextMenuFactory, ActionRunner (row actions + follow-up), Icons
  Model/                  Settings, TaskView
  View/, ViewModel/       settings panel (WPF)
  Helpers/                SecureValueProtector (DPAPI)
Flow.Launcher.Plugin.OpenTodo.Tests/   xUnit; Fakes/FakeOpenTodoClient, Fakes/FakeHttpHandler
Scripts/                  Build.ps1, Publish.ps1, Package.ps1, Get-ReleaseVersion.ps1
.github/workflows/        build.yml (PR + main), release.yml (tag current-release)
```

## Rules

- **Code style:** the user's C# style applies. That means block-scoped namespaces, the fixed member order with regions (`#region Public Methods`, then one `#region <MethodName>` per method), XML docs on every member, members sorted by name inside a group, `is { Count: > 0 }` instead of `.Any()`, `nameof()`, and single-line `if` without braces. Look at any existing file and copy its shape.
- **Every change to behaviour needs a test** in `Flow.Launcher.Plugin.OpenTodo.Tests` when it is logic: routing, filter, search, mapping, client or repository. Rows and WPF are checked by hand in Flow.
- **Never block a query on the network** when it can be avoided. Show what is known now, and push the rest with `ResultsUpdated` (see `query-results`).
- **The quick-add parser limit is 60 calls per minute.** Every new call path to `quick-add/parse` goes through `QuickAddService`, which debounces and caches.
- **Never log or print the API token**, and never put it in tracked files. The token is stored with DPAPI (`ApiTokenEncrypted`).
- User-facing texts are English. The quick-add line itself is in whatever language the user types.
- Keep [Readme.md](Readme.md) current when keys, rows, settings or routes change.
- **GitHub rule sets:** `main` takes changes through pull requests (squash only), needs the `build` check (Build workflow), and allows no force push or deletion. Release tags `v*` cannot be moved or deleted. The repo admin can skip both rules; agents work on a branch and open a pull request. `current-release` is deliberately not protected, because it is re-tagged for every release.

## Definition of done

1. `dotnet test OpenTodo.sln` is green with no new warnings.
2. The plugin is published into Flow and Flow restarted (skill `local-run-and-test`). The change was tried there, or you state plainly that it was not.
3. Flow's log shows no new `ERROR` for OpenTodo.
4. Readme and the skills are updated if the change touches what they describe.
5. Nothing is committed or pushed unless the user asked.
