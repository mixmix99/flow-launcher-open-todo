namespace Flow.Launcher.Plugin.OpenTodo.Model
{
    /// <summary>
    ///     The task list shown when nothing is typed after the action keyword.
    /// </summary>
    public enum TaskView
    {
        /// <summary>
        ///     Open tasks due today or earlier.
        /// </summary>
        TodayAndOverdue,

        /// <summary>
        ///     Open tasks that are overdue or due within the next seven days.
        /// </summary>
        Upcoming7Days,

        /// <summary>
        ///     All open tasks.
        /// </summary>
        AllOpen,

        /// <summary>
        ///     Open tasks without a project.
        /// </summary>
        Inbox
    }
}
