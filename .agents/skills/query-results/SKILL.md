---
name: query-results
description: How the OpenTodo Flow plugin answers a query - routing (empty, free text, edit:, move:), the rows built by ResultFactory, scores and order, the live quick-add preview via ResultsUpdated, row actions with ActionRunner and their follow-up, modifier keys, the Shift+Enter context menu, icons and Segoe Fluent glyphs. Use when adding or changing a row, a route or prefix, a key or action on a row, a context menu entry, the order of results, or an icon.
---

# Queries and result rows (OpenTodo plugin)

## Flow of a query

`Main.QueryAsync` → `QueryRoute.Parse(query.Search)` → one of:

| Route | Typed | Main method | Rows |
| --- | --- | --- | --- |
| `Empty` | `todo` | `QueryListAsync` | `AddNewRow`, `OpenAppRow`, then `TaskRows` of the configured `TaskView` |
| `FreeText` | `todo Auto abholen morgen` | `QueryFreeTextAsync` | `AddRow` (preview), then `SearchRows` of the parsed title |
| `Edit(id, text)` | `todo edit:0a1b2c3d freitag` | `QueryEditAsync` | `UpdateRow` with preview |
| `Edit("", search)` | `todo edit: auto` | `PickTaskRows` | hint + tasks; Enter → `QueryRoute.ForEdit(...)` |
| `Move(id, filter)` | `todo move:0a1b2c3d priv` | `QueryMoveAsync` | `ProjectRows` |
| `Move("", search)` | `todo move: auto` | `PickTaskRows` | hint + tasks; Enter → `QueryRoute.ForMove(...)` |

The plugin is not configured → a single `ErrorRow("Set up OpenTodo", ..., openSettings: true)`. API errors become an `ErrorRow`, and a cancelled query (the user typed on) returns `[]`.

## Adding a route (`prefix:`)

1. `QueryRoute`: add a nested record, a `const string XxxPrefix`, a branch in `Parse` (with `TrySplit`, where `prefix: text` gives an empty id), and a `ForXxx(...)` builder if other rows link to it.
2. Add a test in `SearchAndRoutingTests.Parse_RecognisesRoutes`.
3. `Main.QueryAsync`: add a switch arm and a `QueryXxxAsync` method in the Private Methods group, sorted by name with its own region.
4. Rows go into `ResultFactory` (or `ContextMenuFactory`). Link to the route with `_runner.ChangeQuery(QueryRoute.ForXxx(...))`.
5. Add it to the Readme usage table.

## Order of rows: scores

- `ResultFactory.TopScore` (1,000,000) goes to the add, update, error and hint rows. `TopScore - 1` goes to the second fixed row (`OpenAppRow`).
- Task rows get `TaskBaseScore - index` (100,000 down), so the order of the list given in is kept. Project rows add the fuzzy score.
- **Always set `AddSelectedCount = false`.** Otherwise Flow lifts often-chosen rows above the add row.

## Live preview (the parser is slow-ish and rate limited)

`QueryFreeTextAsync` and `QueryEditAsync` return rows at once, with `parsed = null` ("Reading date, project and labels…"). Then `PushPreviewAsync` waits for `QuickAddService.PreviewAsync`, which debounces by `DebounceMs` and caches, and raises `ResultsUpdated` with the full rows, unless the token was cancelled. `TryGetCached` skips all of this when the line was parsed before. Follow the same pattern for anything else that needs the network after the first rows: never await it inside the query.

## Row actions

- Network actions use `AsyncAction = _runner.Run(async () => { ...; return "message"; }, ActionRunner.FollowUp.X)`. `Run` shows the message (or the error as `ShowMsgError`) and then, if `KeepOpenAfterAction` is set, applies the follow-up:
  - `ClearQuery`: back to `todo `, used after adding, updating and moving.
  - `Requery`: the same query again, used after completing from the list.
  - `BackAndRequery`: leaves the context menu, then requeries. Used by context menu entries.
- Only-navigation actions: `Action = _ => { _runner.ChangeQuery("..."); return false; }`. Returning `false` keeps Flow open.
- Modifier keys: `AsyncAction = context => context.SpecialKeyState.CtrlPressed ? ... : ...` (see `ResultFactory.TaskRow`: Enter toggles done, Ctrl+Enter opens in the browser).
- Task changes go through `TaskActions`, which calls the API and then updates the repository (`ApplyTask` / `RemoveTask`), so the next query shows the change without reloading.
- Web URLs: `ResultFactory.WebUrl(path)` gives `{server}/{path}`. A task is `task/{id}`.
- `ContextData = task` on task rows lets `LoadContextMenus` build the menu. `CopyText` is what Ctrl+C copies.

## Context menu (Shift+Enter on a task)

`ContextMenuFactory.Build(task)`: `Row(title, subtitle, glyph, work)` for actions (`BackAndRequery`) and `QueryRow(title, subtitle, glyph, search)` for entries that switch to a route (Edit…, Move to project…). Add the entry there and to the Readme key table.

## Icons and glyphs

- Images: `Icons.Main`, `Icons.Add`, `Icons.Done`, `Icons.Error` (`Images\*.png`, 128 px, generated, not the OpenTodo logo). New images need `CopyToOutputDirectory` in the csproj (`Images\*.png` is already a wildcard).
- Glyphs: `Icons.Glyph("")` with Segoe Fluent Icons. Flow shows the glyph when glyph icons are on, and the image otherwise, so set both.
- **Write glyphs as `\uXXXX` escapes, never as the literal character.** They are private-use characters: editing tools drop them silently, and the row then has no icon. Ones in use: E710 add, E739 open task, E73E done, E7A7 reopen, E787 calendar, E7C1 priority, E70F edit, E8DE project/move, E74D trash, E8A7 open in a new window, E8C8 copy, E783 error. To find the code of an existing glyph: `[int][char]` in PowerShell, or look it up in the Segoe Fluent Icons list on learn.microsoft.com.
