namespace Flow.Launcher.Plugin.OpenTodo.Api.Dtos
{
    /// <summary>
    ///     The body of <c>GET /api/v1/tasks</c>.
    /// </summary>
    internal class TasksEnvelope
    {
        /// <summary>
        ///     The tasks.
        /// </summary>
        public List<TaskItem> Tasks { get; set; } = [];
    }

    /// <summary>
    ///     The body of <c>GET /api/v1/projects</c>.
    /// </summary>
    internal class ProjectsEnvelope
    {
        /// <summary>
        ///     The projects.
        /// </summary>
        public List<ProjectItem> Projects { get; set; } = [];
    }

    /// <summary>
    ///     The body of <c>GET /api/v1/labels</c>.
    /// </summary>
    internal class LabelsEnvelope
    {
        /// <summary>
        ///     The labels.
        /// </summary>
        public List<LabelItem> Labels { get; set; } = [];
    }

    /// <summary>
    ///     The error envelope <c>{"error":{"code","message"}}</c> every failing request returns.
    /// </summary>
    internal class ErrorEnvelope
    {
        /// <summary>
        ///     The error details.
        /// </summary>
        public ErrorBody? Error { get; set; }
    }

    /// <summary>
    ///     The content of <see cref="ErrorEnvelope" />.
    /// </summary>
    internal class ErrorBody
    {
        /// <summary>
        ///     A stable error code such as <c>rate_limited</c> or <c>invalid_token</c>.
        /// </summary>
        public string Code { get; set; } = string.Empty;

        /// <summary>
        ///     A human-readable English message, not meant to be parsed.
        /// </summary>
        public string Message { get; set; } = string.Empty;
    }
}
