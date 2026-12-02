namespace Flow.Launcher.Plugin.OpenTodo.Api.Dtos
{
    /// <summary>
    ///     A task as returned by <c>GET /api/v1/tasks</c>. Only the fields the plugin uses are mapped; unknown fields are ignored.
    /// </summary>
    public class TaskItem
    {
        #region Public Properties

        /// <summary>
        ///     When the task was finished, in Unix milliseconds, or null while it is open.
        /// </summary>
        public long? CompletedAt { get; set; }

        /// <summary>
        ///     When the task was created, in Unix milliseconds.
        /// </summary>
        public long CreatedAt { get; set; }

        /// <summary>
        ///     The day the task must be finished by (YYYY-MM-DD), separate from the due date.
        /// </summary>
        public string? Deadline { get; set; }

        /// <summary>
        ///     When the task was moved to the trash, in Unix milliseconds, or null.
        /// </summary>
        public long? DeletedAt { get; set; }

        /// <summary>
        ///     The task's notes in Markdown.
        /// </summary>
        public string? Description { get; set; }

        /// <summary>
        ///     The planned due date (and optional time), or null.
        /// </summary>
        public DueInfo? Due { get; set; }

        /// <summary>
        ///     The "This evening" flag.
        /// </summary>
        public bool Evening { get; set; }

        /// <summary>
        ///     The task's id.
        /// </summary>
        public string Id { get; set; } = string.Empty;

        /// <summary>
        ///     The ids of the task's labels.
        /// </summary>
        public List<string> Labels { get; set; } = [];

        /// <summary>
        ///     The parent task id for subtasks, or null.
        /// </summary>
        public string? ParentId { get; set; }

        /// <summary>
        ///     The sort order within a list.
        /// </summary>
        public double Position { get; set; }

        /// <summary>
        ///     The priority, 1 is the highest and 4 (the default) means no priority.
        /// </summary>
        public int Priority { get; set; } = 4;

        /// <summary>
        ///     The project id, or null for the Inbox.
        /// </summary>
        public string? ProjectId { get; set; }

        /// <summary>
        ///     The recurrence rule in canonical English form, for example "every weekday".
        /// </summary>
        public string? Recurrence { get; set; }

        /// <summary>
        ///     A start date (YYYY-MM-DD) that defers the task, "someday" for parked tasks, or null.
        /// </summary>
        public string? Start { get; set; }

        /// <summary>
        ///     The task's title.
        /// </summary>
        public string Title { get; set; } = string.Empty;

        #endregion

        #region Public Methods

        #region GetDueDate

        /// <summary>
        ///     Returns the due date as <see cref="DateOnly" />, or null if the task has none or it cannot be read.
        /// </summary>
        /// <returns>The due date.</returns>
        public DateOnly? GetDueDate() => Due?.GetDate();

        #endregion

        #region IsCompleted

        /// <summary>
        ///     Tells whether the task is finished.
        /// </summary>
        /// <returns>True if <see cref="CompletedAt" /> is set.</returns>
        public bool IsCompleted() => CompletedAt is not null;

        #endregion

        #region IsDeleted

        /// <summary>
        ///     Tells whether the task is in the trash.
        /// </summary>
        /// <returns>True if <see cref="DeletedAt" /> is set.</returns>
        public bool IsDeleted() => DeletedAt is not null;

        #endregion

        #endregion
    }
}
