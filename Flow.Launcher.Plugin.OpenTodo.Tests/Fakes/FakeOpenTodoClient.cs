using System.Text.Json;
using System.Text.Json.Nodes;
using Flow.Launcher.Plugin.OpenTodo.Api;
using Flow.Launcher.Plugin.OpenTodo.Api.Dtos;

namespace Flow.Launcher.Plugin.OpenTodo.Tests.Fakes
{
    /// <summary>
    ///     An in-memory <see cref="IOpenTodoClient" /> that records calls.
    /// </summary>
    internal sealed class FakeOpenTodoClient : IOpenTodoClient
    {
        #region Public Properties

        /// <summary>
        ///     Links attached, as (task id, url).
        /// </summary>
        public List<(string TaskId, string Url)> AddedLinks { get; } = [];

        /// <summary>
        ///     Names of the labels created.
        /// </summary>
        public List<string> CreatedLabels { get; } = [];

        /// <summary>
        ///     Reminder bodies posted.
        /// </summary>
        public List<JsonObject> CreatedReminders { get; } = [];

        /// <summary>
        ///     Task bodies posted, with their idempotency keys.
        /// </summary>
        public List<(JsonObject Body, string? Key)> CreatedTasks { get; } = [];

        /// <summary>
        ///     How often the tasks were loaded.
        /// </summary>
        public int GetTasksCalls { get; private set; }

        /// <summary>
        ///     Completes a pending task load when set; otherwise loads complete at once.
        /// </summary>
        public TaskCompletionSource? LoadGate { get; set; }

        /// <summary>
        ///     The parse result returned for every line.
        /// </summary>
        public QuickAddParseResult ParseResult { get; set; } = new() { Title = "Task" };

        /// <summary>
        ///     How often the parser was called.
        /// </summary>
        public int ParseCalls { get; private set; }

        /// <summary>
        ///     The tasks returned by <see cref="GetTasksAsync" />.
        /// </summary>
        public List<TaskItem> Tasks { get; set; } = [];

        /// <summary>
        ///     Patches sent, as (task id, body).
        /// </summary>
        public List<(string Id, JsonObject Patch)> Updates { get; } = [];

        #endregion

        #region Public Methods

        #region AddLinkAsync

        /// <inheritdoc />
        public Task AddLinkAsync(string taskId, string url, CancellationToken token)
        {
            AddedLinks.Add((taskId, url));
            return Task.CompletedTask;
        }

        #endregion

        #region CreateLabelAsync

        /// <inheritdoc />
        public Task<LabelItem> CreateLabelAsync(string name, CancellationToken token)
        {
            CreatedLabels.Add(name);
            return Task.FromResult(new LabelItem { Id = $"label-{name}", Name = name });
        }

        #endregion

        #region CreateReminderAsync

        /// <inheritdoc />
        public Task CreateReminderAsync(JsonObject body, CancellationToken token)
        {
            CreatedReminders.Add(body);
            return Task.CompletedTask;
        }

        #endregion

        #region CreateTaskAsync

        /// <inheritdoc />
        public Task<TaskItem> CreateTaskAsync(JsonObject body, string? idempotencyKey, CancellationToken token)
        {
            CreatedTasks.Add((body, idempotencyKey));
            var task = body.Deserialize<TaskItem>(OpenTodoClient.JsonOptions)!;
            task.Id = "new-task";
            return Task.FromResult(task);
        }

        #endregion

        #region DeleteTaskAsync

        /// <inheritdoc />
        public Task DeleteTaskAsync(string id, CancellationToken token) => Task.CompletedTask;

        #endregion

        #region GetLabelsAsync

        /// <inheritdoc />
        public Task<List<LabelItem>> GetLabelsAsync(CancellationToken token) => Task.FromResult(new List<LabelItem>());

        #endregion

        #region GetMeAsync

        /// <inheritdoc />
        public Task<JsonObject> GetMeAsync(CancellationToken token) => Task.FromResult(new JsonObject());

        #endregion

        #region GetProjectsAsync

        /// <inheritdoc />
        public Task<List<ProjectItem>> GetProjectsAsync(CancellationToken token) => Task.FromResult(new List<ProjectItem>());

        #endregion

        #region GetTasksAsync

        /// <inheritdoc />
        public async Task<List<TaskItem>> GetTasksAsync(CancellationToken token)
        {
            GetTasksCalls++;
            if (LoadGate is not null) await LoadGate.Task;
            return Tasks.ToList();
        }

        #endregion

        #region ParseQuickAddAsync

        /// <inheritdoc />
        public Task<QuickAddParseResult> ParseQuickAddAsync(string line, DateTime now, CancellationToken token)
        {
            ParseCalls++;
            return Task.FromResult(ParseResult);
        }

        #endregion

        #region UpdateTaskAsync

        /// <inheritdoc />
        public Task<TaskItem> UpdateTaskAsync(string id, JsonObject patch, CancellationToken token)
        {
            Updates.Add((id, patch));
            return Task.FromResult(new TaskItem { Id = id, Title = patch["title"]?.GetValue<string>() ?? "updated" });
        }

        #endregion

        #endregion
    }
}
