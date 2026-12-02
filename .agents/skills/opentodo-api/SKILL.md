---
name: opentodo-api
description: The OpenTodo REST API as the Flow plugin uses it - base URL and token, endpoints and their shapes, JSON conventions (snake_case, explicit nulls, Unix ms), errors and the 60/min quick-add limit, the quick-add parse/create/update pipeline and its languages (Accept-Language), how to add an endpoint (IOpenTodoClient, OpenTodoClient, fake, tests), and the in-memory repository with its cache. Use when calling a new endpoint, changing a DTO, debugging quick add (a date or project not recognised), or changing how tasks are loaded and cached.
---

# OpenTodo API (as used by the plugin)

Reference: <https://open-todo.app/docs/api/>. Raw, for fetching: `https://raw.githubusercontent.com/OpenTodoApp/OpenTodo/main/docs/api.md` and `.../docs/openapi.json`. Read the section first before using a new endpoint; do not guess field names.

## Basics

- Base URL: `{Settings.ServerUrl}/api/v1/...`. The server is self-hosted, and the URL is trimmed of whitespace and a trailing `/` (`OpenTodoClient.BuildUri`).
- Auth: `Authorization: Bearer ot_...`. The token is made in OpenTodo: Settings → Integrations → API tokens. Scope `full` is needed for writes; a `read` token gets `403 insufficient_scope`.
- JSON (`OpenTodoClient.JsonOptions`): snake_case, case-insensitive, nulls left out for typed bodies. **`JsonObject` bodies keep explicit nulls**, which is how a PATCH clears a field (`{"completed_at": null}` reopens). Use `JsonObject` for PATCH bodies.
- Times: `completed_at` and similar are Unix **milliseconds**. `due` is `{date: "yyyy-MM-dd", time?: "HH:mm", tz?: IANA}`, a floating date unless `tz` is set.
- Errors: `{error: {code, message}}` becomes `OpenTodoApiException` (`StatusCode`, `Code`, `ToUserText()` with hints for 401, 403, 404, 429). Every request is logged with its duration.

## Endpoints in use (`IOpenTodoClient`)

| Call | Endpoint | Note |
| --- | --- | --- |
| `GetTasksAsync` | `GET /tasks` | **all** tasks, envelope `{tasks: []}`; no filter, search or paging, so the plugin filters and searches on the client |
| `GetProjectsAsync` / `GetLabelsAsync` | `GET /projects`, `GET /labels` | envelopes `{projects}`, `{labels}` |
| `GetMeAsync` | `GET /me` | connection test, `auth.scope` |
| `ParseQuickAddAsync` | `POST /quick-add/parse` | `{line, today, now}` → `{title, fields, chips, unmatched}`; writes nothing; **60 calls/min per account** |
| `CreateTaskAsync` | `POST /tasks` | `Idempotency-Key` header: Enter twice creates the task once |
| `UpdateTaskAsync` | `PATCH /tasks/{id}` | completing a recurring task moves it to its next date (the response shows it) |
| `DeleteTaskAsync` | `DELETE /tasks/{id}` | soft trash, can be restored in the app |
| `CreateLabelAsync` | `POST /labels` | |
| `CreateReminderAsync` | `POST /reminders` | `{task_id, kind: relative, offset_minutes}` or `{task_id, kind: absolute, fire_at}` |
| `AddLinkAsync` | `POST /tasks/{id}/attachments` | `{url}` |

Web app link of a task: `{server}/task/{id}`.

## Adding an endpoint

1. Add the DTO under `Api/Dtos` (PascalCase properties; snake_case comes from the options). Envelopes go in `Envelopes.cs`.
2. Add a method to `IOpenTodoClient`, with an XML doc naming the endpoint, members sorted by name.
3. Implement it in `OpenTodoClient` with `SendAsync(method, path, body, idempotencyKey, token)` and `ReadAsync<T>`.
4. Implement it in `Tests/Fakes/FakeOpenTodoClient`, recording calls in a list if tests need to check them.
5. Add a test in `OpenTodoClientTests` with `FakeHttpHandler`: path, method, body and the deserialized result.
6. Put the use case in a service (`TaskActions` for task changes). Afterwards update the repository (`ApplyTask`, `ApplyLabel`, `RemoveTask`) instead of reloading everything.

## Quick add

- **Parse:** `QuickAddService.ParseAsync` / `PreviewAsync` sends the device's `today` and `now`, plus `Accept-Language` from `Settings.GetQuickAddLanguages()`. That is the configured codes, or else the Windows UI and format languages, always plus `en`. The server reads the line in the account language (unless set to "system") plus the Accept-Language languages plus English. **When "morgen" is not recognised**, check the `quick-add [...]` log line: German must be among the languages sent. Typos ("moregen") are not recognised by the app either.
- **Cache:** parse results are kept per `yyyyMMddHHmm|line` (64 entries). The preview waits `DebounceMs` before calling.
- **Create** (`CreateAsync`): parse → create missing labels (`fields.labels` items without an `id`) → `POST /tasks` with `QuickAddMapper.BuildTaskBody`, which removes labels, reminders, links and `spent_minutes` from `fields` and sets the label ids → post reminders and links. Failures after the task exists become warnings, not errors.
- **Update** (`UpdateAsync`, the `edit:` route): parse → patch only the fields the line contains, merging labels. The title is kept if the parse returns none.
- `spent_minutes` (`30m/2h`) is not recorded yet; time tracking needs its own endpoint.

## Repository and cache (`InMemoryTaskRepository`)

- `GetSnapshotAsync` returns a `TaskSnapshot` (tasks, projects, labels, `LoadedAt`). If the snapshot is older than `CacheSeconds`, the stale one is returned at once and a reload starts in the background (stale-while-revalidate). Only the very first query waits.
- Loads run tasks, projects and labels in parallel. One shared load task means concurrent queries do not load twice.
- `Invalidate()` (after settings change, or Flow's "Reload plugin data") and `Warmup()` (at start).
- `TaskSnapshot.FindByIdPrefix` only accepts a unique match (8-character short ids, `QueryRoute.ShortId`).
- **A persistent local cache (SQLite or similar) was deliberately left out.** Measured: `GET /tasks` takes 18–83 ms, parse 16–20 ms. If accounts get large and slow, implement it behind `ITaskRepository`. The API has no delta or ETag endpoint, so a cache would still need a full `GET /tasks` to refresh.
