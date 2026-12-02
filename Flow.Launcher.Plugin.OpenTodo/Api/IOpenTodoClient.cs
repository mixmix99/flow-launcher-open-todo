using System.Text.Json.Nodes;
using Flow.Launcher.Plugin.OpenTodo.Api.Dtos;

namespace Flow.Launcher.Plugin.OpenTodo.Api
{
    /// <summary>
    ///     The OpenTodo REST API calls the plugin uses.
    /// </summary>
    public interface IOpenTodoClient
    {
        /// <summary>
        ///     Attaches a link to a task (<c>POST /api/v1/tasks/{id}/attachments</c>).
        /// </summary>
        Task AddLinkAsync(string taskId, string url, CancellationToken token);

        /// <summary>
        ///     Creates a label (<c>POST /api/v1/labels</c>).
        /// </summary>
        Task<LabelItem> CreateLabelAsync(string name, CancellationToken token);

        /// <summary>
        ///     Creates a reminder (<c>POST /api/v1/reminders</c>).
        /// </summary>
        Task CreateReminderAsync(JsonObject body, CancellationToken token);

        /// <summary>
        ///     Creates a task (<c>POST /api/v1/tasks</c>); the idempotency key makes a repeated call return the same task.
        /// </summary>
        Task<TaskItem> CreateTaskAsync(JsonObject body, string? idempotencyKey, CancellationToken token);

        /// <summary>
        ///     Moves a task to the trash (<c>DELETE /api/v1/tasks/{id}</c>).
        /// </summary>
        Task DeleteTaskAsync(string id, CancellationToken token);

        /// <summary>
        ///     Reads the labels (<c>GET /api/v1/labels</c>).
        /// </summary>
        Task<List<LabelItem>> GetLabelsAsync(CancellationToken token);

        /// <summary>
        ///     Reads the signed-in account (<c>GET /api/v1/me</c>), used by the connection test.
        /// </summary>
        Task<JsonObject> GetMeAsync(CancellationToken token);

        /// <summary>
        ///     Reads the projects (<c>GET /api/v1/projects</c>).
        /// </summary>
        Task<List<ProjectItem>> GetProjectsAsync(CancellationToken token);

        /// <summary>
        ///     Reads all tasks (<c>GET /api/v1/tasks</c>).
        /// </summary>
        Task<List<TaskItem>> GetTasksAsync(CancellationToken token);

        /// <summary>
        ///     Parses a quick-add line on the server (<c>POST /api/v1/quick-add/parse</c>) without writing anything.
        /// </summary>
        Task<QuickAddParseResult> ParseQuickAddAsync(string line, DateTime now, CancellationToken token);

        /// <summary>
        ///     Changes the given fields of a task (<c>PATCH /api/v1/tasks/{id}</c>).
        /// </summary>
        Task<TaskItem> UpdateTaskAsync(string id, JsonObject patch, CancellationToken token);
    }
}
