using Flow.Launcher.Plugin.OpenTodo.Api.Dtos;
using Flow.Launcher.Plugin.OpenTodo.Model;

namespace Flow.Launcher.Plugin.OpenTodo.Services
{
    /// <summary>
    ///     Selects and sorts the tasks of the list shown when nothing is typed. The API has no server-side filters, so all of this
    ///     runs on the client, against the local date (due dates without a time zone are floating, the viewer's own day).
    /// </summary>
    public static class TaskFilter
    {
        #region Public Methods

        #region ForView

        /// <summary>
        ///     Returns the tasks of a list view: the matching open tasks sorted by due date, then optionally the recently finished ones.
        /// </summary>
        /// <param name="tasks">All tasks.</param>
        /// <param name="view">The list view.</param>
        /// <param name="now">The current local time.</param>
        /// <param name="includeCompleted">Adds tasks finished within <paramref name="completedDays" /> days.</param>
        /// <param name="completedDays">How many days back finished tasks are shown (0 = today only).</param>
        /// <returns>The tasks in display order.</returns>
        public static IReadOnlyList<TaskItem> ForView(IEnumerable<TaskItem> tasks, TaskView view, DateTimeOffset now, bool includeCompleted, int completedDays)
        {
            var all = tasks.Where(task => !task.IsDeleted()).ToList();
            var today = DateOnly.FromDateTime(now.LocalDateTime);

            var open = SortOpen(all.Where(task => !task.IsCompleted() && MatchesView(task, view, today)));
            if (!includeCompleted) return open.ToList();

            var since = new DateTimeOffset(now.LocalDateTime.Date.AddDays(-Math.Max(0, completedDays))).ToUnixTimeMilliseconds();
            var completed = all.Where(task => task.CompletedAt >= since).OrderByDescending(task => task.CompletedAt);

            return open.Concat(completed).ToList();
        }

        #endregion

        #region IsOverdue

        /// <summary>
        ///     Tells whether an open task's due date (or due time today) has passed.
        /// </summary>
        /// <param name="task">The task.</param>
        /// <param name="now">The current local time.</param>
        /// <returns>True if the task is open and overdue.</returns>
        public static bool IsOverdue(TaskItem task, DateTimeOffset now)
        {
            if (task.IsCompleted() || task.GetDueDate() is not { } due) return false;

            var today = DateOnly.FromDateTime(now.LocalDateTime);
            if (due < today) return true;

            return due == today && task.Due?.GetTime() is { } time && time < TimeOnly.FromDateTime(now.LocalDateTime);
        }

        #endregion

        #region SortOpen

        /// <summary>
        ///     Sorts open tasks: dated tasks first by date and time, then by priority and the list position.
        /// </summary>
        /// <param name="tasks">The tasks.</param>
        /// <returns>The sorted tasks.</returns>
        public static IEnumerable<TaskItem> SortOpen(IEnumerable<TaskItem> tasks) =>
            tasks
                .OrderBy(task => task.GetDueDate() is null)
                .ThenBy(task => task.GetDueDate() ?? DateOnly.MaxValue)
                .ThenBy(task => task.Due?.GetTime() is null)
                .ThenBy(task => task.Due?.GetTime() ?? TimeOnly.MaxValue)
                .ThenBy(task => task.Priority)
                .ThenBy(task => task.Position);

        #endregion

        #endregion

        #region Private Methods

        #region MatchesView

        /// <summary>
        ///     Tells whether an open task belongs to a view.
        /// </summary>
        /// <param name="task">The open task.</param>
        /// <param name="view">The view.</param>
        /// <param name="today">The local date.</param>
        /// <returns>True if the task is part of the view.</returns>
        private static bool MatchesView(TaskItem task, TaskView view, DateOnly today) => view switch
        {
            TaskView.TodayAndOverdue => task.GetDueDate() is { } due && due <= today,
            TaskView.Upcoming7Days => task.GetDueDate() is { } due && due <= today.AddDays(7),
            TaskView.Inbox => task.ProjectId is null,
            _ => true
        };

        #endregion

        #endregion
    }
}
