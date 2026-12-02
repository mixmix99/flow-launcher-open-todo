using System.Globalization;
using System.Text.Json.Nodes;
using Flow.Launcher.Plugin.OpenTodo.Api;
using Flow.Launcher.Plugin.OpenTodo.Api.Dtos;

namespace Flow.Launcher.Plugin.OpenTodo.Services
{
    /// <summary>
    ///     The changes the plugin can make to an existing task. Each one updates the repository with the server's answer.
    /// </summary>
    public class TaskActions
    {
        #region Private Fields

        /// <summary>
        ///     The API client.
        /// </summary>
        private readonly IOpenTodoClient _client;

        /// <summary>
        ///     Returns the current time; replaceable in tests.
        /// </summary>
        private readonly Func<DateTimeOffset> _clock;

        /// <summary>
        ///     The repository.
        /// </summary>
        private readonly ITaskRepository _repository;

        #endregion

        #region Constructors + Dispose

        /// <summary>
        ///     Creates the actions.
        /// </summary>
        /// <param name="client">The API client.</param>
        /// <param name="repository">The repository.</param>
        /// <param name="clock">Optional clock, for tests.</param>
        public TaskActions(IOpenTodoClient client, ITaskRepository repository, Func<DateTimeOffset>? clock = null)
        {
            _client = client;
            _repository = repository;
            _clock = clock ?? (() => DateTimeOffset.Now);
        }

        #endregion

        #region Public Methods

        #region CompleteAsync

        /// <summary>
        ///     Finishes a task. On a recurring task the server records the occurrence and moves the task to its next date, as the app does.
        /// </summary>
        /// <param name="task">The task.</param>
        /// <param name="token">The cancellation token.</param>
        /// <returns>The task as the server returned it.</returns>
        public Task<TaskItem> CompleteAsync(TaskItem task, CancellationToken token) =>
            PatchAsync(task, new JsonObject { ["completed_at"] = _clock().ToUnixTimeMilliseconds() }, token);

        #endregion

        #region MoveAsync

        /// <summary>
        ///     Moves a task to another project (null = Inbox); the section is cleared because it belongs to the old project.
        /// </summary>
        /// <param name="task">The task.</param>
        /// <param name="projectId">The target project id, or null for the Inbox.</param>
        /// <param name="token">The cancellation token.</param>
        /// <returns>The task as the server returned it.</returns>
        public Task<TaskItem> MoveAsync(TaskItem task, string? projectId, CancellationToken token) =>
            PatchAsync(task, new JsonObject { ["project_id"] = projectId, ["section_id"] = null }, token);

        #endregion

        #region ReopenAsync

        /// <summary>
        ///     Opens a finished task again.
        /// </summary>
        /// <param name="task">The task.</param>
        /// <param name="token">The cancellation token.</param>
        /// <returns>The task as the server returned it.</returns>
        public Task<TaskItem> ReopenAsync(TaskItem task, CancellationToken token) => PatchAsync(task, new JsonObject { ["completed_at"] = null }, token);

        #endregion

        #region RescheduleAsync

        /// <summary>
        ///     Sets or removes the due date, keeping an existing time and time zone.
        /// </summary>
        /// <param name="task">The task.</param>
        /// <param name="date">The new date, or null to remove it.</param>
        /// <param name="token">The cancellation token.</param>
        /// <returns>The task as the server returned it.</returns>
        public Task<TaskItem> RescheduleAsync(TaskItem task, DateOnly? date, CancellationToken token) =>
            PatchAsync(task, new JsonObject { ["due"] = BuildDue(task.Due, date) }, token);

        #endregion

        #region SetPriorityAsync

        /// <summary>
        ///     Sets the priority (1 highest, 4 none).
        /// </summary>
        /// <param name="task">The task.</param>
        /// <param name="priority">The priority.</param>
        /// <param name="token">The cancellation token.</param>
        /// <returns>The task as the server returned it.</returns>
        public Task<TaskItem> SetPriorityAsync(TaskItem task, int priority, CancellationToken token) =>
            PatchAsync(task, new JsonObject { ["priority"] = Math.Clamp(priority, 1, 4) }, token);

        #endregion

        #region TrashAsync

        /// <summary>
        ///     Moves a task to the trash (soft delete; it can be restored in the app).
        /// </summary>
        /// <param name="task">The task.</param>
        /// <param name="token">The cancellation token.</param>
        public async Task TrashAsync(TaskItem task, CancellationToken token)
        {
            await _client.DeleteTaskAsync(task.Id, token);
            _repository.RemoveTask(task.Id);
        }

        #endregion

        #endregion

        #region Internal Methods

        #region BuildDue

        /// <summary>
        ///     Builds the <c>due</c> value for a new date, keeping time and time zone of the current due.
        /// </summary>
        /// <param name="current">The current due, or null.</param>
        /// <param name="date">The new date, or null to remove the due.</param>
        /// <returns>The JSON value, null to clear the due.</returns>
        internal static JsonObject? BuildDue(DueInfo? current, DateOnly? date)
        {
            if (date is null) return null;

            var due = new JsonObject { ["date"] = date.Value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) };
            if (!string.IsNullOrEmpty(current?.Time)) due["time"] = current.Time;
            if (!string.IsNullOrEmpty(current?.Time) && !string.IsNullOrEmpty(current.Tz)) due["tz"] = current.Tz;

            return due;
        }

        #endregion

        #endregion

        #region Private Methods

        #region PatchAsync

        /// <summary>
        ///     Sends a change and stores the answer in the repository.
        /// </summary>
        /// <param name="task">The task.</param>
        /// <param name="patch">The fields to change.</param>
        /// <param name="token">The cancellation token.</param>
        /// <returns>The task as the server returned it.</returns>
        private async Task<TaskItem> PatchAsync(TaskItem task, JsonObject patch, CancellationToken token)
        {
            var updated = await _client.UpdateTaskAsync(task.Id, patch, token);
            _repository.ApplyTask(updated);
            return updated;
        }

        #endregion

        #endregion
    }
}
